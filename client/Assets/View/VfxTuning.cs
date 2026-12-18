using UnityEngine;

namespace View
{
    public static class VfxTuning
    {
        public const int DecorationMemory = 48;

        public const int LiveEffects = 700;

        public const float Glow = 3.2f;

        public const float SoftGlow = 1.6f;

        public const float OrbCore = 0.26f;

        public const float OrbHalo = 0.55f;

        public const float OrbCoreIntensity = 3f;

        public const float OrbHaloIntensity = 1.3f;

        public static Color OrbColour => new Color(0.42f, 0.16f, 1f, 1f);

        public static Color ShellSmokeColour => new Color(0.32f, 0.3f, 0.29f, 0.85f);

        public static Color ShellFuseColour => new Color(1f, 0.62f, 0.25f, 1f);

        public const int ShellPuffs = 6;

        public const float ShellSpin = 540f;

        public const float ShellStreakLength = 2.2f;

        public const float ShellStreakWidth = 0.22f;

        public const float ShellStreakIntensity = 2.4f;

        public const float ShellPuffSpacing = 0.07f;

        public const float ShellPuffSmallest = 0.22f;

        public const float ShellPuffLargest = 0.6f;

        public const float ArrowMetresPerTick = 2.6f;

        public const int ArrowShortestFlight = 2;

        public const int ArrowLongestFlight = 6;

        public const int BoltFlight = 2;

        public const float StreakLength = 2.6f;

        public const float StreakWidth = 0.12f;

        public const int SlashTicks = 7;

        public const float SlashSize = 2.1f;

        public const float CleaveSize = 3.1f;

        public const float SlashSweep = 110f;

        public const int ImpactTicks = 9;

        public const float ImpactSize = 1f;

        public const float ImpactGravity = 9f;

        public const int ShockwaveTicks = 10;

        public const float ShockwaveHeight = 0.45f;

        public const int DebrisTicks = 14;

        public const int SmokeTicks = 22;

        public const float AfflictionMarkDiameter = 1.3f;

        public const float AfflictionRingHeight = 0.3f;

        public const float AfflictionStripHeight = 0.55f;

        public const float SlowedMarkDiameter = 0.9f;

        public const float SlowedMarkHeight = 0.14f;

        public const float ExposedMarkDiameter = 0.8f;

        public const float ExposedMarkHeight = 0.6f;

        public const float ExposedMarkThickness = 3f;

        public const float AfflictionMarkGlow = 1.8f;

        public const float KnifeSpin = 75f;

        public const int HitFlashTicks = 5;

        public const float HitFlashIntensity = 2.6f;

        public const float HitSquash = 0.14f;

        public const int MotesTicks = 24;

        public static Color SlashColour => new Color(0.82f, 0.92f, 1f, 1f);

        public static Color CleaveColour => new Color(1f, 0.55f, 0.22f, 1f);

        public static Color SmiteColour => new Color(1f, 0.86f, 0.42f, 1f);

        public static Color ThornColour => new Color(0.45f, 1f, 0.35f, 1f);

        public static Color ArrowStreakColour => new Color(1f, 0.95f, 0.8f, 1f);

        public static Color KnifeStreakColour => new Color(0.75f, 0.85f, 1f, 1f);

        public static Color DebrisColour => new Color(0.36f, 0.3f, 0.24f, 1f);

        public static Color SmokeColour => new Color(0.4f, 0.38f, 0.36f, 0.6f);

        public static Color BoneColour => new Color(0.92f, 0.88f, 0.76f, 1f);

        public static Color HitFlashColour => new Color(1f, 0.92f, 0.85f, 1f);

        public const float PresenceReferenceDistance = 9f;

        public const float PresenceLargest = 2.5f;

        public static float PresenceAt(float cameraDistance) =>
            Mathf.Clamp(cameraDistance / PresenceReferenceDistance, 1f, PresenceLargest);
    }
}
