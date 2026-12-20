using System;
using System.Diagnostics;
using System.Threading.Tasks;
using ComputerRoom.Core;
using j3270;
using UnityEngine;

namespace ComputerRoom.Devices
{
    public class Terminal3279Unit : BaseDeviceUnit
    {
        [Header("3279 CRT Screen")]
        public string TerminalGroup = "TSO / VTAM";
        public string LuName = "";
        public bool IsMvsConsole = false;
        public Renderer ScreenRenderer;
        public float MirrorIntervalSeconds = 0.2f;

        // Built-in j3270 native session
        public J3270Session BuiltInSession { get; private set; }
        public bool IsBuiltInConnected => BuiltInSession != null && BuiltInSession.IsConnected;
        public Texture2D BuiltInScreenTexture => _crtRenderer != null ? _crtRenderer.Texture : null;

        // External LizTerm mirroring
        public bool IsMirroring { get; private set; }
        public bool HasLiveFrame { get; private set; }
        public Texture2D LiveScreenTexture => _capture != null ? _capture.CapturedTexture : null;

        private Process _trackedProcess;
        private WindowsWindowCapture _capture;
        private Crt3279TextureRenderer _crtRenderer;
        private Material _screenMaterialInstance;
        private Light _phosphorGlowLight;
        private float _captureTimer;
        private float _cursorBlinkTimer;
        private bool _cursorVisible = true;
        private int _lastRenderedVersion = -1;
        private bool _isConnecting;
        private bool _holdsMasterConsole;
        private float _lastDisconnectTime = -10f;

        public string ResolvedHerculesHost =>
            RoomDeviceManager.Instance != null && RoomDeviceManager.Instance.Config != null
                ? RoomDeviceManager.Instance.Config.GetHerculesHost()
                : "10.10.10.101";

        public int ResolvedHerculesPort
        {
            get
            {
                if (BoundDeviceInfo != null && BoundDeviceInfo.TerminalPort > 0)
                    return BoundDeviceInfo.TerminalPort;
                if (RoomDeviceManager.Instance?.LatestSnapshot != null && RoomDeviceManager.Instance.LatestSnapshot.Tn3270Port > 0)
                    return RoomDeviceManager.Instance.LatestSnapshot.Tn3270Port;
                if (RoomDeviceManager.Instance?.Config != null && RoomDeviceManager.Instance.Config.Tn3270Port > 0)
                    return RoomDeviceManager.Instance.Config.Tn3270Port;
                return 3270;
            }
        }

        private AudioSource _keyClickSource;

        public void PlayKeyClick()
        {
            if (RoomAudioMix.Muted || RoomAudioMix.MasterVolume <= 0.001f)
                return;
            if (_keyClickSource == null)
            {
                _keyClickSource = gameObject.AddComponent<AudioSource>();
                _keyClickSource.spatialBlend = 0.2f;
                _keyClickSource.playOnAwake = false;
                _keyClickSource.loop = false;
            }
            var clip = string.Equals(VisualStyle, "3472", StringComparison.OrdinalIgnoreCase)
                ? MainframeAudioSynth.ModelMKeyClick
                : MainframeAudioSynth.BeamSpringKeyClick;
            if (clip != null)
            {
                _keyClickSource.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
                _keyClickSource.PlayOneShot(clip, 0.28f * RoomAudioMix.MasterVolume);
            }
        }

        public string VisualStyle { get; private set; } = "3278"; // "3278", "3279", or "3472"
        public bool DockedOnS370Counter;

