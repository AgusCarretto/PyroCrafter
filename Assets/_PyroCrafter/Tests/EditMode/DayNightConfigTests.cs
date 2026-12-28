using NUnit.Framework;
using PyroCrafter.Data;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Tests
{
    public sealed class DayNightConfigTests
    {
        private const string ProjectConfig = "Assets/_PyroCrafter/Data/Config/DayNightConfig.asset";
        private const int MinutesPerDay = 24 * 60;

        private DayNightConfigSO _config;

        // Thresholds are fixed here so tuning the project's asset never breaks the maths tests.
        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<DayNightConfigSO>();
            Set("realMinutesPerDay", 12f);
            Set("dayStartHour", 7f);
            Set("nightStartHour", 20f);
            Set("twilightHours", 2f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        [Test]
        public void HoursPerSecond_FitAWholeDayInItsRealMinutes() =>
            Assert.AreEqual(24f, _config.HoursPerSecond * 12f * 60f, 1e-3f);

        [TestCase(0f, false)]
        [TestCase(6.99f, false)]
        [TestCase(7f, true)]
        [TestCase(10f, true)]
        [TestCase(19.99f, true)]
        [TestCase(20f, false)]
        [TestCase(21.5f, false)]
        [TestCase(23.99f, false)]
        public void IsDay_FromDawnUntilDusk(float hour, bool isDay) => Assert.AreEqual(isDay, _config.IsDay(hour));

        [TestCase(10f, 0f)]
        [TestCase(8f, 0f, Description = "Waking up is already full day")]
        [TestCase(19f, 0f)]
        [TestCase(20f, 0.5f, Description = "Half way when the phase changes")]
        [TestCase(21f, 1f)]
        [TestCase(21.5f, 1f, Description = "Skipping ahead is already full night")]
        [TestCase(0f, 1f)]
        [TestCase(6f, 1f)]
        [TestCase(7f, 0.5f)]
        public void NightAmount_FollowsTheThresholds(float hour, float expected) =>
            Assert.AreEqual(expected, _config.NightAmount(hour), 1e-4f);

        [Test]
        public void NightAmount_NeverJumps()
        {
            for (var minute = 1; minute <= MinutesPerDay; minute++)
            {
                var step = _config.NightAmount(HourAt(minute)) - _config.NightAmount(HourAt(minute - 1));
                Assert.Less(Mathf.Abs(step), 0.02f, $"at {HourAt(minute)}");
            }
        }

        [Test]
        public void MovingAThreshold_MovesTheNightWithIt()
        {
            Set("nightStartHour", 18f);
            Assert.IsFalse(_config.IsDay(19f));
            Assert.AreEqual(0.5f, _config.NightAmount(18f), 1e-4f);
            Assert.AreEqual(1f, _config.NightAmount(19.5f), 1e-4f);
        }

        [Test]
        public void Light_OnlySwapsSunAndMoonWhileItIsOff()
        {
            var swaps = 0;
            for (var minute = 1; minute <= MinutesPerDay; minute++)
            {
                var hour = HourAt(minute);
                var before = HourAt(minute - 1);
                var turn = Quaternion.Angle(_config.LightRotation(before), _config.LightRotation(hour));
                var brightness = Mathf.Min(_config.LightIntensity(before), _config.LightIntensity(hour));
                if (turn > 1f)
                {
                    swaps++;
                    Assert.Less(brightness, 0.01f, $"turns {turn} degrees at {hour}");
                }

                var change = Mathf.Abs(_config.LightIntensity(hour) - _config.LightIntensity(before));
                Assert.Less(change, 0.1f, $"intensity jumps at {hour}");
            }

            Assert.AreEqual(2, swaps, "once at dusk and once at dawn");
        }

        // Under roughly 0.001 URP drops the main light and swaps shader variants: a flash in the Editor, a hitch in a build.
        [Test]
        public void Light_NeverGoesOutCompletely()
        {
            for (var minute = 0; minute < MinutesPerDay; minute++)
                Assert.Greater(_config.LightIntensity(HourAt(minute)), 0.002f, $"at {HourAt(minute)}");
        }

        [Test]
        public void Light_NeverShinesFromBelow()
        {
            for (var minute = 0; minute < MinutesPerDay; minute++)
                Assert.Less((_config.LightRotation(HourAt(minute)) * Vector3.forward).y, 0f, $"at {HourAt(minute)}");
        }

        [Test]
        public void Moon_IsDimmerThanTheSun_ButNeverOff()
        {
            Assert.Greater(_config.LightIntensity(21.5f), 0f);
            Assert.Less(_config.LightIntensity(21.5f), _config.LightIntensity(10f));
        }

        [Test]
        public void ProjectConfig_SendsEveryJumpToTheRightPhase()
        {
            var config = AssetDatabase.LoadAssetAtPath<DayNightConfigSO>(ProjectConfig);
            Assert.IsNotNull(config, ProjectConfig);
            Assert.IsTrue(config.IsDay(config.StartHour), "the game starts by day");
            Assert.IsFalse(config.IsDay(config.SkipToNightHour), "skipping ahead lands at night");
            Assert.IsTrue(config.IsDay(config.WakeUpHour), "sleeping lands by day");
        }

        // Wraps at midnight, like the clock does.
        private static float HourAt(int minute) => minute % MinutesPerDay / 60f;

        private void Set(string field, float value)
        {
            var so = new SerializedObject(_config);
            so.FindProperty(field).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
