using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using UnityEngine;

namespace PyroCrafter.Tests
{
    /// <summary>XP, levels and skill points, with the values the game ships with.</summary>
    public sealed class ProgressionServiceTests
    {
        private readonly TestAssets _assets = new();
        private readonly List<LevelReached> _levels = new();
        private readonly List<ProgressChanged> _changes = new();
        private ProgressionConfigSO _config;
        private ProgressionService _progression;
        private ShellSO _shell;
        private ChemicalSO _powder;
        private FuseSO _fuse;

        [SetUp]
        public void SetUp()
        {
            _levels.Clear();
            _changes.Clear();
            _config = _assets.Asset<ProgressionConfigSO>();
            _shell = _assets.Asset<ShellSO>(("id", "shell"), ("value", 3), ("maxDoses", 3));
            _powder = _assets.Asset<ChemicalSO>(("id", "powder"), ("value", 2));
            _fuse = _assets.Asset<FuseSO>(("id", "fuse"));
            _progression = new ProgressionService(_config, new ProgressionState());
            EventBus.Subscribe<LevelReached>(_levels.Add);
            EventBus.Subscribe<ProgressChanged>(_changes.Add);
        }

        [TearDown]
        public void TearDown()
        {
            EventBus.Unsubscribe<LevelReached>(_levels.Add);
            EventBus.Unsubscribe<ProgressChanged>(_changes.Add);
            _assets.DestroyAll();
        }

        [Test]
        public void Curve_KeepsGrowing_EvenPastTheTable()
        {
            CollectionAssert.AreEqual(new[] { 100, 160, 240, 350, 480 }, Enumerable.Range(1, 5).Select(_config.XpToLeave));
            for (var level = 1; level < 30; level++)
                Assert.Greater(_config.XpToLeave(level + 1), _config.XpToLeave(level), $"level {level}");
            Assert.Greater(_config.XpToLeave(5000), 0, "never overflows");
        }

        [Test]
        public void EnoughXp_LevelsUp_KeepsTheRest_AndGivesAPoint()
        {
            _progression.AddXp(99);
            Assert.AreEqual((1, 99, 0), State);
            _progression.AddXp(6);
            Assert.AreEqual((2, 5, 1), State);
            Assert.AreEqual(160, _progression.XpForNextLevel);
            Assert.AreEqual(2, _levels.Single().Level);
            Assert.AreEqual(1, _levels.Single().SkillPoints);
        }

        [Test]
        public void ALotOfXp_GoesUpSeveralLevelsAtOnce()
        {
            _progression.AddXp(100 + 160 + 240 + 7);
            Assert.AreEqual((4, 7, 3), State);
            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, _levels.Select(level => level.Level));
            Assert.AreEqual(1, _changes.Count, "the HUD is refreshed once");
            Assert.AreEqual((4, 7, 350, 3), (_changes[0].Level, _changes[0].Xp, _changes[0].XpForNextLevel, _changes[0].SkillPoints));
        }

        [TestCase("1", 10)]
        [TestCase("2", 14)]
        [TestCase("3", 18)]
        [TestCase("1/1", 30)]
        [TestCase("3/3", 45)]
        [TestCase("1/1/1", 55)]
        [TestCase("3/3/3", 80)]
        public void BaseXp_GrowsWithChambersAndDoses(string mix, int expected) => Assert.AreEqual(expected, _config.BaseXp(Recipe(mix)));

        [Test]
        public void FirstApproval_IsWorthFiveTimesTheBase_InTotal()
        {
            Assert.AreEqual(50, _progression.RewardDetonation(Recipe("1"), true));
            Assert.AreEqual(50, _progression.Xp);
            Assert.AreEqual(10, _progression.RewardDetonation(Recipe("1"), false));
            Assert.AreEqual(60, _progression.Xp);
        }

        [Test]
        public void ThreeSingleRecipes_ReachLevelTwo_AndNearlyThree()
        {
            foreach (var mix in new[] { "1", "2", "3" }) _progression.RewardDetonation(Recipe(mix), true);
            Assert.AreEqual((2, 110, 1), State);
        }

        [TestCase(0.25f, "3/3", 11)]
        [TestCase(0.25f, "1", 3)]
        [TestCase(0f, "3/3", 0)]
        [TestCase(1f, "1", 10)]
        public void Sale_GivesAConfigurableShareOfTheBase(float fraction, string mix, int expected)
        {
            TestAssets.Write(_config, ("saleXpFraction", fraction));
            Assert.AreEqual(expected, _progression.RewardSale(Recipe(mix)));
            Assert.AreEqual(expected, _progression.Xp);
        }

        [Test]
        public void Points_AreSpentOnlyIfThereAreEnough()
        {
            _progression.AddXp(100);
            Assert.IsFalse(_progression.TrySpendPoints(2));
            Assert.AreEqual(1, _progression.SkillPoints);
            Assert.IsTrue(_progression.TrySpendPoints(1));
            Assert.AreEqual(0, _progression.SkillPoints);
            Assert.AreEqual(0, _changes[^1].SkillPoints);
        }

        [Test]
        public void State_SurvivesSerialization()
        {
            _progression.AddXp(130);
            var state = JsonUtility.FromJson<ProgressionState>(JsonUtility.ToJson(_progression.State));
            _progression = new ProgressionService(_config, state);
            Assert.AreEqual((2, 30, 1), State);
        }

        [Test]
        public void PendingXp_FromAnOlderSave_BecomesLevels()
        {
            _progression = new ProgressionService(_config, new ProgressionState { xp = 150 });
            Assert.AreEqual((2, 50, 1), State);
        }

        private (int, int, int) State => (_progression.Level, _progression.Xp, _progression.SkillPoints);

        private FireworkRecipe Recipe(string mix) =>
            new(_shell, mix.Split('/').Select(doses => new[] { new ChemicalDose(_powder, int.Parse(doses)) }), _fuse);
    }
}
