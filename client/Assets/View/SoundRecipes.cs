using System;

namespace View
{
    public enum Sound
    {
        None,
        Slash,
        Cleave,
        BowRelease,
        ArrowHit,
        MagicCast,
        ArcaneHit,
        ThornShot,
        ThornHit,
        CrossbowShot,
        BoltHit,
        KnifeThrow,
        KnifeHit,
        MortarLaunch,
        Explosion,
        SmiteCast,
        HolyHit,
        Tracer,
        HitLight,
        BoneDeath,
        LeakSting,
        Raise,
        Shimmer,
        Slam,
        Hover,
        Click,
        WheelOpen,
        WheelClose,
        PlaceTower,
        Upgrade,
        Capstone,
        Refusal,
        AddCreep,
        Grab,
        Drop,
        Commit,
        WaveHorn,
        RoundWon,
        RoundLost,
        BarLand,
        EveryoneIn,
        GoldTick,
    }

    public enum SoundBus
    {
        Effects,
        Interface,
    }

    public static class SoundRecipes
    {
        public const int MatchVariants = 3;

        public const Sound FirstInterfaceSound = Sound.Hover;

        public static readonly int Count = Enum.GetValues(typeof(Sound)).Length;

        public static SoundBus BusOf(Sound sound) =>
            sound >= FirstInterfaceSound ? SoundBus.Interface : SoundBus.Effects;

        public static int VariantsOf(Sound sound) =>
            sound == Sound.None ? 0 : BusOf(sound) == SoundBus.Effects ? MatchVariants : 1;

        public static float TargetDb(Sound sound)
        {
            switch (sound)
            {
                case Sound.Explosion:
                case Sound.LeakSting:
                case Sound.WaveHorn:
                    return -13f;
                case Sound.Slam:
                case Sound.Cleave:
                case Sound.MortarLaunch:
                case Sound.RoundWon:
                case Sound.RoundLost:
                case Sound.Capstone:
                    return -15f;
                case Sound.HitLight:
                case Sound.Shimmer:
                case Sound.GoldTick:
                case Sound.BarLand:
                    return -24f;
                case Sound.Hover:
                    return -30f;
                case Sound.Click:
                case Sound.Grab:
                case Sound.Drop:
                    return -22f;
                default:
                    return -17f;
            }
        }

        public static float[] Render(Sound sound, int variant)
        {
            ulong seed = ((ulong)sound * 7919UL) + ((ulong)variant * 104729UL) + 17UL;
            var random = new SynthRandom(seed);
            float pitch = variant == 0 ? 1f : 1f + (random.Bipolar() * 0.04f);
            float[] raw = Draw(sound, pitch, ref random);

            return Dsp.Finish(raw, TargetDb(sound));
        }

        private static float[] Draw(Sound sound, float p, ref SynthRandom r)
        {
            switch (sound)
            {
                case Sound.Slash: return Slash(p, ref r);
                case Sound.Cleave: return Cleave(p, ref r);
                case Sound.BowRelease: return BowRelease(p, ref r);
                case Sound.ArrowHit: return Thunk(p, ref r, 1f, 0.09f);
                case Sound.MagicCast: return MagicCast(p, ref r);
                case Sound.ArcaneHit: return ArcaneHit(p, ref r);
                case Sound.ThornShot: return ThornShot(p, ref r);
                case Sound.ThornHit: return ThornHit(p, ref r);
                case Sound.CrossbowShot: return CrossbowShot(p, ref r);
                case Sound.BoltHit: return Thunk(p * 0.8f, ref r, 1.4f, 0.12f);
                case Sound.KnifeThrow: return KnifeThrow(p, ref r);
                case Sound.KnifeHit: return KnifeHit(p, ref r);
                case Sound.MortarLaunch: return MortarLaunch(p, ref r);
                case Sound.Explosion: return Explosion(p, ref r);
                case Sound.SmiteCast: return SmiteCast(p, ref r);
                case Sound.HolyHit: return HolyHit(p, ref r);
                case Sound.Tracer: return Tracer(p, ref r);
                case Sound.HitLight: return Knock(p, ref r, 1f);
                case Sound.BoneDeath: return BoneDeath(p, ref r);
                case Sound.LeakSting: return LeakSting(p, ref r);
                case Sound.Raise: return Raise(p, ref r);
                case Sound.Shimmer: return Shimmer(p, ref r);
                case Sound.Slam: return Slam(p, ref r);
                case Sound.Hover: return Hover();
                case Sound.Click: return Click();
                case Sound.WheelOpen: return Wheel(true);
                case Sound.WheelClose: return Wheel(false);
                case Sound.PlaceTower: return PlaceTower(ref r);
                case Sound.Upgrade: return Upgrade(ref r);
                case Sound.Capstone: return Capstone(ref r);
                case Sound.Refusal: return Refusal();
                case Sound.AddCreep: return AddCreep(ref r);
                case Sound.Grab: return Nudge(620f, 900f);
                case Sound.Drop: return Nudge(900f, 560f);
                case Sound.Commit: return Commit(ref r);
                case Sound.WaveHorn: return WaveHorn(ref r);
                case Sound.RoundWon: return Cadence(ref r, new[] { 62f, 66f, 69f, 74f }, 0.11f, true);
                case Sound.RoundLost: return Cadence(ref r, new[] { 69f, 65f, 62f, 57f }, 0.16f, false);
                case Sound.BarLand: return BarLand(ref r);
                case Sound.EveryoneIn: return EveryoneIn(ref r);
                case Sound.GoldTick: return GoldTick();
                default: return new float[Dsp.Samples(0.01f)];
            }
        }

