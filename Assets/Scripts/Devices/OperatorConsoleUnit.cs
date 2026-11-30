using System.Collections.Generic;
using System.Threading.Tasks;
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
        private float _pollTimer = 2.5f;
        private bool _isPolling;

        protected override Vector3 DymoLabelLocalPosition => new Vector3(0.15f, 1.326f, 0.172f);
        protected override string DymoLabelText => $"{CuuAddress}  SYSCONS";

        public void RebindVisualReferences()
        {
            _screenMaterialInstance = null;
            ScreenRenderer = null;
            EnsureScreenRenderer();
        }

        public void ApplyEraVisual(bool useModern3472)
        {
            if (VisualRoot == null)
                return;

            string expectedMarker = useModern3472 ? "Console0009_3472_v2" : "Console0009_3279_v2";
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
            var mgr = RoomDeviceManager.Instance;
            if (_isPolling || mgr == null || mgr.Client == null || mgr.IsStartingUp || mgr.StartupFailed || mgr.LatestSnapshot == null)
                return;

            _pollTimer += Time.unscaledDeltaTime;
            if (_pollTimer < PollIntervalSeconds)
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
                var syslog = await RoomDeviceManager.Instance.Client.GetSyslogAsync(40);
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
            EnsureScreenRenderer();
            if (_screenMaterialInstance == null)
                return;

            if (_crtRenderer == null)
                _crtRenderer = new Crt3279TextureRenderer();

            var endpoint = RoomDeviceManager.Instance?.Client != null
                ? RoomDeviceManager.Instance.Client.EndpointUrl
                : "Hercules";
            _crtRenderer.RenderPlainText(syslogText, $" HERCULES {CuuAddress} SYSCONS  |  {endpoint}  (LIVE)");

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
