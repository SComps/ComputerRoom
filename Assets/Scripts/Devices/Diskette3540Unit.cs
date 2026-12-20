using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// IBM 3540 Diskette Input/Output Unit (8-inch Diskette 1 drive).
    /// Automatically spawned when Hercules reports a 3540 device in `devlist`,
    /// supporting live I/O telemetry, mounted diskette visualization, 8-inch drive
    /// seek audio, and interactive `devinit` mount/eject from the UI panel.
    /// </summary>
    public class Diskette3540Unit : BaseDeviceUnit
    {
        [Header("IBM 3540 Diskette I/O Unit")]
        public Renderer ReadyLedRenderer;

        private AudioSource _seekSource;
        private Transform _mountedDiskette;
        private Vector3 _disketteBasePos;
        private Renderer _busyLedRenderer;
        private float _activityTimer;
        private int _lastIoCount = -1;
        private float _readyGlow;
        private float _busyGlow;
        private MaterialPropertyBlock _mpb;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        protected override Vector3 DymoLabelLocalPosition => new Vector3(-0.44f, 0.675f, 0.386f);
        protected override string DymoLabelText => $"{CuuAddress}  3540";

        public bool IsActive => _activityTimer > 0f;
        public bool HasDisketteMounted => BoundDeviceInfo != null && BoundDeviceInfo.HasMediaMounted;

        public override string DisplayName => $"{UnitDisplayName} [{CuuAddress}]";

        public override string StatusSummary
        {
            get
            {
                if (BoundDeviceInfo != null)
                {
                    string media = BoundDeviceInfo.HasMediaMounted
                        ? System.IO.Path.GetFileName(BoundDeviceInfo.AttachedResource.Trim().Trim('"'))
                        : "Empty";
                    string state = IsActive ? "READING/WRITING" : (BoundDeviceInfo.HasMediaMounted ? "Ready" : "Empty");
                    return $"{state} • IBM {DeviceModel} ({media}) • Click to mount/eject 8\" diskette";
                }
                return "IBM 3540 Diskette I/O Unit — Click to mount/eject 8\" diskette";
            }
        }

        private void Awake()
        {
            UnitDisplayName = "IBM 3540 Diskette I/O Unit";
            DeviceModel = "3540";

            _seekSource = gameObject.AddComponent<AudioSource>();
            _seekSource.clip = MainframeAudioSynth.Diskette3540Seek;
            _seekSource.spatialBlend = 0.9f;
            _seekSource.rolloffMode = AudioRolloffMode.Logarithmic;
            _seekSource.minDistance = 1.2f;
            _seekSource.maxDistance = 9f;
            _seekSource.volume = 0.34f;
            _seekSource.playOnAwake = false;
        }

        public void InitializeVisual()
        {
            if (GetComponent<BoxCollider>() == null)
            {
                var col = gameObject.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.54f, 0f);
                col.size = new Vector3(1.28f, 1.08f, 0.82f);
            }

            if (VisualRoot == null)
            {
                var vr = new GameObject("VisualRoot");
                vr.transform.SetParent(transform, false);
                VisualRoot = vr.transform;
            }

            var palette = DeviceMaterialPalette.CreateRuntimeFallback();
            DeviceModelBuilder.Populate3540DisketteVisuals(this, VisualRoot, palette);
            RebindVisualReferences();
            RefreshDymoLabel();
        }

        public void RebindVisualReferences()
        {
            _mountedDiskette = VisualRoot != null ? VisualRoot.Find("MountedDiskette3540") : null;
            if (_mountedDiskette != null)
                _disketteBasePos = _mountedDiskette.localPosition;

            _busyLedRenderer = null;
            if (VisualRoot != null)
            {
                var panel = VisualRoot.Find("OperatorPanel3540");
                if (panel != null)
                {
                    var readyTf = panel.Find("ReadyLed");
                    if (readyTf != null) ReadyLedRenderer = readyTf.GetComponent<Renderer>();
                    var busyTf = panel.Find("BusyLed");
                    if (busyTf != null) _busyLedRenderer = busyTf.GetComponent<Renderer>();
                }
            }
        }

        public override void BindHerculesDevice(HerculesDeviceInfo info)
        {
            UnitDisplayName = "IBM 3540 Diskette I/O Unit";
            base.BindHerculesDevice(info);
            _lastIoCount = info != null ? info.IoCount : -1;
            UpdateDisketteVisibility();
        }

        public void ApplyTelemetryState(HerculesSilentDeviceState st)
        {
            if (st == null || BoundDeviceInfo == null)
                return;

            BoundDeviceInfo.IsOpen = st.IsOpen;
            if (st.IoCount >= 0)
            {
                int nextIo = (int)Mathf.Min(int.MaxValue, st.IoCount);
                if (_lastIoCount >= 0 && nextIo > _lastIoCount)
                    TriggerDisketteActivity();
                _lastIoCount = nextIo;
                BoundDeviceInfo.IoCount = nextIo;
            }

            if (!string.IsNullOrWhiteSpace(st.AssignmentText))
            {
                string s = st.AssignmentText.Trim();
                if (s.StartsWith("\""))
                {
                    int endQ = s.IndexOf('"', 1);
                    if (endQ > 1) s = s.Substring(1, endQ - 1);
                }
                else
                {
                    int sp = s.IndexOf(' ');
                    if (sp > 0) s = s.Substring(0, sp);
                }
                if (!string.IsNullOrWhiteSpace(s))
                    BoundDeviceInfo.AttachedResource = s;
            }

            UpdateDisketteVisibility();
        }

        public void TriggerDisketteActivity()
        {
            _activityTimer = 1.6f;
            if (_seekSource != null && !_seekSource.isPlaying && !RoomAudioMix.Muted)
            {
                _seekSource.volume = 0.34f * RoomAudioMix.PrintersVolume;
                if (_seekSource.volume > 0.001f)
                {
                    _seekSource.pitch = Random.Range(0.96f, 1.05f);
                    _seekSource.Play();
                }
            }
        }

        private void UpdateDisketteVisibility()
        {
            if (_mountedDiskette != null)
                _mountedDiskette.gameObject.SetActive(HasDisketteMounted);
        }

        private void Update()
        {
            if (_activityTimer > 0f)
                _activityTimer = Mathf.Max(0f, _activityTimer - Time.deltaTime);

            UpdateDisketteVisibility();

            if (_mountedDiskette != null && _mountedDiskette.gameObject.activeSelf)
            {
                float jitter = _activityTimer > 0f ? Mathf.Sin(Time.time * 42f) * 0.0025f : 0f;
                _mountedDiskette.localPosition = _disketteBasePos + new Vector3(0f, jitter, 0f);
            }

            bool ready = HasDisketteMounted;
            bool busy = _activityTimer > 0f;
            float dt = Time.deltaTime;
            _readyGlow = Mathf.MoveTowards(_readyGlow, ready ? 1f : 0.10f, dt * 6f);
            _busyGlow  = Mathf.MoveTowards(_busyGlow,  busy  ? 1f : 0.05f, dt * 8f);

            ApplyLampColor(ReadyLedRenderer, new Color(0.18f, 0.85f, 0.42f), _readyGlow);
            ApplyLampColor(_busyLedRenderer, new Color(0.95f, 0.72f, 0.18f), _busyGlow);
        }

        private void ApplyLampColor(Renderer r, Color litColor, float glow)
        {
            if (r == null) return;
            _mpb ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            Color baseCol = Color.Lerp(new Color(0.12f, 0.14f, 0.13f), litColor, Mathf.Clamp01(glow));
            _mpb.SetColor(BaseColorId, baseCol);
            _mpb.SetColor(EmissionColorId, litColor * (glow * 1.4f));
            r.SetPropertyBlock(_mpb);
        }
    }
}
