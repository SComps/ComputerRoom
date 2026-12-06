using System.Collections.Generic;
using System.Threading.Tasks;
using ComputerRoom.Core;
using j3270;
using UnityEngine;

namespace ComputerRoom.Devices
{
    public class OperatorConsoleUnit : BaseDeviceUnit
    {
        [Header("Hercules 0009 Console CRT")]
        public Renderer ScreenRenderer;
        public float PollIntervalSeconds = 3.0f;

        public List<Core.HerculesDeviceInfo> BoundConsoles = new List<Core.HerculesDeviceInfo>();

        private Crt3279TextureRenderer _crtRenderer;
        private Material _screenMaterialInstance;
        private AudioSource _keyClickSource;
        private float _pollTimer = 2.5f;
        private bool _isPolling;
        private bool _isModern3472;

        // Direct-on-CRT interactive command state (herc ====> ...) — shared by 3D focus (Y) and 2D terminal window (A)
        public bool IsInteractiveFocused { get; set; }
        public Texture2D ScreenTexture
        {
            get
            {
                if (_crtRenderer == null)
                    RenderSyslogToCrt(_cachedSyslog);
                return _crtRenderer != null ? _crtRenderer.Texture : null;
            }
        }
        private string _cachedSyslog = "";
        private string _commandInput = "";
        private readonly List<string> _cmdHistory = new List<string>();
        private int _historyIndex = -1;
        private bool _cursorBlinkOn = true;
        private float _cursorBlinkTimer;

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
            var clip = _isModern3472 ? MainframeAudioSynth.ModelMKeyClick : MainframeAudioSynth.BeamSpringKeyClick;
            if (clip != null)
            {
                _keyClickSource.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
                _keyClickSource.PlayOneShot(clip, 0.28f * RoomAudioMix.MasterVolume);
            }
        }

        public void TypeChar(char ch)
        {
            if (_commandInput.Length >= 66)
                return;
            _commandInput += ch;
            _cursorBlinkOn = true;
            _cursorBlinkTimer = 0f;
            PlayKeyClick();
            RenderSyslogToCrt(_cachedSyslog);
        }

        public void Backspace()
        {
            if (_commandInput.Length == 0)
                return;
            _commandInput = _commandInput.Substring(0, _commandInput.Length - 1);
            _cursorBlinkOn = true;
            _cursorBlinkTimer = 0f;
            PlayKeyClick();
            RenderSyslogToCrt(_cachedSyslog);
        }

        public void ClearInput()
        {
            if (_commandInput.Length == 0)
                return;
            _commandInput = "";
            _historyIndex = -1;
            PlayKeyClick();
            RenderSyslogToCrt(_cachedSyslog);
        }

        public void HistoryUp()
        {
            if (_cmdHistory.Count == 0)
                return;
            if (_historyIndex < 0)
                _historyIndex = _cmdHistory.Count - 1;
            else if (_historyIndex > 0)
                _historyIndex--;
            _commandInput = _cmdHistory[_historyIndex];
            _cursorBlinkOn = true;
            _cursorBlinkTimer = 0f;
            RenderSyslogToCrt(_cachedSyslog);
        }

        public void HistoryDown()
        {
            if (_cmdHistory.Count == 0 || _historyIndex < 0)
                return;
            if (_historyIndex < _cmdHistory.Count - 1)
            {
                _historyIndex++;
                _commandInput = _cmdHistory[_historyIndex];
            }
            else
            {
                _historyIndex = -1;
                _commandInput = "";
            }
            _cursorBlinkOn = true;
            _cursorBlinkTimer = 0f;
            RenderSyslogToCrt(_cachedSyslog);
        }

        public async Task SubmitCommandAsync()
        {
            PlayKeyClick();
            string cmd = (_commandInput ?? "").Trim();
            _commandInput = "";
            _historyIndex = -1;
            RenderSyslogToCrt(_cachedSyslog);

            if (string.IsNullOrEmpty(cmd) || RoomDeviceManager.Instance?.Client == null)
                return;

            if (_cmdHistory.Count == 0 || _cmdHistory[_cmdHistory.Count - 1] != cmd)
                _cmdHistory.Add(cmd);
            if (_cmdHistory.Count > 40)
                _cmdHistory.RemoveAt(0);

            try
            {
                await RoomDeviceManager.Instance.Client.SendCommandAsync(cmd);
                await Task.Delay(120);
                await RefreshScreenAsync();
            }
            catch { }
        }

        public async Task SendQuickCommandAsync(string cmd)
        {
            if (string.IsNullOrWhiteSpace(cmd) || RoomDeviceManager.Instance?.Client == null)
                return;

            string trimmed = cmd.Trim();
            if (_cmdHistory.Count == 0 || _cmdHistory[_cmdHistory.Count - 1] != trimmed)
                _cmdHistory.Add(trimmed);
            if (_cmdHistory.Count > 40)
                _cmdHistory.RemoveAt(0);

            try
            {
                await RoomDeviceManager.Instance.Client.SendCommandAsync(trimmed);
                await Task.Delay(120);
                await RefreshScreenAsync();
            }
            catch { }
        }

        protected override Vector3 DymoLabelLocalPosition =>
            _isModern3472
                ? new Vector3(0.095f, 1.232f, 0.115f)
                : new Vector3(0.15f, 1.326f, 0.172f);
        protected override string DymoLabelText => $"{CuuAddress}  SYSCONS";

        public void RebindVisualReferences()
        {
            _screenMaterialInstance = null;
            ScreenRenderer = null;
            EnsureScreenRenderer();
        }

