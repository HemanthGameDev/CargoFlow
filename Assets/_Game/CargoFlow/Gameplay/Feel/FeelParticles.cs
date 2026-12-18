using UnityEngine;

namespace CargoFlow.Gameplay.Feel
{
    /// <summary>
    /// Three pooled, world-space particle systems built in code: a puff of dust where a piece is set down, a burst of
    /// sparks where a parcel is delivered, and confetti over the board for a win. Each effect is a single Emit call from an
    /// event that really happened; nothing spawns per frame. Dust is soft and round and sparks are little stars (two
    /// small alpha-blended textures, a few dozen particles at most); the confetti stays opaque to keep overdraw cheap.
    /// </summary>
    public sealed class FeelParticles : MonoBehaviour
    {
        public const string MaterialPath = "CargoFlowFeel/MAT_CF_FeelParticle";
        public const string SoftPath = "CargoFlowFeel/MAT_CF_FeelSoft", SparkPath = "CargoFlowFeel/MAT_CF_FeelSpark";

        private static readonly Color[] Confetti =
        {
            new Color32(0xE8, 0xB0, 0x3A, 0xFF), // amber
            new Color32(0x3F, 0x9C, 0x9F, 0xFF), // teal
            new Color32(0xC8, 0x6F, 0x4A, 0xFF), // terracotta
            new Color32(0x8F, 0xA6, 0x7A, 0xFF), // sage
            new Color32(0xF2, 0xE8, 0xD5, 0xFF), // cream
        };

        private ParticleSystem _dust, _sparks, _confetti;
        private bool _textured;

        /// <summary>True when the soft dust and star sparks are in use (their materials were found).</summary>
        public bool Textured => _textured;

        public static FeelParticles Create(Transform parent)
        {
            var go = new GameObject("FeelParticles");
            go.transform.SetParent(parent, false);
            var particles = go.AddComponent<FeelParticles>();
            particles.Build();
            return particles;
        }

        private void Build()
        {
            Material material = Resources.Load<Material>(MaterialPath);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader != null) material = new Material(shader);
            }

            Material soft = Resources.Load<Material>(SoftPath);
            Material spark = Resources.Load<Material>(SparkPath);
            _textured = soft != null && spark != null;
            if (!_textured) soft = spark = material;

