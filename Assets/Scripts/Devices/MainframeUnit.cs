using System.Collections.Generic;
using UnityEngine;

namespace ComputerRoom.Devices
{
    public class MainframeUnit : BaseDeviceUnit
    {
        [Header("Mainframe Era & Indicator Lamps")]
        public MainframeEraProfile EraProfile;
        public List<Renderer> BlinkenLights = new List<Renderer>();
        public string ActiveArchMode = "S/370";
        public string DefaultIplAddress = "0150";
        public bool IsRunning = true;

        private float _blinkTimer;
        private float _ioActivityRemaining;
        private string _lastPswText = "";
        private bool _isCpuWait = true;
        private uint _activityMask = 0x555u;
        private AudioSource _humSource;

        private void Awake()
        {
            _humSource = MainframeAudioSynth.CreateSpatialLoop(gameObject, MainframeAudioSynth.MainframeHum, 0.14f, 14f);
            _humSource.volume = 0.12f;
            _humSource.Play();
        }

        protected override Vector3 DymoLabelLocalPosition => new Vector3(-1.22f, 1.78f, 0.515f);
        protected override string DymoLabelText => $"CPU0  {ActiveArchMode.ToUpperInvariant()}";

        public override string DisplayName => EraProfile != null
            ? $"{EraProfile.DisplayName} ({ActiveArchMode})"
            : $"IBM System/370 ({ActiveArchMode})";

        public override string StatusSummary =>
            IsRunning
                ? $"{(_ioActivityRemaining > 0f || !_isCpuWait ? "ACTIVE" : "WAIT")} • Arch: {ActiveArchMode}" +
                  (string.IsNullOrEmpty(_lastPswText) ? "" : $" • PSW: {_lastPswText}")
                : $"Stopped • Arch: {ActiveArchMode}";

        public void ReportSilentPsw(string pswText, ulong pswBits, bool isCpuWait, bool anyDeviceBusy)
        {
            bool pswChanged = !string.IsNullOrEmpty(pswText) && pswText != _lastPswText;
            _lastPswText = pswText ?? "";
            _isCpuWait = isCpuWait;

            if (pswChanged || !isCpuWait || anyDeviceBusy)
            {
                _ioActivityRemaining = 2.0f;
                _activityMask = (uint)(pswBits ^ (pswBits >> 12) ^ (pswBits >> 24));
                if (_activityMask == 0) _activityMask = 0x555u;
            }
        }

        private void Update()
        {
            if (BlinkenLights == null || BlinkenLights.Count == 0)
                return;

            if (_ioActivityRemaining > 0f)
                _ioActivityRemaining -= Time.deltaTime;

            float interval = _ioActivityRemaining > 0f ? 0.08f : 0.45f;
            _blinkTimer += Time.deltaTime;
            if (_blinkTimer < interval)
                return;
            _blinkTimer = 0f;

            if (_ioActivityRemaining > 0f)
                _activityMask = (_activityMask << 1) | ((_activityMask >> 11) & 1u) ^ (uint)Random.Range(0, 8);

            for (int i = 0; i < BlinkenLights.Count; i++)
            {
                var r = BlinkenLights[i];
                if (r == null) continue;

                bool lit;
                if (!IsRunning)
                    lit = (i == 0); // Manual/Stop lamp only
                else if (_ioActivityRemaining > 0f)
                    lit = ((_activityMask >> (i % 12)) & 1u) != 0; // Brisk real I/O ripple
                else
                    lit = (i == 1 || i == 2 || (i == 11 && Time.time % 1.8f < 0.9f)); // Calm System/Wait lamps when idle

                var c = lit
                    ? (i == 0 ? new Color(1f, 0.22f, 0.15f) : (i % 3 == 0 ? new Color(1f, 0.35f, 0.18f) : new Color(1f, 0.80f, 0.26f)))
                    : new Color(0.10f, 0.10f, 0.11f);
                var mat = r.material;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", lit ? c * 2.2f : Color.black);
            }
        }
    }
}
