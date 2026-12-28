using System.Collections.Generic;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using UnityEngine;

namespace PyroCrafter.Tests
{
    public sealed class WalletTests
    {
        private readonly List<decimal> _published = new();

        [SetUp]
        public void SetUp()
        {
            _published.Clear();
            EventBus.Subscribe<WalletChanged>(OnChanged);
        }

        [TearDown]
        public void TearDown() => EventBus.Unsubscribe<WalletChanged>(OnChanged);

        [Test]
        public void EveryChange_IsPublishedWithTheFullBalance()
        {
            var wallet = new Wallet();
            wallet.AddMoney(30);
            wallet.TrySpend(12);
            CollectionAssert.AreEqual(new[] { 30m, 18m }, _published);
        }

        [Test]
        public void Cents_AddUpExactly()
        {
            var wallet = new Wallet();
            for (var i = 0; i < 1000; i++) wallet.AddMoney(0.1m);
            Assert.AreEqual(100m, wallet.Money);
            wallet.AddMoney(2.5m);
            Assert.IsFalse(wallet.TrySpend(102.51m));
            Assert.IsTrue(wallet.TrySpend(102.5m));
            Assert.AreEqual(0m, wallet.Money);
        }

        [Test]
        public void Cents_SurviveSerialization()
        {
            var wallet = new Wallet(4.5m);
            Assert.AreEqual(4.5m, JsonUtility.FromJson<Wallet>(JsonUtility.ToJson(wallet)).Money);
        }

        [Test]
        public void Money_IsWrittenTheLocalWay_OnAnyComputer()
        {
            Assert.AreEqual("$2,50", GameTextSO.FormatMoney(2.5m));
            Assert.AreEqual("$1.234,00", GameTextSO.FormatMoney(1234));
        }

        private void OnChanged(WalletChanged change) => _published.Add(change.Money);
    }
}