            _dust = NewSystem("Dust", soft, 64, 0.45f, 0.4f);
            var dustSize = _dust.sizeOverLifetime;
            dustSize.enabled = true;
            dustSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            _sparks = NewSystem("Sparks", spark, 128, 0.7f, 2.8f);
            var sparkSize = _sparks.sizeOverLifetime;
            sparkSize.enabled = true;
            sparkSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            _confetti = NewSystem("Confetti", material, 560, 3.2f, 0.55f); // room for the board shower and the receivers' cannons
            var spin = _confetti.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var noise = _confetti.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.8f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var drag = _confetti.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.2f;
        }

        private ParticleSystem NewSystem(string name, Material material, int max, float lifetime, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = true; // always simulating, never emitting by itself: Emit calls show up at once
            main.maxParticles = max;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.7f, lifetime);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = system.emission;
            emission.enabled = false; // only explicit Emit calls
            var shape = system.shape;
            shape.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            system.Play();
            return system;
        }

        /// <summary>Low cream dust kicked up around a piece set down.</summary>
        public void Dust(Vector3 position)
        {
            var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                emit.position = position + dir * 0.35f + Vector3.up * 0.03f;
                emit.velocity = dir * Random.Range(0.5f, 1.1f) + Vector3.up * Random.Range(0.3f, 0.7f);
                emit.startSize = Random.Range(0.06f, 0.12f) * (_textured ? 2.2f : 1f); // a soft puff reads smaller than a square
                emit.startColor = new Color(0.93f, 0.88f, 0.78f, _textured ? 0.8f : 1f);
                _dust.Emit(emit, 1);
            }
        }

        /// <summary>A few warm glints rising off a piece that has just been set down.</summary>
        public void Glints(Vector3 position, int count = 7)
        {
            var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                emit.position = position + dir * 0.3f + Vector3.up * 0.12f;
                emit.velocity = dir * Random.Range(0.3f, 0.7f) + Vector3.up * Random.Range(1.2f, 2f);
                emit.startSize = Random.Range(0.04f, 0.07f) * (_textured ? 2.4f : 1f);
                emit.startColor = i % 2 == 0 ? new Color(1f, 0.95f, 0.78f, 1f) : new Color(1f, 0.82f, 0.4f, 1f);
                emit.startLifetime = Random.Range(0.35f, 0.5f);
                emit.rotation = Random.Range(0f, 360f);
                _sparks.Emit(emit, 1);
            }
        }

        /// <summary>A parcel hitting the floor: a wide ring of dust and a spray of cardboard bits.</summary>
        public void Impact(Vector3 position, Color colour)
        {
            var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                emit.position = position + dir * 0.25f + Vector3.up * 0.04f;
                emit.velocity = dir * Random.Range(1f, 1.9f) + Vector3.up * Random.Range(0.2f, 0.6f);
                emit.startSize = Random.Range(0.1f, 0.18f) * (_textured ? 2.2f : 1f);
                emit.startColor = new Color(0.9f, 0.84f, 0.72f, _textured ? 0.85f : 1f);
                _dust.Emit(emit, 1);
            }
            for (int i = 0; i < 10; i++)
            {
                Vector3 dir = Random.insideUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.9f;
                emit.position = position + Vector3.up * 0.1f;
                emit.velocity = dir.normalized * Random.Range(1.5f, 2.6f);
                emit.startSize = Random.Range(0.05f, 0.09f) * (_textured ? 2f : 1f);
                emit.startColor = i % 2 == 0 ? new Color(0.85f, 0.7f, 0.5f, 1f) : colour;
                emit.rotation = Random.Range(0f, 360f);
                _sparks.Emit(emit, 1);
            }
        }

        /// <summary>A short upward burst in the parcel's colour mixed with warm white: a delivery.</summary>
        public void Sparks(Vector3 position, Color colour, int count = 22)
        {
            var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.insideUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.8f;
                emit.position = position;
                emit.velocity = dir.normalized * Random.Range(1.4f, 2.8f);
                emit.startSize = Random.Range(0.05f, 0.1f) * (_textured ? 2.4f : 1f);
                emit.startColor = i % 3 == 0 ? new Color(1f, 0.97f, 0.88f, 1f) : colour;
                emit.rotation = Random.Range(0f, 360f);
                _sparks.Emit(emit, 1);
            }
            if (!_textured) return;
            // a warm flash of light where it landed
            var glow = new ParticleSystem.EmitParams
            {
                applyShapeToPosition = false,
                position = position,
                velocity = Vector3.up * 0.2f,
                startSize = 1.1f,
                startColor = new Color(1f, 0.93f, 0.75f, 0.6f),
                startLifetime = 0.4f
            };
            _dust.Emit(glow, 1);
        }

        /// <summary>Confetti falling over an area (the board), for a win.</summary>
        public void ConfettiOver(Bounds area, int count = 160, float motionScale = 1f)
        {
            var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                emit.position = new Vector3(
                    Random.Range(area.min.x, area.max.x),
                    area.max.y + Random.Range(1.2f, 2.6f),
                    Random.Range(area.min.z, area.max.z));
                emit.velocity = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.5f, 2.2f), Random.Range(-0.6f, 0.6f)) * motionScale;
                emit.startSize = Random.Range(0.08f, 0.15f);
                emit.startColor = Confetti[i % Confetti.Length];
                emit.rotation = Random.Range(0f, 360f);
                _confetti.Emit(emit, 1);
            }
        }

        /// <summary>
        /// A party-popper burst: confetti shot up and outwards from <paramref name="position"/> along
        /// <paramref name="direction"/>, with a crackle of gold sparks at the mouth. Fired from each side of a receiver
        /// when a level is won.
        /// </summary>
        public void ConfettiCannon(Vector3 position, Vector3 direction, int count = 44)
        {
            Vector3 aim = direction.sqrMagnitude > 0f ? direction.normalized : Vector3.up;
            var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = (aim + Random.insideUnitSphere * 0.38f).normalized;
                emit.position = position;
                emit.velocity = dir * Random.Range(3.0f, 5.4f);
                emit.startSize = Random.Range(0.07f, 0.13f);
                emit.startColor = Confetti[(i * 7) % Confetti.Length];
                emit.rotation = Random.Range(0f, 360f);
                _confetti.Emit(emit, 1);
            }
            var spark = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < 12; i++)
            {
                Vector3 dir = (aim + Random.insideUnitSphere * 0.9f).normalized;
                spark.position = position;
                spark.velocity = dir * Random.Range(1.6f, 3.4f);
                spark.startSize = Random.Range(0.05f, 0.09f) * (_textured ? 2.4f : 1f);
                spark.startColor = i % 2 == 0 ? new Color(1f, 0.85f, 0.35f, 1f) : new Color(1f, 0.97f, 0.88f, 1f);
                spark.rotation = Random.Range(0f, 360f);
                _sparks.Emit(spark, 1);
            }
        }
    }
}
