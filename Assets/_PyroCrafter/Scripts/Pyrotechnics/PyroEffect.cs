using System;
using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// Everything seen and heard from the moment a fuse is lit until the last spark, one explosion per chamber.
    /// The chain stops at the first bad chamber, and also in the hand: nothing is left to hold.
    /// Pooled and separate from the firework, because it outlives it.
    /// </summary>
    public sealed class PyroEffect : MonoBehaviour
    {
        private const float HissVolume = 0.35f;
        // Shorter than the pause between two chambers, so each one flashes on its own.
        private const float FlashSeconds = 0.3f;
        // Metres across, for a single measure.
        private const float GlowSize = 1.5f;
        // How fast an overloaded fuse stutters, in changes per second.
        private const float StutterRate = 14f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private enum Phase { Fuse, BetweenBursts, Fading }

        /// <summary>How a chamber goes off, depending on how well it was loaded.</summary>
        [Serializable]
        private struct Outcome
        {
            public SoundId sound;
            [Range(0f, 1f)] public float volume;
            [Min(0)] public int sparks;
            [Tooltip("Slowest and fastest spark, in m/s. A wide range looks ragged.")] public Vector2 sparkSpeed;
            [Min(0), Tooltip("The ones that go up and rain down, leaving a trail.")] public int fallingSparks;
            [Min(0)] public int smokePuffs;
            [Tooltip("Smallest and largest puff, in metres.")] public Vector2 smokeSize;
            [Min(0f)] public float flashIntensity;
            [Range(0.1f, 1f), Tooltip("Share of the fuse time that passes before it goes off.")] public float fuseShare;
        }

        [SerializeField] private ParticleSystem fuseSparks;
        [SerializeField] private ParticleSystem burstSparks;
        [SerializeField] private ParticleSystem fallingSparks;
        [SerializeField, Tooltip("Soft halo around the explosion.")] private ParticleSystem glow;
        [SerializeField] private ParticleSystem fireball;
        [SerializeField] private ParticleSystem smoke;
        [SerializeField] private Light flash;
        [SerializeField, Min(0f), Tooltip("Extra strength per measure after the first.")] private float strengthPerDose = 0.3f;
        [SerializeField, Min(0f), Tooltip("Time for sparks and smoke to fade before it is reused.")] private float lingerSeconds = 2f;

        [Header("Between one chamber and the next")]
        [SerializeField, Min(0.05f)] private float chamberDelay = 0.45f;
        [SerializeField, Min(0f), Tooltip("Upwards, in m/s. Heavier chambers push harder.")] private float jumpSpeed = 2.6f;
        [SerializeField, Min(0f), Tooltip("In a random direction, in m/s.")] private float sidewaysSpeed = 0.9f;
        [SerializeField, Min(0f), Tooltip("In radians per second.")] private float spinSpeed = 14f;

        [Header("Outcomes")]
        [SerializeField] private Outcome valid = new()
        {
            sound = SoundId.Pop, volume = 0.7f, sparks = 34, sparkSpeed = new Vector2(1.6f, 3.4f), fallingSparks = 16,
            smokePuffs = 7, smokeSize = new Vector2(0.16f, 0.34f), flashIntensity = 5.5f, fuseShare = 1f
        };
        [SerializeField, Tooltip("Burns the whole fuse, so nothing gives it away before it fails.")] private Outcome empty = new()
        {
            sound = SoundId.DryClick, volume = 0.8f, sparks = 0, sparkSpeed = Vector2.zero,
            smokePuffs = 4, smokeSize = new Vector2(0.07f, 0.13f), flashIntensity = 0f, fuseShare = 1f
        };
        [SerializeField] private Outcome overloaded = new()
        {
            sound = SoundId.HarshBurst, volume = 0.6f, sparks = 40, sparkSpeed = new Vector2(0.3f, 4.6f), fallingSparks = 22,
            smokePuffs = 11, smokeSize = new Vector2(0.2f, 0.5f), flashIntensity = 7f, fuseShare = 0.4f
        };

        private FireworkItem _firework;
        private TestZone _testZone;
        private AudioService _sounds;
        private Action<PyroEffect> _finished;
        private AudioSource _hiss;
        private ParticleSystemRenderer _sparkRenderer;
        private ParticleSystemRenderer _fireballRenderer;
        private ParticleSystemRenderer _fallingRenderer;
        private ParticleSystemRenderer _glowRenderer;
        private MaterialPropertyBlock _tint;
        private Phase _phase;
        private BurstPlace _place;
        private int _chamber;
        private float _fuseRate;
        private float _hissPitch;
        private float _fuseSeconds;
        private float _flashPeak;
        private float _elapsed;
        private bool _isStuttering;

        private void Awake()
        {
            _sparkRenderer = burstSparks.GetComponent<ParticleSystemRenderer>();
            _fireballRenderer = fireball.GetComponent<ParticleSystemRenderer>();
            _fallingRenderer = fallingSparks.GetComponent<ParticleSystemRenderer>();
            _glowRenderer = glow.GetComponent<ParticleSystemRenderer>();
            _tint = new MaterialPropertyBlock();
            _fuseRate = fuseSparks.emission.rateOverTime.constant;
        }

        /// <param name="finished">Called once nothing is left to see or hear.</param>
        public void Play(FireworkItem firework, TestZone testZone, AudioService sounds, Action<PyroEffect> finished)
        {
            _firework = firework;
            _testZone = testZone;
            _sounds = sounds;
            _finished = finished;

            // The fuse only reaches the first chamber, so it cannot give away the others.
            var first = firework.Recipe.Chambers[0].Validity;
            _isStuttering = first == MixValidity.Overloaded;
            _fuseSeconds = firework.Recipe.Fuse.BurnSeconds * OutcomeOf(first).fuseShare;
            _place = BurstPlace.TestYard;
            _chamber = 0;
            _phase = Phase.Fuse;
            _elapsed = 0f;

            flash.enabled = false;
            SetFuseRate(_fuseRate);
            FollowFuse();
            fuseSparks.Play();
            _hiss = sounds.PlayLoop(SoundId.FuseHiss, transform.position, HissVolume);
            _hissPitch = _hiss.pitch;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            switch (_phase)
            {
                case Phase.Fuse:
                    BurnFuse();
                    break;
                case Phase.BetweenBursts:
                    FadeFlash();
                    if (_elapsed >= chamberDelay) Burst();
                    break;
                default:
                    FadeFlash();
                    if (_elapsed >= lingerSeconds) _finished(this);
                    break;
            }
        }

        private Outcome OutcomeOf(MixValidity validity) => validity switch
        {
            MixValidity.Empty => empty,
            MixValidity.Overloaded => overloaded,
            _ => valid
        };

        private void BurnFuse()
        {
            if (_elapsed >= _fuseSeconds)
            {
                fuseSparks.Stop();
                _sounds.StopLoop(_hiss);
                _hiss = null;
                Burst();
                return;
            }

            FollowFuse();
            _hiss.transform.position = transform.position;
            if (!_isStuttering) return;

            var stutter = Mathf.PerlinNoise1D(_elapsed * StutterRate);
            SetFuseRate(_fuseRate * Mathf.Lerp(0.2f, 3f, stutter));
            _hiss.pitch = _hissPitch * Mathf.Lerp(0.8f, 1.7f, stutter);
        }

        private void Burst()
        {
            var recipe = _firework.Recipe;
            var chamber = recipe.Chambers[_chamber];
            var outcome = OutcomeOf(chamber.Validity);
            var strength = 1f + strengthPerDose * Mathf.Max(0, chamber.TotalDoses - 1);
            transform.position = _firework.transform.position;
            _elapsed = 0f;

            if (chamber.TotalDoses > 0) EmitSparks(outcome, chamber.Doses[0].Chemical.SparkColor, strength);
            EmitSmoke(outcome, strength);
            _sounds.PlayOnce(outcome.sound, transform.position, Mathf.Clamp01(outcome.volume * Mathf.Sqrt(strength)));

            _flashPeak = outcome.flashIntensity * strength;
            flash.enabled = _flashPeak > 0f;
            flash.intensity = _flashPeak;

            // A single explosion out of place is enough for the whole firework not to count.
            var place = _testZone.PlaceOf(_firework);
            if (place != BurstPlace.TestYard) _place = place;

            var isLast = chamber.Validity != MixValidity.Valid || place == BurstPlace.InHand || _chamber == recipe.Chambers.Count - 1;
            if (!isLast)
            {
                Kick(strength);
                _chamber++;
                _phase = Phase.BetweenBursts;
                return;
            }

            // Published first so whoever reacts still finds the firework in the world.
            EventBus.Publish(new FireworkTested(recipe, transform.position, _place));
            Destroy(_firework.gameObject);
            _firework = null;
            _phase = Phase.Fading;
        }

        private void Kick(float strength)
        {
            var push = Mathf.Sqrt(strength);
            var sideways = Random.insideUnitCircle.normalized * sidewaysSpeed;
            _firework.Push(new Vector3(sideways.x, jumpSpeed, sideways.y) * push, Random.onUnitSphere * (spinSpeed * push));
        }

        private void EmitSparks(in Outcome outcome, Color color, float strength)
        {
            // Through the material because particle colours are 8-bit and would lose the HDR glow.
            _tint.SetColor(BaseColorId, color);
            _sparkRenderer.SetPropertyBlock(_tint);
            _fireballRenderer.SetPropertyBlock(_tint);
            _fallingRenderer.SetPropertyBlock(_tint);
            _glowRenderer.SetPropertyBlock(_tint);

            var main = burstSparks.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(outcome.sparkSpeed.x, outcome.sparkSpeed.y * Mathf.Sqrt(strength));
            burstSparks.Emit(Mathf.RoundToInt(outcome.sparks * strength));
            fallingSparks.Emit(Mathf.RoundToInt(outcome.fallingSparks * strength));
            fireball.Emit(1);
            var halo = glow.main;
            halo.startSize = GlowSize * strength;
            glow.Emit(1);
        }

        private void EmitSmoke(in Outcome outcome, float strength)
        {
            var main = smoke.main;
            main.startSize = new ParticleSystem.MinMaxCurve(outcome.smokeSize.x, outcome.smokeSize.y);
            smoke.Emit(Mathf.RoundToInt(outcome.smokePuffs * strength));
        }

        private void FadeFlash()
        {
            if (!flash.enabled) return;
            // Drops fast and then lingers, like an ember going out.
            var left = Mathf.Clamp01(1f - _elapsed / FlashSeconds);
            flash.intensity = _flashPeak * left * left;
            flash.enabled = _elapsed < FlashSeconds;
        }

        private void FollowFuse() => transform.position = _firework.FuseTip.position;

        private void SetFuseRate(float rate)
        {
            var emission = fuseSparks.emission;
            emission.rateOverTime = rate;
        }
    }
}
