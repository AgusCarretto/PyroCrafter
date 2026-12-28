using System;
using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>
    /// When day turns into night and what each one looks like. Everything is derived from the hour,
    /// so moving a threshold also moves the light, the sky and the post-processing.
    /// </summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Day Night Config", fileName = "DayNightConfig")]
    public sealed class DayNightConfigSO : ScriptableObject
    {
        /// <summary>What surrounds the player besides the sun or the moon.</summary>
        [Serializable]
        public struct Surroundings
        {
            public Color ambientSky;
            public Color ambientEquator;
            public Color ambientGround;
            public Color skyTint;
            [Range(0f, 5f), Tooltip("Less atmosphere gives a darker, deeper sky.")] public float skyAtmosphere;
            [Min(0f)] public float skyExposure;
            [Range(0f, 1f)] public float reflections;

            public static Surroundings Lerp(in Surroundings from, in Surroundings to, float amount) => new()
            {
                ambientSky = Color.Lerp(from.ambientSky, to.ambientSky, amount),
                ambientEquator = Color.Lerp(from.ambientEquator, to.ambientEquator, amount),
                ambientGround = Color.Lerp(from.ambientGround, to.ambientGround, amount),
                skyTint = Color.Lerp(from.skyTint, to.skyTint, amount),
                skyAtmosphere = Mathf.Lerp(from.skyAtmosphere, to.skyAtmosphere, amount),
                skyExposure = Mathf.Lerp(from.skyExposure, to.skyExposure, amount),
                reflections = Mathf.Lerp(from.reflections, to.reflections, amount)
            };
        }

        private const float HoursPerDay = 24f;
        // At 10:00 this path puts the sun where the shadows leave the test pad clear.
        private const float SunriseYaw = 128f;
        private const float SunsetYaw = 232f;
        private const float HorizonPitch = 5f;
        // Too dim to notice, but URP drops a main light that is off and changes shader variants for it.
        private const float MinLightIntensity = 0.005f;

        [Header("Clock (hours are decimal: 21.5 is 21:30)")]
        [SerializeField, Min(0.1f)] private float realMinutesPerDay = 12f;
        [SerializeField, Range(0f, 23.99f)] private float startHour = 10f;
        [SerializeField, Range(0f, 23.99f), Tooltip("Where the bed jumps to by day.")] private float skipToNightHour = 21.5f;
        [SerializeField, Range(0f, 23.99f), Tooltip("Where the bed jumps to by night.")] private float wakeUpHour = 8f;

        [Header("Phases")]
        [SerializeField, Range(1f, 11f)] private float dayStartHour = 7f;
        [SerializeField, Range(13f, 23f)] private float nightStartHour = 20f;
        [SerializeField, Range(0.1f, 4f), Tooltip("Hours that dawn and dusk take, centred on the two hours above.")]
        private float twilightHours = 2f;

        [Header("Sun and moon (one light plays both)")]
        [SerializeField] private Color sunColor = new(1f, 0.95f, 0.84f);
        [SerializeField, Tooltip("What the sun turns into at dawn and dusk.")] private Color twilightColor = new(1f, 0.55f, 0.28f);
        [SerializeField] private Color moonColor = new(0.55f, 0.68f, 1f);
        [SerializeField, Min(0f)] private float sunIntensity = 1.6f;
        [SerializeField, Min(0f)] private float moonIntensity = 0.35f;
        [SerializeField, Range(10f, 90f), Tooltip("Height at noon, in degrees.")] private float sunPeak = 70f;
        [SerializeField, Range(10f, 90f), Tooltip("Height in the middle of the night, in degrees.")] private float moonPeak = 60f;

        [Header("Surroundings")]
        [SerializeField] private Surroundings day = new()
        {
            ambientSky = new Color(0.62f, 0.72f, 0.88f),
            ambientEquator = new Color(0.58f, 0.56f, 0.55f),
            ambientGround = new Color(0.34f, 0.32f, 0.30f),
            skyTint = new Color(0.5f, 0.5f, 0.5f),
            skyAtmosphere = 1f,
            skyExposure = 1.3f,
            reflections = 1f
        };
        [SerializeField] private Surroundings night = new()
        {
            ambientSky = new Color(0.24f, 0.31f, 0.52f),
            ambientEquator = new Color(0.17f, 0.21f, 0.36f),
            ambientGround = new Color(0.10f, 0.11f, 0.18f),
            skyTint = new Color(0.25f, 0.35f, 0.7f),
            skyAtmosphere = 0.5f,
            skyExposure = 0.25f,
            reflections = 0.15f
        };

        public float StartHour => startHour;
        public float SkipToNightHour => skipToNightHour;
        public float WakeUpHour => wakeUpHour;
        public float HoursPerSecond => HoursPerDay / (realMinutesPerDay * 60f);

        private float DayLength => nightStartHour - dayStartHour;

        public bool IsDay(float hour) => hour >= dayStartHour && hour < nightStartHour;

        /// <summary>0 in full daylight, 1 in full night and 0.5 at the moment the phase changes.</summary>
        public float NightAmount(float hour)
        {
            var presence = PhasePresence(hour);
            return IsDay(hour) ? 1f - presence : presence;
        }

        /// <summary>The moon rises opposite to where the sun sets, so it travels over the backyard.</summary>
        public Quaternion LightRotation(float hour)
        {
            var isDay = IsDay(hour);
            var progress = PhaseHours(hour) / (isDay ? DayLength : HoursPerDay - DayLength);
            var pitch = Mathf.Lerp(HorizonPitch, isDay ? sunPeak : moonPeak, Mathf.Sin(progress * Mathf.PI));
            var yaw = isDay
                ? Mathf.Lerp(SunriseYaw, SunsetYaw, progress)
                : Mathf.Lerp(SunsetYaw - 180f, SunriseYaw - 180f, progress);
            return Quaternion.Euler(pitch, yaw, 0f);
        }

        public Color LightColor(float hour) =>
            IsDay(hour) ? Color.Lerp(twilightColor, sunColor, Visibility(hour)) : moonColor;

        /// <summary>Fades out at each phase change, which hides the swap between sun and moon.</summary>
        public float LightIntensity(float hour) =>
            Mathf.Max(MinLightIntensity, (IsDay(hour) ? sunIntensity : moonIntensity) * Visibility(hour));

        public Surroundings SurroundingsAt(float hour) => Surroundings.Lerp(day, night, NightAmount(hour));

        private float Visibility(float hour) => PhasePresence(hour) * 2f - 1f;

        // How settled the current phase is: 0.5 when it starts or ends, 1 away from dawn and dusk.
        private float PhasePresence(float hour)
        {
            var elapsed = PhaseHours(hour);
            var remaining = (IsDay(hour) ? DayLength : HoursPerDay - DayLength) - elapsed;
            return Mathf.SmoothStep(0f, 1f, 0.5f + Mathf.Min(elapsed, remaining) / twilightHours);
        }

        // Hours since the current phase began. The night one keeps counting past midnight.
        private float PhaseHours(float hour) =>
            Mathf.Repeat(hour - (IsDay(hour) ? dayStartHour : nightStartHour), HoursPerDay);
    }
}