        private static void T(
            float[] into,
            Wave wave,
            float start,
            float hz,
            Envelope envelope,
            float gain,
            float endHz = -1f,
            float glide = 0.08f,
            float fmRatio = 0f,
            float fmIndex = 0f,
            float fmDecay = 1f,
            ulong seed = 1,
            float vibratoHz = 0f,
            float vibratoCents = 0f)
        {
            Dsp.Add(into, new Tone
            {
                Wave = wave,
                Start = start,
                Hz = hz,
                EndHz = endHz,
                Glide = glide,
                Envelope = envelope,
                Gain = gain,
                FmRatio = fmRatio,
                FmIndex = fmIndex,
                FmDecay = fmDecay,
                Seed = seed,
                VibratoHz = vibratoHz,
                VibratoCents = vibratoCents,
            });
        }

        private static void N(
            float[] into,
            float start,
            Envelope envelope,
            float gain,
            ulong seed,
            FilterKind kind,
            float hz,
            float q = 0.707f,
            float endHz = -1f,
            float glide = 0.1f)
        {
            float[] noise = Dsp.Noise(envelope.Length, envelope, seed);
            Dsp.Filter(noise, kind, hz, q, endHz, glide);
            Dsp.Mix(into, noise, start, gain);
        }

        private static void P(float[] into, float start, float hz, float seconds, float gain, ulong seed, float brightness = 0.5f, float decay = 0.996f)
        {
            float[] pluck = Dsp.Pluck(hz, seconds, seed, brightness, decay);
            Dsp.Fade(pluck, 0f, 0.05f);
            Dsp.Mix(into, pluck, start, gain);
        }

        private static float[] Room(float[] dry, float room, float wet, float tail, float damp = 0.45f) =>
            Dsp.Reverb(dry, room, damp, wet, tail);

        private static ulong S(ref SynthRandom r) => r.Next();

        private static float[] Slash(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.32f);
            N(x, 0f, new Envelope(0.05f, 0.16f), 1f, S(ref r), FilterKind.BandPass, 600f * p, 1.4f, 2300f * p, 0.05f);
            N(x, 0.03f, new Envelope(0.03f, 0.1f), 0.15f, S(ref r), FilterKind.HighPass, 3500f * p);
            T(x, Wave.Sine, 0.055f, 2350f * p, Envelope.Hit(0.12f), 0.08f, fmRatio: 1.41f, fmIndex: 1.2f, fmDecay: 0.05f);
            T(x, Wave.Sine, 0.08f, 150f * p, Envelope.Hit(0.09f), 0.45f, 70f, 0.03f);
            N(x, 0.08f, Envelope.Hit(0.03f), 0.35f, S(ref r), FilterKind.BandPass, 1400f * p, 2f);

            return Room(x, 0.3f, 0.12f, 0.25f);
        }

