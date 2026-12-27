using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Threading.Tasks;
using UnityEngine;

namespace ComputerRoom.Core
{
    public struct Tk5LaunchResult
    {
        public bool Success;
        public bool AlreadyRunning;
        public bool ConflictDetected;
        public string Message;
        public string Tk5Directory;
    }

    public struct HerculesConflictInfo
    {
        public bool HasConflict;
        public string RunningDescription;
        public string TargetDescription;
        public string Message;
    }

    /// <summary>
    /// Detects and launches a bundled MVS 3.8j TK5 Hercules installation (mvs-tk5)
    /// so new users can start Hercules and enter the Computer Room in one click.
    /// Exiting Computer Room never terminates the launched Hercules process.
    /// </summary>
    public static class BundledTk5Launcher
    {
        public const int DefaultTk5HttpPort = 8038;
        public const int DefaultTk5Tn3270Port = 3270;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        public const string DefaultTk5LaunchCommand = "mvs.bat";
        public const string DefaultVm370LaunchCommand = "vm370ce-headless.cmd";
#else
        public const string DefaultTk5LaunchCommand = "./mvs";
        public const string DefaultVm370LaunchCommand = "./vm370ce-headless.sh";
#endif

        public static bool CanLaunchHercules(string workingDir, string launchCommand)
        {
            if (!string.IsNullOrWhiteSpace(launchCommand))
            {
                string trimmed = launchCommand.Trim();
                // Allow either a direct executable/script file path (absolute or relative to workingDir) or a shell command line
                if (File.Exists(trimmed))
                    return true;
                if (!string.IsNullOrWhiteSpace(workingDir) && Directory.Exists(workingDir))
                    return true;
                // Even without workingDir, allow explicit command strings that reference an existing file or command
                return trimmed.IndexOf(' ') > 0;
            }

            return IsValidTk5Directory(workingDir) || IsValidVm370Directory(workingDir);
        }

        public static string ResolveLaunchCommand(string workingDir, string configuredCommand)
        {
            if (!string.IsNullOrWhiteSpace(configuredCommand))
                return configuredCommand.Trim();
            if (IsValidVm370Directory(workingDir))
            {
                if (File.Exists(Path.Combine(workingDir, DefaultVm370LaunchCommand.TrimStart('.', '/'))))
                    return DefaultVm370LaunchCommand;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                return File.Exists(Path.Combine(workingDir, "vm370ce.cmd")) ? "vm370ce.cmd" : DefaultVm370LaunchCommand;
#else
                return File.Exists(Path.Combine(workingDir, "vm370ce.sh")) ? "./vm370ce.sh" : DefaultVm370LaunchCommand;
#endif
            }
            if (IsValidTk5Directory(workingDir))
                return DefaultTk5LaunchCommand;
            return "";
        }

        public static string GetBundledSystemDisplayName(string dir)
        {
            if (IsValidVm370Directory(dir))
                return "VM/370 Community Edition";
            if (IsValidTk5Directory(dir))
                return "MVS 3.8j TK5";
            return "Bundled Hercules System";
        }

        private static string[] GetBundleSearchBases()
        {
            var dataParent = Directory.GetParent(Application.dataPath)?.FullName;
#if UNITY_EDITOR
            var grandParent = dataParent != null ? Directory.GetParent(dataParent)?.FullName : null;
            var greatGrandParent = grandParent != null ? Directory.GetParent(grandParent)?.FullName : null;
            return new[] { dataParent, grandParent, greatGrandParent, RoomConfigService.ProfileDirectory };
#else
            return new[] { dataParent, RoomConfigService.ProfileDirectory };
#endif
        }

        public static string DetectBundledTk5OnlyDirectory(string configuredDirectory = null)
        {
            if (IsValidTk5Directory(configuredDirectory))
                return Path.GetFullPath(configuredDirectory);

            foreach (var baseDir in GetBundleSearchBases())
            {
                if (string.IsNullOrWhiteSpace(baseDir)) continue;
                string candidate = Path.Combine(baseDir, "mvs-tk5");
                if (IsValidTk5Directory(candidate))
                    return Path.GetFullPath(candidate);
            }
            return null;
        }

