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
            public Color skyTop;
            public Color skyHorizon;
            [Range(0f, 1f)] public float stars;
            [Range(0f, 1f)] public float reflections;
            public Color fogColor;
            [Range(0f, 0.1f), Tooltip("How soon things fade into the distance.")] public float fogDensity;

            public static Surroundings Lerp(in Surroundings from, in Surroundings to, float amount) => new()
            {
                ambientSky = Color.Lerp(from.ambientSky, to.ambientSky, amount),
                ambientEquator = Color.Lerp(from.ambientEquator, to.ambientEquator, amount),
                ambientGround = Color.Lerp(from.ambientGround, to.ambientGround, amount),
                skyTop = Color.Lerp(from.skyTop, to.skyTop, amount),
                skyHorizon = Color.Lerp(from.skyHorizon, to.skyHorizon, amount),
                stars = Mathf.Lerp(from.stars, to.stars, amount),
                reflections = Mathf.Lerp(from.reflections, to.reflections, amount),
                fogColor = Color.Lerp(from.fogColor, to.fogColor, amount),
                fogDensity = Mathf.Lerp(from.fogDensity, to.fogDensity, amount)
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
        [SerializeField] private Color sunColor = new(1f, 0.93f, 0.8f);
        [SerializeField, Tooltip("What the sun turns into at dawn and dusk.")] private Color twilightColor = new(1f, 0.46f, 0.2f);
        [SerializeField] private Color moonColor = new(0.5f, 0.64f, 1f);
        [SerializeField, Min(0f)] private float sunIntensity = 1.9f;
        [SerializeField, Min(0f)] private float moonIntensity = 0.45f;
        [SerializeField, Range(10f, 90f), Tooltip("Height at noon, in degrees.")] private float sunPeak = 70f;
        [SerializeField, Range(10f, 90f), Tooltip("Height in the middle of the night, in degrees.")] private float moonPeak = 60f;

        [Header("Surroundings")]
        [SerializeField] private Surroundings day = new()
        {
            ambientSky = new Color(0.78f, 0.86f, 0.97f),
            ambientEquator = new Color(0.8f, 0.76f, 0.7f),
            ambientGround = new Color(0.5f, 0.45f, 0.4f),
            skyTop = new Color(0.27f, 0.55f, 0.9f),
            skyHorizon = new Color(0.78f, 0.89f, 0.97f),
            reflections = 1f,
            fogColor = new Color(0.74f, 0.82f, 0.9f),
            fogDensity = 0.007f
        };
        [SerializeField, Tooltip("Half way between day and night, at dawn too.")] private Surroundings dusk = new()
        {
            ambientSky = new Color(0.52f, 0.42f, 0.55f),
            ambientEquator = new Color(0.62f, 0.4f, 0.33f),
            ambientGround = new Color(0.26f, 0.2f, 0.22f),
            skyTop = new Color(0.33f, 0.29f, 0.5f),
            skyHorizon = new Color(1f, 0.56f, 0.3f),
            stars = 0.1f,
            reflections = 0.55f,
            fogColor = new Color(0.86f, 0.52f, 0.36f),
            fogDensity = 0.013f
        };
        [SerializeField] private Surroundings night = new()
        {
            ambientSky = new Color(0.2f, 0.28f, 0.54f),
            ambientEquator = new Color(0.14f, 0.19f, 0.38f),
            ambientGround = new Color(0.08f, 0.1f, 0.19f),
            skyTop = new Color(0.05f, 0.07f, 0.17f),
            skyHorizon = new Color(0.13f, 0.18f, 0.34f),
            stars = 1f,
            reflections = 0.15f,
            fogColor = new Color(0.07f, 0.1f, 0.2f),
            fogDensity = 0.016f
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

        public Surroundings SurroundingsAt(float hour)
        {
            var amount = NightAmount(hour) * 2f;
            return amount < 1f ? Surroundings.Lerp(day, dusk, amount) : Surroundings.Lerp(dusk, night, amount - 1f);
        }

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
