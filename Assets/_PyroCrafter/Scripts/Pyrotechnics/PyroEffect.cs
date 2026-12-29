using System;
using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// Everything seen and heard from the moment a fuse is lit until the last spark, one explosion per chamber.
    /// Casings that take colour also light up their tip before each one, with the colour that is coming.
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
        // Any bigger, a strong one would paint the whole screen.
        private const float MaxGlowSize = 3.4f;
        // How fast an overloaded fuse stutters, in changes per second.
        private const float StutterRate = 14f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private enum Phase { Fuse, TipLight, BetweenBursts, Fading }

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

        [Header("Casings that take colour")]
        [SerializeField, Tooltip("Halo around the tip, before each explosion.")] private ParticleSystem tipGlow;
        [SerializeField] private ParticleSystem tipSparks;
        [SerializeField, Tooltip("Late flashes around the explosion. It times them by itself.")] private ParticleSystem crackle;
        [SerializeField, Min(0f), Tooltip("How long the tip is lit. An overloaded chamber cuts it short.")] private float tipSeconds = 0.9f;
        [SerializeField, Min(0f)] private float tipIntensity = 3.2f;
        [SerializeField, Min(0f), Tooltip("Of the explosion, against the one of a tube with the same load.")] private float capsuleStrength = 1.2f;
        [SerializeField, Min(1), Tooltip("With this many chambers it also crackles.")] private int crackleFrom = 3;
        [SerializeField, Min(0f), Tooltip("Extra strength of those that crackle.")] private float crackleStrength = 1.2f;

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
        private ParticleSystemRenderer _tipGlowRenderer;
        private ParticleSystemRenderer _tipSparksRenderer;
        private ParticleSystemRenderer _crackleRenderer;
        private MaterialPropertyBlock _tint;
        private Color _flashColor;
        private Color _tipColor;
        private float _tipRate;
        private float _tipDuration;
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
            _tipGlowRenderer = tipGlow.GetComponent<ParticleSystemRenderer>();
            _tipSparksRenderer = tipSparks.GetComponent<ParticleSystemRenderer>();
            _crackleRenderer = crackle.GetComponent<ParticleSystemRenderer>();
            _tint = new MaterialPropertyBlock();
            _flashColor = flash.color;
            _tipRate = tipSparks.emission.rateOverTime.constant;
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
            flash.color = _flashColor;
            _flashPeak = 0f;
            SetFuseRate(_fuseRate);
            transform.position = firework.FuseTip.position;
            StartHiss();
            fuseSparks.Play();
        }

        private void StartHiss()
        {
            _hiss = _sounds.PlayLoop(SoundId.FuseHiss, transform.position, HissVolume);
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
                case Phase.TipLight:
                    LightTip();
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
                if (HasTipLight) StartTipLight();
                else Burst();
                return;
            }

            FollowFuse();
            if (!_isStuttering) return;

            var stutter = Mathf.PerlinNoise1D(_elapsed * StutterRate);
            SetFuseRate(_fuseRate * Mathf.Lerp(0.2f, 3f, stutter));
            _hiss.pitch = _hissPitch * Mathf.Lerp(0.8f, 1.7f, stutter);
        }

        private Chamber Current => _firework.Recipe.Chambers[_chamber];

        // Pigments burn with or without powder. With nothing at all in the chamber, there is nothing to light.
        private bool HasTipLight => _firework.Recipe.Shell.TakesColor && Current.TotalDoses > 0;

        private void StartTipLight()
        {
            _phase = Phase.TipLight;
            _elapsed = 0f;
            _isStuttering = Current.Validity == MixValidity.Overloaded;
            _tipDuration = tipSeconds * OutcomeOf(Current.Validity).fuseShare;
            _tipColor = Current.LightColor / Current.LightColor.maxColorComponent;
            // On its own renderers: the sparks of the previous explosion are still in the air, with their own colour.
            _tint.SetColor(BaseColorId, Current.LightColor);
            _tipGlowRenderer.SetPropertyBlock(_tint);
            _tipSparksRenderer.SetPropertyBlock(_tint);
            if (_hiss == null) StartHiss();
            FollowFuse();
            tipGlow.Play();
            tipSparks.Play();
        }

        // Grows until the explosion. The flash of the previous one, if there was any, goes out first.
        private void LightTip()
        {
            if (_elapsed >= _tipDuration)
            {
                tipGlow.Stop();
                tipSparks.Stop();
                Burst();
                return;
            }

            FollowFuse();
            var grown = _elapsed / _tipDuration;
            var flicker = _isStuttering ? Mathf.Lerp(0.2f, 1.8f, Mathf.PerlinNoise1D(_elapsed * StutterRate)) : 1f;
            var emission = tipSparks.emission;
            emission.rateOverTime = _tipRate * Mathf.Lerp(0.4f, 1f, grown) * flicker;
            _hiss.pitch = _hissPitch * Mathf.Lerp(1.1f, 1.6f, grown) * flicker;

            FadeFlash();
            var light = tipIntensity * grown * flicker;
            if (flash.enabled && flash.intensity >= light) return;
            _flashPeak = 0f;
            flash.enabled = true;
            flash.color = _tipColor;
            flash.intensity = light;
        }

        private void Burst()
        {
            if (_hiss != null)
            {
                _sounds.StopLoop(_hiss);
                _hiss = null;
            }

            var recipe = _firework.Recipe;
            var chamber = Current;
            var outcome = OutcomeOf(chamber.Validity);
            var strength = 1f + strengthPerDose * Mathf.Max(0, chamber.TotalDoses - 1);
            var crackles = recipe.Shell.TakesColor && recipe.Chambers.Count >= crackleFrom && chamber.Validity == MixValidity.Valid;
            if (recipe.Shell.TakesColor) strength *= capsuleStrength;
            if (crackles) strength *= crackleStrength;
            transform.position = _firework.transform.position;
            _elapsed = 0f;

            if (chamber.Validity != MixValidity.Empty) EmitSparks(outcome, chamber.LightColor, strength);
            if (crackles) Crackle();
            EmitSmoke(outcome, strength);
            _sounds.PlayOnce(outcome.sound, transform.position, Mathf.Clamp01(outcome.volume * Mathf.Sqrt(strength)));

            _flashPeak = outcome.flashIntensity * strength;
            flash.enabled = _flashPeak > 0f;
            flash.intensity = _flashPeak;
            if (recipe.Shell.TakesColor) flash.color = chamber.HasPigment ? _tipColor : _flashColor;

            // A single explosion out of place is enough for the whole firework not to count.
            var place = _testZone.PlaceOf(_firework);
            if (place != BurstPlace.TestYard) _place = place;

            var isLast = chamber.Validity != MixValidity.Valid || place == BurstPlace.InHand || _chamber == recipe.Chambers.Count - 1;
            if (!isLast)
            {
                Kick(strength);
                _chamber++;
                if (HasTipLight) StartTipLight();
                else _phase = Phase.BetweenBursts;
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
            halo.startSize = Mathf.Min(MaxGlowSize, GlowSize * strength);
            glow.Emit(1);
        }

        private void Crackle()
        {
            _crackleRenderer.SetPropertyBlock(_tint);
            // Playing it again while it still plays would not start it over.
            crackle.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            crackle.Play();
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

        private void FollowFuse()
        {
            transform.position = _firework.FuseTip.position;
            _hiss.transform.position = transform.position;
        }

        private void SetFuseRate(float rate)
        {
            var emission = fuseSparks.emission;
            emission.rateOverTime = rate;
        }
    }
}