        public static string DetectBundledVm370Directory(string configuredDirectory = null)
        {
            if (IsValidVm370Directory(configuredDirectory))
                return Path.GetFullPath(configuredDirectory);

            string[] vmFolders = { "VM370CE.V1.R1.2", "vm370ce" };
            foreach (var baseDir in GetBundleSearchBases())
            {
                if (string.IsNullOrWhiteSpace(baseDir)) continue;
                foreach (var folder in vmFolders)
                {
                    string candidate = Path.Combine(baseDir, folder);
                    if (IsValidVm370Directory(candidate))
                        return Path.GetFullPath(candidate);
                }
            }
            return null;
        }

        public static string DetectBundledTk5Directory(string configuredDirectory = null)
        {
            if (IsValidTk5Directory(configuredDirectory) || IsValidVm370Directory(configuredDirectory))
                return Path.GetFullPath(configuredDirectory);

            string[] folderNames = { "mvs-tk5", "VM370CE.V1.R1.2", "vm370ce" };

            foreach (var baseDir in GetBundleSearchBases())
            {
                if (string.IsNullOrWhiteSpace(baseDir)) continue;
                foreach (var folder in folderNames)
                {
                    string candidate = Path.Combine(baseDir, folder);
                    if (IsValidTk5Directory(candidate) || IsValidVm370Directory(candidate))
                        return Path.GetFullPath(candidate);
                }
            }

            return null;
        }

        public static bool IsValidVm370Directory(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                return false;

            bool hasConfig = File.Exists(Path.Combine(dir, "vm370ce.conf"));
            bool hasStartupScript =
                File.Exists(Path.Combine(dir, "vm370ce-headless.cmd")) ||
                File.Exists(Path.Combine(dir, "vm370ce-headless.sh")) ||
                File.Exists(Path.Combine(dir, "vm370ce.cmd")) ||
                File.Exists(Path.Combine(dir, "vm370ce.sh"));
            return hasConfig && hasStartupScript;
        }

        public static bool IsValidTk5Directory(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                return false;

            bool hasStartupScript =
                File.Exists(Path.Combine(dir, "mvs.bat")) ||
                File.Exists(Path.Combine(dir, "mvs"));
            bool hasConfig = File.Exists(Path.Combine(dir, "conf", "tk5.cnf"));
            return hasStartupScript && hasConfig;
        }

        public static void ApplyTk5ConfigDefaults(RoomConfig config, string tk5Dir)
        {
            if (config == null || string.IsNullOrWhiteSpace(tk5Dir)) return;

            string fullDir = Path.GetFullPath(tk5Dir);
            config.BundledHerculesDirectory = fullDir;
            config.HerculesBaseUrl = $"http://127.0.0.1:{DefaultTk5HttpPort}";
            config.BasicAuthUsername = "";
            config.BasicAuthPassword = "";
            config.Tn3270Port = DefaultTk5Tn3270Port;
            config.UseOfflineSimulation = false;
            config.AutoConnectJ3270OnStart = true;

            if (IsValidVm370Directory(fullDir))
            {
                config.MainframeOs = "VM370";
                if (string.IsNullOrWhiteSpace(config.HerculesLaunchCommand))
                    config.HerculesLaunchCommand = ResolveLaunchCommand(fullDir, "");

                string ioDir = Path.Combine(fullDir, "io");
                config.TapeDirectory = ioDir;
                config.CardReaderDirectory = ioDir;
                config.CardPunchDirectory = ioDir;
                config.PrinterOutputDirectory = ioDir;
                if (string.IsNullOrWhiteSpace(config.ManualsDirectory))
                    config.ManualsDirectory = fullDir;
            }
            else
            {
                config.MainframeOs = "MVS38J";
                if (string.IsNullOrWhiteSpace(config.HerculesLaunchCommand))
                    config.HerculesLaunchCommand = DefaultTk5LaunchCommand;

                config.TapeDirectory = Path.Combine(fullDir, "tape");
                string jclDir = Path.Combine(fullDir, "jcl");
                string rdrDir = Path.Combine(fullDir, "rdr");
                config.CardReaderDirectory = Directory.Exists(jclDir) ? jclDir : rdrDir;
                config.CardPunchDirectory = Path.Combine(fullDir, "pch");
                config.PrinterOutputDirectory = Path.Combine(fullDir, "prt");
            }

            // Default local bundles print locally rather than to an external Flashback server.
            if (!string.IsNullOrWhiteSpace(config.FlashbackPrinterUrl) &&
                config.FlashbackPrinterUrl.Contains("zospi.nmare.net", StringComparison.OrdinalIgnoreCase))
            {
                config.FlashbackPrinterUrl = "";
            }
        }

