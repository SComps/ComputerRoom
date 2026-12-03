using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace ComputerRoom.Agent;

/// <summary>
/// Cross-platform cryptographic primitives shared between ComputerRoom.Agent (.NET 10)
/// and the Unity client (Mono / IL2CPP / netstandard2.1):
///   - Ephemeral X25519 (RFC 7748 Curve25519) ECDH key agreement in pure C# (zero OS/Mono dependencies)
///   - HKDF-SHA256 (RFC 5869) deriving separate macKey (32B) and encKey (32B)
///   - Chunked AES-256-CBC + Encrypt-then-MAC (HMAC-SHA256) streaming cipher
/// </summary>
public static class AgentCrypto
{
    public const int ChunkPlaintextSize = 64 * 1024; // 64 KiB per chunk
    private static readonly byte[] StreamMagic = Encoding.ASCII.GetBytes("CRENC1"); // 6 bytes
    private static readonly BigInteger P25519 = (BigInteger.One << 255) - 19;
    private static readonly BigInteger A24 = new BigInteger(121665);
    private static readonly byte[] X25519BasePoint = CreateBasePoint();

    private static byte[] CreateBasePoint()
    {
        byte[] bp = new byte[32];
        bp[0] = 9;
        return bp;
    }

    public static (byte[] privateKey32, byte[] publicKey32) CreateEphemeralX25519()
    {
        byte[] priv = RandomNumberGenerator.GetBytes(32);
        byte[] pub = X25519ScalarMult(priv, X25519BasePoint);
        return (priv, pub);
    }

    public static byte[] DeriveX25519SharedSecret(byte[] localPrivateKey32, byte[] peerPublicKey32)
    {
        if (localPrivateKey32 == null || localPrivateKey32.Length != 32)
            throw new CryptographicException("Invalid X25519 private key length.");
        if (peerPublicKey32 == null || peerPublicKey32.Length != 32)
            throw new CryptographicException("Invalid X25519 public key length (expected 32 bytes).");

        byte[] shared = X25519ScalarMult(localPrivateKey32, peerPublicKey32);
        bool allZero = true;
        for (int i = 0; i < shared.Length; i++)
            if (shared[i] != 0) { allZero = false; break; }
        if (allZero)
            throw new CryptographicException("Rejected low-order X25519 public key.");
        return shared;
    }

