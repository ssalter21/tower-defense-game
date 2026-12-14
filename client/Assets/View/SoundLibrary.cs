using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace View
{
    public static class SoundLibrary
    {
        private static float[][][] _effects;

        private static float[][] _beds;

        private static Task _work;

        private static readonly object Gate = new object();

        public static long RenderMilliseconds { get; private set; } = -1;

        public static string Fault { get; private set; }

        public static bool IsComplete => Volatile.Read(ref _finished) == 1;

        private static int _finished;

        public static void Begin()
        {
            lock (Gate)
            {
                if (_work != null)
                {
                    return;
                }

                _effects = new float[SoundRecipes.Count][][];
                _beds = new float[Enum.GetValues(typeof(MusicBed)).Length][];

                for (int sound = 0; sound < SoundRecipes.Count; sound++)
                {
                    _effects[sound] = new float[SoundRecipes.VariantsOf((Sound)sound)][];
                }

                _work = Task.Run(RenderAll);
            }
        }

        public static void RenderNow()
        {
            Begin();
            _work.Wait();
        }

        public static float[] Effect(Sound sound, int variant)
        {
            float[][] variants = _effects?[(int)sound];

            return variants == null || variant >= variants.Length ? null : Volatile.Read(ref variants[variant]);
        }

        public static float[] Bed(MusicBed bed) => _beds == null ? null : Volatile.Read(ref _beds[(int)bed]);

        private static void RenderAll()
        {
            var clock = Stopwatch.StartNew();

            try
            {
                for (int sound = 1; sound < SoundRecipes.Count; sound++)
                {
                    for (int variant = 0; variant < _effects[sound].Length; variant++)
                    {
                        Volatile.Write(ref _effects[sound][variant], SoundRecipes.Render((Sound)sound, variant));
                    }
                }

                Volatile.Write(ref _beds[(int)MusicBed.Sea], MusicScore.Render(MusicBed.Sea));
                Volatile.Write(ref _beds[(int)MusicBed.Build], MusicScore.Render(MusicBed.Build));
                Volatile.Write(ref _beds[(int)MusicBed.Watch], MusicScore.Render(MusicBed.Watch));
            }
            catch (Exception fault)
            {
                Fault = fault.ToString();
            }

            RenderMilliseconds = clock.ElapsedMilliseconds;
            Volatile.Write(ref _finished, 1);
        }
    }
}
