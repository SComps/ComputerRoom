using System.Collections.Generic;
using ComputerRoom.Core;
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

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private MaterialPropertyBlock _mpb;
        private float[] _lampBrightness;
        private bool[] _lampTarget;
        private bool _emissionKeywordEnsured;

        private string _lastPswText = "";
        private ulong _pswBits = 0x070E000000000000UL;
        private bool _isCpuWait = true;
        private bool _anyDeviceBusy;
        private float _ioActivityRemaining;
        private bool _hasLiveRates;
        private float _mipsRate;
        private int _siosRate;
        private int _cpuPercent;
        private float _cpuLoad01;
        private float _ioLoad01;
        private readonly uint[] _generalRegisters = new uint[16];
        private readonly uint[] _controlRegisters = new uint[16];
        private int _displayRegIndex;
        private float _regCycleTimer;
        private float _busTickTimer;
        private uint _liveAddrBus = 0x00F820u;
        private uint _liveDataBus = 0xC080EC40u;
        private float _heartbeatTimer;
        private float _heartbeatBurst;
        private AudioSource _humSource;
        private GameObject _zEnterpriseVisualRoot;
        private List<Renderer> _zGreenBarRenderers;
        private float _zLedAccum;
        public bool IsModernZEnterprise { get; private set; }

        public void SetModernZEnterpriseVisual(bool useZEnterprise)
        {
            if (IsModernZEnterprise == useZEnterprise && (!useZEnterprise || _zEnterpriseVisualRoot != null))
                return;

            IsModernZEnterprise = useZEnterprise;
            if (useZEnterprise && _zEnterpriseVisualRoot == null)
            {
                _zEnterpriseVisualRoot = ModernZModelBuilder.BuildZEnterpriseVisual(transform, out _zGreenBarRenderers);
            }

            if (VisualRoot != null)
                VisualRoot.gameObject.SetActive(!useZEnterprise);
            if (_zEnterpriseVisualRoot != null)
                _zEnterpriseVisualRoot.SetActive(useZEnterprise);

            RefreshDymoLabel();
        }

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _humSource = MainframeAudioSynth.CreateSpatialLoop(gameObject, MainframeAudioSynth.MainframeHum, 0.14f, 14f);
            ApplyAmbientFanVolume();
            _humSource.Play();
            RoomAudioMix.MixChanged += ApplyAmbientFanVolume;
        }

        private void OnDestroy()
        {
            RoomAudioMix.MixChanged -= ApplyAmbientFanVolume;
        }

        private void ApplyAmbientFanVolume()
        {
            if (_humSource != null)
                _humSource.volume = 0.12f * RoomAudioMix.AmbientFansVolume;
        }

        protected override Vector3 DymoLabelLocalPosition => IsModernZEnterprise
            ? new Vector3(-0.49f, 1.84f, 0.666f)
            : new Vector3(-1.22f, 1.78f, 0.515f);
        protected override string DymoLabelText => IsModernZEnterprise
            ? $"zEC12  {ActiveArchMode.ToUpperInvariant()}"
            : $"CPU0  {ActiveArchMode.ToUpperInvariant()}";

        public override string DisplayName => IsModernZEnterprise
            ? $"IBM zEnterprise ({ActiveArchMode})"
            : (EraProfile != null
                ? $"{EraProfile.DisplayName} ({ActiveArchMode})"
                : $"IBM System/370 ({ActiveArchMode})");

        public override string StatusSummary =>
            IsRunning
                ? $"{(_cpuLoad01 > 0.14f || _ioActivityRemaining > 0f || !_isCpuWait ? "ACTIVE" : "WAIT")} • Arch: {ActiveArchMode}" +
                  (_hasLiveRates ? $" • {_mipsRate:F2} MIPS • {_siosRate} SIO/s" : "") +
                  (string.IsNullOrEmpty(_lastPswText) ? "" : $" • PSW: {_lastPswText}")
                : $"Stopped • Arch: {ActiveArchMode}";

        public void ReportLiveRates(float mipsRate, int siosRate, int cpuPercent, bool hasRates)
        {
            _hasLiveRates = hasRates;
            if (!hasRates) return;
            _mipsRate = Mathf.Max(0f, mipsRate);
            _siosRate = Mathf.Max(0, siosRate);
            _cpuPercent = Mathf.Clamp(cpuPercent, 0, 100);
            if (_siosRate > 0)
                _ioActivityRemaining = Mathf.Max(_ioActivityRemaining, 1.4f);
        }

        public void ReportSilentPsw(string pswText, ulong pswBits, bool isCpuWait, bool anyDeviceBusy)
        {
            bool pswChanged = !string.IsNullOrEmpty(pswText) && pswText != _lastPswText;
            _lastPswText = pswText ?? "";
            _pswBits = pswBits;
            _isCpuWait = isCpuWait;
            _anyDeviceBusy = anyDeviceBusy;

            if (pswChanged || !isCpuWait || anyDeviceBusy)
                _ioActivityRemaining = 2.6f;
        }

        public void ReportCpuRegisters(HerculesCpuRegisterSnapshot snap, bool anyDeviceBusy)
        {
            if (snap == null || !snap.Success)
                return;

            bool changed = snap.PswBits != _pswBits;
            if (snap.GeneralRegisters != null)
            {
                int count = Mathf.Min(16, snap.GeneralRegisters.Length);
                for (int i = 0; i < count; i++)
                {
                    if (_generalRegisters[i] != snap.GeneralRegisters[i])
                    {
                        _generalRegisters[i] = snap.GeneralRegisters[i];
                        changed = true;
                    }
                }
            }

            if (snap.ControlRegisters != null)
            {
                int count = Mathf.Min(16, snap.ControlRegisters.Length);
                for (int i = 0; i < count; i++)
                {
                    if (_controlRegisters[i] != snap.ControlRegisters[i])
                    {
                        _controlRegisters[i] = snap.ControlRegisters[i];
                        changed = true;
                    }
                }
            }

            _lastPswText = snap.PswText ?? "";
            _pswBits = snap.PswBits;
            _isCpuWait = snap.IsCpuWait;
            _anyDeviceBusy = anyDeviceBusy;

            if (changed || !snap.IsCpuWait || anyDeviceBusy)
            {
                _ioActivityRemaining = 2.6f;
                uint ia = (uint)(snap.PswBits & 0x00FFFFFFUL);
                if (ia != 0u) _liveAddrBus = ia;
            }
        }

        private void UpdateLoadFactors(float dt)
        {
            float targetCpu;
            float targetIo;
            if (_hasLiveRates)
            {
                // Logarithmic MIPS curve: 0.05 MIPS -> ~0.04, 0.5 MIPS -> ~0.24, 3 MIPS -> ~0.64, 15+ MIPS -> ~0.95+
                float mipsNorm = Mathf.Clamp01(Mathf.Log10(1f + _mipsRate * 2.5f) / 1.45f);
                float pctNorm = _cpuPercent / 100f;
                targetCpu = _cpuPercent > 0 ? Mathf.Max(pctNorm, mipsNorm * 0.85f) : mipsNorm;
                if (!_isCpuWait)
                    targetCpu = Mathf.Max(targetCpu, 0.35f);
                targetIo = Mathf.Clamp01(Mathf.Log10(1f + _siosRate * 0.6f) / 1.85f);
                if (_anyDeviceBusy)
                    targetIo = Mathf.Max(targetIo, 0.40f);
            }
            else
            {
                bool busy = _ioActivityRemaining > 0f || !_isCpuWait || _anyDeviceBusy;
                targetCpu = busy ? 0.50f : 0.04f;
                targetIo = (_anyDeviceBusy || _ioActivityRemaining > 0.4f) ? 0.45f : 0.0f;
            }

            _cpuLoad01 = Mathf.Lerp(_cpuLoad01, IsRunning ? targetCpu : 0f, dt * 3.5f);
            _ioLoad01 = Mathf.Lerp(_ioLoad01, IsRunning ? targetIo : 0f, dt * 4.5f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_ioActivityRemaining > 0f)
                _ioActivityRemaining = Mathf.Max(0f, _ioActivityRemaining - dt);

            UpdateLoadFactors(dt);

            if (IsModernZEnterprise && _zGreenBarRenderers != null && _zGreenBarRenderers.Count > 0)
            {
                _zLedAccum += dt;
                if (_zLedAccum < 0.033f)
                    return;
                _zLedAccum = 0f;

                if (_mpb == null) _mpb = new MaterialPropertyBlock();

                // Drive the 10 vertical green light-bar segments as a live CPU load meter in 10% increments
                // (bottom segment = 1-10%, ..., top segment = 91-100%, with 1 calm idle segment lit when running).
                int segCount = _zGreenBarRenderers.Count;
                float effectiveCpuPct = _hasLiveRates
                    ? (_cpuPercent > 0 ? _cpuPercent : _cpuLoad01 * 100f)
                    : (_cpuLoad01 * 100f);
                int litSegments = IsRunning
                    ? Mathf.Clamp(Mathf.CeilToInt(effectiveCpuPct / (100f / segCount)), 1, segCount)
                    : 0;

                float t = Time.time;
                float pulseSpeed = Mathf.Lerp(2.2f, 7.5f, _cpuLoad01);
                Color litColor;
                Color dimGlass;
                if (effectiveCpuPct >= 75f)
                {
                    // Realistic crimson-red high-load LED tone (>= 75%)
                    litColor = new Color(0.96f, 0.16f, 0.12f);
                    dimGlass = new Color(0.14f, 0.03f, 0.02f);
                }
                else if (effectiveCpuPct >= 40f)
                {
                    // Realistic amber-yellow moderate-load LED tone (40%..74%)
                    litColor = new Color(0.96f, 0.76f, 0.12f);
                    dimGlass = new Color(0.13f, 0.10f, 0.02f);
                }
                else
                {
                    // Realistic IBM Z emerald-green normal-load LED tone (< 40%)
                    litColor = new Color(0.14f, 0.92f, 0.30f);
                    dimGlass = new Color(0.03f, 0.12f, 0.05f);
                }
                Color haltedAmber = new Color(0.45f, 0.35f, 0.12f);

                for (int i = 0; i < segCount; i++)
                {
                    var r = _zGreenBarRenderers[i];
                    if (r == null) continue;

                    Color c;
                    float intensity;
                    if (!IsRunning)
                    {
                        c = haltedAmber;
                        intensity = 0.22f;
                    }
                    else if (i < litSegments)
                    {
                        bool isTopActive = (i == litSegments - 1);
                        float shimmer = isTopActive
                            ? (0.78f + 0.22f * Mathf.Sin(t * pulseSpeed))
                            : (0.92f + 0.08f * Mathf.Sin(t * 2.4f - i * 0.45f));
                        c = litColor;
                        intensity = (isTopActive ? 2.85f : 2.15f) * shimmer;
                    }
                    else
                    {
                        c = dimGlass;
                        intensity = 0.06f;
                    }

                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(BaseColorId, c);
                    _mpb.SetColor(EmissionColorId, c * intensity);
                    r.SetPropertyBlock(_mpb);
                }
                return;
            }

            if (BlinkenLights == null || BlinkenLights.Count == 0)
                return;

            int count = BlinkenLights.Count;
            if (_lampBrightness == null || _lampBrightness.Length != count)
            {
                _lampBrightness = new float[count];
                _lampTarget = new bool[count];
                _emissionKeywordEnsured = false;
            }
            if (_mpb == null)
                _mpb = new MaterialPropertyBlock();

            if (!_emissionKeywordEnsured)
            {
                _emissionKeywordEnsured = true;
                for (int i = 0; i < count; i++)
                {
                    var r = BlinkenLights[i];
                    if (r != null && r.sharedMaterial != null)
                        r.sharedMaterial.EnableKeyword("_EMISSION");
                }
            }

            // Subtle MVS timer-interrupt heartbeat (real MVS wakes on 100Hz/1s timer pops even while mostly in Wait)
            _heartbeatTimer -= dt;
            if (_heartbeatTimer <= 0f)
            {
                _heartbeatTimer = Random.Range(0.75f, 1.45f);
                _heartbeatBurst = Random.Range(0.18f, 0.34f);
            }
            if (_heartbeatBurst > 0f)
                _heartbeatBurst = Mathf.Max(0f, _heartbeatBurst - dt);

            bool activeBurst = _cpuLoad01 > 0.16f || _ioLoad01 > 0.22f || _ioActivityRemaining > 0f || !_isCpuWait || _anyDeviceBusy;

            // Step through live General Registers (falling back to Control Registers CR00-CR15 when GRs are zeroed in Wait)
            // Cycle rate scales continuously with live CPU MIPS/load!
            _regCycleTimer += dt;
            float regStepInterval = Mathf.Lerp(0.48f, 0.055f, _cpuLoad01);
            if (_regCycleTimer >= regStepInterval)
            {
                _regCycleTimer = 0f;
                int nextIdx = (_displayRegIndex + 1) & 15;
                for (int tries = 0; tries < 16; tries++)
                {
                    int candidate = (nextIdx + tries) & 15;
                    if (_generalRegisters[candidate] != 0u || _controlRegisters[candidate] != 0u)
                    {
                        nextIdx = candidate;
                        break;
                    }
                }
                _displayRegIndex = nextIdx;
            }

            // MIPS-proportional S/370 instruction-address & register-bus shimmer:
            // calm wait tick at ~0 MIPS -> brisk execution dance at 1-5 MIPS -> rapid full-width churn under heavy load!
            _busTickTimer += dt;
            float busStep = _heartbeatBurst > 0f && _cpuLoad01 < 0.15f
                ? 0.085f
                : Mathf.Lerp(0.24f, 0.026f, _cpuLoad01);
            if (_busTickTimer >= busStep)
            {
                _busTickTimer = 0f;
                uint seed = (uint)(_pswBits ^ (_pswBits >> 32));
                if (seed == 0u) seed = 0x070E1976u;

                uint liveReg = _generalRegisters[_displayRegIndex] != 0u
                    ? _generalRegisters[_displayRegIndex]
                    : _controlRegisters[_displayRegIndex];

                if (_cpuLoad01 >= 0.45f)
                {
                    // Heavy compute / job crunch: rapid full-width instruction fetch, branch jumps & register churn
                    _liveAddrBus = (_liveAddrBus + (uint)Random.Range(4, 64)) & 0x00FFFFFFu;
                    if (Random.Range(0, 4) == 0)
                        _liveAddrBus ^= (uint)Random.Range(0x200, 0xFFFF);
                    _liveDataBus = ((_liveDataBus << 5) ^ (_liveDataBus >> 3) ^ (_liveAddrBus * 2654435761u) ^ liveReg ^ seed);
                }
                else if (activeBurst)
                {
                    // Light-to-moderate S/370 workload (TSO / JES2 / I/O): moderate fetch & real register blend
                    _liveAddrBus = (_liveAddrBus + (uint)Random.Range(2, 20)) & 0x00FFFFFFu;
                    if (Random.Range(0, 8) == 0)
                        _liveAddrBus ^= (uint)Random.Range(0x80, 0x1FFF);
                    _liveDataBus = liveReg != 0u
                        ? (liveReg ^ ((_liveAddrBus & 0xFFu) * 0x0101u))
                        : ((_liveDataBus << 3) ^ (_liveDataBus >> 5) ^ _liveAddrBus ^ seed);
                }
                else if (_heartbeatBurst > 0f)
                {
                    // Brief MVS 100Hz timer-interrupt / JES2 poll burst
                    _liveAddrBus = (0x00F800u | (uint)Random.Range(0, 0x07FF));
                    _liveDataBus = (liveReg != 0u ? liveReg : _liveDataBus) ^ (uint)Random.Range(0, 0x0FFF);
                }
                else
                {
                    // Calm ambient Wait state: high bits steady, only lowest byte gently ticking
                    _liveAddrBus = (_liveAddrBus & 0x00FF00u) | ((_liveAddrBus + (uint)Random.Range(2, 8)) & 0x0000FFu);
                    _liveDataBus = liveReg != 0u
                        ? ((liveReg & 0xFFFFFF00u) | ((liveReg + (uint)Random.Range(0, 15)) & 0xFFu))
                        : ((_liveDataBus & 0xFFFF0000u) | (((_liveDataBus ^ 0x00A5u) + (uint)Random.Range(1, 17)) & 0xFFFFu));
                }
            }

            ComputeLampTargets(count, activeBurst);

            for (int i = 0; i < count; i++)
            {
                var r = BlinkenLights[i];
                if (r == null) continue;

                // Incandescent tungsten filament rise (fast) & warm afterglow decay (slightly slower)
                float target = _lampTarget[i] ? 1f : 0f;
                float speed = target > _lampBrightness[i] ? Mathf.Lerp(22f, 34f, _cpuLoad01) : 8.5f;
                _lampBrightness[i] = Mathf.MoveTowards(_lampBrightness[i], target, speed * dt);

                float b = _lampBrightness[i];
                Color litColor = GetLampColor(i);
                Color offColor = new Color(0.09f, 0.095f, 0.105f);
                Color baseCol = Color.Lerp(offColor, litColor, b);
                Color emCol = litColor * (b * b * 2.6f);

                _mpb.SetColor(BaseColorId, baseCol);
                _mpb.SetColor(EmissionColorId, emCol);
                r.SetPropertyBlock(_mpb);
            }
        }

        private void ComputeLampTargets(int count, bool activeBurst)
        {
            uint pswHi = (uint)(_pswBits >> 32);
            uint pswLo = (uint)(_pswBits & 0xFFFFFFFFUL);

            byte sysMask = (byte)((pswHi >> 24) & 0xFFu);        // PSW bits 0..7
            byte keyAndMode = (byte)((pswHi >> 16) & 0xFFu);     // PSW bits 8..15 (Key 4b + EC/MC/W/P)
            byte ilcCcMask = (byte)((pswHi >> 8) & 0xFFu);       // PSW bits 16..23
            bool ecMode = (pswHi & 0x00080000u) != 0;            // PSW bit 12
            bool waitBit = (pswHi & 0x00020000u) != 0;           // PSW bit 14
            bool probBit = (pswHi & 0x00010000u) != 0;           // PSW bit 15
            uint realIa = pswLo & 0x00FFFFFFu;
            uint instrAddr = (_cpuLoad01 > 0.20f || realIa == 0u) ? _liveAddrBus : realIa;

            // On a real S/370, the WAIT lamp's duty cycle is literally (1 - CPU utilization),
            // and I/O ACTIVE flickers proportionally to SIOs/sec!
            bool waitLampOn = _cpuLoad01 < 0.10f
                ? (waitBit && _heartbeatBurst <= 0f)
                : (_cpuLoad01 < 0.55f && waitBit && ((_liveDataBus & 3u) == 0u));
            bool ioLampOn = _ioLoad01 > 0.45f
                || (_ioLoad01 > 0.08f && ((_liveDataBus & 1u) == 0u))
                || _anyDeviceBusy;

            for (int i = 0; i < count; i++)
            {
                if (!IsRunning)
                {
                    _lampTarget[i] = (i == 1); // MANUAL stop lamp only
                    continue;
                }

                int row = i / 16;
                int col = i % 16;

                switch (row)
                {
                    case 0: // Row 0: SYSTEM STATUS (0..7) + PSW SYSTEM MASK (8..15)
                        if (col < 8)
                        {
                            _lampTarget[i] = col switch
                            {
                                0 => _cpuLoad01 > 0.12f || activeBurst || _heartbeatBurst > 0f, // SYSTEM active
                                1 => !IsRunning,                                                // MANUAL
                                2 => waitLampOn,                                                // WAIT (inverse of CPU load)
                                3 => probBit || (_cpuLoad01 > 0.25f && ((_liveDataBus & 4u) != 0)), // PROBLEM STATE
                                4 => !probBit,                                                  // SUPERVISOR STATE
                                5 => ecMode,                                                    // EC MODE
                                6 => ioLampOn,                                                  // I/O ACTIVE (SIO/s driven)
                                7 => sysMask != 0,                                              // INTERRUPTS ENABLED
                                _ => false
                            };
                        }
                        else
                        {
                            int bit = 7 - (col - 8);
                            _lampTarget[i] = ((sysMask >> bit) & 1) != 0;
                        }
                        break;

                    case 1: // Row 1: PSW KEY & MODE (0..7) + PSW ILC/CC/PROG MASK (8..15)
                        if (col < 8)
                        {
                            int bit = 7 - col;
                            _lampTarget[i] = ((keyAndMode >> bit) & 1) != 0;
                        }
                        else
                        {
                            int bit = 7 - (col - 8);
                            byte flagsByte = _cpuLoad01 > 0.12f ? (byte)(ilcCcMask ^ (_liveDataBus & 0xFFu)) : ilcCcMask;
                            _lampTarget[i] = ((flagsByte >> bit) & 1) != 0;
                        }
                        break;

                    case 2: // Row 2: LIVE 24-BIT INSTRUCTION ADDRESS (bits 8..23, MSB left -> LSB right)
                        {
                            int bit = 15 - col;
                            _lampTarget[i] = ((instrAddr >> bit) & 1u) != 0;
                        }
                        break;

                    default: // Row 3: LIVE REGISTER / DATA BUS (GR0-GR15 / CR0-CR15)
                        {
                            uint word16 = ((_liveDataBus >> 16) ^ (_liveDataBus & 0xFFFFu));
                            int bit = 15 - col;
                            _lampTarget[i] = ((word16 >> bit) & 1u) != 0;
                        }
                        break;
                }
            }
        }

        private static Color GetLampColor(int index)
        {
            int row = index / 16;
            int col = index % 16;

            // Classic IBM S/370 incandescent indicator lens palette:
            // Crimson red for MANUAL / I/O ACT, warm amber for WAIT / PROB / address bits, warm incandescent white for status & data
            if (row == 0)
            {
                if (col == 1 || col == 6) return new Color(1.00f, 0.24f, 0.16f); // Red jewel
                if (col == 2 || col == 3) return new Color(1.00f, 0.72f, 0.18f); // Warm amber jewel
                return new Color(1.00f, 0.92f, 0.72f);                           // Warm incandescent white
            }
            if (row == 1)
                return col < 4 ? new Color(1.00f, 0.76f, 0.24f) : new Color(1.00f, 0.92f, 0.72f);
            if (row == 2)
                return new Color(1.00f, 0.74f, 0.22f); // Instruction Address: warm S/370 amber
            return new Color(1.00f, 0.90f, 0.68f);     // General Registers: warm incandescent white
        }
    }
}
