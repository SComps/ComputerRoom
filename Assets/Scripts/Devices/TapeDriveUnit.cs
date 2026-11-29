using UnityEngine;

namespace ComputerRoom.Devices
{
    public class TapeDriveUnit : BaseDeviceUnit
    {
        [Header("3420 Tape Drive Visuals")]
        public Transform UpperReel;
        public Transform LowerReel;
        public Renderer ReadyLedRenderer;
        public float IdleReelSpinSpeed = 0f;
        public float ActiveReelSpinSpeed = 360f;

        public string MountedFilePath { get; private set; } = "";
        public bool HasTapeMounted => !string.IsNullOrEmpty(MountedFilePath) && MountedFilePath != "*";
        public bool IsBusy => _activityTimer > 0f;

        private int _lastIoCount = -1;
        private float _activityTimer;
        private AudioSource _whisperSource;
        private Renderer _vacuumColumnGlow;

        private void Awake()
        {
            _whisperSource = MainframeAudioSynth.CreateSpatialLoop(gameObject, MainframeAudioSynth.TapeWhisper, 0.09f, 6f);
            RemoveLegacyReelCovers();
            EnsureVacuumColumnGlow();
        }

        private void RemoveLegacyReelCovers()
        {
            if (UpperReel != null)
            {
                Destroy(UpperReel.gameObject);
                UpperReel = null;
            }
            if (LowerReel != null)
            {
                Destroy(LowerReel.gameObject);
                LowerReel = null;
            }
            if (VisualRoot != null)
            {
                var u = VisualRoot.Find("UpperTapeReel");
                if (u != null) Destroy(u.gameObject);
                var l = VisualRoot.Find("LowerTapeReel");
                if (l != null) Destroy(l.gameObject);
            }
        }

        private void EnsureVacuumColumnGlow()
        {
            if (_vacuumColumnGlow != null || VisualRoot == null) return;
            var existing = VisualRoot.Find("VacuumColumnGlowStrip");
            if (existing != null)
            {
                _vacuumColumnGlow = existing.GetComponent<Renderer>();
                return;
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "VacuumColumnGlowStrip";
            go.transform.SetParent(VisualRoot, false);
            go.transform.localPosition = new Vector3(0f, 0.72f, 0.396f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            go.transform.localScale = new Vector3(0.56f, 0.52f, 1f);
            Destroy(go.GetComponent<Collider>());

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3000;
            mat.SetColor("_BaseColor", new Color(0.20f, 0.55f, 0.85f, 0.0f));
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _vacuumColumnGlow = r;
        }

        protected override Vector3 DymoLabelLocalPosition => new Vector3(0.18f, 1.79f, 0.402f);
        protected override string DymoLabelText => $"{CuuAddress}  {(string.IsNullOrWhiteSpace(DeviceModel) ? "3420" : DeviceModel)}";

        public override string StatusSummary => HasTapeMounted
            ? $"{(IsBusy ? "ACTIVE I/O" : "Ready")} • Mounted: {System.IO.Path.GetFileName(MountedFilePath)}"
            : "Empty • Ready to mount .aws / .het tape";

        public override void BindHerculesDevice(Core.HerculesDeviceInfo info)
        {
            base.BindHerculesDevice(info);
            if (info != null)
            {
                if (_lastIoCount >= 0 && info.IoCount > _lastIoCount)
                    TriggerActivity(2.4f);
                _lastIoCount = info.IoCount;
                SetMountedTape(info.HasMediaMounted ? info.AttachedResource : "");
            }
        }

        public void UpdateLiveTelemetry(Core.HerculesDeviceInfo info)
        {
            if (info == null) return;
            BoundDeviceInfo = info;
            if (_lastIoCount >= 0 && info.IoCount > _lastIoCount)
                TriggerActivity(2.4f);
            _lastIoCount = info.IoCount;

            string newPath = info.HasMediaMounted ? info.AttachedResource : "";
            if (newPath != MountedFilePath)
                SetMountedTape(newPath);
        }

        public void TriggerActivity(float durationSeconds = 2.4f)
        {
            _activityTimer = Mathf.Max(_activityTimer, durationSeconds);
        }

        public void SetMountedTape(string path)
        {
            bool changed = MountedFilePath != (path ?? "");
            MountedFilePath = path ?? "";
            if (changed && HasTapeMounted)
                TriggerActivity(1.8f); // Initial load-point spin!
            UpdateLed();
        }

        private void Update()
        {
            bool wasBusy = _activityTimer > 0f;
            if (_activityTimer > 0f)
                _activityTimer -= Time.deltaTime;

            float speed = _activityTimer > 0f ? ActiveReelSpinSpeed : (HasTapeMounted ? IdleReelSpinSpeed : 0f);
            if (speed > 0.01f)
            {
                float delta = speed * Time.deltaTime;
                if (UpperReel != null) UpperReel.Rotate(Vector3.forward, delta, Space.Self);
                if (LowerReel != null) LowerReel.Rotate(Vector3.forward, -delta * 0.88f, Space.Self);
            }

            if (wasBusy != (_activityTimer > 0f) || _activityTimer > 0f)
                UpdateLed();

            if (_whisperSource != null)
            {
                float targetVol = _activityTimer > 0f ? 0.09f : 0f;
                if (targetVol > 0f && !_whisperSource.isPlaying) _whisperSource.Play();
                _whisperSource.volume = Mathf.MoveTowards(_whisperSource.volume, targetVol, Time.deltaTime * 1.5f);
                if (_whisperSource.volume <= 0.001f && _whisperSource.isPlaying) _whisperSource.Stop();
            }
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock _ledMpb;

        private void UpdateLed()
        {
            if (ReadyLedRenderer == null)
                return;

            Color c;
            float intensity;
            if (_activityTimer > 0f)
            {
                bool flash = (Time.time * 10f) % 1f < 0.6f;
                c = flash ? new Color(0.25f, 1.0f, 0.45f) : new Color(0.10f, 0.55f, 0.22f);
                intensity = flash ? 2.8f : 1.0f;
            }
            else if (HasTapeMounted)
            {
                c = new Color(0.15f, 0.90f, 0.35f);
                intensity = 1.8f;
            }
            else
            {
                c = new Color(0.95f, 0.65f, 0.1f);
                intensity = 1.2f;
            }

            if (_ledMpb == null) _ledMpb = new MaterialPropertyBlock();
            ReadyLedRenderer.GetPropertyBlock(_ledMpb);
            _ledMpb.SetColor(BaseColorId, c);
            _ledMpb.SetColor(EmissionColorId, c * intensity);
            ReadyLedRenderer.SetPropertyBlock(_ledMpb);

            if (_vacuumColumnGlow != null)
            {
                float alpha = _activityTimer > 0f ? 0.22f : (HasTapeMounted ? 0.10f : 0.0f);
                Color glow = _activityTimer > 0f ? new Color(0.25f, 0.85f, 1.0f) : new Color(0.18f, 0.55f, 0.85f);
                _vacuumColumnGlow.GetPropertyBlock(_ledMpb);
                _ledMpb.SetColor(BaseColorId, new Color(glow.r, glow.g, glow.b, alpha));
                _ledMpb.SetColor(EmissionColorId, glow * (alpha * 2.4f));
                _vacuumColumnGlow.SetPropertyBlock(_ledMpb);
            }
        }
    }
}
