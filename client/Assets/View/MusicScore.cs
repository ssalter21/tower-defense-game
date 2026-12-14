using System;

namespace View
{
    public enum MusicBed
    {
        Build,
        Watch,
        Sea,
    }

    public static class MusicScore
    {
        public const float Tempo = 80f;

        public const int Bars = 24;

        public const int BeatsPerBar = 4;

        public const float SeaSeconds = 30f;

        public static float BeatSeconds => 60f / Tempo;

        public static float BarSeconds => BeatSeconds * BeatsPerBar;

        public static int LoopSamples => (int)Math.Round(Bars * BarSeconds * Dsp.Rate);

        public static float LoopSeconds => LoopSamples / (float)Dsp.Rate;

        private const float TailSeconds = 8f;

        private static readonly float[][] Chords =
        {
            new[] { 38f, 53f, 57f, 60f, 64f },
            new[] { 43f, 55f, 59f, 62f, 69f },
            new[] { 41f, 57f, 60f, 64f, 65f },
            new[] { 36f, 55f, 62f, 64f, 67f },
            new[] { 45f, 55f, 60f, 64f, 67f },
        };

        private static readonly int[][] Passes =
        {
            new[] { 0, 1, 2, 3 },
            new[] { 0, 1, 2, 3 },
            new[] { 0, 1, 2, 4 },
        };

        public static float[] Render(MusicBed bed)
        {
            switch (bed)
            {
                case MusicBed.Sea:
                    return Sea();
                case MusicBed.Watch:
                    return Bed(true);
                default:
                    return Bed(false);
            }
        }

        public static float[] Bed(bool driven)
        {
            int loop = LoopSamples;
            var x = new float[loop + Dsp.Samples(TailSeconds)];
            float chordSeconds = BarSeconds * 2f;
            var pads = new float[Chords.Length][];
            var basses = new float[Chords.Length][];

            for (int chord = 0; chord < Chords.Length; chord++)
            {
                pads[chord] = Pad(Chords[chord], chordSeconds, (ulong)(chord + 1));
                basses[chord] = Bass(Chords[chord][0], chordSeconds);
            }

            var random = new SynthRandom(driven ? 2027UL : 2026UL);
            var arpRandom = new SynthRandom(77UL);
            int slot = 0;

            for (int pass = 0; pass < Passes.Length; pass++)
            {
                for (int step = 0; step < Passes[pass].Length; step++)
                {
                    int chord = Passes[pass][step];
                    float start = slot * chordSeconds;
                    Dsp.MixAt(x, pads[chord], Dsp.Samples(start), 0.55f);
                    Dsp.MixAt(x, basses[chord], Dsp.Samples(start), driven ? 0.16f : 0.2f);
                    Arpeggio(x, Chords[chord], start, chordSeconds, pass, ref arpRandom);

                    if (driven)
                    {
                        Percussion(x, start, chordSeconds, Chords[chord][0], ref random);
                    }

                    slot++;
                }
            }

            float[] wet = Dsp.Reverb(x, 0.82f, 0.5f, 0.32f, 0f);
            Dsp.OnePole(wet, 30f, true);
            Dsp.OnePole(wet, 30f, true);
            float[] folded = Dsp.Fold(wet, loop);

            return Dsp.NormaliseLoop(folded, driven ? -19f : -21f);
        }

        private static float[] Pad(float[] chord, float seconds, ulong seed)
        {
            var envelope = new Envelope(1.6f, 0.8f, 0.8f, seconds - 2.2f, 2.6f);
            var x = Dsp.Silence(envelope.Length);
            var random = new SynthRandom(seed);

            for (int note = 1; note < chord.Length; note++)
            {
                float hz = Dsp.Midi(chord[note]);

                for (int voice = -1; voice <= 1; voice += 2)
                {
                    Dsp.Add(x, new Tone
                    {
                        Wave = Wave.Saw,
                        Hz = hz * (float)Math.Pow(2.0, voice * 6.0 / 1200.0),
                        Envelope = envelope,
                        Gain = 0.12f,
                        Phase = random.Unit(),
                        VibratoHz = 0.21f + (note * 0.05f),
                        VibratoCents = 3f,
                    });
                }

                Dsp.Add(x, new Tone
                {
                    Wave = Wave.Sine,
                    Hz = hz,
                    Envelope = envelope,
                    Gain = 0.10f,
                });
            }

            var filter = default(Biquad);

            for (int i = 0; i < x.Length; i++)
            {
                if ((i & 31) == 0)
                {
                    float t = i / (float)Dsp.Rate;
                    filter.Set(FilterKind.LowPass, 900f + (350f * (float)Math.Sin(2.0 * Math.PI * t / seconds)), 0.6f);
                }

                x[i] = filter.Process(x[i]);
            }

            return x;
        }

        private static float[] Bass(float note, float seconds)
        {
            var envelope = new Envelope(0.25f, 1.2f, 0.65f, seconds - 1.6f, 1.2f);
            var x = Dsp.Silence(envelope.Length);
            float hz = Dsp.Midi(note);
            Dsp.Add(x, new Tone { Wave = Wave.Sine, Hz = hz, Envelope = envelope, Gain = 0.8f });
            Dsp.Add(x, new Tone { Wave = Wave.Triangle, Hz = hz * 2f, Envelope = envelope, Gain = 0.12f });

            return x;
        }

