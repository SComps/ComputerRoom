using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ComputerRoom.Core
{
    public struct TerminalConnectionSpec
    {
        public string Host;
        public int Port;
        public string LuName;

        public string FormatCanonical()
        {
            string h = (Host ?? "").Trim();
            int p = Port > 0 ? Port : 3270;
            string lu = (LuName ?? "").Trim();
            return string.IsNullOrEmpty(lu) ? $"{h}:{p}" : $"{lu}@{h}:{p}";
        }

        /// <summary>
        /// Parses "[lu@]hostname[:port]" into host, port (default 3270), and optional LU name.
        /// </summary>
        public static bool TryParse(string input, out TerminalConnectionSpec spec, out string error, int defaultPort = 3270)
        {
            spec = default;
            error = null;

            string raw = (input ?? "").Trim();
            if (string.IsNullOrEmpty(raw))
            {
                error = "Host name is required.";
                return false;
            }

            string lu = "";
            string hostPort = raw;
            int atIdx = raw.IndexOf('@');
            if (atIdx >= 0)
            {
                lu = raw.Substring(0, atIdx).Trim();
                hostPort = raw.Substring(atIdx + 1).Trim();
            }

            if (string.IsNullOrEmpty(hostPort))
            {
                error = "Host name is required after '@'.";
                return false;
            }

            string host = hostPort;
            int port = defaultPort > 0 ? defaultPort : 3270;

            if (hostPort.StartsWith("[", StringComparison.Ordinal))
            {
                int closeBracket = hostPort.IndexOf(']');
                if (closeBracket < 0)
                {
                    error = "Invalid IPv6 host format (missing ']').";
                    return false;
                }
                host = hostPort.Substring(0, closeBracket + 1).Trim();
                if (closeBracket + 1 < hostPort.Length && hostPort[closeBracket + 1] == ':')
                {
                    string portStr = hostPort.Substring(closeBracket + 2).Trim();
                    if (!int.TryParse(portStr, out port) || port < 1 || port > 65535)
                    {
                        error = $"Invalid port '{portStr}' (must be 1-65535).";
                        return false;
                    }
                }
            }
            else
            {
                int colonIdx = hostPort.LastIndexOf(':');
                if (colonIdx > 0)
                {
                    string portStr = hostPort.Substring(colonIdx + 1).Trim();
                    host = hostPort.Substring(0, colonIdx).Trim();
                    if (!int.TryParse(portStr, out port) || port < 1 || port > 65535)
                    {
                        error = $"Invalid port '{portStr}' (must be 1-65535).";
                        return false;
                    }
                }
            }

            if (string.IsNullOrEmpty(host))
            {
                error = "Host name is required.";
                return false;
            }

            spec = new TerminalConnectionSpec
            {
                Host = host,
                Port = port,
                LuName = lu
            };
            return true;
        }
    }

    [Serializable]
    public class TerminalModelPreference
    {
        public string Cuu = "";
        public int Rows = 24;
        public int Cols = 80;
    }

    [Serializable]
    public class PrinterStylePreference
    {
        public string Cuu = "";
        public string Style = "1403"; // "1403", "3211", "3800", "3287", or "Proprinter"
    }

    [Serializable]
    public class RoomLayoutOverride
    {
        public string Key = "";
        public bool HasPosition;
        public float PosX;
        public float PosZ;
        public bool HasYaw;
        public float Yaw;
        public bool Hidden;
    }

    [Serializable]
    public class CustomRoomPropPlacement
    {
        public string Id = "";
        public string PropType = ""; // e.g. "IBM_3272", "IBM_3174", "IBM_3803", "IBM_3705"
        public float PosX;
        public float PosZ;
        public float Yaw;
    }

    [Serializable]
    public class TerminalStylePreference
    {
        public string Cuu = "";
        public string Style = "Auto"; // "Auto", "3278", "3279", or "3472"
    }

    [Serializable]
    public class TerminalLastConnectionPreference
    {
        public string Cuu = "";
        public string ConnectionSpec = ""; // canonical "[lu@]host:port"
    }

    [Serializable]
    public class RoomConfig
    {
        public bool FirstRunCompleted = false;
        public string HerculesBaseUrl = "http://127.0.0.1:8038";
        public string BasicAuthUsername = "";
        public string BasicAuthPassword = "";
        public bool UseOfflineSimulation = false;
        public bool AutoSyncHerculesOnStart = true;
        public bool KeepShowcaseLayoutWhenSynced = false;
        public string MainframeEra = "System370";
        public string BundledHerculesDirectory = "";
        public string HerculesLaunchCommand = "";
        public string TapeDirectory = "";
        public string CardReaderDirectory = "";
        public string CardPunchDirectory = "";
        public string PrinterOutputDirectory = "";
        public string ManualsDirectory = "";
        public bool AutoGeneratePrinterPdfs = true;
        public string MainframeOs = "MVS38J";
        public string PdfOutputDirectory = "";
        public string PdfPaperShading = "Green";
        public int PdfOrientation = 0;
        public float PdfFirstLineOffset = -1f; // < 0 uses selected OS profile default
        public int PdfLinesPerPage = 66;
        public string FlashbackPrinterUrl = "";
        public bool AutoConnectJ3270OnStart = true;
        public string ExternalTerminalPath = "";
        public string ExternalTerminalArgs = "{host}:{port}";
        public int Tn3270Port = 3270;
        public int HttpTimeoutSeconds = 5;
        public List<string> SavedTerminalConnections = new List<string>();
        public bool LockSavedTerminalConnections = false;
        public List<TerminalModelPreference> SavedTerminalModels = new List<TerminalModelPreference>();
        public List<PrinterStylePreference> SavedPrinterStyles = new List<PrinterStylePreference>();
        public List<string> SilencedPrinterCuus = new List<string>();
        public List<TerminalStylePreference> SavedTerminalStyles = new List<TerminalStylePreference>();
        public List<TerminalLastConnectionPreference> SavedTerminalLastConnections = new List<TerminalLastConnectionPreference>();
        public bool AudioMuted = false;
        public float AudioMasterVolume = 1.0f;
        public float AudioPrintersVolume = 1.0f;
        public float AudioAmbientFansVolume = 1.0f;
        public float AudioCatVolume = 0.85f;
        public bool EnableRoomCat = true;
        public bool EnableRoomCe = true;
        public bool EnableAlertBeacons = true;
        public bool EnableAlertAudio = true;

        // Graphics & Performance (ported from Bullpen)
        public string GraphicsPreset = "High"; // "Low", "Medium", "High", "Ultra"
        public float RenderScale = 1.0f;       // 0.50..1.00 URP render scale
        public int MsaaSamples = 2;            // 1 (Off), 2 (2x), 4 (4x)
        public int ShadowQuality = 2;          // 0=Off, 1=Low, 2=Med, 3=High
        public bool VSyncEnabled = true;
        public int MaxFps = 0;                 // 0=Unlimited, 30, 60, 120, 144
        public float CameraFov = 65f;          // 55..90 degrees
        public bool ShowFpsCounter = false;

        // Overhead Lighting Preferences
        public float OverheadBrightness = 1.0f; // 0.50..2.00 (50%..200%)
        public float OverheadWarmth = 0.0f;     // -0.50 (Cool 6500K) .. 0.0 (Neutral) .. +1.0 (Warm 2800K)
        public string HardwareEra = "Auto"; // "Auto" (S/370 vs zEnterprise by archmode), "System370", or "zEnterprise"
        public bool AutoMount3494Tapes = true;
        public string ProfileName = "Default";
        public bool IsRemoteProfile = false;
        public string ScpPrefix = "/"; // "/" (TK5 / VM / common custom) or "." (Hercules default / z/OS)
        public bool AllowEnableShCmdOpt = false; // Opt-in: automatically run `shcmdopt enable` on connect if disabled
        public string RemoteTapePathPrefix = ""; // Optional: remote Hercules host prefix for mounted SMB/NFS TapeDirectory (e.g. /opt/hercules/tapes)
        public string RemoteCardReaderPathPrefix = ""; // Optional: remote Hercules host prefix for mounted CardReaderDirectory
        public string RemoteCardPunchPathPrefix = ""; // Optional: remote Hercules host prefix for mounted CardPunchDirectory
        public string SidecarHost = ""; // Optional: sidecar agent host/IP (blank = same host as HerculesBaseUrl)
        public int SidecarPort = 8039; // Default ComputerRoom.Agent TCP port
        public string SidecarApiToken = ""; // Optional: Bearer token matching agent.config.json
        public string MasterConsoleCuu = ""; // Optional: explicit Master Console CUU override (e.g. 0700, 0060, 0010; blank = Auto)
        public float CustomRoomWidth = 0f;   // 0 = Auto room width
        public float CustomRoomDepth = 0f;   // 0 = Auto room depth
        public List<RoomLayoutOverride> SavedLayoutOverrides = new List<RoomLayoutOverride>();
        public List<CustomRoomPropPlacement> SavedCustomProps = new List<CustomRoomPropPlacement>();

        public bool TryGetLayoutOverride(string key, out RoomLayoutOverride ov)
        {
            ov = null;
            if (string.IsNullOrWhiteSpace(key) || SavedLayoutOverrides == null)
                return false;
            string k = key.Trim();
            for (int i = 0; i < SavedLayoutOverrides.Count; i++)
            {
                var item = SavedLayoutOverrides[i];
                if (item != null && string.Equals(item.Key, k, StringComparison.OrdinalIgnoreCase))
                {
                    ov = item;
                    return true;
                }
            }
            return false;
        }

        public RoomLayoutOverride GetOrCreateLayoutOverride(string key)
        {
            if (SavedLayoutOverrides == null)
                SavedLayoutOverrides = new List<RoomLayoutOverride>();
            if (TryGetLayoutOverride(key, out var existing))
                return existing;
            var created = new RoomLayoutOverride { Key = (key ?? "").Trim() };
            SavedLayoutOverrides.Add(created);
            return created;
        }

        public void ClearCustomFloorPlan()
        {
            CustomRoomWidth = 0f;
            CustomRoomDepth = 0f;
            SavedLayoutOverrides?.Clear();
            SavedCustomProps?.Clear();
        }

        public string GetSidecarBaseUrl()
        {
            string host = !string.IsNullOrWhiteSpace(SidecarHost) ? SidecarHost.Trim() : GetHerculesHost();
            if (string.IsNullOrWhiteSpace(host))
                return "";
            int port = SidecarPort > 0 && SidecarPort <= 65535 ? SidecarPort : 8039;
            if (host.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                host.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return host.TrimEnd('/');
            }
            return $"http://{host}:{port}";
        }

        /// <summary>
        /// Returns true if the configured Hercules HTTP endpoint resolves to a host other than this local machine.
        /// </summary>
        public bool IsEndpointRemoteHost()
        {
            string host = GetHerculesHost();
            if (string.IsNullOrWhiteSpace(host))
                return IsRemoteProfile;

            string h = host.Trim();
            if (h.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                h == "127.0.0.1" ||
                h == "::1" ||
                h == "[::1]" ||
                h == "0.0.0.0" ||
                h.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            try
            {
                if (System.Net.IPAddress.TryParse(h.Trim('[', ']'), out var targetIp))
                {
                    if (System.Net.IPAddress.IsLoopback(targetIp))
                        return false;
                    foreach (var nic in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                    {
                        foreach (var ua in nic.GetIPProperties().UnicastAddresses)
                        {
                            if (ua.Address != null && ua.Address.Equals(targetIp))
                                return false;
                        }
                    }
                    return true;
                }
            }
            catch { }

            return true;
        }

        /// <summary>
        /// Translates a local file path under <paramref name="localRoot"/> to a remote Hercules host path
        /// using <paramref name="remotePrefix"/> (for SMB/NFS mounted shares). Returns null if no prefix is configured
        /// or if the file is outside <paramref name="localRoot"/>.
        /// </summary>
        public static string TranslateLocalToRemotePath(string localRoot, string remotePrefix, string localFullPath, bool targetIsUnix)
        {
            if (string.IsNullOrWhiteSpace(localRoot) || string.IsNullOrWhiteSpace(remotePrefix) || string.IsNullOrWhiteSpace(localFullPath))
                return null;

            try
            {
                string rootFull = Path.GetFullPath(localRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string fileFull = Path.GetFullPath(localFullPath);
                if (!fileFull.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                    !fileFull.StartsWith(rootFull + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                string rel = fileFull.Substring(rootFull.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                char sep = targetIsUnix ? '/' : '\\';
                string cleanPrefix = remotePrefix.Trim().TrimEnd('/', '\\');
                string cleanRel = rel.Replace('\\', sep).Replace('/', sep);
                return string.IsNullOrEmpty(cleanRel) ? cleanPrefix : cleanPrefix + sep + cleanRel;
            }
            catch
            {
                return null;
            }
        }

        public static RoomConfig CreateFactoryDefaults(bool firstRunCompleted = false)
        {
            var cfg = new RoomConfig
            {
                FirstRunCompleted = firstRunCompleted
            };
            string tk5Dir = BundledTk5Launcher.DetectBundledTk5Directory();
            if (!string.IsNullOrEmpty(tk5Dir))
                BundledTk5Launcher.ApplyTk5ConfigDefaults(cfg, tk5Dir);
            cfg.EnsurePlatformDefaults();
            return cfg;
        }

        public void EnsurePlatformDefaults()
        {
            if (string.IsNullOrWhiteSpace(ProfileName))
                ProfileName = "Default";

            // Remote-only profiles intentionally have no local Hercules directory or launch script
            string tk5Dir = "";
            if (!IsRemoteProfile)
            {
                tk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(BundledHerculesDirectory);
                if (!string.IsNullOrEmpty(tk5Dir))
                {
                    if (string.IsNullOrWhiteSpace(BundledHerculesDirectory))
                        BundledHerculesDirectory = tk5Dir;
                    if (string.IsNullOrWhiteSpace(HerculesLaunchCommand))
                        HerculesLaunchCommand = BundledTk5Launcher.ResolveLaunchCommand(tk5Dir, "");

                    if (BundledTk5Launcher.IsValidVm370Directory(tk5Dir))
                    {
                        string ioDir = Path.Combine(tk5Dir, "io");
                        if (string.IsNullOrWhiteSpace(TapeDirectory)) TapeDirectory = ioDir;
                        if (string.IsNullOrWhiteSpace(CardReaderDirectory)) CardReaderDirectory = ioDir;
                        if (string.IsNullOrWhiteSpace(CardPunchDirectory)) CardPunchDirectory = ioDir;
                        if (string.IsNullOrWhiteSpace(PrinterOutputDirectory)) PrinterOutputDirectory = ioDir;
                        if (string.IsNullOrWhiteSpace(ManualsDirectory)) ManualsDirectory = tk5Dir;
                    }
                    else
                    {
                        if (string.IsNullOrWhiteSpace(TapeDirectory))
                            TapeDirectory = Path.Combine(tk5Dir, "tape");
                        if (string.IsNullOrWhiteSpace(CardReaderDirectory))
                        {
                            string jclDir = Path.Combine(tk5Dir, "jcl");
                            CardReaderDirectory = Directory.Exists(jclDir) ? jclDir : Path.Combine(tk5Dir, "rdr");
                        }
                        if (string.IsNullOrWhiteSpace(CardPunchDirectory))
                            CardPunchDirectory = Path.Combine(tk5Dir, "pch");
                        if (string.IsNullOrWhiteSpace(PrinterOutputDirectory))
                            PrinterOutputDirectory = Path.Combine(tk5Dir, "prt");
                    }
                }
            }

            string defaultBase = Path.Combine(RoomConfigService.ProfileDirectory, "ExternalData");
            if (string.IsNullOrWhiteSpace(TapeDirectory))
                TapeDirectory = Path.Combine(defaultBase, "Tapes");
            if (string.IsNullOrWhiteSpace(CardReaderDirectory))
                CardReaderDirectory = Path.Combine(defaultBase, "Cards", "Reader");
            if (string.IsNullOrWhiteSpace(CardPunchDirectory))
                CardPunchDirectory = Path.Combine(defaultBase, "Cards", "Punch");
            if (string.IsNullOrWhiteSpace(PrinterOutputDirectory))
                PrinterOutputDirectory = Path.Combine(defaultBase, "Printers");
            if (string.IsNullOrWhiteSpace(PdfOutputDirectory))
                PdfOutputDirectory = Path.Combine(defaultBase, "Printers", "PDF");
            if (string.IsNullOrWhiteSpace(MainframeOs))
                MainframeOs = "MVS38J";
            if (string.IsNullOrWhiteSpace(PdfPaperShading))
                PdfPaperShading = "Green";
            if (string.IsNullOrWhiteSpace(HardwareEra))
                HardwareEra = "Auto";
            if (ScpPrefix != "." && ScpPrefix != "/")
                ScpPrefix = "/";
            if (PdfLinesPerPage <= 0)
                PdfLinesPerPage = 66;
            if (string.IsNullOrWhiteSpace(ManualsDirectory))
            {
                string tk5Doc = !string.IsNullOrEmpty(tk5Dir) ? Path.Combine(tk5Dir, "doc") : "";
                ManualsDirectory = (!string.IsNullOrEmpty(tk5Doc) && Directory.Exists(tk5Doc))
                    ? tk5Doc
                    : Path.Combine(defaultBase, "Manuals");
            }

            TryEnsureDir(TapeDirectory);
            TryEnsureDir(CardReaderDirectory);
            TryEnsureDir(CardPunchDirectory);
            TryEnsureDir(PrinterOutputDirectory);
            TryEnsureDir(PdfOutputDirectory);
            TryEnsureDir(ManualsDirectory);

            if (SavedTerminalConnections == null)
                SavedTerminalConnections = new List<string>();
            if (SavedTerminalModels == null)
                SavedTerminalModels = new List<TerminalModelPreference>();
            if (SavedPrinterStyles == null)
                SavedPrinterStyles = new List<PrinterStylePreference>();
            if (SilencedPrinterCuus == null)
                SilencedPrinterCuus = new List<string>();
            if (SavedTerminalStyles == null)
                SavedTerminalStyles = new List<TerminalStylePreference>();
            AudioMasterVolume = Mathf.Clamp01(AudioMasterVolume);
            AudioPrintersVolume = Mathf.Clamp01(AudioPrintersVolume);
            AudioAmbientFansVolume = Mathf.Clamp01(AudioAmbientFansVolume);
            RenderScale = Mathf.Clamp(RenderScale <= 0.01f ? 1.0f : RenderScale, 0.50f, 1.0f);
            MsaaSamples = (MsaaSamples == 1 || MsaaSamples == 2 || MsaaSamples == 4) ? MsaaSamples : 2;
            ShadowQuality = Mathf.Clamp(ShadowQuality, 0, 3);
            MaxFps = Mathf.Clamp(MaxFps, 0, 240);
            CameraFov = Mathf.Clamp(CameraFov <= 1f ? 65f : CameraFov, 55f, 90f);
            OverheadBrightness = Mathf.Clamp(OverheadBrightness <= 0.01f ? 1.0f : OverheadBrightness, 0.50f, 2.00f);
            OverheadWarmth = Mathf.Clamp(OverheadWarmth, -0.50f, 1.00f);
            AudioCatVolume = Mathf.Clamp01(AudioCatVolume);
        }

        public bool TryGetSavedTerminalModel(string cuu, out int rows, out int cols)
        {
            rows = 24;
            cols = 80;
            if (SavedTerminalModels == null || string.IsNullOrWhiteSpace(cuu))
                return false;

            string key = cuu.Trim().ToUpperInvariant();
            for (int i = 0; i < SavedTerminalModels.Count; i++)
            {
                var pref = SavedTerminalModels[i];
                if (pref != null && string.Equals((pref.Cuu ?? "").Trim(), key, StringComparison.OrdinalIgnoreCase) &&
                    pref.Rows >= 24 && pref.Cols >= 80)
                {
                    rows = pref.Rows;
                    cols = pref.Cols;
                    return true;
                }
            }
            return false;
        }

        public void SetSavedTerminalModel(string cuu, int rows, int cols)
        {
            if (string.IsNullOrWhiteSpace(cuu) || rows < 24 || cols < 80)
                return;

            if (SavedTerminalModels == null)
                SavedTerminalModels = new List<TerminalModelPreference>();
            if (SavedPrinterStyles == null)
                SavedPrinterStyles = new List<PrinterStylePreference>();
            if (SilencedPrinterCuus == null)
                SilencedPrinterCuus = new List<string>();
            if (SavedTerminalStyles == null)
                SavedTerminalStyles = new List<TerminalStylePreference>();

            string key = cuu.Trim().ToUpperInvariant();
            for (int i = 0; i < SavedTerminalModels.Count; i++)
            {
                var pref = SavedTerminalModels[i];
                if (pref != null && string.Equals((pref.Cuu ?? "").Trim(), key, StringComparison.OrdinalIgnoreCase))
                {
                    pref.Cuu = key;
                    pref.Rows = rows;
                    pref.Cols = cols;
                    return;
                }
            }

            SavedTerminalModels.Add(new TerminalModelPreference
            {
                Cuu = key,
                Rows = rows,
                Cols = cols
            });
        }

        public string GetPrinterVisualStyle(string cuu, string defaultDeviceModel = "1403")
        {
            string fallback = "1403";
            if (!string.IsNullOrWhiteSpace(defaultDeviceModel))
            {
                string dm = defaultDeviceModel.Trim();
                if (dm.StartsWith("3800", StringComparison.OrdinalIgnoreCase))
                    fallback = "3800";
                else if (dm.StartsWith("3211", StringComparison.OrdinalIgnoreCase))
                    fallback = "3211";
            }

            if (SavedPrinterStyles == null || string.IsNullOrWhiteSpace(cuu))
                return fallback;

            string key = cuu.Trim().ToUpperInvariant();
            for (int i = 0; i < SavedPrinterStyles.Count; i++)
            {
                var pref = SavedPrinterStyles[i];
                if (pref != null && string.Equals((pref.Cuu ?? "").Trim(), key, StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(pref.Style, "3800", StringComparison.OrdinalIgnoreCase)) return "3800";
                    if (string.Equals(pref.Style, "3211", StringComparison.OrdinalIgnoreCase)) return "3211";
                    if (string.Equals(pref.Style, "3287", StringComparison.OrdinalIgnoreCase)) return "3287";
                    if (string.Equals(pref.Style, "Proprinter", StringComparison.OrdinalIgnoreCase)) return "Proprinter";
                    return "1403";
                }
            }
            return fallback;
        }

        public void SetPrinterVisualStyle(string cuu, string style)
        {
            if (string.IsNullOrWhiteSpace(cuu))
                return;
            if (SavedPrinterStyles == null)
                SavedPrinterStyles = new List<PrinterStylePreference>();
            if (SilencedPrinterCuus == null)
                SilencedPrinterCuus = new List<string>();
            if (SavedTerminalStyles == null)
                SavedTerminalStyles = new List<TerminalStylePreference>();

            string key = cuu.Trim().ToUpperInvariant();
            string norm = "1403";
            if (string.Equals(style, "3800", StringComparison.OrdinalIgnoreCase)) norm = "3800";
            else if (string.Equals(style, "3211", StringComparison.OrdinalIgnoreCase)) norm = "3211";
            else if (string.Equals(style, "3287", StringComparison.OrdinalIgnoreCase)) norm = "3287";
            else if (string.Equals(style, "Proprinter", StringComparison.OrdinalIgnoreCase)) norm = "Proprinter";

            for (int i = 0; i < SavedPrinterStyles.Count; i++)
            {
                var pref = SavedPrinterStyles[i];
                if (pref != null && string.Equals((pref.Cuu ?? "").Trim(), key, StringComparison.OrdinalIgnoreCase))
                {
                    pref.Cuu = key;
                    pref.Style = norm;
                    return;
                }
            }

            SavedPrinterStyles.Add(new PrinterStylePreference { Cuu = key, Style = norm });
        }

        public bool IsPrinterSilenced(string cuu)
        {
            if (SilencedPrinterCuus == null || string.IsNullOrWhiteSpace(cuu))
                return false;
            string key = cuu.Trim().ToUpperInvariant();
            for (int i = 0; i < SilencedPrinterCuus.Count; i++)
            {
                if (string.Equals((SilencedPrinterCuus[i] ?? "").Trim(), key, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public void SetPrinterSilenced(string cuu, bool silenced)
        {
            if (string.IsNullOrWhiteSpace(cuu))
                return;
            if (SilencedPrinterCuus == null)
                SilencedPrinterCuus = new List<string>();

            string key = cuu.Trim().ToUpperInvariant();
            for (int i = SilencedPrinterCuus.Count - 1; i >= 0; i--)
            {
                if (string.Equals((SilencedPrinterCuus[i] ?? "").Trim(), key, StringComparison.OrdinalIgnoreCase))
                    SilencedPrinterCuus.RemoveAt(i);
            }
            if (silenced)
                SilencedPrinterCuus.Add(key);
        }

        public string GetTerminalLastConnection(string cuu)
        {
            if (SavedTerminalLastConnections == null || string.IsNullOrWhiteSpace(cuu))
                return "";

            string key = cuu.Trim().ToUpperInvariant();
            for (int i = 0; i < SavedTerminalLastConnections.Count; i++)
            {
                var pref = SavedTerminalLastConnections[i];
                if (pref != null && string.Equals((pref.Cuu ?? "").Trim(), key, StringComparison.OrdinalIgnoreCase))
                    return (pref.ConnectionSpec ?? "").Trim();
            }
            return "";
        }

        public void SetTerminalLastConnection(string cuu, string canonicalSpec)
        {
            if (string.IsNullOrWhiteSpace(cuu) || string.IsNullOrWhiteSpace(canonicalSpec))
                return;
            if (SavedTerminalLastConnections == null)
                SavedTerminalLastConnections = new List<TerminalLastConnectionPreference>();

            string key = cuu.Trim().ToUpperInvariant();
            string spec = canonicalSpec.Trim();
            for (int i = 0; i < SavedTerminalLastConnections.Count; i++)
            {
                var pref = SavedTerminalLastConnections[i];
                if (pref != null && string.Equals((pref.Cuu ?? "").Trim(), key, StringComparison.OrdinalIgnoreCase))
                {
                    pref.Cuu = key;
                    pref.ConnectionSpec = spec;
                    return;
                }
            }

            SavedTerminalLastConnections.Add(new TerminalLastConnectionPreference
            {
                Cuu = key,
                ConnectionSpec = spec
            });
        }

        public string GetTerminalVisualStyle(string cuu, bool isModernZ)
        {
            if (SavedTerminalStyles != null && !string.IsNullOrWhiteSpace(cuu))
            {
                string key = cuu.Trim().ToUpperInvariant();
                for (int i = 0; i < SavedTerminalStyles.Count; i++)
                {
                    var pref = SavedTerminalStyles[i];
                    if (pref != null && string.Equals((pref.Cuu ?? "").Trim(), key, StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.Equals(pref.Style, "3278", StringComparison.OrdinalIgnoreCase)) return "3278";
                        if (string.Equals(pref.Style, "3279", StringComparison.OrdinalIgnoreCase)) return "3279";
                        if (string.Equals(pref.Style, "3472", StringComparison.OrdinalIgnoreCase)) return "3472";
                        break;
                    }
                }
            }
            return isModernZ ? "3472" : "3279";
        }

        public void SetTerminalVisualStyle(string cuu, string style)
        {
            if (string.IsNullOrWhiteSpace(cuu))
                return;
            if (SavedTerminalStyles == null)
                SavedTerminalStyles = new List<TerminalStylePreference>();

            string key = cuu.Trim().ToUpperInvariant();
            string norm = string.Equals(style, "3278", StringComparison.OrdinalIgnoreCase)
                ? "3278"
                : (string.Equals(style, "3279", StringComparison.OrdinalIgnoreCase)
                    ? "3279"
                    : (string.Equals(style, "3472", StringComparison.OrdinalIgnoreCase) ? "3472" : "Auto"));

            for (int i = 0; i < SavedTerminalStyles.Count; i++)
            {
                var pref = SavedTerminalStyles[i];
                if (pref != null && string.Equals((pref.Cuu ?? "").Trim(), key, StringComparison.OrdinalIgnoreCase))
                {
                    pref.Cuu = key;
                    pref.Style = norm;
                    return;
                }
            }

            SavedTerminalStyles.Add(new TerminalStylePreference { Cuu = key, Style = norm });
        }

        public bool AddOrUpdateSavedConnection(string canonicalSpec, bool bypassAdminLock = false)
        {
            if ((!bypassAdminLock && LockSavedTerminalConnections) || string.IsNullOrWhiteSpace(canonicalSpec))
                return false;

            if (SavedTerminalConnections == null)
                SavedTerminalConnections = new List<string>();

            string trimmed = canonicalSpec.Trim();
            for (int i = 0; i < SavedTerminalConnections.Count; i++)
            {
                if (string.Equals(SavedTerminalConnections[i], trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    SavedTerminalConnections[i] = trimmed;
                    return false;
                }
            }
            SavedTerminalConnections.Add(trimmed);
            return true;
        }

        public bool UpdateSavedConnectionAt(int index, string canonicalSpec, bool bypassAdminLock = false)
        {
            if ((!bypassAdminLock && LockSavedTerminalConnections) || SavedTerminalConnections == null)
                return false;
            if (index < 0 || index >= SavedTerminalConnections.Count || string.IsNullOrWhiteSpace(canonicalSpec))
                return false;

            string trimmed = canonicalSpec.Trim();
            SavedTerminalConnections[index] = trimmed;
            // Remove any duplicate entry at another index
            for (int i = SavedTerminalConnections.Count - 1; i >= 0; i--)
            {
                if (i != index && string.Equals(SavedTerminalConnections[i], trimmed, StringComparison.OrdinalIgnoreCase))
                    SavedTerminalConnections.RemoveAt(i);
            }
            return true;
        }

        public bool RemoveSavedConnection(string canonicalSpec, bool bypassAdminLock = false)
        {
            if ((!bypassAdminLock && LockSavedTerminalConnections) || SavedTerminalConnections == null || string.IsNullOrWhiteSpace(canonicalSpec))
                return false;

            string trimmed = canonicalSpec.Trim();
            for (int i = 0; i < SavedTerminalConnections.Count; i++)
            {
                if (string.Equals(SavedTerminalConnections[i], trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    SavedTerminalConnections.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public void ClearSavedConnections(bool bypassAdminLock = false)
        {
            if (!bypassAdminLock && LockSavedTerminalConnections)
                return;
            if (SavedTerminalConnections == null)
                SavedTerminalConnections = new List<string>();
            else
                SavedTerminalConnections.Clear();
        }

        private static void TryEnsureDir(string dir)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RoomConfig] Failed to create directory '{dir}': {ex.Message}");
            }
        }

        public string GetHerculesHost()
        {
            if (Uri.TryCreate(HerculesBaseUrl, UriKind.Absolute, out var uri))
                return uri.Host;
            return "127.0.0.1";
        }

        public int GetHerculesPort()
        {
            if (Uri.TryCreate(HerculesBaseUrl, UriKind.Absolute, out var uri) && uri.Port > 0)
                return uri.Port;
            return 8038;
        }
    }

    public static class RoomConfigService
    {
        private const string ConfigFileName = "computer_room_config.json";

        private static string _resolvedProfileDir;
        public static bool IsUsingLocalAppProfilesDirectory { get; private set; }

        private static string ResolveLegacyAppDataDirectory()
        {
            string baseDir = Application.persistentDataPath;
            try
            {
                string appDir = Directory.GetParent(Application.dataPath)?.FullName;
                if (!string.IsNullOrEmpty(appDir))
                {
                    bool hasVm370 = BundledTk5Launcher.IsValidVm370Directory(Path.Combine(appDir, "VM370CE.V1.R1.2")) ||
                                    BundledTk5Launcher.IsValidVm370Directory(Path.Combine(appDir, "vm370ce"));
                    bool hasTk5 = BundledTk5Launcher.IsValidTk5Directory(Path.Combine(appDir, "mvs-tk5"));

                    if (hasVm370 && !hasTk5)
                        return Path.Combine(baseDir, "vm370");
                    if (hasTk5 && !hasVm370)
                        return Path.Combine(baseDir, "tk5");
                }
            }
            catch { }
            return baseDir;
        }

        private static bool IsDirectoryWritable(string dir)
        {
            try
            {
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, ".cr_write_probe");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void MigrateLegacyAppDataToLocalProfilesIfNeeded(string legacyDir, string localProfilesDir)
        {
            try
            {
                string destConfig = Path.Combine(localProfilesDir, ConfigFileName);
                if (File.Exists(destConfig))
                    return;

                string srcConfig = Path.Combine(legacyDir, ConfigFileName);
                if (File.Exists(srcConfig))
                {
                    File.Copy(srcConfig, destConfig, overwrite: false);
                    Debug.Log($"[RoomConfig] Migrated legacy config from '{srcConfig}' to '{destConfig}'.");
                }

                string srcProfilesDir = Path.Combine(legacyDir, "profiles");
                if (Directory.Exists(srcProfilesDir))
                {
                    foreach (var file in Directory.GetFiles(srcProfilesDir, "*.json", SearchOption.TopDirectoryOnly))
                    {
                        string fname = Path.GetFileName(file);
                        if (string.Equals(fname, ConfigFileName, StringComparison.OrdinalIgnoreCase))
                            continue;
                        string dst = Path.Combine(localProfilesDir, fname);
                        if (!File.Exists(dst))
                            File.Copy(file, dst, overwrite: false);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RoomConfig] Legacy AppData migration notice: {ex.Message}");
            }
        }

        /// <summary>
        /// Stores configuration and named profiles directly in &lt;AppDir&gt;/Profiles so users can easily
        /// inspect, edit, back up, or remove profiles without hunting inside hidden AppData folders.
        /// Automatically migrates any legacy AppData config on first run and falls back to persistentDataPath
        /// if the application folder is read-only (or inside the Unity Editor).
        /// </summary>
        public static string ProfileDirectory
        {
            get
            {
                if (!string.IsNullOrEmpty(_resolvedProfileDir))
                    return _resolvedProfileDir;

                string legacyDir = ResolveLegacyAppDataDirectory();
                if (!Application.isEditor)
                {
                    try
                    {
                        string appDir = Directory.GetParent(Application.dataPath)?.FullName;
                        if (!string.IsNullOrEmpty(appDir))
                        {
                            string localProfiles = Path.Combine(appDir, "Profiles");
                            if (IsDirectoryWritable(localProfiles))
                            {
                                MigrateLegacyAppDataToLocalProfilesIfNeeded(legacyDir, localProfiles);
                                IsUsingLocalAppProfilesDirectory = true;
                                _resolvedProfileDir = localProfiles;
                                return _resolvedProfileDir;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[RoomConfig] Falling back to AppData profile dir: {ex.Message}");
                    }
                }

                IsUsingLocalAppProfilesDirectory = false;
                _resolvedProfileDir = legacyDir;
                return _resolvedProfileDir;
            }
        }

        public static string ExplicitConfigPathOverride { get; private set; } = ResolveExplicitConfigCliArg();
        public static string ExplicitProfileNameOverride { get; private set; } = ResolveExplicitProfileCliArg();

        private static string ResolveExplicitConfigCliArg()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                if (args == null) return "";
                for (int i = 0; i < args.Length - 1; i++)
                {
                    string a = (args[i] ?? "").Trim();
                    if (string.Equals(a, "-Config", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "--config", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "/Config", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = (args[i + 1] ?? "").Trim().Trim('"');
                        if (!string.IsNullOrWhiteSpace(val))
                            return Path.GetFullPath(val);
                    }
                }
            }
            catch { }
            return "";
        }

        private static string ResolveExplicitProfileCliArg()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                if (args == null) return "";
                for (int i = 0; i < args.Length; i++)
                {
                    string a = (args[i] ?? "").Trim();
                    if (string.Equals(a, "-p", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "--profile", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "/p", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "/profile", StringComparison.OrdinalIgnoreCase))
                    {
                        if (i + 1 < args.Length)
                        {
                            string val = (args[i + 1] ?? "").Trim().Trim('"');
                            if (!string.IsNullOrWhiteSpace(val))
                                return RoomProfileService.SanitizeProfileFileName(val);
                        }
                    }
                    else if (a.StartsWith("-p=", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = a.Substring(3).Trim().Trim('"');
                        if (!string.IsNullOrWhiteSpace(val))
                            return RoomProfileService.SanitizeProfileFileName(val);
                    }
                    else if (a.StartsWith("--profile=", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = a.Substring(10).Trim().Trim('"');
                        if (!string.IsNullOrWhiteSpace(val))
                            return RoomProfileService.SanitizeProfileFileName(val);
                    }
                }
            }
            catch { }
            return "";
        }

        public static string ConfigFilePath
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(ExplicitConfigPathOverride))
                    return ExplicitConfigPathOverride;
                if (!string.IsNullOrWhiteSpace(ExplicitProfileNameOverride))
                    return RoomProfileService.GetProfilePath(ExplicitProfileNameOverride);
                return Path.Combine(ProfileDirectory, ConfigFileName);
            }
        }

        public static RoomConfig LoadFromPath(string jsonPath, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(jsonPath) || !File.Exists(jsonPath))
            {
                error = "Selected configuration file does not exist.";
                return null;
            }
            try
            {
                var json = File.ReadAllText(jsonPath);
                var loaded = JsonUtility.FromJson<RoomConfig>(json);
                if (loaded == null)
                {
                    error = "File is not a valid Computer Room JSON configuration.";
                    return null;
                }
                loaded.EnsurePlatformDefaults();
                return loaded;
            }
            catch (Exception ex)
            {
                error = $"Could not load config: {ex.Message}";
                return null;
            }
        }

        public static bool HasFirstRunCommandLineFlag()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                if (args == null) return false;
                for (int i = 0; i < args.Length; i++)
                {
                    string a = (args[i] ?? "").Trim();
                    if (string.Equals(a, "-FirstRun", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "--firstrun", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "/FirstRun", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            catch { }
            return false;
        }

        private static RoomConfig TryAutoProvisionNamedBundledProfile(string profileName, bool forceFirstRun)
        {
            if (string.IsNullOrWhiteSpace(profileName))
                return null;

            string norm = profileName.Trim().ToUpperInvariant().Replace("_", "-").Replace(" ", "-");
            bool wantsVm370 = norm == "VM370-CE" || norm == "VM370" || norm == "VM-370CE" || norm == "VM-370";
            bool wantsTk5 = norm == "MVS-TK5" || norm == "TK5" || norm == "MVS38J";

            if (wantsVm370)
            {
                string vmDir = BundledTk5Launcher.DetectBundledVm370Directory();
                if (!string.IsNullOrWhiteSpace(vmDir))
                {
                    var cfg = RoomProfileService.CreateFromTemplate(profileName, "LocalVm370", null, vmDir);
                    cfg.FirstRunCompleted = !forceFirstRun;
                    RoomProfileService.SaveProfile(profileName, cfg);
                    Debug.Log($"[RoomConfigService] Auto-provisioned profile '{profileName}' for bundled VM/370-CE at '{vmDir}'.");
                    return cfg;
                }
            }
            else if (wantsTk5)
            {
                string tk5Dir = BundledTk5Launcher.DetectBundledTk5OnlyDirectory();
                if (!string.IsNullOrWhiteSpace(tk5Dir))
                {
                    var cfg = RoomProfileService.CreateFromTemplate(profileName, "LocalTk5", null, tk5Dir);
                    cfg.FirstRunCompleted = !forceFirstRun;
                    RoomProfileService.SaveProfile(profileName, cfg);
                    Debug.Log($"[RoomConfigService] Auto-provisioned profile '{profileName}' for bundled MVS TK5 at '{tk5Dir}'.");
                    return cfg;
                }
            }

            return null;
        }

        private static void TryWriteLastRunConfig(RoomConfig config)
        {
            if (config == null) return;
            try
            {
                string defaultPath = Path.Combine(ProfileDirectory, ConfigFileName);
                var dir = Path.GetDirectoryName(defaultPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(defaultPath, JsonUtility.ToJson(config, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RoomConfigService] Could not update last-run config: {ex.Message}");
            }
        }

        public static RoomConfig Load()
        {
            bool forceFirstRun = HasFirstRunCommandLineFlag();

            // If launched with -p <ProfileName>, load (or auto-provision) that specific profile
            if (!string.IsNullOrWhiteSpace(ExplicitProfileNameOverride) && string.IsNullOrWhiteSpace(ExplicitConfigPathOverride))
            {
                string profName = ExplicitProfileNameOverride;
                string profPath = RoomProfileService.GetProfilePath(profName);
                if (File.Exists(profPath))
                {
                    var loaded = LoadFromPath(profPath, out string err);
                    if (loaded != null)
                    {
                        loaded.ProfileName = profName;
                        if (forceFirstRun)
                            loaded.FirstRunCompleted = false;
                        // Record as last-run profile so launching ComputerRoom.exe without -p resumes it
                        TryWriteLastRunConfig(loaded);
                        Debug.Log($"[RoomConfigService] Loaded CLI profile '{profName}' from '{profPath}'.");
                        return loaded;
                    }
                    Debug.LogWarning($"[RoomConfigService] Failed to load CLI profile '{profName}': {err}");
                }
                else
                {
                    var provisioned = TryAutoProvisionNamedBundledProfile(profName, forceFirstRun);
                    if (provisioned != null)
                    {
                        TryWriteLastRunConfig(provisioned);
                        return provisioned;
                    }

                    Debug.LogWarning($"[RoomConfigService] CLI profile '{profName}' not found at '{profPath}'; starting with defaults for '{profName}'.");
                    var fresh = RoomConfig.CreateFactoryDefaults(firstRunCompleted: false);
                    fresh.ProfileName = profName;
                    return fresh;
                }
            }

            try
            {
                if (File.Exists(ConfigFilePath))
                {
                    var json = File.ReadAllText(ConfigFilePath);
                    var loaded = JsonUtility.FromJson<RoomConfig>(json);
                    if (loaded != null)
                    {
                        loaded.EnsurePlatformDefaults();
                        if (forceFirstRun)
                            loaded.FirstRunCompleted = false;
                        return loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RoomConfigService] Failed to load config: {ex.Message}. Using defaults.");
            }

            return RoomConfig.CreateFactoryDefaults(firstRunCompleted: false);
        }

        public static void Save(RoomConfig config)
        {
            try
            {
                var dir = Path.GetDirectoryName(ConfigFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var json = JsonUtility.ToJson(config, true);
                File.WriteAllText(ConfigFilePath, json);

                // Also keep computer_room_config.json updated as the last-used config when running with -p
                if (!string.IsNullOrWhiteSpace(ExplicitProfileNameOverride) && string.IsNullOrWhiteSpace(ExplicitConfigPathOverride))
                {
                    string defaultPath = Path.Combine(ProfileDirectory, ConfigFileName);
                    if (!string.Equals(defaultPath, ConfigFilePath, StringComparison.OrdinalIgnoreCase))
                        File.WriteAllText(defaultPath, json);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RoomConfigService] Failed to save config: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Live audio mixer state for Master, Printers, and AC/Fans volumes.
    /// Drives Unity's AudioListener.volume and notifies ambient/printer sources immediately.
    /// </summary>
    public static class RoomAudioMix
    {
        public static bool Muted { get; private set; }
        public static float MasterVolume { get; private set; } = 1.0f;
        public static float PrintersVolume { get; private set; } = 1.0f;
        public static float AmbientFansVolume { get; private set; } = 1.0f;
        public static float CatVolume { get; private set; } = 0.85f;

        public static event Action MixChanged;

        public static void ApplyFromConfig(RoomConfig cfg)
        {
            if (cfg == null)
                SetLive(false, 1f, 1f, 1f, 0.85f);
            else
                SetLive(cfg.AudioMuted, cfg.AudioMasterVolume, cfg.AudioPrintersVolume, cfg.AudioAmbientFansVolume, cfg.AudioCatVolume);
        }

        public static void SetLive(bool muted, float master, float printers, float ambientFans, float cat = 0.85f)
        {
            Muted = muted;
            MasterVolume = Mathf.Clamp01(master);
            PrintersVolume = Mathf.Clamp01(printers);
            AmbientFansVolume = Mathf.Clamp01(ambientFans);
            CatVolume = Mathf.Clamp01(cat);
            AudioListener.volume = Muted ? 0f : MasterVolume;
            MixChanged?.Invoke();
        }
    }

    /// <summary>
    /// Live Unity 6 URP graphics & performance applier (ported from Bullpen's GraphicsSettingsManager):
    /// adjusts URP renderScale, MSAA, shadow distance/quality, V-Sync, targetFrameRate, and Camera FOV.
    /// Uses reflection on GraphicsSettings.currentRenderPipeline so ComputerRoom.Core stays zero-coupling.
    /// </summary>
    public static class RoomGraphicsSettings
    {
        public static bool ShowFpsCounter { get; private set; }
        public static float TargetCameraFov { get; private set; } = 65f;
        public static float OverheadBrightness { get; private set; } = 1.0f;
        public static float OverheadWarmth { get; private set; } = 0.0f;
        public static event Action<float> CameraFovChanged;
        public static event Action OverheadLightingChanged;

        public static void ApplyPreset(RoomConfig cfg, string preset)
        {
            if (cfg == null) return;
            cfg.GraphicsPreset = preset;
            switch (preset)
            {
                case "Low":
                    cfg.RenderScale = 0.75f;
                    cfg.MsaaSamples = 1;
                    cfg.ShadowQuality = 0;
                    break;
                case "Medium":
                    cfg.RenderScale = 0.90f;
                    cfg.MsaaSamples = 2;
                    cfg.ShadowQuality = 1;
                    break;
                case "Ultra":
                    cfg.RenderScale = 1.0f;
                    cfg.MsaaSamples = 4;
                    cfg.ShadowQuality = 3;
                    break;
                default: // High
                    cfg.GraphicsPreset = "High";
                    cfg.RenderScale = 1.0f;
                    cfg.MsaaSamples = 2;
                    cfg.ShadowQuality = 2;
                    break;
            }
            ApplyFromConfig(cfg);
        }

        public static void ApplyFromConfig(RoomConfig cfg)
        {
            if (cfg == null) return;

            ShowFpsCounter = cfg.ShowFpsCounter;

            // 1. V-Sync & Max FPS cap
            QualitySettings.vSyncCount = cfg.VSyncEnabled ? 1 : 0;
            Application.targetFrameRate = cfg.VSyncEnabled ? -1 : (cfg.MaxFps > 0 ? cfg.MaxFps : -1);

            // 2. Shadows
            QualitySettings.shadows = cfg.ShadowQuality <= 0
                ? UnityEngine.ShadowQuality.Disable
                : (cfg.ShadowQuality == 1 ? UnityEngine.ShadowQuality.HardOnly : UnityEngine.ShadowQuality.All);

            // 3. URP RenderPipelineAsset (renderScale, msaaSampleCount, shadowDistance)
            try
            {
                var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
                if (rp != null)
                {
                    var t = rp.GetType();
                    var pScale = t.GetProperty("renderScale");
                    if (pScale != null && pScale.CanWrite)
                        pScale.SetValue(rp, Mathf.Clamp(cfg.RenderScale, 0.50f, 1.0f));

                    var pMsaa = t.GetProperty("msaaSampleCount");
                    if (pMsaa != null && pMsaa.CanWrite)
                        pMsaa.SetValue(rp, (cfg.MsaaSamples == 1 || cfg.MsaaSamples == 2 || cfg.MsaaSamples == 4) ? cfg.MsaaSamples : 2);

                    var pShadowDist = t.GetProperty("shadowDistance");
                    if (pShadowDist != null && pShadowDist.CanWrite)
                    {
                        float dist = cfg.ShadowQuality switch
                        {
                            0 => 0f,
                            1 => 14f,
                            2 => 26f,
                            _ => 42f
                        };
                        pShadowDist.SetValue(rp, dist);
                    }
                }
            }
            catch { }

            // 4. Main Camera FOV & Overhead Lighting
            TargetCameraFov = Mathf.Clamp(cfg.CameraFov <= 1f ? 65f : cfg.CameraFov, 55f, 90f);
            CameraFovChanged?.Invoke(TargetCameraFov);
            var cam = Camera.main;
            if (cam != null)
                cam.fieldOfView = TargetCameraFov;

            OverheadBrightness = Mathf.Clamp(cfg.OverheadBrightness <= 0.01f ? 1.0f : cfg.OverheadBrightness, 0.50f, 2.00f);
            OverheadWarmth = Mathf.Clamp(cfg.OverheadWarmth, -0.50f, 1.00f);
            OverheadLightingChanged?.Invoke();
        }
    }

    /// <summary>
    /// Zero-dependency native OS folder and file picker for Settings & First-Run path fields.
    /// Uses EditorUtility in Unity Editor and Windows Vista/10/11 IFileOpenDialog COM in Standalone builds.
    /// </summary>
    public static class NativeFileBrowser
    {
        public static string PickFolder(string title, string initialDirectory = "")
        {
#if UNITY_EDITOR
            string startDir = (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
                ? initialDirectory
                : "";
            string chosen = UnityEditor.EditorUtility.OpenFolderPanel(title ?? "Select Folder", startDir, "");
            return string.IsNullOrWhiteSpace(chosen) ? null : Path.GetFullPath(chosen);
#elif UNITY_STANDALONE_WIN
            return ShowWinFileOpenDialog(title ?? "Select Folder", initialDirectory, pickFolder: true);
#elif UNITY_STANDALONE_LINUX
            return ShowLinuxFileDialog(title ?? "Select Folder", initialDirectory, pickFolder: true);
#else
            return null;
#endif
        }

        public static string PickFile(string title, string initialDirectory = "", string extensions = "")
        {
#if UNITY_EDITOR
            string startDir = ResolveInitialDirectory(initialDirectory);
            string chosen = UnityEditor.EditorUtility.OpenFilePanel(title ?? "Select File", startDir, extensions ?? "");
            return string.IsNullOrWhiteSpace(chosen) ? null : Path.GetFullPath(chosen);
#elif UNITY_STANDALONE_WIN
            return ShowWinFileOpenDialog(title ?? "Select File", ResolveInitialDirectory(initialDirectory), pickFolder: false);
#elif UNITY_STANDALONE_LINUX
            return ShowLinuxFileDialog(title ?? "Select File", ResolveInitialDirectory(initialDirectory), pickFolder: false);
#else
            return null;
#endif
        }

        public static string SaveFile(string title, string initialDirectory = "", string defaultFileName = "")
        {
#if UNITY_EDITOR
            string startDir = ResolveInitialDirectory(initialDirectory);
            string chosen = UnityEditor.EditorUtility.SaveFilePanel(title ?? "Save File As", startDir, defaultFileName ?? "", "");
            return string.IsNullOrWhiteSpace(chosen) ? null : Path.GetFullPath(chosen);
#elif UNITY_STANDALONE_WIN
            return ShowWinFileSaveDialog(title ?? "Save File As", ResolveInitialDirectory(initialDirectory), defaultFileName ?? "");
#elif UNITY_STANDALONE_LINUX
            return ShowLinuxSaveDialog(title ?? "Save File As", ResolveInitialDirectory(initialDirectory), defaultFileName ?? "");
#else
            return null;
#endif
        }

        private static string ResolveInitialDirectory(string pathOrFile)
        {
            if (string.IsNullOrWhiteSpace(pathOrFile))
                return "";
            try
            {
                if (Directory.Exists(pathOrFile))
                    return Path.GetFullPath(pathOrFile);
                string parent = Path.GetDirectoryName(Path.GetFullPath(pathOrFile));
                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
                    return parent;
            }
            catch { }
            return "";
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, PreserveSig = true)]
        private static extern int SHCreateItemFromParsingName(
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszPath,
            IntPtr pbc,
            ref Guid riid,
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Interface)] out IShellItem ppv);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        [System.Runtime.InteropServices.ComImport]
        [System.Runtime.InteropServices.Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        private class FileOpenDialogCom { }

        [System.Runtime.InteropServices.ComImport]
        [System.Runtime.InteropServices.Guid("C0B4E2F3-BA21-4773-8DBA-335EC946EB8B")]
        private class FileSaveDialogCom { }

        [System.Runtime.InteropServices.ComImport]
        [System.Runtime.InteropServices.Guid("84BCCD23-5FDE-4CDB-AEA4-AF64B83D78AB")]
        [System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileSaveDialog
        {
            [System.Runtime.InteropServices.PreserveSig]
            int Show(IntPtr parent);
            void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
            void SetFileTypeIndex(uint iFileType);
            void GetFileTypeIndex(out uint piFileType);
            void Advise(IntPtr pfde, out uint pdwCookie);
            void Unadvise(uint dwCookie);
            void SetOptions(uint fos);
            void GetOptions(out uint pfos);
            void SetDefaultFolder(IShellItem psi);
            void SetFolder(IShellItem psi);
            void GetFolder(out IShellItem ppsi);
            void GetCurrentSelection(out IShellItem ppsi);
            void SetFileName([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszName);
            void GetFileName([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] out string pszName);
            void SetTitle([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszTitle);
            void SetOkButtonLabel([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszText);
            void SetFileNameLabel([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszLabel);
            void GetResult(out IShellItem ppsi);
            void AddPlace(IShellItem psi, int alignment);
            void SetDefaultExtension([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszDefaultExtension);
            void Close(int hr);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr pFilter);
        }

        [System.Runtime.InteropServices.ComImport]
        [System.Runtime.InteropServices.Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
        [System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem ppsi);
            void GetDisplayName(uint sigdnName, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] out string ppszName);
            void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
            void Compare(IShellItem psi, uint hint, out int piOrder);
        }

        [System.Runtime.InteropServices.ComImport]
        [System.Runtime.InteropServices.Guid("d57c7288-d4ad-4768-be02-9d969532d960")]
        [System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOpenDialog
        {
            [System.Runtime.InteropServices.PreserveSig]
            int Show(IntPtr parent);
            void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
            void SetFileTypeIndex(uint iFileType);
            void GetFileTypeIndex(out uint piFileType);
            void Advise(IntPtr pfde, out uint pdwCookie);
            void Unadvise(uint dwCookie);
            void SetOptions(uint fos);
            void GetOptions(out uint pfos);
            void SetDefaultFolder(IShellItem psi);
            void SetFolder(IShellItem psi);
            void GetFolder(out IShellItem ppsi);
            void GetCurrentSelection(out IShellItem ppsi);
            void SetFileName([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszName);
            void GetFileName([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] out string pszName);
            void SetTitle([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszTitle);
            void SetOkButtonLabel([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszText);
            void SetFileNameLabel([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszLabel);
            void GetResult(out IShellItem ppsi);
            void AddPlace(IShellItem psi, int alignment);
            void SetDefaultExtension([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszDefaultExtension);
            void Close(int hr);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr pFilter);
            void GetResults(out IntPtr ppenum);
            void GetSelectedItems(out IntPtr ppsai);
        }

        private static string ShowWinFileOpenDialog(string title, string initialDirectory, bool pickFolder)
        {
            const uint FOS_NOCHANGEDIR = 0x00000008u;
            const uint FOS_PICKFOLDERS = 0x00000020u;
            const uint FOS_FORCEFILESYSTEM = 0x00000040u;
            const uint SIGDN_FILESYSPATH = 0x80058000u;

            IFileOpenDialog dialog = null;
            try
            {
                dialog = (IFileOpenDialog)new FileOpenDialogCom();
                dialog.GetOptions(out uint options);
                options |= FOS_FORCEFILESYSTEM | FOS_NOCHANGEDIR;
                if (pickFolder) options |= FOS_PICKFOLDERS;
                dialog.SetOptions(options);
                if (!string.IsNullOrWhiteSpace(title))
                    dialog.SetTitle(title);

                if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
                {
                    var iidShellItem = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
                    if (SHCreateItemFromParsingName(Path.GetFullPath(initialDirectory), IntPtr.Zero, ref iidShellItem, out IShellItem folderItem) == 0 && folderItem != null)
                    {
                        dialog.SetFolder(folderItem);
                        System.Runtime.InteropServices.Marshal.ReleaseComObject(folderItem);
                    }
                }

                int hr = dialog.Show(GetActiveWindow());
                if (hr != 0)
                    return null;

                dialog.GetResult(out IShellItem resultItem);
                if (resultItem == null)
                    return null;

                try
                {
                    resultItem.GetDisplayName(SIGDN_FILESYSPATH, out string path);
                    return string.IsNullOrWhiteSpace(path) ? null : path;
                }
                finally
                {
                    System.Runtime.InteropServices.Marshal.ReleaseComObject(resultItem);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[NativeFileBrowser] Dialog failed: {ex.Message}");
                return null;
            }
            finally
            {
                if (dialog != null)
                    System.Runtime.InteropServices.Marshal.ReleaseComObject(dialog);
            }
        }

        private static string ShowWinFileSaveDialog(string title, string initialDirectory, string defaultFileName)
        {
            const uint FOS_OVERWRITEPROMPT = 0x00000002u;
            const uint FOS_NOCHANGEDIR = 0x00000008u;
            const uint FOS_FORCEFILESYSTEM = 0x00000040u;
            const uint SIGDN_FILESYSPATH = 0x80058000u;

            IFileSaveDialog dialog = null;
            try
            {
                dialog = (IFileSaveDialog)new FileSaveDialogCom();
                dialog.GetOptions(out uint options);
                options |= FOS_OVERWRITEPROMPT | FOS_FORCEFILESYSTEM | FOS_NOCHANGEDIR;
                dialog.SetOptions(options);
                if (!string.IsNullOrWhiteSpace(title))
                    dialog.SetTitle(title);
                if (!string.IsNullOrWhiteSpace(defaultFileName))
                    dialog.SetFileName(defaultFileName);

                if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
                {
                    var iidShellItem = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
                    if (SHCreateItemFromParsingName(Path.GetFullPath(initialDirectory), IntPtr.Zero, ref iidShellItem, out IShellItem folderItem) == 0 && folderItem != null)
                    {
                        dialog.SetFolder(folderItem);
                        System.Runtime.InteropServices.Marshal.ReleaseComObject(folderItem);
                    }
                }

                int hr = dialog.Show(GetActiveWindow());
                if (hr != 0)
                    return null;

                dialog.GetResult(out IShellItem resultItem);
                if (resultItem == null)
                    return null;

                try
                {
                    resultItem.GetDisplayName(SIGDN_FILESYSPATH, out string path);
                    return string.IsNullOrWhiteSpace(path) ? null : path;
                }
                finally
                {
                    System.Runtime.InteropServices.Marshal.ReleaseComObject(resultItem);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[NativeFileBrowser] Save dialog failed: {ex.Message}");
                return null;
            }
            finally
            {
                if (dialog != null)
                    System.Runtime.InteropServices.Marshal.ReleaseComObject(dialog);
            }
        }
#elif UNITY_STANDALONE_LINUX && !UNITY_EDITOR
        private static string ShowLinuxFileDialog(string title, string initialDirectory, bool pickFolder)
        {
            string safeTitle = (title ?? (pickFolder ? "Select Folder" : "Select File")).Replace("\"", "\\\"");
            string startDir = ResolveInitialDirectory(initialDirectory);
            string safeStart = !string.IsNullOrEmpty(startDir) ? startDir.TrimEnd('/') + "/" : "";

            // Try zenity (GNOME/GTK — Ubuntu, Fedora, Mint, Debian, Pop!_OS) first
            string zenityArgs = pickFolder
                ? $"--file-selection --directory --title=\"{safeTitle}\""
                : $"--file-selection --title=\"{safeTitle}\"";
            if (!string.IsNullOrEmpty(safeStart))
                zenityArgs += $" --filename=\"{safeStart.Replace("\"", "\\\"")}\"";

            if (TryRunLinuxDialog("zenity", zenityArgs, out string zenityResult))
                return zenityResult;

            // Fallback to kdialog (KDE Plasma)
            string kdialogArgs = pickFolder
                ? $"--getexistingdirectory \"{(string.IsNullOrEmpty(safeStart) ? "." : safeStart.Replace("\"", "\\\""))}\" --title \"{safeTitle}\""
                : $"--getopenfilename \"{(string.IsNullOrEmpty(safeStart) ? "." : safeStart.Replace("\"", "\\\""))}\" --title \"{safeTitle}\"";

            if (TryRunLinuxDialog("kdialog", kdialogArgs, out string kdialogResult))
                return kdialogResult;

            return null;
        }

        private static string ShowLinuxSaveDialog(string title, string initialDirectory, string defaultFileName)
        {
            string safeTitle = (title ?? "Save File As").Replace("\"", "\\\"");
            string startDir = ResolveInitialDirectory(initialDirectory);
            string suggested = !string.IsNullOrEmpty(startDir)
                ? Path.Combine(startDir, string.IsNullOrWhiteSpace(defaultFileName) ? "host_file.txt" : defaultFileName)
                : (defaultFileName ?? "host_file.txt");

            string zenityArgs = $"--file-selection --save --confirm-overwrite --title=\"{safeTitle}\" --filename=\"{suggested.Replace("\"", "\\\"")}\"";
            if (TryRunLinuxDialog("zenity", zenityArgs, out string zenityResult))
                return zenityResult;

            string kdialogArgs = $"--getsavefilename \"{suggested.Replace("\"", "\\\"")}\" --title \"{safeTitle}\"";
            if (TryRunLinuxDialog("kdialog", kdialogArgs, out string kdialogResult))
                return kdialogResult;

            return null;
        }

        private static bool TryRunLinuxDialog(string binary, string args, out string selectedPath)
        {
            selectedPath = null;
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = binary,
                    Arguments = args,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using (var proc = System.Diagnostics.Process.Start(psi))
                {
                    if (proc == null) return false;
                    string output = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit();
                    if (proc.ExitCode == 0 && !string.IsNullOrWhiteSpace(output))
                        selectedPath = output.Trim();
                    return true; // Dialog ran (either selected or user cancelled)
                }
            }
            catch
            {
                return false; // Binary not installed
            }
        }
#endif
    }

    public sealed class RoomProfileSummary
    {
        public string Name = "";
        public string FilePath = "";
        public string HerculesBaseUrl = "";
        public string MainframeOs = "MVS38J";
        public string HardwareEra = "Auto";
        public string BundledHerculesDirectory = "";
        public bool IsRemoteProfile;
    }

    /// <summary>
    /// Manages named Computer Room connection/system profiles (e.g. Local MVS TK5, Local VM/370-CE,
    /// Remote z/OS ADCD, etc.) stored under &lt;ProfileDirectory&gt;/profiles/*.json so a single
    /// Computer Room installation can switch effortlessly between local and remote mainframe setups.
    /// </summary>
    public static class RoomProfileService
    {
        public static string ProfilesDirectory
        {
            get
            {
                // When using <AppDir>/Profiles directly, store named profile JSONs right alongside computer_room_config.json
                string dir = RoomConfigService.IsUsingLocalAppProfilesDirectory
                    ? RoomConfigService.ProfileDirectory
                    : Path.Combine(RoomConfigService.ProfileDirectory, "profiles");
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string SanitizeProfileFileName(string name)
        {
            string raw = (name ?? "").Trim();
            if (string.IsNullOrEmpty(raw))
                return "Default";
            var sb = new System.Text.StringBuilder(raw.Length);
            foreach (char c in raw)
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == ' ')
                    sb.Append(c);
            }
            string clean = sb.ToString().Trim();
            return string.IsNullOrEmpty(clean) ? "Default" : clean;
        }

        public static string GetProfilePath(string profileName)
        {
            return Path.Combine(ProfilesDirectory, SanitizeProfileFileName(profileName) + ".json");
        }

        public static void EnsureDefaultProfileExists(RoomConfig currentConfig)
        {
            try
            {
                string dir = ProfilesDirectory;
                var existing = Directory.GetFiles(dir, "*.json", SearchOption.TopDirectoryOnly);
                int namedCount = 0;
                for (int i = 0; i < existing.Length; i++)
                {
                    if (!string.Equals(Path.GetFileName(existing[i]), "computer_room_config.json", StringComparison.OrdinalIgnoreCase))
                        namedCount++;
                }
                if (namedCount == 0 && currentConfig != null)
                {
                    string name = string.IsNullOrWhiteSpace(currentConfig.ProfileName) ? "Default" : currentConfig.ProfileName.Trim();
                    currentConfig.ProfileName = name;
                    SaveProfile(name, currentConfig);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RoomProfileService] EnsureDefaultProfileExists failed: {ex.Message}");
            }
        }

        public static void EnsureBundledProfilesExist()
        {
            try
            {
                string tk5Dir = BundledTk5Launcher.DetectBundledTk5OnlyDirectory();
                if (!string.IsNullOrWhiteSpace(tk5Dir))
                {
                    string tk5ProfPath = GetProfilePath("MVS-TK5");
                    if (!File.Exists(tk5ProfPath))
                    {
                        var cfg = CreateFromTemplate("MVS-TK5", "LocalTk5", null, tk5Dir);
                        SaveProfile("MVS-TK5", cfg);
                    }
                }

                string vmDir = BundledTk5Launcher.DetectBundledVm370Directory();
                if (!string.IsNullOrWhiteSpace(vmDir))
                {
                    string vmProfPath = GetProfilePath("VM370-CE");
                    if (!File.Exists(vmProfPath))
                    {
                        var cfg = CreateFromTemplate("VM370-CE", "LocalVm370", null, vmDir);
                        SaveProfile("VM370-CE", cfg);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RoomProfileService] EnsureBundledProfilesExist failed: {ex.Message}");
            }
        }

        public static List<RoomProfileSummary> ListProfiles(RoomConfig currentConfig = null)
        {
            EnsureBundledProfilesExist();
            if (currentConfig != null)
                EnsureDefaultProfileExists(currentConfig);

            var list = new List<RoomProfileSummary>();
            try
            {
                string dir = ProfilesDirectory;
                var files = Directory.GetFiles(dir, "*.json", SearchOption.TopDirectoryOnly);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (var file in files)
                {
                    if (string.Equals(Path.GetFileName(file), "computer_room_config.json", StringComparison.OrdinalIgnoreCase))
                        continue;
                    try
                    {
                        var json = File.ReadAllText(file);
                        var cfg = JsonUtility.FromJson<RoomConfig>(json);
                        if (cfg == null) continue;
                        string displayName = string.IsNullOrWhiteSpace(cfg.ProfileName)
                            ? Path.GetFileNameWithoutExtension(file)
                            : cfg.ProfileName.Trim();
                        list.Add(new RoomProfileSummary
                        {
                            Name = displayName,
                            FilePath = file,
                            HerculesBaseUrl = cfg.HerculesBaseUrl ?? "",
                            MainframeOs = string.IsNullOrWhiteSpace(cfg.MainframeOs) ? "MVS38J" : cfg.MainframeOs,
                            HardwareEra = string.IsNullOrWhiteSpace(cfg.HardwareEra) ? "Auto" : cfg.HardwareEra,
                            BundledHerculesDirectory = cfg.BundledHerculesDirectory ?? "",
                            IsRemoteProfile = cfg.IsRemoteProfile || string.IsNullOrWhiteSpace(cfg.BundledHerculesDirectory)
                        });
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[RoomProfileService] Failed to parse profile '{file}': {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RoomProfileService] ListProfiles failed: {ex.Message}");
            }
            return list;
        }

        public static bool SaveProfile(string profileName, RoomConfig config)
        {
            if (config == null) return false;
            try
            {
                string cleanName = SanitizeProfileFileName(profileName);
                config.ProfileName = cleanName;
                string path = GetProfilePath(cleanName);
                File.WriteAllText(path, JsonUtility.ToJson(config, true));
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RoomProfileService] Failed to save profile '{profileName}': {ex.Message}");
                return false;
            }
        }

        public static RoomConfig LoadProfile(string profileName, out string error)
        {
            error = null;
            string path = GetProfilePath(profileName);
            if (!File.Exists(path))
            {
                error = $"Profile '{profileName}' not found.";
                return null;
            }
            var cfg = RoomConfigService.LoadFromPath(path, out error);
            if (cfg != null)
                cfg.ProfileName = SanitizeProfileFileName(profileName);
            return cfg;
        }

        public static bool DeleteProfile(string profileName, out string error)
        {
            error = null;
            var all = ListProfiles();
            if (all.Count <= 1)
            {
                error = "Cannot delete the last remaining profile.";
                return false;
            }
            string path = GetProfilePath(profileName);
            if (!File.Exists(path))
            {
                error = $"Profile '{profileName}' does not exist.";
                return false;
            }
            try
            {
                File.Delete(path);
                return true;
            }
            catch (Exception ex)
            {
                error = $"Delete failed: {ex.Message}";
                return false;
            }
        }

        public static RoomConfig CreateFromTemplate(string profileName, string templateKey, RoomConfig current, string initialUrlOrDir = "")
        {
            string cleanName = SanitizeProfileFileName(profileName);
            RoomConfig cfg;

            if (string.Equals(templateKey, "Clone", StringComparison.OrdinalIgnoreCase) && current != null)
            {
                cfg = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(current));
                cfg.ProfileName = cleanName;
                cfg.FirstRunCompleted = true;
                return cfg;
            }

            cfg = new RoomConfig
            {
                FirstRunCompleted = true,
                ProfileName = cleanName,
                AudioMuted = current != null && current.AudioMuted,
                AudioMasterVolume = current != null ? current.AudioMasterVolume : 1.0f,
                AudioPrintersVolume = current != null ? current.AudioPrintersVolume : 1.0f,
                AudioAmbientFansVolume = current != null ? current.AudioAmbientFansVolume : 1.0f,
                AudioCatVolume = current != null ? current.AudioCatVolume : 0.85f,
                EnableRoomCat = current == null || current.EnableRoomCat,
                EnableRoomCe = current == null || current.EnableRoomCe
            };

            switch (templateKey)
            {
                case "RemoteZos":
                    cfg.IsRemoteProfile = true;
                    cfg.BundledHerculesDirectory = "";
                    cfg.HerculesLaunchCommand = "";
                    cfg.HerculesBaseUrl = !string.IsNullOrWhiteSpace(initialUrlOrDir) ? initialUrlOrDir.Trim() : "http://192.168.1.10:8038";
                    cfg.MainframeOs = "ZOS";
                    cfg.HardwareEra = "zEnterprise";
                    cfg.ScpPrefix = ".";
                    cfg.AutoGeneratePrinterPdfs = false;
                    break;
                case "RemoteHercules":
                    cfg.IsRemoteProfile = true;
                    cfg.BundledHerculesDirectory = "";
                    cfg.HerculesLaunchCommand = "";
                    cfg.HerculesBaseUrl = !string.IsNullOrWhiteSpace(initialUrlOrDir) ? initialUrlOrDir.Trim() : "http://127.0.0.1:8038";
                    cfg.MainframeOs = "MVS38J";
                    cfg.HardwareEra = "Auto";
                    break;
                case "LocalVm370":
                    cfg.IsRemoteProfile = false;
                    cfg.MainframeOs = "VM370";
                    cfg.HardwareEra = "Auto";
                    cfg.HerculesBaseUrl = "http://127.0.0.1:8038";
                    if (!string.IsNullOrWhiteSpace(initialUrlOrDir))
                    {
                        cfg.BundledHerculesDirectory = initialUrlOrDir.Trim();
                        BundledTk5Launcher.ApplyTk5ConfigDefaults(cfg, cfg.BundledHerculesDirectory);
                    }
                    break;
                default: // "LocalTk5"
                    cfg.IsRemoteProfile = false;
                    cfg.MainframeOs = "MVS38J";
                    cfg.HardwareEra = "Auto";
                    cfg.HerculesBaseUrl = "http://127.0.0.1:8038";
                    if (!string.IsNullOrWhiteSpace(initialUrlOrDir))
                    {
                        cfg.BundledHerculesDirectory = initialUrlOrDir.Trim();
                        BundledTk5Launcher.ApplyTk5ConfigDefaults(cfg, cfg.BundledHerculesDirectory);
                    }
                    break;
            }

            cfg.EnsurePlatformDefaults();
            return cfg;
        }
    }
}
