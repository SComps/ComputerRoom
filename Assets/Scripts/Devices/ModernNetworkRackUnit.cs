using System.Collections.Generic;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Modern IBM Z data center 42U rack unit representing either:
    ///   - Brocade X6-8 (IBM SAN512B) FICON / Fibre Channel Director, or
    ///   - Cisco Catalyst Ethernet Switch Rack (with Velcro patch management & PDUs).
    /// Drives live animated blinking port LEDs from Hercules QETH/DASD/Tape telemetry.
    /// </summary>
    public class ModernNetworkRackUnit : BaseDeviceUnit
    {
        public bool IsFiconDirector = true;
        public List<HerculesDeviceInfo> BoundNetworkDevices = new List<HerculesDeviceInfo>();
        public int ActiveDasdPaths;
        public int ActiveTapePaths;

        private List<Renderer> _portLedRenderers = new List<Renderer>();
        private MaterialPropertyBlock _mpb;
        private float[] _ledPhase;
        private float[] _ledSpeed;
        private float _trafficBoostTimer;
        private long _lastPacketSum = -1;
        private float _ledTickAccum;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        protected override Vector3 DymoLabelLocalPosition => new Vector3(0f, 1.93f, 0.480f);
        protected override string DymoLabelText => IsFiconDirector ? "SAN512B  FICON" : "LAN  SWITCHES";

        public override string DisplayName => IsFiconDirector
            ? "Brocade X6-8 (IBM SAN512B) FICON Director"
            : "Cisco Catalyst Enterprise Switch Rack";

        public override string StatusSummary
        {
            get
            {
                if (IsFiconDirector)
                    return $"ONLINE • FICON Fabric A • {ActiveDasdPaths} DASD / {ActiveTapePaths} Tape Paths • Click to inspect";

                long tx = 0, rx = 0;
                for (int i = 0; i < BoundNetworkDevices.Count; i++)
                {
                    tx += BoundNetworkDevices[i].TxPackets;
                    rx += BoundNetworkDevices[i].RxPackets;
                }
                return BoundNetworkDevices.Count > 0
                    ? $"ONLINE • {BoundNetworkDevices.Count} QETH/OSA Links (TX {tx:N0} / RX {rx:N0}) • Click to inspect"
                    : "ONLINE • 6x Managed Switches (48-Port GbE / SFP+) • Click to inspect";
            }
        }

        public void InitializeVisual(bool isFiconDirector)
        {
            IsFiconDirector = isFiconDirector;
            if (VisualRoot != null)
                return;

            GameObject vis = isFiconDirector
                ? ModernZModelBuilder.BuildBrocadeFiconRackVisual(transform, out _portLedRenderers)
                : ModernZModelBuilder.BuildCiscoSwitchRackVisual(transform, out _portLedRenderers);

            VisualRoot = vis.transform;
            _mpb = new MaterialPropertyBlock();

            var col = GetComponent<BoxCollider>();
            if (col == null) col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.01f, 0.02f);
            col.size = new Vector3(0.82f, 2.04f, 1.06f);

            int n = _portLedRenderers.Count;
            _ledPhase = new float[n];
            _ledSpeed = new float[n];
            for (int i = 0; i < n; i++)
            {
                _ledPhase[i] = Random.Range(0f, 100f);
                _ledSpeed[i] = Random.Range(4.5f, 16.5f);
            }

            CuuAddress = isFiconDirector ? "FICON" : "QETH";
            DeviceModel = isFiconDirector ? "SAN512B" : "CATALYST";
            RefreshDymoLabel();
        }

        public void UpdateLiveTelemetry(List<HerculesDeviceInfo> netDevices, int dasdCount, int tapeCount, bool ioActivity)
        {
            BoundNetworkDevices = netDevices ?? new List<HerculesDeviceInfo>();
            ActiveDasdPaths = dasdCount;
            ActiveTapePaths = tapeCount;

            long pktSum = 0;
            for (int i = 0; i < BoundNetworkDevices.Count; i++)
                pktSum += BoundNetworkDevices[i].TxPackets + BoundNetworkDevices[i].RxPackets + BoundNetworkDevices[i].IoCount;

            if ((_lastPacketSum >= 0 && pktSum > _lastPacketSum) || ioActivity)
                _trafficBoostTimer = 2.2f;
            _lastPacketSum = pktSum;
        }

        private void Update()
        {
            if (_portLedRenderers == null || _portLedRenderers.Count == 0)
                return;
            if (_mpb == null)
                _mpb = new MaterialPropertyBlock();

            if (_trafficBoostTimer > 0f)
                _trafficBoostTimer = Mathf.Max(0f, _trafficBoostTimer - Time.deltaTime);

            // Throttle dense 35+ switch port LED updates to 20 Hz (cuts GPU PropertyBlock uploads 3-7x)
            _ledTickAccum += Time.deltaTime;
            if (_ledTickAccum < 0.05f)
                return;
            _ledTickAccum = 0f;

            float rateMult = _trafficBoostTimer > 0f ? 2.4f : 1.0f;
            float t = Time.time;

            for (int i = 0; i < _portLedRenderers.Count; i++)
            {
                var r = _portLedRenderers[i];
                if (r == null) continue;

                // Realistic asynchronous link + packet-burst blink pattern
                float wave = Mathf.Sin(t * _ledSpeed[i] * rateMult + _ledPhase[i]);
                float burst = Mathf.Sin(t * (_ledSpeed[i] * 0.37f) + _ledPhase[i] * 1.7f);
                bool activeBlink = wave > (burst > 0.25f ? -0.35f : 0.35f);
                bool amberHit = _trafficBoostTimer > 0f && (i % 5 == 0) && wave > 0.55f;

                Color c;
                float intensity;
                if (amberHit)
                {
                    c = new Color(1.0f, 0.72f, 0.14f);
                    intensity = 2.4f;
                }
                else if (activeBlink)
                {
                    c = new Color(0.18f, 0.96f, 0.36f);
                    intensity = _trafficBoostTimer > 0f ? 2.3f : 1.6f;
                }
                else
                {
                    c = new Color(0.05f, 0.22f, 0.09f);
                    intensity = 0.25f;
                }

                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(EmissionColorId, c * intensity);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
