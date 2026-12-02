using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using ComputerRoom.Agent;

string configPath = Path.Combine(AppContext.BaseDirectory, "agent.config.json");
string? cliBind = null;
int? cliPort = null;

for (int i = 0; i < args.Length; i++)
{
    if ((args[i] == "--config" || args[i] == "-c") && i + 1 < args.Length)
    {
        configPath = args[++i];
    }
    else if ((args[i] == "--bind" || args[i] == "-b") && i + 1 < args.Length)
    {
        cliBind = args[++i];
    }
    else if ((args[i] == "--port" || args[i] == "-p") && i + 1 < args.Length && int.TryParse(args[i + 1], out int parsedPort))
    {
        cliPort = parsedPort;
        i++;
    }
    else if (i == 0 && !args[i].StartsWith("-"))
    {
        configPath = args[i];
    }
}

var config = AgentConfig.Load(configPath);
if (!string.IsNullOrWhiteSpace(cliBind)) config.BindAddress = cliBind.Trim();
if (cliPort.HasValue && cliPort.Value > 0 && cliPort.Value <= 65535) config.Port = cliPort.Value;
if (config.Port <= 0 || config.Port > 65535) config.Port = 8039;

if (!config.IsTokenConfigured)
{
    Console.Error.WriteLine("[ComputerRoom.Agent] WARNING: ApiToken is missing, too short (<16 chars), or still the placeholder. All file endpoints will return 503 until a strong ApiToken is configured.");
}

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(k =>
{
    k.Limits.MaxRequestBodySize = config.MaxUploadBytes;

    string bind = (config.BindAddress ?? "127.0.0.1").Trim();
    if (bind == "*" || bind == "0.0.0.0")
    {
        k.ListenAnyIP(config.Port);
    }
    else if (bind.Equals("localhost", StringComparison.OrdinalIgnoreCase))
    {
        k.ListenLocalhost(config.Port);
    }
    else if (IPAddress.TryParse(bind.Trim('[', ']'), out var ip))
    {
        k.Listen(ip, config.Port);
    }
    else
    {
        throw new InvalidOperationException($"Invalid BindAddress '{bind}'. Specify an IP address (e.g. 127.0.0.1, 0.0.0.0, 192.168.1.50, ::) or 'localhost'.");
    }
});

Console.WriteLine($"[ComputerRoom.Agent] Binding to {config.BindAddress}:{config.Port}");

var app = builder.Build();
var security = new AgentSecurityManager();

// 1. Strict IP allowlist + brute-force lockout + per-request HMAC session validation
app.Use(async (ctx, next) =>
{
    var remoteIp = ctx.Connection.RemoteIpAddress;
    if (!AgentSecurityManager.IsIpAllowed(remoteIp, config.AllowedClientIps))
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        await ctx.Response.WriteAsJsonAsync(new { error = "Client IP not authorized." });
        return;
    }

    string ipKey = AgentSecurityManager.NormalizeIp(remoteIp);
    if (security.IsLockedOut(ipKey, out var lockRem))
    {
        ctx.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await ctx.Response.WriteAsJsonAsync(new { error = $"Too many failed handshakes. Retry in {(int)lockRem.TotalSeconds}s." });
        return;
    }

    string path = ctx.Request.Path.Value ?? "";
    if (path.Equals("/api/v1/health", StringComparison.OrdinalIgnoreCase))
    {
        await next();
        return;
    }

    if (!config.IsTokenConfigured)
    {
        ctx.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await ctx.Response.WriteAsJsonAsync(new { error = "Agent ApiToken is not configured (must be >= 16 characters)." });
        return;
    }

    // Handshake endpoints require ComputerRoom client header and verify via HMAC-SHA256
    if (path.Equals("/api/v1/handshake/init", StringComparison.OrdinalIgnoreCase) ||
        path.Equals("/api/v1/handshake/verify", StringComparison.OrdinalIgnoreCase))
    {
        string clientHdr = ctx.Request.Headers["X-CR-Client"].ToString();
        if (!clientHdr.StartsWith("ComputerRoom/", StringComparison.OrdinalIgnoreCase))
        {
            security.RecordFailure(ipKey);
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(new { error = "Unsupported client." });
            return;
        }
        await next();
        return;
    }

    // All other /api/v1/* endpoints require a valid signed ephemeral session
    string sessionId = ctx.Request.Headers["X-CR-Session"].ToString();
    string tsHdr = ctx.Request.Headers["X-CR-Timestamp"].ToString();
    string nonceHdr = ctx.Request.Headers["X-CR-Nonce"].ToString();
    string sigHdr = ctx.Request.Headers["X-CR-Signature"].ToString();
    string pathAndQuery = (ctx.Request.Path.Value ?? "") + (ctx.Request.QueryString.Value ?? "");

    if (!security.TryValidateSignedRequest(ipKey, ctx.Request.Method, pathAndQuery, sessionId, tsHdr, nonceHdr, sigHdr, out var activeSession, out string authErr))
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await ctx.Response.WriteAsJsonAsync(new { error = authErr });
        return;
    }

    ctx.Items["CRSession"] = activeSession;
    await next();
});

