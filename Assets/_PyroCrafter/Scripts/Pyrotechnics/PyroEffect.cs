using System;
using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// Everything seen and heard from the moment a fuse is lit until the last spark.
    /// Pooled and separate from the firework, because it outlives it.
    /// </summary>
    public sealed class PyroEffect : MonoBehaviour
    {
        private const float HissVolume = 0.35f;
        private const float FlashSeconds = 0.15f;
        // How fast an overloaded fuse stutters, in changes per second.
        private const float StutterRate = 14f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>How a firework goes off, depending on how well it was loaded.</summary>
        [Serializable]
        private struct Outcome
        {
            public SoundId sound;
            [Range(0f, 1f)] public float volume;
            [Min(0)] public int sparks;
            [Tooltip("Slowest and fastest spark, in m/s. A wide range looks ragged.")] public Vector2 sparkSpeed;
            [Min(0)] public int smokePuffs;
            [Tooltip("Smallest and largest puff, in metres.")] public Vector2 smokeSize;
            [Min(0f)] public float flashIntensity;
            [Range(0.1f, 1f), Tooltip("Share of the fuse time that passes before it goes off.")] public float fuseShare;
        }

        [SerializeField] private ParticleSystem fuseSparks;
        [SerializeField] private ParticleSystem burstSparks;
        [SerializeField] private ParticleSystem fireball;
        [SerializeField] private ParticleSystem smoke;
        [SerializeField] private Light flash;
        [SerializeField, Min(0f), Tooltip("Extra strength per measure after the first.")] private float strengthPerDose = 0.3f;
        [SerializeField, Min(0f), Tooltip("Time for sparks and smoke to fade before it is reused.")] private float lingerSeconds = 2f;

        [Header("Outcomes")]
        [SerializeField] private Outcome valid = new()
        {
            sound = SoundId.Pop, volume = 0.7f, sparks = 34, sparkSpeed = new Vector2(1.6f, 2.8f),
            smokePuffs = 6, smokeSize = new Vector2(0.05f, 0.11f), flashIntensity = 12f, fuseShare = 1f
        };
        [SerializeField, Tooltip("Burns the whole fuse, so nothing gives it away before it fails.")] private Outcome empty = new()
        {
            sound = SoundId.DryClick, volume = 0.8f, sparks = 0, sparkSpeed = Vector2.zero,
            smokePuffs = 4, smokeSize = new Vector2(0.025f, 0.045f), flashIntensity = 0f, fuseShare = 1f
        };
        [SerializeField] private Outcome overloaded = new()
        {
            sound = SoundId.HarshBurst, volume = 0.6f, sparks = 40, sparkSpeed = new Vector2(0.3f, 4.2f),
            smokePuffs = 9, smokeSize = new Vector2(0.06f, 0.16f), flashIntensity = 16f, fuseShare = 0.4f
        };

        private FireworkItem _firework;
        private AudioService _sounds;
        private Action<PyroEffect> _finished;
        private AudioSource _hiss;
        private ParticleSystemRenderer _sparkRenderer;
        private ParticleSystemRenderer _fireballRenderer;
        private MaterialPropertyBlock _tint;
        private Outcome _outcome;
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
            _tint = new MaterialPropertyBlock();
            _fuseRate = fuseSparks.emission.rateOverTime.constant;
        }

        /// <param name="finished">Called once nothing is left to see or hear.</param>
        public void Play(FireworkItem firework, AudioService sounds, Action<PyroEffect> finished)
        {
            _firework = firework;
            _sounds = sounds;
            _finished = finished;

            var validity = firework.Recipe.Validity;
            _outcome = validity switch
            {
                MixValidity.Empty => empty,
                MixValidity.Overloaded => overloaded,
                _ => valid
            };
            _isStuttering = validity == MixValidity.Overloaded;
            _fuseSeconds = firework.Recipe.Fuse.BurnSeconds * _outcome.fuseShare;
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
            if (_firework != null) BurnFuse();
            else FadeOut();
        }

        private void BurnFuse()
        {
            if (_elapsed >= _fuseSeconds)
            {
                GoOff();
                return;
            }

            FollowFuse();
            _hiss.transform.position = transform.position;
            if (!_isStuttering) return;

            var stutter = Mathf.PerlinNoise1D(_elapsed * StutterRate);
            SetFuseRate(_fuseRate * Mathf.Lerp(0.2f, 3f, stutter));
            _hiss.pitch = _hissPitch * Mathf.Lerp(0.8f, 1.7f, stutter);
        }

        private void GoOff()
        {
            fuseSparks.Stop();
            _sounds.StopLoop(_hiss);
            _hiss = null;

            var recipe = _firework.Recipe;
            var strength = 1f + strengthPerDose * Mathf.Max(0, recipe.TotalDoses - 1);
            transform.position = _firework.transform.position;

            if (recipe.TotalDoses > 0) EmitSparks(recipe.Doses[0].Chemical.SparkColor, strength);
            EmitSmoke(strength);
            _sounds.PlayOnce(_outcome.sound, transform.position, Mathf.Clamp01(_outcome.volume * Mathf.Sqrt(strength)));

            _flashPeak = _outcome.flashIntensity * strength;
            flash.enabled = _flashPeak > 0f;
            flash.intensity = _flashPeak;

            // Published first so whoever reacts still finds the firework in the world.
            EventBus.Publish(new FireworkTested(recipe, transform.position));
            Destroy(_firework.gameObject);
            _firework = null;
            _elapsed = 0f;
        }

        private void EmitSparks(Color color, float strength)
        {
            // Through the material because particle colours are 8-bit and would lose the HDR glow.
            _tint.SetColor(BaseColorId, color);
            _sparkRenderer.SetPropertyBlock(_tint);
            _fireballRenderer.SetPropertyBlock(_tint);

            var main = burstSparks.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(_outcome.sparkSpeed.x, _outcome.sparkSpeed.y * Mathf.Sqrt(strength));
            burstSparks.Emit(Mathf.RoundToInt(_outcome.sparks * strength));
            fireball.Emit(1);
        }

        private void EmitSmoke(float strength)
        {
            var main = smoke.main;
            main.startSize = new ParticleSystem.MinMaxCurve(_outcome.smokeSize.x, _outcome.smokeSize.y);
            smoke.Emit(Mathf.RoundToInt(_outcome.smokePuffs * strength));
        }

        private void FadeOut()
        {
            if (flash.enabled)
            {
                flash.intensity = _flashPeak * (1f - _elapsed / FlashSeconds);
                flash.enabled = _elapsed < FlashSeconds;
            }

            if (_elapsed >= lingerSeconds) _finished(this);
        }

        private void FollowFuse() => transform.position = _firework.FuseTip.position;

        private void SetFuseRate(float rate)
        {
            var emission = fuseSparks.emission;
            emission.rateOverTime = rate;
        }
    }
}
