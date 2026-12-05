using System.Collections.Generic;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    public enum CardUnitRole
    {
        Combined,
        Reader3505,
        Punch3525
    }

    public class CardReaderPunchUnit : BaseDeviceUnit
    {
        [Header("3505 Card Reader / 3525 Card Punch")]
        public CardUnitRole Role = CardUnitRole.Combined;
        public string ReaderCuu = "000C";
        public string PunchCuu = "000D";
        public List<HerculesDeviceInfo> BoundReaders = new List<HerculesDeviceInfo>();
        public List<HerculesDeviceInfo> BoundPunches = new List<HerculesDeviceInfo>();

        protected override Vector3 DymoLabelLocalPosition => new Vector3(-0.44f, 0.675f, 0.405f);

        protected override string DymoLabelText => Role switch
        {
            CardUnitRole.Reader3505 => $"{ReaderCuu}  3505 RDR",
            CardUnitRole.Punch3525 => $"{PunchCuu}  3525 PCH",
            _ => $"RDR {ReaderCuu} / PCH {PunchCuu}"
        };

        public override string DisplayName => Role switch
        {
            CardUnitRole.Reader3505 => $"{UnitDisplayName} [{ReaderCuu}]",
            CardUnitRole.Punch3525 => $"{UnitDisplayName} [{PunchCuu}]",
            _ => $"{UnitDisplayName} [RDR:{ReaderCuu} / PCH:{PunchCuu}]"
        };

        public bool IsFeeding => _feedActivityTimer > 0f;

        public override string StatusSummary => Role switch
        {
            CardUnitRole.Reader3505 => $"{(IsFeeding ? "FEEDING" : "Ready")} • {FormatPrimaryResource(BoundReaders, ReaderCuu)} • Click to load & submit card decks",
            CardUnitRole.Punch3525 => $"{(IsFeeding ? "PUNCHING" : "Ready")} • {FormatPrimaryResource(BoundPunches, PunchCuu)} • Click to inspect punched card output",
            _ => $"{(IsFeeding ? "ACTIVE" : "Ready")} • RDR: {FormatPrimaryResource(BoundReaders, ReaderCuu)} • PCH: {FormatPrimaryResource(BoundPunches, PunchCuu)}"
        };

        private static string FormatPrimaryResource(List<HerculesDeviceInfo> list, string fallbackCuu)
        {
            if (list == null || list.Count == 0)
                return $"CUU {fallbackCuu} (Unbound)";
            var primary = list[0];
            if (primary.IsSockDev)
                return $"{primary.CuuAddress} SockDev :{primary.SockDevPort}";
            if (primary.HasMediaMounted)
                return $"{primary.CuuAddress} Mounted: {System.IO.Path.GetFileName(primary.AttachedResource.Trim().Trim('"'))}";
            return $"{primary.CuuAddress} Empty";
        }

        public void ApplyTelemetryStates(Dictionary<string, HerculesSilentDeviceState> byCuu)
        {
            if (byCuu == null) return;
            SyncDeviceListFromTelemetry(BoundReaders, byCuu);
            SyncDeviceListFromTelemetry(BoundPunches, byCuu);
        }

        private static void SyncDeviceListFromTelemetry(List<HerculesDeviceInfo> list, Dictionary<string, HerculesSilentDeviceState> byCuu)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var dev = list[i];
                if (dev == null || !byCuu.TryGetValue(dev.CuuAddress, out var st))
                    continue;
                dev.IsOpen = st.IsOpen;
                if (st.IoCount >= 0)
                    dev.IoCount = (int)Mathf.Min(int.MaxValue, st.IoCount);
                if (!dev.IsSockDev && !string.IsNullOrWhiteSpace(st.AssignmentText))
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
                        dev.AttachedResource = s;
                }
            }
        }

        private AudioSource _cardSource;
        private float _feedActivityTimer;

        // Classic 1970s incandescent operator-panel status bulbs (POWER, READY, FEED/BUSY)
        private Renderer _readyLamp;
        private Renderer _feedLamp;
        private Renderer _powerLamp;
        private bool _lampsInitialized;
        private float _readyBulbGlow;
        private float _feedBulbGlow;
        private MaterialPropertyBlock _mpb;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _cardSource = gameObject.AddComponent<AudioSource>();
            _cardSource.clip = MainframeAudioSynth.CardFeed;
            _cardSource.spatialBlend = 0.9f;
            _cardSource.volume = 0.30f;
            _cardSource.minDistance = 1.2f;
            _cardSource.maxDistance = 9f;
            _cardSource.playOnAwake = false;
        }

        private void EnsureStatusLamps()
        {
            if (_lampsInitialized || VisualRoot == null)
                return;

            // Locate the compiled p.Led ready lens built by DeviceModelBuilder on 3505 or 3525
            Transform readyTf = VisualRoot.Find("ControlReadyLed");
            Transform lampParent = VisualRoot;
            if (readyTf == null)
            {
                var bezel = VisualRoot.Find("AngledControlBezelPivot");
                if (bezel != null)
                {
                    readyTf = bezel.Find("PunchReadyLed");
                    lampParent = bezel;
                }
            }
            if (readyTf == null)
                return;

            _lampsInitialized = true;
            _readyLamp = readyTf.GetComponent<Renderer>();
            Material ledMat = _readyLamp != null ? _readyLamp.sharedMaterial : null;
            if (ledMat == null)
                return;

            bool is3505 = lampParent == VisualRoot;
            Vector3 bulbScale = new Vector3(0.020f, 0.011f, 0.008f);
            readyTf.localScale = bulbScale;

            Vector3 readyPos, feedPos, powerPos;
            if (is3505)
            {
                // OperatorPanel3505 faces +Z (rot Y=180): +X is texture-left (px 0..180, open bezel),
                // while px 190..450 (local x = +0.21..+0.05) holds the green "3505 CARD READER" LED display.
                // Place all 3 compact incandescent bulbs in the open top-left margin (px 50..140 -> x = +0.295..+0.241).
                readyPos = new Vector3(0.295f, 1.098f, 0.376f);
                feedPos  = new Vector3(0.268f, 1.098f, 0.376f);
                powerPos = new Vector3(0.241f, 1.098f, 0.376f);
            }
            else
            {
                // OperatorPanel3525 faces +Z (rot Y=180): "3525 CARD PUNCH" occupies px 56..300 (+0.115..-0.025).
                // Place the 3 compact bulbs in the open top-right end of the status bar (px 345..450 -> x = -0.055..-0.109).
                readyPos = new Vector3(-0.055f, 0.045f, 0.021f);
                feedPos  = new Vector3(-0.082f, 0.045f, 0.021f);
                powerPos = new Vector3(-0.109f, 0.045f, 0.021f);
            }
            readyTf.localPosition = readyPos;

            var existingFeed = lampParent.Find("CardFeedBulb");
            _feedLamp = existingFeed != null
                ? existingFeed.GetComponent<Renderer>()
                : CreateBulb("CardFeedBulb", lampParent, feedPos, bulbScale, ledMat);
            if (_feedLamp != null) { _feedLamp.transform.localPosition = feedPos; _feedLamp.transform.localScale = bulbScale; }

            var existingPower = lampParent.Find("CardPowerBulb");
            _powerLamp = existingPower != null
                ? existingPower.GetComponent<Renderer>()
                : CreateBulb("CardPowerBulb", lampParent, powerPos, bulbScale, ledMat);
            if (_powerLamp != null) { _powerLamp.transform.localPosition = powerPos; _powerLamp.transform.localScale = bulbScale; }
        }

        private static Renderer CreateBulb(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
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

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_feedActivityTimer > 0f)
                _feedActivityTimer = Mathf.Max(0f, _feedActivityTimer - dt);

            EnsureStatusLamps();
            if (_readyLamp == null)
                return;

            var mgr = RoomDeviceManager.Instance;
            bool connected = mgr == null ||
                             (mgr.LatestSnapshot != null && mgr.LatestSnapshot.Connected) ||
                             (mgr.Client != null && mgr.Client.IsSimulated);
            bool hasBound = Role switch
            {
                CardUnitRole.Reader3505 => BoundReaders != null && BoundReaders.Count > 0,
                CardUnitRole.Punch3525 => BoundPunches != null && BoundPunches.Count > 0,
                _ => (BoundReaders != null && BoundReaders.Count > 0) || (BoundPunches != null && BoundPunches.Count > 0)
            };
            bool isReady = connected && (hasBound || (mgr != null && mgr.Client != null && mgr.Client.IsSimulated));
            bool feedNow = _feedActivityTimer > 0f;
            bool feedPulse = (Time.time * 10f) % 1f < 0.62f;

            _readyBulbGlow = StepIncandescent(_readyBulbGlow, isReady ? 1f : 0f, dt);
            _feedBulbGlow = StepIncandescent(_feedBulbGlow, feedNow ? (feedPulse ? 1f : 0.42f) : 0f, dt);

            // Warm 1970s incandescent tungsten lenses
            ApplyIncandescentBulb(_readyLamp, new Color(0.08f, 0.14f, 0.07f), new Color(0.52f, 0.90f, 0.30f), _readyBulbGlow, 1.85f);
            ApplyIncandescentBulb(_feedLamp,  new Color(0.16f, 0.11f, 0.05f), new Color(1.00f, 0.72f, 0.20f), _feedBulbGlow, 2.15f);
            ApplyIncandescentBulb(_powerLamp, new Color(0.18f, 0.05f, 0.04f), new Color(1.00f, 0.30f, 0.16f), 1.0f, 1.50f);
        }

        private static float StepIncandescent(float current, float target, float dt)
        {
            float rate = target > current ? 18f : 5.5f;
            return Mathf.MoveTowards(current, target, rate * Mathf.Max(0.001f, dt));
        }

        private void ApplyIncandescentBulb(Renderer r, Color offLens, Color litTungsten, float glow01, float emissionScale)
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

        public void PlayCardFeedSound()
        {
            _feedActivityTimer = Mathf.Max(_feedActivityTimer, 1.8f);
            if (_cardSource != null && !RoomAudioMix.Muted)
            {
                _cardSource.volume = 0.30f * RoomAudioMix.PrintersVolume;
                if (_cardSource.volume > 0.001f)
                    _cardSource.Play();
            }
            ComputerRoomCat.StartleIfNappingOn("CARD_2540");
        }
    }
}
