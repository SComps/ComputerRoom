using System.Text.Json;

namespace ComputerRoom.Agent;

public sealed class AgentConfig
{
    /// <summary>
    /// Network interface IP to bind to: "127.0.0.1" (loopback default — safest),
    /// "0.0.0.0" (all IPv4), "::" (all IPv6/dual-stack), or a specific LAN IP such as "192.168.1.50".
    /// </summary>
    public string BindAddress { get; set; } = "127.0.0.1";

    /// <summary>
    /// TCP port to listen on (default: 8039).
    /// </summary>
    public int Port { get; set; } = 8039;

    /// <summary>
    /// Required Bearer / HMAC secret. Agent refuses to serve file endpoints if unset or left as placeholder.
    /// </summary>
    public string ApiToken { get; set; } = "";

    /// <summary>
    /// Strictly allowed client IPs or CIDR ranges (e.g. "127.0.0.1", "::1", "192.168.1.42", "192.168.1.0/24").
    /// Defaults to loopback-only so the agent never opens to arbitrary hosts by accident.
    /// </summary>
    public List<string> AllowedClientIps { get; set; } = new() { "127.0.0.1", "::1" };

    public long MaxUploadBytes { get; set; } = 512L * 1024 * 1024; // 512 MiB default
    public bool AllowSymlinks { get; set; } = false;
    public Dictionary<string, string> Roots { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Strictly authorized root names and their allowed file extensions.
    /// DASD is intentionally excluded: live mainframe DASD must never be backed up or transferred via sidecar.
    /// </summary>
    private static readonly Dictionary<string, HashSet<string>> AuthorizedRootExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["tapes"]     = new(StringComparer.OrdinalIgnoreCase) { ".aws", ".het" },
            ["cards"]     = new(StringComparer.OrdinalIgnoreCase) { ".jcl", ".txt", ".crd", ".card", ".ebcdic", ".ebc", ".deck", ".job" },
            ["punch"]     = new(StringComparer.OrdinalIgnoreCase) { ".pch", ".txt", ".crd", ".card", ".ebcdic", ".ebc", ".deck" },
            ["printouts"] = new(StringComparer.OrdinalIgnoreCase) { ".txt", ".prt", ".log", ".out", ".pdf" },
            ["prt3800"]   = new(StringComparer.OrdinalIgnoreCase) { ".pdf" },
            ["overlays"]  = new(StringComparer.OrdinalIgnoreCase) { ".pbm" },
            ["diskettes"] = new(StringComparer.OrdinalIgnoreCase) { ".d3540", ".img", ".lst", ".txt" }
        };

    /// <summary>
    /// Roots that permit client uploads / mkdir. Printouts and prt3800 are strictly read/tail-only.
    /// </summary>
    private static readonly HashSet<string> WritableRoots =
        new(StringComparer.OrdinalIgnoreCase) { "tapes", "cards", "punch", "diskettes", "overlays" };

    public bool IsTokenConfigured =>
        !string.IsNullOrWhiteSpace(ApiToken) &&
        !ApiToken.StartsWith("CHANGE-ME", StringComparison.OrdinalIgnoreCase) &&
        ApiToken.Length >= 16;

    public static bool IsAuthorizedRootName(string? rootName) =>
        !string.IsNullOrWhiteSpace(rootName) && AuthorizedRootExtensions.ContainsKey(rootName.Trim());

    public static bool IsWritableRoot(string? rootName) =>
        !string.IsNullOrWhiteSpace(rootName) && WritableRoots.Contains(rootName.Trim());

    public static bool IsAuthorizedFileExtension(string rootName, string filePath)
    {
        if (!AuthorizedRootExtensions.TryGetValue(rootName.Trim(), out var allowed))
            return false;
        string ext = Path.GetExtension(filePath);
        return !string.IsNullOrEmpty(ext) && allowed.Contains(ext);
    }

