using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace PyroCrafter.World
{
    /// <summary>Keeps the game clock running and makes the world look like the hour it shows.</summary>
    public sealed class DayNightCycleManager : MonoBehaviour
    {
        // Properties of the GradientSky shader.
        private static readonly int SkyTop = Shader.PropertyToID("_Top");
        private static readonly int SkyHorizon = Shader.PropertyToID("_Horizon");
        private static readonly int SkyGround = Shader.PropertyToID("_Ground");
        private static readonly int SkyStars = Shader.PropertyToID("_Stars");

        [SerializeField] private DayNightConfigSO config;
        [SerializeField, Tooltip("One directional light: the sun by day and the moon by night.")] private Light sunAndMoon;
        [SerializeField] private Volume dayVolume;
        [SerializeField] private Volume nightVolume;
        [SerializeField, Tooltip("Switched on at dusk and off at dawn.")] private GameObject[] nightLamps;

        private Material _sky;
        private int _publishedMinute = -1;
        private bool _publishedIsDay;

        public GameClock Clock { get; private set; }
        public bool IsDay => config.IsDay(Clock.Hour);

        private void Awake()
        {
            // A saved game sets it before this runs.
            Clock ??= new GameClock(config.StartHour);
            // A copy, because darkening the original would change the asset itself.
            _sky = new Material(RenderSettings.skybox);
            RenderSettings.skybox = _sky;
        }

        // In Start because by then every view has subscribed.
        private void Start() => Refresh();

        private void Update()
        {
            Clock.Advance(Time.deltaTime * config.HoursPerSecond);
            Refresh();
        }

        private void OnDestroy() => Destroy(_sky);

        /// <summary>Continues from a saved time. Only valid while the scene is waking up.</summary>
        public void Restore(GameClock clock) => Clock = clock;

        public void SkipToNight() => JumpTo(config.SkipToNightHour);

        public void SleepUntilMorning() => JumpTo(config.WakeUpHour);

        /// <summary>Makes the world look like that hour without moving the clock.</summary>
        public void ShowHour(float hour)
        {
            sunAndMoon.transform.rotation = config.LightRotation(hour);
            sunAndMoon.color = config.LightColor(hour);
            sunAndMoon.intensity = config.LightIntensity(hour);

            var night = config.NightAmount(hour);
            dayVolume.weight = 1f - night;
            nightVolume.weight = night;

            var surroundings = config.SurroundingsAt(hour);
            RenderSettings.ambientSkyColor = surroundings.ambientSky;
            RenderSettings.ambientEquatorColor = surroundings.ambientEquator;
            RenderSettings.ambientGroundColor = surroundings.ambientGround;
            RenderSettings.reflectionIntensity = surroundings.reflections;
            RenderSettings.fogColor = surroundings.fogColor;
            RenderSettings.fogDensity = surroundings.fogDensity;
            if (_sky != null)
            {
                _sky.SetColor(SkyTop, surroundings.skyTop);
                _sky.SetColor(SkyHorizon, surroundings.skyHorizon);
                // What is far away ends up in the fog, so the edge of the world does not show.
                _sky.SetColor(SkyGround, surroundings.fogColor);
                _sky.SetFloat(SkyStars, surroundings.stars);
            }

            var isDay = config.IsDay(hour);
            foreach (var lamp in nightLamps) lamp.SetActive(!isDay);
        }

        private void JumpTo(float hour)
        {
            Clock.SkipTo(hour);
            Refresh();
        }

        private void Refresh()
        {
            ShowHour(Clock.Hour);
            PublishTime();
        }

        private void PublishTime()
        {
            var minute = Clock.MinuteOfDay;
            var isDay = IsDay;
            if (minute == _publishedMinute && isDay == _publishedIsDay) return;

            _publishedMinute = minute;
            _publishedIsDay = isDay;
            EventBus.Publish(new TimeChanged(Clock.Day, minute / 60, minute % 60, isDay));
        }
    }
}
