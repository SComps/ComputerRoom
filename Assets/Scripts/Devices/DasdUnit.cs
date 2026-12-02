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
        private GameObject _ds8000VisualRoot;
        private List<Renderer> _ds8000BlueGlowRenderers;
        private MaterialPropertyBlock _mpb;
        private float _ds8000LedAccum;
        private Renderer _classicReadyLamp;
        private Renderer _classicPowerLamp;
        private bool _classicLampsEnsured;
        private float _classicActBulbGlow;
        private float _classicReadyBulbGlow;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        public bool IsModernDs8000 { get; private set; }

        public void SetModernDs8000Visual(bool useDs8000)
        {
            if (IsModernDs8000 == useDs8000 && (!useDs8000 || _ds8000VisualRoot != null))
                return;

            IsModernDs8000 = useDs8000;
            if (useDs8000 && _ds8000VisualRoot == null)
            {
                _ds8000VisualRoot = ModernZModelBuilder.BuildDs8000Visual(transform, out _ds8000BlueGlowRenderers);
                _mpb = new MaterialPropertyBlock();
            }

            if (VisualRoot != null)
                VisualRoot.gameObject.SetActive(!useDs8000);
            if (_ds8000VisualRoot != null)
                _ds8000VisualRoot.SetActive(useDs8000);

            if (useDs8000 && _rattleSource != null && _rattleSource.isPlaying)
                _rattleSource.Stop();

            RefreshDymoLabel();
        }

        private void Awake()
        {
            _rattleSource = MainframeAudioSynth.CreateSpatialLoop(gameObject, MainframeAudioSynth.DasdRattle, 0.09f, 5.5f);
        }

        protected override Vector3 DymoLabelLocalPosition => IsModernDs8000
            ? new Vector3(-0.045f, 1.91f, 0.506f)
            : new Vector3(0.36f, 1.305f, 0.468f);
        protected override string DymoLabelText
        {
            get
            {
                if (IsModernDs8000)
                {
                    if (BoundVolumes == null || BoundVolumes.Count == 0)
                        return "DS8000  3390";
                    return BoundVolumes.Count == 1
                        ? $"DS8000 {BoundVolumes[0].CuuAddress}"
                        : $"DS8000 {BoundVolumes[0].CuuAddress}-{BoundVolumes[BoundVolumes.Count - 1].CuuAddress}";
                }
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
                if (IsModernDs8000)
                {
                    if (BoundVolumes == null || BoundVolumes.Count == 0)
                        return "IBM DS8000 Storage Frame";
                    return $"IBM DS8000 ({BoundVolumes.Count}x 3390: {BoundVolumes[0].CuuAddress}-{BoundVolumes[BoundVolumes.Count - 1].CuuAddress})";
                }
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

        private void EnsureClassicStatusBulbs()
        {
            if (_classicLampsEnsured || ActivityLedRenderer == null)
                return;
            _classicLampsEnsured = true;

            var parent = ActivityLedRenderer.transform.parent;
            var ledMat = ActivityLedRenderer.sharedMaterial;
            if (parent == null || ledMat == null)
                return;

            // ActivityLed sits near the right edge of the blue header (x = -0.46, cabinet edge = -0.61).
            // Shrink to crisp incandescent backlit-lens proportions and step INWARD (+X toward center)
            // so all three bulbs sit cleanly inside the right side of the header panel.
            Vector3 basePos = ActivityLedRenderer.transform.localPosition;
            Vector3 bulbScale = new Vector3(0.052f, 0.026f, 0.014f);
            ActivityLedRenderer.transform.localScale = bulbScale;
            float stepX = bulbScale.x + 0.014f; // 0.066m center-to-center

            var readyTf = parent.Find("ClassicDasdReadyBulb");
            _classicReadyLamp = readyTf != null
                ? readyTf.GetComponent<Renderer>()
                : CreateClassicBulb("ClassicDasdReadyBulb", parent, basePos + new Vector3(stepX, 0f, 0f), bulbScale, ledMat);

            var powerTf = parent.Find("ClassicDasdPowerBulb");
            _classicPowerLamp = powerTf != null
                ? powerTf.GetComponent<Renderer>()
                : CreateClassicBulb("ClassicDasdPowerBulb", parent, basePos + new Vector3(stepX * 2f, 0f, 0f), bulbScale, ledMat);
        }

        private static Renderer CreateClassicBulb(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        private void ApplyClassicIncandescentBulb(Renderer r, Color offLens, Color litTungsten, float glow01, float emissionScale)
        {
            if (r == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            Color baseCol = Color.Lerp(offLens, litTungsten, glow01);
            Color emCol = litTungsten * (glow01 * glow01 * emissionScale);
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, baseCol);
            _mpb.SetColor(EmissionColorId, emCol);
            r.SetPropertyBlock(_mpb);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_activityTimer > 0f)
                _activityTimer = Mathf.Max(0f, _activityTimer - dt);

            if (IsModernDs8000 && _ds8000BlueGlowRenderers != null && _ds8000BlueGlowRenderers.Count > 0)
            {
                _ds8000LedAccum += dt;
                if (_ds8000LedAccum < 0.04f)
                    return;
                _ds8000LedAccum = 0f;

                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                bool active = _activityTimer > 0f;
                float t = Time.time;
                for (int i = 0; i < _ds8000BlueGlowRenderers.Count; i++)
                {
                    var r = _ds8000BlueGlowRenderers[i];
                    if (r == null) continue;
                    float wave = 0.5f + 0.5f * Mathf.Sin(t * (active ? 10f : 1.8f) + i * 0.9f);
                    Color blueCol = active ? new Color(0.24f, 0.56f, 1.0f) : new Color(0.14f, 0.36f, 0.95f);
                    float blueIntensity = active ? Mathf.Lerp(2.2f, 4.0f, wave) : Mathf.Lerp(1.1f, 1.7f, wave);
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(BaseColorId, blueCol);
                    _mpb.SetColor(EmissionColorId, blueCol * blueIntensity);
                    r.SetPropertyBlock(_mpb);
                }
                return;
            }

            if (ActivityLedRenderer == null)
                return;

            if (_rattleSource != null)
            {
                float fanMix = RoomAudioMix.Muted ? 0f : RoomAudioMix.AmbientFansVolume;
                float targetVol = _activityTimer > 0f ? (0.09f * fanMix) : 0f;
                if (targetVol > 0.0005f && !_rattleSource.isPlaying)
                    _rattleSource.Play();
                _rattleSource.volume = Mathf.MoveTowards(_rattleSource.volume, targetVol, dt * 1.8f);
                if (targetVol <= 0.0005f && _rattleSource.volume <= 0.0005f && _rattleSource.isPlaying)
                    _rattleSource.Stop();
            }

            EnsureClassicStatusBulbs();

            // Classic 1970s IBM 3350/3380/2314 warm incandescent tungsten bulbs (POWER, READY, SELECT/ACT)
            bool isClassicActive = _activityTimer > 0f;
            bool seekPulse = (Time.time * 10f) % 1f < 0.62f;
            bool isReady = BoundVolumes != null && BoundVolumes.Count > 0;

            float actTarget = isClassicActive ? (seekPulse ? 1f : 0.42f) : 0f;
            float readyTarget = isReady ? 1f : 0f;
            _classicActBulbGlow = Mathf.MoveTowards(_classicActBulbGlow, actTarget, (actTarget > _classicActBulbGlow ? 18f : 5.5f) * dt);
            _classicReadyBulbGlow = Mathf.MoveTowards(_classicReadyBulbGlow, readyTarget, (readyTarget > _classicReadyBulbGlow ? 18f : 5.5f) * dt);

            ApplyClassicIncandescentBulb(ActivityLedRenderer, new Color(0.16f, 0.11f, 0.05f), new Color(1.00f, 0.72f, 0.20f), _classicActBulbGlow, 2.15f);
            ApplyClassicIncandescentBulb(_classicReadyLamp,   new Color(0.08f, 0.14f, 0.07f), new Color(0.52f, 0.90f, 0.30f), _classicReadyBulbGlow, 1.80f);
            ApplyClassicIncandescentBulb(_classicPowerLamp,   new Color(0.18f, 0.05f, 0.04f), new Color(1.00f, 0.30f, 0.16f), 1.0f, 1.45f);
        }
    }
}
