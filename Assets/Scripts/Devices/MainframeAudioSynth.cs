using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Procedural 3D audio synthesizer for classic IBM mainframe hardware.
    /// Uses 48kHz native sample rate and equal-power loop cross-fading to ensure
    /// zero clicks, zero loop-boundary jitter, and zero sample-rate resampling artifacts.
    /// </summary>
    public static class MainframeAudioSynth
    {
        private const int SampleRate = 48000;
        private const int CrossfadeSamples = 4096; // ~85ms seamless equal-power loop splice

        private static AudioClip _mainframeHum;
        private static AudioClip _dasdRattle;
        private static AudioClip _printer1403;
        private static AudioClip _printer1403Line;
        private static AudioClip _printer3800LaserLoop;
        private static AudioClip _printer3287Line;
        private static AudioClip _printerProprinterLine;
        private static AudioClip _tapeWhisper;
        private static AudioClip _cardFeed;
        private static AudioClip _diskette3540Seek;
        private static AudioClip _cracBlower;
        private static AudioClip _consoleBeep;
        private static AudioClip _criticalAlarmChime;
        private static AudioClip _beamSpringKeyClick;
        private static AudioClip _modelMKeyClick;
        private static AudioClip _lightSwitchClick;

        public static AudioClip MainframeHum => _mainframeHum ??= BuildMainframeHum();
        public static AudioClip DasdRattle => _dasdRattle ??= BuildDasdRattle();
        public static AudioClip Printer1403 => _printer1403 ??= BuildPrinter1403();
        public static AudioClip Printer1403Line => _printer1403Line ??= BuildPrinter1403Line();
        public static AudioClip Printer3800LaserLoop => _printer3800LaserLoop ??= BuildPrinter3800LaserLoop();
        public static AudioClip Printer3287Line => _printer3287Line ??= BuildPrinter3287Line();
        public static AudioClip PrinterProprinterLine => _printerProprinterLine ??= BuildPrinterProprinterLine();
        public static AudioClip TapeWhisper => _tapeWhisper ??= BuildTapeWhisper();
        public static AudioClip CardFeed => _cardFeed ??= BuildCardFeed();
        public static AudioClip Diskette3540Seek => _diskette3540Seek ??= BuildDiskette3540Seek();
        public static AudioClip CracBlower => _cracBlower ??= BuildCracBlower();
        public static AudioClip ConsoleBeep => _consoleBeep ??= BuildConsoleBeep();
        public static AudioClip CriticalAlarmChime => _criticalAlarmChime ??= BuildCriticalAlarmChime();
        public static AudioClip BeamSpringKeyClick => _beamSpringKeyClick ??= BuildBeamSpringKeyClick();
        public static AudioClip ModelMKeyClick => _modelMKeyClick ??= BuildModelMKeyClick();
        public static AudioClip LightSwitchClick => _lightSwitchClick ??= BuildLightSwitchClick();

        public static AudioSource CreateSpatialLoop(GameObject host, AudioClip clip, float maxVolume, float maxDistance = 9f)
        {
            var src = host.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.spatialBlend = 0.9f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 1.2f;
            src.maxDistance = maxDistance;
            src.volume = 0f;
            src.playOnAwake = false;
            return src;
        }

        private static void ApplySeamlessLoop(float[] raw, int loopLen, int xfade)
        {
            for (int i = 0; i < xfade; i++)
            {
                float t = (float)i / xfade;
                // Equal-power crossfade curves (sin^2 + cos^2 = 1, constant acoustic energy)
                float gainHead = Mathf.Sin(t * Mathf.PI * 0.5f);
                float gainTail = Mathf.Cos(t * Mathf.PI * 0.5f);
                raw[i] = raw[i] * gainHead + raw[loopLen + i] * gainTail;
            }
        }

        private static AudioClip BuildMainframeHum()
        {
            // 4.0 seconds of smooth S/370 chilled-air blower + warm 60Hz/120Hz/180Hz transformer hum
            // Uses a 3-pole cascaded lowpass filter so airflow sounds silky with zero static/fizz.
            int loopLen = SampleRate * 4;
            int totalLen = loopLen + CrossfadeSamples;
            var raw = new float[totalLen];
            var rng = new System.Random(370);
            float lp1 = 0f, lp2 = 0f, lp3 = 0f;

            for (int i = 0; i < totalLen; i++)
            {
                float t = (float)i / SampleRate;
                // Integer harmonic cycles align cleanly with 60Hz at 48kHz
                float hum = Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.30f
                          + Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.14f
                          + Mathf.Sin(2f * Mathf.PI * 180f * t) * 0.04f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = lp1 * 0.93f + white * 0.07f;
                lp2 = lp2 * 0.95f + lp1 * 0.05f;
                lp3 = lp3 * 0.97f + lp2 * 0.03f;
                float airflow = lp3 * 3.8f + lp2 * 0.45f;
                raw[i] = Mathf.Clamp((hum * 0.38f + airflow * 0.62f) * 0.55f, -0.95f, 0.95f);
            }

            ApplySeamlessLoop(raw, loopLen, CrossfadeSamples);

            var finalData = new float[loopLen];
            System.Array.Copy(raw, finalData, loopLen);

            var clip = AudioClip.Create("MainframeHum", loopLen, 1, SampleRate, false);
            clip.SetData(finalData, 0);
            return clip;
        }

        private static AudioClip BuildDasdRattle()
        {
            // Authentic muffled IBM 3350/3380 DASD voice-coil seek rattle inside a heavy steel cabinet:
            // soft spindle motor whirr + clustered rapid muffled chug-chug-chug seek bursts (zero sharp pops).
            int loopLen = SampleRate * 4;
            int totalLen = loopLen + CrossfadeSamples;
            var raw = new float[totalLen];
            var rng = new System.Random(3350);
            float lp1 = 0f, lp2 = 0f;
            int stepAge = 999999;
            int stepDur = 1100;
            float stepAmp = 0f;
            float stepFreq = 125f;
            int stepsLeftInBurst = 0;
            int nextStep = 1800;

            for (int i = 0; i < totalLen; i++)
            {
                if (i >= nextStep)
                {
                    if (stepsLeftInBurst <= 0)
                        stepsLeftInBurst = rng.Next(3, 7); // 3-6 rapid seek steps per muffled rattle burst

                    stepAge = 0;
                    stepDur = rng.Next(900, 1650); // ~19-34ms muffled head-carriage chug
                    stepAmp = 0.42f + (float)rng.NextDouble() * 0.32f;
                    stepFreq = 95f + (float)rng.NextDouble() * 55f;
                    stepsLeftInBurst--;

                    // Rapid intra-burst spacing (~38-68ms) for muffled rattle, then a natural pause between bursts
                    nextStep = i + (stepsLeftInBurst > 0 ? rng.Next(1800, 3250) : rng.Next(9000, 22000));
                }

                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = lp1 * 0.91f + white * 0.09f;
                lp2 = lp2 * 0.94f + lp1 * 0.06f;

                // Subtle continuous spindle platter whirr inside cabinet
                float spindle = (Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.07f
                              + Mathf.Sin(2f * Mathf.PI * 180f * t) * 0.03f);

                float rattle = 0f;
                if (stepAge < stepDur)
                {
                    float u = (float)stepAge / stepDur;
                    // Smooth sin^2 envelope (starts & ends at exact 0 -> zero pops/clicks)
                    float env = Mathf.Sin(u * Mathf.PI);
                    env *= env;
                    float localT = (float)stepAge / SampleRate;
                    // Muffled steel-cabinet resonant thud + soft mechanical carriage slide
                    float body = Mathf.Sin(2f * Mathf.PI * stepFreq * localT) * 0.48f
                               + Mathf.Sin(2f * Mathf.PI * (stepFreq * 2.15f) * localT) * 0.22f
                               + lp2 * 2.6f * 0.30f;
                    rattle = body * env * stepAmp * 0.62f;
                    stepAge++;
                }

                raw[i] = Mathf.Clamp(spindle + rattle, -0.9f, 0.9f);
            }

            ApplySeamlessLoop(raw, loopLen, CrossfadeSamples);

            var finalData = new float[loopLen];
            System.Array.Copy(raw, finalData, loopLen);

            var clip = AudioClip.Create("DasdRattle", loopLen, 1, SampleRate, false);
            clip.SetData(finalData, 0);
            return clip;
        }

        private static AudioClip BuildPrinter1403()
        {
            // Classic IBM 1403 Model N1 1100-LPM chain-printer percussive hammer cadence
            int loopLen = SampleRate * 4;
            int totalLen = loopLen + CrossfadeSamples;
            var raw = new float[totalLen];
            var rng = new System.Random(1403);
            int lineSamples = SampleRate / 16; // 3000 samples per line at 48kHz (exact integer!)

            for (int i = 0; i < totalLen; i++)
            {
                int inLine = i % lineSamples;
                float burst = inLine < (lineSamples * 0.62f) ? 1.0f : 0.15f;
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hammer = Mathf.Sin(2f * Mathf.PI * 420f * t) * 0.35f
                             + Mathf.Sin(2f * Mathf.PI * 980f * t) * 0.25f
                             + white * 0.40f;
                raw[i] = hammer * burst * 0.65f;
            }

            ApplySeamlessLoop(raw, loopLen, CrossfadeSamples);

            var finalData = new float[loopLen];
            System.Array.Copy(raw, finalData, loopLen);

            var clip = AudioClip.Create("Printer1403", loopLen, 1, SampleRate, false);
            clip.SetData(finalData, 0);
            return clip;
        }

        private static AudioClip BuildPrinter1403Line()
        {
            // Single crisp IBM 1403 chain-printer line impact (~52ms: hammer strike + quick paper feed tick)
            int len = Mathf.RoundToInt(SampleRate * 0.052f);
            var data = new float[len];
            var rng = new System.Random(14031);

            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float t = (float)i / SampleRate;
                // Sharp attack, quick percussive decay over first 65%, subtle tractor advance click near end
                float env = u < 0.06f ? (u / 0.06f) : Mathf.Exp(-(u - 0.06f) * 6.5f);
                if (u > 0.72f && u < 0.88f)
                    env = Mathf.Max(env, 0.22f * Mathf.Sin(((u - 0.72f) / 0.16f) * Mathf.PI));

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hammer = Mathf.Sin(2f * Mathf.PI * 440f * t) * 0.34f
                             + Mathf.Sin(2f * Mathf.PI * 1020f * t) * 0.24f
                             + white * 0.42f;
                data[i] = hammer * env * 0.72f;
            }

            var clip = AudioClip.Create("Printer1403Line", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildPrinter3800LaserLoop()
        {
            // Authentic IBM 3800 Model 1 electrophotographic laser printing subsystem (2.5s seamless loop):
            // Zero impact hammers — smooth high-speed continuous paper-web rush + fuser cooling blower
            // + photoconductor drum hum + subtle high-speed rotating polygonal laser mirror whine.
            int loopLen = Mathf.RoundToInt(SampleRate * 2.5f);
            int totalLen = loopLen + CrossfadeSamples;
            var raw = new float[totalLen];
            var rng = new System.Random(38001);
            float lp1 = 0f, lp2 = 0f, lp3 = 0f;

            for (int i = 0; i < totalLen; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Silky continuous paper-web airflow & fuser exhaust blower (band-shaped)
                lp1 += 0.14f * (white - lp1);
                lp2 += 0.035f * (lp1 - lp2);
                lp3 += 0.008f * (lp2 - lp3);
                float webRush = (lp1 - lp2) * 0.42f + lp3 * 0.55f;

                // Photoconductor drum / transport motor hum + very soft rotating mirror turbine tone
                float drumHum = Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.11f
                              + Mathf.Sin(2f * Mathf.PI * 180f * t) * 0.06f
                              + Mathf.Sin(2f * Mathf.PI * 1920f * t) * 0.014f;

                raw[i] = Mathf.Clamp((webRush + drumHum) * 0.58f, -0.9f, 0.9f);
            }

            ApplySeamlessLoop(raw, loopLen, CrossfadeSamples);
            var finalData = new float[loopLen];
            System.Array.Copy(raw, finalData, loopLen);

            var clip = AudioClip.Create("Printer3800LaserLoop", loopLen, 1, SampleRate, false);
            clip.SetData(finalData, 0);
            return clip;
        }

        private static AudioClip BuildPrinter3287Line()
        {
            // Authentic IBM 3287 Model 2 (120 CPS bidirectional 7x8 wire-matrix cluster printer, ~550ms per line):
            //   - Heavy 7-wire ballistic solenoid chatter (~880-1040 Hz fundamental + metallic harmonics)
            //   - Realistic word-burst / space-gap cadence across the print line
            //   - Smooth DC-servo carriage sweep whine with acceleration & braking ramp (220->310->240 Hz)
            //   - Heavy cast-aluminum/steel platen resonance + crisp mechanical tractor-feed ratchet at line end
            int len = Mathf.RoundToInt(SampleRate * 0.55f);
            var data = new float[len];
            var rng = new System.Random(32872);

            float phasePin = 0f;
            float phaseCarriage = 0f;
            float phaseBody = 0f;
            float hpPrev = 0f;
            float gateTarget = 1f;
            float gateEnv = 1f;
            int nextGateChange = 0;
            float pinFreq = 940f;

            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;

                // Word-burst & inter-word space modulation across the ~60-character line
                if (i >= nextGateChange)
                {
                    bool isGap = rng.NextDouble() < 0.22;
                    gateTarget = isGap ? 0.08f : (0.74f + (float)rng.NextDouble() * 0.26f);
                    // Slight 7-wire solenoid chord pitch variation depending on pin density per character
                    pinFreq = 870f + (float)rng.NextDouble() * 175f;
                    nextGateChange = i + rng.Next(isGap ? 220 : 520, isGap ? 560 : 1450);
                }
                gateEnv += (gateTarget - gateEnv) * 0.055f;

                float sample = 0f;
                if (u < 0.85f)
                {
                    float passU = u / 0.85f;
                    float sweepEnv = passU < 0.03f ? (passU / 0.03f)
                                   : (passU > 0.94f ? (1f - passU) / 0.06f : 1f);

                    // 7-wire ballistic solenoid pulse train (punchier, deeper than thin consumer 9-pin screech)
                    phasePin += pinFreq / SampleRate;
                    if (phasePin >= 1f) phasePin -= 1f;

                    float pulse = phasePin < 0.26f ? 1f : -0.32f;
                    float harm = Mathf.Sin(2f * Mathf.PI * phasePin) * 0.42f
                               + Mathf.Sin(4f * Mathf.PI * phasePin) * 0.30f
                               + Mathf.Sin(6f * Mathf.PI * phasePin) * 0.20f
                               + Mathf.Sin(8f * Mathf.PI * phasePin) * 0.12f;

                    // Heavy IBM platen/enclosure body resonance (~255 Hz mechanical thrum during impacts)
                    phaseBody += 255f / SampleRate;
                    if (phaseBody >= 1f) phaseBody -= 1f;
                    float bodyThrum = Mathf.Sin(2f * Mathf.PI * phaseBody) * 0.22f;

                    // Bidirectional DC-servo carriage motor whine (accelerates at start, brakes at turnaround)
                    float servoSpeed = passU < 0.08f ? Mathf.Lerp(0.72f, 1.0f, passU / 0.08f)
                                     : (passU > 0.90f ? Mathf.Lerp(1.0f, 0.76f, (passU - 0.90f) / 0.10f) : 1.0f);
                    phaseCarriage += (305f * servoSpeed) / SampleRate;
                    if (phaseCarriage >= 1f) phaseCarriage -= 1f;
                    float carriage = (Mathf.Sin(2f * Mathf.PI * phaseCarriage) * 0.65f + (phaseCarriage * 2f - 1f) * 0.35f) * 0.14f;

                    // Crisp ribbon/paper strike transient
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float hp = white - hpPrev * 0.75f;
                    hpPrev = white;

                    float raw = (pulse * 0.38f + harm * 0.36f + bodyThrum + hp * 0.24f) * gateEnv + carriage;
                    sample = (float)System.Math.Tanh(raw * 1.40) * sweepEnv * 0.56f;
                }
                else if (u >= 0.87f && u < 0.985f)
                {
                    // Mechanical tractor-feed solenoid ratchet advance ("ch-chunk")
                    float fu = (u - 0.87f) / 0.115f;
                    float clickEnv = Mathf.Exp(-fu * 7.5f) * 0.75f + Mathf.Sin(fu * Mathf.PI) * 0.45f;
                    float t = (float)i / SampleRate;
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float ratchet = Mathf.Sin(2f * Mathf.PI * 390f * t) * 0.48f
                                  + Mathf.Sin(2f * Mathf.PI * 780f * t) * 0.28f
                                  + white * 0.32f;
                    sample = ratchet * clickEnv * 0.34f;
                }

                data[i] = sample;
            }

            var clip = AudioClip.Create("Printer3287Line", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildPrinterProprinterLine()
        {
            // Authentic 1985 IBM Proprinter XL 9-pin draft dot-matrix screech (~200 CPS, ~250ms per line):
            // crisp high-pitched 9-pin solenoid buzz (1.2-1.45 kHz + bright harmonics), snappy carriage stepper whine,
            // and quick platen line-feed zip.
            int len = Mathf.RoundToInt(SampleRate * 0.25f);
            var data = new float[len];
            var rng = new System.Random(42029);

            float phasePin = 0f;
            float phaseCarriage = 0f;
            float hpPrev = 0f;
            float gateTarget = 1f;
            float gateEnv = 1f;
            int nextGateChange = 0;
            float pinFreq = 1260f;

            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                if (i >= nextGateChange)
                {
                    bool isGap = rng.NextDouble() < 0.18;
                    gateTarget = isGap ? 0.12f : (0.72f + (float)rng.NextDouble() * 0.28f);
                    pinFreq = 1200f + (float)rng.NextDouble() * 250f;
                    nextGateChange = i + rng.Next(isGap ? 180 : 380, isGap ? 420 : 1020);
                }
                gateEnv += (gateTarget - gateEnv) * 0.048f;

                float sample = 0f;
                if (u < 0.84f)
                {
                    float sweepEnv = u < 0.03f ? (u / 0.03f)
                                   : (u > 0.78f ? (0.84f - u) / 0.06f : 1f);
                    phasePin += pinFreq / SampleRate;
                    if (phasePin >= 1f) phasePin -= 1f;

                    float pulse = phasePin < 0.21f ? 1f : -0.26f;
                    float harm = Mathf.Sin(2f * Mathf.PI * phasePin) * 0.34f
                               + Mathf.Sin(4f * Mathf.PI * phasePin) * 0.30f
                               + Mathf.Sin(6f * Mathf.PI * phasePin) * 0.24f
                               + Mathf.Sin(8f * Mathf.PI * phasePin) * 0.18f;

                    phaseCarriage += 385f / SampleRate;
                    if (phaseCarriage >= 1f) phaseCarriage -= 1f;
                    float carriage = (phaseCarriage * 2f - 1f) * 0.16f;

                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float hp = white - hpPrev * 0.78f;
                    hpPrev = white;

                    float raw = (pulse * 0.42f + harm * 0.38f + hp * 0.26f) * gateEnv + carriage;
                    sample = (float)System.Math.Tanh(raw * 1.45) * sweepEnv * 0.54f;
                }
                else if (u >= 0.87f && u < 0.98f)
                {
                    float fu = (u - 0.87f) / 0.11f;
                    float feedEnv = Mathf.Sin(fu * Mathf.PI);
                    float t = (float)i / SampleRate;
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float stepper = Mathf.Sin(2f * Mathf.PI * 540f * t) * 0.45f
                                  + Mathf.Sin(2f * Mathf.PI * 1080f * t) * 0.25f
                                  + white * 0.30f;
                    sample = stepper * feedEnv * 0.28f;
                }

                data[i] = sample;
            }

            var clip = AudioClip.Create("PrinterProprinterLine", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildConsoleBeep()
        {
            // Authentic IBM 3278/3279 MCS console audible alarm: crisp 1000Hz double-chirp (~210ms)
            int len = Mathf.RoundToInt(SampleRate * 0.22f);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                bool pulse1 = t < 0.085f;
                bool pulse2 = t >= 0.115f && t < 0.205f;
                if (!pulse1 && !pulse2) continue;

                float localT = pulse1 ? t : (t - 0.115f);
                float env = localT < 0.004f ? (localT / 0.004f)
                          : (localT > 0.075f ? Mathf.Max(0f, (0.085f - localT) / 0.010f) : 1f);
                float tone = Mathf.Sin(2f * Mathf.PI * 1020f * t) * 0.72f
                           + Mathf.Sin(2f * Mathf.PI * 2040f * t) * 0.20f;
                data[i] = tone * env * 0.42f;
            }
            var clip = AudioClip.Create("ConsoleBeep", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildCriticalAlarmChime()
        {
            // Distinct two-tone data-center critical alert chime (880Hz -> 660Hz, ~520ms)
            int len = Mathf.RoundToInt(SampleRate * 0.52f);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float freq = t < 0.24f ? 880f : 660f;
                float localT = t < 0.24f ? t : (t - 0.24f);
                float dur = t < 0.24f ? 0.24f : 0.28f;
                float env = localT < 0.006f ? (localT / 0.006f) : Mathf.Exp(-localT * 5.2f);
                if (localT > dur - 0.015f) env *= Mathf.Max(0f, (dur - localT) / 0.015f);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.75f
                           + Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.18f;
                data[i] = tone * env * 0.52f;
            }
            var clip = AudioClip.Create("CriticalAlarmChime", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildTapeWhisper()
        {
            // Very soft, whispery vacuum-column air & reel motion
            int loopLen = SampleRate * 4;
            int totalLen = loopLen + CrossfadeSamples;
            var raw = new float[totalLen];
            var rng = new System.Random(3420);
            float lp = 0f;
            float prev = 0f;

            for (int i = 0; i < totalLen; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.85f + white * 0.15f;
                float bp = lp - prev * 0.65f; // gentle airy hiss
                prev = lp;
                float whirr = Mathf.Sin(2f * Mathf.PI * 240f * t) * 0.08f;
                raw[i] = (bp * 0.6f + whirr) * 0.45f;
            }

            ApplySeamlessLoop(raw, loopLen, CrossfadeSamples);

            var finalData = new float[loopLen];
            System.Array.Copy(raw, finalData, loopLen);

            var clip = AudioClip.Create("TapeWhisper", loopLen, 1, SampleRate, false);
            clip.SetData(finalData, 0);
            return clip;
        }

        private static AudioClip BuildCracBlower()
        {
            // Soft chilled-air CRAC plenum blower rush (3-pole silky airflow + gentle 60Hz/120Hz squirrel-cage blower hum)
            int loopLen = SampleRate * 4;
            int totalLen = loopLen + CrossfadeSamples;
            var raw = new float[totalLen];
            var rng = new System.Random(1974);
            float lp1 = 0f, lp2 = 0f, lp3 = 0f;

            for (int i = 0; i < totalLen; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = lp1 * 0.92f + white * 0.08f;
                lp2 = lp2 * 0.95f + lp1 * 0.05f;
                lp3 = lp3 * 0.975f + lp2 * 0.025f;
                float fan = Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.10f
                          + Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.04f;
                raw[i] = Mathf.Clamp((lp3 * 3.6f + lp2 * 0.55f + fan) * 0.50f, -0.95f, 0.95f);
            }

            ApplySeamlessLoop(raw, loopLen, CrossfadeSamples);
            var finalData = new float[loopLen];
            System.Array.Copy(raw, finalData, loopLen);

            var clip = AudioClip.Create("CracBlower", loopLen, 1, SampleRate, false);
            clip.SetData(finalData, 0);
            return clip;
        }

        private static AudioClip BuildCardFeed()
        {
            // Crisp rapid punch-card feed zip/clack (1.2s burst)
            int len = Mathf.RoundToInt(SampleRate * 1.2f);
            var data = new float[len];
            var rng = new System.Random(2540);
            int cardStep = SampleRate / 18;

            for (int i = 0; i < len; i++)
            {
                int inCard = i % cardStep;
                float env = inCard < 480 ? (1f - inCard / 480f) : 0.04f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                data[i] = white * env * 0.65f;
            }

            var clip = AudioClip.Create("CardFeed", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildBeamSpringKeyClick()
        {
            // Realistic IBM 3278/3279 Beam-Spring + Solenoid mechanical clack (~42ms):
            // Pure percussive broadband transients (NO tonal piezo sine waves):
            //   1) Crisp dry keycap-switch snap (0-4ms)
            //   2) Heavy hollow steel-case solenoid "clack-thock" (3-28ms) with subtle mechanical rebound at 11ms
            int len = Mathf.RoundToInt(SampleRate * 0.042f);
            var data = new float[len];
            var rng = new System.Random(32781);

            float lp1 = 0f, lp2 = 0f, hpPrev = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // High-passed crackle for dry mechanical snap
                float hp = white - hpPrev * 0.86f;
                hpPrev = white;

                // Two-stage low-pass noise for woody/steel chassis thock (no pure pitch!)
                lp1 += (white - lp1) * 0.14f;
                lp2 += (lp1 - lp2) * 0.14f;
                float bodyNoise = lp1 - lp2 * 0.55f;

                // 1) Initial dry beam-spring actuation snap (0..4ms)
                float snapEnv = Mathf.Exp(-t * 950f);
                float snap = hp * snapEnv * 0.72f;

                // 2) Heavy internal solenoid hammer clack (starts at 3ms)
                float ts = t - 0.0030f;
                float solenoid = 0f;
                if (ts > 0f)
                {
                    float attack = ts < 0.0008f ? (ts / 0.0008f) : 1f;
                    float clackEnv = Mathf.Exp(-ts * 195f) * attack;
                    float sharpHit = Mathf.Exp(-ts * 680f) * hp * 0.42f;
                    solenoid = (bodyNoise * 2.2f * clackEnv + sharpHit) * 0.78f;
                }

                // 3) Subtle secondary steel rebound tick at 11.5ms
                float tr = t - 0.0115f;
                float rebound = tr > 0f ? hp * Mathf.Exp(-tr * 820f) * 0.18f : 0f;

                data[i] = (float)System.Math.Tanh((snap + solenoid + rebound) * 1.35);
            }

            var clip = AudioClip.Create("BeamSpringKeyClick", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildModelMKeyClick()
        {
            // Realistic IBM Model M (3472 InfoWindow) buckling-spring mechanical click (~34ms):
            // Pure percussive broadband snap + hollow ABS keycap-on-steel-plate clack (zero piezo tone)
            int len = Mathf.RoundToInt(SampleRate * 0.034f);
            var data = new float[len];
            var rng = new System.Random(34721);

            float lp1 = 0f, lp2 = 0f, hpPrev = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                float hp = white - hpPrev * 0.90f;
                hpPrev = white;

                lp1 += (white - lp1) * 0.22f;
                lp2 += (lp1 - lp2) * 0.18f;
                float plateClack = lp1 - lp2 * 0.70f;

                // Razor-sharp buckling-spring snap (0..2.2ms)
                float snap = hp * Mathf.Exp(-t * 1350f) * 0.82f;

                // Hollow ABS keycap bottom-out on curved steel backplate (starts at 1.8ms)
                float tb = t - 0.0018f;
                float clack = tb > 0f
                    ? (plateClack * 1.95f * Mathf.Exp(-tb * 240f) + hp * Mathf.Exp(-tb * 780f) * 0.28f) * 0.68f
                    : 0f;

                data[i] = (float)System.Math.Tanh((snap + clack) * 1.30);
            }

            var clip = AudioClip.Create("ModelMKeyClick", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildLightSwitchClick()
        {
            // Heavy industrial wall toggle switch mechanical snap (~55ms)
            int len = Mathf.RoundToInt(SampleRate * 0.055f);
            var data = new float[len];
            var rng = new System.Random(11024);

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float click1 = Mathf.Exp(-t * 360f) * (white * 0.65f + Mathf.Sin(2f * Mathf.PI * 1650f * t) * 0.35f);
                float t2 = t - 0.008f;
                float clack2 = t2 > 0f
                    ? Mathf.Exp(-t2 * 180f) * (Mathf.Sin(2f * Mathf.PI * 460f * t2) * 0.60f + white * 0.40f)
                    : 0f;
                data[i] = Mathf.Clamp(click1 * 0.55f + clack2 * 0.65f, -1f, 1f);
            }

            var clip = AudioClip.Create("LightSwitchClick", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildDiskette3540Seek()
        {
            // Authentic IBM 3540 8-inch floppy diskette drive: head-load solenoid clack +
            // 360 RPM spindle hum + crisp track-to-track lead-screw stepper clicks (~0.42s).
            int len = Mathf.RoundToInt(SampleRate * 0.42f);
            var data = new float[len];
            var rng = new System.Random(3540);
            float lp = 0f;
            float[] stepTimes = { 0.012f, 0.085f, 0.145f, 0.215f, 0.285f, 0.345f };

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Min(1f, t / 0.015f) * Mathf.Min(1f, (0.42f - t) / 0.045f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.88f + white * 0.12f;

                // Subtle 360 RPM 8-inch diskette spindle + belt motor whirr
                float motor = (Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.12f +
                               Mathf.Sin(2f * Mathf.PI * 240f * t) * 0.06f +
                               lp * 0.18f) * 0.45f;

                float clicks = 0f;
                for (int s = 0; s < stepTimes.Length; s++)
                {
                    float dt = t - stepTimes[s];
                    if (dt > 0f && dt < 0.030f)
                    {
                        float isSolenoid = (s == 0) ? 1.35f : 0.72f;
                        float freq = (s == 0) ? 310f : 580f;
                        clicks += Mathf.Exp(-dt * (s == 0 ? 150f : 240f)) *
                                  (Mathf.Sin(2f * Mathf.PI * freq * dt) * 0.55f + white * 0.45f) * isSolenoid;
                    }
                }

                data[i] = Mathf.Clamp((motor + clicks * 0.55f) * env, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create("Diskette3540Seek", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
