using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TheShift
{
    /// <summary>Global post-processing built at runtime: soft bloom, filmic tone mapping, and the fall's effects.</summary>
    public sealed class PostFx : MonoBehaviour
    {
        public static PostFx Instance { get; private set; }

        private Vignette _vignette;
        private ChromaticAberration _chromatic;
        private ColorAdjustments _color;
        private Bloom _bloom;
        private float _baseVignette = 0.22f;

        public float FallAmount { get; set; }
        public float EndingAmount { get; set; }

        private void Awake()
        {
            Instance = this;
        }

        public void Initialise()
        {
            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Shift post";

            _bloom = profile.Add<Bloom>(true);
            _bloom.threshold.Override(1.05f);
            _bloom.intensity.Override(0.55f);
            _bloom.scatter.Override(0.68f);
            _bloom.tint.Override(new Color(1f, 0.9f, 0.82f));
            _bloom.highQualityFiltering.Override(false);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            _color = profile.Add<ColorAdjustments>(true);
            _color.postExposure.Override(0.05f);
            _color.contrast.Override(18f);
            _color.saturation.Override(20f);

            var lift = profile.Add<LiftGammaGain>(true);
            lift.lift.Override(new Vector4(1f, 0.98f, 1.02f, 0.0f));
            lift.gain.Override(new Vector4(1.02f, 1f, 0.97f, 0f));

            _vignette = profile.Add<Vignette>(true);
            _vignette.intensity.Override(_baseVignette);
            _vignette.smoothness.Override(0.45f);
            _vignette.color.Override(new Color(0.12f, 0.06f, 0.08f));

            _chromatic = profile.Add<ChromaticAberration>(true);
            _chromatic.intensity.Override(0f);

            volume.sharedProfile = profile;
        }

        private void Update()
        {
            if (_vignette == null)
            {
                return;
            }
            _vignette.intensity.value = _baseVignette + FallAmount * 0.25f;
            _chromatic.intensity.value = FallAmount * 0.6f;
            _bloom.intensity.value = 0.55f + EndingAmount * 0.6f;
        }
    }
}
