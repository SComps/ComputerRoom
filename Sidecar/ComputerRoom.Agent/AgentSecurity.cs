using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace ComputerRoom.Agent;

public sealed class HandshakeInitRequest
{
    public string ClientNonce { get; set; } = "";
    public string ClientPublicKeyBase64 { get; set; } = "";
    public string ClientVersion { get; set; } = "";
}

public sealed class HandshakeInitResponse
{
    public string ChallengeId { get; set; } = "";
    public string ServerNonce { get; set; } = "";
    public string ServerPublicKeyBase64 { get; set; } = "";
    public long ExpiresUnixSeconds { get; set; }
}

public sealed class HandshakeVerifyRequest
{
    public string ChallengeId { get; set; } = "";
    public string ClientNonce { get; set; } = "";
    public long TimestampUnixSeconds { get; set; }
    public string ProofHex { get; set; } = "";
}

public sealed class HandshakeVerifyResponse
{
    public string SessionId { get; set; } = "";
    public string ServerProofHex { get; set; } = "";
    public long ExpiresUnixSeconds { get; set; }
}

public sealed class ActiveSessionInfo
{
    public string SessionId { get; set; } = "";
    public string ClientIp { get; set; } = "";
    public byte[] MacKey { get; set; } = Array.Empty<byte>();
    public byte[] EncKey { get; set; } = Array.Empty<byte>();
    public DateTime ExpiresUtc { get; set; }
    public DateTime LastSeenUtc { get; set; }
}

/// <summary>
/// Handles IP allowlisting, brute-force lockout, ephemeral ECDH P-256 + HKDF-SHA256
/// mutual-authentication handshakes, IP-bound sessions, and replay-proof per-request HMAC.
/// Neither ApiToken nor the derived macKey/encKey are ever transmitted over the network.
/// </summary>
public sealed class AgentSecurityManager
{
    private sealed class PendingChallenge
    {
        public string ClientIp = "";
        public string ClientNonce = "";
        public string ServerNonce = "";
        public string ClientPubB64 = "";
        public string ServerPubB64 = "";
        public byte[] SharedSecret = Array.Empty<byte>();
        public DateTime ExpiresUtc;
    }

    private sealed class IpFailureState
    {
        public int FailedCount;
        public DateTime LockedUntilUtc;
    }

    private const int MaxFailuresBeforeLockout = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ChallengeTtl = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan SessionTtl = TimeSpan.FromHours(8);
    private static readonly TimeSpan ReplayWindow = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<string, PendingChallenge> _challenges = new();
    private readonly ConcurrentDictionary<string, ActiveSessionInfo> _sessions = new();
    private readonly ConcurrentDictionary<string, IpFailureState> _failures = new();
    private readonly ConcurrentDictionary<string, DateTime> _seenNonces = new();

    public static string NormalizeIp(IPAddress? addr)
    {
        if (addr == null) return "";
        if (addr.IsIPv4MappedToIPv6) addr = addr.MapToIPv4();
        return addr.ToString();
    }

    public static bool IsIpAllowed(IPAddress? remoteIp, List<string>? allowedEntries)
    {
        if (remoteIp == null) return false;
        if (remoteIp.IsIPv4MappedToIPv6) remoteIp = remoteIp.MapToIPv4();
        if (allowedEntries == null || allowedEntries.Count == 0)
            return IPAddress.IsLoopback(remoteIp);

        foreach (var raw in allowedEntries)
        {
            string entry = (raw ?? "").Trim();
            if (string.IsNullOrEmpty(entry)) continue;
            if (entry == "*") return true;

            int slash = entry.IndexOf('/');
            if (slash > 0)
            {
                string ipPart = entry.Substring(0, slash);
                if (IPAddress.TryParse(ipPart, out var netIp) &&
                    int.TryParse(entry.Substring(slash + 1), out int prefixLen))
                {
                    if (netIp.IsIPv4MappedToIPv6) netIp = netIp.MapToIPv4();
                    if (IsInCidr(remoteIp, netIp, prefixLen))
                        return true;
                }
            }
            else if (IPAddress.TryParse(entry, out var exactIp))
            {
                if (exactIp.IsIPv4MappedToIPv6) exactIp = exactIp.MapToIPv4();
                if (exactIp.Equals(remoteIp))
                    return true;
            }
        }
        return false;
    }