        public void ApplyEraVisual(bool useModern3472)
        {
            _isModern3472 = useModern3472;
            if (VisualRoot == null)
                return;

            string expectedMarker = useModern3472 ? "Console0009_3472_v2" : "Console0009_3279_S370Counter_v3";
            if (VisualRoot.Find(expectedMarker) != null)
                return;

            Material existingScreen = ScreenRenderer != null ? ScreenRenderer.sharedMaterial : null;
            Material existingKbd = null;
            Material existingDesk = null;
            var kbd = VisualRoot.Find("Keyboard3270_Detailed/KbdKeycapDeck")
                ?? VisualRoot.Find("Keyboard3279_Detailed/KbdKeycapDeck")
                ?? VisualRoot.Find("KeyboardModelM122/KbdKeycapDeck");
            if (kbd != null) existingKbd = kbd.GetComponent<Renderer>()?.sharedMaterial;
            var dsk = VisualRoot.Find("DeskTop");
            if (dsk != null) existingDesk = dsk.GetComponent<Renderer>()?.sharedMaterial;

            var palette = DeviceMaterialPalette.CreateRuntimeFallback(existingScreen, existingKbd, existingDesk);
            DeviceModelBuilder.PopulateOperatorConsoleVisuals(this, VisualRoot, palette, useModern3472);
            RebindVisualReferences();
            RefreshDymoLabel();
            _pollTimer = PollIntervalSeconds; // trigger immediate screen repaint on next Update
        }

        public override string StatusSummary =>
            BoundDeviceInfo != null
                ? $"{BoundDeviceInfo.DeviceType} ({BoundDeviceInfo.CuuAddress}) • {(BoundDeviceInfo.IsOpen ? "Active" : "Standby")} • Click for live Hercules console & commands"
                : "System Operator Console (3215 / 3270) — Click for live Hercules console & commands";

        private void Awake()
        {
            EnsureScreenRenderer();
        }

        private void EnsureScreenRenderer()
        {
            if (ScreenRenderer == null && VisualRoot != null)
            {
                var t = VisualRoot.Find("ConsoleScreen");
                if (t != null)
                    ScreenRenderer = t.GetComponent<Renderer>();
            }

            if (ScreenRenderer != null && _screenMaterialInstance == null)
                _screenMaterialInstance = ScreenRenderer.material;
        }

        private void Update()
        {
            if (IsInteractiveFocused)
            {
                _cursorBlinkTimer += Time.unscaledDeltaTime;
                if (_cursorBlinkTimer >= 0.50f)
                {
                    _cursorBlinkTimer = 0f;
                    _cursorBlinkOn = !_cursorBlinkOn;
                    RenderSyslogToCrt(_cachedSyslog);
                }
            }

            var mgr = RoomDeviceManager.Instance;
            if (_isPolling || mgr == null || mgr.Client == null || mgr.IsStartingUp || mgr.StartupFailed || mgr.LatestSnapshot == null)
                return;

            float interval = IsInteractiveFocused ? 1.2f : PollIntervalSeconds;
            _pollTimer += Time.unscaledDeltaTime;
            if (_pollTimer < interval)
                return;
            _pollTimer = 0f;

            _ = RefreshScreenAsync();
        }

        public async Task RefreshScreenAsync()
        {
            if (_isPolling || RoomDeviceManager.Instance?.Client == null)
                return;

            _isPolling = true;
            try
            {
                // Fetch only the visible terminal screen (24 lines) so long-running Hercules sessions never bog down
                var syslog = await RoomDeviceManager.Instance.Client.GetSyslogAsync(24);
                if (_crtRenderer == null || !string.Equals(syslog ?? "", _cachedSyslog, System.StringComparison.Ordinal))
                    RenderSyslogToCrt(syslog);
            }
            catch
            {
                // Keep previous frame on transient error
            }
            finally
            {
                _isPolling = false;
            }
        }

        public void RenderSyslogToCrt(string syslogText)
        {
            _cachedSyslog = syslogText ?? "";
            EnsureScreenRenderer();
            if (_screenMaterialInstance == null)
                return;

            if (_crtRenderer == null)
                _crtRenderer = new Crt3279TextureRenderer();

            var endpoint = RoomDeviceManager.Instance?.Client != null
                ? RoomDeviceManager.Instance.Client.EndpointUrl
                : "Hercules";
            string promptLine = $"herc ====> {_commandInput}";
            _crtRenderer.RenderPlainText(_cachedSyslog, $" HERCULES {CuuAddress} SYSCONS  |  {endpoint}  (LIVE)", promptLine, IsInteractiveFocused && _cursorBlinkOn);

            // Anti-glare matte CRT surface so overhead fluorescent lights never wash out the 0009 screen
            if (_screenMaterialInstance.HasProperty("_Smoothness"))
                _screenMaterialInstance.SetFloat("_Smoothness", 0.05f);
            if (_screenMaterialInstance.HasProperty("_Metallic"))
                _screenMaterialInstance.SetFloat("_Metallic", 0f);
            if (_screenMaterialInstance.HasProperty("_SpecularHighlights"))
                _screenMaterialInstance.SetFloat("_SpecularHighlights", 0f);
            _screenMaterialInstance.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");

            if (_screenMaterialInstance.HasProperty("_BaseMap"))
                _screenMaterialInstance.SetTexture("_BaseMap", _crtRenderer.Texture);
            if (_screenMaterialInstance.HasProperty("_EmissionMap"))
            {
                _screenMaterialInstance.EnableKeyword("_EMISSION");
                _screenMaterialInstance.SetTexture("_EmissionMap", _crtRenderer.Texture);
                _screenMaterialInstance.SetColor("_EmissionColor", Color.white * 0.95f);
            }
        }

        private void OnDestroy()
        {
            _crtRenderer?.Dispose();
            _crtRenderer = null;
        }
    }
}
