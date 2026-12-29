using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;

namespace PyroCrafter.Tests
{
    /// <summary>The shortcuts to try things out: they go through the real services, and no release build has them.</summary>
    public sealed class DevToolsTests
    {
        private readonly TestAssets _assets = new();

        [TearDown]
        public void TearDown() => _assets.DestroyAll();

        [Test]
        public void Grant_AddsPointsAndMoney_AndTellsEveryone()
        {
            var skill = _assets.Asset<SkillNodeSO>(("id", "skill"), ("cost", 5));
            var session = _assets.Scene<GameSession>(("texts", _assets.Asset<GameTextSO>()),
                ("progressionConfig", _assets.Asset<ProgressionConfigSO>()), ("skillTree", _assets.Tree(skill)));
            var statuses = new List<SkillStatus>();
            var balances = new List<decimal>();
            var progress = new List<ProgressChanged>();
            void OnStatus(SkillStatusChanged change) => statuses.Add(change.Status);
            void OnMoney(WalletChanged change) => balances.Add(change.Money);
            EventBus.Subscribe<SkillStatusChanged>(OnStatus);
            EventBus.Subscribe<WalletChanged>(OnMoney);
            EventBus.Subscribe<ProgressChanged>(progress.Add);
            try
            {
                Assert.AreEqual(SkillStatus.TooExpensive, session.Skills.StatusOf(skill));
                session.Grant(new DevGrantRequested(5, 0m));
                Assert.AreEqual((5, 1, 0), (session.Progression.SkillPoints, session.Progression.Level, session.Progression.Xp));
                Assert.AreEqual(5, progress.Single().SkillPoints);
                Assert.AreEqual(SkillStatus.Available, statuses.Last());
                Assert.IsEmpty(balances);
                session.Grant(new DevGrantRequested(0, 100m));
                Assert.AreEqual(100m, balances.Single());
                Assert.AreEqual(100m, session.Wallet.Money);
                Assert.AreEqual(5, session.Progression.State.skillPoints, "the state that is saved");
            }
            finally
            {
                EventBus.Unsubscribe<SkillStatusChanged>(OnStatus);
                EventBus.Unsubscribe<WalletChanged>(OnMoney);
                EventBus.Unsubscribe<ProgressChanged>(progress.Add);
            }
        }

        [Test]
        public void NothingOfIt_IsLeftInAReleaseBuild()
        {
            var words = new[] { "DevGrant", "DevStrip", "DevButton", "[DEV]", "GrantPoints" };
            var found = new HashSet<string>();
            foreach (var file in Directory.GetFiles("Assets/_PyroCrafter/Scripts", "*.cs", SearchOption.AllDirectories))
            {
                var isGuarded = false;
                foreach (var line in File.ReadAllLines(file).Select(line => line.Trim()))
                {
                    if (line.StartsWith("#if ")) isGuarded = line == "#if UNITY_EDITOR || DEVELOPMENT_BUILD";
                    else if (line.StartsWith("#")) isGuarded = false;
                    foreach (var word in words.Where(line.Contains))
                    {
                        found.Add(word);
                        Assert.IsTrue(isGuarded, $"{Path.GetFileName(file)}: {line}");
                    }
                }
            }

            CollectionAssert.AreEquivalent(words, found, "this test looks for the right names");
        }
    }
}