        public void ApplyVisualStyle(string style)
        {
            string norm = string.Equals(style, "3279", StringComparison.OrdinalIgnoreCase)
                ? "3279"
                : (string.Equals(style, "3472", StringComparison.OrdinalIgnoreCase) ? "3472" : "3278");

            bool visualMatches = false;
            if (VisualRoot != null && VisualRoot.childCount > 0)
            {
                bool has3279 = VisualRoot.Find("IBM3279_Authentic_v1") != null;
                bool has3472 = VisualRoot.Find("IBM3472_InfoWindow_v1") != null;
                bool hasDesk = VisualRoot.Find("DeskTop") != null;
                bool deskMatches = DockedOnS370Counter ? !hasDesk : hasDesk;
                visualMatches = deskMatches &&
                                ((norm == "3279" && has3279) ||
                                 (norm == "3472" && has3472) ||
                                 (norm == "3278" && !has3279 && !has3472));
            }

            VisualStyle = norm;
            if (visualMatches || VisualRoot == null)
                return;

            Material existingScreen = ScreenRenderer != null ? ScreenRenderer.sharedMaterial : null;
            Material existingKbd = null;
            Material existingDesk = null;
            if (VisualRoot != null)
            {
                var kbd = VisualRoot.Find("Keyboard3270_Detailed/KbdKeycapDeck")
                    ?? VisualRoot.Find("Keyboard3279_Detailed/KbdKeycapDeck")
                    ?? VisualRoot.Find("KeyboardModelM122/KbdKeycapDeck");
                if (kbd != null) existingKbd = kbd.GetComponent<Renderer>()?.sharedMaterial;
                var dsk = VisualRoot.Find("DeskTop");
                if (dsk != null) existingDesk = dsk.GetComponent<Renderer>()?.sharedMaterial;
            }

            var palette = DeviceMaterialPalette.CreateRuntimeFallback(existingScreen, existingKbd, existingDesk);
            if (norm == "3279")
                DeviceModelBuilder.Populate3279TerminalVisuals(this, VisualRoot, palette);
            else if (norm == "3472")
                DeviceModelBuilder.Populate3472InfoWindowVisuals(this, VisualRoot, palette);
            else
                DeviceModelBuilder.Populate3278TerminalVisuals(this, VisualRoot, palette);

            _appliedLiveTex = null;
            _crtMaterialConfigured = false;
            RebindVisualReferences();
            RefreshDymoLabel();
            if (IsBuiltInConnected && _crtRenderer != null && _crtRenderer.Texture != null)
                ApplyLiveTexture(_crtRenderer.Texture);
            else
                ApplyBlankUnconnectedScreen();
        }

        // Optional user-specified connection target override (for unconnected user terminals)
        public string CustomHost { get; private set; } = "";
        public int CustomPort { get; private set; } = 0;
        public string CustomLuName { get; private set; } = "";
        public bool HasCustomTarget => !IsMvsConsole && !string.IsNullOrWhiteSpace(CustomHost) && CustomPort > 0;

        public void SetCustomConnectionTarget(string host, int port, string luName)
        {
            if (IsMvsConsole)
                return;
            CustomHost = (host ?? "").Trim();
            CustomPort = port > 0 ? port : 3270;
            CustomLuName = (luName ?? "").Trim();
        }

        public void ClearCustomConnectionTarget()
        {
            CustomHost = "";
            CustomPort = 0;
            CustomLuName = "";
        }

        public void ApplySavedLastConnection(RoomConfig cfg)
        {
            if (IsMvsConsole || HasCustomTarget || cfg == null)
                return;

            string last = cfg.GetTerminalLastConnection(CuuAddress);
            if (!string.IsNullOrWhiteSpace(last) && TerminalConnectionSpec.TryParse(last, out var spec, out _))
                SetCustomConnectionTarget(spec.Host, spec.Port, spec.LuName);
        }

        public string ActiveTargetHost => HasCustomTarget ? CustomHost : ResolvedHerculesHost;
        public int ActiveTargetPort => HasCustomTarget ? CustomPort : ResolvedHerculesPort;
        public string ActiveTargetLu => HasCustomTarget
            ? CustomLuName
            : (!string.IsNullOrWhiteSpace(LuName)
                ? LuName.Trim()
                : (RoomDeviceManager.Instance != null && RoomDeviceManager.Instance.IsModernZMode
                    ? ""
                    : (BoundDeviceInfo != null ? (BoundDeviceInfo.TerminalGroup ?? "").Trim() : "")));

        public string FormatActiveConnectionSpec()
        {
            var spec = new TerminalConnectionSpec
            {
                Host = ActiveTargetHost,
                Port = ActiveTargetPort,
                LuName = ActiveTargetLu
            };
            return spec.FormatCanonical();
        }

        public override string StatusSummary
        {
            get
            {
                if (IsBuiltInConnected)
                {
                    string hostPort = BuiltInSession != null && !string.IsNullOrEmpty(BuiltInSession.ConnectedHost)
                        ? $"{BuiltInSession.ConnectedHost}:{BuiltInSession.ConnectedPort}"
                        : $"{ActiveTargetHost}:{ActiveTargetPort}";
                    string luPrefix = !string.IsNullOrWhiteSpace(ActiveTargetLu) ? $"{ActiveTargetLu}@" : "";
                    return $"j3270 LIVE • {luPrefix}{hostPort} • {CuuAddress} • Click to open terminal";
                }
                return BoundDeviceInfo != null
                    ? $"j3270 3279 Display • {BoundDeviceInfo.CuuAddress} (Unconnected) • Click to configure & connect"
                    : $"j3270 3279 Display (Unconnected) • Click to configure & connect";
            }
        }

        protected override Vector3 DymoLabelLocalPosition =>
            string.Equals(VisualStyle, "3472", StringComparison.OrdinalIgnoreCase)
                ? new Vector3(0.095f, 1.232f, 0.115f)
                : new Vector3(0.15f, 1.320f, 0.172f);
        protected override string DymoLabelText => IsMvsConsole
            ? $"{CuuAddress}  MVS CONS"
            : $"{CuuAddress}  3279";

