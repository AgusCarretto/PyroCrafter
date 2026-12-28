using NUnit.Framework;
using PyroCrafter.World;

namespace PyroCrafter.Tests
{
    public sealed class GameClockTests
    {
        [Test]
        public void NewClock_StartsOnDayOne()
        {
            AssertTime(new GameClock(10f), day: 1, hour: 10, minute: 0);
        }

        [Test]
        public void Advance_MovesTheHour_WithinTheSameDay()
        {
            var clock = new GameClock(10f);
            clock.Advance(2.75);
            AssertTime(clock, day: 1, hour: 12, minute: 45);
        }

        [TestCase(0.25, 1, 23, 45)]
        [TestCase(0.5, 2, 0, 0, Description = "Midnight already belongs to the next day")]
        [TestCase(1.0, 2, 0, 30)]
        [TestCase(49.0, 4, 0, 30, Description = "Several midnights in one step")]
        public void Advance_ChangesTheDayAtMidnight(double hours, int day, int hour, int minute)
        {
            var clock = new GameClock(23.5f);
            clock.Advance(hours);
            AssertTime(clock, day, hour, minute);
        }

        [Test]
        public void Advance_FrameByFrame_DoesNotDrift()
        {
            var clock = new GameClock(10f);
            // A 12-minute day at 60 frames per second.
            const int frames = 12 * 60 * 60;
            for (var i = 0; i < frames; i++) clock.Advance(24.0 / frames);

            Assert.AreEqual(2, clock.Day);
            Assert.AreEqual(10f, clock.Hour, 1e-4f);
        }

        [Test]
        public void SkipTo_LaterToday_KeepsTheDay()
        {
            var clock = new GameClock(10f);
            clock.SkipTo(21.5f);
            AssertTime(clock, day: 1, hour: 21, minute: 30);
        }

        [Test]
        public void SkipTo_AnEarlierHour_MeansTomorrow()
        {
            var clock = new GameClock(21.5f);
            clock.SkipTo(8f);
            AssertTime(clock, day: 2, hour: 8, minute: 0);
        }

        [Test]
        public void SkipTo_AfterMidnight_DoesNotLoseAWholeDay()
        {
            var clock = new GameClock(23f);
            clock.Advance(2.5);
            AssertTime(clock, day: 2, hour: 1, minute: 30);

            clock.SkipTo(8f);
            AssertTime(clock, day: 2, hour: 8, minute: 0);
        }

        private static void AssertTime(GameClock clock, int day, int hour, int minute)
        {
            Assert.AreEqual(day, clock.Day, "day");
            Assert.AreEqual(hour * 60 + minute, clock.MinuteOfDay, "minute of the day");
        }
    }
}
