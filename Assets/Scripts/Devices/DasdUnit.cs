using System.Collections.Generic;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Represents a physical IBM 3350 / 3380 / 3390 / 2314 Direct Access Storage (DASD) cabinet.
    /// Activity LED pulses in response to real Hercules volume I/O deltas.
    /// </summary>
    public class DasdUnit : BaseDeviceUnit
    {
        [Header("IBM DASD Visuals")]
        public Renderer ActivityLedRenderer;
        public Renderer FrontFacadeRenderer;
        public Material Mat3350;
        public Material Mat3380;
        public Material Mat3390;
        public Material Mat2314;
        public List<HerculesDeviceInfo> BoundVolumes = new List<HerculesDeviceInfo>();

        private int _lastTotalIo = -1;
        private float _activityTimer;
        private AudioSource _rattleSource;

        private void Awake()
        {
            _rattleSource = MainframeAudioSynth.CreateSpatialLoop(gameObject, MainframeAudioSynth.DasdRattle, 0.28f, 8.5f);
        }

        protected override Vector3 DymoLabelLocalPosition => new Vector3(0.08f, 1.24f, 0.472f);
        protected override Color DymoTapeColor => new Color(0.06f, 0.24f, 0.56f, 1f); // Classic IBM Blue Dymo tape
        protected override string DymoLabelText
        {
            get
            {
                if (BoundVolumes == null || BoundVolumes.Count == 0)
                    return $"{CuuAddress}  {DeviceModel}";
                if (BoundVolumes.Count == 1)
                    return $"{BoundVolumes[0].CuuAddress}  {BoundVolumes[0].DeviceType}";
                return $"{BoundVolumes[0].CuuAddress}/{BoundVolumes[BoundVolumes.Count - 1].CuuAddress}  {BoundVolumes[0].DeviceType}";
            }
        }

        public override string DisplayName
        {
            get
            {
                if (BoundVolumes == null || BoundVolumes.Count == 0)
                    return $"{UnitDisplayName} [{CuuAddress}]";
                if (BoundVolumes.Count == 1)
                    return $"IBM {BoundVolumes[0].DeviceType} DASD [{BoundVolumes[0].CuuAddress}]";
                return $"IBM {BoundVolumes[0].DeviceType} DASD [{BoundVolumes[0].CuuAddress}-{BoundVolumes[BoundVolumes.Count - 1].CuuAddress}]";
            }
        }

        public override string StatusSummary
        {
            get
            {
                if (BoundVolumes == null || BoundVolumes.Count == 0)
                    return "DASD Storage Unit — Online • Click to inspect disk volumes";

                var first = BoundVolumes[0];
                var volName = System.IO.Path.GetFileName(first.AttachedResource);
                string state = _activityTimer > 0f ? "ACTIVE I/O" : "Online";
                return BoundVolumes.Count == 1
                    ? $"{state} • {volName} • IO[{first.IoCount}]"
                    : $"{state} • {BoundVolumes.Count} volumes ({volName}, ...) • Click to inspect";
            }
        }

        public void BindVolumes(List<HerculesDeviceInfo> volumes)
        {
            BoundVolumes = volumes ?? new List<HerculesDeviceInfo>();
            int totalIo = SumIo(BoundVolumes);
            if (_lastTotalIo >= 0 && totalIo > _lastTotalIo)
                _activityTimer = 1.8f;
            _lastTotalIo = totalIo;

            if (BoundVolumes.Count > 0)
            {
                BindHerculesDevice(BoundVolumes[0]);
                ApplyModelAppearance(BoundVolumes[0].DeviceType);
                RefreshDymoLabel();
            }
        }

        public void UpdateLiveTelemetry(Dictionary<string, HerculesDeviceInfo> byCuu)
        {
            if (BoundVolumes == null || BoundVolumes.Count == 0 || byCuu == null)
                return;

            int totalIo = 0;
            for (int i = 0; i < BoundVolumes.Count; i++)
            {
                if (byCuu.TryGetValue(BoundVolumes[i].CuuAddress, out var updated))
                    BoundVolumes[i] = updated;
                totalIo += BoundVolumes[i].IoCount;
            }

            if (_lastTotalIo >= 0 && totalIo > _lastTotalIo)
                _activityTimer = 1.8f;
            _lastTotalIo = totalIo;
        }

        public void TriggerActivity(float durationSeconds = 1.8f)
        {
            _activityTimer = Mathf.Max(_activityTimer, durationSeconds);
        }

        public void ApplyModelAppearance(string model)
        {
            if (FrontFacadeRenderer == null && VisualRoot != null)
            {
                var f = VisualRoot.Find("FrontFacade");
                if (f != null) FrontFacadeRenderer = f.GetComponent<Renderer>();
            }

            string m = (model ?? "3350").ToUpperInvariant();
            Material targetMat = Mat3350;
            float heightScale = 1.0f;

            if (m.StartsWith("3380"))
            {
                targetMat = Mat3380 != null ? Mat3380 : Mat3350;
                heightScale = 1.28f;
            }
            else if (m.StartsWith("3390") || m.StartsWith("9345"))
            {
                targetMat = Mat3390 != null ? Mat3390 : Mat3350;
                heightScale = 1.32f;
            }
            else if (m.StartsWith("2314") || m.StartsWith("2311"))
            {
                targetMat = Mat2314 != null ? Mat2314 : Mat3350;
                heightScale = 0.84f;
            }

            if (FrontFacadeRenderer != null && targetMat != null)
                FrontFacadeRenderer.sharedMaterial = targetMat;

            if (VisualRoot != null)
                VisualRoot.localScale = new Vector3(1f, heightScale, 1f);
        }

        private static int SumIo(List<HerculesDeviceInfo> list)
        {
            int sum = 0;
            for (int i = 0; i < list.Count; i++) sum += list[i].IoCount;
            return sum;
        }

        private void Update()
        {
            if (ActivityLedRenderer == null)
                return;

            if (_activityTimer > 0f)
                _activityTimer -= Time.deltaTime;

            if (_rattleSource != null)
            {
                float targetVol = _activityTimer > 0f ? 0.26f : 0f;
                if (targetVol > 0f && !_rattleSource.isPlaying)
                    _rattleSource.Play();
                _rattleSource.volume = Mathf.MoveTowards(_rattleSource.volume, targetVol, Time.deltaTime * 2.5f);
                if (_activityTimer <= 0f && _rattleSource.volume <= 0.0001f && _rattleSource.isPlaying)
                    _rattleSource.Stop();
            }

            Color c;
            float intensity;
            if (_activityTimer > 0f)
            {
                bool flash = (Time.time * 14f) % 1f < 0.55f;
                c = flash ? new Color(0.25f, 1.0f, 0.38f) : new Color(1.0f, 0.75f, 0.18f);
                intensity = flash ? 2.6f : 1.4f;
            }
            else
            {
                c = new Color(0.12f, 0.50f, 0.22f);
                intensity = 0.7f;
            }

            var mat = ActivityLedRenderer.material;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", c * intensity);
        }
    }
}