        public void RebindVisualReferences()
        {
            _screenMaterialInstance = null;
            ScreenRenderer = null;
            EnsureScreenRenderer();
            EnsurePhosphorGlowLight();
            _lastRenderedVersion = -1;
            if (!IsBuiltInConnected && !IsMirroring)
                ApplyBlankUnconnectedScreen();
        }

        private void Awake()
        {
            if (IsMvsConsole)
            {
                LuName = "CONSOLE";
                TerminalGroup = "CONSOLE";
            }
            EnsureScreenRenderer();
            EnsurePhosphorGlowLight();
            ApplyBlankUnconnectedScreen();
        }

        private void EnsurePhosphorGlowLight()
        {
            var existing = transform.Find("CrtPhosphorGlow");
            if (existing != null)
            {
                _phosphorGlowLight = existing.GetComponent<Light>();
                return;
            }
            var glowGo = new GameObject("CrtPhosphorGlow");
            glowGo.transform.SetParent(transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 1.08f, 0.36f);
            var l = glowGo.AddComponent<Light>();
            l.type = LightType.Point;
            // IBM 3279 Color Display Stations cast a soft, balanced neutral-cool RGB CRT radiance (not monochrome green)
            l.color = new Color(0.78f, 0.86f, 0.94f);
            l.intensity = 0.03f;
            l.range = 1.25f;
            l.shadows = LightShadows.None;
            _phosphorGlowLight = l;
        }

        public override void BindHerculesDevice(HerculesDeviceInfo info)
        {
            if (IsMvsConsole)
            {
                bool isFallback3270Console = info != null &&
                    info.Category == HerculesDeviceCategory.Terminal3270;

                if (info != null && info.Category != HerculesDeviceCategory.Console && !isFallback3270Console)
                    return; // Only bind Console or fallback 3270 devices to the Master Console desk

                // Preserve Hercules-configured GROUP (e.g. CONSOLE or TERM), or empty LU for ungrouped consoles (e.g. 0061)
                if (info != null && !string.IsNullOrWhiteSpace(info.TerminalGroup))
                {
                    LuName = info.TerminalGroup.Trim();
                    TerminalGroup = LuName;
                }
                else if (isFallback3270Console)
                {
                    LuName = "";
                    TerminalGroup = "MCS";
                }
                else if (info != null && info.TerminalPort > 0 &&
                         RoomDeviceManager.Instance?.LatestSnapshot != null &&
                         info.TerminalPort != RoomDeviceManager.Instance.LatestSnapshot.Tn3270Port)
                {
                    LuName = "";
                    TerminalGroup = $"PORT:{info.TerminalPort}";
                }
                else
                {
                    LuName = "CONSOLE";
                    TerminalGroup = "CONSOLE";
                }
            }
            base.BindHerculesDevice(info);
        }

        private void EnsureScreenRenderer()
        {
            if (ScreenRenderer == null && VisualRoot != null)
            {
                var t = VisualRoot.Find("CrtScreen");
                if (t != null)
                    ScreenRenderer = t.GetComponent<Renderer>();
            }

            if (ScreenRenderer != null && _screenMaterialInstance == null)
            {
                _screenMaterialInstance = ScreenRenderer.material;
            }
        }