app.MapGet("/api/v1/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/api/v1/handshake/init", (HttpContext ctx, HandshakeInitRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.ClientNonce) || req.ClientNonce.Length < 16 || req.ClientNonce.Length > 128)
        return Results.BadRequest(new { error = "Invalid ClientNonce." });

    string ipKey = AgentSecurityManager.NormalizeIp(ctx.Connection.RemoteIpAddress);
    if (!security.TryCreateChallenge(ipKey, req.ClientNonce.Trim(), req.ClientPublicKeyBase64, out var resp, out string err))
        return Results.BadRequest(new { error = err });

    return Results.Ok(resp);
});

app.MapPost("/api/v1/handshake/verify", (HttpContext ctx, HandshakeVerifyRequest req) =>
{
    string ipKey = AgentSecurityManager.NormalizeIp(ctx.Connection.RemoteIpAddress);
    if (!security.TryVerifyChallenge(ipKey, config.ApiToken, req, out var resp, out string err))
        return Results.Json(new { error = err }, statusCode: StatusCodes.Status401Unauthorized);

    return Results.Ok(resp);
});

app.MapGet("/api/v1/info", () =>
{
    string osPlatform = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
        ? "Windows"
        : (RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "macOS" : "Linux");

    return Results.Ok(new AgentInfoResponse
    {
        OsPlatform = osPlatform,
        MaxUploadBytes = config.MaxUploadBytes,
        Roots = config.Roots
    });
});

app.MapGet("/api/v1/files/{root}", (string root, string? subpath) =>
{
    if (!config.TryResolveSafePath(root, subpath, requireAuthorizedFileExtension: false, out string targetDir, out string rootFull, out string err))
        return Results.Json(new { error = err }, statusCode: StatusCodes.Status403Forbidden);

    if (!Directory.Exists(targetDir))
        return Results.NotFound(new { error = $"Directory not found: {subpath}" });

    var subdirs = Directory.GetDirectories(targetDir)
        .Where(d => config.AllowSymlinks || (new DirectoryInfo(d).Attributes & FileAttributes.ReparsePoint) == 0)
        .Select(Path.GetFileName)
        .Where(n => !string.IsNullOrEmpty(n) && !n!.StartsWith("."))
        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
        .Cast<string>()
        .ToList();

    var files = Directory.GetFiles(targetDir)
        .Where(f => AgentConfig.IsAuthorizedFileExtension(root, f))
        .Where(f => config.AllowSymlinks || (new FileInfo(f).Attributes & FileAttributes.ReparsePoint) == 0)
        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
        .Select(f =>
        {
            var fi = new FileInfo(f);
            string rel = Path.GetRelativePath(rootFull, fi.FullName).Replace('\\', '/');
            return new AgentFileEntry
            {
                Name = fi.Name,
                RelativePath = rel,
                HostPath = fi.FullName,
                SizeBytes = fi.Length,
                LastModifiedUtc = fi.LastWriteTimeUtc
            };
        })
        .ToList();

    return Results.Ok(new DirectoryListResponse
    {
        Root = root,
        Subpath = (subpath ?? "").Trim().Replace('\\', '/'),
        HostPath = targetDir,
        Subdirectories = subdirs,
        Files = files
    });
});

app.MapGet("/api/v1/files/{root}/download", async (HttpContext ctx, string root, string path, CancellationToken ct) =>
{
    if (!config.TryResolveSafePath(root, path, requireAuthorizedFileExtension: true, out string fullPath, out _, out string err))
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        await ctx.Response.WriteAsJsonAsync(new { error = err }, ct);
        return;
    }

    if (!File.Exists(fullPath))
    {
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        await ctx.Response.WriteAsJsonAsync(new { error = "File not found." }, ct);
        return;
    }

    var sess = (ActiveSessionInfo)ctx.Items["CRSession"]!;
    ctx.Response.StatusCode = StatusCodes.Status200OK;
    ctx.Response.ContentType = "application/octet-stream";
    ctx.Response.Headers["X-CR-Encrypted"] = "CRENC1";

    using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 81920, useAsync: true);
    await AgentCrypto.EncryptStreamAsync(fs, ctx.Response.Body, sess.EncKey, sess.MacKey, ct);
});

