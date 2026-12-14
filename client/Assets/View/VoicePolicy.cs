using System;

namespace View
{
    public sealed class VoicePolicy
    {
        public const int FrameBudget = 8;

        public const float QuietestGain = 0.06f;

        private readonly int[] _active = new int[SoundRecipes.Count];

        private readonly float[] _lastStart = new float[SoundRecipes.Count];

        public VoicePolicy()
        {
            for (int index = 0; index < _lastStart.Length; index++)
            {
                _lastStart[index] = float.NegativeInfinity;
            }
        }

        public int StartedThisFrame { get; private set; }

        public int Active(Sound sound) => _active[(int)sound];

        public static int MaxVoices(Sound sound)
        {
            switch (sound)
            {
                case Sound.LeakSting:
                case Sound.Shimmer:
                case Sound.Raise:
                    return 2;
                case Sound.Explosion:
                case Sound.HitLight:
                case Sound.Slam:
                case Sound.MortarLaunch:
                    return 3;
                default:
                    return SoundRecipes.BusOf(sound) == SoundBus.Interface ? 2 : 4;
            }
        }

        public static int Priority(Sound sound)
        {
            switch (sound)
            {
                case Sound.LeakSting:
                case Sound.Explosion:
                case Sound.RoundWon:
                case Sound.RoundLost:
                    return 0;
                case Sound.HitLight:
                case Sound.Shimmer:
                    return 2;
                default:
                    return 1;
            }
        }

        public static float Gap(Sound sound, float speed)
        {
            float gap;

            switch (sound)
            {
                case Sound.Shimmer:
                    gap = 0.5f;
                    break;
                case Sound.LeakSting:
                    gap = 0.12f;
                    break;
                case Sound.HitLight:
                    gap = 0.05f;
                    break;
                case Sound.Hover:
                case Sound.GoldTick:
                    gap = 0.035f;
                    break;
                default:
                    gap = 0.03f;
                    break;
            }

            return SoundRecipes.BusOf(sound) == SoundBus.Effects ? gap * Math.Max(1f, speed) : gap;
        }

        public void BeginFrame() => StartedThisFrame = 0;

        public bool Admit(Sound sound, float now, float speed)
        {
            int index = (int)sound;

            if (SoundRecipes.BusOf(sound) == SoundBus.Effects && StartedThisFrame >= FrameBudget)
            {
                return false;
            }

            return _active[index] < MaxVoices(sound) && now - _lastStart[index] >= Gap(sound, speed);
        }

        public float Gain(Sound sound) => 1f / (1f + (0.5f * _active[(int)sound]));

        public void Started(Sound sound, float now)
        {
            int index = (int)sound;
            _active[index]++;
            _lastStart[index] = now;

            if (SoundRecipes.BusOf(sound) == SoundBus.Effects)
            {
                StartedThisFrame++;
            }
        }

        public void Ended(Sound sound)
        {
            int index = (int)sound;
            _active[index] = Math.Max(0, _active[index] - 1);
        }
    }
}
