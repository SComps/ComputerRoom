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
        private Texture _originalBaseMap;
        private Texture _originalEmissionMap;
        private Material _screenMaterialInstance;
        private float _captureTimer;
        private float _cursorBlinkTimer;
        private bool _cursorVisible = true;
        private int _lastRenderedVersion = -1;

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

        public override string StatusSummary
        {
            get
            {
                if (IsBuiltInConnected)
                    return $"j3270 LIVE • {ResolvedHerculesHost}:{ResolvedHerculesPort} • {CuuAddress}";
                var mirrorTag = IsMirroring ? (HasLiveFrame ? " • Live LizTerm Mirrored" : " • Waiting for LizTerm...") : "";
                return BoundDeviceInfo != null
                    ? $"3279 Color Display • {BoundDeviceInfo.CuuAddress} ({ResolvedHerculesHost}:{ResolvedHerculesPort}){mirrorTag}"
                    : $"IBM 3279 Color Display Terminal ({ResolvedHerculesHost}:{ResolvedHerculesPort}){mirrorTag}";
            }
        }

        private void Awake()
        {
            EnsureScreenRenderer();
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
                if (_screenMaterialInstance != null)
                {
                    if (_screenMaterialInstance.HasProperty("_BaseMap"))
                        _originalBaseMap = _screenMaterialInstance.GetTexture("_BaseMap");
                    if (_screenMaterialInstance.HasProperty("_EmissionMap"))
                        _originalEmissionMap = _screenMaterialInstance.GetTexture("_EmissionMap");
                }
            }
        }

        public async Task<string> ConnectBuiltInJ3270Async()
        {
            SetMirroring(false);
            EnsureScreenRenderer();

            if (_crtRenderer == null)
                _crtRenderer = new Crt3279TextureRenderer();
            if (BuiltInSession == null)
                BuiltInSession = new J3270Session(24, 80);

            string host = ResolvedHerculesHost;
            int port = ResolvedHerculesPort;
            string luName = BoundDeviceInfo != null ? BoundDeviceInfo.TerminalGroup : "";

            bool ok = await BuiltInSession.ConnectAsync(host, port, luName);
            _lastRenderedVersion = -1;
            if (ok)
            {
                _crtRenderer.Render(BuiltInSession, true);
                ApplyLiveTexture(_crtRenderer.Texture);
                return $"j3270 connected to {host}:{port}" + (string.IsNullOrEmpty(luName) ? "" : $" (LU: {luName})");
            }

            return BuiltInSession.StatusMessage;
        }

        public void DisconnectBuiltInJ3270()
        {
            BuiltInSession?.Disconnect();
            RestoreOriginalScreen();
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
                    if (config.AutoMirrorTerminalToCrt && !IsBuiltInConnected)
                        SetMirroring(true);
                    return "Focused running LizTerm window.";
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
            {
                _trackedProcess = res.Process;
                if (config.AutoMirrorTerminalToCrt && !IsBuiltInConnected)
                    SetMirroring(true);
            }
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

        private void Update()
        {
            // 1. Built-in j3270 native session rendering
            if (IsBuiltInConnected && _crtRenderer != null)
            {
                _cursorBlinkTimer += Time.unscaledDeltaTime;
                bool blinkFlipped = false;
                if (_cursorBlinkTimer >= 0.5f)
                {
                    _cursorBlinkTimer = 0f;
                    _cursorVisible = !_cursorVisible;
                    blinkFlipped = true;
                }

                if (BuiltInSession.Screen.Version != _lastRenderedVersion || blinkFlipped)
                {
                    _lastRenderedVersion = BuiltInSession.Screen.Version;
                    _crtRenderer.Render(BuiltInSession, _cursorVisible);
                    ApplyLiveTexture(_crtRenderer.Texture);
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

        private void ApplyLiveTexture(Texture2D tex)
        {
            EnsureScreenRenderer();
            if (_screenMaterialInstance == null)
                return;

            if (_screenMaterialInstance.HasProperty("_BaseMap"))
                _screenMaterialInstance.SetTexture("_BaseMap", tex);
            if (_screenMaterialInstance.HasProperty("_EmissionMap"))
            {
                _screenMaterialInstance.EnableKeyword("_EMISSION");
                _screenMaterialInstance.SetTexture("_EmissionMap", tex);
                _screenMaterialInstance.SetColor("_EmissionColor", Color.white * 0.9f);
            }
        }

        private void RestoreOriginalScreen()
        {
            if (_screenMaterialInstance == null)
                return;

            if (_screenMaterialInstance.HasProperty("_BaseMap"))
                _screenMaterialInstance.SetTexture("_BaseMap", _originalBaseMap);
            if (_screenMaterialInstance.HasProperty("_EmissionMap"))
                _screenMaterialInstance.SetTexture("_EmissionMap", _originalEmissionMap);
        }

        private void OnDestroy()
        {
            BuiltInSession?.Dispose();
            BuiltInSession = null;
            _crtRenderer?.Dispose();
            _crtRenderer = null;
            _capture?.Dispose();
            _capture = null;
        }
    }
}
