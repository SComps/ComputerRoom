namespace ComputerRoom.Agent;

public sealed class AgentInfoResponse
{
    public string AgentVersion { get; set; } = "0.1.0";
    public string MachineName { get; set; } = Environment.MachineName;
    public string OsPlatform { get; set; } = "";
    public string OsDescription { get; set; } = System.Runtime.InteropServices.RuntimeInformation.OSDescription;
    public long MaxUploadBytes { get; set; }
    public Dictionary<string, string> Roots { get; set; } = new();
}

public sealed class DirectoryListResponse
{
    public string Root { get; set; } = "";
    public string Subpath { get; set; } = "";
    public string HostPath { get; set; } = "";
    public List<string> Subdirectories { get; set; } = new();
    public List<AgentFileEntry> Files { get; set; } = new();
}

public sealed class AgentFileEntry
{
    public string Name { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public string HostPath { get; set; } = "";
    public long SizeBytes { get; set; }
    public DateTime LastModifiedUtc { get; set; }
}

public sealed class UploadResultResponse
{
    public string Root { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public string HostPath { get; set; } = "";
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = "";
}

public sealed class FileTailResponse
{
    public string HostPath { get; set; } = "";
    public long RequestedOffset { get; set; }
    public long NextOffset { get; set; }
    public long FileLength { get; set; }
    public bool Truncated { get; set; }
    public string DataBase64 { get; set; } = "";
}