app.MapPut("/api/v1/files/{root}/upload", async (HttpContext ctx, string root, string path, bool? overwrite, CancellationToken ct) =>
{
    if (!AgentConfig.IsWritableRoot(root))
        return Results.Json(new { error = $"Uploads are not permitted for root '{root}'." }, statusCode: StatusCodes.Status403Forbidden);

    if (!config.TryResolveSafePath(root, path, requireAuthorizedFileExtension: true, out string fullPath, out string rootFull, out string err))
        return Results.Json(new { error = err }, statusCode: StatusCodes.Status403Forbidden);

    bool allowOverwrite = overwrite ?? false;
    if (!allowOverwrite && File.Exists(fullPath))
        return Results.Conflict(new { error = $"File already exists: {path}. Refusing to overwrite." });

    if (!string.Equals(ctx.Request.Headers["X-CR-Encrypted"].ToString(), "CRENC1", StringComparison.Ordinal))
        return Results.BadRequest(new { error = "Encrypted CRENC1 payload required." });

    string? parentDir = Path.GetDirectoryName(fullPath);
    if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
        Directory.CreateDirectory(parentDir);

    var sess = (ActiveSessionInfo)ctx.Items["CRSession"]!;
    string tempPath = fullPath + ".uploading." + Guid.NewGuid().ToString("N");
    long totalBytes;
    string shaHex;

    try
    {
        using (var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            totalBytes = await AgentCrypto.DecryptStreamAsync(
                ctx.Request.Body, fs, sess.EncKey, sess.MacKey, config.MaxUploadBytes, hasher, ct);
            shaHex = Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
        }

        File.Move(tempPath, fullPath, overwrite: allowOverwrite);
    }
    catch (CryptographicException cex)
    {
        try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        return Results.BadRequest(new { error = $"Decryption/MAC failed: {cex.Message}" });
    }
    catch
    {
        try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        throw;
    }

    return Results.Ok(new UploadResultResponse
    {
        Root = root,
        RelativePath = Path.GetRelativePath(rootFull, fullPath).Replace('\\', '/'),
        HostPath = fullPath,
        SizeBytes = totalBytes,
        Sha256 = shaHex
    });
});

app.MapGet("/api/v1/files/{root}/tail", async (string root, string path, long? offset, int? maxBytes, CancellationToken ct) =>
{
    if (!config.TryResolveSafePath(root, path, requireAuthorizedFileExtension: true, out string fullPath, out _, out string err))
        return Results.Json(new { error = err }, statusCode: StatusCodes.Status403Forbidden);

    if (!File.Exists(fullPath))
        return Results.NotFound(new { error = "File not found." });

    long reqOffset = Math.Max(0, offset ?? 0);
    int limit = Math.Clamp(maxBytes ?? 65536, 1024, 1024 * 1024);

    using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
    long fileLen = fs.Length;
    bool truncated = reqOffset > fileLen;
    long readFrom = truncated ? 0 : reqOffset;
    int toRead = (int)Math.Min(limit, Math.Max(0, fileLen - readFrom));

    byte[] buf = new byte[toRead];
    int got = 0;
    if (toRead > 0)
    {
        fs.Seek(readFrom, SeekOrigin.Begin);
        got = await fs.ReadAsync(buf.AsMemory(0, toRead), ct);
    }

    return Results.Ok(new FileTailResponse
    {
        HostPath = fullPath,
        RequestedOffset = reqOffset,
        NextOffset = readFrom + got,
        FileLength = fileLen,
        Truncated = truncated,
        DataBase64 = got > 0 ? Convert.ToBase64String(buf, 0, got) : ""
    });
});

app.MapPost("/api/v1/files/{root}/mkdir", (string root, string path) =>
{
    if (!AgentConfig.IsWritableRoot(root))
        return Results.Json(new { error = $"Directory creation is not permitted for root '{root}'." }, statusCode: StatusCodes.Status403Forbidden);

    if (!config.TryResolveSafePath(root, path, requireAuthorizedFileExtension: false, out string fullPath, out _, out string err))
        return Results.Json(new { error = err }, statusCode: StatusCodes.Status403Forbidden);

    if (Directory.Exists(fullPath))
        return Results.Conflict(new { error = "Directory already exists." });

    Directory.CreateDirectory(fullPath);
    return Results.Ok(new { created = fullPath });
});

app.Run();
