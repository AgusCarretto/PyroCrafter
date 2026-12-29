using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.NPC;

namespace PyroCrafter.Tests
{
    /// <summary>What the maker makes, what it costs, and what stops them.</summary>
    public sealed class MakerTests
    {
        private const float Seconds = 30f;

        private readonly TestAssets _assets = new();
        private readonly List<FireworkRecipe> _finished = new();
        private ShellSO _tube, _capsule;
        private SeparatorSO _separator;
        private ChemicalSO _powder;
        private FuseSO _fuse;
        private ProductRegistry _products;
        private SupplyStock _stock;
        private MakerWork _maker;
        private int _freeSpots;

        [SetUp]
        public void SetUp()
        {
            _finished.Clear();
            _freeSpots = 6;
            _separator = _assets.Asset<SeparatorSO>(("id", "separator"), ("value", 1));
            _tube = _assets.Asset<ShellSO>(("id", "tube"), ("value", 3), ("maxDoses", 3), ("stageValue", 2), ("separator", _separator));
            _capsule = _assets.Asset<ShellSO>(("id", "capsule"), ("value", 18), ("maxDoses", 5), ("kind", (int)ShellKind.Capsule), ("separator", _separator));
            _powder = _assets.Asset<ChemicalSO>(("id", "powder"), ("value", 2), ("stockCapacity", 20));
            _fuse = _assets.Asset<FuseSO>(("id", "fuse"));
            _products = new ProductRegistry();
            _stock = new SupplyStock();
            _maker = new MakerWork(_tube, _products, _stock, () => _freeSpots > 0, Seconds);
            _maker.Finished += recipe =>
            {
                _finished.Add(recipe);
                _freeSpots--;
            };
        }

        [TearDown]
        public void TearDown() => _assets.DestroyAll();

        [Test]
        public void OnlyApprovedRecipes_OfTheirOwnBench_AreTaken()
        {
            _maker.Learn(Recipe(_tube, 2));
            Assert.AreEqual((MakerState.NoRecipe, (FireworkRecipe)null), (_maker.State, _maker.Recipe), "never tested");
            var empty = Recipe(_tube, 0);
            _products.RecordTest(empty);
            _maker.Learn(empty);
            Learn(Recipe(_capsule, 2));
            Assert.AreEqual(MakerState.NoRecipe, _maker.State, "neither one that fails nor one from another bench");
            _maker.Tick(Seconds * 3f);
            Assert.IsEmpty(_finished);
            Assert.AreEqual(20, _stock.UnitsOf(_powder));

            var good = Learn(Recipe(_tube, 2));
            Assert.AreEqual((MakerState.Making, good), (_maker.State, _maker.Recipe));
            _maker.Learn(good);
            Assert.AreEqual(1, _maker.RecipeCount, "known already");
        }

        [Test]
        public void OneUnit_TakesItsTime_AndSpendsRealMaterials_SeparatorsToo()
        {
            var recipe = Learn(Recipe(_tube, 2, 3, 1));
            _maker.Tick(Seconds * 0.9f);
            Assert.AreEqual(0.9f, _maker.Progress, 0.001f);
            Assert.IsEmpty(_finished);
            _maker.Tick(Seconds * 0.2f);

            Assert.AreEqual(recipe, _finished.Single());
            Assert.AreEqual((9, 14, 8, 9), (Units(_tube), Units(_powder), Units(_separator), Units(_fuse)));
            Assert.Less(_maker.Progress, 0.11f, "on to the next one");
            _maker.Tick(Seconds * 2.5f);
            Assert.LessOrEqual(_finished.Count, 2, "however long a frame takes, at most one unit comes out of it");
        }

        [Test]
        public void WithoutAMaterial_TheyStop_SpendNothing_AndGoOnWhenItArrives()
        {
            var recipe = Learn(Recipe(_tube, 3, 3));
            for (var i = 0; i < 10; i++) _stock.TryTake(_separator);
            Assert.AreEqual(MakerState.NoStock, _maker.State);
            Assert.AreEqual(_separator, _maker.Missing);
            _maker.Tick(Seconds * 5f);
            Assert.IsEmpty(_finished);
            Assert.AreEqual((10, 20, 10), (Units(_tube), Units(_powder), Units(_fuse)), "all or nothing");

            _stock.Add(_separator, 1);
            Assert.AreEqual(MakerState.Making, _maker.State);
            _maker.Tick(Seconds);
            Assert.AreEqual(recipe, _finished.Single());
            Assert.AreEqual((9, 14, 0, 9), (Units(_tube), Units(_powder), Units(_separator), Units(_fuse)));
            Assert.AreEqual(MakerState.NoStock, _maker.State);
        }

        [Test]
        public void ThePlayerTakingTheLastPiece_LeavesThemWaiting_WithoutSpendingTwice()
        {
            Learn(Recipe(_tube, 1));
            for (var i = 0; i < 9; i++) _stock.TryTake(_tube);
            _maker.Tick(Seconds * 0.8f);
            // The player uses the last cardboard while they are at it.
            Assert.IsTrue(_stock.TryTake(_tube));
            _maker.Tick(Seconds);
            Assert.IsEmpty(_finished);
            Assert.AreEqual((0, 20, 10), (Units(_tube), Units(_powder), Units(_fuse)));
            Assert.AreEqual(0.8f, _maker.Progress, 0.001f, "nothing is lost meanwhile");
        }

