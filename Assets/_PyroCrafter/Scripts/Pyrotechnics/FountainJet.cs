using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// What only fountains have in a <see cref="PyroEffect"/>: a jet of sparks that wakes up, reaches its peak and dies out.
    /// The effect decides when each thing happens; this only knows how it looks.
    /// </summary>
    public sealed class FountainJet : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField, Tooltip("The column.")] private ParticleSystem jet;
        [SerializeField, Tooltip("The golden ones that open around it and fall.")] private ParticleSystem sprinkle;
        [SerializeField] private ParticleSystem smoke;
        [SerializeField, Min(0.5f)] private float seconds = 4.6f;
        [SerializeField, Tooltip("How strong it is along its life, from 0 to 1.")] private AnimationCurve power = new(
            new Keyframe(0f, 0.1f, 0f, 0.6f), new Keyframe(0.18f, 0.32f, 1.8f, 1.8f), new Keyframe(0.45f, 1f, 0f, 0f), new Keyframe(0.68f, 0.94f, -0.5f, -0.5f),
            new Keyframe(1f, 0.05f, -1.2f, 0f));
        [SerializeField, Range(0f, 1f), Tooltip("Share of its life when it is at its best, which is when it can light whatever is next to it.")]
        private float peakAt = 0.45f;
        [SerializeField, Tooltip("How far up it gets with a single measure, and with all that fit. In metres.")] private Vector2 height = new(1.5f, 2.6f);
        [SerializeField, Min(0f), Tooltip("Until the last spark is gone.")] private float lingerSeconds = 1.6f;

        private ParticleSystemRenderer _jetRenderer;
        private MaterialPropertyBlock _tint;
        private float _jetRate;
        private float _sprinkleRate;
        private float _smokeRate;
        private float _fullSpeed;

        /// <summary>Right now, from 0 to 1.</summary>
        public float Power { get; private set; }
        public float PeakSeconds => seconds * peakAt;
        public float LingerSeconds => lingerSeconds;

        private void Awake()
        {
            _jetRenderer = jet.GetComponent<ParticleSystemRenderer>();
            _tint = new MaterialPropertyBlock();
            _jetRate = jet.emission.rateOverTime.constant;
            _sprinkleRate = sprinkle.emission.rateOverTime.constant;
            _smokeRate = smoke.emission.rateOverTime.constant;
        }

        /// <param name="color">Above 1, so that it glows.</param>
        /// <param name="mouth">Radius of the nozzle, in metres.</param>
        public void Begin(FireworkRecipe recipe, Color color, float mouth)
        {
            var (column, around) = (jet.shape, sprinkle.shape);
            column.radius = around.radius = mouth;
            _tint.SetColor(BaseColorId, color);
            _jetRenderer.SetPropertyBlock(_tint);
            var load = Mathf.InverseLerp(1f, recipe.Shell.MaxDoses, recipe.TotalDoses);
            // What it takes to get that far up before gravity wins.
            _fullSpeed = Mathf.Sqrt(2f * -Physics.gravity.y * jet.main.gravityModifier.constant * Mathf.Lerp(height.x, height.y, load));
            Pour(0f);
            jet.Play();
            sprinkle.Play();
            smoke.Play();
        }

        /// <returns>False once there is nothing left to burn.</returns>
        public bool Pour(float elapsed)
        {
            if (elapsed >= seconds)
            {
                Power = 0f;
                jet.Stop();
                sprinkle.Stop();
                smoke.Stop();
                return false;
            }

            Power = power.Evaluate(elapsed / seconds);
            // It spits rather than flows.
            var spit = Power * Mathf.Lerp(0.82f, 1.12f, Mathf.PerlinNoise1D(elapsed * 11f));
            // Height goes with the square of the speed.
            var speed = _fullSpeed * Mathf.Sqrt(spit);
            Set(jet, _jetRate * Mathf.Lerp(0.35f, 1f, spit), new Vector2(speed * 0.72f, speed));
            Set(sprinkle, _sprinkleRate * spit, new Vector2(speed * 0.35f, speed * 0.72f));
            var puffs = smoke.emission;
            puffs.rateOverTime = _smokeRate * Power;
            return true;
        }

        private static void Set(ParticleSystem system, float rate, Vector2 speed)
        {
            var emission = system.emission;
            emission.rateOverTime = rate;
            var main = system.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        }
    }
}
