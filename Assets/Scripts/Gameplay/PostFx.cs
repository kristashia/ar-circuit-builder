using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CircuitBuilder.Gameplay
{
    /// <summary>Global post-processing. In AR only bloom is used so the live camera image keeps its natural colours.</summary>
    public static class PostFx
    {
        public static Volume Create(bool ar)
        {
            var volume = new GameObject("PostFx").AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(ar ? 0.8f : 1f);
            bloom.threshold.Override(1.1f);
            bloom.scatter.Override(0.65f);
            if (!ar)
            {
                profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
                var color = profile.Add<ColorAdjustments>(true);
                color.postExposure.Override(0.4f);
                color.contrast.Override(14f);
                color.saturation.Override(12f);
                var vignette = profile.Add<Vignette>(true);
                vignette.intensity.Override(0.3f);
                vignette.smoothness.Override(0.5f);
            }
            volume.profile = profile;
            return volume;
        }
    }
}
