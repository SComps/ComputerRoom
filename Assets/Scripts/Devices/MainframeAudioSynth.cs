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
        private static AudioClip _printer3287Line;
        private static AudioClip _tapeWhisper;
        private static AudioClip _cardFeed;
        private static AudioClip _cracBlower;

        public static AudioClip MainframeHum => _mainframeHum ??= BuildMainframeHum();
        public static AudioClip DasdRattle => _dasdRattle ??= BuildDasdRattle();
        public static AudioClip Printer1403 => _printer1403 ??= BuildPrinter1403();
        public static AudioClip Printer1403Line => _printer1403Line ??= BuildPrinter1403Line();
        public static AudioClip Printer3287Line => _printer3287Line ??= BuildPrinter3287Line();
        public static AudioClip TapeWhisper => _tapeWhisper ??= BuildTapeWhisper();
        public static AudioClip CardFeed => _cardFeed ??= BuildCardFeed();
        public static AudioClip CracBlower => _cracBlower ??= BuildCracBlower();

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
            // 4.0 seconds of authentic S/370 chilled blower + 60Hz/120Hz/180Hz transformer hum
            int loopLen = SampleRate * 4;
            int totalLen = loopLen + CrossfadeSamples;
            var raw = new float[totalLen];
            var rng = new System.Random(370);
            float lp = 0f;

            for (int i = 0; i < totalLen; i++)
            {
                float t = (float)i / SampleRate;
                // Integer harmonic cycles align with 60Hz at 48kHz
                float hum = Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.28f
                          + Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.16f
                          + Mathf.Sin(2f * Mathf.PI * 180f * t) * 0.06f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.96f + white * 0.04f; // soft chilled-air fan rumble
                raw[i] = (hum * 0.45f + lp * 0.55f) * 0.5f;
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
            // Authentic disk actuator seek chatter (irregular rapid mechanical thumps)
            int loopLen = SampleRate * 4;
            int totalLen = loopLen + CrossfadeSamples;
            var raw = new float[totalLen];
            var rng = new System.Random(3350);
            float env = 0f;
            float lp = 0f;
            int nextSeek = 400;

            for (int i = 0; i < totalLen; i++)
            {
                if (i >= nextSeek)
                {
                    env = 0.55f + (float)rng.NextDouble() * 0.45f;
                    nextSeek = i + rng.Next(900, 5200); // ~9-50 seeks/sec
                }

                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.75f + white * 0.25f;
                float thump = Mathf.Sin(2f * Mathf.PI * 185f * t) * 0.55f + lp * 0.45f;
                raw[i] = thump * env * 0.75f;
                env *= 0.993f;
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

        private static AudioClip BuildPrinter3287Line()
        {
            // Single IBM 3287 / ProPrinter XL dot-matrix head pass (~230ms: 9-pin buzz sweep + brief platen step)
            int len = Mathf.RoundToInt(SampleRate * 0.23f);
            var data = new float[len];
            var rng = new System.Random(32871);

            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float t = (float)i / SampleRate;
                float env;
                if (u < 0.05f)
                    env = u / 0.05f;
                else if (u < 0.82f)
                    env = 0.85f + 0.15f * Mathf.Sin(u * 48f); // dot-matrix character density modulation
                else if (u < 0.90f)
                    env = (0.90f - u) / 0.08f * 0.6f;
                else
                    env = 0.28f * Mathf.Sin(((u - 0.90f) / 0.10f) * Mathf.PI); // line-feed stepper tick

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // High-pitched 9-pin solenoid buzz (~1.1kHz + ~2.3kHz + crisp needle noise)
                float pins = Mathf.Sin(2f * Mathf.PI * 1140f * t) * 0.35f
                           + Mathf.Sin(2f * Mathf.PI * 2280f * t) * 0.25f
                           + Mathf.Sin(2f * Mathf.PI * 360f * t) * 0.12f
                           + white * 0.28f;
                data[i] = pins * env * 0.58f;
            }

            var clip = AudioClip.Create("Printer3287Line", len, 1, SampleRate, false);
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
            // Soft chilled-air CRAC plenum blower rush (low-passed pink-ish airflow + subtle 60Hz fan motor)
            int loopLen = SampleRate * 4;
            int totalLen = loopLen + CrossfadeSamples;
            var raw = new float[totalLen];
            var rng = new System.Random(1974);
            float lp1 = 0f, lp2 = 0f;

            for (int i = 0; i < totalLen; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = lp1 * 0.94f + white * 0.06f;
                lp2 = lp2 * 0.97f + lp1 * 0.03f;
                float fan = Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.08f
                          + Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.04f;
                raw[i] = (lp2 * 2.2f + lp1 * 0.35f + fan) * 0.45f;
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
    }
}
