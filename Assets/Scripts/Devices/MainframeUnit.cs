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
        private int _lastIoDelta;
        private uint _activityMask = 0x555u;

        public override string DisplayName => EraProfile != null
            ? $"{EraProfile.DisplayName} ({ActiveArchMode})"
            : $"IBM System/370 ({ActiveArchMode})";

        public override string StatusSummary =>
            IsRunning
                ? $"{(_ioActivityRemaining > 0f ? "ACTIVE" : "WAIT")} • Arch: {ActiveArchMode} • IPL: {DefaultIplAddress}"
                : $"Stopped • Arch: {ActiveArchMode}";

        public void ReportHerculesIoDelta(int totalIoDelta)
        {
            _lastIoDelta = totalIoDelta;
            if (totalIoDelta > 0)
            {
                _ioActivityRemaining = 2.0f;
                _activityMask ^= (uint)(totalIoDelta * 2654435761u);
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
