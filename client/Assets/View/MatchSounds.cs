using UnityEngine;

namespace View
{
    public struct SoundCue
    {
        public Sound Sound;

        public int Tick;

        public int Entity;

        public Vector3 At;

        public bool Placed;

        public int Variant;

        public float Pitch;

        public float Volume;
    }

    public sealed class MatchSounds
    {
        public const int Capacity = 512;

        private readonly SoundCue[] _ready = new SoundCue[Capacity];

        private readonly SoundCue[] _waiting = new SoundCue[Capacity];

        private int _readyCount;

        private int _waitingCount;

        public int Tick { get; private set; }

        public bool Hushed { get; set; }

        public float Speed { get; set; }

        public bool Halted => Speed <= 0f;

        public bool Attacking { get; set; }

        public int Dropped { get; private set; }

        public int Cued { get; private set; }

        public int Count => _readyCount;

        public int Waiting => _waitingCount;

        public SoundCue this[int index] => _ready[index];

        public void Consume() => _readyCount = 0;

        public void Hear(int tick)
        {
            Tick = tick;

            for (int index = _waitingCount - 1; index >= 0; index--)
            {
                if (_waiting[index].Tick > tick)
                {
                    continue;
                }

                Push(_ready, ref _readyCount, _waiting[index]);
                _waiting[index] = _waiting[_waitingCount - 1];
                _waitingCount--;
            }
        }

        public void Cue(Sound sound, int entity, Vector3 at, int delayTicks = 0) =>
            Cue(sound, entity, at, true, delayTicks);

        public void Cue(Sound sound, int entity) => Cue(sound, entity, Vector3.zero, false, 0);

        private void Cue(Sound sound, int entity, Vector3 at, bool placed, int delayTicks)
        {
            if (Hushed || sound == Sound.None)
            {
                return;
            }

            int tick = Tick + Mathf.Max(0, delayTicks);
            SoundCue cue = Vary(sound, tick, entity);
            cue.At = at;
            cue.Placed = placed;
            Cued++;

            if (tick <= Tick)
            {
                Push(_ready, ref _readyCount, cue);
            }
            else
            {
                Push(_waiting, ref _waitingCount, cue);
            }
        }

        public void Finish(int leaked)
        {
            bool won = Attacking ? leaked > 0 : leaked == 0;
            Cue(won ? Sound.RoundWon : Sound.RoundLost, 0);
        }

        public int Generation { get; private set; }

        public void Clear()
        {
            _readyCount = 0;
            _waitingCount = 0;
            Generation++;
        }

        public static SoundCue Vary(Sound sound, int tick, int entity)
        {
            uint hash = (uint)tick * 2654435761u;
            hash ^= (uint)entity * 2246822519u;
            hash ^= (uint)sound * 3266489917u;
            hash ^= hash >> 15;
            hash *= 668265263u;
            hash ^= hash >> 13;
            int variants = Mathf.Max(1, SoundRecipes.VariantsOf(sound));
            bool varies = SoundRecipes.BusOf(sound) == SoundBus.Effects;

            return new SoundCue
            {
                Sound = sound,
                Tick = tick,
                Entity = entity,
                Variant = (int)(hash % (uint)variants),
                Pitch = varies ? 1f + ((((hash >> 8) & 255u) / 255f) - 0.5f) * 0.07f : 1f,
                Volume = varies ? 1f - ((((hash >> 16) & 255u) / 255f) * 0.18f) : 1f,
            };
        }

        private void Push(SoundCue[] into, ref int count, SoundCue cue)
        {
            if (count >= into.Length)
            {
                Dropped++;

                return;
            }

            into[count++] = cue;
        }
    }
}
