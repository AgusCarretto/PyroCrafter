using System;
using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// Everything seen and heard from the moment a fuse is lit until the last spark, one explosion per chamber.
    /// Capsules also light up their tip before each one, with the colour that is coming.
    /// The chain stops at the first bad chamber, and also in the hand: nothing is left to hold.
    /// A rocket goes off once, up in the sky. With a bad chamber it never leaves the ground.
    /// A fountain does not go off: it pours, and counts once it is over.
    /// Pooled and separate from the firework, because it outlives it.
    /// </summary>
    public sealed class PyroEffect : MonoBehaviour
    {
        private const float HissVolume = 0.35f, TipVolume = 0.4f, CrackleVolume = 0.5f, LaunchVolume = 0.7f;
        // Between the end of the whistle and the burst, as in the real one.
        private const float WhistleRest = 0.13f;
        // Shorter than the pause between two chambers, so each one flashes on its own.
        private const float FlashSeconds = 0.3f;
        // Metres across, for a single measure.
        private const float GlowSize = 1.5f;
        // Any bigger, a strong one would paint the whole screen.
        private const float MaxGlowSize = 3.4f;
        // How fast an overloaded fuse stutters, in changes per second.
        private const float StutterRate = 14f;

        // Of the lens of a capsule at its brightest. Above 1, the bloom notices it.
        private const float LensGlow = 5f;

        // Much higher than this, it could hardly light the ground.
        private const float MaxLightHeight = 9f;
        // Below 1, the jet gets lower before it gets quieter.
        private const float JetLoudness = 0.6f;
        // How much deeper each measure sounds.
        private const float DeeperPerDose = 0.03f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private enum Phase { Fuse, TipLight, BetweenBursts, Launch, Flight, Jet, Fading }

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

        [Header("Capsules")]
        [SerializeField, Tooltip("Halo around the tip, before each explosion.")] private ParticleSystem tipGlow;
        [SerializeField] private ParticleSystem tipSparks;
        [SerializeField, Tooltip("Late flashes around the explosion. It times them by itself.")] private ParticleSystem crackle;
        [SerializeField, Min(0f), Tooltip("How long the tip is lit. An overloaded chamber cuts it short.")] private float tipSeconds = 0.9f;
        [SerializeField, Min(0f)] private float tipIntensity = 3.2f;
        [SerializeField, Min(0f), Tooltip("Of the explosion, against the one of a tube with the same load.")] private float capsuleStrength = 1.2f;
        [SerializeField, Range(0f, 1f), Tooltip("Of their explosion, with a single measure.")] private float capsuleVolume = 0.9f;
        [SerializeField, Min(1), Tooltip("With this many chambers it also crackles.")] private int crackleFrom = 3;
        [SerializeField, Min(0f), Tooltip("Extra strength of those that crackle.")] private float crackleStrength = 1.2f;

        [Header("Rockets")]
        [SerializeField] private RocketFlight flight;
        [SerializeField, Range(0f, 1f)] private float whistleVolume = 0.45f;
        [SerializeField, Min(1f), Tooltip("How much wider the first flash of the one that rains is.")] private float rainFlash = 1.2f;
        [SerializeField, Min(0f), Tooltip("Of the hiss while the push builds up.")] private float climbPitch = 1.5f;
        [SerializeField, Min(0f), Tooltip("The light is far from everything up there, so it needs more of both.")] private float skyFlashIntensity = 60f;
        [SerializeField, Min(0f)] private float skyFlashRange = 16f;
        [SerializeField, Min(0f), Tooltip("Metres across.")] private float skyGlowSize = 11f;
        [SerializeField, Min(0f), Tooltip("Against the one on the ground. As big as this, it would look like a solid ball.")] private float skyGlowStrength = 0.3f;

        [Header("Fountains")]
        [SerializeField] private FountainJet fountain;
        [SerializeField, Min(0f), Tooltip("Of the light, at its best.")] private float fountainIntensity = 4.5f;
        [SerializeField, Min(0f), Tooltip("Over the ground, in metres. From inside the jet it would only light its own foot.")] private float fountainLightHeight = 0.55f;
        [SerializeField, Range(0f, 1f)] private float fountainVolume = 0.75f;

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
        private float _flashRange;
        private float _ground;
        private Vector3 _flashPlace;
        private float _linger;
        private float _elapsed;
        private bool _isStuttering;
        private bool _hasPeaked;
        private bool _isWhistleDue;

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
            _flashRange = flash.range;
            _flashPlace = flash.transform.localPosition;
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

            // The fuse only reaches the first chamber, so it cannot give away the others. Those of a rocket go off as one,
            // so there it is the first bad one that decides.
            var recipe = firework.Recipe;
            _chamber = recipe.Shell.Flies ? Mathf.Max(0, recipe.FailedChamber) : 0;
            var first = recipe.Chambers[_chamber].Validity;
            _isStuttering = first == MixValidity.Overloaded;
            _fuseSeconds = firework.Recipe.Fuse.BurnSeconds * OutcomeOf(first).fuseShare;
            _place = BurstPlace.TestYard;
            _phase = Phase.Fuse;
            _elapsed = 0f;
            _linger = lingerSeconds;
            _ground = firework.transform.position.y;

            flash.enabled = false;
            flash.color = _flashColor;
            flash.range = _flashRange;
            flash.transform.localPosition = _flashPlace;
            _flashPeak = 0f;
            SetFuseRate(_fuseRate);
            transform.position = firework.FuseTip.position;
            StartLoop(SoundId.FuseHiss, HissVolume);
            fuseSparks.Play();
        }

        private void StartLoop(SoundId sound, float volume)
        {
            _hiss = _sounds.PlayLoop(sound, transform.position, volume);
            _hissPitch = _hiss.pitch;
        }

        private void StopLoop()
        {
            if (_hiss == null) return;
            _sounds.StopLoop(_hiss);
            _hiss = null;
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
                case Phase.Launch:
                    if (_elapsed >= flight.LaunchDelay) LiftOff();
                    break;
                case Phase.Flight:
                    var isClimbing = flight.Climb(Time.deltaTime);
                    FollowFuse();
                    if (!isClimbing) OpenInTheSky();
                    else if (_isWhistleDue && flight.SecondsLeft <= _sounds.LengthOf(SoundId.Whistle) + WhistleRest) Whistle();
                    break;
                case Phase.Jet:
                    Pour();
                    break;
                default:
                    FadeFlash();
                    if (_elapsed >= _linger) _finished(this);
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
                _firework.EndFuse();
                if (HasTipLight) StartTipLight();
                else if (_firework.Recipe is { Shell: { Flies: true }, Validity: MixValidity.Valid }) StartLaunch();
                else if (_firework.Recipe is { Shell: { Pours: true }, Validity: MixValidity.Valid }) StartJet();
                else Burst();
                return;
            }

            _firework.BurnFuse(_elapsed / _firework.Recipe.Fuse.BurnSeconds);
            FollowFuse();
            if (!_isStuttering) return;

            var stutter = Mathf.PerlinNoise1D(_elapsed * StutterRate);
            SetFuseRate(_fuseRate * Mathf.Lerp(0.2f, 3f, stutter));
            _hiss.pitch = _hissPitch * Mathf.Lerp(0.8f, 1.7f, stutter);
        }

        private Chamber Current => _firework.Recipe.Chambers[_chamber];

        // Pigments burn with or without powder. With nothing at all in the chamber, there is nothing to light.
        private bool HasTipLight => _firework.Recipe.Shell.LightsTip && Current.TotalDoses > 0;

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
            StopLoop();
            StartLoop(SoundId.TipCharge, TipVolume);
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
                _firework.LightLens(Color.black);
                Burst();
                return;
            }

            FollowFuse();
            var grown = _elapsed / _tipDuration;
            var flicker = _isStuttering ? Mathf.Lerp(0.2f, 1.8f, Mathf.PerlinNoise1D(_elapsed * StutterRate)) : 1f;
            var emission = tipSparks.emission;
            emission.rateOverTime = _tipRate * Mathf.Lerp(0.4f, 1f, grown) * flicker;
            _sounds.SetVolume(_hiss, TipVolume * Mathf.Lerp(0.5f, 1f, grown) * Mathf.Min(1f, flicker));
            _hiss.pitch = _hissPitch * Mathf.Lerp(0.9f, 1.25f, grown) * flicker;

            _firework.LightLens(_tipColor * (LensGlow * Mathf.Lerp(0.25f, 1f, grown) * flicker));

            FadeFlash();
            var light = tipIntensity * grown * flicker;
            if (flash.enabled && flash.intensity >= light) return;
            _flashPeak = 0f;
            flash.enabled = true;
            flash.color = _tipColor;
            flash.intensity = light;
        }

        // The push builds up while it is still on the ground.
        private void StartLaunch()
        {
            _phase = Phase.Launch;
            _elapsed = 0f;
            _hiss.pitch = _hissPitch * climbPitch;
            flight.Prime(_firework);
        }

        private void LiftOff()
        {
            _phase = Phase.Flight;
            // From here on nothing can take it out of the yard, so this is where it counts.
            _place = _testZone.PlaceOf(_firework);
            StopLoop();
            _isWhistleDue = _firework.Recipe.HasWhistle;
            if (flight.HasBouquet) _sounds.PlayOnce(SoundId.HeavyLaunch, transform.position);
            else _sounds.PlayOnce(SoundId.Launch, transform.position, LaunchVolume);
            flight.LiftOff(_testZone.Middle);
        }

        // Late on purpose: it is what announces the burst.
        private void Whistle()
        {
            _isWhistleDue = false;
            _hiss = _sounds.PlayHeld(SoundId.Whistle, transform.position, whistleVolume);
        }

        private void OpenInTheSky()
        {
            StopLoop();
            transform.position = _firework.transform.position;
            _elapsed = 0f;
            _linger = flight.LingerSeconds;
            flight.Open();

            var color = MainColor(_firework.Recipe);
            _tint.SetColor(BaseColorId, color * skyGlowStrength);
            _glowRenderer.SetPropertyBlock(_tint);
            var halo = glow.main;
            var wide = flight.HasBouquet ? rainFlash : 1f;
            halo.startSize = skyGlowSize * wide;
            glow.Emit(1);
            _sounds.PlayOnce(flight.HasBouquet ? SoundId.RainBurst : SoundId.SkyBurst, transform.position);

            _flashPeak = skyFlashIntensity;
            flash.range = skyFlashRange * wide;
            flash.transform.position = AtMost(MaxLightHeight);
            flash.color = color / color.maxColorComponent;
            flash.intensity = _flashPeak;
            flash.enabled = true;
            Finish(_firework.Recipe);
        }

        private void StartJet()
        {
            StopLoop();
            _phase = Phase.Jet;
            _elapsed = 0f;
            _hasPeaked = false;
            // Nobody can move it from here on, so this is where it counts.
            _place = _testZone.PlaceOf(_firework);
            // The cord left it on top of its own stub.
            transform.position = _firework.Mouth;
            var color = MainColor(_firework.Recipe);
            _tint.SetColor(BaseColorId, color);
            _tipGlowRenderer.SetPropertyBlock(_tint);
            tipGlow.Play();
            fountain.Begin(_firework.Recipe, color, _firework.MouthRadius);
            _hiss = _sounds.PlayHeld(SoundId.Fountain, transform.position, 0f);
            flash.color = color / color.maxColorComponent;
            flash.transform.position = transform.position + Vector3.up * fountainLightHeight;
            flash.enabled = true;
        }

        private void Pour()
        {
            var isPouring = fountain.Pour(_elapsed);
            _sounds.SetVolume(_hiss, fountainVolume * Mathf.Pow(fountain.Power, JetLoudness));
            flash.intensity = fountainIntensity * fountain.Power * Mathf.Lerp(0.75f, 1.15f, Mathf.PerlinNoise1D(_elapsed * 9f));
            if (!_hasPeaked && _elapsed >= fountain.PeakSeconds)
            {
                _hasPeaked = true;
                if (_place == BurstPlace.TestYard) _testZone.Report(transform.position);
            }

            if (isPouring) return;
            StopLoop();
            tipGlow.Stop();
            flash.enabled = false;
            _linger = fountain.LingerSeconds;
            _elapsed = 0f;
            Finish(_firework.Recipe);
        }

        // Of the first chamber with pigment, which is what is seen first.
        private static Color MainColor(FireworkRecipe recipe)
        {
            for (var i = 0; i < recipe.Chambers.Count; i++)
                if (recipe.Chambers[i].HasPigment) return recipe.Chambers[i].LightColor;
            return recipe.Chambers[0].LightColor;
        }

        private void Burst()
        {
            StopLoop();
            var recipe = _firework.Recipe;
            var chamber = Current;
            var outcome = OutcomeOf(chamber.Validity);
            var strength = 1f + strengthPerDose * Mathf.Max(0, chamber.TotalDoses - 1);
            var crackles = recipe.Shell.LightsTip && recipe.Chambers.Count >= crackleFrom && chamber.Validity == MixValidity.Valid;
            if (recipe.Shell.LightsTip) strength *= capsuleStrength;
            if (crackles) strength *= crackleStrength;
            transform.position = _firework.transform.position;
            _elapsed = 0f;

            if (chamber.Validity != MixValidity.Empty) EmitSparks(outcome, chamber.LightColor, strength);
            if (crackles) Crackle();
            EmitSmoke(outcome, strength);
            var sound = SoundOf(outcome, chamber);
            _sounds.PlayOnce(sound, transform.position, Mathf.Clamp01((sound == SoundId.Burst ? capsuleVolume : outcome.volume) * Mathf.Sqrt(strength)),
                1f - DeeperPerDose * Mathf.Max(0, chamber.TotalDoses - 1));

            _flashPeak = outcome.flashIntensity * strength;
            flash.enabled = _flashPeak > 0f;
            flash.intensity = _flashPeak;
            flash.color = chamber.HasPigment ? chamber.LightColor / chamber.LightColor.maxColorComponent : _flashColor;

            // A single explosion out of place is enough for the whole firework not to count.
            var place = _testZone.PlaceOf(_firework);
            if (place != BurstPlace.TestYard) _place = place;
            else if (chamber.Validity == MixValidity.Valid) _testZone.Report(transform.position);

            var isLast = chamber.Validity != MixValidity.Valid || place == BurstPlace.InHand || _chamber == recipe.Chambers.Count - 1;
            if (!isLast)
            {
                Kick(strength);
                _chamber++;
                if (HasTipLight) StartTipLight();
                else _phase = Phase.BetweenBursts;
                return;
            }

            Finish(recipe);
        }

        // The bigger the load, the deeper it sounds.
        private SoundId SoundOf(in Outcome outcome, Chamber chamber) =>
            chamber.Validity != MixValidity.Valid ? outcome.sound
            : _firework.Recipe.Shell.LightsTip ? SoundId.Burst
            : chamber.TotalDoses > 1 || _firework.Recipe.Chambers.Count > 1 ? SoundId.StrongPop
            : outcome.sound;

        private void Finish(FireworkRecipe recipe)
        {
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
            _sounds.PlayOnce(SoundId.Crackle, transform.position, CrackleVolume);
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
            if (_hiss != null) _hiss.transform.position = transform.position;
        }

        // Under the firework, no higher than this from where it was lit.
        private Vector3 AtMost(float height) => new(transform.position.x, Mathf.Min(transform.position.y, _ground + height), transform.position.z);

        private void SetFuseRate(float rate)
        {
            var emission = fuseSparks.emission;
            emission.rateOverTime = rate;
        }
    }
}