        public async Task<string> ConnectBuiltInJ3270Async()
        {
            if (_isConnecting || IsDisconnecting)
                return IsDisconnecting
                    ? "Disconnect in progress, please wait..."
                    : "Connection already in progress...";

            _isConnecting = true;
            try
            {
                SetMirroring(false);
                EnsureScreenRenderer();

                if (_crtRenderer == null)
                    _crtRenderer = new Crt3279TextureRenderer();

                var mgr = RoomDeviceManager.Instance;
                var activeOsAtConnect = MainframeOsProfiles.Parse(mgr?.Config?.MainframeOs).Os;
                bool isZosAtConnect = activeOsAtConnect == MainframeOsType.Zos || (mgr != null && mgr.IsModernZMode);

                int initRows = 24, initCols = 80;
                if (mgr?.Config != null &&
                    mgr.Config.TryGetSavedTerminalModel(CuuAddress, out int savedR, out int savedC))
                {
                    initRows = savedR;
                    initCols = savedC;
                }
                if (IsMvsConsole && isZosAtConnect)
                {
                    // z/Arch Master Console must be Model 4 (43x80) or Model 5 (27x132)
                    bool isModel4Or5 = (initRows == 43 && initCols == 80) || (initRows == 27 && initCols == 132);
                    if (!isModel4Or5)
                    {
                        initRows = 43;
                        initCols = 80;
                    }
                }

                if (BuiltInSession == null)
                {
                    BuiltInSession = new J3270Session(initRows, initCols);
                }
                else if (!BuiltInSession.IsConnected)
                {
                    // Always re-apply saved/resolved terminal model before reconnecting (fixes 3D focus falling back to Model 2)
                    BuiltInSession.SetTerminalModel(initRows, initCols);
                }

                // If already connected or just disconnected, wait so Hercules releases 0010 (LU=CONSOLE) cleanly
                if (BuiltInSession.IsConnected)
                {
                    BuiltInSession.Disconnect();
                    _lastDisconnectTime = Time.unscaledTime;
                }

                float sinceDisconnect = Time.unscaledTime - _lastDisconnectTime;
                if (IsMvsConsole && sinceDisconnect < 0.6f)
                {
                    int waitMs = Mathf.CeilToInt((0.6f - sinceDisconnect) * 1000f);
                    if (waitMs > 0)
                        await Task.Delay(waitMs);
                }

                string host = HasCustomTarget ? CustomHost : ResolvedHerculesHost;
                int port = HasCustomTarget ? CustomPort : ResolvedHerculesPort;
                string targetCuu = string.IsNullOrWhiteSpace(CuuAddress) ? "0010" : CuuAddress.ToUpperInvariant().PadLeft(4, '0');

                // Strict pre-check: if target console is already open by another client, refuse to connect
                // so this workstation can NEVER be assigned to a different Hercules device.
                bool anotherZosConsoleAlreadyOpen = false;
                if (IsMvsConsole && RoomDeviceManager.Instance?.Client != null && !RoomDeviceManager.Instance.Client.IsSimulated)
                {
                    if (await IsHerculesDeviceOpenNowAsync(targetCuu))
                    {
                        RestoreOriginalScreen();
                        return $"Device {targetCuu} is already in use by another client — refusing to connect to any other device.";
                    }
                    if (isZosAtConnect)
                        anotherZosConsoleAlreadyOpen = await IsAnyOther3270ConsoleOpenNowAsync(targetCuu);
                }

                // Use Hercules-configured LU (e.g. CONSOLE) unless 0010 has its own dedicated port with no GROUP=
                bool hasDedicatedConsolePort =
                    IsMvsConsole &&
                    BoundDeviceInfo != null &&
                    string.IsNullOrWhiteSpace(BoundDeviceInfo.TerminalGroup) &&
                    BoundDeviceInfo.TerminalPort > 0 &&
                    RoomDeviceManager.Instance?.LatestSnapshot != null &&
                    BoundDeviceInfo.TerminalPort != RoomDeviceManager.Instance.LatestSnapshot.Tn3270Port;

                bool isS370Canonical0010 = IsMvsConsole &&
                    string.Equals(CuuAddress, "0010", StringComparison.OrdinalIgnoreCase) &&
                    (RoomDeviceManager.Instance == null || !RoomDeviceManager.Instance.IsModernZMode);

                bool isUngroupedConsole = IsMvsConsole &&
                    !isS370Canonical0010 &&
                    BoundDeviceInfo != null &&
                    string.IsNullOrWhiteSpace(BoundDeviceInfo.TerminalGroup);

                string luName = IsMvsConsole
                    ? ((hasDedicatedConsolePort || isUngroupedConsole) ? "" : (string.IsNullOrWhiteSpace(LuName) ? "CONSOLE" : LuName.Trim()))
                    : (HasCustomTarget
                        ? CustomLuName
                        : (!string.IsNullOrWhiteSpace(LuName)
                            ? LuName.Trim()
                            : (RoomDeviceManager.Instance != null && RoomDeviceManager.Instance.IsModernZMode
                                ? ""
                                : (BoundDeviceInfo != null ? BoundDeviceInfo.TerminalGroup : ""))));

                bool ok = await BuiltInSession.ConnectAsync(host, port, luName);
                _lastRenderedVersion = -1;
                if (ok)
                {
                    _crtRenderer.Render(BuiltInSession, true);
                    ApplyLiveTexture(_crtRenderer.Texture);

                    if (IsMvsConsole && RoomDeviceManager.Instance?.Client != null && !RoomDeviceManager.Instance.Client.IsSimulated)
                    {
                        var activeOs = MainframeOsProfiles.Parse(RoomDeviceManager.Instance?.Config?.MainframeOs).Os;
                        bool isMvsFamily = activeOs == MainframeOsType.Mvs38j || activeOs == MainframeOsType.Zos;
                        bool isZos = activeOs == MainframeOsType.Zos ||
                                     (RoomDeviceManager.Instance != null && RoomDeviceManager.Instance.IsModernZMode);

                        // 1. Wait for Telnet negotiation & first 3270 record
                        int waitedMs = 0;
                        while (BuiltInSession.IsConnected && !BuiltInSession.HasReceivedFirst3270Record && waitedMs < 4000)
                        {
                            await Task.Delay(100);
                            waitedMs += 100;
                        }

                        if (isMvsFamily)
                        {
                            // 2. Post-check: verify via Hercules' silent device list that the console CUU actually became open.
                            bool confirmedOpen = await VerifyHerculesDeviceOpenAsync(targetCuu, 3000);
                            if (!confirmedOpen)
                            {
                                BuiltInSession.Disconnect();
                                RestoreOriginalScreen();
                                return $"ERROR: Hercules did not attach device {targetCuu} — disconnected to prevent using another device.";
                            }

                            // 3. Vary the console to Master Console:
                            //    - S/370 (MVS 3.8j): unchanged /v cuu,console + /v cuu,mstcons + Enter + /d t.
                            //    - z/Arch (z/OS): the first 3270 terminal connected on the port is automatically
                            //      assigned as Master Console. If another console was ALREADY connected, this is
                            //      the SECOND terminal — vary it to Master Console, then send CLEAR to wipe any
                            //      Hercules banners.
                            if (!isZos)
                            {
                                string shortCuu = targetCuu.Length == 4 && targetCuu.StartsWith("0") ? targetCuu.Substring(1) : targetCuu;
                                await RoomDeviceManager.Instance.Client.SendCommandAsync($"/v {shortCuu},console");
                                await Task.Delay(350);
                                await RoomDeviceManager.Instance.Client.SendCommandAsync($"/v {shortCuu},mstcons");
                                _holdsMasterConsole = true;
                                await Task.Delay(400);
                                BuiltInSession?.SendEnter();
                                await Task.Delay(400);
                                await RoomDeviceManager.Instance.Client.SendCommandAsync("/d t");
                            }
                            else
                            {
                                if (anotherZosConsoleAlreadyOpen)
                                    await VaryZosMasterConsoleAsync(targetCuu);
                                _holdsMasterConsole = true;
                                await Task.Delay(450);
                                BuiltInSession?.SendClear();
                            }
                        }
                    }

                    return $"j3270 connected to {host}:{port}" + (string.IsNullOrEmpty(luName) ? "" : $" (LU: {luName})");
                }

                return BuiltInSession.StatusMessage;
            }
            finally
            {
                _isConnecting = false;
            }
        }

