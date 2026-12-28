using NUnit.Framework;
using PyroCrafter.Core;

namespace PyroCrafter.Tests
{
    public sealed class EventBusTests
    {
        private readonly struct Ping : IGameEvent
        {
            public readonly int Value;
            public Ping(int value) => Value = value;
        }

        private readonly struct Pong : IGameEvent { }

        private int _received;

        [SetUp]
        public void SetUp()
        {
            EventBus.Clear();
            _received = 0;
        }

        [TearDown]
        public void TearDown() => EventBus.Clear();

        private void OnPing(Ping ping) => _received += ping.Value;

        [Test]
        public void Publish_WithoutSubscribers_DoesNotThrow() =>
            Assert.DoesNotThrow(() => EventBus.Publish(new Ping(1)));

        [Test]
        public void Publish_ReachesSubscriber_WithPayload()
        {
            EventBus.Subscribe<Ping>(OnPing);
            EventBus.Publish(new Ping(7));
            Assert.AreEqual(7, _received);
        }

        [Test]
        public void Publish_IgnoresOtherEventTypes()
        {
            EventBus.Subscribe<Ping>(OnPing);
            EventBus.Publish(new Pong());
            Assert.AreEqual(0, _received);
        }

        [Test]
        public void Unsubscribe_StopsDelivery()
        {
            EventBus.Subscribe<Ping>(OnPing);
            EventBus.Unsubscribe<Ping>(OnPing);
            EventBus.Publish(new Ping(1));
            Assert.AreEqual(0, _received);
        }

        [Test]
        public void Clear_DropsLeakedHandlers_EveryTime()
        {
            // Twice: the reset must keep working for every Play session, not just the first one.
            for (var session = 0; session < 2; session++)
            {
                EventBus.Subscribe<Ping>(OnPing);
                EventBus.Clear();
                EventBus.Publish(new Ping(1));
            }

            Assert.AreEqual(0, _received);
        }
    }
}
