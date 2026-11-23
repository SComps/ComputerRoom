using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Procedural 3D audio synthesizer for classic IBM mainframe hardware
    /// (zero external audio asset dependencies; works identically on Windows and Linux).
    /// </summary>
    public static class MainframeAudioSynth
    {
        private const int SampleRate = 22050;

        private static AudioClip _mainframeHum;
        private static AudioClip _dasdRattle;
        private static AudioClip _printer1403;
        private static AudioClip _tapeWhisper;
        private static AudioClip _cardFeed;

        public static AudioClip MainframeHum => _mainframeHum ??= BuildMainframeHum();
        public static AudioClip DasdRattle => _dasdRattle ??= BuildDasdRattle();
        public static AudioClip Printer1403 => _printer1403 ??= BuildPrinter1403();
        public static AudioClip TapeWhisper => _tapeWhisper ??= BuildTapeWhisper();
        public static AudioClip CardFeed => _cardFeed ??= BuildCardFeed();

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

        private static AudioClip BuildMainframeHum()
        {
            int len = SampleRate * 2;
            var data = new float[len];
            var rng = new System.Random(370);
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float hum = Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.28f
                          + Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.16f
                          + Mathf.Sin(2f * Mathf.PI * 180f * t) * 0.06f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.94f + white * 0.06f; // soft chilled-air fan rumble
                data[i] = (hum * 0.45f + lp * 0.55f) * 0.5f;
            }

            var clip = AudioClip.Create("MainframeHum", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildDasdRattle()
        {
            // Authentic disk actuator seek chatter (irregular rapid mechanical thumps)
            int len = SampleRate * 2;
            var data = new float[len];
            var rng = new System.Random(3350);
            float env = 0f;
            float lp = 0f;
            int nextSeek = 400;

            for (int i = 0; i < len; i++)
            {
                if (i >= nextSeek)
                {
                    env = 0.55f + (float)rng.NextDouble() * 0.45f;
                    nextSeek = i + rng.Next(450, 2600); // ~8-45 seeks/sec
                }

                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.72f + white * 0.28f;
                float thump = Mathf.Sin(2f * Mathf.PI * 185f * t) * 0.55f + lp * 0.45f;
                data[i] = thump * env * 0.75f;
                env *= 0.985f;
            }

            var clip = AudioClip.Create("DasdRattle", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildPrinter1403()
        {
            // Classic IBM 1403 Model N1 1100-LPM chain-printer percussive hammer cadence
            int len = SampleRate * 2;
            var data = new float[len];
            var rng = new System.Random(1403);
            int lineSamples = SampleRate / 16; // ~16 lines/sec rhythm

            for (int i = 0; i < len; i++)
            {
                int inLine = i % lineSamples;
                float burst = inLine < (lineSamples * 0.62f) ? 1.0f : 0.15f;
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hammer = Mathf.Sin(2f * Mathf.PI * 420f * t) * 0.35f
                             + Mathf.Sin(2f * Mathf.PI * 980f * t) * 0.25f
                             + white * 0.40f;
                data[i] = hammer * burst * 0.65f;
            }

            var clip = AudioClip.Create("Printer1403", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildTapeWhisper()
        {
            // Very soft, whispery vacuum-column air & reel motion
            int len = SampleRate * 2;
            var data = new float[len];
            var rng = new System.Random(3420);
            float lp = 0f;
            float prev = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.80f + white * 0.20f;
                float bp = lp - prev * 0.65f; // gentle airy hiss
                prev = lp;
                float whirr = Mathf.Sin(2f * Mathf.PI * 240f * t) * 0.08f;
                data[i] = (bp * 0.6f + whirr) * 0.45f;
            }

            var clip = AudioClip.Create("TapeWhisper", len, 1, SampleRate, false);
            clip.SetData(data, 0);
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
                float env = inCard < 220 ? (1f - inCard / 220f) : 0.05f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                data[i] = white * env * 0.65f;
            }

            var clip = AudioClip.Create("CardFeed", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
