using System;

namespace View
{
    public enum Wave
    {
        Sine,
        Triangle,
        Saw,
        Square,
        Noise,
    }

    public struct SynthRandom
    {
        private ulong _state;

        public SynthRandom(ulong seed)
        {
            _state = (seed * 0x9E3779B97F4A7C15UL) ^ 0x632BE59BD9B4E019UL;

            if (_state == 0)
            {
                _state = 1;
            }
        }

        public ulong Next()
        {
            _state ^= _state << 13;
            _state ^= _state >> 7;
            _state ^= _state << 17;

            return _state;
        }

        public float Unit() => (Next() >> 40) / (float)(1UL << 24);

        public float Bipolar() => (Unit() * 2f) - 1f;

        public float Range(float low, float high) => low + ((high - low) * Unit());
    }

    public readonly struct Envelope
    {
        public readonly float Attack;

        public readonly float Decay;

        public readonly float Sustain;

        public readonly float Hold;

        public readonly float Release;

        public Envelope(float attack, float decay, float sustain = 0f, float hold = 0f, float release = 0.02f)
        {
            Attack = Math.Max(attack, 0.0005f);
            Decay = Math.Max(decay, 0.001f);
            Sustain = sustain;
            Hold = hold;
            Release = Math.Max(release, 0.001f);
        }

        public static Envelope Hit(float decay) => new Envelope(0.002f, decay);

        public static Envelope Swell(float attack, float hold, float release) =>
            new Envelope(attack, 0.001f, 1f, hold, release);

        public float Length => Attack + Decay + Hold + Release;

        public float At(float t)
        {
            if (t < 0f)
            {
                return 0f;
            }

            if (t < Attack)
            {
                float x = t / Attack;

                return x * x * (3f - (2f * x));
            }

            t -= Attack;
            float level;

            if (t < Decay)
            {
                return Sustain + ((1f - Sustain) * (float)Math.Exp(-6.9 * t / Decay));
            }

            level = Sustain + ((1f - Sustain) * 0.001f);
            t -= Decay;

            if (t < Hold)
            {
                return level;
            }

            t -= Hold;

            if (t < Release)
            {
                float x = 1f - (t / Release);

                return level * x * x;
            }

            return 0f;
        }
    }

    public sealed class Tone
    {
        public Wave Wave = Wave.Sine;

        public float Start;

        public float Hz = 440f;

        public float EndHz = -1f;

        public float Glide = 0.08f;

        public float Gain = 1f;

        public Envelope Envelope = Envelope.Hit(0.3f);

        public float FmRatio;

        public float FmIndex;

        public float FmDecay = 1f;

        public float VibratoHz;

        public float VibratoCents;

        public float Phase;

        public ulong Seed = 1;
    }

    public enum FilterKind
    {
        LowPass,
        HighPass,
        BandPass,
        Peak,
    }

    public struct Biquad
    {
        private float _b0;
        private float _b1;
        private float _b2;
        private float _a1;
        private float _a2;
        private float _x1;
        private float _x2;
        private float _y1;
        private float _y2;

        public void Set(FilterKind kind, float hz, float q, float gainDb = 0f)
        {
            hz = Math.Max(10f, Math.Min(hz, (Dsp.Rate * 0.49f)));
            double w = 2.0 * Math.PI * hz / Dsp.Rate;
            double cos = Math.Cos(w);
            double alpha = Math.Sin(w) / (2.0 * Math.Max(q, 0.05f));
            double b0, b1, b2, a0, a1, a2;

            switch (kind)
            {
                case FilterKind.HighPass:
                    b0 = (1 + cos) / 2;
                    b1 = -(1 + cos);
                    b2 = (1 + cos) / 2;
                    a0 = 1 + alpha;
                    a1 = -2 * cos;
                    a2 = 1 - alpha;
                    break;
                case FilterKind.BandPass:
                    b0 = alpha;
                    b1 = 0;
                    b2 = -alpha;
                    a0 = 1 + alpha;
                    a1 = -2 * cos;
                    a2 = 1 - alpha;
                    break;
                case FilterKind.Peak:
                    double a = Math.Pow(10, gainDb / 40);
                    b0 = 1 + (alpha * a);
                    b1 = -2 * cos;
                    b2 = 1 - (alpha * a);
                    a0 = 1 + (alpha / a);
                    a1 = -2 * cos;
                    a2 = 1 - (alpha / a);
                    break;
                default:
                    b0 = (1 - cos) / 2;
                    b1 = 1 - cos;
                    b2 = (1 - cos) / 2;
                    a0 = 1 + alpha;
                    a1 = -2 * cos;
                    a2 = 1 - alpha;
                    break;
            }

            _b0 = (float)(b0 / a0);
            _b1 = (float)(b1 / a0);
            _b2 = (float)(b2 / a0);
            _a1 = (float)(a1 / a0);
            _a2 = (float)(a2 / a0);
        }

