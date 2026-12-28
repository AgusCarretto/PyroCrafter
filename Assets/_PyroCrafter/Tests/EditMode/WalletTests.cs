using System.Collections.Generic;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Economy;

namespace PyroCrafter.Tests
{
    public sealed class WalletTests
    {
        private readonly List<WalletChanged> _published = new();

        [SetUp]
        public void SetUp()
        {
            _published.Clear();
            EventBus.Subscribe<WalletChanged>(_published.Add);
        }

        [TearDown]
        public void TearDown() => EventBus.Unsubscribe<WalletChanged>(_published.Add);

        [Test]
        public void EveryChange_IsPublishedWithTheFullBalance()
        {
            var wallet = new Wallet();
            wallet.AddMoney(30);
            wallet.AddResearchPoints(5);

            Assert.AreEqual(30, wallet.Money);
            Assert.AreEqual(5, wallet.ResearchPoints);
            Assert.AreEqual(2, _published.Count);
            Assert.AreEqual(30, _published[1].Money);
            Assert.AreEqual(5, _published[1].ResearchPoints);
        }
    }
}