        public bool HoldsMasterConsole => _holdsMasterConsole;
        public bool IsDisconnecting { get; private set; }

        public void DisconnectBuiltInJ3270()
        {
            var session = BuiltInSession;
            bool needTransfer = ShouldTransferMasterConsoleTo0009(session);
            if (session != null && session.IsConnected)
                _lastDisconnectTime = Time.unscaledTime;

            if (needTransfer)
            {
                _holdsMasterConsole = false;
                IsDisconnecting = true;
                // Detach from UI immediately and hand off 0009 asynchronously (no main-thread Thread.Sleep hitch!)
                BuiltInSession = null;
                _ = TransferMasterConsoleAndDisconnectAsync(session);
            }
            else
            {
                session?.Disconnect();
            }

            RestoreOriginalScreen();
        }

        private bool ShouldTransferMasterConsoleTo0009(J3270Session session)
        {
            if (!IsMvsConsole || !_holdsMasterConsole || session == null || !session.IsConnected)
                return false;
            // z/OS (Modern Z) has no 0009 console and rejects the obsolete MVS 3.8j "mstcons" keyword
            if (RoomDeviceManager.Instance != null && RoomDeviceManager.Instance.IsModernZMode)
                return false;
            return true;
        }

        private static void SendTransferMasterConsoleTo0009(J3270Session session)
        {
            try
            {
                // Since 0010 currently holds MSTCONS, issue "v 009,mstcons" directly from 0010
                // before closing the socket so 0009 regains MASTER authority (for TK5 shutdown / QUIESCE).
                session.Screen.ResetKeyboardLock();
                session.Screen.Home();
                session.Screen.EraseEof();
                const string cmd = "v 009,mstcons";
                for (int i = 0; i < cmd.Length; i++)
                    session.Screen.TypeAsciiChar(cmd[i]);
                session.SendEnter();
            }
            catch { }
        }

        private async Task TransferMasterConsoleAndDisconnectAsync(J3270Session session)
        {
            try
            {
                SendTransferMasterConsoleTo0009(session);
                await Task.Delay(150);
                try { session.Disconnect(); } catch { }
                try { session.Dispose(); } catch { }
            }
            finally
            {
                IsDisconnecting = false;
            }
        }

