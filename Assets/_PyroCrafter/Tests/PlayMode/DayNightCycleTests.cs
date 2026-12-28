using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.World;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PyroCrafter.Tests
{
    /// <summary>Lets time pass in the real scene: the clock, the bed, the light and what the HUD shows.</summary>
    public sealed class DayNightCycleTests
    {
        private readonly List<TimeChanged> _times = new();
        private DayNightCycleManager _cycle;
        private TimeSkipPoint _bed;
        private Volume _day, _night;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            EventBus.Subscribe<TimeChanged>(_times.Add);
            SceneManager.sceneLoaded += ForgetPreviousScene;
            yield return SceneManager.LoadSceneAsync("Neighborhood");
            yield return null;
            _cycle = Object.FindAnyObjectByType<DayNightCycleManager>();
            _bed = Object.FindAnyObjectByType<TimeSkipPoint>();
            _day = GameObject.Find("Day Volume").GetComponent<Volume>();
            _night = GameObject.Find("Night Volume").GetComponent<Volume>();
        }

        [TearDown]
        public void TearDown()
        {
            EventBus.Unsubscribe<TimeChanged>(_times.Add);
            SceneManager.sceneLoaded -= ForgetPreviousScene;
        }

        [Test]
        public void Game_StartsOnDayOne_AtTenInTheMorning()
        {
            AssertTime(_times[0], day: 1, hour: 10, minute: 0, isDay: true);
            AssertLooksLikeDay();
        }

        [Test]
        public void Bed_ByDay_JumpsToTonight()
        {
            StringAssert.Contains("noche", _bed.GetInteraction(null).Label);

            Assert.IsFalse(_bed.Interact(null), "never takes what the player holds");
            // Nothing is awaited here on purpose: the light and the HUD must already be up to date.
            AssertTime(_times.Last(), day: 1, hour: 21, minute: 30, isDay: false);
            AssertLooksLikeNight();
            Assert.AreEqual("Día 1 21:30 De noche", ClockText());
        }

        [Test]
        public void Bed_ByNight_SleepsUntilTheNextMorning()
        {
            _bed.Interact(null);
            StringAssert.Contains("mañana", _bed.GetInteraction(null).Label);

            _bed.Interact(null);
            AssertTime(_times.Last(), day: 2, hour: 8, minute: 0, isDay: true);
            AssertLooksLikeDay();
            Assert.AreEqual("Día 2 08:00 De día", ClockText());
        }

        [Test]
        public void Dusk_IsHalfDayAndHalfNight()
        {
            _cycle.ShowHour(20f);
            Assert.AreEqual(0.5f, _day.weight, 1e-3f);
            Assert.AreEqual(0.5f, _night.weight, 1e-3f);
        }

        [UnityTest]
        public IEnumerator Time_IsPublishedOncePerMinute_NotPerFrame()
        {
            _cycle.SkipToNight();
            _times.Clear();
            var frames = 0;
            // Half a real second per game minute, so this is a bit over four minutes.
            for (var until = Time.time + 2.2f; Time.time < until; frames++) yield return null;

            Assert.That(_times.Select(t => t.Minute).ToArray(), Is.EqualTo(new[] { 31, 32, 33, 34 }));
            Assert.Greater(frames, _times.Count * 2, "too few frames to prove anything");
        }

        [Test]
        public void Checking_EveryFrame_DoesNotAllocate()
        {
            // Lands exactly on the minute, so the next one cannot start during the check.
            _cycle.SkipToNight();
            AllocationAssert.UpdateIsFree(_cycle);
            AllocationAssert.IsFree(() => _bed.GetInteraction(null), "aiming at the bed");
        }

        // The scene of the previous test keeps publishing until the new one replaces it.
        private void ForgetPreviousScene(Scene scene, LoadSceneMode mode) => _times.Clear();

        private void AssertLooksLikeDay()
        {
            Assert.AreEqual(1f, _day.weight, "day volume");
            Assert.AreEqual(0f, _night.weight, "night volume");
            Assert.Greater(RenderSettings.sun.intensity, 1f, "sun");
            Assert.IsNull(GameObject.Find("Lamp"), "yard lantern");
        }

        private void AssertLooksLikeNight()
        {
            Assert.AreEqual(0f, _day.weight, "day volume");
            Assert.AreEqual(1f, _night.weight, "night volume");
            Assert.Less(RenderSettings.sun.intensity, 1f, "moon");
            Assert.IsNotNull(GameObject.Find("Lamp"), "yard lantern");
        }

        private static void AssertTime(TimeChanged time, int day, int hour, int minute, bool isDay) =>
            Assert.AreEqual((day, hour, minute, isDay), (time.Day, time.Hour, time.Minute, time.IsDay));

        // Only the words, so the separators can be restyled freely.
        private static string ClockText()
        {
            var label = GameObject.Find("Clock").GetComponentInChildren<TMP_Text>();
            label.ForceMeshUpdate();
            return string.Join(" ", label.GetParsedText().Split(' ', '·').Where(word => word.Length > 0));
        }
    }
}