    private static bool IsInCidr(IPAddress ip, IPAddress network, int prefixLength)
    {
        byte[] ipBytes = ip.GetAddressBytes();
        byte[] netBytes = network.GetAddressBytes();
        if (ipBytes.Length != netBytes.Length) return false;
        int maxBits = ipBytes.Length * 8;
        if (prefixLength < 0 || prefixLength > maxBits) return false;

        int fullBytes = prefixLength / 8;
        int remBits = prefixLength % 8;

        for (int i = 0; i < fullBytes; i++)
            if (ipBytes[i] != netBytes[i]) return false;

        if (remBits > 0)
        {
            byte mask = (byte)(0xFF << (8 - remBits));
            if ((ipBytes[fullBytes] & mask) != (netBytes[fullBytes] & mask))
                return false;
        }
        return true;
    }

    public bool IsLockedOut(string clientIp, out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;
        if (_failures.TryGetValue(clientIp, out var st) && st.LockedUntilUtc > DateTime.UtcNow)
        {
            remaining = st.LockedUntilUtc - DateTime.UtcNow;
            return true;
        }
        return false;
    }

    public void RecordFailure(string clientIp)
    {
        var st = _failures.GetOrAdd(clientIp, _ => new IpFailureState());
        lock (st)
        {
            st.FailedCount++;
            if (st.FailedCount >= MaxFailuresBeforeLockout)
            {
                st.LockedUntilUtc = DateTime.UtcNow.Add(LockoutDuration);
                st.FailedCount = 0;
            }
        }
    }

    public void ClearFailures(string clientIp) => _failures.TryRemove(clientIp, out _);

    public bool TryCreateChallenge(
        string clientIp,
        string clientNonce,
        string clientPubKeyBase64,
        out HandshakeInitResponse? response,
        out string error)
    {
        response = null;
        error = "";
        PruneExpired();

        string trimmedClientPub = (clientPubKeyBase64 ?? "").Trim();
        byte[] clientPubBytes;
        try { clientPubBytes = Convert.FromBase64String(trimmedClientPub); }
        catch
        {
            RecordFailure(clientIp);
            error = "Invalid base64 ClientPublicKeyBase64.";
            return false;
        }

        byte[] serverPubBytes;
        byte[] sharedSecret;
        try
        {
            var (serverPriv, serverPub) = AgentCrypto.CreateEphemeralX25519();
            serverPubBytes = serverPub;
            sharedSecret = AgentCrypto.DeriveX25519SharedSecret(serverPriv, clientPubBytes);
            CryptographicOperations.ZeroMemory(serverPriv);
        }
        catch (Exception ex)
        {
            RecordFailure(clientIp);
            error = $"X25519 key agreement failed: {ex.Message}";
            return false;
        }

        string challengeId = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        string serverNonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        string serverPubB64 = Convert.ToBase64String(serverPubBytes);
        var expires = DateTime.UtcNow.Add(ChallengeTtl);

        _challenges[challengeId] = new PendingChallenge
        {
            ClientIp = clientIp,
            ClientNonce = clientNonce,
            ServerNonce = serverNonce,
            ClientPubB64 = trimmedClientPub,
            ServerPubB64 = serverPubB64,
            SharedSecret = sharedSecret,
            ExpiresUtc = expires
        };

        response = new HandshakeInitResponse
        {
            ChallengeId = challengeId,
            ServerNonce = serverNonce,
            ServerPublicKeyBase64 = serverPubB64,
            ExpiresUnixSeconds = new DateTimeOffset(expires).ToUnixTimeSeconds()
        };
        return true;
    }