        public static bool IsHerculesProcessRunning()
        {
            return GetRunningHerculesExecutablePaths().Count > 0;
        }

        private static System.Collections.Generic.List<string> GetRunningHerculesExecutablePaths()
        {
            var results = new System.Collections.Generic.List<string>();
            string[] names = { "hercules", "hercules64" };
            foreach (var name in names)
            {
                try
                {
                    var procs = Process.GetProcessesByName(name);
                    if (procs == null) continue;
                    foreach (var p in procs)
                    {
                        try
                        {
                            string exePath = "";
                            try { exePath = p.MainModule?.FileName ?? ""; } catch { }
#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
                            // On Linux, also inspect /proc/<pid>/cwd so a system-installed /usr/bin/hercules
                            // still reveals which mainframe directory it was launched from.
                            try
                            {
                                string cmdlinePath = $"/proc/{p.Id}/cmdline";
                                if (File.Exists(cmdlinePath))
                                {
                                    string cmd = File.ReadAllText(cmdlinePath).Replace('\0', ' ').Trim();
                                    if (!string.IsNullOrWhiteSpace(cmd))
                                        exePath = string.IsNullOrEmpty(exePath) ? cmd : $"{exePath} ({cmd})";
                                }
                            }
                            catch { }
#endif
                            results.Add(exePath);
                        }
                        finally
                        {
                            try { p.Dispose(); } catch { }
                        }
                    }
                }
                catch { }
            }
            return results;
        }

        private static string NormalizeDirPrefix(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            try
            {
                return Path.GetFullPath(path).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            }
            catch
            {
                return path.Trim().TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            }
        }

        private static string DescribeRunningHerculesSource(string exeOrCmd)
        {
            if (string.IsNullOrWhiteSpace(exeOrCmd))
                return "another Hercules instance";
            if (exeOrCmd.IndexOf("mvs-tk5", StringComparison.OrdinalIgnoreCase) >= 0)
                return $"MVS 3.8j TK5 ({exeOrCmd})";
            if (exeOrCmd.IndexOf("VM370CE", StringComparison.OrdinalIgnoreCase) >= 0 ||
                exeOrCmd.IndexOf("vm370", StringComparison.OrdinalIgnoreCase) >= 0)
                return $"VM/370 Community Edition ({exeOrCmd})";
            return exeOrCmd;
        }

