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

        public override string DisplayName => EraProfile != null
            ? $"{EraProfile.DisplayName} ({ActiveArchMode})"
            : $"IBM System/370 ({ActiveArchMode})";

        public override string StatusSummary =>
            IsRunning ? $"Running • Arch: {ActiveArchMode} • IPL: {DefaultIplAddress}" : $"Stopped • Arch: {ActiveArchMode}";

        private void Update()
        {
            if (BlinkenLights == null || BlinkenLights.Count == 0)
                return;

            _blinkTimer += Time.deltaTime;
            if (_blinkTimer < 0.14f)
                return;
            _blinkTimer = 0f;

            for (int i = 0; i < BlinkenLights.Count; i++)
            {
                var r = BlinkenLights[i];
                if (r == null) continue;
                bool lit = IsRunning ? Random.value > 0.38f : (i == 0);
                var c = lit ? (i % 3 == 0 ? new Color(1f, 0.25f, 0.15f) : new Color(1f, 0.78f, 0.25f)) : new Color(0.12f, 0.12f, 0.12f);
                var mat = r.material;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", lit ? c * 2.2f : Color.black);
            }
        }
    }
}