        public float Process(float x)
        {
            float y = (_b0 * x) + (_b1 * _x1) + (_b2 * _x2) - (_a1 * _y1) - (_a2 * _y2);
            _x2 = _x1;
            _x1 = x;
            _y2 = _y1;
            _y1 = y;

            return y;
        }
    }

    public static class Dsp
    {
        public const int Rate = 44100;

        public static int Samples(float seconds) => Math.Max(0, (int)Math.Ceiling(seconds * Rate));

        public static float[] Silence(float seconds) => new float[Samples(seconds)];

        public static float Oscillate(Wave wave, double phase, double increment, ref SynthRandom noise)
        {
            phase -= Math.Floor(phase);

            switch (wave)
            {
                case Wave.Sine:
                    return (float)Math.Sin(2.0 * Math.PI * phase);
                case Wave.Triangle:
                    return (float)(phase < 0.5 ? (4.0 * phase) - 1.0 : 3.0 - (4.0 * phase));
                case Wave.Saw:
                    return (float)((2.0 * phase) - 1.0 - Blep(phase, increment));
                case Wave.Square:
                    double square = phase < 0.5 ? 1.0 : -1.0;
                    square += Blep(phase, increment);
                    square -= Blep((phase + 0.5) - Math.Floor(phase + 0.5), increment);

                    return (float)square;
                default:
                    return noise.Bipolar();
            }
        }

        private static double Blep(double t, double dt)
        {
            if (dt <= 0)
            {
                return 0;
            }

            if (t < dt)
            {
                t /= dt;

                return t + t - (t * t) - 1.0;
            }

            if (t > 1.0 - dt)
            {
                t = (t - 1.0) / dt;

                return (t * t) + t + t + 1.0;
            }

            return 0;
        }

        public static void Add(float[] into, Tone tone)
        {
            int start = Samples(tone.Start);
            int length = Samples(tone.Envelope.Length);
            var noise = new SynthRandom(tone.Seed);
            double phase = tone.Phase;
            double modPhase = 0;
            bool glides = tone.EndHz > 0f;

            for (int i = 0; i < length && start + i < into.Length; i++)
            {
                float t = i / (float)Rate;
                double hz = glides
                    ? tone.EndHz + ((tone.Hz - tone.EndHz) * Math.Exp(-t / Math.Max(tone.Glide, 0.0005f)))
                    : tone.Hz;

                if (tone.VibratoCents > 0f)
                {
                    hz *= Math.Pow(2.0, tone.VibratoCents * Math.Sin(2.0 * Math.PI * tone.VibratoHz * t) / 1200.0);
                }

                double fm = 0;

                if (tone.FmIndex > 0f)
                {
                    double index = tone.FmIndex * Math.Exp(-t / Math.Max(tone.FmDecay, 0.001f));
                    fm = index * Math.Sin(2.0 * Math.PI * modPhase);
                    modPhase += hz * tone.FmRatio / Rate;
                }

                double increment = hz / Rate;
                into[start + i] += tone.Gain * tone.Envelope.At(t)
                    * Oscillate(tone.Wave, phase + (fm / (2.0 * Math.PI)), increment, ref noise);
                phase += increment;
            }
        }

        public static float[] Noise(float seconds, Envelope envelope, ulong seed, float gain = 1f)
        {
            var x = Silence(seconds);
            var random = new SynthRandom(seed);

            for (int i = 0; i < x.Length; i++)
            {
                x[i] = gain * envelope.At(i / (float)Rate) * random.Bipolar();
            }

            return x;
        }

        public static float[] Filter(
            float[] x,
            FilterKind kind,
            float hz,
            float q = 0.707f,
            float endHz = -1f,
            float glide = 0.1f,
            float gainDb = 0f)
        {
            var filter = default(Biquad);
            filter.Set(kind, hz, q, gainDb);
            bool sweeps = endHz > 0f;

            for (int i = 0; i < x.Length; i++)
            {
                if (sweeps && (i & 15) == 0)
                {
                    float t = i / (float)Rate;
                    filter.Set(kind, endHz + ((hz - endHz) * (float)Math.Exp(-t / glide)), q, gainDb);
                }

                x[i] = filter.Process(x[i]);
            }

            return x;
        }