    public static AgentConfig Load(string configPath)
    {
        if (!File.Exists(configPath))
        {
            throw new FileNotFoundException(
                $"Configuration file not found: {configPath}. Copy agent.config.example.json to agent.config.json and set ApiToken and Roots.");
        }

        string json = File.ReadAllText(configPath);
        var cfg = JsonSerializer.Deserialize<AgentConfig>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? new AgentConfig();

        // Filter Roots strictly to the authorized root types (explicitly drops 'dasd' or arbitrary paths)
        var filtered = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in cfg.Roots)
        {
            if (IsAuthorizedRootName(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
                filtered[kv.Key.Trim().ToLowerInvariant()] = kv.Value.Trim();
            else
                Console.Error.WriteLine($"[ComputerRoom.Agent] Ignoring unauthorized root '{kv.Key}' in config.");
        }
        cfg.Roots = filtered;
        return cfg;
    }

    /// <summary>
    /// Safely resolves a relative path inside an authorized root, blocking:
    ///   - Unauthorized roots (including DASD)
    ///   - Directory traversal (..) or absolute paths escaping the root
    ///   - Symlinks / reparse points (unless AllowSymlinks is explicitly enabled, and even then target must stay inside root)
    ///   - Unauthorized file extensions when <paramref name="requireAuthorizedFileExtension"/> is true
    /// </summary>
    public bool TryResolveSafePath(
        string rootName,
        string? relativePath,
        bool requireAuthorizedFileExtension,
        out string fullPath,
        out string rootFullPath,
        out string error)
    {
        fullPath = "";
        rootFullPath = "";
        error = "";

        if (!IsAuthorizedRootName(rootName))
        {
            error = $"Root '{rootName}' is not authorized (only tapes, cards, punch, and printouts are permitted).";
            return false;
        }

        if (!Roots.TryGetValue(rootName.Trim(), out string? configuredRoot) || string.IsNullOrWhiteSpace(configuredRoot))
        {
            error = $"Root '{rootName}' is not configured on this host.";
            return false;
        }

        string relRaw = (relativePath ?? "").Trim();
        if (relRaw.Contains('\0'))
        {
            error = "Invalid null byte in path.";
            return false;
        }

        // Reject absolute paths (Unix '/' or Windows 'C:\' / '\\server\share')
        if (Path.IsPathRooted(relRaw) || relRaw.StartsWith("/") || relRaw.StartsWith("\\"))
        {
            error = "Absolute paths are forbidden. Provide a path relative to the configured root.";
            return false;
        }

        try
        {
            rootFullPath = Path.GetFullPath(configuredRoot);
            string combined = string.IsNullOrEmpty(relRaw)
                ? rootFullPath
                : Path.GetFullPath(Path.Combine(rootFullPath, relRaw));

            if (!IsInsideRoot(combined, rootFullPath))
            {
                error = "Path escapes configured root directory.";
                return false;
            }

            // Symlink / reparse-point defense: walk existing path segments and reject links pointing outside root
            if (!VerifyNoUnsafeSymlinks(combined, rootFullPath, out string symErr))
            {
                error = symErr;
                return false;
            }

            if (requireAuthorizedFileExtension && !IsAuthorizedFileExtension(rootName, combined))
            {
                error = $"File extension '{Path.GetExtension(combined)}' is not authorized for root '{rootName}'.";
                return false;
            }

            fullPath = combined;
            return true;
        }
        catch (Exception ex)
        {
            error = $"Invalid path: {ex.Message}";
            return false;
        }
    }

    private static bool IsInsideRoot(string candidateFull, string rootFull)
    {
        string rootWithSep = rootFull.EndsWith(Path.DirectorySeparatorChar)
            ? rootFull
            : rootFull + Path.DirectorySeparatorChar;

        return candidateFull.Equals(rootFull, StringComparison.OrdinalIgnoreCase) ||
               candidateFull.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase);
    }

    private bool VerifyNoUnsafeSymlinks(string candidateFull, string rootFull, out string error)
    {
        error = "";
        string? cur = candidateFull;
        while (!string.IsNullOrEmpty(cur))
        {
            if (File.Exists(cur))
            {
                var fi = new FileInfo(cur);
                if (fi.LinkTarget != null || (fi.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    if (!AllowSymlinks)
                    {
                        error = "Symbolic links and reparse points are not permitted.";
                        return false;
                    }
                    var resolved = fi.ResolveLinkTarget(returnFinalTarget: true);
                    if (resolved == null || !IsInsideRoot(Path.GetFullPath(resolved.FullName), rootFull))
                    {
                        error = "Symbolic link target escapes configured root directory.";
                        return false;
                    }
                }
            }
            else if (Directory.Exists(cur))
            {
                var di = new DirectoryInfo(cur);
                if (di.LinkTarget != null || (di.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    if (!AllowSymlinks)
                    {
                        error = "Symbolic link directories are not permitted.";
                        return false;
                    }
                    var resolved = di.ResolveLinkTarget(returnFinalTarget: true);
                    if (resolved == null || !IsInsideRoot(Path.GetFullPath(resolved.FullName), rootFull))
                    {
                        error = "Symbolic link directory escapes configured root directory.";
                        return false;
                    }
                }
            }

            if (cur.Equals(rootFull, StringComparison.OrdinalIgnoreCase))
                break;
            cur = Path.GetDirectoryName(cur);
        }

        return true;
    }
}
