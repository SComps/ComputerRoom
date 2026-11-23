using System;
using System.Diagnostics;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    public class Terminal3279Unit : BaseDeviceUnit
    {
        [Header("3279 CRT Screen")]
        public string TerminalGroup = "TSO / VTAM";
        public Renderer ScreenRenderer;
        public float MirrorIntervalSeconds = 0.2f;

        public bool IsMirroring { get; private set; }
        public bool HasLiveFrame { get; private set; }
        public Texture2D LiveScreenTexture => _capture != null ? _capture.CapturedTexture : null;

        private Process _trackedProcess;
        private WindowsWindowCapture _capture;
        private Texture _originalBaseMap;
        private Texture _originalEmissionMap;
        private Material _screenMaterialInstance;
        private float _captureTimer;

        public override string StatusSummary
        {
            get
            {
                var mirrorTag = IsMirroring ? (HasLiveFrame ? " • Live LizTerm Mirrored" : " • Waiting for LizTerm window...") : "";
                return BoundDeviceInfo != null
                    ? $"3279 Color Display • {BoundDeviceInfo.CuuAddress} ({BoundDeviceInfo.DeviceType}){mirrorTag}"
                    : $"IBM 3279 Color Display Terminal ({TerminalGroup}){mirrorTag}";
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
                    if (config.AutoMirrorTerminalToCrt)
                        SetMirroring(true);
                    return "Focused running LizTerm window.";
                }
            }

            var res = ExternalTerminalLauncher.Launch(config, CuuAddress);
            if (res.Success)
            {
                _trackedProcess = res.Process;
                if (config.AutoMirrorTerminalToCrt)
                    SetMirroring(true);
            }
            return res.Message;
        }

        public void SetMirroring(bool enabled)
        {
            if (IsMirroring == enabled)
                return;

            IsMirroring = enabled;
            HasLiveFrame = false;
            _captureTimer = 0f;

            if (enabled)
            {
                EnsureScreenRenderer();
                if (_capture == null)
                    _capture = new WindowsWindowCapture();
            }
            else
            {
                RestoreOriginalScreen();
            }
        }

        private void Update()
        {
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
            _capture?.Dispose();
            _capture = null;
        }
    }
}