    public bool TryVerifyChallenge(
        string clientIp,
        string apiToken,
        HandshakeVerifyRequest req,
        out HandshakeVerifyResponse? response,
        out string error)
    {
        response = null;
        error = "Invalid handshake.";

        if (string.IsNullOrWhiteSpace(req.ChallengeId) || !_challenges.TryRemove(req.ChallengeId, out var ch))
        {
            RecordFailure(clientIp);
            error = "Unknown or expired challenge.";
            return false;
        }

        try
        {
            if (ch.ExpiresUtc < DateTime.UtcNow || !string.Equals(ch.ClientIp, clientIp, StringComparison.Ordinal))
            {
                RecordFailure(clientIp);
                error = "Challenge expired or IP mismatch.";
                return false;
            }

            long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (Math.Abs(nowUnix - req.TimestampUnixSeconds) > (long)ReplayWindow.TotalSeconds)
            {
                RecordFailure(clientIp);
                error = "Handshake timestamp outside allowed clock window.";
                return false;
            }

            // Transcript binds both ECDH public keys + both nonces + timestamp (prevents MITM!)
            var (macKey, encKey) = AgentCrypto.DeriveSessionKeys(ch.SharedSecret, apiToken, ch.ClientNonce, ch.ServerNonce);
            string clientTranscript = $"CR-AGENT-V2-CLIENT|{ch.ClientPubB64}|{ch.ServerPubB64}|{ch.ClientNonce}|{ch.ServerNonce}|{req.TimestampUnixSeconds}";
            byte[] expectedClientProof = AgentCrypto.HmacSha256(macKey, clientTranscript);

            byte[] providedBytes;
            try { providedBytes = Convert.FromHexString((req.ProofHex ?? "").Trim()); }
            catch
            {
                RecordFailure(clientIp);
                error = "Malformed proof.";
                return false;
            }

            if (providedBytes.Length != expectedClientProof.Length ||
                !CryptographicOperations.FixedTimeEquals(providedBytes, expectedClientProof))
            {
                RecordFailure(clientIp);
                error = "Handshake proof rejected.";
                return false;
            }

            ClearFailures(clientIp);

            string sessionId = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            var expires = DateTime.UtcNow.Add(SessionTtl);

            _sessions[sessionId] = new ActiveSessionInfo
            {
                SessionId = sessionId,
                ClientIp = clientIp,
                MacKey = macKey,
                EncKey = encKey,
                ExpiresUtc = expires,
                LastSeenUtc = DateTime.UtcNow
            };

            string serverTranscript = $"CR-AGENT-V2-SERVER|{sessionId}|{ch.ClientPubB64}|{ch.ServerPubB64}|{ch.ClientNonce}|{ch.ServerNonce}|{req.TimestampUnixSeconds}";
            string serverProofHex = Convert.ToHexString(AgentCrypto.HmacSha256(macKey, serverTranscript)).ToLowerInvariant();

            response = new HandshakeVerifyResponse
            {
                SessionId = sessionId,
                ServerProofHex = serverProofHex,
                ExpiresUnixSeconds = new DateTimeOffset(expires).ToUnixTimeSeconds()
            };
            return true;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(ch.SharedSecret);
        }
    }

    public bool TryValidateSignedRequest(
        string clientIp,
        string method,
        string pathAndQuery,
        string sessionId,
        string timestampHeader,
        string nonceHeader,
        string signatureHex,
        out ActiveSessionInfo? session,
        out string error)
    {
        session = null;
        error = "Unauthorized.";

        if (string.IsNullOrWhiteSpace(sessionId) || !_sessions.TryGetValue(sessionId, out var sess))
        {
            error = "Invalid or expired session.";
            return false;
        }

        if (sess.ExpiresUtc < DateTime.UtcNow || !string.Equals(sess.ClientIp, clientIp, StringComparison.Ordinal))
        {
            _sessions.TryRemove(sessionId, out _);
            error = "Session expired or IP mismatch.";
            return false;
        }

        if (!long.TryParse(timestampHeader, out long tsUnix))
        {
            error = "Missing or invalid X-CR-Timestamp.";
            return false;
        }

        long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (Math.Abs(nowUnix - tsUnix) > (long)ReplayWindow.TotalSeconds)
        {
            error = "Request timestamp outside allowed replay window.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(nonceHeader) || nonceHeader.Length < 8 || nonceHeader.Length > 128)
        {
            error = "Missing or invalid X-CR-Nonce.";
            return false;
        }

        string nonceKey = $"{sessionId}:{nonceHeader}";
        if (!_seenNonces.TryAdd(nonceKey, DateTime.UtcNow.AddMinutes(2)))
        {
            error = "Replayed nonce rejected.";
            return false;
        }

        string canonical = $"{method.ToUpperInvariant()}|{pathAndQuery}|{tsUnix}|{nonceHeader}";
        byte[] expected = AgentCrypto.HmacSha256(sess.MacKey, canonical);
        byte[] provided;
        try { provided = Convert.FromHexString((signatureHex ?? "").Trim()); }
        catch
        {
            error = "Malformed X-CR-Signature.";
            return false;
        }

        if (provided.Length != expected.Length || !CryptographicOperations.FixedTimeEquals(provided, expected))
        {
            error = "Invalid request signature.";
            return false;
        }

        sess.LastSeenUtc = DateTime.UtcNow;
        session = sess;
        return true;
    }

    private void PruneExpired()
    {
        var now = DateTime.UtcNow;
        foreach (var kv in _challenges)
            if (kv.Value.ExpiresUtc < now) _challenges.TryRemove(kv.Key, out _);
        foreach (var kv in _sessions)
            if (kv.Value.ExpiresUtc < now) _sessions.TryRemove(kv.Key, out _);
        foreach (var kv in _seenNonces)
            if (kv.Value < now) _seenNonces.TryRemove(kv.Key, out _);
    }
}
