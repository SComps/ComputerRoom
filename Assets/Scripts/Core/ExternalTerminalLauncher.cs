using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace ComputerRoom.Core
{
    public class TerminalLaunchResult
    {
        public bool Success;
        public Process Process;
        public string Message = "";
    }

    /// <summary>
    /// Launches or focuses an external terminal application (.exe like LizTerm.App.exe,
    /// .jar Java terminal via javaw, or .bat/.cmd) and locates its main window handle.
    /// </summary>
    public static class ExternalTerminalLauncher
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        private const int SW_RESTORE = 9;
#endif

        public static string FormatArguments(string template, RoomConfig config, string cuuAddress)
        {
            if (string.IsNullOrWhiteSpace(template))
                return string.Empty;

            return template
                .Replace("{host}", config != null ? config.GetHerculesHost() : "10.10.10.101")
                .Replace("{port}", (config != null ? config.Tn3270Port : 3270).ToString())
                .Replace("{cuu}", cuuAddress ?? "");
        }

        public static TerminalLaunchResult Launch(RoomConfig config, string cuuAddress)
        {
            if (config == null || string.IsNullOrWhiteSpace(config.ExternalTerminalPath))
            {
                return new TerminalLaunchResult
                {
                    Success = false,
                    Message = "External Terminal Path is not configured (set in F10 Settings)."
                };
            }

            var path = config.ExternalTerminalPath.Trim().Trim('"');
            if (!File.Exists(path))
            {
                return new TerminalLaunchResult
                {
                    Success = false,
                    Message = $"Terminal executable not found: {path}"
                };
            }

            try
            {
                var argTemplate = config.ExternalTerminalArgs;
                if (string.IsNullOrWhiteSpace(argTemplate) &&
                    Path.GetFileName(path).IndexOf("LizTerm", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    argTemplate = "{host}:{port}";
                }

                var formattedArgs = FormatArguments(argTemplate, config, cuuAddress);
                var ext = Path.GetExtension(path);

                ProcessStartInfo psi;
                if (ext.Equals(".jar", StringComparison.OrdinalIgnoreCase))
                {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                    const string javaBin = "javaw";
#else
                    const string javaBin = "java";
#endif
                    psi = new ProcessStartInfo
                    {
                        FileName = javaBin,
                        Arguments = string.IsNullOrWhiteSpace(formattedArgs)
                            ? $"-jar \"{path}\""
                            : $"-jar \"{path}\" {formattedArgs}",
                        UseShellExecute = true,
                        WorkingDirectory = Path.GetDirectoryName(path) ?? ""
                    };
                }
                else
                {
                    psi = new ProcessStartInfo
                    {
                        FileName = path,
                        Arguments = formattedArgs,
                        UseShellExecute = true,
                        WorkingDirectory = Path.GetDirectoryName(path) ?? ""
                    };
                }

                var proc = Process.Start(psi);
                return new TerminalLaunchResult
                {
                    Success = true,
                    Process = proc,
                    Message = $"Launched {Path.GetFileName(path)}."
                };
            }
            catch (Exception ex)
            {
                return new TerminalLaunchResult
                {
                    Success = false,
                    Message = $"Failed to launch terminal: {ex.Message}"
                };
            }
        }

        public static IntPtr FindRunningWindowHandle(string executablePath, Process preferredProcess = null)
        {
            try
            {
                if (preferredProcess != null && !preferredProcess.HasExited)
                {
                    preferredProcess.Refresh();
                    if (preferredProcess.MainWindowHandle != IntPtr.Zero)
                        return preferredProcess.MainWindowHandle;
                }
            }
            catch { }

            if (string.IsNullOrWhiteSpace(executablePath))
                return IntPtr.Zero;

            var procName = Path.GetFileNameWithoutExtension(executablePath.Trim().Trim('"'));
            if (string.IsNullOrWhiteSpace(procName))
                return IntPtr.Zero;

            try
            {
                var matches = Process.GetProcessesByName(procName);
                foreach (var p in matches)
                {
                    try
                    {
                        if (!p.HasExited && p.MainWindowHandle != IntPtr.Zero)
                            return p.MainWindowHandle;
                    }
                    catch { }
                }
            }
            catch { }

            return IntPtr.Zero;
        }

        public static bool FocusWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero)
                return false;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (IsIconic(hWnd))
                ShowWindow(hWnd, SW_RESTORE);
            return SetForegroundWindow(hWnd);
#else
            return false;
#endif
        }
    }
}