        public static float[] OnePole(float[] x, float hz, bool highPass)
        {
            float a = (float)Math.Exp(-2.0 * Math.PI * hz / Rate);
            float low = 0f;

            for (int i = 0; i < x.Length; i++)
            {
                low = ((1f - a) * x[i]) + (a * low);
                x[i] = highPass ? x[i] - low : low;
            }

            return x;
        }

        public static void Mix(float[] into, float[] layer, float startSeconds = 0f, float gain = 1f)
        {
            int start = Samples(startSeconds);

            for (int i = 0; i < layer.Length && start + i < into.Length; i++)
            {
                into[start + i] += gain * layer[i];
            }
        }

        public static void MixAt(float[] into, float[] layer, int start, float gain)
        {
            for (int i = 0; i < layer.Length; i++)
            {
                int at = start + i;

                if (at >= into.Length)
                {
                    at -= into.Length;
                }

                into[at] += gain * layer[i];
            }
        }

        public static float[] Pluck(float hz, float seconds, ulong seed, float brightness = 0.5f, float decay = 0.996f)
        {
            var x = Silence(seconds);
            double period = Rate / (double)hz;
            int size = (int)period + 2;
            var line = new float[size];
            var random = new SynthRandom(seed);
            float smooth = 0f;

            for (int i = 0; i < size; i++)
            {
                smooth += (1f - (brightness * 0.9f)) * (random.Bipolar() - smooth);
                line[i] = smooth;
            }

            double readOffset = period;
            int write = 0;

            for (int i = 0; i < x.Length; i++)
            {
                double read = write - readOffset;

                while (read < 0)
                {
                    read += size;
                }

                int r0 = (int)read;
                float fraction = (float)(read - r0);
                int r1 = (r0 + 1) % size;
                int r2 = (r0 + 2) % size;
                float a = line[r0 % size] + (fraction * (line[r1] - line[r0 % size]));
                float b = line[r1] + (fraction * (line[r2] - line[r1]));
                float y = 0.5f * (a + b) * decay;
                line[write] = y;
                x[i] = y;
                write = (write + 1) % size;
            }

            return x;
        }

        private static readonly int[] CombLengths = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };

        private static readonly int[] PassLengths = { 556, 441, 341, 225 };

        public static float[] Reverb(float[] dry, float room, float damp, float wet, float tailSeconds)
        {
            var output = new float[dry.Length + Samples(tailSeconds)];
            var combs = new float[CombLengths.Length][];
            var combIndex = new int[CombLengths.Length];
            var combLow = new float[CombLengths.Length];
            var passes = new float[PassLengths.Length][];
            var passIndex = new int[PassLengths.Length];
            float feedback = 0.70f + (0.28f * room);

            for (int c = 0; c < combs.Length; c++)
            {
                combs[c] = new float[CombLengths[c]];
            }

            for (int p = 0; p < passes.Length; p++)
            {
                passes[p] = new float[PassLengths[p]];
            }

            for (int i = 0; i < output.Length; i++)
            {
                float input = i < dry.Length ? dry[i] * 0.06f : 0f;
                float sum = 0f;

                for (int c = 0; c < combs.Length; c++)
                {
                    float[] buffer = combs[c];
                    int at = combIndex[c];
                    float y = buffer[at];
                    combLow[c] = (y * (1f - damp)) + (combLow[c] * damp);
                    buffer[at] = input + (combLow[c] * feedback);
                    combIndex[c] = at + 1 == buffer.Length ? 0 : at + 1;
                    sum += y;
                }

                for (int p = 0; p < passes.Length; p++)
                {
                    float[] buffer = passes[p];
                    int at = passIndex[p];
                    float delayed = buffer[at];
                    float y = delayed - sum;
                    buffer[at] = sum + (delayed * 0.5f);
                    passIndex[p] = at + 1 == buffer.Length ? 0 : at + 1;
                    sum = y;
                }

                output[i] = ((i < dry.Length ? dry[i] : 0f) * (1f - (wet * 0.5f))) + (sum * wet);
            }

            return output;
        }

        public static float[] Fold(float[] x, int loopLength)
        {
            var loop = new float[loopLength];

            for (int i = 0; i < x.Length; i++)
            {
                loop[i % loopLength] += x[i];
            }

            return loop;
        }