        /// <summary>
        /// Synchronous clean disconnect for application exit: hands master console back to 0009 (S/370 only),
        /// allows the command bytes to flush, and closes the TCP socket with a clean FIN before process exit.
        /// </summary>
        public void DisconnectBuiltInJ3270Immediate()
        {
            var session = BuiltInSession;
            BuiltInSession = null;
            if (session == null)
                return;

            if (ShouldTransferMasterConsoleTo0009(session))
            {
                _holdsMasterConsole = false;
                SendTransferMasterConsoleTo0009(session);
                try { System.Threading.Thread.Sleep(100); } catch { }
            }
            try { session.Disconnect(); } catch { }
            try { session.Dispose(); } catch { }
        }

        private void TransferMasterConsoleBackTo0009Immediate()
        {
            DisconnectBuiltInJ3270Immediate();
        }

        private static async Task<bool> IsHerculesDeviceOpenNowAsync(string targetCuu)
        {
            var client = RoomDeviceManager.Instance?.Client;
            if (client == null || client.IsSimulated)
                return false;

            var telemetry = await client.GetSilentTelemetryAsync();
            if (!telemetry.Success)
                return false;

            foreach (var d in telemetry.Devices)
            {
                if (d.CuuAddress == targetCuu && d.IsOpen)
                    return true;
            }
            return false;
        }

