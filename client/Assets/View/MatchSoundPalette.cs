namespace View
{
    public static class MatchSoundPalette
    {
        public static Sound Shot(ShotSignature shot)
        {
            switch (shot)
            {
                case ShotSignature.LongShot: return Sound.CrossbowShot;
                case ShotSignature.ThrownKnife: return Sound.KnifeThrow;
                case ShotSignature.MagicBolt: return Sound.MagicCast;
                case ShotSignature.Arrow: return Sound.BowRelease;
                case ShotSignature.Slash: return Sound.Slash;
                case ShotSignature.Cleave: return Sound.Cleave;
                case ShotSignature.Smite: return Sound.SmiteCast;
                case ShotSignature.Lobbed: return Sound.MortarLaunch;
                case ShotSignature.Thorn: return Sound.ThornShot;
                default: return Sound.Tracer;
            }
        }

        public static Sound Impact(ShotSignature shot)
        {
            switch (shot)
            {
                case ShotSignature.LongShot: return Sound.BoltHit;
                case ShotSignature.ThrownKnife: return Sound.KnifeHit;
                case ShotSignature.MagicBolt: return Sound.ArcaneHit;
                case ShotSignature.Arrow: return Sound.ArrowHit;
                case ShotSignature.Smite: return Sound.HolyHit;
                case ShotSignature.Thorn: return Sound.ThornHit;
                case ShotSignature.Slash:
                case ShotSignature.Cleave:
                case ShotSignature.Lobbed:
                    return Sound.None;
                default: return Sound.HitLight;
            }
        }

        public static Sound Bubble(BubbleSignature bubble)
        {
            switch (bubble)
            {
                case BubbleSignature.GroundShock: return Sound.Slam;
                case BubbleSignature.OvergrowthRoots: return Sound.ThornHit;
                default: return Sound.Shimmer;
            }
        }
    }
}
