using System;
using PyroCrafter.Data;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// What only rockets have in a <see cref="PyroEffect"/>: the climb, the stars at the top and the great bouquet of those with two loads.
    /// The effect decides when each thing happens; this only knows how it moves and looks.
    /// </summary>
    public sealed class RocketFlight : MonoBehaviour
    {
        /// <summary>How far each version goes, and what it leaves up there.</summary>
        [Serializable]
        private struct Version
        {
            [Min(1f), Tooltip("Metres.")] public float height;
            [Min(0.1f)] public float seconds;
            [Min(0)] public int stars;
            [Tooltip("Slowest and fastest star, in m/s.")] public Vector2 starSpeed;
            [Min(0), Tooltip("The ones that open in a sphere, hang in the sky and fade up there.")] public int bouquet;
            [Min(0f), Tooltip("Until the last one is gone.")] public float lingerSeconds;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField, Tooltip("Line left behind on the way up.")] private TrailRenderer trail;
        [SerializeField] private ParticleSystem exhaust;
        [SerializeField, Tooltip("A thin thread, behind the trail.")] private ParticleSystem smoke;
        [SerializeField] private ParticleSystem stars;
        [SerializeField] private ParticleSystem bouquet;

        [SerializeField, Min(0f), Tooltip("It burns in place for a moment before it goes up.")] private float launchDelay = 0.35f;
        [SerializeField, Min(0f), Tooltip("How far it strays sideways by the top, in metres. Always towards the middle of the yard.")]
        private float drift = 1.4f;
        [SerializeField, Min(1f), Tooltip("How much brighter the sparks of the one that rains are.")] private float rainBrightness = 1.15f;
        [SerializeField, Min(0f), Tooltip("Little swerves on the way, in metres.")] private float wobble = 0.14f;

        [Header("Versions")]
        [SerializeField] private Version plain = new()
            { height = 18f, seconds = 1.55f, stars = 80, starSpeed = new Vector2(3.5f, 6.5f), lingerSeconds = 2f };
        [SerializeField] private Version whistling = new()
            { height = 21f, seconds = 1.95f, stars = 105, starSpeed = new Vector2(4f, 7.5f), lingerSeconds = 2.2f };
        [SerializeField] private Version raining = new()
            { height = 27f, seconds = 2.25f, stars = 60, starSpeed = new Vector2(2f, 5.5f), bouquet = 130, lingerSeconds = 2.6f };

        private ParticleSystemRenderer _starsRenderer;
        private ParticleSystemRenderer _bouquetRenderer;
        private MaterialPropertyBlock _strength;
        private FireworkItem _rocket;
        private Version _version;
        private Vector3 _start;
        private Vector3 _sideways;
        private float _elapsed;
        private float _phase;

        public float LaunchDelay => launchDelay;
        public float LingerSeconds => _version.lingerSeconds;
        /// <summary>The one that goes the highest and fills the sky.</summary>
        public bool HasBouquet => _version.bouquet > 0;

        /// <summary>From 0 on the ground to 1 at the top.</summary>
        public float Progress => Mathf.Clamp01(_elapsed / _version.seconds);

        /// <summary>Until it opens.</summary>
        public float SecondsLeft => _version.seconds - _elapsed;

        private void Awake()
        {
            _starsRenderer = stars.GetComponent<ParticleSystemRenderer>();
            _bouquetRenderer = bouquet.GetComponent<ParticleSystemRenderer>();
            _strength = new MaterialPropertyBlock();
        }

        /// <summary>It starts to push, still on the ground.</summary>
        public void Prime(FireworkItem rocket)
        {
            _rocket = rocket;
            _version = VersionOf(rocket.Recipe);
            exhaust.Play();
        }

        /// <param name="middle">Of the yard, so that it never strays over the house or the fence.</param>
        public void LiftOff(Vector3 middle)
        {
            _start = _rocket.transform.position;
            _elapsed = 0f;
            _phase = Random.Range(0f, Mathf.PI * 2f);
            var inwards = middle - _start;
            inwards.y = 0f;
            var way = Vector2.ClampMagnitude(new Vector2(inwards.x, inwards.z), 1f) * 0.6f + Random.insideUnitCircle * 0.4f;
            _sideways = new Vector3(way.x, 0f, way.y) * drift;
            _rocket.TakeOff();
            // Left over from its previous flight, somewhere else.
            trail.Clear();
            trail.emitting = true;
            smoke.Play();
        }

        /// <returns>False once it is at the top.</returns>
        public bool Climb(float deltaTime)
        {
            _elapsed += deltaTime;
            var from = PositionAt(Mathf.Clamp01((_elapsed - 0.05f) / _version.seconds));
            var position = PositionAt(Progress);
            var heading = position - from;
            _rocket.MoveTo(position, heading.sqrMagnitude > 1e-6f ? Quaternion.FromToRotation(Vector3.up, heading) : _rocket.transform.rotation);
            return _elapsed < _version.seconds;
        }

        // Fast at first and slower and slower, like anything thrown upwards.
        private Vector3 PositionAt(float progress)
        {
            var climbed = 1f - (1f - progress) * (1f - progress);
            var swerve = Mathf.Sin(_phase + progress * 11f) * wobble * progress;
            return _start + Vector3.up * (_version.height * climbed) + _sideways * (progress * progress)
                   + new Vector3(swerve, 0f, Mathf.Cos(_phase + progress * 9f) * wobble * progress);
        }

        /// <summary>The stars at the top, in the colours of the recipe, and the bouquet if it has one.</summary>
        public void Open()
        {
            StopEngine();
            var recipe = _rocket.Recipe;
            var main = stars.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(_version.starSpeed.x, _version.starSpeed.y);
            // More powder, more stars, up to what the system can hold.
            var fullness = Mathf.Lerp(0.85f, 1.25f, (recipe.TotalDoses - 1f) / (recipe.Chambers.Count * recipe.Shell.MaxDoses));
            Emit(stars, _starsRenderer, recipe, Mathf.RoundToInt(_version.stars * fullness));
            if (_version.bouquet > 0) Emit(bouquet, _bouquetRenderer, recipe, Mathf.RoundToInt(_version.bouquet * fullness));
            _rocket = null;
        }

        /// <summary>Nothing pushes any more. What is already in the air fades by itself.</summary>
        public void StopEngine()
        {
            exhaust.Stop();
            smoke.Stop();
            trail.emitting = false;
        }

        // One colour per chamber, mixed in the air. Particle colours are 8-bit, so the glow goes in the material and only the hue in them.
        private void Emit(ParticleSystem system, ParticleSystemRenderer systemRenderer, FireworkRecipe recipe, int count)
        {
            var hasPigment = false;
            var strength = 0f;
            for (var i = 0; i < recipe.Chambers.Count; i++)
            {
                hasPigment |= recipe.Chambers[i].HasPigment;
                strength = Mathf.Max(strength, recipe.Chambers[i].LightColor.maxColorComponent);
            }

            var glow = strength * (HasBouquet ? rainBrightness : 1f);
            _strength.SetColor(BaseColorId, new Color(glow, glow, glow, 1f));
            systemRenderer.SetPropertyBlock(_strength);

            var colors = 0;
            for (var i = 0; i < recipe.Chambers.Count; i++)
                if (recipe.Chambers[i].HasPigment == hasPigment) colors++;
            for (var i = 0; i < recipe.Chambers.Count; i++)
            {
                // A chamber of plain powder does not wash out the colour of the other one.
                if (recipe.Chambers[i].HasPigment != hasPigment) continue;
                var color = recipe.Chambers[i].LightColor / strength;
                color.a = 1f;
                system.Emit(new ParticleSystem.EmitParams { startColor = color, applyShapeToPosition = true }, count / colors);
            }
        }

        private Version VersionOf(FireworkRecipe recipe) => recipe.Chambers.Count > 1 ? raining : recipe.HasWhistle ? whistling : plain;
    }
}