    /// <summary>
    /// RFC 7748 Section 5 X25519 Montgomery ladder over GF(2^255 - 19).
    /// </summary>
    public static byte[] X25519ScalarMult(byte[] scalar32, byte[] uCoord32)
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
                (x2, x3) = (x3, x2);
                (z2, z3) = (z3, z2);
            }
            swap = kt;

            BigInteger a = Mod(x2 + z2);
            BigInteger aa = Mod(a * a);
            BigInteger b = Mod(x2 - z2);
            BigInteger bb = Mod(b * b);
            BigInteger e = Mod(aa - bb);
            BigInteger c = Mod(x3 + z3);
            BigInteger d = Mod(x3 - z3);
            BigInteger da = Mod(d * a);
            BigInteger cb = Mod(c * b);
            BigInteger x3n = Mod(da + cb);
            x3 = Mod(x3n * x3n);
            BigInteger z3n = Mod(da - cb);
            z3 = Mod(x1 * Mod(z3n * z3n));
            x2 = Mod(aa * bb);
            z2 = Mod(e * Mod(aa + Mod(A24 * e)));
        }

        if (swap != 0)
        {
            (x2, x3) = (x3, x2);
            (z2, z3) = (z3, z2);
        }

        BigInteger invZ2 = BigInteger.ModPow(z2, P25519 - 2, P25519);
        BigInteger result = Mod(x2 * invZ2);
        return ToUnsignedLittleEndian32(result);
    }

    private static BigInteger Mod(BigInteger v)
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

    /// <summary>
    /// Derives independent 32-byte macKey and 32-byte encKey via HKDF-SHA256 bound to
    /// the ECDH shared secret, shared ApiToken, and both nonces.
    /// </summary>
    public static (byte[] macKey, byte[] encKey) DeriveSessionKeys(
        byte[] ecdhSharedSecret,
        string apiToken,
        string clientNonce,
        string serverNonce)
    {
        byte[] tokenBytes = Encoding.UTF8.GetBytes(apiToken);
        byte[] ikm = new byte[ecdhSharedSecret.Length + tokenBytes.Length];
        Buffer.BlockCopy(ecdhSharedSecret, 0, ikm, 0, ecdhSharedSecret.Length);
        Buffer.BlockCopy(tokenBytes, 0, ikm, ecdhSharedSecret.Length, tokenBytes.Length);

        byte[] salt = Encoding.UTF8.GetBytes($"{clientNonce}|{serverNonce}");
        byte[] prk = HmacSha256(salt, ikm);

        byte[] macKey = HkdfExpand(prk, Encoding.UTF8.GetBytes("CR-AGENT-V2-MAC"), 32);
        byte[] encKey = HkdfExpand(prk, Encoding.UTF8.GetBytes("CR-AGENT-V2-ENC"), 32);

        CryptographicOperations.ZeroMemory(ikm);
        CryptographicOperations.ZeroMemory(prk);
        return (macKey, encKey);
    }

    public static byte[] HmacSha256(byte[] key, byte[] data)
    {
        using var hmac = new HMACSHA256(key);
        return hmac.ComputeHash(data);
    }

    public static byte[] HmacSha256(byte[] key, string text) =>
        HmacSha256(key, Encoding.UTF8.GetBytes(text));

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

    /// <summary>
    /// Encrypts <paramref name="plaintext"/> to <paramref name="ciphertextOut"/> in 64 KiB
    /// AES-256-CBC + Encrypt-then-MAC (HMAC-SHA256) authenticated chunks.
    /// Wire format:
    ///   "CRENC1" (6 bytes)
    ///   Repeated chunks: [uint32 cipherLen (BE)][16B IV][cipherLen bytes ciphertext][32B HMAC-SHA256(macKey, chunkIndex(BE8) || IV || ciphertext)]
    ///   Terminator chunk: [uint32 0 (BE)][32B HMAC-SHA256(macKey, "EOF" || chunkCount(BE8))]
    /// </summary>
    public static async Task EncryptStreamAsync(
        Stream plaintext,
        Stream ciphertextOut,
        byte[] encKey,
        byte[] macKey,
        CancellationToken ct = default)
    {
        await ciphertextOut.WriteAsync(StreamMagic, ct);

        byte[] plainBuf = new byte[ChunkPlaintextSize];
        byte[] lenBuf = new byte[4];
        byte[] idxBuf = new byte[8];
        ulong chunkIndex = 0;

        using var aes = Aes.Create();
        aes.KeySize = 256;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.Key = encKey;

        while (true)
        {
            int read = await ReadFullChunkAsync(plaintext, plainBuf, ct);
            if (read == 0) break;

            byte[] iv = RandomNumberGenerator.GetBytes(16);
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

            BinaryPrimitives.WriteUInt64BigEndian(idxBuf, chunkIndex);
            byte[] tag = ComputeChunkMac(macKey, idxBuf, iv, cipherBytes);

            BinaryPrimitives.WriteUInt32BigEndian(lenBuf, (uint)cipherBytes.Length);
            await ciphertextOut.WriteAsync(lenBuf, ct);
            await ciphertextOut.WriteAsync(iv, ct);
            await ciphertextOut.WriteAsync(cipherBytes, ct);
            await ciphertextOut.WriteAsync(tag, ct);

            chunkIndex++;
        }

        // Write authenticated EOF terminator so truncation is impossible to miss
        BinaryPrimitives.WriteUInt32BigEndian(lenBuf, 0);
        await ciphertextOut.WriteAsync(lenBuf, ct);
        BinaryPrimitives.WriteUInt64BigEndian(idxBuf, chunkIndex);
        byte[] eofInput = new byte[3 + 8];
        eofInput[0] = (byte)'E'; eofInput[1] = (byte)'O'; eofInput[2] = (byte)'F';
        Buffer.BlockCopy(idxBuf, 0, eofInput, 3, 8);
        byte[] eofTag = HmacSha256(macKey, eofInput);
        await ciphertextOut.WriteAsync(eofTag, ct);
    }

    public static async Task<long> DecryptStreamAsync(
        Stream ciphertextIn,
        Stream plaintextOut,
        byte[] encKey,
        byte[] macKey,
        long maxPlaintextBytes,
        IncrementalHash? sha256Hasher = null,
        CancellationToken ct = default)
    {
        byte[] magic = new byte[6];
        await ReadExactAsync(ciphertextIn, magic, ct);
        if (!magic.SequenceEqual(StreamMagic))
            throw new CryptographicException("Invalid encrypted stream header (expected CRENC1).");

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
            uint cipherLen = BinaryPrimitives.ReadUInt32BigEndian(lenBuf);

            if (cipherLen == 0)
            {
                await ReadExactAsync(ciphertextIn, tag, ct);
                BinaryPrimitives.WriteUInt64BigEndian(idxBuf, chunkIndex);
                byte[] eofInput = new byte[3 + 8];
                eofInput[0] = (byte)'E'; eofInput[1] = (byte)'O'; eofInput[2] = (byte)'F';
                Buffer.BlockCopy(idxBuf, 0, eofInput, 3, 8);
                byte[] expectedEof = HmacSha256(macKey, eofInput);
                if (!CryptographicOperations.FixedTimeEquals(tag, expectedEof))
                    throw new CryptographicException("Encrypted stream EOF tag mismatch.");
                return totalPlain;
            }

            if (cipherLen > ChunkPlaintextSize + 64)
                throw new CryptographicException($"Encrypted chunk length {cipherLen} exceeds maximum.");

            await ReadExactAsync(ciphertextIn, iv, ct);
            byte[] cipherBytes = new byte[cipherLen];
            await ReadExactAsync(ciphertextIn, cipherBytes, ct);
            await ReadExactAsync(ciphertextIn, tag, ct);

            BinaryPrimitives.WriteUInt64BigEndian(idxBuf, chunkIndex);
            byte[] expectedTag = ComputeChunkMac(macKey, idxBuf, iv, cipherBytes);
            if (!CryptographicOperations.FixedTimeEquals(tag, expectedTag))
                throw new CryptographicException($"Chunk {chunkIndex} authentication tag mismatch.");

            aes.IV = iv;
            using var ms = new MemoryStream(cipherBytes);
            using var dec = aes.CreateDecryptor();
            using var cs = new CryptoStream(ms, dec, CryptoStreamMode.Read);
            byte[] plainBuf = new byte[ChunkPlaintextSize + 32];
            int plainRead;
            while ((plainRead = cs.Read(plainBuf, 0, plainBuf.Length)) > 0)
            {
                totalPlain += plainRead;
                if (totalPlain > maxPlaintextBytes)
                    throw new InvalidOperationException("Decrypted payload exceeds MaxUploadBytes.");
                await plaintextOut.WriteAsync(plainBuf.AsMemory(0, plainRead), ct);
                sha256Hasher?.AppendData(plainBuf, 0, plainRead);
            }

            chunkIndex++;
        }
    }

    private static byte[] ComputeChunkMac(byte[] macKey, byte[] idx8, byte[] iv16, byte[] cipher)
    {
        using var hmac = new HMACSHA256(macKey);
        byte[] buf = new byte[8 + 16 + cipher.Length];
        Buffer.BlockCopy(idx8, 0, buf, 0, 8);
        Buffer.BlockCopy(iv16, 0, buf, 8, 16);
        Buffer.BlockCopy(cipher, 0, buf, 24, cipher.Length);
        return hmac.ComputeHash(buf);
    }

    private static byte[] Pad32(byte[] src)
    {
        if (src.Length == 32) return src;
        byte[] dst = new byte[32];
        if (src.Length < 32)
            Buffer.BlockCopy(src, 0, dst, 32 - src.Length, src.Length);
        else
            Buffer.BlockCopy(src, src.Length - 32, dst, 0, 32);
        return dst;
    }

    private static async Task<int> ReadFullChunkAsync(Stream s, byte[] buf, CancellationToken ct)
    {
        int total = 0;
        while (total < buf.Length)
        {
            int n = await s.ReadAsync(buf.AsMemory(total, buf.Length - total), ct);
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
            int n = await s.ReadAsync(buf.AsMemory(total, buf.Length - total), ct);
            if (n == 0) throw new EndOfStreamException("Unexpected end of encrypted stream.");
            total += n;
        }
    }
}
