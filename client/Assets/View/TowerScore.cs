using System;
using UnityEngine;

namespace View
{
    [Serializable]
    public sealed class TowerScore
    {
        public const float SlowestSpeed = 0.8f;

        public const float FastestSpeed = 1.25f;

        public const float BlendInTicks = 4f;

        public const float BlendOutTicks = 6f;

        [SerializeField]
        private int unitId;

        [SerializeField]
        private float windupRelease;

        [SerializeField]
        private float backswingRelease = -1f;

        [SerializeField]
        private float speed = 1f;

        [SerializeField]
        private GameObject shot;

        [SerializeField]
        private float shotScale = 1f;

        [SerializeField]
        private float arc = 0.2f;

        public int UnitId => unitId;

        public float WindupRelease => windupRelease;

        public bool ReleasesIntoBackswingClip => backswingRelease >= 0f;

        public float BackswingRelease => backswingRelease;

        public float Speed => speed;

        public GameObject Shot => shot;

        public float ShotScale => shotScale;

        public float Arc => arc;

        public static TowerScore Of(
            int unitId,
            float windupRelease,
            float backswingRelease,
            float speed,
            GameObject shot = null,
            float shotScale = 1f,
            float arc = 0.2f) =>
            new TowerScore
            {
                unitId = unitId,
                windupRelease = windupRelease,
                backswingRelease = backswingRelease,
                speed = speed,
                shot = shot,
                shotScale = shotScale,
                arc = arc,
            };

        public float TicksBeforeRelease => windupRelease / speed * Sim.Match.TicksPerSecond;

        public ScoreSample Sample(float ticksSinceRelease, float ticksIntoWindup, float windupLength, float followLength)
        {
            float seconds = ticksSinceRelease / Sim.Match.TicksPerSecond * speed;

            if (ticksSinceRelease < 0f)
            {
                float time = windupRelease + seconds;
                float sinceClipStart = ticksSinceRelease + TicksBeforeRelease;
                float weight = Mathf.Clamp01((sinceClipStart + BlendInTicks) / BlendInTicks);

                if (!float.IsInfinity(ticksIntoWindup))
                {
                    weight = Mathf.Min(weight, Mathf.Clamp01((ticksIntoWindup + 1f) / BlendInTicks));
                }

                return new ScoreSample(false, Mathf.Clamp(time, 0f, windupLength), weight);
            }

            bool intoBackswing = ReleasesIntoBackswingClip;
            float start = intoBackswing ? backswingRelease : windupRelease;
            float end = intoBackswing ? followLength : windupLength;
            float at = Mathf.Min(start + seconds, end);
            float ticksLeft = (end - (start + seconds)) / speed * Sim.Match.TicksPerSecond;

            return new ScoreSample(intoBackswing, at, Mathf.Clamp01((ticksLeft + BlendOutTicks) / BlendOutTicks));
        }
    }

    public readonly struct ScoreSample
    {
        public ScoreSample(bool backswingClip, float clipSeconds, float weight)
        {
            BackswingClip = backswingClip;
            ClipSeconds = clipSeconds;
            Weight = weight;
        }

        public bool BackswingClip { get; }

        public float ClipSeconds { get; }

        public float Weight { get; }
    }
}
