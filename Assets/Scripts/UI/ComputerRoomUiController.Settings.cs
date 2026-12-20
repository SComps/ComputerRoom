using System;
using System.Collections.Generic;
using System.IO;
using ComputerRoom.Core;
using ComputerRoom.Devices;
using ComputerRoom.Player;
using j3270;
using UnityEngine;

namespace ComputerRoom.UI
{
    public partial class ComputerRoomUiController
    {
        private void DrawStartupProgressModal()
        {
            float w = Mathf.Min(600, UiWidth - 60);
            float h = 195f;
            var rect = new Rect((UiWidth - w) * 0.5f, (UiHeight - h) * 0.5f, w, h);

            GUILayout.BeginArea(rect, _boxStyle);
            GUILayout.Label("Starting Hercules Mainframe...", _headerStyle);
            GUILayout.Space(8);
            string msg = RoomDeviceManager.Instance != null && !string.IsNullOrEmpty(RoomDeviceManager.Instance.StartupStatusMessage)
                ? RoomDeviceManager.Instance.StartupStatusMessage
                : "Checking Hercules status...";
            GUILayout.Label(msg, _subHeaderStyle);
            GUILayout.Space(6);
            GUILayout.Label("Waiting for Hercules web interface to respond (up to 30 seconds).");
            GUILayout.Space(12);

            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.24f, 0.60f, 0.85f);
            if (GUILayout.Button("Cancel & Open Settings", GUILayout.Height(32)))
            {
                RoomDeviceManager.Instance?.CancelStartup();
                _activeDevice = null;
                _showSettings = true;
                _actionFeedback = "Startup cancelled — update your Hercules URL, System Dir, or Launch Command below.";
                var current = RoomDeviceManager.Instance != null ? RoomDeviceManager.Instance.Config : new RoomConfig();
                _editConfig = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(current));
                SyncPdfOffsetInputsFromEditConfig();
                _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                ComputerRoomUiState.SetPanelOpen(true);
            }
            GUI.backgroundColor = new Color(0.85f, 0.28f, 0.25f);
            if (GUILayout.Button("Exit", GUILayout.Width(90), GUILayout.Height(32)))
                ExitSimulationOnly();
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawStartupFailedModal()
        {
            bool isConflict = RoomDeviceManager.Instance != null && RoomDeviceManager.Instance.StartupConflictDetected;
            float w = Mathf.Min(700, UiWidth - 60);
            float h = isConflict ? 300f : 250f;
            var rect = new Rect((UiWidth - w) * 0.5f, (UiHeight - h) * 0.5f, w, h);

            GUILayout.BeginArea(rect, _boxStyle);
            GUILayout.Label(
                isConflict ? "Different Hercules Instance Already Running" : "Hercules Web Interface Did Not Respond",
                _headerStyle);
            GUILayout.Space(8);
            string err = RoomDeviceManager.Instance != null ? RoomDeviceManager.Instance.StartupFailureMessage : "Timed out waiting for Hercules.";
            GUILayout.Label(err, _subHeaderStyle);
            GUILayout.Space(6);
            if (!isConflict)
                GUILayout.Label("Open Settings to verify your Hercules HTTP URL, System Dir, or Launch Command, or continue offline.");
            GUILayout.Label($"Active config: {RoomConfigService.ConfigFilePath}");
            GUILayout.Space(14);

            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.18f, 0.72f, 0.38f);
            if (GUILayout.Button(isConflict ? "Switch Profile / Settings" : "Open Settings", GUILayout.Height(36)))
            {
                RoomDeviceManager.Instance?.ClearStartupFailure();
                _activeDevice = null;
                _showSettings = true;
                _actionFeedback = isConflict
                    ? "Switch to the matching profile below, or shut down the running Hercules first."
                    : "Adjust your Hercules URL, System Dir, or Launch Command and click Save & Discover.";
                var current = RoomDeviceManager.Instance != null ? RoomDeviceManager.Instance.Config : new RoomConfig();
                _editConfig = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(current));
                SyncPdfOffsetInputsFromEditConfig();
                _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                ComputerRoomUiState.SetPanelOpen(true);
            }
            GUI.backgroundColor = new Color(0.24f, 0.60f, 0.85f);
            if (GUILayout.Button(isConflict ? "Retry" : "Retry (30s)", GUILayout.Width(isConflict ? 95 : 115), GUILayout.Height(36)))
            {
                ComputerRoomUiState.SetPanelOpen(false);
                _ = RoomDeviceManager.Instance.RunStartupConnectionFlowAsync(ignoreRunningConflict: false);
            }
            if (isConflict)
            {
                GUI.backgroundColor = new Color(0.82f, 0.56f, 0.16f);
                if (GUILayout.Button("Connect Anyway", GUILayout.Width(135), GUILayout.Height(36)))
                {
                    ComputerRoomUiState.SetPanelOpen(false);
                    _ = RoomDeviceManager.Instance.RunStartupConnectionFlowAsync(ignoreRunningConflict: true);
                }
            }
            else
            {
                GUI.backgroundColor = new Color(0.82f, 0.62f, 0.18f);
                if (GUILayout.Button("Continue Offline", GUILayout.Width(135), GUILayout.Height(36)))
                {
                    RoomDeviceManager.Instance?.ClearStartupFailure();
                    if (RoomDeviceManager.Instance != null)
                    {
                        var offlineCfg = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(RoomDeviceManager.Instance.Config));
                        offlineCfg.UseOfflineSimulation = true;
                        RoomDeviceManager.Instance.SaveAndApplyConfig(offlineCfg);
                        _ = SyncHerculesNowAsync();
                    }
                    ComputerRoomUiState.SetPanelOpen(false);
                }
            }
            GUI.backgroundColor = new Color(0.85f, 0.28f, 0.25f);
            if (GUILayout.Button("Exit", GUILayout.Width(80), GUILayout.Height(36)))
                ExitSimulationOnly();
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawFirstRunWizard()
        {
            float w = Mathf.Min(840, UiWidth - 40);
            float h = Mathf.Min(660, UiHeight - 50);
            var rect = new Rect((UiWidth - w) * 0.5f, (UiHeight - h) * 0.5f, w, h);

            GUILayout.BeginArea(rect, _boxStyle);
            GUILayout.Label("Welcome to IBM Mainframe Computer Room — First-Time Setup", _headerStyle);
            GUILayout.Space(4);

            bool hasTk5 = !string.IsNullOrEmpty(_detectedTk5Dir);
            if (hasTk5)
            {
                string bundleName = BundledTk5Launcher.GetBundledSystemDisplayName(_detectedTk5Dir);
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label($"Bundled {bundleName} Detected: {_detectedTk5Dir}", _subHeaderStyle);
                GUILayout.Label($"Start Hercules ({bundleName}) automatically with zero manual configuration (HTTP 127.0.0.1:8038, TN3270 :3270).");
                GUILayout.Space(4);
                GUI.enabled = !_isStartingTk5;
                GUI.backgroundColor = new Color(0.18f, 0.72f, 0.38f);
                if (GUILayout.Button(_isStartingTk5 ? $"Starting {bundleName} Hercules..." : $"Start Bundled {bundleName} & Enter Room (Recommended)", GUILayout.Height(38)))
                {
                    _ = StartBundledTk5AndConnectAsync(_detectedTk5Dir, closeWizard: true);
                }
                GUI.backgroundColor = Color.white;
                GUI.enabled = true;
                GUILayout.EndVertical();
                GUILayout.Space(6);
            }

            GUILayout.Label("Or configure your Hercules connection and local directories below:");
            GUILayout.Space(4);

            _wizardScroll = GUILayout.BeginScrollView(_wizardScroll, false, false, GUILayout.ExpandHeight(true));
            _editConfig.HerculesBaseUrl = LabeledField("Hercules HTTP URL:", _editConfig.HerculesBaseUrl);
            _editConfig.BasicAuthUsername = LabeledField("HTTP Auth User (opt):", _editConfig.BasicAuthUsername);
            _editConfig.BasicAuthPassword = LabeledField("HTTP Auth Pass (opt):", _editConfig.BasicAuthPassword);
            _editConfig.BundledHerculesDirectory = LabeledPathField("Hercules System Dir:", _editConfig.BundledHerculesDirectory, isFolder: true, "Select Hercules System Directory");
            string pickedWizardCmd = LabeledPathField("Hercules Launch Cmd:", _editConfig.HerculesLaunchCommand, isFolder: false, "Select Hercules Startup Script or Executable", "bat,cmd,exe,sh", _editConfig.BundledHerculesDirectory);
            if (pickedWizardCmd != _editConfig.HerculesLaunchCommand)
            {
                _editConfig.HerculesLaunchCommand = pickedWizardCmd;
                if (string.IsNullOrWhiteSpace(_editConfig.BundledHerculesDirectory) && System.IO.File.Exists(pickedWizardCmd))
                    _editConfig.BundledHerculesDirectory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(pickedWizardCmd)) ?? "";
            }
            _editConfig.FlashbackPrinterUrl = LabeledField("Flashback URL (opt):", _editConfig.FlashbackPrinterUrl);
            _editConfig.TapeDirectory = LabeledPathField("Tape Dir (.aws/.het):", _editConfig.TapeDirectory, isFolder: true, "Select Tape Directory");
            _editConfig.CardReaderDirectory = LabeledPathField("Card Reader Dir:", _editConfig.CardReaderDirectory, isFolder: true, "Select Card Reader Directory");
            _editConfig.CardPunchDirectory = LabeledPathField("Card Punch Dir:", _editConfig.CardPunchDirectory, isFolder: true, "Select Card Punch Directory");
            _editConfig.PrinterOutputDirectory = LabeledPathField("Printer Output Dir:", _editConfig.PrinterOutputDirectory, isFolder: true, "Select Printer Output Directory");
            _editConfig.PdfOutputDirectory = LabeledPathField("PDF Output Dir:", _editConfig.PdfOutputDirectory, isFolder: true, "Select Generated PDF Output Directory");
            _editConfig.ManualsDirectory = LabeledPathField("Manuals / Docs Dir:", _editConfig.ManualsDirectory, isFolder: true, "Select Reference Manuals Directory (.pdf, .txt, .md)");

            GUILayout.Space(6);
            _editConfig.AutoConnectJ3270OnStart = GUILayout.Toggle(_editConfig.AutoConnectJ3270OnStart, " Auto-connect built-in j3270 3279 terminals on startup");
            _editConfig.AutoGeneratePrinterPdfs = GUILayout.Toggle(_editConfig.AutoGeneratePrinterPdfs, " Auto-generate Greenbar/Bluebar PDFs for system line printers (1403/3211)");
            GUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(_actionFeedback))
            {
                GUILayout.Space(6);
                GUILayout.Label(_actionFeedback, _subHeaderStyle);
            }

            GUILayout.Space(10);
            GUI.enabled = !_isStartingTk5;
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = hasTk5 ? new Color(0.28f, 0.55f, 0.85f) : new Color(0.22f, 0.72f, 0.35f);
            if (GUILayout.Button("Connect to Custom Hercules", GUILayout.Height(36)))
            {
                _editConfig.FirstRunCompleted = true;
                _editConfig.UseOfflineSimulation = string.IsNullOrWhiteSpace(_editConfig.HerculesBaseUrl);
                _editConfig.EnsurePlatformDefaults();
                RoomDeviceManager.Instance.SaveAndApplyConfig(_editConfig);
                _showFirstRunWizard = false;
                ComputerRoomUiState.SetPanelOpen(false);
                _ = SyncHerculesNowAsync();
            }
            GUI.backgroundColor = Color.white;

            if (GUILayout.Button("Load Config (.json)...", GUILayout.Width(155), GUILayout.Height(36)))
            {
                string picked = NativeFileBrowser.PickFile("Load Computer Room Configuration (.json)", Application.persistentDataPath, "json");
                if (!string.IsNullOrWhiteSpace(picked))
                {
                    var loaded = RoomConfigService.LoadFromPath(picked, out string err);
                    if (loaded != null)
                    {
                        _editConfig = loaded;
                        SyncPdfOffsetInputsFromEditConfig();
                        _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                        _actionFeedback = $"Loaded config from {Path.GetFileName(picked)}. Click 'Connect to Custom Hercules' to apply.";
                    }
                    else
                    {
                        _actionFeedback = err ?? "Failed to load configuration file.";
                    }
                }
            }

            if (GUILayout.Button("Reset to Factory Defaults", GUILayout.Width(175), GUILayout.Height(36)))
            {
                _editConfig = RoomConfig.CreateFactoryDefaults(firstRunCompleted: false);
                _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                _actionFeedback = "Reset fields to factory mvs-tk5 defaults.";
            }

            if (GUILayout.Button("Run Without Hercules (Offline)", GUILayout.Width(210), GUILayout.Height(36)))
            {
                _editConfig.FirstRunCompleted = true;
                _editConfig.UseOfflineSimulation = true;
                _editConfig.EnsurePlatformDefaults();
                RoomDeviceManager.Instance.SaveAndApplyConfig(_editConfig);
                _showFirstRunWizard = false;
                ComputerRoomUiState.SetPanelOpen(false);
                _ = SyncHerculesNowAsync();
            }
            GUI.backgroundColor = new Color(0.85f, 0.28f, 0.25f);
            if (GUILayout.Button("Exit", GUILayout.Width(72), GUILayout.Height(36)))
                ExitSimulationOnly();
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();
            GUI.enabled = true;

            GUILayout.EndArea();
        }

        private void DrawSettingsWindow()
        {
            float w = Mathf.Min(860, UiWidth - 40);
            float h = Mathf.Min(680, UiHeight - 50);
            var rect = new Rect((UiWidth - w) * 0.5f, (UiHeight - h) * 0.5f, w, h);

            GUILayout.BeginArea(rect, _boxStyle);
            GUILayout.BeginHorizontal();
            string activeProfLabel = string.IsNullOrWhiteSpace(_editConfig?.ProfileName) ? "Default" : _editConfig.ProfileName;
            GUILayout.Label($"Computer Room Settings  •  Profile: {activeProfLabel}", _headerStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close", GUILayout.Width(90)))
                CloseAllPanels();
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            int prevTab = _settingsTab;
            _settingsTab = GUILayout.Toolbar(
                _settingsTab,
                new[] { "Profiles", "Hercules & Dirs", "Printer PDFs & OS", "Audio & Room", "Saved Terminals" },
                GUILayout.Height(28));
            if (_settingsTab != prevTab)
            {
                _settingsScroll = Vector2.zero;
                if (_settingsTab == 0)
                    _cachedProfiles = RoomProfileService.ListProfiles(RoomDeviceManager.Instance?.Config);
            }

            GUILayout.Space(6);
            _settingsScroll = GUILayout.BeginScrollView(_settingsScroll, false, false, GUILayout.ExpandHeight(true));

            if (_settingsTab == 0)
            {
                DrawProfilesSection();
            }
            else if (_settingsTab == 1)
            {
                bool remoteToggle = GUILayout.Toggle(_editConfig.IsRemoteProfile, " Remote-Only Hercules Profile (no local mainframe directory / launch script)");
                if (remoteToggle != _editConfig.IsRemoteProfile)
                {
                    _editConfig.IsRemoteProfile = remoteToggle;
                    if (remoteToggle)
                    {
                        _editConfig.BundledHerculesDirectory = "";
                        _editConfig.HerculesLaunchCommand = "";
                    }
                }
                GUILayout.Space(4);
                _editConfig.HerculesBaseUrl = LabeledField("Hercules HTTP URL:", _editConfig.HerculesBaseUrl);
                _editConfig.BasicAuthUsername = LabeledField("HTTP Auth User (opt):", _editConfig.BasicAuthUsername);
                _editConfig.BasicAuthPassword = LabeledField("HTTP Auth Pass (opt):", _editConfig.BasicAuthPassword);
                _editConfig.BundledHerculesDirectory = LabeledPathField("Hercules System Dir:", _editConfig.BundledHerculesDirectory, isFolder: true, "Select Hercules System Directory (MVS TK5, VM/370, etc.)");
                string pickedCmd = LabeledPathField("Hercules Launch Cmd:", _editConfig.HerculesLaunchCommand, isFolder: false, "Select Hercules Startup Script or Executable", "bat,cmd,exe,sh", _editConfig.BundledHerculesDirectory);
                if (pickedCmd != _editConfig.HerculesLaunchCommand)
                {
                    _editConfig.HerculesLaunchCommand = pickedCmd;
                    if (string.IsNullOrWhiteSpace(_editConfig.BundledHerculesDirectory) && System.IO.File.Exists(pickedCmd))
                        _editConfig.BundledHerculesDirectory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(pickedCmd)) ?? "";
                }
                _editConfig.TapeDirectory = LabeledPathField("Tape Dir (.aws/.het):", _editConfig.TapeDirectory, isFolder: true, "Select Tape Directory");
                _editConfig.CardReaderDirectory = LabeledPathField("Card Reader Dir:", _editConfig.CardReaderDirectory, isFolder: true, "Select Card Reader Directory");
                _editConfig.CardPunchDirectory = LabeledPathField("Card Punch Dir:", _editConfig.CardPunchDirectory, isFolder: true, "Select Card Punch Directory");
                _editConfig.PrinterOutputDirectory = LabeledPathField("Printer Output Dir:", _editConfig.PrinterOutputDirectory, isFolder: true, "Select Printer Output Directory");
                _editConfig.ManualsDirectory = LabeledPathField("Manuals / Docs Dir:", _editConfig.ManualsDirectory, isFolder: true, "Select Reference Manuals Directory (.pdf, .txt, .md)");
                _editConfig.FlashbackPrinterUrl = LabeledField("Flashback Web URL:", _editConfig.FlashbackPrinterUrl);
                _editConfig.ExternalTerminalPath = LabeledPathField("Optional External Term:", _editConfig.ExternalTerminalPath, isFolder: false, "Select External 3270 Terminal Executable", "exe,bat,cmd");
                _editConfig.ExternalTerminalArgs = LabeledField("External Term Args:", _editConfig.ExternalTerminalArgs);

                GUILayout.Space(6);
                GUILayout.BeginHorizontal();
                GUILayout.Label("SCP Prefix Character:", GUILayout.Width(175));
                bool isSlash = _editConfig.ScpPrefix != ".";
                GUI.backgroundColor = isSlash ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
                if (GUILayout.Button("/  (Slash — TK5 / VM)", GUILayout.Height(24)))
                    _editConfig.ScpPrefix = "/";
                GUI.backgroundColor = !isSlash ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
                if (GUILayout.Button(".  (Period — Hercules Default / z/OS)", GUILayout.Height(24)))
                    _editConfig.ScpPrefix = ".";
                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();

                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Data Center Era:", GUILayout.Width(175));
                string curEra = string.IsNullOrWhiteSpace(_editConfig.HardwareEra) ? "Auto" : _editConfig.HardwareEra;
                string[] eraKeys = { "Auto", "System370", "zEnterprise" };
                string[] eraLabels = { "Auto (by Arch)", "Classic S/370", "Modern zEnterprise" };
                for (int ei = 0; ei < eraKeys.Length; ei++)
                {
                    bool sel = string.Equals(curEra, eraKeys[ei], StringComparison.OrdinalIgnoreCase);
                    GUI.backgroundColor = sel ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
                    if (GUILayout.Button(eraLabels[ei], GUILayout.Height(24)))
                        _editConfig.HardwareEra = eraKeys[ei];
                }
                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();
                _editConfig.AllowEnableShCmdOpt = GUILayout.Toggle(_editConfig.AllowEnableShCmdOpt, " Allow enabling Hercules SHCMDOPT on connect (for remote dasdinit64 / hetinit)");
                _editConfig.MasterConsoleCuu = LabeledField("Master Console CUU (blank=Auto):", _editConfig.MasterConsoleCuu);
                if (_editConfig.IsRemoteProfile || (RoomDeviceManager.Instance != null && RoomDeviceManager.Instance.IsRemoteHerculesHost))
                {
                    GUILayout.Space(4);
                    GUILayout.Label("Remote Sidecar Agent (ComputerRoom.Agent — optional remote file access):", _subHeaderStyle);
                    _editConfig.SidecarHost = LabeledField("Sidecar Host (blank=Herc):", _editConfig.SidecarHost);
                    string portStr = LabeledField("Sidecar Port (default 8039):", _editConfig.SidecarPort.ToString());
                    if (int.TryParse(portStr, out int parsedSidecarPort) && parsedSidecarPort > 0 && parsedSidecarPort <= 65535)
                        _editConfig.SidecarPort = parsedSidecarPort;
                    _editConfig.SidecarApiToken = LabeledField("Sidecar API Token:", _editConfig.SidecarApiToken);

                    GUILayout.Space(4);
                    GUILayout.Label("Optional Remote Share Path Prefixes (only needed if local folders are SMB/NFS shares of remote Hercules):", _subHeaderStyle);
                    _editConfig.RemoteTapePathPrefix = LabeledField("Remote Tape Prefix:", _editConfig.RemoteTapePathPrefix);
                    _editConfig.RemoteCardReaderPathPrefix = LabeledField("Remote Reader Prefix:", _editConfig.RemoteCardReaderPathPrefix);
                    _editConfig.RemoteCardPunchPathPrefix = LabeledField("Remote Punch Prefix:", _editConfig.RemoteCardPunchPathPrefix);
                }
                _editConfig.AutoMount3494Tapes = GUILayout.Toggle(_editConfig.AutoMount3494Tapes, " Auto-mount 3590 tapes in IBM 3494 Library on IEF233A / IEC501A");
                _editConfig.AutoConnectJ3270OnStart = GUILayout.Toggle(_editConfig.AutoConnectJ3270OnStart, " Auto-connect built-in j3270 terminals on startup (live 3D CRT screens)");
                _editConfig.UseOfflineSimulation = GUILayout.Toggle(_editConfig.UseOfflineSimulation, " Force Offline Simulation Mode (do not connect to Hercules HTTP)");
                _editConfig.KeepShowcaseLayoutWhenSynced = GUILayout.Toggle(_editConfig.KeepShowcaseLayoutWhenSynced, " Keep showcase cabinets visible when Hercules has fewer devices");
            }
            else if (_settingsTab == 2)
            {
                DrawPrinterPdfSettingsSection();
            }
            else if (_settingsTab == 3)
            {
                DrawAudioSettingsSection();
            }
            else
            {
                DrawAdminSavedConnectionsSection();
            }

            GUILayout.EndScrollView();
            GUILayout.Space(8);
            string tk5Candidate = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
            bool canLaunchCustom = BundledTk5Launcher.CanLaunchHercules(_editConfig.BundledHerculesDirectory, _editConfig.HerculesLaunchCommand);
            if (canLaunchCustom || !string.IsNullOrEmpty(tk5Candidate))
            {
                bool herculesAlreadyConnected =
                    RoomDeviceManager.Instance != null &&
                    RoomDeviceManager.Instance.Client != null &&
                    !RoomDeviceManager.Instance.Client.IsSimulated &&
                    RoomDeviceManager.Instance.LatestSnapshot != null &&
                    RoomDeviceManager.Instance.LatestSnapshot.Connected;

                string launchDir = canLaunchCustom ? _editConfig.BundledHerculesDirectory : tk5Candidate;
                string launchCmd = BundledTk5Launcher.ResolveLaunchCommand(launchDir, _editConfig.HerculesLaunchCommand);
                string btnLabel = herculesAlreadyConnected
                    ? $"Hercules Already Running & Connected ({_editConfig.HerculesBaseUrl})"
                    : (_isStartingTk5
                        ? $"Starting Hercules ({launchCmd})..."
                        : $"Start & Connect Hercules ({launchCmd})");

                GUI.enabled = !_isStartingTk5 && !herculesAlreadyConnected;
                GUI.backgroundColor = herculesAlreadyConnected
                    ? new Color(0.28f, 0.42f, 0.34f)
                    : new Color(0.18f, 0.72f, 0.38f);
                if (GUILayout.Button(btnLabel, GUILayout.Height(32)) && !herculesAlreadyConnected)
                {
                    _ = StartBundledTk5AndConnectAsync(launchDir, closeWizard: false, applyTk5Defaults: !canLaunchCustom);
                }
                GUI.backgroundColor = Color.white;
                GUI.enabled = true;
                GUILayout.Space(6);
            }

            GUILayout.BeginHorizontal();
            GUI.enabled = !_isStartingTk5;
            if (GUILayout.Button("Save & Discover Devices from Hercules", GUILayout.Height(34)))
            {
                RoomDeviceManager.Instance.SaveAndApplyConfig(_editConfig);
                _ = SyncHerculesNowAsync();
            }
            if (GUILayout.Button("Load Config...", GUILayout.Width(110), GUILayout.Height(34)))
            {
                string picked = NativeFileBrowser.PickFile("Load Computer Room Configuration (.json)", Application.persistentDataPath, "json");
                if (!string.IsNullOrWhiteSpace(picked))
                {
                    var loaded = RoomConfigService.LoadFromPath(picked, out string err);
                    if (loaded != null)
                    {
                        loaded.FirstRunCompleted = true;
                        _editConfig = loaded;
                        SyncPdfOffsetInputsFromEditConfig();
                        _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                        _actionFeedback = $"Loaded '{Path.GetFileName(picked)}'. Click 'Save & Discover Devices from Hercules' to apply.";
                    }
                    else
                    {
                        _actionFeedback = err ?? "Failed to load configuration file.";
                    }
                }
            }
            if (GUILayout.Button("Reset to Factory Defaults", GUILayout.Width(175), GUILayout.Height(34)))
            {
                _editConfig = RoomConfig.CreateFactoryDefaults(firstRunCompleted: true);
                SyncPdfOffsetInputsFromEditConfig();
                _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                _actionFeedback = "Reset to factory mvs-tk5 defaults. Click 'Save & Discover Devices from Hercules' to apply.";
            }
            GUI.enabled = true;
            if (GUILayout.Button("Cancel", GUILayout.Width(80), GUILayout.Height(34)))
                CloseAllPanels();
            GUI.backgroundColor = new Color(0.85f, 0.28f, 0.25f);
            GamepadPromptHelper.GetControllerLabels(out _, out _, out _, out bool settingsHasPad);
            string settingsExitLabel = settingsHasPad ? "Exit Computer Room (X)" : "Exit Computer Room";
            if (GUILayout.Button(settingsExitLabel, GUILayout.Width(settingsHasPad ? 175 : 150), GUILayout.Height(34)))
                ExitSimulationOnly();
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.Label("Note: Exiting closes this 3D viewer only — your Hercules instance remains running.");

            if (!string.IsNullOrEmpty(_actionFeedback))
            {
                GUILayout.Space(8);
                GUILayout.Label(_actionFeedback, _subHeaderStyle);
            }

            GUILayout.EndArea();
        }

        private void SyncPdfOffsetInputsFromEditConfig()
        {
            if (_editConfig == null) return;
            var prof = MainframeOsProfiles.Parse(_editConfig.MainframeOs);
            float fl = _editConfig.PdfFirstLineOffset >= 0f ? _editConfig.PdfFirstLineOffset : prof.DefaultFirstLinePt;
            _settingsFirstLineInput = fl.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            _settingsLinesPerPageInput = (_editConfig.PdfLinesPerPage > 0 ? _editConfig.PdfLinesPerPage : prof.DefaultLinesPerPage).ToString();
        }

        private void DrawProfilesSection()
        {
            GUILayout.Label("System & Connection Profiles", _subHeaderStyle);
            GUILayout.Label("Switch a single Computer Room installation between local mainframe folders (TK5, VM/370-CE) and remote Hercules servers (e.g. z/OS ADCD) with zero separate installs.");
            GUILayout.Space(6);

            string activeName = RoomDeviceManager.Instance?.Config?.ProfileName ?? "Default";
            if (_cachedProfiles == null || _cachedProfiles.Count == 0)
                _cachedProfiles = RoomProfileService.ListProfiles(RoomDeviceManager.Instance?.Config);

            foreach (var p in _cachedProfiles)
            {
                bool isActive = string.Equals(p.Name, activeName, StringComparison.OrdinalIgnoreCase);
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.BeginHorizontal();
                GUI.contentColor = isActive ? new Color(0.45f, 1.0f, 0.55f) : Color.white;
                GUILayout.Label(isActive ? $"▶ {p.Name}  (ACTIVE)" : $"  {p.Name}", _subHeaderStyle);
                GUI.contentColor = Color.white;
                GUILayout.FlexibleSpace();

                if (!isActive)
                {
                    GUI.backgroundColor = new Color(0.22f, 0.68f, 0.36f);
                    if (GUILayout.Button("Switch", GUILayout.Width(76), GUILayout.Height(24)))
                    {
                        if (RoomDeviceManager.Instance.SwitchProfile(p.Name, out string err))
                        {
                            _editConfig = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(RoomDeviceManager.Instance.Config));
                            SyncPdfOffsetInputsFromEditConfig();
                            _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                            _actionFeedback = $"Switched to profile '{p.Name}' ({_editConfig.HerculesBaseUrl}). Syncing Hercules...";
                            _ = SyncHerculesNowAsync();
                        }
                        else
                        {
                            _actionFeedback = err ?? $"Could not load profile '{p.Name}'.";
                        }
                    }
                    GUI.backgroundColor = Color.white;
                }

                if (GUILayout.Button("Edit", GUILayout.Width(64), GUILayout.Height(24)))
                {
                    var loaded = RoomProfileService.LoadProfile(p.Name, out string err);
                    if (loaded != null)
                    {
                        _editConfig = loaded;
                        SyncPdfOffsetInputsFromEditConfig();
                        _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                        _settingsTab = 1; // Jump to Hercules & Dirs tab to edit
                        _actionFeedback = $"Editing profile '{p.Name}'. Click 'Save & Discover Devices' when done.";
                    }
                    else
                    {
                        _actionFeedback = err ?? "Failed to load profile.";
                    }
                }

                if (_cachedProfiles.Count > 1)
                {
                    if (string.Equals(_pendingDeleteProfileName, p.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        GUI.backgroundColor = new Color(0.88f, 0.25f, 0.22f);
                        if (GUILayout.Button("Confirm Del", GUILayout.Width(92), GUILayout.Height(24)))
                        {
                            if (RoomProfileService.DeleteProfile(p.Name, out string err))
                            {
                                _pendingDeleteProfileName = "";
                                _cachedProfiles = RoomProfileService.ListProfiles(RoomDeviceManager.Instance?.Config);
                                _actionFeedback = $"Deleted profile '{p.Name}'.";
                                if (isActive && _cachedProfiles.Count > 0)
                                {
                                    RoomDeviceManager.Instance.SwitchProfile(_cachedProfiles[0].Name, out _);
                                    _editConfig = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(RoomDeviceManager.Instance.Config));
                                    _ = SyncHerculesNowAsync();
                                }
                                GUI.backgroundColor = Color.white;
                                GUILayout.EndHorizontal();
                                GUILayout.EndVertical();
                                break;
                            }
                            else
                            {
                                _actionFeedback = err ?? "Delete failed.";
                            }
                        }
                        GUI.backgroundColor = Color.white;
                        if (GUILayout.Button("Cancel", GUILayout.Width(60), GUILayout.Height(24)))
                            _pendingDeleteProfileName = "";
                    }
                    else
                    {
                        GUI.backgroundColor = new Color(0.68f, 0.26f, 0.24f);
                        if (GUILayout.Button("Delete", GUILayout.Width(66), GUILayout.Height(24)))
                            _pendingDeleteProfileName = p.Name;
                        GUI.backgroundColor = Color.white;
                    }
                }
                GUILayout.EndHorizontal();

                string locDesc = p.IsRemoteProfile
                    ? "Remote Hercules (no local directory)"
                    : $"Local Dir: {p.BundledHerculesDirectory}";
                GUILayout.Label($"URL: {p.HerculesBaseUrl}   |   OS: {p.MainframeOs}   |   Era: {p.HardwareEra}   |   {locDesc}");
                GUILayout.EndVertical();
                GUILayout.Space(4);
            }

            GUILayout.Space(10);
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Create New Profile", _subHeaderStyle);
            _newProfileName = LabeledField("New Profile Name:", _newProfileName);

            string[] tplKeys = { "RemoteHercules", "RemoteZos", "LocalTk5", "LocalVm370", "Clone" };
            string[] tplLabels = { "Remote Hercules", "Remote z/OS (Z)", "Local MVS TK5", "Local VM/370-CE", "Clone Current" };
            GUILayout.BeginHorizontal();
            GUILayout.Label("Starting Template:", GUILayout.Width(175));
            _newProfileTemplateIdx = GUILayout.Toolbar(_newProfileTemplateIdx, tplLabels, GUILayout.Height(24));
            GUILayout.EndHorizontal();

            string selectedTpl = tplKeys[Mathf.Clamp(_newProfileTemplateIdx, 0, tplKeys.Length - 1)];
            if (selectedTpl == "RemoteHercules" || selectedTpl == "RemoteZos")
            {
                _newProfileTarget = LabeledField("Hercules HTTP URL:", _newProfileTarget);
            }
            else if (selectedTpl == "LocalTk5" || selectedTpl == "LocalVm370")
            {
                _newProfileTarget = LabeledPathField("Local Mainframe Dir:", _newProfileTarget, isFolder: true, "Select Local Hercules / Mainframe Folder");
            }

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.24f, 0.56f, 0.86f);
            if (GUILayout.Button("Create & Edit Profile", GUILayout.Width(180), GUILayout.Height(28)))
                CreateProfileFromUi(selectedTpl, switchImmediately: false);
            GUI.backgroundColor = new Color(0.22f, 0.68f, 0.36f);
            if (GUILayout.Button("Create & Switch Now", GUILayout.Width(180), GUILayout.Height(28)))
                CreateProfileFromUi(selectedTpl, switchImmediately: true);
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void CreateProfileFromUi(string templateKey, bool switchImmediately)
        {
            string rawName = (_newProfileName ?? "").Trim();
            if (string.IsNullOrEmpty(rawName))
            {
                _actionFeedback = "Please enter a name for the new profile.";
                return;
            }
            var created = RoomProfileService.CreateFromTemplate(rawName, templateKey, RoomDeviceManager.Instance?.Config, _newProfileTarget);
            RoomProfileService.SaveProfile(created.ProfileName, created);
            _cachedProfiles = RoomProfileService.ListProfiles(RoomDeviceManager.Instance?.Config);
            _newProfileName = "";
            _newProfileTarget = "";

            if (switchImmediately)
            {
                RoomDeviceManager.Instance.SaveAndApplyConfig(created);
                _editConfig = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(created));
                SyncPdfOffsetInputsFromEditConfig();
                _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                _actionFeedback = $"Created and switched to profile '{created.ProfileName}'. Syncing Hercules...";
                _ = SyncHerculesNowAsync();
            }
            else
            {
                _editConfig = created;
                SyncPdfOffsetInputsFromEditConfig();
                _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                _settingsTab = 1; // Jump to Hercules & Dirs tab to customize
                _actionFeedback = $"Created profile '{created.ProfileName}'. Customize settings and click 'Save & Discover Devices'.";
            }
        }

        private void DrawPrinterPdfSettingsSection()
        {
            var prof = MainframeOsProfiles.Parse(_editConfig.MainframeOs);

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("System Line Printer PDF Generation (IBM 1403 / 3211 / 3203)", _subHeaderStyle);

            _editConfig.AutoGeneratePrinterPdfs = GUILayout.Toggle(
                _editConfig.AutoGeneratePrinterPdfs,
                " Auto-generate individual PDF per print job (embedded IBM Plex Mono; ignores startup spool backlog)");

            GUILayout.Space(4);
            // Mainframe OS selector
            GUILayout.BeginHorizontal();
            GUILayout.Label("Mainframe OS:", GUILayout.Width(110));
            for (int i = 0; i < MainframeOsProfiles.All.Length; i++)
            {
                var p = MainframeOsProfiles.All[i];
                bool selected = p.Os == prof.Os;
                GUI.backgroundColor = selected ? new Color(0.28f, 0.58f, 0.92f) : Color.white;
                if (GUILayout.Button(p.DisplayName, GUILayout.Height(24)))
                {
                    _editConfig.MainframeOs = p.ConfigKey;
                    if (_editConfig.PdfFirstLineOffset < 0f)
                        _settingsFirstLineInput = p.DefaultFirstLinePt.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            // PDF Output Directory
            _editConfig.PdfOutputDirectory = LabeledPathField("PDF Output Dir:", _editConfig.PdfOutputDirectory, isFolder: true, "Select Generated PDF Output Directory");

            // Paper Shading (own row so it never overflows horizontally)
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Paper Color:", GUILayout.Width(170));
            string[] shadings = { "Green", "Blue", "None" };
            string[] shadingLabels = { "Greenbar", "Bluebar", "Plain White" };
            for (int i = 0; i < shadings.Length; i++)
            {
                bool sel = string.Equals(_editConfig.PdfPaperShading, shadings[i], StringComparison.OrdinalIgnoreCase);
                GUI.backgroundColor = sel ? new Color(0.24f, 0.72f, 0.44f) : Color.white;
                if (GUILayout.Button(shadingLabels[i], GUILayout.Width(110), GUILayout.Height(24)))
                    _editConfig.PdfPaperShading = shadings[i];
            }
            GUI.backgroundColor = Color.white;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            // Form Orientation (own row)
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Form Size:", GUILayout.Width(170));
            GUI.backgroundColor = _editConfig.PdfOrientation == 0 ? new Color(0.28f, 0.58f, 0.92f) : Color.white;
            if (GUILayout.Button("132-Col Wide (14.875\" x 11\")", GUILayout.Width(190), GUILayout.Height(24)))
                _editConfig.PdfOrientation = 0;
            GUI.backgroundColor = _editConfig.PdfOrientation == 1 ? new Color(0.28f, 0.58f, 0.92f) : Color.white;
            if (GUILayout.Button("80-Col Portrait (8.5\" x 11\")", GUILayout.Width(185), GUILayout.Height(24)))
                _editConfig.PdfOrientation = 1;
            GUI.backgroundColor = Color.white;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            // User-adjustable page offsets
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.Label("First Line Y (pt):", GUILayout.Width(170));
            string newFl = GUILayout.TextField(_settingsFirstLineInput ?? "", GUILayout.Width(64));
            if (newFl != _settingsFirstLineInput)
            {
                _settingsFirstLineInput = newFl;
                if (string.IsNullOrWhiteSpace(newFl))
                    _editConfig.PdfFirstLineOffset = -1f;
                else if (float.TryParse(newFl, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedFl) && parsedFl >= 0f && parsedFl <= 300f)
                    _editConfig.PdfFirstLineOffset = parsedFl;
            }

            GUILayout.Space(12);
            GUILayout.Label("Lines / Page:", GUILayout.Width(84));
            string newLpp = GUILayout.TextField(_settingsLinesPerPageInput ?? "66", GUILayout.Width(54));
            if (newLpp != _settingsLinesPerPageInput)
            {
                _settingsLinesPerPageInput = newLpp;
                if (int.TryParse(newLpp, out int parsedLpp) && parsedLpp >= 20 && parsedLpp <= 120)
                    _editConfig.PdfLinesPerPage = parsedLpp;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Space(170);
            if (GUILayout.Button($"Reset to {prof.DisplayName} Default ({prof.DefaultFirstLinePt:0.#} pt / {prof.DefaultLinesPerPage} LPP)", GUILayout.Width(320), GUILayout.Height(24)))
            {
                _editConfig.PdfFirstLineOffset = -1f;
                _editConfig.PdfLinesPerPage = prof.DefaultLinesPerPage;
                SyncPdfOffsetInputsFromEditConfig();
                _actionFeedback = $"Reset PDF page offsets to {prof.DisplayName} defaults.";
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
        }

        private void DrawAudioSettingsSection()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Computer Room Audio Mixer", _subHeaderStyle);
            GUILayout.Space(6);

            bool prevMuted = _editConfig.AudioMuted;
            float prevMaster = _editConfig.AudioMasterVolume;
            float prevPrinters = _editConfig.AudioPrintersVolume;
            float prevFans = _editConfig.AudioAmbientFansVolume;
            float prevCat = _editConfig.AudioCatVolume;

            _editConfig.AudioMuted = GUILayout.Toggle(_editConfig.AudioMuted, " Mute All Audio");
            GUILayout.Space(8);

            GUI.enabled = !_editConfig.AudioMuted;
            _editConfig.AudioMasterVolume = DrawVolumeSliderRow("Master Volume:", _editConfig.AudioMasterVolume);
            GUILayout.Space(6);
            _editConfig.AudioPrintersVolume = DrawVolumeSliderRow("Printers (1403 / 3287):", _editConfig.AudioPrintersVolume);
            GUILayout.Space(6);
            _editConfig.AudioAmbientFansVolume = DrawVolumeSliderRow("AC / Mainframe Fans:", _editConfig.AudioAmbientFansVolume);
            GUILayout.Space(6);
            GUI.enabled = !_editConfig.AudioMuted && _editConfig.EnableRoomCat;
            _editConfig.AudioCatVolume = DrawVolumeSliderRow("Patch the Cat (Meow/Purr):", _editConfig.AudioCatVolume);
            GUI.enabled = true;

            if (_editConfig.AudioMuted != prevMuted ||
                !Mathf.Approximately(_editConfig.AudioMasterVolume, prevMaster) ||
                !Mathf.Approximately(_editConfig.AudioPrintersVolume, prevPrinters) ||
                !Mathf.Approximately(_editConfig.AudioAmbientFansVolume, prevFans) ||
                !Mathf.Approximately(_editConfig.AudioCatVolume, prevCat))
            {
                RoomAudioMix.SetLive(
                    _editConfig.AudioMuted,
                    _editConfig.AudioMasterVolume,
                    _editConfig.AudioPrintersVolume,
                    _editConfig.AudioAmbientFansVolume,
                    _editConfig.AudioCatVolume);
            }

            GUILayout.Space(10);
            GUILayout.Label("Operator Alert System (Rotating Beacons & Console Chimes)", _subHeaderStyle);
            bool prevBeacons = _editConfig.EnableAlertBeacons;
            bool prevAlertAudio = _editConfig.EnableAlertAudio;
            _editConfig.EnableAlertBeacons = GUILayout.Toggle(_editConfig.EnableAlertBeacons, " Enable Rotating Beacons & Wall Annunciator Alerts");
            GUI.enabled = _editConfig.EnableAlertBeacons;
            _editConfig.EnableAlertAudio = GUILayout.Toggle(_editConfig.EnableAlertAudio, " Play Audible 3279 Console Beep & Critical Chime");
            GUI.enabled = true;
            if (_editConfig.EnableAlertBeacons != prevBeacons || _editConfig.EnableAlertAudio != prevAlertAudio)
            {
                if (RoomDeviceManager.Instance?.Config != null)
                {
                    RoomDeviceManager.Instance.Config.EnableAlertBeacons = _editConfig.EnableAlertBeacons;
                    RoomDeviceManager.Instance.Config.EnableAlertAudio = _editConfig.EnableAlertAudio;
                    RoomDeviceManager.Instance.AlertSystem?.ApplyUserPreferences();
                }
            }

            GUILayout.Space(10);
            GUILayout.Label("Computer Room Cat (Patch)", _subHeaderStyle);
            bool prevCatEnabled = _editConfig.EnableRoomCat;
            _editConfig.EnableRoomCat = GUILayout.Toggle(_editConfig.EnableRoomCat, " Enable Patch the Computer Room Cat (uncheck to hide cat and save CPU)");
            if (_editConfig.EnableRoomCat != prevCatEnabled)
            {
                if (RoomDeviceManager.Instance?.Config != null)
                {
                    RoomDeviceManager.Instance.Config.EnableRoomCat = _editConfig.EnableRoomCat;
                    RoomDeviceManager.Instance.ApplyRoomCatPreference();
                }
                string catPopup = _editConfig.EnableRoomCat ? "Here comes da kitty!" : "Cat killer! :)";
                _actionFeedback = catPopup;
                ShowHudTransferToast(catPopup, isError: !_editConfig.EnableRoomCat, durationSeconds: 4.0f);
            }

            GUILayout.Space(10);
            GUILayout.Label("IBM Customer Engineer (CE)", _subHeaderStyle);
            bool prevCeEnabled = _editConfig.EnableRoomCe;
            _editConfig.EnableRoomCe = GUILayout.Toggle(_editConfig.EnableRoomCe, " Enable IBM Customer Engineer (roaming CE with cabinet inspections & thought bubbles)");
            if (_editConfig.EnableRoomCe != prevCeEnabled)
            {
                if (RoomDeviceManager.Instance?.Config != null)
                {
                    RoomDeviceManager.Instance.Config.EnableRoomCe = _editConfig.EnableRoomCe;
                    RoomDeviceManager.Instance.ApplyRoomCePreference();
                }
                string cePopup = _editConfig.EnableRoomCe
                    ? "Field Service dispatched! CE is on the floor."
                    : "CE sent back to the branch office.";
                _actionFeedback = cePopup;
                ShowHudTransferToast(cePopup, isError: false, durationSeconds: 4.0f);
            }

            GUILayout.Space(10);
            GUILayout.Label("Graphics & Performance (URP)", _subHeaderStyle);
            bool gfxChanged = false;

            GUILayout.BeginHorizontal();
            GUILayout.Label("Quality Preset:", GUILayout.Width(135));
            foreach (var preset in new[] { "Low", "Medium", "High", "Ultra" })
            {
                bool active = string.Equals(_editConfig.GraphicsPreset, preset, StringComparison.OrdinalIgnoreCase);
                GUI.backgroundColor = active ? new Color(0.24f, 0.62f, 0.90f) : Color.white;
                if (GUILayout.Button(preset, GUILayout.Height(22), GUILayout.Width(72)))
                {
                    RoomGraphicsSettings.ApplyPreset(_editConfig, preset);
                    gfxChanged = true;
                }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"3D Render Scale ({Mathf.RoundToInt(_editConfig.RenderScale * 100f)}%):", GUILayout.Width(165));
            float nextScale = Mathf.Round(GUILayout.HorizontalSlider(_editConfig.RenderScale, 0.50f, 1.00f) * 20f) / 20f;
            if (!Mathf.Approximately(nextScale, _editConfig.RenderScale)) { _editConfig.RenderScale = nextScale; gfxChanged = true; }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("MSAA:", GUILayout.Width(60));
            int[] msaaVals = { 1, 2, 4 };
            string[] msaaLbls = { "Off", "2x", "4x" };
            for (int i = 0; i < msaaVals.Length; i++)
            {
                GUI.backgroundColor = _editConfig.MsaaSamples == msaaVals[i] ? new Color(0.24f, 0.62f, 0.90f) : Color.white;
                if (GUILayout.Button(msaaLbls[i], GUILayout.Height(22), GUILayout.Width(44))) { _editConfig.MsaaSamples = msaaVals[i]; gfxChanged = true; }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.Space(12);
            GUILayout.Label("Shadows:", GUILayout.Width(68));
            string[] shLbls = { "Off", "Low", "Med", "High" };
            for (int i = 0; i < shLbls.Length; i++)
            {
                GUI.backgroundColor = _editConfig.ShadowQuality == i ? new Color(0.24f, 0.62f, 0.90f) : Color.white;
                if (GUILayout.Button(shLbls[i], GUILayout.Height(22), GUILayout.Width(46))) { _editConfig.ShadowQuality = i; gfxChanged = true; }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            bool nextVsync = GUILayout.Toggle(_editConfig.VSyncEnabled, " V-Sync", GUILayout.Width(80));
            if (nextVsync != _editConfig.VSyncEnabled) { _editConfig.VSyncEnabled = nextVsync; gfxChanged = true; }
            GUI.enabled = !_editConfig.VSyncEnabled;
            GUILayout.Label("FPS Cap:", GUILayout.Width(62));
            int[] fpsVals = { 0, 30, 60, 120, 144 };
            string[] fpsLbls = { "Unl", "30", "60", "120", "144" };
            for (int i = 0; i < fpsVals.Length; i++)
            {
                GUI.backgroundColor = _editConfig.MaxFps == fpsVals[i] ? new Color(0.24f, 0.62f, 0.90f) : Color.white;
                if (GUILayout.Button(fpsLbls[i], GUILayout.Height(22), GUILayout.Width(42))) { _editConfig.MaxFps = fpsVals[i]; gfxChanged = true; }
            }
            GUI.backgroundColor = Color.white;
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Camera FOV ({_editConfig.CameraFov:0}°):", GUILayout.Width(135));
            float nextFov = Mathf.Round(GUILayout.HorizontalSlider(_editConfig.CameraFov, 55f, 90f));
            if (!Mathf.Approximately(nextFov, _editConfig.CameraFov)) { _editConfig.CameraFov = nextFov; gfxChanged = true; }
            GUILayout.Space(10);
            bool nextFpsShow = GUILayout.Toggle(_editConfig.ShowFpsCounter, " Show FPS", GUILayout.Width(90));
            if (nextFpsShow != _editConfig.ShowFpsCounter) { _editConfig.ShowFpsCounter = nextFpsShow; gfxChanged = true; }
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label("Overhead Ceiling Lighting (Press [L] to toggle Lights-Out)", _subHeaderStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Tone Presets:", GUILayout.Width(135));
            if (GUILayout.Button("Cool 6500K", GUILayout.Height(22), GUILayout.Width(82))) { _editConfig.OverheadWarmth = -0.45f; gfxChanged = true; }
            if (GUILayout.Button("Neutral", GUILayout.Height(22), GUILayout.Width(68))) { _editConfig.OverheadWarmth = 0.0f; gfxChanged = true; }
            if (GUILayout.Button("Warm Office", GUILayout.Height(22), GUILayout.Width(88))) { _editConfig.OverheadWarmth = 0.45f; gfxChanged = true; }
            if (GUILayout.Button("Cozy Warm", GUILayout.Height(22), GUILayout.Width(82))) { _editConfig.OverheadWarmth = 0.85f; gfxChanged = true; }
            if (GUILayout.Button("Bright+", GUILayout.Height(22), GUILayout.Width(64))) { _editConfig.OverheadBrightness = 1.45f; gfxChanged = true; }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Brightness ({Mathf.RoundToInt(_editConfig.OverheadBrightness * 100f)}%):", GUILayout.Width(155));
            float nextBright = Mathf.Round(GUILayout.HorizontalSlider(_editConfig.OverheadBrightness, 0.50f, 2.00f) * 20f) / 20f;
            if (!Mathf.Approximately(nextBright, _editConfig.OverheadBrightness)) { _editConfig.OverheadBrightness = nextBright; gfxChanged = true; }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            string warmLbl = _editConfig.OverheadWarmth < -0.15f ? "Cool"
                : (_editConfig.OverheadWarmth > 0.60f ? "Cozy Warm"
                : (_editConfig.OverheadWarmth > 0.15f ? "Warm" : "Neutral"));
            GUILayout.Label($"Color Tone ({warmLbl}):", GUILayout.Width(155));
            float nextWarm = Mathf.Round(GUILayout.HorizontalSlider(_editConfig.OverheadWarmth, -0.50f, 1.00f) * 20f) / 20f;
            if (!Mathf.Approximately(nextWarm, _editConfig.OverheadWarmth)) { _editConfig.OverheadWarmth = nextWarm; gfxChanged = true; }
            GUILayout.EndHorizontal();

            if (gfxChanged)
            {
                RoomGraphicsSettings.ApplyFromConfig(_editConfig);
                if (RoomDeviceManager.Instance?.Config != null)
                {
                    var live = RoomDeviceManager.Instance.Config;
                    live.GraphicsPreset = _editConfig.GraphicsPreset;
                    live.RenderScale = _editConfig.RenderScale;
                    live.MsaaSamples = _editConfig.MsaaSamples;
                    live.ShadowQuality = _editConfig.ShadowQuality;
                    live.VSyncEnabled = _editConfig.VSyncEnabled;
                    live.MaxFps = _editConfig.MaxFps;
                    live.CameraFov = _editConfig.CameraFov;
                    live.ShowFpsCounter = _editConfig.ShowFpsCounter;
                    live.OverheadBrightness = _editConfig.OverheadBrightness;
                    live.OverheadWarmth = _editConfig.OverheadWarmth;
                }
            }

            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.22f, 0.68f, 0.42f);
            if (GUILayout.Button("Save Audio & Room", GUILayout.Width(175), GUILayout.Height(28)))
            {
                if (RoomDeviceManager.Instance?.Config != null)
                {
                    var liveCfg = RoomDeviceManager.Instance.Config;
                    liveCfg.AudioMuted = _editConfig.AudioMuted;
                    liveCfg.AudioMasterVolume = _editConfig.AudioMasterVolume;
                    liveCfg.AudioPrintersVolume = _editConfig.AudioPrintersVolume;
                    liveCfg.AudioAmbientFansVolume = _editConfig.AudioAmbientFansVolume;
                    liveCfg.AudioCatVolume = _editConfig.AudioCatVolume;
                    liveCfg.EnableRoomCat = _editConfig.EnableRoomCat;
                    liveCfg.EnableRoomCe = _editConfig.EnableRoomCe;
                    liveCfg.EnableAlertBeacons = _editConfig.EnableAlertBeacons;
                    liveCfg.EnableAlertAudio = _editConfig.EnableAlertAudio;
                    RoomConfigService.Save(liveCfg);
                    RoomAudioMix.ApplyFromConfig(liveCfg);
                    RoomDeviceManager.Instance.ApplyRoomCatPreference();
                    RoomDeviceManager.Instance.ApplyRoomCePreference();
                    RoomDeviceManager.Instance.AlertSystem?.ApplyUserPreferences();
                }
                else
                {
                    RoomConfigService.Save(_editConfig);
                }
                _actionFeedback = "Saved audio & room settings.";
            }
            GUI.backgroundColor = Color.white;

            GUILayout.Space(8);
            if (GUILayout.Button("Reset Volumes to 100%", GUILayout.Width(175), GUILayout.Height(28)))
            {
                _editConfig.AudioMuted = false;
                _editConfig.AudioMasterVolume = 1.0f;
                _editConfig.AudioPrintersVolume = 1.0f;
                _editConfig.AudioAmbientFansVolume = 1.0f;
                RoomAudioMix.SetLive(false, 1.0f, 1.0f, 1.0f);
                _actionFeedback = "Reset audio volumes to 100%.";
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label("Sliders preview live as you adjust them. Click 'Save Audio Settings' (or 'Save & Discover') to persist.");
            GUILayout.EndVertical();
        }

        private static float DrawVolumeSliderRow(string label, float value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(170));
            float next = GUILayout.HorizontalSlider(Mathf.Clamp01(value), 0f, 1f, GUILayout.ExpandWidth(true));
            GUILayout.Space(10);
            GUILayout.Label($"{Mathf.RoundToInt(next * 100f)}%", GUILayout.Width(46));
            GUILayout.EndHorizontal();
            return next;
        }

        private void DrawAdminSavedConnectionsSection()
        {
            if (_editConfig.SavedTerminalConnections == null)
                _editConfig.SavedTerminalConnections = new List<string>();

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Saved 3279 Terminal Connections (Administrator)", _subHeaderStyle);

            _editConfig.LockSavedTerminalConnections = GUILayout.Toggle(
                _editConfig.LockSavedTerminalConnections,
                " Lock saved connection list (prevent users from adding, editing, or deleting entries on terminals)");

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Add Entry:", GUILayout.Width(72));
            _settingsNewConnInput = GUILayout.TextField(_settingsNewConnInput ?? "", GUILayout.ExpandWidth(true));
            if (GUILayout.Button("Add", GUILayout.Width(64)))
            {
                if (TerminalConnectionSpec.TryParse(_settingsNewConnInput, out var parsed, out string err))
                {
                    string canonical = parsed.FormatCanonical();
                    _editConfig.AddOrUpdateSavedConnection(canonical, bypassAdminLock: true);
                    _settingsNewConnInput = "";
                    _actionFeedback = $"Added '{canonical}'. Click 'Save Connections & Lock State' or 'Save & Discover' to persist.";
                }
                else
                {
                    _actionFeedback = err;
                }
            }
            GUILayout.EndHorizontal();

            if (_editConfig.SavedTerminalConnections.Count == 0)
            {
                GUILayout.Label("  (No saved terminal connections.)");
            }
            else
            {
                for (int i = 0; i < _editConfig.SavedTerminalConnections.Count; i++)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{i + 1}.", GUILayout.Width(24));
                    _editConfig.SavedTerminalConnections[i] = GUILayout.TextField(_editConfig.SavedTerminalConnections[i] ?? "", GUILayout.ExpandWidth(true));
                    if (GUILayout.Button("Normalize", GUILayout.Width(76)))
                    {
                        if (TerminalConnectionSpec.TryParse(_editConfig.SavedTerminalConnections[i], out var parsed, out string err))
                        {
                            string canonical = parsed.FormatCanonical();
                            _editConfig.UpdateSavedConnectionAt(i, canonical, bypassAdminLock: true);
                            _actionFeedback = $"Updated entry to '{canonical}'.";
                        }
                        else
                        {
                            _actionFeedback = err;
                        }
                    }
                    GUI.backgroundColor = new Color(0.85f, 0.30f, 0.25f);
                    if (GUILayout.Button("Delete", GUILayout.Width(60)))
                    {
                        string removed = _editConfig.SavedTerminalConnections[i];
                        _editConfig.SavedTerminalConnections.RemoveAt(i);
                        _actionFeedback = $"Deleted '{removed}'.";
                        GUI.backgroundColor = Color.white;
                        GUILayout.EndHorizontal();
                        break;
                    }
                    GUI.backgroundColor = Color.white;
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.22f, 0.68f, 0.42f);
            if (GUILayout.Button("Save Connections & Lock State", GUILayout.Width(210), GUILayout.Height(26)))
            {
                var normalized = new List<string>();
                for (int i = 0; i < _editConfig.SavedTerminalConnections.Count; i++)
                {
                    string raw = (_editConfig.SavedTerminalConnections[i] ?? "").Trim();
                    if (string.IsNullOrEmpty(raw))
                        continue;
                    if (!TerminalConnectionSpec.TryParse(raw, out var parsed, out string err))
                    {
                        _actionFeedback = $"Entry #{i + 1} invalid: {err}";
                        GUI.backgroundColor = Color.white;
                        GUILayout.EndHorizontal();
                        GUILayout.EndVertical();
                        return;
                    }
                    string c = parsed.FormatCanonical();
                    if (!normalized.Exists(x => string.Equals(x, c, StringComparison.OrdinalIgnoreCase)))
                        normalized.Add(c);
                }
                _editConfig.SavedTerminalConnections = normalized;
                if (RoomDeviceManager.Instance?.Config != null)
                {
                    RoomDeviceManager.Instance.Config.SavedTerminalConnections = new List<string>(normalized);
                    RoomDeviceManager.Instance.Config.LockSavedTerminalConnections = _editConfig.LockSavedTerminalConnections;
                    RoomConfigService.Save(RoomDeviceManager.Instance.Config);
                }
                else
                {
                    RoomConfigService.Save(_editConfig);
                }
                _actionFeedback = $"Saved {normalized.Count} terminal connection(s) ({(_editConfig.LockSavedTerminalConnections ? "Locked" : "Unlocked")}).";
            }
            GUI.backgroundColor = Color.white;

            GUILayout.FlexibleSpace();
            GUI.enabled = _editConfig.SavedTerminalConnections.Count > 0;
            GUI.backgroundColor = new Color(0.85f, 0.28f, 0.25f);
            if (GUILayout.Button("Erase All Saved Connections", GUILayout.Width(195), GUILayout.Height(26)))
            {
                _editConfig.ClearSavedConnections(bypassAdminLock: true);
                if (RoomDeviceManager.Instance?.Config != null)
                {
                    RoomDeviceManager.Instance.Config.ClearSavedConnections(bypassAdminLock: true);
                    RoomConfigService.Save(RoomDeviceManager.Instance.Config);
                }
                _actionFeedback = "Erased all saved 3279 terminal connections.";
            }
            GUI.backgroundColor = Color.white;
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
        }

        private static string LabeledField(string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(170));
            var next = GUILayout.TextField(value ?? "");
            GUILayout.EndHorizontal();
            return next;
        }

        private static string LabeledPathField(
            string label,
            string value,
            bool isFolder,
            string dialogTitle,
            string extensions = "",
            string fallbackInitialDir = "")
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(170));
            var next = GUILayout.TextField(value ?? "", GUILayout.ExpandWidth(true));
            if (GUILayout.Button("Browse...", GUILayout.Width(82)))
            {
                string initial = !string.IsNullOrWhiteSpace(next) ? next : fallbackInitialDir;
                string picked = isFolder
                    ? NativeFileBrowser.PickFolder(dialogTitle, initial)
                    : NativeFileBrowser.PickFile(dialogTitle, initial, extensions);
                if (!string.IsNullOrWhiteSpace(picked))
                    next = picked;
            }
            GUILayout.EndHorizontal();
            return next;
        }

        private void RefreshTapeList()
        {
            var svc = RoomDeviceManager.Instance?.TapeService;
            if (svc == null)
            {
                _tapeSubdirs = new List<string>();
                _tapeFiles = new List<TapeFileInfo>();
                _selectedTapeIndex = -1;
                return;
            }

            if (!string.IsNullOrEmpty(_tapeCurrentSubdir))
            {
                string resolved = svc.ResolveSubdirectory(_tapeCurrentSubdir);
                string root = svc.ResolveSubdirectory("");
                if (string.Equals(resolved, root, StringComparison.OrdinalIgnoreCase))
                    _tapeCurrentSubdir = "";
            }

            _tapeSubdirs = svc.ListSubdirectories(_tapeCurrentSubdir);
            _tapeFiles = svc.ListTapes(_tapeCurrentSubdir);
            _selectedTapeIndex = _tapeFiles.Count > 0 ? 0 : -1;
        }

        private void RefreshCardLists()
        {
            var svc = RoomDeviceManager.Instance?.CardService;
            if (svc == null)
            {
                _readerSubdirs = new List<string>();
                _readerDecks = new List<CardDeckFileInfo>();
                _punchSubdirs = new List<string>();
                _punchDecks = new List<CardDeckFileInfo>();
                return;
            }

            if (!string.IsNullOrEmpty(_readerCurrentSubdir))
            {
                if (string.Equals(svc.ResolveReaderSubdirectory(_readerCurrentSubdir), svc.ResolveReaderSubdirectory(""), StringComparison.OrdinalIgnoreCase))
                    _readerCurrentSubdir = "";
            }
            if (!string.IsNullOrEmpty(_punchCurrentSubdir))
            {
                if (string.Equals(svc.ResolvePunchSubdirectory(_punchCurrentSubdir), svc.ResolvePunchSubdirectory(""), StringComparison.OrdinalIgnoreCase))
                    _punchCurrentSubdir = "";
            }

            _readerSubdirs = svc.ListReaderSubdirectories(_readerCurrentSubdir);
            _readerDecks = svc.ListReaderDecks(_readerCurrentSubdir);
            _punchSubdirs = svc.ListPunchSubdirectories(_punchCurrentSubdir);
            _punchDecks = svc.ListPunchedDecks(_punchCurrentSubdir);
        }

        private void RefreshPrintoutList(Printer1403Unit printer = null)
        {
            if (RoomDeviceManager.Instance == null) return;
            _printoutFiles = RoomDeviceManager.Instance.PrinterService.ListPrintouts();
            _selectedPrintoutIdx = -1;

            // Include generated job PDFs from PdfOutputDirectory (across per-UserID subfolders, newest first)
            string pdfDir = RoomDeviceManager.Instance.Config?.PdfOutputDirectory;
            if (!string.IsNullOrWhiteSpace(pdfDir) && Directory.Exists(pdfDir))
            {
                try
                {
                    var pdfs = Directory.GetFiles(pdfDir, "*.pdf", SearchOption.AllDirectories);
                    Array.Sort(pdfs, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
                    for (int i = 0; i < pdfs.Length; i++)
                    {
                        string full = Path.GetFullPath(pdfs[i]);
                        bool dup = false;
                        for (int j = 0; j < _printoutFiles.Count; j++)
                        {
                            if (string.Equals(_printoutFiles[j].FullPath, full, StringComparison.OrdinalIgnoreCase))
                            {
                                dup = true;
                                break;
                            }
                        }
                        if (dup) continue;
                        var fi = new FileInfo(full);
                        _printoutFiles.Add(new PrintoutFileInfo
                        {
                            FileName = fi.Name,
                            FullPath = full,
                            SizeBytes = fi.Length,
                            LastModifiedUtc = fi.LastWriteTimeUtc
                        });
                    }
                }
                catch { }
            }

            string preferredFileName = null;
            if (printer != null && printer.BoundDeviceInfo != null && printer.BoundDeviceInfo.HasMediaMounted)
            {
                string attached = printer.BoundDeviceInfo.AttachedResource;
                preferredFileName = System.IO.Path.GetFileName(attached);

                // If the printer's attached spool lives outside PrinterOutputDirectory (e.g. log/hardcopy.log in mvs-tk5),
                // resolve it relative to BundledHerculesDirectory and include it in the list.
                string resolvedPath = null;
                if (System.IO.File.Exists(attached))
                {
                    resolvedPath = System.IO.Path.GetFullPath(attached);
                }
                else
                {
                    string tk5Dir = RoomDeviceManager.Instance.Config?.BundledHerculesDirectory;
                    if (!string.IsNullOrWhiteSpace(tk5Dir))
                    {
                        string candidate = System.IO.Path.Combine(tk5Dir, attached.Replace('/', System.IO.Path.DirectorySeparatorChar));
                        if (System.IO.File.Exists(candidate))
                            resolvedPath = System.IO.Path.GetFullPath(candidate);
                    }
                }

                if (!string.IsNullOrEmpty(resolvedPath))
                {
                    bool existsInList = false;
                    for (int i = 0; i < _printoutFiles.Count; i++)
                    {
                        if (string.Equals(_printoutFiles[i].FullPath, resolvedPath, StringComparison.OrdinalIgnoreCase))
                        {
                            existsInList = true;
                            _selectedPrintoutIdx = i;
                            break;
                        }
                    }

                    if (!existsInList)
                    {
                        try
                        {
                            var fi = new System.IO.FileInfo(resolvedPath);
                            _printoutFiles.Insert(0, new PrintoutFileInfo
                            {
                                FileName = fi.Name,
                                FullPath = fi.FullName,
                                SizeBytes = fi.Exists ? fi.Length : 0,
                                LastModifiedUtc = fi.Exists ? fi.LastWriteTimeUtc : DateTime.UtcNow
                            });
                            _selectedPrintoutIdx = 0;
                        }
                        catch { }
                    }
                }
            }

            if (_selectedPrintoutIdx < 0 && !string.IsNullOrEmpty(preferredFileName))
            {
                for (int i = 0; i < _printoutFiles.Count; i++)
                {
                    if (string.Equals(_printoutFiles[i].FileName, preferredFileName, StringComparison.OrdinalIgnoreCase))
                    {
                        _selectedPrintoutIdx = i;
                        break;
                    }
                }
            }

            if (_selectedPrintoutIdx < 0 && _printoutFiles.Count > 0)
                _selectedPrintoutIdx = 0;

            if (_selectedPrintoutIdx >= 0 && _selectedPrintoutIdx < _printoutFiles.Count)
                LoadSelectedPrintout(_printoutFiles[_selectedPrintoutIdx]);
            else
                _printoutText = "(no printout file available for this printer)";
        }

        private async System.Threading.Tasks.Task StartBundledTk5AndConnectAsync(string tk5Dir, bool closeWizard, bool applyTk5Defaults = true)
        {
            if (_isStartingTk5) return;
            _isStartingTk5 = true;
            try
            {
                if (applyTk5Defaults && BundledTk5Launcher.IsValidTk5Directory(tk5Dir))
                    BundledTk5Launcher.ApplyTk5ConfigDefaults(_editConfig, tk5Dir);
                _editConfig.FirstRunCompleted = true;
                _editConfig.EnsurePlatformDefaults();

                var launch = await BundledTk5Launcher.StartAndWaitReadyAsync(
                    tk5Dir,
                    progress => _actionFeedback = progress,
                    maxWaitSeconds: 35,
                    launchCommand: _editConfig.HerculesLaunchCommand,
                    httpHost: _editConfig.GetHerculesHost(),
                    httpPort: _editConfig.GetHerculesPort());

                _actionFeedback = launch.Message;
                if (!launch.Success)
                    return;

                RoomDeviceManager.Instance.SaveAndApplyConfig(_editConfig);
                if (closeWizard)
                {
                    _showFirstRunWizard = false;
                    ComputerRoomUiState.SetPanelOpen(false);
                }

                await SyncHerculesNowAsync();

                if (!closeWizard && _showSettings)
                {
                    CloseAllPanels();
                }
            }
            catch (Exception ex)
            {
                _actionFeedback = $"Bundled TK5 start error: {ex.Message}";
            }
            finally
            {
                _isStartingTk5 = false;
            }
        }

        private async System.Threading.Tasks.Task SyncHerculesNowAsync()
        {
            _actionFeedback = "Discovering devices from Hercules...";
            var snap = await RoomDeviceManager.Instance.DiscoverAndSyncDevicesAsync();
            _actionFeedback = snap.IsSimulated
                ? $"Offline Simulation active ({snap.Devices.Count} devices). {snap.ErrorMessage}"
                : $"Synced {snap.Devices.Count} devices from {snap.SourceUrl} (Arch: {snap.ArchMode}).";
        }

        private async System.Threading.Tasks.Task SendMainframeCmdAsync(string cmd)
        {
            var res = await RoomDeviceManager.Instance.Client.SendCommandAsync(cmd);
            _actionFeedback = res.Success ? res.Output : $"Error: {res.ErrorMessage}";
        }

        private async System.Threading.Tasks.Task VaryConsoleAndSendEnterAsync(Terminal3279Unit term = null)
        {
            var targetTerm = term ?? RoomDeviceManager.Instance?.MvsConsoleTerminal;
            string cuu = (targetTerm != null && !string.IsNullOrWhiteSpace(targetTerm.CuuAddress))
                ? targetTerm.CuuAddress.Trim().ToUpperInvariant().PadLeft(4, '0')
                : "0010";
            string shortCuu = (cuu.Length == 4 && cuu.StartsWith("0")) ? cuu.Substring(1) : cuu;

            var mgr = RoomDeviceManager.Instance;
            var activeOs = MainframeOsProfiles.Parse(mgr?.Config?.MainframeOs).Os;
            bool isZos = activeOs == MainframeOsType.Zos || (mgr != null && mgr.IsModernZMode);

            if (isZos && targetTerm != null)
            {
                await targetTerm.VaryZosMasterConsoleAsync(cuu);
                await System.Threading.Tasks.Task.Delay(450);
                if (targetTerm.IsBuiltInConnected)
                    targetTerm.BuiltInSession?.SendClear();
                return;
            }

            await SendMainframeCmdAsync($"/v {shortCuu},console");
            await System.Threading.Tasks.Task.Delay(350);
            await SendMainframeCmdAsync($"/v {shortCuu},mstcons");
            await System.Threading.Tasks.Task.Delay(500);
            if (targetTerm != null && targetTerm.IsBuiltInConnected)
            {
                targetTerm.BuiltInSession?.SendEnter();
            }
        }

        private async System.Threading.Tasks.Task RefreshConsoleSyslogAsync(bool scrollToBottom = false)
        {
            try
            {
                _consoleLog = await RoomDeviceManager.Instance.Client.GetSyslogAsync(100);
                if (scrollToBottom)
                    _scrollConsoleToBottom = true;
            }
            catch (Exception ex)
            {
                _consoleLog = $"Failed to fetch syslog: {ex.Message}";
            }
        }

        private async System.Threading.Tasks.Task SendConsoleCmdAsync(string cmd)
        {
            var res = await RoomDeviceManager.Instance.Client.SendCommandAsync(cmd);
            _actionFeedback = res.Success ? $"Sent: {cmd}" : $"Error: {res.ErrorMessage}";
            if (res.Success && !string.IsNullOrEmpty(res.Output))
            {
                _consoleLog += $"\n> {cmd}\n{res.Output}";
                _scrollConsoleToBottom = true;
            }
            else
            {
                await RefreshConsoleSyslogAsync(scrollToBottom: true);
            }
        }

        private async System.Threading.Tasks.Task MountSelectedTapeAsync(TapeDriveUnit tape, TapeFileInfo file)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || mgr.TapeService == null) return;

            string targetPath = file.FullPath;
            if (mgr.IsRemoteHerculesHost)
            {
                if (mgr.IsSidecarAvailable)
                {
                    _sidecarBusy = true;
                    try
                    {
                        string remoteRel = string.IsNullOrEmpty(_sidecarTapeSubdir) ? file.FileName : $"{_sidecarTapeSubdir}/{file.FileName}";
                        _actionFeedback = $"Transferring {file.FileName} to remote host via encrypted sidecar...";
                        var upRes = await mgr.Sidecar.UploadFileAsync("tapes", remoteRel, file.FullPath, overwrite: false);
                        if (upRes.Success)
                        {
                            targetPath = upRes.HostPath;
                            ShowHudTransferToast($"Sidecar upload complete: {file.FileName} ({upRes.BytesTransferred:N0} B) — mounting on {tape.CuuAddress}");
                            await RefreshSidecarTapeListAsync();
                        }
                        else if (upRes.ErrorMessage != null && upRes.ErrorMessage.IndexOf("409", StringComparison.Ordinal) >= 0)
                        {
                            var listing = await mgr.Sidecar.ListDirectoryAsync("tapes", _sidecarTapeSubdir);
                            string found = null;
                            if (listing.Success)
                            {
                                foreach (var f in listing.Files)
                                    if (string.Equals(f.Name, file.FileName, StringComparison.OrdinalIgnoreCase)) { found = f.HostPath; break; }
                            }
                            if (string.IsNullOrEmpty(found))
                            {
                                _actionFeedback = $"Sidecar transfer failed: {upRes.ErrorMessage}";
                                return;
                            }
                            targetPath = found;
                        }
                        else
                        {
                            _actionFeedback = $"Sidecar transfer failed: {upRes.ErrorMessage}";
                            return;
                        }
                    }
                    finally { _sidecarBusy = false; }
                }
                else
                {
                    string mapped = RoomConfig.TranslateLocalToRemotePath(
                        mgr.Config?.TapeDirectory, mgr.Config?.RemoteTapePathPrefix, file.FullPath, mgr.IsHerculesHostUnix);
                    if (string.IsNullOrEmpty(mapped))
                    {
                        _actionFeedback = $"'{file.FileName}' is local to your machine. Copy it to the remote Hercules host's tape directory and use 'Load Remote Path' (or connect the sidecar / map a Remote Tape Prefix).";
                        return;
                    }
                    targetPath = mapped;
                }
            }

            var res = await mgr.TapeService.MountTapeAsync(mgr.Client, tape.CuuAddress, targetPath);
            if (res.Success)
            {
                tape.SetMountedTape(targetPath);
                _actionFeedback = $"Loaded {file.FileName} on {tape.CuuAddress}.";
                _ = SyncHerculesNowAsync();
            }
            else
            {
                _actionFeedback = $"Load failed: {res.ErrorMessage}";
            }
        }

        private async System.Threading.Tasks.Task LoadRemoteTapePathAsync(TapeDriveUnit tape, string remotePath)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || mgr.TapeService == null || string.IsNullOrWhiteSpace(remotePath)) return;

            var res = await mgr.TapeService.MountTapeAsync(mgr.Client, tape.CuuAddress, remotePath);
            if (res.Success)
            {
                tape.SetMountedTape(remotePath);
                _actionFeedback = $"Loaded remote tape {remotePath} on {tape.CuuAddress}.";
                _ = SyncHerculesNowAsync();
            }
            else
            {
                _actionFeedback = $"Remote load failed: {res.ErrorMessage}";
            }
        }

        private void TrySubmitCardDeckWithRemoteGuard(CardReaderPunchUnit card, HerculesDeviceInfo target, CardDeckFileInfo deck)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || deck == null || target == null) return;

            if (target.IsSockDev || !mgr.IsRemoteHerculesHost)
            {
                _pendingRemoteDeck = null;
                _pendingRemoteReader = null;
                _pendingRemoteSockDevFallback = null;
                _ = SubmitCardDeckAsync(target, deck);
                return;
            }

            // Remote Hercules + file-based reader: prefer encrypted sidecar upload if available
            if (mgr.IsSidecarAvailable)
            {
                _pendingRemoteDeck = null;
                _pendingRemoteReader = null;
                _pendingRemoteSockDevFallback = null;
                _ = UploadAndSubmitCardDeckViaSidecarAsync(target, deck);
                return;
            }

            // Otherwise translate if RemoteCardReaderPathPrefix is mapped
            string mapped = RoomConfig.TranslateLocalToRemotePath(
                mgr.Config?.CardReaderDirectory, mgr.Config?.RemoteCardReaderPathPrefix, deck.FullPath, mgr.IsHerculesHostUnix);
            if (!string.IsNullOrEmpty(mapped))
            {
                _pendingRemoteDeck = null;
                _pendingRemoteReader = null;
                _pendingRemoteSockDevFallback = null;
                _ = SubmitRemoteFileCardDeckAsync(target, deck.FileName, mapped);
                return;
            }

            // Otherwise warn the user and offer to send via an available sockdev reader!
            HerculesDeviceInfo sockFallback = null;
            if (card != null && card.BoundReaders != null)
            {
                for (int i = 0; i < card.BoundReaders.Count; i++)
                {
                    if (card.BoundReaders[i].IsSockDev && card.BoundReaders[i].SockDevPort > 0)
                    {
                        sockFallback = card.BoundReaders[i];
                        break;
                    }
                }
            }

            _pendingRemoteDeck = deck;
            _pendingRemoteReader = target;
            _pendingRemoteSockDevFallback = sockFallback;
        }

        private async System.Threading.Tasks.Task UploadAndSubmitCardDeckViaSidecarAsync(HerculesDeviceInfo reader, CardDeckFileInfo deck)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || !mgr.IsSidecarAvailable || deck == null) return;
            _sidecarBusy = true;
            try
            {
                string remoteRel = string.IsNullOrEmpty(_readerCurrentSubdir)
                    ? deck.FileName
                    : $"{_readerCurrentSubdir.Replace('\\', '/')}/{deck.FileName}";
                _actionFeedback = $"Uploading {deck.FileName} to remote host via encrypted sidecar...";
                var upRes = await mgr.Sidecar.UploadFileAsync("cards", remoteRel, deck.FullPath, overwrite: true);
                if (!upRes.Success)
                {
                    _actionFeedback = $"Sidecar card upload failed: {upRes.ErrorMessage}";
                    ShowHudTransferToast($"Sidecar card upload failed ({deck.FileName}): {upRes.ErrorMessage}", isError: true);
                    return;
                }
                ShowHudTransferToast($"Sidecar upload complete: {deck.FileName} ({upRes.BytesTransferred:N0} B) — submitting to {reader.CuuAddress}");
                await SubmitRemoteFileCardDeckAsync(reader, deck.FileName, upRes.HostPath);
            }
            finally { _sidecarBusy = false; }
        }

        private async System.Threading.Tasks.Task SubmitRemoteFileCardDeckAsync(HerculesDeviceInfo reader, string displayName, string remotePath)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || mgr.Client == null) return;
            mgr.CardUnit?.PlayCardFeedSound();
            string mode = _cardForceEbcdic ? "ebcdic" : "ascii";
            var res = await mgr.Client.SendCommandAsync($"devinit {reader.CuuAddress} \"{remotePath}\" {mode}");
            _actionFeedback = res.Success
                ? $"Submitted remote deck {displayName} to reader {reader.CuuAddress}: {res.Output}"
                : $"Submit failed: {res.ErrorMessage}";
        }

        private void CreateNewCardDeckInCurrentDir()
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null) return;

            string dir = mgr.CardService != null && !string.IsNullOrWhiteSpace(mgr.CardService.ReaderRootDirectory)
                ? mgr.CardService.ResolveReaderSubdirectory(_readerCurrentSubdir)
                : mgr.Config?.CardReaderDirectory;
            if (string.IsNullOrWhiteSpace(dir))
                dir = Path.Combine(RoomConfigService.ProfileDirectory, "ExternalData", "CardReader");

            string fname = Path.GetFileName((_newDeckFileName ?? "NEWJOB.jcl").Trim());
            if (string.IsNullOrWhiteSpace(fname)) fname = "NEWJOB.jcl";
            if (string.IsNullOrEmpty(Path.GetExtension(fname)))
                fname += ".jcl";

            try
            {
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                string fullPath = Path.Combine(dir, fname);
                if (File.Exists(fullPath))
                {
                    _actionFeedback = $"Deck '{fname}' already exists in this folder — refusing to overwrite.";
                    return;
                }

                string jobName = Path.GetFileNameWithoutExtension(fname).ToUpperInvariant();
                if (jobName.Length > 8) jobName = jobName.Substring(0, 8);
                if (string.IsNullOrEmpty(jobName) || !char.IsLetter(jobName[0])) jobName = "NEWJOB";

                string content = _newDeckIncludeJclHeader
                    ? $"//{jobName} JOB (ACCT),'USER',CLASS=A,MSGCLASS=H,NOTIFY=&SYSUID\r\n//STEP1    EXEC PGM=IEFBR14\r\n//\r\n"
                    : "";
                File.WriteAllText(fullPath, content, System.Text.Encoding.ASCII);
                RefreshCardLists();

                for (int i = 0; i < _readerDecks.Count; i++)
                {
                    if (string.Equals(_readerDecks[i].FullPath, fullPath, StringComparison.OrdinalIgnoreCase))
                    {
                        _selectedReaderIndex = i;
                        _cardPreviewText = mgr.CardService.PreviewDeck(fullPath, _cardForceEbcdic);
                        break;
                    }
                }
                _actionFeedback = $"Created new card deck {fname}.";
            }
            catch (Exception ex)
            {
                _actionFeedback = $"Failed to create card deck: {ex.Message}";
            }
        }

        private async System.Threading.Tasks.Task CreateNewPunchFileAsync(string punchCuu)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null) return;

            bool isRemote = mgr.IsRemoteHerculesHost;
            bool hasPunchPrefix = mgr.Config != null && !string.IsNullOrWhiteSpace(mgr.Config.RemoteCardPunchPathPrefix);
            string mode = _cardForceEbcdic ? "ebcdic" : "ascii";

            if (isRemote && !hasPunchPrefix)
            {
                string remotePath = (_newPunchFileName ?? "pch/PUNCH01.pch").Trim();
                if (string.IsNullOrWhiteSpace(remotePath))
                {
                    _actionFeedback = "Enter a remote punch output path (e.g. pch/PUNCH01.pch).";
                    return;
                }
                if (mgr.Client == null || mgr.Client.IsSimulated)
                {
                    _actionFeedback = "Connect to Hercules to create a remote punch output file.";
                    return;
                }
                var res = await mgr.Client.SendCommandAsync($"devinit {punchCuu} \"{remotePath}\" {mode}");
                _actionFeedback = res.Success
                    ? $"Redirected punch {punchCuu} to remote file '{remotePath}' ({mode})."
                    : $"Remote punch devinit failed: {res.ErrorMessage}";
                return;
            }

            string dir = mgr.CardService != null && !string.IsNullOrWhiteSpace(mgr.CardService.PunchRootDirectory)
                ? mgr.CardService.ResolvePunchSubdirectory(_punchCurrentSubdir)
                : mgr.Config?.CardPunchDirectory;
            if (string.IsNullOrWhiteSpace(dir))
                dir = Path.Combine(RoomConfigService.ProfileDirectory, "ExternalData", "CardPunch");

            string fname = Path.GetFileName((_newPunchFileName ?? "PUNCH01.pch").Trim());
            if (string.IsNullOrWhiteSpace(fname)) fname = "PUNCH01.pch";
            if (string.IsNullOrEmpty(Path.GetExtension(fname)))
                fname += ".pch";

            try
            {
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                string fullPath = Path.Combine(dir, fname);
                if (File.Exists(fullPath))
                {
                    _actionFeedback = $"Punch file '{fname}' already exists in this folder — refusing to overwrite.";
                    return;
                }

                File.WriteAllText(fullPath, "", System.Text.Encoding.ASCII);
                RefreshCardLists();

                if (_newPunchDevinitAfterCreate && mgr.Client != null && !string.IsNullOrWhiteSpace(punchCuu))
                {
                    string targetPath = isRemote
                        ? RoomConfig.TranslateLocalToRemotePath(mgr.Config?.CardPunchDirectory, mgr.Config?.RemoteCardPunchPathPrefix, fullPath, mgr.IsHerculesHostUnix)
                        : fullPath;
                    if (!string.IsNullOrEmpty(targetPath))
                    {
                        var res = await mgr.Client.SendCommandAsync($"devinit {punchCuu} \"{targetPath}\" {mode}");
                        _actionFeedback = res.Success
                            ? $"Created {fname} and attached to punch {punchCuu} ({mode})."
                            : $"Created {fname}, but devinit {punchCuu} failed: {res.ErrorMessage}";
                        return;
                    }
                }
                _actionFeedback = $"Created new punch file {fname}.";
            }
            catch (Exception ex)
            {
                _actionFeedback = $"Failed to create punch file: {ex.Message}";
            }
        }

        private async System.Threading.Tasks.Task DismountTapeAsync(TapeDriveUnit tape)
        {
            var res = await RoomDeviceManager.Instance.TapeService.DismountTapeAsync(
                RoomDeviceManager.Instance.Client, tape.CuuAddress);
            if (res.Success)
            {
                tape.SetMountedTape("");
                _actionFeedback = $"Unloaded tape from {tape.CuuAddress}.";
                _ = SyncHerculesNowAsync();
            }
            else
            {
                _actionFeedback = $"Unload failed: {res.ErrorMessage}";
            }
        }

        private async System.Threading.Tasks.Task SubmitCardDeckAsync(HerculesDeviceInfo reader, CardDeckFileInfo deck)
        {
            RoomDeviceManager.Instance?.CardUnit?.PlayCardFeedSound();
            var res = await RoomDeviceManager.Instance.CardService.SubmitDeckAsync(
                RoomDeviceManager.Instance.Client, reader, deck.FullPath, _cardForceEbcdic);
            _actionFeedback = res.Success
                ? $"Submitted {deck.FileName} to reader {reader.CuuAddress}: {res.Output}"
                : $"Submit failed: {res.ErrorMessage}";
        }
    }
}
