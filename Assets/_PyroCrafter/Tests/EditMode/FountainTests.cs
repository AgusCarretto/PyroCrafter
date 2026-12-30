using System.Linq;
using NUnit.Framework;
using PyroCrafter.Data;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Tests
{
    /// <summary>The fourth product line: what goes into a volcano, what it is called and worth, and how it may be handled.</summary>
    public sealed class FountainTests
    {
        private const string Config = "Assets/_PyroCrafter/Data/Config";
        private const string Simple = "fountain_cone|black_powder:2|green_fuse";
        private const string Color = "fountain_cone|black_powder:2+pigment_blue:1+pigment_red:1|green_fuse";

        private ComponentCatalogSO _catalog;
        private GameTextSO _texts;
        private ShellSO _cone;

        [SetUp]
        public void SetUp()
        {
            _catalog = Load<ComponentCatalogSO>("ComponentCatalog");
            _texts = Load<GameTextSO>("GameText");
            _cone = (ShellSO)_catalog.Find("fountain_cone");
        }

        [TestCase(Simple, true)]
        [TestCase(Color, true)]
        [TestCase("fountain_cone||green_fuse", true)]
        [TestCase("fountain_cone|black_powder:2|green_fuse|guide_stick", false)]
        public void Catalog_ReadsThemBack(string signature, bool isKnown) =>
            Assert.AreEqual(isKnown ? signature : null, _catalog.ReadRecipe(signature)?.RecipeSignature);

        [Test]
        public void Cone_TakesPowderAndColors_AndNothingOfTheOtherLines()
        {
            foreach (var id in new[] { "black_powder", "pigment_red", "pigment_green", "pigment_blue", "green_fuse" })
                Assert.IsTrue(_cone.Takes(_catalog.Find(id)), id);
            foreach (var id in new[] { "guide_stick", "whistle_mix" }) Assert.IsFalse(_cone.Takes(_catalog.Find(id)), id);
            Assert.AreEqual((true, false, true, false), (_cone.Pours, _cone.Flies, _cone.NeedsToStand, _cone.IsThrowable));
        }

        [Test]
        public void ItHasTwoVersions_AndTheColorDecidesWhich()
        {
            Assert.AreEqual("volcán (sin probar)", _texts.FormatUntested(Read(Simple)));
            Assert.AreEqual("volcán de color (aprobado)", _texts.FormatApproved(Read(Color)));
        }

        [TestCase("", MixValidity.Empty)]
        [TestCase("pigment_red:3", MixValidity.Empty)]
        [TestCase("black_powder:1", MixValidity.Valid)]
        [TestCase("black_powder:1+pigment_red:4", MixValidity.Valid)]
        [TestCase("black_powder:2+pigment_red:4", MixValidity.Overloaded)]
        public void ItFailsLikeTheOthers(string load, MixValidity expected) => Assert.AreEqual(expected, Fountain(load).Validity);

        [Test]
        public void WithTheSameLoad_ItIsWorthMoreThanABomb_AndLessThanARocket()
        {
            var config = Load<ProgressionConfigSO>("ProgressionConfig");
            var shop = Load<ShopConfigSO>("ShopConfig");
            foreach (var load in new[] { "black_powder:1", "black_powder:1+pigment_red:4" })
            {
                var recipe = Fountain(load);
                var bomb = Read($"plastic_capsule|{load}|green_fuse");
                var rocket = Read($"rocket_tube|{load}|green_fuse|guide_stick");
                Assert.Greater(recipe.SalePrice, bomb.SalePrice, recipe.RecipeSignature);
                Assert.Less(recipe.SalePrice, rocket.SalePrice, recipe.RecipeSignature);
                Assert.Greater(config.BaseXp(recipe), config.BaseXp(bomb), recipe.RecipeSignature);
                Assert.Less(config.BaseXp(recipe), config.BaseXp(rocket), recipe.RecipeSignature);
                Assert.AreEqual(5 * config.BaseXp(recipe), config.DetonationXp(recipe, isFirstApproval: true));
                Assert.AreEqual(recipe.SalePrice / 2m, config.DetonationCash(recipe));
                Assert.AreEqual(config.BaseXp(recipe) * 0.25f, config.SaleXp(recipe), 0.51f);
                var cost = Unit(recipe.Shell) + Unit(recipe.Fuse) + recipe.Chambers[0].Doses.Sum(dose => dose.Count * Unit(dose.Chemical));
                Assert.Greater(recipe.SalePrice, 2f * cost, recipe.RecipeSignature);
            }

            float Unit(CraftComponentSO component)
            {
                var pack = shop.Packs.Single(candidate => candidate.Contents.Component == component);
                return pack.Price / (float)pack.Contents.Units;
            }
        }

        [Test]
        public void OneSkill_UnlocksIt_AfterTheBombs()
        {
            var node = Load<SkillTreeSO>("SkillTree").Nodes.Single(skill => skill.Id == "fountains");
            Assert.AreEqual(_cone.RequiredSkill, node);
            Assert.AreEqual("bombs", node.Parent.Id);
        }

        [Test]
        public void ChainDelay_GrowsWithTheDistance()
        {
            var config = Load<ChainReactionConfigSO>("ChainReactionConfig");
            Assert.AreEqual(1.8f, config.ChainIgnitionRadius, 1e-4f);
            Assert.AreEqual(0.15f, config.DelayAt(0f), 1e-4f);
            Assert.AreEqual(0.25f, config.DelayAt(0.9f), 1e-4f);
            Assert.AreEqual(0.35f, config.DelayAt(1.8f), 1e-4f);
            Assert.AreEqual(0.35f, config.DelayAt(5f), 1e-4f, "never later than the last one");
        }

        private FireworkRecipe Fountain(string load) => Read($"fountain_cone|{load}|green_fuse");

        private FireworkRecipe Read(string signature) => _catalog.ReadRecipe(signature);

        private static T Load<T>(string name) where T : ScriptableObject => AssetDatabase.LoadAssetAtPath<T>($"{Config}/{name}.asset");
    }
}
