using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace View
{
    public static class MatchLook
    {
        public const string ObjectName = "Look";

        public const string ProfileName = "MatchLook";

        public const TonemappingMode Tonemapper = TonemappingMode.Neutral;

        public const float PostExposure = 0.25f;

        public const float Contrast = 18f;

        public const float Saturation = 0f;

        public const float Temperature = 0f;

        public const float BloomThreshold = 1.1f;

        public const float BloomIntensity = 0.25f;

        public const float BloomScatter = 0.6f;

        public const float VignetteIntensity = 0.2f;

        public const float VignetteSmoothness = 0.45f;

        private static VolumeProfile _built;

        public static VolumeProfile Profile()
        {
            if (_built != null)
            {
                return _built;
            }

            _built = ScriptableObject.CreateInstance<VolumeProfile>();
            _built.name = ProfileName;
            _built.hideFlags = HideFlags.DontSave;
            Fill(_built);

            return _built;
        }

        public static void Fill(VolumeProfile profile)
        {
            Tonemapping tonemapping = profile.Add<Tonemapping>(overrides: true);
            tonemapping.mode.value = Tonemapper;

            ColorAdjustments colour = profile.Add<ColorAdjustments>(overrides: true);
            colour.postExposure.value = PostExposure;
            colour.contrast.value = Contrast;
            colour.saturation.value = Saturation;
            colour.hueShift.value = 0f;
            colour.colorFilter.value = Color.white;

            WhiteBalance balance = profile.Add<WhiteBalance>(overrides: true);
            balance.temperature.value = Temperature;
            balance.tint.value = 0f;

            Bloom bloom = profile.Add<Bloom>(overrides: true);
            bloom.threshold.value = BloomThreshold;
            bloom.intensity.value = BloomIntensity;
            bloom.scatter.value = BloomScatter;
            bloom.tint.value = Color.white;
            bloom.highQualityFiltering.value = true;
            bloom.dirtIntensity.value = 0f;

            Vignette vignette = profile.Add<Vignette>(overrides: true);
            vignette.color.value = Color.black;
            vignette.center.value = new Vector2(0.5f, 0.5f);
            vignette.intensity.value = VignetteIntensity;
            vignette.smoothness.value = VignetteSmoothness;
            vignette.rounded.value = false;

            MotionBlur motion = profile.Add<MotionBlur>(overrides: true);
            motion.intensity.value = 0f;

            DepthOfField depth = profile.Add<DepthOfField>(overrides: true);
            depth.mode.value = DepthOfFieldMode.Off;
        }

        public static Volume Build(Transform parent, VolumeProfile supplied)
        {
            var host = new GameObject(ObjectName);
            host.transform.SetParent(parent, worldPositionStays: false);

            var volume = host.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.weight = 1f;
            volume.sharedProfile = supplied != null ? supplied : Profile();

            return volume;
        }
    }
}