        private static readonly int[][] ArpShapes =
        {
            new[] { 1, 2, 3, 4, 3, 2, 3, 4 },
            new[] { 1, 3, 2, 4, 3, 4, 2, 3 },
            new[] { 4, 3, 2, 1, 2, 3, 4, 3 },
        };

        private static void Arpeggio(float[] x, float[] chord, float start, float seconds, int pass, ref SynthRandom random)
        {
            float step = pass == 0 ? BeatSeconds : BeatSeconds * 0.5f;
            int steps = (int)Math.Round(seconds / step);
            int[] shape = ArpShapes[pass % ArpShapes.Length];

            for (int i = 0; i < steps; i++)
            {
                bool rests = random.Unit() < (pass == 0 ? 0.25f : 0.3f);

                if (rests && i % 4 != 0)
                {
                    continue;
                }

                float note = chord[shape[i % shape.Length]] + 12f;
                float accent = i % 4 == 0 ? 1f : 0.7f;
                float[] pluck = Dsp.Pluck(Dsp.Midi(note), 1.4f, random.Next(), 0.35f, 0.997f);
                Dsp.Filter(pluck, FilterKind.LowPass, 2600f, 0.7f);
                Dsp.Fade(pluck, 0f, 0.2f);
                Dsp.MixAt(x, pluck, Dsp.Samples(start + (i * step)), 0.22f * accent);
            }
        }

        private static void Percussion(float[] x, float start, float seconds, float root, ref SynthRandom random)
        {
            int beats = (int)Math.Round(seconds / BeatSeconds);
            float eighth = BeatSeconds * 0.5f;

            for (int beat = 0; beat < beats; beat++)
            {
                float at = start + (beat * BeatSeconds);

                if (beat % 2 == 0)
                {
                    Dsp.MixAt(x, Kick(), Dsp.Samples(at), 0.55f);
                }

                if (beat % 4 == 3)
                {
                    Dsp.MixAt(x, FrameDrum(random.Next()), Dsp.Samples(at + eighth), 0.35f);
                }

                for (int half = 0; half < 2; half++)
                {
                    float[] shaker = Dsp.Noise(0.09f, new Envelope(0.012f, 0.07f), random.Next());
                    Dsp.Filter(shaker, FilterKind.BandPass, 7000f, 1.2f);
                    Dsp.MixAt(x, shaker, Dsp.Samples(at + (half * eighth)), half == 1 ? 0.16f : 0.1f);
                }

                var pulse = Dsp.Silence(eighth);
                Dsp.Add(pulse, new Tone { Wave = Wave.Triangle, Hz = Dsp.Midi(root + 12f), Envelope = new Envelope(0.01f, eighth * 0.9f, 0f, 0f, 0.02f), Gain = 0.5f });
                Dsp.Filter(pulse, FilterKind.LowPass, 700f, 0.7f);
                Dsp.MixAt(x, pulse, Dsp.Samples(at + eighth), 0.18f);
            }
        }

        private static float[] _kick;

        private static float[] Kick()
        {
            if (_kick != null)
            {
                return _kick;
            }

            var x = Dsp.Silence(0.4f);
            Dsp.Add(x, new Tone { Wave = Wave.Sine, Hz = 120f, EndHz = 46f, Glide = 0.04f, Envelope = Envelope.Hit(0.35f), Gain = 1f });
            _kick = x;

            return x;
        }

        private static float[] FrameDrum(ulong seed)
        {
            var x = Dsp.Silence(0.35f);
            Dsp.Add(x, new Tone { Wave = Wave.Sine, Hz = 190f, EndHz = 150f, Glide = 0.05f, Envelope = Envelope.Hit(0.25f), Gain = 0.7f });
            float[] skin = Dsp.Noise(0.1f, Envelope.Hit(0.06f), seed);
            Dsp.Filter(skin, FilterKind.BandPass, 900f, 1.5f);
            Dsp.Mix(x, skin, 0f, 0.4f);

            return x;
        }

        public static float[] Sea()
        {
            int loop = Dsp.Samples(SeaSeconds);
            int fold = Dsp.Samples(4f);
            var x = new float[loop + fold];
            var random = new SynthRandom(4242UL);
            var low = default(Biquad);
            var high = default(Biquad);
            float brown = 0f;

            for (int i = 0; i < x.Length; i++)
            {
                double t = i / (double)Dsp.Rate;
                double swell = 0.5 + (0.5 * Math.Sin((2.0 * Math.PI * t / 7.5) - 1.2));
                double slow = 0.5 + (0.5 * Math.Sin(2.0 * Math.PI * t / 15.0));
                double wash = Math.Pow(swell, 2.2);

                if ((i & 31) == 0)
                {
                    low.Set(FilterKind.LowPass, (float)(280.0 + (520.0 * wash) + (120.0 * slow)), 0.6f);
                    high.Set(FilterKind.BandPass, (float)(2400.0 + (1400.0 * wash)), 0.5f);
                }

                float white = random.Bipolar();
                brown = (brown * 0.985f) + (white * 0.12f);
                float body = low.Process(brown + (white * 0.15f)) * (float)(0.35 + (0.65 * wash));
                float foam = high.Process(white) * (float)(0.05 + (0.22 * Math.Pow(wash, 3.0)));
                x[i] = body + foam;
            }

            Dsp.OnePole(x, 30f, true);
            float[] looped = Dsp.Crossfold(x, loop);

            return Dsp.NormaliseLoop(looped, -27f);
        }
    }
}