        private static float[] Cleave(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.7f);
            N(x, 0f, new Envelope(0.12f, 0.16f), 0.9f, S(ref r), FilterKind.BandPass, 260f * p, 1.2f, 1300f * p, 0.08f);
            AddSlam(x, 0.17f, p, ref r, 1f);

            return Room(Dsp.Saturate(x, 1.6f), 0.4f, 0.15f, 0.35f);
        }

        private static float[] Slam(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.6f);
            AddSlam(x, 0f, p, ref r, 1f);
            N(x, 0.01f, new Envelope(0.02f, 0.35f), 0.25f, S(ref r), FilterKind.LowPass, 900f, 0.7f, 200f, 0.12f);

            return Room(Dsp.Saturate(x, 1.5f), 0.5f, 0.18f, 0.4f);
        }

        private static void AddSlam(float[] x, float at, float p, ref SynthRandom r, float gain)
        {
            T(x, Wave.Sine, at, 105f * p, Envelope.Hit(0.38f), gain, 42f * p, 0.05f);
            T(x, Wave.Triangle, at, 210f * p, Envelope.Hit(0.08f), gain * 0.3f, 90f * p, 0.02f);
            N(x, at, Envelope.Hit(0.12f), gain * 0.7f, S(ref r), FilterKind.LowPass, 1800f * p, 0.8f, 400f, 0.04f);
            N(x, at, Envelope.Hit(0.025f), gain * 0.4f, S(ref r), FilterKind.BandPass, 2600f * p, 1.5f);
        }

        private static float[] BowRelease(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.45f);
            P(x, 0f, 196f * p, 0.35f, 0.9f, S(ref r), 0.75f, 0.991f);
            P(x, 0.002f, 294f * p, 0.25f, 0.35f, S(ref r), 0.7f, 0.99f);
            N(x, 0.005f, new Envelope(0.015f, 0.14f), 0.35f, S(ref r), FilterKind.BandPass, 4500f * p, 1f, 1800f, 0.08f);
            T(x, Wave.Sine, 0f, 90f, Envelope.Hit(0.05f), 0.3f, 60f, 0.02f);

            return Room(x, 0.3f, 0.12f, 0.25f);
        }

        private static float[] Thunk(float p, ref SynthRandom r, float weight, float decay)
        {
            var x = Dsp.Silence(0.35f);
            T(x, Wave.Sine, 0f, 230f * p / weight, Envelope.Hit(decay), 0.9f, 105f * p / weight, 0.02f);
            T(x, Wave.Triangle, 0f, 640f * p, Envelope.Hit(0.045f), 0.35f, 480f * p, 0.03f);
            N(x, 0f, Envelope.Hit(0.035f), 0.5f * weight, S(ref r), FilterKind.BandPass, 1500f * p, 1.8f);
            N(x, 0.004f, Envelope.Hit(0.05f), 0.2f, S(ref r), FilterKind.HighPass, 5000f);

            return Room(x, 0.25f, 0.1f, 0.2f);
        }

        private static float[] MagicCast(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.6f);
            T(x, Wave.Sine, 0f, 520f * p, new Envelope(0.04f, 0.4f), 0.5f, 1040f * p, 0.12f, 2f, 2.2f, 0.12f, vibratoHz: 9f, vibratoCents: 18f);
            T(x, Wave.Sine, 0.01f, 784f * p, new Envelope(0.05f, 0.35f), 0.3f, 1568f * p, 0.12f, 1.5f, 1.5f, 0.1f);
            N(x, 0f, new Envelope(0.06f, 0.25f), 0.18f, S(ref r), FilterKind.BandPass, 3000f * p, 3f, 7000f, 0.15f);
            T(x, Wave.Sine, 0f, 130f * p, new Envelope(0.03f, 0.2f), 0.3f, 260f * p, 0.1f);

            return Room(x, 0.6f, 0.35f, 0.7f, 0.3f);
        }

        private static float[] ArcaneHit(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.6f);
            T(x, Wave.Sine, 0f, 1180f * p, Envelope.Hit(0.35f), 0.4f, 470f * p, 0.08f, 1.5f, 3f, 0.08f);
            T(x, Wave.Sine, 0f, 175f * p, Envelope.Hit(0.25f), 0.7f, 120f * p, 0.06f);
            N(x, 0f, Envelope.Hit(0.08f), 0.3f, S(ref r), FilterKind.BandPass, 2200f * p, 2f, 600f, 0.05f);

            return Room(x, 0.6f, 0.3f, 0.6f, 0.3f);
        }

        private static float[] ThornShot(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.3f);
            N(x, 0f, Envelope.Hit(0.018f), 0.9f, S(ref r), FilterKind.BandPass, 2600f * p, 2.5f);
            T(x, Wave.Triangle, 0f, 430f * p, Envelope.Hit(0.07f), 0.6f, 250f * p, 0.03f);
            N(x, 0.01f, new Envelope(0.01f, 0.12f), 0.1f, S(ref r), FilterKind.HighPass, 4200f * p);
            Dsp.Filter(x, FilterKind.LowPass, 6000f);

            return Room(x, 0.25f, 0.1f, 0.2f);
        }

        private static float[] ThornHit(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.4f);
            for (int grain = 0; grain < 7; grain++)
            {
                float at = grain * 0.022f * r.Range(0.7f, 1.3f);
                N(x, at, Envelope.Hit(0.03f), 0.7f * (1f - (grain * 0.1f)), S(ref r), FilterKind.BandPass, r.Range(900f, 1900f) * p, 2.2f);
            }

            T(x, Wave.Sine, 0f, 140f * p, Envelope.Hit(0.12f), 0.7f, 85f, 0.04f);

            return Room(x, 0.3f, 0.12f, 0.25f);
        }

        private static float[] CrossbowShot(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.4f);
            N(x, 0f, Envelope.Hit(0.012f), 0.9f, S(ref r), FilterKind.BandPass, 1900f * p, 3f);
            T(x, Wave.Square, 0f, 820f * p, Envelope.Hit(0.02f), 0.12f);
            P(x, 0.004f, 123f * p, 0.3f, 0.8f, S(ref r), 0.6f, 0.99f);
            N(x, 0.01f, new Envelope(0.01f, 0.1f), 0.3f, S(ref r), FilterKind.BandPass, 5000f, 1f, 2000f, 0.06f);

            return Room(x, 0.3f, 0.1f, 0.2f);
        }

        private static float[] KnifeThrow(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.25f);
            float[] whoosh = Dsp.Noise(0.18f, new Envelope(0.03f, 0.14f), S(ref r));
            Dsp.Filter(whoosh, FilterKind.BandPass, 1800f * p, 1.5f, 4000f * p, 0.06f);

            for (int i = 0; i < whoosh.Length; i++)
            {
                whoosh[i] *= 0.55f + (0.45f * (float)Math.Sin(2.0 * Math.PI * 34.0 * p * i / Dsp.Rate));
            }

            Dsp.Mix(x, whoosh, 0f, 1f);
            T(x, Wave.Sine, 0f, 3100f * p, Envelope.Hit(0.05f), 0.06f, fmRatio: 1.41f, fmIndex: 1f, fmDecay: 0.03f);

            return Room(x, 0.25f, 0.08f, 0.15f);
        }

        private static float[] KnifeHit(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.3f);
            T(x, Wave.Sine, 0f, 2700f * p, Envelope.Hit(0.08f), 0.2f, fmRatio: 2.76f, fmIndex: 1.4f, fmDecay: 0.03f);
            T(x, Wave.Sine, 0f, 260f * p, Envelope.Hit(0.06f), 0.6f, 130f * p, 0.02f);
            N(x, 0f, Envelope.Hit(0.02f), 0.4f, S(ref r), FilterKind.BandPass, 1700f * p, 2f);

            return Room(x, 0.25f, 0.1f, 0.15f);
        }

        private static float[] MortarLaunch(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.7f);
            T(x, Wave.Sine, 0f, 95f * p, Envelope.Hit(0.32f), 1f, 48f * p, 0.06f);
            N(x, 0f, Envelope.Hit(0.22f), 0.8f, S(ref r), FilterKind.LowPass, 1400f * p, 0.9f, 250f, 0.05f);
            N(x, 0.02f, new Envelope(0.05f, 0.4f), 0.15f, S(ref r), FilterKind.BandPass, 900f, 0.8f, 3000f, 0.3f);

            return Room(Dsp.Saturate(x, 1.8f), 0.5f, 0.18f, 0.5f);
        }

        private static float[] Explosion(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(1.3f);
            T(x, Wave.Sine, 0f, 72f * p, Envelope.Hit(0.75f), 1.1f, 31f * p, 0.12f);
            N(x, 0f, Envelope.Hit(0.9f), 1f, S(ref r), FilterKind.LowPass, 3600f * p, 0.8f, 260f, 0.18f);
            N(x, 0f, Envelope.Hit(0.06f), 0.6f, S(ref r), FilterKind.HighPass, 1200f);

            for (int crackle = 0; crackle < 18; crackle++)
            {
                float at = 0.05f + (r.Unit() * r.Unit() * 0.7f);
                N(x, at, Envelope.Hit(0.012f), 0.25f * r.Range(0.4f, 1f), S(ref r), FilterKind.BandPass, r.Range(1200f, 3500f), 3f);
            }

            return Room(Dsp.Saturate(x, 1.9f), 0.65f, 0.25f, 0.8f, 0.55f);
        }

        private static float[] SmiteCast(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.7f);
            float[] notes = { 74f, 78f, 81f };

            for (int i = 0; i < notes.Length; i++)
            {
                T(x, Wave.Sine, i * 0.012f, Dsp.Midi(notes[i]) * p, new Envelope(0.01f, 0.5f), 0.3f, fmRatio: 3.5f, fmIndex: 1.3f, fmDecay: 0.1f);
            }

            N(x, 0f, new Envelope(0.08f, 0.3f), 0.12f, S(ref r), FilterKind.BandPass, 6000f, 2f);
            T(x, Wave.Sine, 0f, 220f * p, new Envelope(0.05f, 0.25f), 0.3f);

            return Room(x, 0.75f, 0.35f, 0.9f, 0.25f);
        }

        private static float[] HolyHit(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(1f);
            T(x, Wave.Sine, 0f, 880f * p, Envelope.Hit(0.8f), 0.45f, fmRatio: 1.4f, fmIndex: 2f, fmDecay: 0.15f);
            T(x, Wave.Sine, 0f, 1320f * p, Envelope.Hit(0.5f), 0.2f);
            T(x, Wave.Sine, 0f, 220f * p, Envelope.Hit(0.3f), 0.6f, 160f * p, 0.08f);
            N(x, 0f, Envelope.Hit(0.04f), 0.25f, S(ref r), FilterKind.BandPass, 2500f, 1.5f);

            return Room(x, 0.75f, 0.35f, 0.9f, 0.25f);
        }

        private static float[] Tracer(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.2f);
            T(x, Wave.Triangle, 0f, 1150f * p, Envelope.Hit(0.08f), 0.5f, 480f * p, 0.03f);
            N(x, 0f, Envelope.Hit(0.03f), 0.3f, S(ref r), FilterKind.BandPass, 3000f, 1.5f);
            Dsp.Filter(x, FilterKind.LowPass, 3500f);

            return Room(x, 0.25f, 0.08f, 0.15f);
        }

        private static float[] Knock(float p, ref SynthRandom r, float gain)
        {
            var x = Dsp.Silence(0.12f);
            N(x, 0f, Envelope.Hit(0.018f), gain, S(ref r), FilterKind.BandPass, r.Range(1500f, 2100f) * p, 4f);
            T(x, Wave.Triangle, 0f, r.Range(650f, 800f) * p, Envelope.Hit(0.03f), gain * 0.6f);

            return Room(x, 0.2f, 0.06f, 0.1f);
        }

        private static float[] BoneDeath(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.65f);
            T(x, Wave.Sine, 0f, 120f * p, Envelope.Hit(0.12f), 0.6f, 70f, 0.04f);
            float at = 0.015f;

            for (int bone = 0; bone < 11; bone++)
            {
                float hz = r.Range(650f, 1700f) * p;
                N(x, at, Envelope.Hit(r.Range(0.015f, 0.04f)), r.Range(0.5f, 1f) * (1f - (bone * 0.06f)), S(ref r), FilterKind.BandPass, hz * 2.2f, 5f);
                T(x, Wave.Triangle, at, hz, Envelope.Hit(r.Range(0.02f, 0.05f)), 0.35f * (1f - (bone * 0.06f)));
                at += r.Range(0.012f, 0.03f) * (1f + (bone * 0.25f));
            }

            return Room(x, 0.3f, 0.12f, 0.2f);
        }

        private static float[] LeakSting(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.6f);
            T(x, Wave.Saw, 0f, Dsp.Midi(58f), new Envelope(0.008f, 0.35f, 0f, 0f, 0.05f), 0.35f, Dsp.Midi(55f), 0.25f);
            T(x, Wave.Saw, 0f, Dsp.Midi(59f), new Envelope(0.008f, 0.35f, 0f, 0f, 0.05f), 0.35f, Dsp.Midi(56f), 0.25f);
            Dsp.Filter(x, FilterKind.LowPass, 1800f, 1.2f, 500f, 0.18f);
            T(x, Wave.Sine, 0f, 90f, Envelope.Hit(0.25f), 0.9f, 45f, 0.08f);
            N(x, 0f, Envelope.Hit(0.05f), 0.3f, S(ref r), FilterKind.LowPass, 1200f);

            return Room(Dsp.Saturate(x, 1.4f), 0.35f, 0.12f, 0.3f);
        }

        private static float[] Raise(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.9f);
            N(x, 0f, new Envelope(0.35f, 0.4f), 0.8f, S(ref r), FilterKind.BandPass, 180f * p, 1.6f, 1400f * p, 0.4f);
            T(x, Wave.Triangle, 0f, 55f * p, new Envelope(0.3f, 0.5f), 0.5f, 110f * p, 0.35f, vibratoHz: 5f, vibratoCents: 30f);

            for (int bone = 0; bone < 5; bone++)
            {
                float at = 0.42f + (bone * r.Range(0.03f, 0.06f));
                N(x, at, Envelope.Hit(0.025f), 0.35f, S(ref r), FilterKind.BandPass, r.Range(1300f, 2600f), 5f);
            }

            return Room(x, 0.6f, 0.3f, 0.6f);
        }

        private static float[] Shimmer(float p, ref SynthRandom r)
        {
            var x = Dsp.Silence(0.8f);
            float[] partials = { 1760f, 2349f, 3136f };

            for (int i = 0; i < partials.Length; i++)
            {
                T(x, Wave.Sine, i * 0.03f, partials[i] * p, new Envelope(0.06f, 0.55f), 0.3f, vibratoHz: 6f + i, vibratoCents: 12f);
            }

            Dsp.Filter(x, FilterKind.LowPass, 5000f);

            return Room(x, 0.7f, 0.45f, 0.8f, 0.3f);
        }

        private static float[] Hover()
        {
            var x = Dsp.Silence(0.03f);
            T(x, Wave.Sine, 0f, 2350f, Envelope.Hit(0.012f), 0.6f);
            T(x, Wave.Sine, 0f, 1175f, Envelope.Hit(0.008f), 0.3f);

            return x;
        }

        private static float[] Click()
        {
            var x = Dsp.Silence(0.06f);
            T(x, Wave.Triangle, 0f, 1500f, Envelope.Hit(0.028f), 0.6f, 900f, 0.01f);
            var r = new SynthRandom(3);
            N(x, 0f, Envelope.Hit(0.006f), 0.5f, r.Next(), FilterKind.BandPass, 3200f, 1.5f);

            return x;
        }

        private static float[] Wheel(bool opening)
        {
            var x = Dsp.Silence(0.35f);
            float first = opening ? 74f : 81f;
            float second = opening ? 81f : 74f;
            float gain = opening ? 1f : 0.7f;
            P(x, 0f, Dsp.Midi(first), 0.25f, 0.6f * gain, 11, 0.45f, 0.994f);
            P(x, 0.045f, Dsp.Midi(second), 0.25f, 0.6f * gain, 12, 0.45f, 0.994f);
            N(x, 0f, new Envelope(0.04f, 0.1f), 0.12f * gain, 13, FilterKind.BandPass, opening ? 1200f : 3000f, 1.2f, opening ? 3000f : 1200f, 0.06f);

            return Room(x, 0.3f, 0.12f, 0.2f);
        }

        private static float[] PlaceTower(ref SynthRandom r)
        {
            var x = Dsp.Silence(0.5f);
            T(x, Wave.Sine, 0f, 190f, Envelope.Hit(0.16f), 1f, 105f, 0.03f);
            T(x, Wave.Triangle, 0f, 520f, Envelope.Hit(0.05f), 0.25f, 380f, 0.02f);
            N(x, 0f, Envelope.Hit(0.04f), 0.5f, S(ref r), FilterKind.LowPass, 1100f, 1f);
            P(x, 0.03f, Dsp.Midi(62f), 0.4f, 0.35f, S(ref r), 0.35f, 0.995f);
            P(x, 0.03f, Dsp.Midi(69f), 0.4f, 0.2f, S(ref r), 0.35f, 0.995f);

            return Room(x, 0.35f, 0.14f, 0.3f);
        }

        private static float[] Upgrade(ref SynthRandom r)
        {
            var x = Dsp.Silence(0.8f);
            float[] notes = { 62f, 65f, 69f, 74f };

            for (int i = 0; i < notes.Length; i++)
            {
                P(x, i * 0.055f, Dsp.Midi(notes[i]), 0.45f, 0.5f + (i * 0.08f), S(ref r), 0.5f, 0.996f);
            }

            T(x, Wave.Sine, 0.2f, Dsp.Midi(86f), new Envelope(0.02f, 0.4f), 0.12f, vibratoHz: 6f, vibratoCents: 10f);

            return Room(x, 0.5f, 0.22f, 0.5f);
        }

        private static float[] Capstone(ref SynthRandom r)
        {
            var x = Dsp.Silence(1.6f);
            float[] notes = { 62f, 69f, 74f, 78f, 81f };

            for (int i = 0; i < notes.Length; i++)
            {
                T(x, Wave.Sine, i * 0.06f, Dsp.Midi(notes[i]), new Envelope(0.005f, 1.3f), 0.28f, fmRatio: 3.01f, fmIndex: 1.6f, fmDecay: 0.2f);
                P(x, i * 0.06f, Dsp.Midi(notes[i] - 12f), 0.8f, 0.3f, S(ref r), 0.45f, 0.997f);
            }

            T(x, Wave.Sine, 0f, Dsp.Midi(38f), new Envelope(0.02f, 0.9f), 0.5f);
            N(x, 0.25f, new Envelope(0.3f, 0.6f), 0.06f, S(ref r), FilterKind.BandPass, 7000f, 2f);

            return Room(x, 0.8f, 0.35f, 1.1f, 0.3f);
        }

        private static float[] Refusal()
        {
            var x = Dsp.Silence(0.3f);
            T(x, Wave.Square, 0f, 220f, new Envelope(0.004f, 0.08f, 0.6f, 0.03f, 0.03f), 0.4f);
            T(x, Wave.Square, 0.09f, 185f, new Envelope(0.004f, 0.1f, 0.5f, 0.04f, 0.05f), 0.4f);
            Dsp.Filter(x, FilterKind.LowPass, 700f, 0.9f);
            T(x, Wave.Sine, 0f, 110f, Envelope.Hit(0.1f), 0.5f);

            return x;
        }

        private static float[] AddCreep(ref SynthRandom r)
        {
            var x = Dsp.Silence(0.35f);
            N(x, 0f, Envelope.Hit(0.02f), 0.6f, S(ref r), FilterKind.BandPass, 1900f, 4f);
            T(x, Wave.Triangle, 0f, 720f, Envelope.Hit(0.03f), 0.3f);
            P(x, 0.012f, Dsp.Midi(57f), 0.3f, 0.5f, S(ref r), 0.4f, 0.994f);

            return Room(x, 0.3f, 0.1f, 0.2f);
        }

        private static float[] Nudge(float from, float to)
        {
            var x = Dsp.Silence(0.09f);
            T(x, Wave.Sine, 0f, from, Envelope.Hit(0.05f), 0.6f, to, 0.02f);
            T(x, Wave.Triangle, 0f, from * 2f, Envelope.Hit(0.015f), 0.15f);

            return x;
        }

        private static float[] Commit(ref SynthRandom r)
        {
            var x = Dsp.Silence(0.9f);
            T(x, Wave.Sine, 0f, 150f, Envelope.Hit(0.14f), 0.7f, 90f, 0.03f);
            P(x, 0f, Dsp.Midi(62f), 0.6f, 0.45f, S(ref r), 0.45f, 0.996f);
            P(x, 0.09f, Dsp.Midi(69f), 0.6f, 0.5f, S(ref r), 0.45f, 0.996f);
            T(x, Wave.Sine, 0.09f, Dsp.Midi(81f), new Envelope(0.005f, 0.6f), 0.22f, fmRatio: 3f, fmIndex: 1.2f, fmDecay: 0.1f);
            T(x, Wave.Sine, 0.09f, Dsp.Midi(74f), new Envelope(0.005f, 0.6f), 0.22f, fmRatio: 2f, fmIndex: 0.8f, fmDecay: 0.1f);

            return Room(x, 0.5f, 0.2f, 0.5f);
        }

        private static float[] WaveHorn(ref SynthRandom r)
        {
            var x = Dsp.Silence(1.9f);
            var horn = new Envelope(0.14f, 0.3f, 0.75f, 0.8f, 0.45f);
            T(x, Wave.Saw, 0f, Dsp.Midi(50f), horn, 0.35f, vibratoHz: 4.5f, vibratoCents: 8f);
            T(x, Wave.Saw, 0.02f, Dsp.Midi(57f), horn, 0.25f, vibratoHz: 4.8f, vibratoCents: 8f);
            T(x, Wave.Square, 0f, Dsp.Midi(38f), horn, 0.15f, vibratoHz: 4.5f, vibratoCents: 6f);
            Dsp.Filter(x, FilterKind.LowPass, 350f, 1.6f, 1700f, 0.25f);
            N(x, 0f, new Envelope(0.1f, 0.4f), 0.05f, S(ref r), FilterKind.BandPass, 1200f, 1f);

            return Room(x, 0.75f, 0.3f, 1f, 0.5f);
        }

        private static float[] Cadence(ref SynthRandom r, float[] notes, float step, bool bright)
        {
            var x = Dsp.Silence(2.2f);

            for (int i = 0; i < notes.Length; i++)
            {
                float hz = Dsp.Midi(notes[i]);
                P(x, i * step, hz, 1.4f, 0.5f, S(ref r), bright ? 0.5f : 0.3f, 0.997f);
                T(x, Wave.Sine, i * step, hz, new Envelope(0.005f, bright ? 1.2f : 0.9f), bright ? 0.18f : 0.1f, fmRatio: bright ? 3f : 1.5f, fmIndex: 1f, fmDecay: 0.2f);
            }

            float root = Dsp.Midi(bright ? 50f : 45f);
            var pad = new Envelope(0.25f, 0.3f, 0.7f, 0.6f, 0.7f);
            T(x, Wave.Saw, notes.Length * step * 0.5f, root, pad, 0.18f, vibratoHz: 0.3f, vibratoCents: 6f);
            T(x, Wave.Saw, notes.Length * step * 0.5f, root * (bright ? 1.5f : 1.189f), pad, 0.12f, vibratoHz: 0.4f, vibratoCents: 6f);
            Dsp.Filter(x, FilterKind.LowPass, bright ? 2600f : 1100f, 0.8f);

            return Room(x, 0.75f, 0.32f, 1.1f, 0.4f);
        }

        private static float[] BarLand(ref SynthRandom r)
        {
            var x = Dsp.Silence(0.3f);
            T(x, Wave.Sine, 0f, 320f, Envelope.Hit(0.07f), 0.8f, 200f, 0.02f);
            P(x, 0.005f, Dsp.Midi(74f), 0.25f, 0.3f, S(ref r), 0.4f, 0.993f);

            return x;
        }

        private static float[] EveryoneIn(ref SynthRandom r)
        {
            var x = Dsp.Silence(1.5f);
            T(x, Wave.Sine, 0f, Dsp.Midi(81f), Envelope.Hit(1.1f), 0.35f, fmRatio: 3.5f, fmIndex: 1.3f, fmDecay: 0.15f);
            T(x, Wave.Sine, 0.18f, Dsp.Midi(86f), Envelope.Hit(1.1f), 0.35f, fmRatio: 3.5f, fmIndex: 1.3f, fmDecay: 0.15f);
            P(x, 0.18f, Dsp.Midi(62f), 0.9f, 0.3f, S(ref r), 0.4f, 0.997f);

            return Room(x, 0.7f, 0.3f, 0.9f, 0.3f);
        }

        private static float[] GoldTick()
        {
            var x = Dsp.Silence(0.07f);
            T(x, Wave.Sine, 0f, 3300f, Envelope.Hit(0.04f), 0.5f, fmRatio: 2.76f, fmIndex: 1.1f, fmDecay: 0.02f);

            return x;
        }
    }
}
