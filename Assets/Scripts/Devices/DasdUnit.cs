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
        private enum ClassicBulbRole { Ready, Enable, Select }

        private struct ClassicBulbSlot
        {
            public Renderer Renderer;
            public ClassicBulbRole Role;
            public int BankIndex; // 0 = left/first bank, 1 = right/second bank
        }

        private readonly List<ClassicBulbSlot> _classicBulbs = new List<ClassicBulbSlot>(8);
        private string _classicBuiltModel;
        private readonly Dictionary<string, long> _lastVolIo = new Dictionary<string, long>(System.StringComparer.OrdinalIgnoreCase);
        private readonly float[] _bankActivityTimers = new float[4];
        private readonly float[] _bankActGlow = new float[4];
        private readonly float[] _bankReadyGlow = new float[4];
        private bool _classicBulbsDirty = true;
        private readonly bool[] _bankHasVolume = new bool[4];
        private int _activeBankCount = 2;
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

            RefreshBankPopulationAndIoBaseline();
        }

        private void RefreshBankPopulationAndIoBaseline()
        {
            for (int b = 0; b < _bankHasVolume.Length; b++)
                _bankHasVolume[b] = false;

            int banks = Mathf.Clamp(_activeBankCount, 1, 4);
            for (int i = 0; i < BoundVolumes.Count; i++)
            {
                var v = BoundVolumes[i];
                if (v == null) continue;
                int bank = i % banks;
                _bankHasVolume[bank] = true;

                if (_lastVolIo.TryGetValue(v.CuuAddress, out long prevIo))
                {
                    if (v.IoCount > prevIo)
                        TriggerBankActivity(bank, 1.6f);
                }
                _lastVolIo[v.CuuAddress] = v.IoCount;
            }
        }

        public void UpdateLiveTelemetry(Dictionary<string, HerculesDeviceInfo> byCuu)
        {
            if (BoundVolumes == null || BoundVolumes.Count == 0 || byCuu == null)
                return;

            int banks = Mathf.Clamp(_activeBankCount, 1, 4);
            int totalIo = 0;
            for (int i = 0; i < BoundVolumes.Count; i++)
            {
                if (byCuu.TryGetValue(BoundVolumes[i].CuuAddress, out var updated))
                    BoundVolumes[i] = updated;
                var v = BoundVolumes[i];
                totalIo += v.IoCount;

                int bank = i % banks;
                _bankHasVolume[bank] = true;
                if (_lastVolIo.TryGetValue(v.CuuAddress, out long prevIo) && v.IoCount > prevIo)
                    TriggerBankActivity(bank, 1.6f);
                _lastVolIo[v.CuuAddress] = v.IoCount;
            }

            if (_lastTotalIo >= 0 && totalIo > _lastTotalIo)
                _activityTimer = 1.8f;
            _lastTotalIo = totalIo;
        }

        public void ApplyTelemetryStates(Dictionary<string, HerculesSilentDeviceState> byCuu)
        {
            if (BoundVolumes == null || BoundVolumes.Count == 0 || byCuu == null)
                return;

            int banks = Mathf.Clamp(_activeBankCount, 1, 4);
            for (int i = 0; i < BoundVolumes.Count; i++)
            {
                var v = BoundVolumes[i];
                if (v == null || !byCuu.TryGetValue(v.CuuAddress, out var st))
                    continue;

                int bank = i % banks;
                _bankHasVolume[bank] = true;

                bool ioDelta = false;
                if (st.IoCount >= 0)
                {
                    if (_lastVolIo.TryGetValue(v.CuuAddress, out long prevIo) && st.IoCount > prevIo)
                        ioDelta = true;
                    _lastVolIo[v.CuuAddress] = st.IoCount;
                    v.IoCount = (int)Mathf.Min(int.MaxValue, st.IoCount);
                }

                if (st.IsBusy || ioDelta)
                    TriggerBankActivity(bank, 1.5f);
            }
        }

        public void TriggerBankActivity(int bankIndex, float durationSeconds = 1.6f)
        {
            int b = Mathf.Clamp(bankIndex, 0, _bankActivityTimers.Length - 1);
            _bankActivityTimers[b] = Mathf.Max(_bankActivityTimers[b], durationSeconds);
            _activityTimer = Mathf.Max(_activityTimer, durationSeconds);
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

            string modelKey = m.StartsWith("3380") ? "3380"
                : ((m.StartsWith("3390") || m.StartsWith("9345")) ? "3390" : "3350");
            if (!IsModernDs8000 && !string.Equals(_classicBuiltModel, modelKey, System.StringComparison.Ordinal))
                RebuildClassicStatusBulbs(modelKey);
        }

        private static int SumIo(List<HerculesDeviceInfo> list)
        {
            int sum = 0;
            for (int i = 0; i < list.Count; i++) sum += list[i].IoCount;
            return sum;
        }

        private void RebuildClassicStatusBulbs(string modelKey)
        {
            _classicBulbsDirty = true;
            if (ActivityLedRenderer == null)
                return;

            var parent = ActivityLedRenderer.transform.parent;
            var ledMat = ActivityLedRenderer.sharedMaterial;
            if (parent == null || ledMat == null)
                return;

            _classicBuiltModel = modelKey;

            // Remove any previously created generated bulbs (keep the prefab's ActivityLedRenderer, which we reposition or hide)
            for (int i = 0; i < _classicBulbs.Count; i++)
            {
                var r = _classicBulbs[i].Renderer;
                if (r != null && !ReferenceEquals(r, ActivityLedRenderer))
                    Destroy(r.gameObject);
            }
            _classicBulbs.Clear();

            // Exact pixel-measured coordinates mapped onto FrontFacade (pos=(0, 0.72, 0.456), scale=(1.20, 1.16, 0.015))
            const float z = 0.465f;
            const float depth = 0.010f;

            if (modelKey == "3380")
            {
                // IBM 3380: 4 independent actuator banks (L-outer=0, L-inner=1, R-inner=2, R-outer=3)
                _activeBankCount = 4;
                Vector3 sz = new Vector3(0.056f, 0.031f, depth);
                const float y = 1.2298f;
                AddClassicBulb(parent, ledMat, "Dasd3380_L0", new Vector3( 0.5250f, y, z), sz, ClassicBulbRole.Ready,  0, usePrimary: true);
                AddClassicBulb(parent, ledMat, "Dasd3380_L1", new Vector3( 0.4453f, y, z), sz, ClassicBulbRole.Select, 0);
                AddClassicBulb(parent, ledMat, "Dasd3380_L2", new Vector3( 0.3656f, y, z), sz, ClassicBulbRole.Ready,  1);
                AddClassicBulb(parent, ledMat, "Dasd3380_L3", new Vector3( 0.2859f, y, z), sz, ClassicBulbRole.Select, 1);
                AddClassicBulb(parent, ledMat, "Dasd3380_R0", new Vector3(-0.2602f, y, z), sz, ClassicBulbRole.Ready,  2);
                AddClassicBulb(parent, ledMat, "Dasd3380_R1", new Vector3(-0.3398f, y, z), sz, ClassicBulbRole.Select, 2);
                AddClassicBulb(parent, ledMat, "Dasd3380_R2", new Vector3(-0.4195f, y, z), sz, ClassicBulbRole.Ready,  3);
                AddClassicBulb(parent, ledMat, "Dasd3380_R3", new Vector3(-0.4992f, y, z), sz, ClassicBulbRole.Select, 3);
            }
            else if (modelKey == "3390")
            {
                // IBM 3390: Single indicator strip at y = 1.1210 with 4 green READY + 2 amber SELECT/ACT lamps
                _activeBankCount = 2;
                Vector3 sz = new Vector3(0.107f, 0.026f, depth);
                const float y = 1.1210f;
                AddClassicBulb(parent, ledMat, "Dasd3390_0", new Vector3( 0.4617f, y, z), sz, ClassicBulbRole.Ready,  0, usePrimary: true);
                AddClassicBulb(parent, ledMat, "Dasd3390_1", new Vector3( 0.2859f, y, z), sz, ClassicBulbRole.Ready,  0);
                AddClassicBulb(parent, ledMat, "Dasd3390_2", new Vector3( 0.1102f, y, z), sz, ClassicBulbRole.Ready,  1);
                AddClassicBulb(parent, ledMat, "Dasd3390_3", new Vector3(-0.0656f, y, z), sz, ClassicBulbRole.Ready,  1);
                AddClassicBulb(parent, ledMat, "Dasd3390_4", new Vector3(-0.2414f, y, z), sz, ClassicBulbRole.Select, 0);
                AddClassicBulb(parent, ledMat, "Dasd3390_5", new Vector3(-0.4172f, y, z), sz, ClassicBulbRole.Select, 1);
            }
            else
            {
                // IBM 3350 (and 2314 fallback): Two independent drive banks (left=0, right=1), each with READY, ENABLE, SELECT
                _activeBankCount = 2;
                Vector3 sz = new Vector3(0.084f, 0.038f, depth);
                const float y = 1.2173f;
                AddClassicBulb(parent, ledMat, "Dasd3350_L_Ready",  new Vector3( 0.5039f, y, z), sz, ClassicBulbRole.Ready,  0, usePrimary: true);
                AddClassicBulb(parent, ledMat, "Dasd3350_L_Enable", new Vector3( 0.3914f, y, z), sz, ClassicBulbRole.Enable, 0);
                AddClassicBulb(parent, ledMat, "Dasd3350_L_Select", new Vector3( 0.2789f, y, z), sz, ClassicBulbRole.Select, 0);
                AddClassicBulb(parent, ledMat, "Dasd3350_R_Ready",  new Vector3(-0.2719f, y, z), sz, ClassicBulbRole.Ready,  1);
                AddClassicBulb(parent, ledMat, "Dasd3350_R_Enable", new Vector3(-0.3844f, y, z), sz, ClassicBulbRole.Enable, 1);
                AddClassicBulb(parent, ledMat, "Dasd3350_R_Select", new Vector3(-0.4969f, y, z), sz, ClassicBulbRole.Select, 1);
            }

            RefreshBankPopulationAndIoBaseline();
        }

        private void AddClassicBulb(Transform parent, Material mat, string name, Vector3 localPos, Vector3 localScale, ClassicBulbRole role, int bankIndex, bool usePrimary = false)
        {
            Renderer r;
            if (usePrimary && ActivityLedRenderer != null)
            {
                ActivityLedRenderer.transform.localPosition = localPos;
                ActivityLedRenderer.transform.localScale = localScale;
                ActivityLedRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r = ActivityLedRenderer;
            }
            else
            {
                r = CreateClassicBulb(name, parent, localPos, localScale, mat);
            }
            _classicBulbs.Add(new ClassicBulbSlot { Renderer = r, Role = role, BankIndex = bankIndex });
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

            if (_classicBulbs.Count == 0)
            {
                string m = (DeviceModel ?? "3350").ToUpperInvariant();
                string modelKey = m.StartsWith("3380") ? "3380"
                    : ((m.StartsWith("3390") || m.StartsWith("9345")) ? "3390" : "3350");
                RebuildClassicStatusBulbs(modelKey);
            }

            // Classic 1970s/80s IBM 3350/3380/3390 warm incandescent backlit status indicators
            // Each drive/actuator bank flashes its SELECT lamp ONLY when that specific bank's volume is active!
            float tNow = Time.time;
            bool anyBulbChanged = _classicBulbsDirty;
            for (int b = 0; b < _bankActivityTimers.Length; b++)
            {
                if (_bankActivityTimers[b] > 0f)
                    _bankActivityTimers[b] = Mathf.Max(0f, _bankActivityTimers[b] - dt);

                float actTarget = _bankActivityTimers[b] > 0f ? 1f : 0f;
                float readyTarget = _bankHasVolume[b] ? 1f : 0f;
                float prevAct = _bankActGlow[b];
                float prevReady = _bankReadyGlow[b];
                _bankActGlow[b] = Mathf.MoveTowards(_bankActGlow[b], actTarget, (actTarget > _bankActGlow[b] ? 18f : 5.5f) * dt);
                _bankReadyGlow[b] = Mathf.MoveTowards(_bankReadyGlow[b], readyTarget, (readyTarget > _bankReadyGlow[b] ? 18f : 5.5f) * dt);
                if (_bankActGlow[b] > 0.0005f || Mathf.Abs(_bankActGlow[b] - prevAct) > 0.0001f || Mathf.Abs(_bankReadyGlow[b] - prevReady) > 0.0001f)
                    anyBulbChanged = true;
            }

            if (!anyBulbChanged)
                return;
            _classicBulbsDirty = false;

            for (int i = 0; i < _classicBulbs.Count; i++)
            {
                var slot = _classicBulbs[i];
                int b = Mathf.Clamp(slot.BankIndex, 0, _bankActivityTimers.Length - 1);
                switch (slot.Role)
                {
                    case ClassicBulbRole.Ready:
                        ApplyClassicIncandescentBulb(slot.Renderer, new Color(0.08f, 0.14f, 0.07f), new Color(0.36f, 0.92f, 0.34f), _bankReadyGlow[b], 1.55f);
                        break;
                    case ClassicBulbRole.Enable:
                        ApplyClassicIncandescentBulb(slot.Renderer, new Color(0.18f, 0.12f, 0.04f), new Color(0.98f, 0.74f, 0.22f), _bankReadyGlow[b] * 0.92f, 1.35f);
                        break;
                    case ClassicBulbRole.Select:
                        bool pulse = ((tNow * 10f) + b * 0.27f) % 1f < 0.62f;
                        float selGlow = _bankActGlow[b] * (pulse ? 1f : 0.35f);
                        ApplyClassicIncandescentBulb(slot.Renderer, new Color(0.16f, 0.11f, 0.04f), new Color(1.00f, 0.72f, 0.18f), selGlow, 2.05f);
                        break;
                }
            }
        }
    }
}
