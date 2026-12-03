using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ComputerRoom.Core
{
    public sealed class SidecarFileEntry
    {
        public string Name = "";
        public string RelativePath = "";
        public string HostPath = "";
        public long SizeBytes;
    }

    public sealed class SidecarDirectoryListing
    {
        public bool Success;
        public string ErrorMessage = "";
        public string Root = "";
        public string Subpath = "";
        public string HostPath = "";
        public List<string> Subdirectories = new List<string>();
        public List<SidecarFileEntry> Files = new List<SidecarFileEntry>();
    }

    public sealed class SidecarTransferResult
    {
        public bool Success;
        public string ErrorMessage = "";
        public string HostPath = "";
        public long BytesTransferred;
        public string Sha256 = "";
    }

    /// <summary>
    /// Encrypted client for ComputerRoom.Agent remote sidecar:
    ///   - Mutual-authentication ephemeral ECDH P-256 + HKDF-SHA256 handshake (ApiToken & keys never sent on wire)
    ///   - Replay-proof per-request HMAC-SHA256 headers (X-CR-Session, X-CR-Timestamp, X-CR-Nonce, X-CR-Signature)
    ///   - Chunked AES-256-CBC + Encrypt-then-MAC (CRENC1) binary upload & download
    /// </summary>
    public sealed class SidecarClient
    {
        private const int ChunkPlaintextSize = 64 * 1024;
        private static readonly byte[] StreamMagic = Encoding.ASCII.GetBytes("CRENC1");

        private readonly HttpClient _http;
        private readonly HttpClient _transferHttp;
        private string _baseUrl = "";
        private string _sessionId = "";
        private byte[] _macKey;
        private byte[] _encKey;

        public bool IsAuthenticated => !string.IsNullOrEmpty(_sessionId) && _macKey != null && _encKey != null;
        public string BaseUrl => _baseUrl;
        public string StatusMessage { get; private set; } = "";

        public SidecarClient()
        {
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(4.0) };
            _transferHttp = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        }

        public async Task<bool> ConnectAndHandshakeAsync(string baseUrl, string apiToken, string clientVersion, CancellationToken ct = default)
        {
            _sessionId = "";
            _macKey = null;
            _encKey = null;
            _baseUrl = (baseUrl ?? "").Trim().TrimEnd('/');

            if (string.IsNullOrWhiteSpace(_baseUrl))
            {
                StatusMessage = "Remote sidecar agent is not configured — remote file access is unavailable.";
                return false;
            }

            try
            {
                // 1. Liveness + IP allowlist check
                using (var healthResp = await _http.GetAsync($"{_baseUrl}/api/v1/health", ct))
                {
                    if (healthResp.StatusCode == HttpStatusCode.Forbidden)
                    {
                        StatusMessage = $"Remote sidecar agent ({_baseUrl}) blocked this client IP — add your IP to AllowedClientIps.";
                        return false;
                    }
                    if (!healthResp.IsSuccessStatusCode)
                    {
                        StatusMessage = $"Remote sidecar agent ({_baseUrl}) returned HTTP {(int)healthResp.StatusCode} — remote file access is unavailable.";
                        return false;
                    }
                }

                string token = (apiToken ?? "").Trim();
                if (string.IsNullOrEmpty(token))
                {
                    StatusMessage = $"Remote sidecar agent detected at {_baseUrl}, but Sidecar API Token is not configured in Settings.";
                    return false;
                }

                // 2. Ephemeral X25519 (RFC 7748) keypair + client nonce (pure C#, zero Mono/OS dependencies)
                byte[] clientPriv = new byte[32];
                using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(clientPriv);
                byte[] clientPub = X25519ScalarMult(clientPriv, X25519BasePoint);
                string clientPubB64 = Convert.ToBase64String(clientPub);
                string clientNonce = RandomHex(16);

                string initJson = $"{{\"clientNonce\":\"{clientNonce}\",\"clientPublicKeyBase64\":\"{clientPubB64}\",\"clientVersion\":\"{EscapeJson(clientVersion)}\"}}";
                string challengeId, serverNonce, serverPubB64;

                using (var initReq = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/api/v1/handshake/init"))
                {
                    initReq.Headers.TryAddWithoutValidation("X-CR-Client", $"ComputerRoom/{clientVersion}");
                    initReq.Content = new StringContent(initJson, Encoding.UTF8, "application/json");
                    using var initResp = await _http.SendAsync(initReq, ct);
                    if (!initResp.IsSuccessStatusCode)
                    {
                        StatusMessage = $"Remote sidecar agent ({_baseUrl}) handshake init failed (HTTP {(int)initResp.StatusCode}).";
                        return false;
                    }
                    string body = await initResp.Content.ReadAsStringAsync();
                    challengeId = ExtractJsonString(body, "challengeId");
                    serverNonce = ExtractJsonString(body, "serverNonce");
                    serverPubB64 = ExtractJsonString(body, "serverPublicKeyBase64");
                }

                if (string.IsNullOrEmpty(challengeId) || string.IsNullOrEmpty(serverNonce) || string.IsNullOrEmpty(serverPubB64))
                {
                    StatusMessage = $"Remote sidecar agent ({_baseUrl}) returned an invalid X25519 challenge.";
                    return false;
                }

                // 3. Derive shared secret + (macKey, encKey) locally — never transmitted!
                byte[] serverPub = Convert.FromBase64String(serverPubB64);
                byte[] sharedSecret = DeriveX25519SharedSecret(clientPriv, serverPub);
                Array.Clear(clientPriv, 0, clientPriv.Length);
                DeriveSessionKeys(sharedSecret, token, clientNonce, serverNonce, out byte[] macKey, out byte[] encKey);
                Array.Clear(sharedSecret, 0, sharedSecret.Length);

                long tsUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string clientTranscript = $"CR-AGENT-V2-CLIENT|{clientPubB64}|{serverPubB64}|{clientNonce}|{serverNonce}|{tsUnix}";
                string proofHex = ToLowerHex(HmacSha256(macKey, clientTranscript));

                string verifyJson = $"{{\"challengeId\":\"{challengeId}\",\"clientNonce\":\"{clientNonce}\",\"timestampUnixSeconds\":{tsUnix},\"proofHex\":\"{proofHex}\"}}";
                string sessionId, serverProofHex;

                using (var verifyReq = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/api/v1/handshake/verify"))
                {
                    verifyReq.Headers.TryAddWithoutValidation("X-CR-Client", $"ComputerRoom/{clientVersion}");
                    verifyReq.Content = new StringContent(verifyJson, Encoding.UTF8, "application/json");
                    using var verifyResp = await _http.SendAsync(verifyReq, ct);
                    if (!verifyResp.IsSuccessStatusCode)
                    {
                        StatusMessage = $"Remote sidecar agent ({_baseUrl}) handshake rejected (HTTP {(int)verifyResp.StatusCode}) — check Sidecar API Token.";
                        return false;
                    }
                    string body = await verifyResp.Content.ReadAsStringAsync();
                    sessionId = ExtractJsonString(body, "sessionId");
                    serverProofHex = ExtractJsonString(body, "serverProofHex");
                }

                // 4. Verify mutual server proof so MITM cannot spoof the sidecar
                string serverTranscript = $"CR-AGENT-V2-SERVER|{sessionId}|{clientPubB64}|{serverPubB64}|{clientNonce}|{serverNonce}|{tsUnix}";
                byte[] expectedServerProof = HmacSha256(macKey, serverTranscript);
                byte[] providedServerProof = FromHex(serverProofHex);
                if (!FixedTimeEquals(expectedServerProof, providedServerProof))
                {
                    StatusMessage = $"Remote sidecar agent ({_baseUrl}) failed mutual authentication check!";
                    return false;
                }

                _sessionId = sessionId;
                _macKey = macKey;
                _encKey = encKey;
                StatusMessage = $"Remote sidecar agent encrypted session active ({_baseUrl}, X25519+AES-256).";
                return true;
            }
            catch (HttpRequestException)
            {
                StatusMessage = $"Remote sidecar agent ({_baseUrl}) is not running — remote file access is unavailable.";
                return false;
            }
            catch (TaskCanceledException)
            {
                StatusMessage = $"Remote sidecar agent ({_baseUrl}) timed out — remote file access is unavailable.";
                return false;
            }
            catch (Exception ex)
            {
                StatusMessage = $"Remote sidecar handshake error ({_baseUrl}): {ex.Message}";
                return false;
            }
        }

        public async Task<SidecarDirectoryListing> ListDirectoryAsync(string root, string subpath = "", CancellationToken ct = default)
        {
            var result = new SidecarDirectoryListing { Root = root, Subpath = subpath ?? "" };
            if (!IsAuthenticated)
            {
                result.ErrorMessage = "Sidecar session not authenticated.";
                return result;
            }

            try
            {
                string pq = string.IsNullOrWhiteSpace(subpath)
                    ? $"/api/v1/files/{Uri.EscapeDataString(root)}"
                    : $"/api/v1/files/{Uri.EscapeDataString(root)}?subpath={Uri.EscapeDataString(subpath)}";

                using var req = CreateSignedRequest(HttpMethod.Get, pq);
                using var resp = await _http.SendAsync(req, ct);
                string body = await resp.Content.ReadAsStringAsync();
                if (!resp.IsSuccessStatusCode)
                {
                    result.ErrorMessage = $"HTTP {(int)resp.StatusCode}: {ExtractJsonString(body, "error")}";
                    return result;
                }

                result.HostPath = ExtractJsonString(body, "hostPath");
                var subMatch = Regex.Match(body, "\"subdirectories\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                if (subMatch.Success)
                {
                    foreach (Match m in Regex.Matches(subMatch.Groups[1].Value, "\"([^\"]+)\""))
                        result.Subdirectories.Add(UnescapeJson(m.Groups[1].Value));
                }

                var filesMatch = Regex.Match(body, "\"files\"\\s*:\\s*\\[(.*)\\]", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                if (filesMatch.Success)
                {
                    foreach (Match obj in Regex.Matches(filesMatch.Groups[1].Value, "\\{([^\\{\\}]*)\\}"))
                    {
                        string o = obj.Groups[1].Value;
                        var entry = new SidecarFileEntry
                        {
                            Name = ExtractJsonString(o, "name"),
                            RelativePath = ExtractJsonString(o, "relativePath"),
                            HostPath = ExtractJsonString(o, "hostPath"),
                            SizeBytes = ExtractJsonLong(o, "sizeBytes")
                        };
                        if (!string.IsNullOrEmpty(entry.Name))
                            result.Files.Add(entry);
                    }
                }

                result.Success = true;
                return result;
            }
            catch (Exception ex)
            {
                result.ErrorMessage = ex.Message;
                return result;
            }
        }

        public async Task<SidecarTransferResult> DownloadFileAsync(string root, string remoteRelativePath, string localSavePath, bool overwrite = false, CancellationToken ct = default)
        {
            var res = new SidecarTransferResult();
            if (!IsAuthenticated)
            {
                res.ErrorMessage = "Sidecar session not authenticated.";
                return res;
            }
            if (!overwrite && File.Exists(localSavePath))
            {
                res.ErrorMessage = $"Local file already exists: {Path.GetFileName(localSavePath)} (refusing to overwrite).";
                return res;
            }

            string tempPath = localSavePath + ".downloading." + Guid.NewGuid().ToString("N");
            try
            {
                string pq = $"/api/v1/files/{Uri.EscapeDataString(root)}/download?path={Uri.EscapeDataString(remoteRelativePath)}";
                using var req = CreateSignedRequest(HttpMethod.Get, pq);
                using var resp = await _transferHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    string errBody = await resp.Content.ReadAsStringAsync();
                    res.ErrorMessage = $"HTTP {(int)resp.StatusCode}: {ExtractJsonString(errBody, "error")}";
                    return res;
                }

                string dir = Path.GetDirectoryName(localSavePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                using (var netStream = await resp.Content.ReadAsStreamAsync())
                using (var outFs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                {
                    res.BytesTransferred = await DecryptStreamAsync(netStream, outFs, _encKey, _macKey, ct);
                }

                if (overwrite && File.Exists(localSavePath))
                    File.Delete(localSavePath);
                File.Move(tempPath, localSavePath);
                res.HostPath = localSavePath;
                res.Success = true;
                return res;
            }
            catch (Exception ex)
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                res.ErrorMessage = ex.Message;
                return res;
            }
        }

        public async Task<SidecarTransferResult> UploadFileAsync(string root, string remoteRelativePath, string localSourcePath, bool overwrite = false, CancellationToken ct = default)
        {
            var res = new SidecarTransferResult();
            if (!IsAuthenticated)
            {
                res.ErrorMessage = "Sidecar session not authenticated.";
                return res;
            }
            if (!File.Exists(localSourcePath))
            {
                res.ErrorMessage = $"Local file not found: {localSourcePath}";
                return res;
            }

            string tempEnc = Path.Combine(Path.GetTempPath(), "crenc_" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                long plainLen;
                using (var srcFs = new FileStream(localSourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 81920, useAsync: true))
                using (var encFs = new FileStream(tempEnc, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                {
                    plainLen = srcFs.Length;
                    await EncryptStreamAsync(srcFs, encFs, _encKey, _macKey, ct);
                }

                string pq = $"/api/v1/files/{Uri.EscapeDataString(root)}/upload?path={Uri.EscapeDataString(remoteRelativePath)}&overwrite={(overwrite ? "true" : "false")}";
                using var req = CreateSignedRequest(HttpMethod.Put, pq);
                req.Headers.TryAddWithoutValidation("X-CR-Encrypted", "CRENC1");

                using (var encRead = new FileStream(tempEnc, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
                {
                    req.Content = new StreamContent(encRead);
                    req.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
                    using var resp = await _transferHttp.SendAsync(req, ct);
                    string body = await resp.Content.ReadAsStringAsync();
                    if (!resp.IsSuccessStatusCode)
                    {
                        res.ErrorMessage = $"HTTP {(int)resp.StatusCode}: {ExtractJsonString(body, "error")}";
                        return res;
                    }
                    res.HostPath = ExtractJsonString(body, "hostPath");
                    res.Sha256 = ExtractJsonString(body, "sha256");
                    res.BytesTransferred = plainLen;
                    res.Success = true;
                    return res;
                }
            }
            catch (Exception ex)
            {
                res.ErrorMessage = ex.Message;
                return res;
            }
            finally
            {
                try { if (File.Exists(tempEnc)) File.Delete(tempEnc); } catch { }
            }
        }

        private HttpRequestMessage CreateSignedRequest(HttpMethod method, string pathAndQuery)
        {
            long tsUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            string nonce = RandomHex(12);
            string canonical = $"{method.Method.ToUpperInvariant()}|{pathAndQuery}|{tsUnix}|{nonce}";
            string sigHex = ToLowerHex(HmacSha256(_macKey, canonical));

            var req = new HttpRequestMessage(method, _baseUrl + pathAndQuery);
            req.Headers.TryAddWithoutValidation("X-CR-Session", _sessionId);
            req.Headers.TryAddWithoutValidation("X-CR-Timestamp", tsUnix.ToString());
            req.Headers.TryAddWithoutValidation("X-CR-Nonce", nonce);
            req.Headers.TryAddWithoutValidation("X-CR-Signature", sigHex);
            return req;
        }

        // --- Pure-C# RFC 7748 X25519 + HKDF-SHA256 + CRENC1 helpers matching AgentCrypto.cs byte-for-byte ---

        private static readonly BigInteger P25519 = (BigInteger.One << 255) - 19;
        private static readonly BigInteger A24 = new BigInteger(121665);
        private static readonly byte[] X25519BasePoint = CreateBasePoint();

        private static byte[] CreateBasePoint()
        {
            byte[] bp = new byte[32];
            bp[0] = 9;
            return bp;
        }

        private static byte[] DeriveX25519SharedSecret(byte[] localPriv32, byte[] peerPub32)
        {
            if (peerPub32 == null || peerPub32.Length != 32)
                throw new CryptographicException("Invalid X25519 public key length.");
            byte[] shared = X25519ScalarMult(localPriv32, peerPub32);
            bool allZero = true;
            for (int i = 0; i < shared.Length; i++)
                if (shared[i] != 0) { allZero = false; break; }
            if (allZero) throw new CryptographicException("Rejected low-order X25519 public key.");
            return shared;
        }

        private static byte[] X25519ScalarMult(byte[] scalar32, byte[] uCoord32)
        {
            byte[] kBytes = new byte[32];
            Buffer.BlockCopy(scalar32, 0, kBytes, 0, 32);
            kBytes[0] &= 248;
            kBytes[31] &= 127;
            kBytes[31] |= 64;

            byte[] uBytes = new byte[32];
            Buffer.BlockCopy(uCoord32, 0, uBytes, 0, 32);
            uBytes[31] &= 127;

            BigInteger x1 = FromUnsignedLittleEndian(uBytes) % P25519;
            BigInteger x2 = BigInteger.One;
            BigInteger z2 = BigInteger.Zero;
            BigInteger x3 = x1;
            BigInteger z3 = BigInteger.One;
            int swap = 0;

            for (int t = 254; t >= 0; t--)
            {
                int kt = (kBytes[t >> 3] >> (t & 7)) & 1;
                swap ^= kt;
                if (swap != 0)
                {
                    BigInteger tx = x2; x2 = x3; x3 = tx;
                    BigInteger tz = z2; z2 = z3; z3 = tz;
                }
                swap = kt;

                BigInteger a = ModP(x2 + z2);
                BigInteger aa = ModP(a * a);
                BigInteger b = ModP(x2 - z2);
                BigInteger bb = ModP(b * b);
                BigInteger e = ModP(aa - bb);
                BigInteger c = ModP(x3 + z3);
                BigInteger d = ModP(x3 - z3);
                BigInteger da = ModP(d * a);
                BigInteger cb = ModP(c * b);
                BigInteger x3n = ModP(da + cb);
                x3 = ModP(x3n * x3n);
                BigInteger z3n = ModP(da - cb);
                z3 = ModP(x1 * ModP(z3n * z3n));
                x2 = ModP(aa * bb);
                z2 = ModP(e * ModP(aa + ModP(A24 * e)));
            }

            if (swap != 0)
            {
                BigInteger tx = x2; x2 = x3; x3 = tx;
                BigInteger tz = z2; z2 = z3; z3 = tz;
            }

            BigInteger invZ2 = BigInteger.ModPow(z2, P25519 - 2, P25519);
            return ToUnsignedLittleEndian32(ModP(x2 * invZ2));
        }

        private static BigInteger ModP(BigInteger v)
        {
            BigInteger r = v % P25519;
            return r.Sign < 0 ? r + P25519 : r;
        }

        private static BigInteger FromUnsignedLittleEndian(byte[] bytes32)
        {
            byte[] padded = new byte[33];
            Buffer.BlockCopy(bytes32, 0, padded, 0, 32);
            return new BigInteger(padded);
        }

        private static byte[] ToUnsignedLittleEndian32(BigInteger v)
        {
            byte[] raw = v.ToByteArray();
            byte[] dst = new byte[32];
            int copyLen = Math.Min(raw.Length, 32);
            Buffer.BlockCopy(raw, 0, dst, 0, copyLen);
            return dst;
        }

        private static void DeriveSessionKeys(byte[] ecdhShared, string apiToken, string clientNonce, string serverNonce, out byte[] macKey, out byte[] encKey)
        {
            byte[] tokenBytes = Encoding.UTF8.GetBytes(apiToken);
            byte[] ikm = new byte[ecdhShared.Length + tokenBytes.Length];
            Buffer.BlockCopy(ecdhShared, 0, ikm, 0, ecdhShared.Length);
            Buffer.BlockCopy(tokenBytes, 0, ikm, ecdhShared.Length, tokenBytes.Length);

            byte[] salt = Encoding.UTF8.GetBytes($"{clientNonce}|{serverNonce}");
            byte[] prk = HmacSha256(salt, ikm);
            macKey = HkdfExpand(prk, Encoding.UTF8.GetBytes("CR-AGENT-V2-MAC"), 32);
            encKey = HkdfExpand(prk, Encoding.UTF8.GetBytes("CR-AGENT-V2-ENC"), 32);
            Array.Clear(ikm, 0, ikm.Length);
            Array.Clear(prk, 0, prk.Length);
        }

        private static byte[] HkdfExpand(byte[] prk, byte[] info, int length)
        {
            byte[] okm = new byte[length];
            byte[] prev = Array.Empty<byte>();
            int offset = 0;
            byte counter = 1;
            while (offset < length)
            {
                byte[] input = new byte[prev.Length + info.Length + 1];
                Buffer.BlockCopy(prev, 0, input, 0, prev.Length);
                Buffer.BlockCopy(info, 0, input, prev.Length, info.Length);
                input[input.Length - 1] = counter++;
                prev = HmacSha256(prk, input);
                int take = Math.Min(prev.Length, length - offset);
                Buffer.BlockCopy(prev, 0, okm, offset, take);
                offset += take;
            }
            return okm;
        }

        private static async Task EncryptStreamAsync(Stream plaintext, Stream ciphertextOut, byte[] encKey, byte[] macKey, CancellationToken ct)
        {
            await ciphertextOut.WriteAsync(StreamMagic, 0, StreamMagic.Length, ct);
            byte[] plainBuf = new byte[ChunkPlaintextSize];
            byte[] lenBuf = new byte[4];
            byte[] idxBuf = new byte[8];
            byte[] iv = new byte[16];
            ulong chunkIndex = 0;

            using var rng = RandomNumberGenerator.Create();
            using var aes = Aes.Create();
            aes.KeySize = 256;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = encKey;

            while (true)
            {
                int read = await ReadFullChunkAsync(plaintext, plainBuf, ct);
                if (read == 0) break;

                rng.GetBytes(iv);
                aes.IV = iv;

                byte[] cipherBytes;
                using (var ms = new MemoryStream(read + 16))
                using (var enc = aes.CreateEncryptor())
                using (var cs = new CryptoStream(ms, enc, CryptoStreamMode.Write))
                {
                    cs.Write(plainBuf, 0, read);
                    cs.FlushFinalBlock();
                    cipherBytes = ms.ToArray();
                }

                WriteUInt64BE(idxBuf, chunkIndex);
                byte[] tag = ComputeChunkMac(macKey, idxBuf, iv, cipherBytes);
                WriteUInt32BE(lenBuf, (uint)cipherBytes.Length);

                await ciphertextOut.WriteAsync(lenBuf, 0, 4, ct);
                await ciphertextOut.WriteAsync(iv, 0, 16, ct);
                await ciphertextOut.WriteAsync(cipherBytes, 0, cipherBytes.Length, ct);
                await ciphertextOut.WriteAsync(tag, 0, 32, ct);
                chunkIndex++;
            }

            WriteUInt32BE(lenBuf, 0);
            await ciphertextOut.WriteAsync(lenBuf, 0, 4, ct);
            WriteUInt64BE(idxBuf, chunkIndex);
            byte[] eofInput = new byte[11];
            eofInput[0] = (byte)'E'; eofInput[1] = (byte)'O'; eofInput[2] = (byte)'F';
            Buffer.BlockCopy(idxBuf, 0, eofInput, 3, 8);
            byte[] eofTag = HmacSha256(macKey, eofInput);
            await ciphertextOut.WriteAsync(eofTag, 0, 32, ct);
        }

        private static async Task<long> DecryptStreamAsync(Stream ciphertextIn, Stream plaintextOut, byte[] encKey, byte[] macKey, CancellationToken ct)
        {
            byte[] magic = new byte[6];
            await ReadExactAsync(ciphertextIn, magic, ct);
            for (int i = 0; i < 6; i++)
                if (magic[i] != StreamMagic[i]) throw new CryptographicException("Invalid CRENC1 header.");

            byte[] lenBuf = new byte[4];
            byte[] iv = new byte[16];
            byte[] tag = new byte[32];
            byte[] idxBuf = new byte[8];
            ulong chunkIndex = 0;
            long totalPlain = 0;

            using var aes = Aes.Create();
            aes.KeySize = 256;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = encKey;

            while (true)
            {
                await ReadExactAsync(ciphertextIn, lenBuf, ct);
                uint cipherLen = ReadUInt32BE(lenBuf);

                if (cipherLen == 0)
                {
                    await ReadExactAsync(ciphertextIn, tag, ct);
                    WriteUInt64BE(idxBuf, chunkIndex);
                    byte[] eofInput = new byte[11];
                    eofInput[0] = (byte)'E'; eofInput[1] = (byte)'O'; eofInput[2] = (byte)'F';
                    Buffer.BlockCopy(idxBuf, 0, eofInput, 3, 8);
                    byte[] expectedEof = HmacSha256(macKey, eofInput);
                    if (!FixedTimeEquals(tag, expectedEof))
                        throw new CryptographicException("Encrypted stream EOF tag mismatch.");
                    return totalPlain;
                }

                if (cipherLen > ChunkPlaintextSize + 64)
                    throw new CryptographicException($"Invalid chunk size {cipherLen}.");

                await ReadExactAsync(ciphertextIn, iv, ct);
                byte[] cipherBytes = new byte[cipherLen];
                await ReadExactAsync(ciphertextIn, cipherBytes, ct);
                await ReadExactAsync(ciphertextIn, tag, ct);

                WriteUInt64BE(idxBuf, chunkIndex);
                byte[] expectedTag = ComputeChunkMac(macKey, idxBuf, iv, cipherBytes);
                if (!FixedTimeEquals(tag, expectedTag))
                    throw new CryptographicException($"Chunk {chunkIndex} MAC verification failed.");

                aes.IV = iv;
                using var ms = new MemoryStream(cipherBytes);
                using var dec = aes.CreateDecryptor();
                using var cs = new CryptoStream(ms, dec, CryptoStreamMode.Read);
                byte[] plainBuf = new byte[ChunkPlaintextSize + 32];
                int n;
                while ((n = cs.Read(plainBuf, 0, plainBuf.Length)) > 0)
                {
                    totalPlain += n;
                    await plaintextOut.WriteAsync(plainBuf, 0, n, ct);
                }
                chunkIndex++;
            }
        }

        private static byte[] ComputeChunkMac(byte[] macKey, byte[] idx8, byte[] iv16, byte[] cipher)
        {
            byte[] buf = new byte[24 + cipher.Length];
            Buffer.BlockCopy(idx8, 0, buf, 0, 8);
            Buffer.BlockCopy(iv16, 0, buf, 8, 16);
            Buffer.BlockCopy(cipher, 0, buf, 24, cipher.Length);
            return HmacSha256(macKey, buf);
        }

        private static byte[] HmacSha256(byte[] key, byte[] data)
        {
            using var hmac = new HMACSHA256(key);
            return hmac.ComputeHash(data);
        }

        private static byte[] HmacSha256(byte[] key, string text) => HmacSha256(key, Encoding.UTF8.GetBytes(text));

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        private static byte[] Pad32(byte[] src)
        {
            if (src.Length == 32) return src;
            byte[] dst = new byte[32];
            if (src.Length < 32) Buffer.BlockCopy(src, 0, dst, 32 - src.Length, src.Length);
            else Buffer.BlockCopy(src, src.Length - 32, dst, 0, 32);
            return dst;
        }

        private static void WriteUInt32BE(byte[] b, uint v)
        {
            b[0] = (byte)(v >> 24); b[1] = (byte)(v >> 16); b[2] = (byte)(v >> 8); b[3] = (byte)v;
        }

        private static uint ReadUInt32BE(byte[] b) =>
            ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];

        private static void WriteUInt64BE(byte[] b, ulong v)
        {
            b[0] = (byte)(v >> 56); b[1] = (byte)(v >> 48); b[2] = (byte)(v >> 40); b[3] = (byte)(v >> 32);
            b[4] = (byte)(v >> 24); b[5] = (byte)(v >> 16); b[6] = (byte)(v >> 8); b[7] = (byte)v;
        }

        private static async Task<int> ReadFullChunkAsync(Stream s, byte[] buf, CancellationToken ct)
        {
            int total = 0;
            while (total < buf.Length)
            {
                int n = await s.ReadAsync(buf, total, buf.Length - total, ct);
                if (n == 0) break;
                total += n;
            }
            return total;
        }

        private static async Task ReadExactAsync(Stream s, byte[] buf, CancellationToken ct)
        {
            int total = 0;
            while (total < buf.Length)
            {
                int n = await s.ReadAsync(buf, total, buf.Length - total, ct);
                if (n == 0) throw new EndOfStreamException("Unexpected end of CRENC1 stream.");
                total += n;
            }
        }

        private static string RandomHex(int byteLen)
        {
            byte[] b = new byte[byteLen];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            return ToLowerHex(b);
        }

        private static string ToLowerHex(byte[] bytes) =>
            BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();

        private static byte[] FromHex(string hex)
        {
            if (string.IsNullOrEmpty(hex) || (hex.Length % 2) != 0) return Array.Empty<byte>();
            byte[] b = new byte[hex.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return b;
        }

        private static string EscapeJson(string s) =>
            (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");

        private static string UnescapeJson(string s) =>
            (s ?? "").Replace("\\\\", "\\").Replace("\\\"", "\"");

        private static string ExtractJsonString(string json, string field)
        {
            if (string.IsNullOrEmpty(json)) return "";
            var m = Regex.Match(json, $"\"{field}\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase);
            return m.Success ? UnescapeJson(m.Groups[1].Value) : "";
        }

        private static long ExtractJsonLong(string json, string field)
        {
            if (string.IsNullOrEmpty(json)) return 0;
            var m = Regex.Match(json, $"\"{field}\"\\s*:\\s*(\\d+)", RegexOptions.IgnoreCase);
            return m.Success && long.TryParse(m.Groups[1].Value, out long v) ? v : 0;
        }
    }
}