        private static async Task<bool> IsAnyOther3270ConsoleOpenNowAsync(string targetCuu)
        {
            var client = RoomDeviceManager.Instance?.Client;
            if (client == null || client.IsSimulated)
                return false;

            var telemetry = await client.GetSilentTelemetryAsync();
            if (!telemetry.Success)
                return false;

            foreach (var d in telemetry.Devices)
            {
                if (!d.IsOpen || string.Equals(d.CuuAddress, targetCuu, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (string.IsNullOrEmpty(d.DeviceType))
                    continue;
                if (d.DeviceType.StartsWith("327", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Varies a z/Arch (z/OS) second 3270 terminal to Master Console.
        /// Queries `D C,U=cuu` first to resolve its CONSOLxx console name (`CN(name)`),
        /// issuing `V CN(name),ONLINE` + `V CN(name),AUTH=MASTER` + `V name,MSTCONS`,
        /// or falls back to `V cuu,CONSOLE` + `V cuu,MSTCONS`.
        /// </summary>
        public async Task VaryZosMasterConsoleAsync(string targetCuu)
        {
            var client = RoomDeviceManager.Instance?.Client;
            if (client == null || client.IsSimulated)
                return;

            string cuu4 = string.IsNullOrWhiteSpace(targetCuu) ? "0701" : targetCuu.Trim().ToUpperInvariant().PadLeft(4, '0');
            string shortCuu = cuu4.Length == 4 && cuu4.StartsWith("0") ? cuu4.Substring(1) : cuu4;

            string consName = null;
            try
            {
                await client.SendCommandAsync($"/d c,u={cuu4}");
                await Task.Delay(450);
                string log = await client.GetSyslogAsync(40);
                consName = ParseZosConsoleNameForCuu(log, cuu4);
            }
            catch { }

            if (!string.IsNullOrEmpty(consName))
            {
                await client.SendCommandAsync($"/v cn({consName}),online");
                await Task.Delay(350);
                await client.SendCommandAsync($"/v cn({consName}),auth=master");
                await Task.Delay(350);
                await client.SendCommandAsync($"/v {consName},mstcons");
            }
            else
            {
                await client.SendCommandAsync($"/v {shortCuu},console");
                await Task.Delay(350);
                await client.SendCommandAsync($"/v {shortCuu},mstcons");
            }
        }

        private static string ParseZosConsoleNameForCuu(string syslog, string cuu4)
        {
            if (string.IsNullOrEmpty(syslog) || string.IsNullOrEmpty(cuu4))
                return null;

            var lines = syslog.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = lines.Length - 1; i >= 1; i--)
            {
                string line = lines[i].Trim();
                if (line.StartsWith(cuu4, StringComparison.OrdinalIgnoreCase) &&
                    (line.Length == cuu4.Length || char.IsWhiteSpace(line[cuu4.Length])))
                {
                    string prev = lines[i - 1].Trim();
                    int sp = prev.IndexOf(' ');
                    string token = sp > 0 ? prev.Substring(0, sp) : prev;
                    if (!string.IsNullOrEmpty(token) &&
                        token.Length >= 2 && token.Length <= 8 &&
                        !token.Equals("CONSOLE", StringComparison.OrdinalIgnoreCase) &&
                        !token.StartsWith("IEE", StringComparison.OrdinalIgnoreCase) &&
                        !token.StartsWith("HHC", StringComparison.OrdinalIgnoreCase))
                    {
                        return token;
                    }
                }
            }
            return null;
        }

        private static async Task<bool> VerifyHerculesDeviceOpenAsync(string targetCuu, int maxWaitMs)
        {
            int elapsed = 0;
            while (elapsed <= maxWaitMs)
            {
                if (await IsHerculesDeviceOpenNowAsync(targetCuu))
                    return true;
                await Task.Delay(250);
                elapsed += 250;
            }
            return false;
        }

        public string LaunchOrFocusTerminal(RoomConfig config, bool forceNewInstance = false)
        {
            if (config == null)
                return "Configuration not loaded.";

            if (!forceNewInstance)
            {
                var existing = ExternalTerminalLauncher.FindRunningWindowHandle(config.ExternalTerminalPath, _trackedProcess);
                if (existing != IntPtr.Zero)
                {
                    ExternalTerminalLauncher.FocusWindow(existing);
                    return "Focused external terminal window.";
                }
            }

            // Use Hercules-discovered port for this terminal
            var launchCfg = new RoomConfig
            {
                HerculesBaseUrl = config.HerculesBaseUrl,
                ExternalTerminalPath = config.ExternalTerminalPath,
                ExternalTerminalArgs = config.ExternalTerminalArgs,
                Tn3270Port = ResolvedHerculesPort
            };

            var res = ExternalTerminalLauncher.Launch(launchCfg, CuuAddress);
            if (res.Success)
                _trackedProcess = res.Process;
            return res.Message;
        }

        public void SetMirroring(bool enabled)
        {
            if (IsMirroring == enabled)
                return;

            if (enabled && IsBuiltInConnected)
                DisconnectBuiltInJ3270();

            IsMirroring = enabled;
            HasLiveFrame = false;
            _captureTimer = 0f;

            if (enabled)
            {
                EnsureScreenRenderer();
                if (_capture == null)
                    _capture = new WindowsWindowCapture();
            }
            else if (!IsBuiltInConnected)
            {
                RestoreOriginalScreen();
            }
        }

        private static int _sNextBlinkPhaseIndex;
        private bool _blinkPhaseInitialized;

        private bool ShouldBlinkCursorNow()
        {
            // When interacting with a terminal panel or 3D CRT focus, only blink terminals near the camera
            // (or any terminal when zoomed into the 2D panel) so distant idle terminals stay zero-cost.
            var cam = Camera.main;
            if (cam == null)
                return ComputerRoomUiState.IsPanelOpen || ComputerRoomUiState.Is3DTerminalFocused;

            float sqrDist = (cam.transform.position - transform.position).sqrMagnitude;
            if (ComputerRoomUiState.Is3DTerminalFocused)
                return sqrDist <= 6.25f; // within 2.5m of focused 3D CRT

            if (ComputerRoomUiState.IsPanelOpen)
                return sqrDist <= 25f; // within 5m when 2D terminal window is open

            // While roaming freely, only blink the cursor if the screen is actually visible and close up
            if (sqrDist > 12.25f) // > 3.5m away
                return false;
            return ScreenRenderer == null || ScreenRenderer.isVisible;
        }

        private void Update()
        {
            // 1. Built-in j3270 native session rendering
            if (IsBuiltInConnected && _crtRenderer != null)
            {
                if (!_blinkPhaseInitialized)
                {
                    _blinkPhaseInitialized = true;
                    // Stagger blink phase across terminals so multiple CRTs never redraw on the same frame
                    int phaseIdx = System.Threading.Interlocked.Increment(ref _sNextBlinkPhaseIndex);
                    _cursorBlinkTimer = (phaseIdx % 10) * 0.05f;
                }

                bool screenChanged = BuiltInSession.Screen.Version != _lastRenderedVersion;
                bool blinkFlipped = false;

                if (ShouldBlinkCursorNow())
                {
                    _cursorBlinkTimer += Time.unscaledDeltaTime;
                    if (_cursorBlinkTimer >= 0.5f)
                    {
                        _cursorBlinkTimer -= 0.5f;
                        if (_cursorBlinkTimer >= 0.5f) _cursorBlinkTimer = 0f;
                        _cursorVisible = !_cursorVisible;
                        blinkFlipped = true;
                    }
                }
                else if (!_cursorVisible)
                {
                    // Rest with cursor steady-on when out of view so it looks crisp from across the room
                    _cursorVisible = true;
                }

                if (screenChanged)
                {
                    _lastRenderedVersion = BuiltInSession.Screen.Version;
                    _crtRenderer.Render(BuiltInSession, _cursorVisible, updateMipmaps: true);
                    ApplyLiveTexture(_crtRenderer.Texture);
                }
                else if (blinkFlipped)
                {
                    if (!_crtRenderer.TryFastCursorBlink(_cursorVisible))
                    {
                        _crtRenderer.Render(BuiltInSession, _cursorVisible, updateMipmaps: false);
                        ApplyLiveTexture(_crtRenderer.Texture);
                    }
                }
                return;
            }

            // 2. External LizTerm window mirroring
            if (!IsMirroring || _capture == null)
                return;

            _captureTimer += Time.unscaledDeltaTime;
            if (_captureTimer < MirrorIntervalSeconds)
                return;
            _captureTimer = 0f;

            var cfg = RoomDeviceManager.Instance != null ? RoomDeviceManager.Instance.Config : null;
            var path = cfg != null ? cfg.ExternalTerminalPath : @"C:\Program Files\LizTerm\LizTerm.App.exe";
            var hWnd = ExternalTerminalLauncher.FindRunningWindowHandle(path, _trackedProcess);

            if (hWnd == IntPtr.Zero)
            {
                if (HasLiveFrame)
                {
                    HasLiveFrame = false;
                    RestoreOriginalScreen();
                }
                return;
            }

            if (_capture.Capture(hWnd) && _capture.CapturedTexture != null)
            {
                HasLiveFrame = true;
                ApplyLiveTexture(_capture.CapturedTexture);
            }
        }

        private Texture2D _appliedLiveTex;
        private int _appliedTexW;
        private int _appliedTexH;
        private bool _crtMaterialConfigured;
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SpecularHighlightsId = Shader.PropertyToID("_SpecularHighlights");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void ConfigureAntiGlareCrtMaterialOnce()
        {
            if (_crtMaterialConfigured || _screenMaterialInstance == null)
                return;
            _crtMaterialConfigured = true;

            // Anti-glare matte CRT surface so overhead fluorescent troffers never wash out the display
            if (_screenMaterialInstance.HasProperty(SmoothnessId))
                _screenMaterialInstance.SetFloat(SmoothnessId, 0.05f);
            if (_screenMaterialInstance.HasProperty(MetallicId))
                _screenMaterialInstance.SetFloat(MetallicId, 0f);
            if (_screenMaterialInstance.HasProperty(SpecularHighlightsId))
                _screenMaterialInstance.SetFloat(SpecularHighlightsId, 0f);
            _screenMaterialInstance.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            _screenMaterialInstance.EnableKeyword("_EMISSION");
        }

        private void ApplyLiveTexture(Texture2D tex)
        {
            EnsureScreenRenderer();
            if (_screenMaterialInstance == null)
                return;

            ConfigureAntiGlareCrtMaterialOnce();

            if (ReferenceEquals(_appliedLiveTex, tex) && tex != null &&
                _appliedTexW == tex.width && _appliedTexH == tex.height)
                return;
            _appliedLiveTex = tex;
            _appliedTexW = tex != null ? tex.width : 0;
            _appliedTexH = tex != null ? tex.height : 0;

            if (_screenMaterialInstance.HasProperty(BaseMapId))
                _screenMaterialInstance.SetTexture(BaseMapId, tex);
            if (_screenMaterialInstance.HasProperty(EmissionMapId))
            {
                _screenMaterialInstance.SetTexture(EmissionMapId, tex);
                _screenMaterialInstance.SetColor(EmissionColorId, Color.white * 0.95f);
            }
            if (_phosphorGlowLight != null)
                _phosphorGlowLight.intensity = 0.22f;
        }

        private void ApplyBlankUnconnectedScreen()
        {
            EnsureScreenRenderer();
            if (_screenMaterialInstance == null)
                return;

            ConfigureAntiGlareCrtMaterialOnce();
            _appliedLiveTex = null;

            var blankTex = ProceduralDeviceArt.GetBlank3279ScreenTexture();

            if (_screenMaterialInstance.HasProperty(BaseMapId))
                _screenMaterialInstance.SetTexture(BaseMapId, blankTex);
            if (_screenMaterialInstance.HasProperty(EmissionMapId))
            {
                _screenMaterialInstance.SetTexture(EmissionMapId, blankTex);
                _screenMaterialInstance.SetColor(EmissionColorId, Color.white * 0.25f);
            }
            if (_phosphorGlowLight != null)
                _phosphorGlowLight.intensity = 0.03f;
        }

        private void RestoreOriginalScreen()
        {
            ApplyBlankUnconnectedScreen();
        }

        private void OnApplicationQuit()
        {
            TransferMasterConsoleBackTo0009Immediate();
        }

        private void OnDestroy()
        {
            TransferMasterConsoleBackTo0009Immediate();
            BuiltInSession?.Dispose();
            BuiltInSession = null;
            _crtRenderer?.Dispose();
            _crtRenderer = null;
            _capture?.Dispose();
            _capture = null;
        }
    }
}
