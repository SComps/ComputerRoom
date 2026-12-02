using System.Text.Json;

namespace ComputerRoom.Agent;

public sealed class AgentConfig
{
    /// <summary>
    /// Network interface IP to bind to: "0.0.0.0" (all IPv4), "::" (all IPv6/dual-stack),
    /// "127.0.0.1" (loopback only), or a specific LAN IP such as "192.168.1.50".
    /// </summary>
    public string BindAddress { get; set; } = "0.0.0.0";

    /// <summary>
    /// TCP port to listen on (default: 8039).
    /// </summary>
    public int Port { get; set; } = 8039;

    public string ApiToken { get; set; } = "";
    public long MaxUploadBytes { get; set; } = 2L * 1024 * 1024 * 1024; // 2 GiB
    public Dictionary<string, string> Roots { get; set; } = new(StringComparer.OrdinalIgnoreCase);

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

        // Normalize root keys to case-insensitive dictionary
        cfg.Roots = new Dictionary<string, string>(cfg.Roots, StringComparer.OrdinalIgnoreCase);
        return cfg;
    }

    /// <summary>
    /// Safely resolves a relative path inside a configured root, blocking any directory traversal outside the root.
    /// </summary>
    public bool TryResolveSafePath(string rootName, string? relativePath, out string fullPath, out string rootFullPath, out string error)
    {
        fullPath = "";
        rootFullPath = "";
        error = "";

        if (string.IsNullOrWhiteSpace(rootName) || !Roots.TryGetValue(rootName.Trim(), out string? configuredRoot) || string.IsNullOrWhiteSpace(configuredRoot))
        {
            error = $"Unknown or unconfigured root '{rootName}'.";
            return false;
        }

        try
        {
            rootFullPath = Path.GetFullPath(configuredRoot);
            string rel = (relativePath ?? "").Trim().TrimStart('/', '\\');
            string combined = string.IsNullOrEmpty(rel)
                ? rootFullPath
                : Path.GetFullPath(Path.Combine(rootFullPath, rel));

            string rootWithSep = rootFullPath.EndsWith(Path.DirectorySeparatorChar)
                ? rootFullPath
                : rootFullPath + Path.DirectorySeparatorChar;

            if (!combined.Equals(rootFullPath, StringComparison.OrdinalIgnoreCase) &&
                !combined.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
            {
                error = "Path escapes configured root directory.";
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
}
