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

        protected override Vector3 DymoLabelLocalPosition => new Vector3(-1.22f, 1.78f, 0.515f);
        protected override string DymoLabelText => $"CPU0  {ActiveArchMode.ToUpperInvariant()}";

        public override string DisplayName => EraProfile != null
            ? $"{EraProfile.DisplayName} ({ActiveArchMode})"
            : $"IBM System/370 ({ActiveArchMode})";

        public override string StatusSummary =>
            IsRunning
                ? $"{(_ioActivityRemaining > 0f || !_isCpuWait ? "ACTIVE" : "WAIT")} • Arch: {ActiveArchMode}" +
                  (string.IsNullOrEmpty(_lastPswText) ? "" : $" • PSW: {_lastPswText}")
                : $"Stopped • Arch: {ActiveArchMode}";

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

        private void Update()
        {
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

            float dt = Time.deltaTime;
            if (_ioActivityRemaining > 0f)
                _ioActivityRemaining = Mathf.Max(0f, _ioActivityRemaining - dt);

            // Subtle MVS timer-interrupt heartbeat (real MVS wakes on 100Hz/1s timer pops even while mostly in Wait)
            _heartbeatTimer -= dt;
            if (_heartbeatTimer <= 0f)
            {
                _heartbeatTimer = Random.Range(0.75f, 1.45f);
                _heartbeatBurst = Random.Range(0.18f, 0.34f);
            }
            if (_heartbeatBurst > 0f)
                _heartbeatBurst = Mathf.Max(0f, _heartbeatBurst - dt);

            bool activeBurst = _ioActivityRemaining > 0f || !_isCpuWait || _anyDeviceBusy;

            // Step through live General Registers (falling back to live Control Registers CR00-CR15 when GRs are zeroed in Wait)
            _regCycleTimer += dt;
            float regStepInterval = activeBurst ? 0.10f : 0.40f;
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

            // Realistic zero-overhead S/370 simulated instruction-address & register-bus shimmer
            // (calm MVS dispatcher/timer activity when idle, brisk execution bursts on real 1.5s telemetry/I/O activity)
            _busTickTimer += dt;
            float busStep = activeBurst ? 0.055f : (_heartbeatBurst > 0f ? 0.085f : 0.16f);
            if (_busTickTimer >= busStep)
            {
                _busTickTimer = 0f;
                uint seed = (uint)(_pswBits ^ (_pswBits >> 32));
                if (seed == 0u) seed = 0x070E1976u;

                if (activeBurst)
                {
                    // Brisk S/370 instruction-fetch & register-bus churn
                    _liveAddrBus = (_liveAddrBus + (uint)Random.Range(2, 24)) & 0x00FFFFFFu;
                    if ((Random.Range(0, 7)) == 0)
                        _liveAddrBus ^= (uint)Random.Range(0x100, 0x3FFF);
                    _liveDataBus = (_liveDataBus << 3) ^ (_liveDataBus >> 5) ^ (_liveAddrBus * 2654435761u) ^ seed;
                }
                else if (_heartbeatBurst > 0f)
                {
                    // Brief MVS 100Hz timer-interrupt / JES2 poll burst
                    _liveAddrBus = (0x00F800u | (uint)Random.Range(0, 0x07FF));
                    _liveDataBus = (_liveDataBus << 1) ^ (uint)Random.Range(0, 0xFFFF) ^ seed;
                }
                else
                {
                    // Calm ambient supervisor/wait bus shimmer (low bits gently ticking, high bits steady)
                    _liveAddrBus = (_liveAddrBus & 0x00FF00u) | ((_liveAddrBus + (uint)Random.Range(2, 10)) & 0x0000FFu);
                    _liveDataBus = (_liveDataBus & 0xFFFF0000u) | (((_liveDataBus ^ 0x00A5u) + (uint)Random.Range(1, 31)) & 0xFFFFu);
                }
            }

            ComputeLampTargets(count, activeBurst);

            for (int i = 0; i < count; i++)
            {
                var r = BlinkenLights[i];
                if (r == null) continue;

                // Incandescent tungsten filament rise (fast) & warm afterglow decay (slightly slower)
                float target = _lampTarget[i] ? 1f : 0f;
                float speed = target > _lampBrightness[i] ? 24f : 8.0f;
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
            uint instrAddr = (pswLo & 0x00FFFFFFu) != 0u ? (pswLo & 0x00FFFFFFu) : _liveAddrBus;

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
                                0 => activeBurst || _heartbeatBurst > 0f,        // SYSTEM active
                                1 => !IsRunning,                                 // MANUAL
                                2 => waitBit && !activeBurst,                    // WAIT
                                3 => probBit || (activeBurst && ((_liveDataBus & 4u) != 0)), // PROBLEM STATE
                                4 => !probBit,                                   // SUPERVISOR STATE
                                5 => ecMode,                                     // EC MODE
                                6 => _anyDeviceBusy || _ioActivityRemaining > 0.4f, // I/O ACTIVE
                                7 => sysMask != 0,                               // INTERRUPTS ENABLED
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
                            byte flagsByte = activeBurst ? (byte)(ilcCcMask ^ (_liveDataBus & 0xFFu)) : ilcCcMask;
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