        /// <summary>
        /// Checks whether an already-running local Hercules process belongs to a different mainframe
        /// installation/profile than <paramref name="targetDir"/> (for example, MVS TK5 is running
        /// while the user launches the VM/370-CE profile).
        /// </summary>
        public static async Task<HerculesConflictInfo> CheckRunningHerculesConflictAsync(
            string targetDir,
            string targetMainframeOs = "",
            string httpHost = "127.0.0.1",
            int httpPort = DefaultTk5HttpPort)
        {
            var none = new HerculesConflictInfo { HasConflict = false };
            if (string.IsNullOrWhiteSpace(targetDir))
                return none;

            string targetPrefix = NormalizeDirPrefix(targetDir);
            string targetLabel = GetBundledSystemDisplayName(targetDir);
            bool targetIsVm = IsValidVm370Directory(targetDir) ||
                string.Equals(targetMainframeOs, "VM370", StringComparison.OrdinalIgnoreCase);
            bool targetIsTk5 = IsValidTk5Directory(targetDir) ||
                string.Equals(targetMainframeOs, "MVS38J", StringComparison.OrdinalIgnoreCase);

            var runningPaths = GetRunningHerculesExecutablePaths();
            if (runningPaths.Count == 0)
                return none;

            // 1) Process executable / command-line directory check
            bool anyMatchedTarget = false;
            string mismatchedSource = null;
            foreach (var rp in runningPaths)
            {
                if (string.IsNullOrWhiteSpace(rp))
                    continue;
                if (rp.IndexOf(targetPrefix, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    rp.IndexOf(targetDir.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    anyMatchedTarget = true;
                    break;
                }
                if (mismatchedSource == null)
                    mismatchedSource = rp;
            }

            if (anyMatchedTarget)
                return none;

            if (!string.IsNullOrWhiteSpace(mismatchedSource))
            {
                string runningDesc = DescribeRunningHerculesSource(mismatchedSource);
                return new HerculesConflictInfo
                {
                    HasConflict = true,
                    RunningDescription = runningDesc,
                    TargetDescription = $"{targetLabel} ({targetDir})",
                    Message =
                        $"Hercules is already running for {runningDesc}, which does not match this profile ({targetLabel} at {targetDir}).\n\n" +
                        $"Running two Hercules instances on port {httpPort} or connecting to the wrong OS will cause conflicts. " +
                        $"Please shut down the running Hercules first, or click 'Connect Anyway' if you intend to attach to it."
                };
            }

            // 2) Fallback: if MainModule was inaccessible (e.g., elevated Hercules process),
            //    inspect the live HTTP device list for obvious MVS-TK5 vs VM/370-CE DASD signatures.
            string devListBody = await TryFetchDeviceListBodyAsync(httpHost, httpPort, 1500);
            if (!string.IsNullOrEmpty(devListBody))
            {
                bool runningLooksVm = devListBody.IndexOf("vm3350", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      devListBody.IndexOf("vm370", StringComparison.OrdinalIgnoreCase) >= 0;
                bool runningLooksTk5 = devListBody.IndexOf("mvsres", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       devListBody.IndexOf("tk5", StringComparison.OrdinalIgnoreCase) >= 0;

                if ((targetIsVm && runningLooksTk5 && !runningLooksVm) ||
                    (targetIsTk5 && runningLooksVm && !runningLooksTk5))
                {
                    string runningLabel = runningLooksVm ? "VM/370 Community Edition" : "MVS 3.8j TK5";
                    return new HerculesConflictInfo
                    {
                        HasConflict = true,
                        RunningDescription = runningLabel,
                        TargetDescription = $"{targetLabel} ({targetDir})",
                        Message =
                            $"Hercules on {httpHost}:{httpPort} appears to be running {runningLabel}, " +
                            $"which does not match this profile ({targetLabel}).\n\n" +
                            $"Please shut down the running Hercules cleanly before starting {targetLabel}, " +
                            $"or click 'Connect Anyway' to attach to the running system."
                    };
                }
            }

            return none;
        }

        private static async Task<string> TryFetchDeviceListBodyAsync(string host, int port, int timeoutMs)
        {
            try
            {
                using (var tcp = new TcpClient())
                {
                    var connectTask = tcp.ConnectAsync(host, port);
                    if (await Task.WhenAny(connectTask, Task.Delay(timeoutMs)) != connectTask)
                        return null;
                    await connectTask;

                    var stream = tcp.GetStream();
                    var req = System.Text.Encoding.ASCII.GetBytes(
                        $"GET /cgi-bin/debug/device/list HTTP/1.0\r\nHost: {host}:{port}\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(req, 0, req.Length);

                    using (var ms = new MemoryStream())
                    {
                        var buf = new byte[4096];
                        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                        while (DateTime.UtcNow < deadline)
                        {
                            int remaining = Math.Max(100, (int)(deadline - DateTime.UtcNow).TotalMilliseconds);
                            var readTask = stream.ReadAsync(buf, 0, buf.Length);
                            if (await Task.WhenAny(readTask, Task.Delay(remaining)) != readTask)
                                break;
                            int n = await readTask;
                            if (n <= 0) break;
                            ms.Write(buf, 0, n);
                            if (ms.Length >= 512 * 1024) break;
                        }
                        try { tcp.Client.Shutdown(SocketShutdown.Both); } catch { }
                        return ms.Length > 0 ? System.Text.Encoding.ASCII.GetString(ms.ToArray()) : null;
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        public static async Task<bool> IsPortListeningAsync(string host, int port, int timeoutMs = 800)
        {
            try
            {
                using (var tcp = new TcpClient())
                {
                    var connectTask = tcp.ConnectAsync(host, port);
                    var completed = await Task.WhenAny(connectTask, Task.Delay(timeoutMs));
                    if (completed != connectTask)
                        return false;
                    await connectTask;
                    return tcp.Connected;
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Verifies Hercules HTTP server is responding AND has finished loading its device table
        /// (/cgi-bin/debug/device/list returns HTTP 200 with populated device rows).
        /// </summary>
        public static async Task<bool> IsHttpReadyAsync(string host, int port, int timeoutMs = 2000)
        {
            try
            {
                using (var tcp = new TcpClient())
                {
                    var connectTask = tcp.ConnectAsync(host, port);
                    if (await Task.WhenAny(connectTask, Task.Delay(timeoutMs)) != connectTask)
                        return false;
                    await connectTask;

                    var stream = tcp.GetStream();
                    var req = System.Text.Encoding.ASCII.GetBytes(
                        $"GET /cgi-bin/debug/device/list HTTP/1.0\r\nHost: {host}:{port}\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(req, 0, req.Length);

                    using (var ms = new MemoryStream())
                    {
                        var buf = new byte[4096];
                        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                        while (DateTime.UtcNow < deadline)
                        {
                            int remaining = Math.Max(100, (int)(deadline - DateTime.UtcNow).TotalMilliseconds);
                            var readTask = stream.ReadAsync(buf, 0, buf.Length);
                            if (await Task.WhenAny(readTask, Task.Delay(remaining)) != readTask)
                                break;
                            int n = await readTask;
                            if (n <= 0)
                                break;
                            ms.Write(buf, 0, n);
                            // Drain full response cleanly to EOF so we never send a mid-response TCP RST to Hercules httpserv.c
                            if (ms.Length >= 512 * 1024)
                                break;
                        }

                        try { tcp.Client.Shutdown(System.Net.Sockets.SocketShutdown.Both); } catch { }

                        if (ms.Length == 0) return false;
                        string head = System.Text.Encoding.ASCII.GetString(ms.ToArray());
                        return head.Contains("200") && head.IndexOf("<tr><td>", StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        public static async Task<Tk5LaunchResult> StartAndWaitReadyAsync(
            string tk5Dir,
            Action<string> onProgress = null,
            int maxWaitSeconds = 30,
            string launchCommand = null,
            string httpHost = "127.0.0.1",
            int httpPort = DefaultTk5HttpPort,
            System.Threading.CancellationToken ct = default,
            bool ignoreRunningConflict = false,
            string targetMainframeOs = "")
        {
            string resolvedCmd = ResolveLaunchCommand(tk5Dir, launchCommand);
            if (string.IsNullOrWhiteSpace(resolvedCmd))
            {
                return new Tk5LaunchResult
                {
                    Success = false,
                    Message = $"No valid Hercules launch command or TK5 folder found at '{tk5Dir}'."
                };
            }

            string fullDir = "";
            if (!string.IsNullOrWhiteSpace(tk5Dir) && Directory.Exists(tk5Dir))
            {
                fullDir = Path.GetFullPath(tk5Dir);
            }
            else if (File.Exists(resolvedCmd))
            {
                fullDir = Path.GetDirectoryName(Path.GetFullPath(resolvedCmd)) ?? "";
            }

            string host = string.IsNullOrWhiteSpace(httpHost) ? "127.0.0.1" : httpHost;
            int port = httpPort > 0 ? httpPort : DefaultTk5HttpPort;
            int timeoutSecs = Mathf.Clamp(maxWaitSeconds, 5, 90);

            onProgress?.Invoke("Checking if Hercules is already running...");
            bool processAlreadyRunning = IsHerculesProcessRunning();

            if (processAlreadyRunning && !ignoreRunningConflict && !string.IsNullOrWhiteSpace(fullDir))
            {
                var conflict = await CheckRunningHerculesConflictAsync(fullDir, targetMainframeOs, host, port);
                if (conflict.HasConflict)
                {
                    UnityEngine.Debug.LogWarning($"[BundledTk5Launcher] Hercules profile conflict detected: {conflict.RunningDescription} vs {conflict.TargetDescription}");
                    return new Tk5LaunchResult
                    {
                        Success = false,
                        AlreadyRunning = true,
                        ConflictDetected = true,
                        Tk5Directory = fullDir,
                        Message = conflict.Message
                    };
                }
            }

            if (processAlreadyRunning)
            {
                onProgress?.Invoke($"Hercules is already running — connecting to web interface on {host}:{port}...");
                if (await IsHttpReadyAsync(host, port, 2000))
                {
                    return new Tk5LaunchResult
                    {
                        Success = true,
                        AlreadyRunning = true,
                        Tk5Directory = fullDir,
                        Message = $"Connected to running Hercules web interface on {host}:{port}."
                    };
                }
            }
            else
            {
                // Even if process name wasn't matched (e.g. remote or renamed), check if HTTP port is already answering
                if (await IsHttpReadyAsync(host, port, 1000))
                {
                    return new Tk5LaunchResult
                    {
                        Success = true,
                        AlreadyRunning = true,
                        Tk5Directory = fullDir,
                        Message = $"Hercules web interface is already active on {host}:{port}."
                    };
                }

                try
                {
                    onProgress?.Invoke($"Hercules is not running — launching '{resolvedCmd}'...");

                    ProcessStartInfo psi;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                    // Launch .exe, .bat, and .cmd files directly via ShellExecute instead of explicitly spawning
                    // cmd.exe /c (explicitly spawning cmd.exe from an unsigned app triggers AV/ATD heuristics
                    // such as Bitdefender Advanced Threat Defense).
                    bool isDirectFile = File.Exists(resolvedCmd) &&
                        (resolvedCmd.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                         resolvedCmd.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) ||
                         resolvedCmd.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase));
                    if (isDirectFile)
                    {
                        psi = new ProcessStartInfo
                        {
                            FileName = resolvedCmd,
                            WorkingDirectory = fullDir,
                            UseShellExecute = true,
                            WindowStyle = ProcessWindowStyle.Minimized
                        };
                    }
                    else
                    {
                        // Split custom "executable args" command lines when the first token is a valid file,
                        // falling back to cmd.exe /c only for compound shell expressions.
                        string exePart = resolvedCmd;
                        string argPart = "";
                        string trimmedCmd = resolvedCmd.Trim();
                        if (trimmedCmd.StartsWith("\""))
                        {
                            int closeQuote = trimmedCmd.IndexOf('"', 1);
                            if (closeQuote > 1)
                            {
                                exePart = trimmedCmd.Substring(1, closeQuote - 1);
                                argPart = trimmedCmd.Substring(closeQuote + 1).Trim();
                            }
                        }
                        else
                        {
                            int spaceIdx = trimmedCmd.IndexOf(' ');
                            if (spaceIdx > 0)
                            {
                                exePart = trimmedCmd.Substring(0, spaceIdx);
                                argPart = trimmedCmd.Substring(spaceIdx + 1).Trim();
                            }
                        }

                        string resolvedExePart = Path.IsPathRooted(exePart)
                            ? exePart
                            : Path.Combine(fullDir, exePart);

                        if (File.Exists(resolvedExePart))
                        {
                            psi = new ProcessStartInfo
                            {
                                FileName = resolvedExePart,
                                Arguments = argPart,
                                WorkingDirectory = fullDir,
                                UseShellExecute = true,
                                WindowStyle = ProcessWindowStyle.Minimized
                            };
                        }
                        else
                        {
                            string cmdArg = $"/c {resolvedCmd}";
                            psi = new ProcessStartInfo
                            {
                                FileName = "cmd.exe",
                                Arguments = cmdArg,
                                WorkingDirectory = fullDir,
                                UseShellExecute = true,
                                WindowStyle = ProcessWindowStyle.Minimized
                            };
                        }
                    }
#else
                    // Ensure TK5 unattended/mode is Unix LF "CONSOLE" (no trailing CR) so mvs_ipl never falls back to -d daemon mode
                    if (!string.IsNullOrEmpty(fullDir))
                    {
                        string modeFile = Path.Combine(fullDir, "unattended", "mode");
                        if (File.Exists(modeFile))
                        {
                            try
                            {
                                string modeText = File.ReadAllText(modeFile).Trim();
                                if (!string.Equals(modeText, "CONSOLE", StringComparison.Ordinal) || File.ReadAllText(modeFile).Contains("\r"))
                                    File.WriteAllText(modeFile, "CONSOLE\n");
                            }
                            catch { }
                        }
                    }

                    // Detach with nohup so Hercules survives Computer Room exiting and never receives SIGHUP
                    string escapedCmd = resolvedCmd.Replace("\"", "\\\"");
                    psi = new ProcessStartInfo
                    {
                        FileName = "/bin/bash",
                        Arguments = $"-c \"nohup bash -c \\\"{escapedCmd}\\\" >/dev/null 2>&1 </dev/null &\"",
                        WorkingDirectory = fullDir,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
#endif
                    Process.Start(psi);
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogError($"[BundledTk5Launcher] Failed to start Hercules ('{resolvedCmd}'): {ex.Message}");
                    return new Tk5LaunchResult
                    {
                        Success = false,
                        Tk5Directory = fullDir,
                        Message = $"Failed to launch '{resolvedCmd}': {ex.Message}"
                    };
                }
            }

            var startTime = DateTime.UtcNow;
            var deadline = startTime.AddSeconds(timeoutSecs);

            // For a fresh Hercules launch, wait 7 seconds for DASD/CTCs/consoles to finish
            // loading before polling the HTTP interface so we don't hit Hercules mid-config.
            if (!processAlreadyRunning)
            {
                for (int s = 1; s <= 7 && DateTime.UtcNow < deadline; s++)
                {
                    if (ct.IsCancellationRequested)
                        return new Tk5LaunchResult { Success = false, Tk5Directory = fullDir, Message = "Startup cancelled by user." };
                    onProgress?.Invoke($"Starting Hercules ({resolvedCmd}) — loading configuration ({s}s / {timeoutSecs}s)...");
                    try { await Task.Delay(1000, ct); } catch (TaskCanceledException) { return new Tk5LaunchResult { Success = false, Tk5Directory = fullDir, Message = "Startup cancelled by user." }; }
                }
            }

            while (DateTime.UtcNow < deadline)
            {
                if (ct.IsCancellationRequested)
                    return new Tk5LaunchResult { Success = false, Tk5Directory = fullDir, Message = "Startup cancelled by user." };

                int secs = (int)Math.Floor((DateTime.UtcNow - startTime).TotalSeconds);
                onProgress?.Invoke(processAlreadyRunning
                    ? $"Waiting for Hercules web interface on {host}:{port} ({secs}s / {timeoutSecs}s)..."
                    : $"Starting Hercules — polling web interface on {host}:{port} ({secs}s / {timeoutSecs}s)...");

                if (await IsHttpReadyAsync(host, port, 1800))
                {
                    return new Tk5LaunchResult
                    {
                        Success = true,
                        AlreadyRunning = processAlreadyRunning,
                        Tk5Directory = fullDir,
                        Message = processAlreadyRunning
                            ? $"Connected to existing Hercules on http://{host}:{port}."
                            : $"Hercules is online at http://{host}:{port}."
                    };
                }

                try { await Task.Delay(1000, ct); } catch (TaskCanceledException) { return new Tk5LaunchResult { Success = false, Tk5Directory = fullDir, Message = "Startup cancelled by user." }; }
            }

            return new Tk5LaunchResult
            {
                Success = false,
                Tk5Directory = fullDir,
                Message = $"Hercules web interface on http://{host}:{port} did not respond within {timeoutSecs} seconds."
            };
        }
    }
}
