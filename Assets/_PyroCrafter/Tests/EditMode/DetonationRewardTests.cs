using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using UnityEngine;

namespace PyroCrafter.Tests
{
    /// <summary>What setting off a firework pays, and everything that makes it pay nothing.</summary>
    public sealed class DetonationRewardTests
    {
        private readonly TestAssets _assets = new();
        private readonly List<string> _notices = new();
        private readonly List<FireworkRewarded> _rewards = new();
        private GameSession _session;
        private ShellSO _shell;
        private ChemicalSO _powder;
        private FuseSO _fuse;

        [SetUp]
        public void SetUp()
        {
            _notices.Clear();
            _rewards.Clear();
            var separator = _assets.Asset<SeparatorSO>(("id", "separator"), ("value", 2));
            _shell = _assets.Asset<ShellSO>(("id", "shell"), ("value", 3), ("maxDoses", 3), ("separator", separator));
            _powder = _assets.Asset<ChemicalSO>(("id", "powder"), ("value", 2));
            _fuse = _assets.Asset<FuseSO>(("id", "fuse"));
            _session = _assets.Scene<GameSession>(("texts", _assets.Asset<GameTextSO>()),
                ("progressionConfig", _assets.Asset<ProgressionConfigSO>()), ("skillTree", _assets.Tree()));
            EventBus.Subscribe<NoticeRaised>(OnNotice);
            EventBus.Subscribe<FireworkRewarded>(_rewards.Add);
        }

        [TearDown]
        public void TearDown()
        {
            EventBus.Unsubscribe<NoticeRaised>(OnNotice);
            EventBus.Unsubscribe<FireworkRewarded>(_rewards.Add);
            _assets.DestroyAll();
        }

        [Test]
        public void HalfThePrice_IsPaidToTheCent_FirstTimeAndLater()
        {
            SetOff("1");
            Assert.AreEqual((2.5m, 50), (_session.Wallet.Money, _session.Progression.Xp));
            SetOff("1");
            Assert.AreEqual((5m, 60), (_session.Wallet.Money, _session.Progression.Xp));
            CollectionAssert.AreEqual(new[] { true, false }, _rewards.Select(reward => reward.IsFirstApproval));
            CollectionAssert.AreEqual(new[] { 50, 10 }, _rewards.Select(reward => reward.Xp));
            CollectionAssert.AreEqual(new[] { 2.5m, 2.5m }, _rewards.Select(reward => reward.Money));
        }

        [TestCase("2", 3.5)]
        [TestCase("3", 4.5)]
        [TestCase("1/1", 4.5)]
        [TestCase("3/3/3", 12.5)]
        public void EveryPrice_PaysItsHalf(string mix, double expected)
        {
            SetOff(mix);
            Assert.AreEqual((decimal)expected, _session.Wallet.Money);
        }

        [TestCase("0")]
        [TestCase("4")]
        [TestCase("1/0")]
        [TestCase("5/1")]
        [TestCase("1/1/4")]
        public void AnyBadChamber_PaysNothing_AndIsNotApproved(string mix)
        {
            SetOff(mix);
            AssertNothingWon(mix);
        }

        [TestCase(BurstPlace.InHand)]
        [TestCase(BurstPlace.Elsewhere)]
        public void AGoodOne_InHandOrOutsideTheYard_PaysNothing(BurstPlace place)
        {
            SetOff("2/2", place);
            AssertNothingWon("2/2");
        }

        [Test]
        public void ApprovedRecipe_InHand_AlsoPaysNothing()
        {
            SetOff("1");
            SetOff("1", BurstPlace.InHand);
            Assert.AreEqual((2.5m, 50), (_session.Wallet.Money, _session.Progression.Xp));
        }

        [Test]
        public void Failure_NamesTheChamber()
        {
            SetOff("2/4");
            StringAssert.Contains("Cámara 2", _notices.Single());
            StringAssert.Contains("4 dosis", _notices.Single());
        }

        [Test]
        public void CashShare_CanBeTurnedOff()
        {
            var config = _assets.Asset<ProgressionConfigSO>(("validDetonationCashFraction", 0f));
            TestAssets.Write(_session, ("progressionConfig", config));
            SetOff("3");
            Assert.AreEqual((0m, 90), (_session.Wallet.Money, _session.Progression.Xp));
        }

        private void AssertNothingWon(string mix)
        {
            Assert.AreEqual((0m, 0, 1), (_session.Wallet.Money, _session.Progression.Xp, _session.Progression.Level));
            Assert.AreEqual(ProductStatus.Untested, _session.Products.StatusOf(Recipe(mix)));
            Assert.IsEmpty(_rewards);
            Assert.AreEqual(1, _notices.Count, "says why");
        }

        private void SetOff(string mix, BurstPlace place = BurstPlace.TestYard) =>
            _session.RecordTest(new FireworkTested(Recipe(mix), Vector3.zero, place));

        private FireworkRecipe Recipe(string mix) => new(_shell, mix.Split('/').Select(doses =>
            doses == "0" ? new ChemicalDose[0] : new[] { new ChemicalDose(_powder, int.Parse(doses)) }), _fuse);

        private void OnNotice(NoticeRaised notice) => _notices.Add(notice.Text);
    }
}