        [Test]
        public void WithTheTrayFull_TheyWait()
        {
            Learn(Recipe(_tube, 1));
            _freeSpots = 1;
            _maker.Tick(Seconds);
            Assert.AreEqual(MakerState.TrayFull, _maker.State);
            _maker.Tick(Seconds * 3f);
            Assert.AreEqual((1, 9), (_finished.Count, Units(_tube)));

            _freeSpots = 1;
            Assert.AreEqual(MakerState.Making, _maker.State);
            _maker.Tick(Seconds);
            Assert.AreEqual((2, 8), (_finished.Count, Units(_tube)));
        }

        [Test]
        public void TheMostValuableOne_IsMade_UntilThePlayerChooses()
        {
            var cheap = Learn(Recipe(_tube, 1));
            var best = Learn(Recipe(_tube, 3, 3));
            var middle = Learn(Recipe(_tube, 3));
            Assert.AreEqual(best, _maker.Recipe);

            _maker.Tick(Seconds * 0.5f);
            _maker.ChooseNext();
            Assert.AreEqual(middle, _maker.Recipe);
            Assert.AreEqual(0f, _maker.Progress, "another one starts from the beginning");
            var better = Learn(Recipe(_tube, 3, 3, 3));
            Assert.AreEqual(middle, _maker.Recipe, "what the player chose stays");
            _maker.ChooseNext();
            Assert.AreEqual(cheap, _maker.Recipe);
            _maker.ChooseNext();
            Assert.AreEqual(better, _maker.Recipe, "and around again");
        }

        [Test]
        public void Paused_NothingIsMade_AndTheWorkIsKept()
        {
            Learn(Recipe(_tube, 1));
            _maker.Tick(Seconds * 0.5f);
            _maker.TogglePause();
            Assert.AreEqual(MakerState.Paused, _maker.State);
            _maker.Tick(Seconds * 5f);
            Assert.IsEmpty(_finished);
            _maker.TogglePause();
            _maker.Tick(Seconds * 0.5f);
            Assert.AreEqual(1, _finished.Count);
        }

        [Test]
        public void Restored_TheyGoOnWithTheSameRecipe_WhereTheyWere()
        {
            var chosen = Learn(Recipe(_tube, 1));
            Learn(Recipe(_tube, 3));
            _maker.Restore(chosen.RecipeSignature, true, 0.75f);
            Assert.AreEqual((chosen, MakerState.Paused, 0.75f, chosen.RecipeSignature), (_maker.Recipe, _maker.State, _maker.Progress, _maker.ChosenSignature));

            // As if that recipe were not in the game any more, and the file had been tampered with.
            _maker.Restore("gone", false, 40f);
            Assert.AreEqual(3, _maker.Recipe.TotalDoses);
            Assert.AreEqual((string.Empty, 1f), (_maker.ChosenSignature, _maker.Progress));
        }

        [Test]
        public void Changes_AreAnnouncedOnce_AndOnlyWhenThereAreAny()
        {
            var changes = 0;
            _maker.Changed += () => changes++;
            Learn(Recipe(_tube, 1));
            Assert.AreEqual(1, changes);
            for (var i = 0; i < 10; i++) _maker.Tick(Seconds * 0.05f);
            Assert.AreEqual(1, changes, "progress alone is not a change");
            for (var i = 0; i < 10; i++) _stock.TryTake(_fuse);
            _maker.Tick(0.1f);
            _maker.Tick(0.1f);
            Assert.AreEqual(2, changes);
        }

        [Test]
        public void Materials_AreEverythingARecipeTakes_EachOneOnce()
        {
            var stick = _assets.Asset<GuideStickSO>(("id", "stick"));
            var rocket = _assets.Asset<ShellSO>(("id", "rocket"), ("maxDoses", 5), ("stick", stick), ("separator", _separator));
            CollectionAssert.AreEquivalent(new[] { ("rocket", 1), ("powder", 5), ("separator", 1), ("stick", 1), ("fuse", 1) },
                Recipe(rocket, 2, 3).Materials.Select(material => (material.Component.Id, material.Units)));
            CollectionAssert.AreEquivalent(new[] { ("tube", 1), ("powder", 3), ("fuse", 1) },
                Recipe(_tube, 3).Materials.Select(material => (material.Component.Id, material.Units)));
        }

        private FireworkRecipe Learn(FireworkRecipe recipe)
        {
            _products.RecordTest(recipe);
            _maker.Learn(recipe);
            return recipe;
        }

        private FireworkRecipe Recipe(ShellSO shell, params int[] doses) => new(shell,
            doses.Select(count => count == 0 ? new ChemicalDose[0] : new[] { new ChemicalDose(_powder, count) }), _fuse);

        private int Units(CraftComponentSO component) => _stock.UnitsOf(component);
    }
}
