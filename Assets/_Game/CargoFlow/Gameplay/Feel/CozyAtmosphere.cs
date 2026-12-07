using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CargoFlow.Gameplay.Feel
{
    /// <summary>
    /// The warm air of a level: a gentle camera grade (a touch warmer, softer contrast, a quiet vignette, a little bloom
    /// on desktop) and slow, glowing dust motes drifting over the board. Made at runtime; the render pipeline assets
    /// and the scene files are not changed. Presentation only.
    /// </summary>
    public sealed class CozyAtmosphere : MonoBehaviour
    {
        public const string SoftMaterialPath = "CargoFlowFeel/MAT_CF_FeelSoft";

        private VolumeProfile _profile;

        public Volume Volume { get; private set; }
        public ParticleSystem Motes { get; private set; }

        public static CozyAtmosphere Create(Transform parent, Camera camera, Bounds board)
        {
            var go = new GameObject("CozyAtmosphere");
            go.transform.SetParent(parent, false);
            var atmosphere = go.AddComponent<CozyAtmosphere>();
            atmosphere.BuildGrade(camera);
            atmosphere.BuildMotes(board);
            return atmosphere;
        }

        private void BuildGrade(Camera camera)
        {
            if (camera != null)
            {
                UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
                if (data != null) data.renderPostProcessing = true;
            }

            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "CF_CozyGrade";
            _profile.hideFlags = HideFlags.DontSave;

            ColorAdjustments colour = _profile.Add<ColorAdjustments>(true);
            colour.postExposure.Override(0.06f);
            colour.contrast.Override(-4f);       // softer, like late afternoon light
            colour.saturation.Override(6f);
            colour.colorFilter.Override(new Color(1f, 0.965f, 0.91f)); // lamp-lit workshop

            WhiteBalance balance = _profile.Add<WhiteBalance>(true);
            balance.temperature.Override(12f);

            Vignette vignette = _profile.Add<Vignette>(true);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.5f);
            vignette.color.Override(new Color(0.24f, 0.15f, 0.09f)); // a brown edge, like an old photo

            if (!Application.isMobilePlatform) // bloom costs extra passes; phones keep the cheap uber pass only
            {
                Bloom bloom = _profile.Add<Bloom>(true);
                bloom.threshold.Override(0.95f);
                bloom.intensity.Override(0.3f);
                bloom.scatter.Override(0.6f);
                bloom.tint.Override(new Color(1f, 0.92f, 0.8f));
                bloom.highQualityFiltering.Override(false);
            }

            Volume = gameObject.AddComponent<Volume>();
            Volume.isGlobal = true;
            Volume.priority = 10f;
            Volume.sharedProfile = _profile;
        }

        private void BuildMotes(Bounds board)
        {
            Material material = Resources.Load<Material>(SoftMaterialPath);
            if (material == null) return; // no soft material: no motes rather than hard squares

            var go = new GameObject("DustMotes");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(board.center.x, board.max.y + 0.9f, board.center.z);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.prewarm = true;
            main.maxParticles = 48;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.08f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.8f, 0.55f), new Color(1f, 0.88f, 0.65f, 0.35f));
            main.gravityModifier = -0.004f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;

            var emission = system.emission;
            emission.rateOverTime = 5f;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(board.size.x + 2f, 1.6f, board.size.z + 2f);

            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.25f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (!FeelSettings.ReducedMotion) system.Play();
            Motes = system;
        }

        private void OnDestroy()
        {
            if (_profile != null) Destroy(_profile);
        }
    }
}