        public static float[] Crossfold(float[] x, int loopLength)
        {
            var loop = new float[loopLength];
            int overlap = Math.Min(x.Length - loopLength, loopLength);

            for (int i = 0; i < loopLength; i++)
            {
                loop[i] = x[i];
            }

            for (int i = 0; i < overlap; i++)
            {
                double t = (i + 0.5) / overlap;
                float fadeIn = (float)Math.Sin(t * Math.PI * 0.5);
                float fadeOut = (float)Math.Cos(t * Math.PI * 0.5);
                loop[i] = (x[i] * fadeIn) + (x[loopLength + i] * fadeOut);
            }

            return loop;
        }

        public static float[] Saturate(float[] x, float drive)
        {
            float norm = (float)Math.Tanh(drive);

            for (int i = 0; i < x.Length; i++)
            {
                x[i] = (float)Math.Tanh(drive * x[i]) / norm;
            }

            return x;
        }

        public static float Peak(float[] x)
        {
            float peak = 0f;

            for (int i = 0; i < x.Length; i++)
            {
                peak = Math.Max(peak, Math.Abs(x[i]));
            }

            return peak;
        }

        public static float LoudestWindowDb(float[] x, float windowSeconds = 0.05f)
        {
            int window = Math.Max(1, Math.Min(x.Length, Samples(windowSeconds)));
            int hop = Math.Max(1, window / 5);
            double loudest = 0;

            for (int start = 0; start + window <= x.Length; start += hop)
            {
                double sum = 0;

                for (int i = start; i < start + window; i++)
                {
                    sum += x[i] * x[i];
                }

                loudest = Math.Max(loudest, sum / window);
            }

            return loudest <= 0 ? -120f : (float)(10.0 * Math.Log10(loudest));
        }

        public static float RmsDb(float[] x)
        {
            double sum = 0;

            for (int i = 0; i < x.Length; i++)
            {
                sum += x[i] * x[i];
            }

            return sum <= 0 ? -120f : (float)(10.0 * Math.Log10(sum / Math.Max(1, x.Length)));
        }

        public const float Ceiling = 0.89f;

        public static float[] Finish(float[] x, float targetDb, bool trim = true)
        {
            OnePole(x, 25f, true);

            if (trim)
            {
                x = Trim(x, 0.0004f);
            }

            float gain = (float)Math.Pow(10.0, (targetDb - LoudestWindowDb(x)) / 20.0);
            Scale(x, gain);
            float peak = Peak(x);

            if (peak > Ceiling)
            {
                Saturate(x, 1.2f);
                Scale(x, (float)Math.Pow(10.0, (targetDb - LoudestWindowDb(x)) / 20.0));
                peak = Peak(x);

                if (peak > Ceiling)
                {
                    Scale(x, Ceiling / peak);
                }
            }

            Fade(x, 0.001f, trim ? 0.012f : 0f);

            return x;
        }

        public static float[] NormaliseLoop(float[] x, float targetRmsDb)
        {
            float gain = (float)Math.Pow(10.0, (targetRmsDb - RmsDb(x)) / 20.0);
            Scale(x, gain);
            float peak = Peak(x);

            if (peak > Ceiling)
            {
                Scale(x, Ceiling / peak);
            }

            return x;
        }

        public static void Scale(float[] x, float gain)
        {
            for (int i = 0; i < x.Length; i++)
            {
                x[i] *= gain;
            }
        }

        public static void Fade(float[] x, float inSeconds, float outSeconds)
        {
            int fadeIn = Math.Min(x.Length, Samples(inSeconds));
            int fadeOut = Math.Min(x.Length, Samples(outSeconds));

            for (int i = 0; i < fadeIn; i++)
            {
                x[i] *= i / (float)fadeIn;
            }

            for (int i = 0; i < fadeOut; i++)
            {
                x[x.Length - 1 - i] *= i / (float)fadeOut;
            }
        }

        public static float[] Trim(float[] x, float threshold)
        {
            int last = x.Length - 1;

            while (last > 0 && Math.Abs(x[last]) < threshold)
            {
                last--;
            }

            int keep = Math.Min(x.Length, last + 1 + Samples(0.02f));

            if (keep == x.Length)
            {
                return x;
            }

            var trimmed = new float[keep];
            Array.Copy(x, trimmed, keep);

            return trimmed;
        }

        public static float Midi(float note) => 440f * (float)Math.Pow(2.0, (note - 69f) / 12f);
    }
}
