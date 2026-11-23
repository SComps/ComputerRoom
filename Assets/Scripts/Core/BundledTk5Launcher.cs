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
        public string Message;
        public string Tk5Directory;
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

        public static string DetectBundledTk5Directory(string configuredDirectory = null)
        {
            if (IsValidTk5Directory(configuredDirectory))
                return Path.GetFullPath(configuredDirectory);

            var dataParent = Directory.GetParent(Application.dataPath)?.FullName;
            var grandParent = dataParent != null ? Directory.GetParent(dataParent)?.FullName : null;
            var greatGrandParent = grandParent != null ? Directory.GetParent(grandParent)?.FullName : null;

            string[] candidates =
            {
                dataParent != null ? Path.Combine(dataParent, "mvs-tk5") : null,
                grandParent != null ? Path.Combine(grandParent, "mvs-tk5") : null,
                greatGrandParent != null ? Path.Combine(greatGrandParent, "mvs-tk5") : null,
                Path.Combine(Application.persistentDataPath, "mvs-tk5")
            };

            foreach (var dir in candidates)
            {
                if (IsValidTk5Directory(dir))
                    return Path.GetFullPath(dir);
            }

            return null;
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

            config.TapeDirectory = Path.Combine(fullDir, "tape");
            string jclDir = Path.Combine(fullDir, "jcl");
            string rdrDir = Path.Combine(fullDir, "rdr");
            config.CardReaderDirectory = Directory.Exists(jclDir) ? jclDir : rdrDir;
            config.CardPunchDirectory = Path.Combine(fullDir, "pch");
            config.PrinterOutputDirectory = Path.Combine(fullDir, "prt");

            // Default TK5 prints locally to prt/prt00e.txt rather than an external Flashback server.
            if (!string.IsNullOrWhiteSpace(config.FlashbackPrinterUrl) &&
                config.FlashbackPrinterUrl.Contains("zospi.nmare.net", StringComparison.OrdinalIgnoreCase))
            {
                config.FlashbackPrinterUrl = "";
            }
        }

        public static bool IsHerculesProcessRunning()
        {
            try
            {
                var procs = Process.GetProcessesByName("hercules");
                bool running = procs != null && procs.Length > 0;
                if (procs != null)
                {
                    foreach (var p in procs)
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
                return running;
            }
            catch
            {
                return false;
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
                            // Once we've read enough bytes to confirm populated device table, we're ready
                            if (ms.Length >= 1024)
                                break;
                        }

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
            int maxWaitSeconds = 30)
        {
            if (!IsValidTk5Directory(tk5Dir))
            {
                return new Tk5LaunchResult
                {
                    Success = false,
                    Message = $"Valid MVS TK5 folder not found at '{tk5Dir}'."
                };
            }

            string fullDir = Path.GetFullPath(tk5Dir);
            int timeoutSecs = Mathf.Clamp(maxWaitSeconds, 5, 90);

            onProgress?.Invoke("Checking if Hercules is already running...");
            bool processAlreadyRunning = IsHerculesProcessRunning();

            if (processAlreadyRunning)
            {
                onProgress?.Invoke($"Hercules is already running — connecting to web interface on 127.0.0.1:{DefaultTk5HttpPort}...");
                if (await IsHttpReadyAsync("127.0.0.1", DefaultTk5HttpPort, 2000))
                {
                    return new Tk5LaunchResult
                    {
                        Success = true,
                        AlreadyRunning = true,
                        Tk5Directory = fullDir,
                        Message = $"Connected to running Hercules web interface on 127.0.0.1:{DefaultTk5HttpPort}."
                    };
                }
            }
            else
            {
                // Even if process name wasn't matched (e.g. remote or renamed), check if port 8038 is already answering
                if (await IsHttpReadyAsync("127.0.0.1", DefaultTk5HttpPort, 1000))
                {
                    return new Tk5LaunchResult
                    {
                        Success = true,
                        AlreadyRunning = true,
                        Tk5Directory = fullDir,
                        Message = $"Hercules web interface is already active on 127.0.0.1:{DefaultTk5HttpPort}."
                    };
                }

                try
                {
                    onProgress?.Invoke("Hercules is not running — starting bundled MVS TK5 (mvs.bat / mvs)...");

                    ProcessStartInfo psi;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                    psi = new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = "/c mvs.bat",
                        WorkingDirectory = fullDir,
                        UseShellExecute = true,
                        WindowStyle = ProcessWindowStyle.Minimized
                    };
#else
                    psi = new ProcessStartInfo
                    {
                        FileName = "/bin/bash",
                        Arguments = "-c \"./mvs\"",
                        WorkingDirectory = fullDir,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
#endif
                    Process.Start(psi);
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogError($"[BundledTk5Launcher] Failed to start MVS TK5: {ex.Message}");
                    return new Tk5LaunchResult
                    {
                        Success = false,
                        Tk5Directory = fullDir,
                        Message = $"Failed to launch MVS TK5: {ex.Message}"
                    };
                }
            }

            var startTime = DateTime.UtcNow;
            var deadline = startTime.AddSeconds(timeoutSecs);

            // For a fresh Hercules launch, wait 7 seconds for tk5.cnf (DASD + CTCs + consoles) to finish
            // loading before polling the HTTP interface so we don't hit Hercules mid-config.
            if (!processAlreadyRunning)
            {
                for (int s = 1; s <= 7 && DateTime.UtcNow < deadline; s++)
                {
                    onProgress?.Invoke($"Starting MVS TK5 Hercules — loading configuration ({s}s / {timeoutSecs}s)...");
                    await Task.Delay(1000);
                }
            }

            while (DateTime.UtcNow < deadline)
            {
                int secs = (int)Math.Floor((DateTime.UtcNow - startTime).TotalSeconds);
                onProgress?.Invoke(processAlreadyRunning
                    ? $"Waiting for Hercules web interface on 127.0.0.1:{DefaultTk5HttpPort} ({secs}s / {timeoutSecs}s)..."
                    : $"Starting MVS TK5 — polling web interface on 127.0.0.1:{DefaultTk5HttpPort} ({secs}s / {timeoutSecs}s)...");

                if (await IsHttpReadyAsync("127.0.0.1", DefaultTk5HttpPort, 1800))
                {
                    return new Tk5LaunchResult
                    {
                        Success = true,
                        AlreadyRunning = processAlreadyRunning,
                        Tk5Directory = fullDir,
                        Message = processAlreadyRunning
                            ? $"Connected to existing Hercules on http://127.0.0.1:{DefaultTk5HttpPort}."
                            : $"Bundled MVS TK5 is online at http://127.0.0.1:{DefaultTk5HttpPort}."
                    };
                }

                await Task.Delay(1000);
            }

            return new Tk5LaunchResult
            {
                Success = false,
                Tk5Directory = fullDir,
                Message = $"Hercules web interface on http://127.0.0.1:{DefaultTk5HttpPort} did not respond within {timeoutSecs} seconds."
            };
        }
    }
}
