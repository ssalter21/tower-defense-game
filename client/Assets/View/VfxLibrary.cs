using UnityEngine;

namespace View
{
    public static class VfxLibrary
    {
        private static Mesh _box;
        private static Mesh _flare;
        private static Mesh _shards;
        private static Mesh _debris;
        private static Mesh _bones;
        private static Mesh _orb;
        private static Mesh _streak;
        private static Mesh _slash;
        private static Mesh _ring;
        private static Mesh _hex;
        private static Mesh _dome;
        private static Mesh _spikes;
        private static Mesh _motes;
        private static Mesh _smoke;

        public static Mesh Box => _box != null ? _box : _box = VfxMeshes.Orb("VfxBox", 4);

        public static Mesh Flare => _flare != null ? _flare : _flare = VfxMeshes.Flare("VfxFlare", 14, 7);

        public static Mesh Shards => _shards != null ? _shards : _shards = VfxMeshes.Shards("VfxShards", 18, 11, 0.07f, 4.2f, 0.45f, 0.08f);

        public static Mesh Debris => _debris != null ? _debris : _debris = VfxMeshes.Shards("VfxDebris", 22, 23, 0.11f, 5f, 0.9f, 0.25f);

        public static Mesh Bones => _bones != null ? _bones : _bones = VfxMeshes.Shards("VfxBones", 16, 31, 0.1f, 2.6f, 0.85f, 0.2f);

        public static Mesh Orb => _orb != null ? _orb : _orb = VfxMeshes.Orb("VfxOrb", 12);

        public static Mesh Streak => _streak != null ? _streak : _streak = VfxMeshes.Streak("VfxStreak", 8);

        public static Mesh Slash => _slash != null ? _slash : _slash = VfxMeshes.Slash("VfxSlash", 150f, 20, 0.16f, 0.03f);

        public static Mesh Ring => _ring != null ? _ring : _ring = VfxMeshes.Ring("VfxRing", 40, 1f, 0.06f);

        public static Mesh Hex => _hex != null ? _hex : _hex = VfxMeshes.Ring("VfxHex", 6, 1f, 0.08f);

        public static Mesh Dome => _dome != null ? _dome : _dome = VfxMeshes.Dome("VfxDome", 28, 8);

        public static Mesh Spikes => _spikes != null ? _spikes : _spikes = VfxMeshes.Spikes("VfxSpikes", 14, 41, 0.42f, 0.55f, 0.06f);

        public static Mesh Motes => _motes != null ? _motes : _motes = VfxMeshes.Motes("VfxMotes", 26, 53, 0.035f, 0.45f, 1.6f);

        public static Mesh Smoke => _smoke != null ? _smoke : _smoke = VfxMeshes.Motes("VfxSmoke", 9, 61, 0.12f, 0.3f, 1.2f);
    }
}
