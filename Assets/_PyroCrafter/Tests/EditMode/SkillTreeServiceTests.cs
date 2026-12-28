using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using UnityEditor;

namespace PyroCrafter.Tests
{
    /// <summary>What can be unlocked, in which order, at what price, and what each skill changes.</summary>
    public sealed class SkillTreeServiceTests
    {
        private readonly TestAssets _assets = new();
        private readonly List<string> _unlocked = new();
        private SkillNodeSO _root, _double, _triple, _quick, _soon;
        private ProgressionService _progression;
        private SkillTreeService _skills;

        [SetUp]
        public void SetUp()
        {
            _unlocked.Clear();
            _root = Node("root", 0, null, ("startsUnlocked", true));
            _double = Node("double", 1, _root, ("effect", (int)SkillEffect.Chambers), ("amount", 2f));
            _triple = Node("triple", 2, _double, ("effect", (int)SkillEffect.Chambers), ("amount", 3f));
            _quick = Node("quick", 1, null, ("effect", (int)SkillEffect.HoldTime), ("amount", 0.5f));
            _soon = Node("soon", 0, null, ("isComingSoon", true));
            _progression = new ProgressionService(_assets.Asset<ProgressionConfigSO>(), new ProgressionState());
            _skills = new SkillTreeService(_assets.Tree(_root, _double, _triple, _quick, _soon), _unlocked, _progression);
        }

        [TearDown]
        public void TearDown() => _assets.DestroyAll();

        [Test]
        public void NewGame_OnlyHasTheRoot()
        {
            Assert.AreEqual(SkillStatus.Unlocked, _skills.StatusOf(_root));
            Assert.AreEqual(SkillStatus.TooExpensive, _skills.StatusOf(_double));
            Assert.AreEqual(SkillStatus.NeedsParent, _skills.StatusOf(_triple));
            Assert.AreEqual(SkillStatus.ComingSoon, _skills.StatusOf(_soon));
            Assert.AreEqual((1, 1f), (_skills.MaxChambers, _skills.HoldTimeFactor));
        }

        [Test]
        public void Unlocking_CostsPoints_AndAppliesTheEffect()
        {
            GivePoints(1);
            Assert.AreEqual(SkillStatus.Available, _skills.StatusOf(_double));
            Assert.IsTrue(_skills.TryUnlock(_double));
            Assert.AreEqual(0, _progression.SkillPoints);
            Assert.AreEqual(2, _skills.MaxChambers);
            Assert.AreEqual(1f, _skills.HoldTimeFactor);
            CollectionAssert.AreEqual(new[] { "double" }, _unlocked);

            GivePoints(1);
            Assert.IsFalse(_skills.TryUnlock(_double), "already unlocked");
            Assert.AreEqual(1, _progression.SkillPoints);
            Assert.IsTrue(_skills.TryUnlock(_quick));
            Assert.AreEqual(0.5f, _skills.HoldTimeFactor);
        }

        [Test]
        public void Child_NeedsItsParent_HoweverManyPointsThereAre()
        {
            GivePoints(5);
            Assert.IsFalse(_skills.TryUnlock(_triple));
            Assert.AreEqual(5, _progression.SkillPoints);
            Assert.IsTrue(_skills.TryUnlock(_double));
            Assert.IsTrue(_skills.TryUnlock(_triple));
            Assert.AreEqual((2, 3), (_progression.SkillPoints, _skills.MaxChambers));
        }

        [Test]
        public void WithoutEnoughPoints_NothingChanges()
        {
            GivePoints(2);
            _skills.TryUnlock(_double);
            Assert.IsFalse(_skills.TryUnlock(_triple), "costs 2, has 1");
            Assert.AreEqual((1, 2), (_progression.SkillPoints, _skills.MaxChambers));
        }

        [Test]
        public void ComingSoon_CannotBeUnlocked()
        {
            GivePoints(5);
            Assert.IsFalse(_skills.TryUnlock(_soon));
            Assert.AreEqual(5, _progression.SkillPoints);
        }

        [Test]
        public void SavedSkills_ComeBack_AndUnknownOnesAreHarmless()
        {
            _skills = new SkillTreeService(_assets.Tree(_root, _double, _triple), new List<string> { "double", "removed" }, _progression);
            Assert.AreEqual(2, _skills.MaxChambers);
            Assert.AreEqual(SkillStatus.Unlocked, _skills.StatusOf(_double));
        }

        [Test]
        public void EveryChange_TellsTheStatusOfEachNode()
        {
            var statuses = new Dictionary<SkillNodeSO, SkillStatus>();
            void OnChanged(SkillStatusChanged change) => statuses[change.Node] = change.Status;
            EventBus.Subscribe<SkillStatusChanged>(OnChanged);
            try
            {
                GivePoints(1);
                Assert.AreEqual(SkillStatus.Available, statuses[_double], "a new point makes it affordable");
                _skills.TryUnlock(_double);
                Assert.AreEqual(SkillStatus.Unlocked, statuses[_double]);
                Assert.AreEqual(SkillStatus.TooExpensive, statuses[_triple]);
                Assert.AreEqual(5, statuses.Count);
            }
            finally
            {
                EventBus.Unsubscribe<SkillStatusChanged>(OnChanged);
            }
        }

        [Test]
        public void ProjectTree_HasThreeBranches_UniqueIds_AndTheAgreedPrices()
        {
            var tree = AssetDatabase.LoadAssetAtPath<SkillTreeSO>("Assets/_PyroCrafter/Data/Config/SkillTree.asset");
            CollectionAssert.AllItemsAreUnique(tree.Nodes.Select(node => node.Id));
            Assert.AreEqual(3, tree.Nodes.Select(node => node.Branch).Distinct().Count());
            foreach (var node in tree.Nodes.Where(node => node.Parent != null))
            {
                CollectionAssert.Contains(tree.Nodes, node.Parent);
                Assert.AreEqual(node.Branch, node.Parent.Branch);
            }

            int Cost(string id) => tree.Nodes.Single(node => node.Id == id).Cost;
            Assert.AreEqual((1, 2, 1), (Cost("penny_cracker_2"), Cost("penny_cracker_3"), Cost("quick_hands")));
            Assert.AreEqual(4, tree.Nodes.Count(node => !node.IsComingSoon));
        }

        private void GivePoints(int count)
        {
            for (var i = 0; i < count; i++) _progression.AddXp(_progression.XpForNextLevel - _progression.Xp);
        }

        private SkillNodeSO Node(string id, int cost, SkillNodeSO parent, params (string, object)[] more) =>
            _assets.Asset<SkillNodeSO>(more.Concat(new (string, object)[] { ("id", id), ("cost", cost), ("parent", parent) }).ToArray());
    }
}
