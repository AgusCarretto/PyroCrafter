using System.Linq;
using NUnit.Framework;
using PyroCrafter.Data;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Tests
{
    /// <summary>The second product line: a capsule with powder and pigments. What it is called, how it looks and what it is worth.</summary>
    public sealed class CapsuleTests
    {
        private const int MaxDoses = 5;

        private readonly TestAssets _assets = new();
        private ShellSO _capsule, _tube;
        private ChemicalSO _powder, _red, _green, _blue;
        private FuseSO _fuse;
        private GameTextSO _texts;

        [SetUp]
        public void SetUp()
        {
            var separator = _assets.Asset<SeparatorSO>(("id", "disc"), ("displayName", "separador"), ("value", 2));
            _capsule = _assets.Asset<ShellSO>(("id", "capsule"), ("productName", "bomba"), ("isFeminine", true), ("kind", (int)ShellKind.Capsule),
                ("value", 18), ("maxDoses", MaxDoses), ("separator", separator), ("xpMultiplier", 2.5f));
            _tube = _assets.Asset<ShellSO>(("id", "tube"), ("productName", "fosforito"), ("value", 3), ("maxDoses", 3), ("separator", separator));
            _powder = _assets.Asset<ChemicalSO>(("id", "powder"), ("displayName", "pólvora negra"), ("value", 2));
            _red = Pigment("red", "R", new Color(4f, 0f, 0f));
            _green = Pigment("green", "V", new Color(0f, 4f, 0f));
            _blue = Pigment("blue", "A", new Color(0f, 0f, 4f));
            _fuse = _assets.Asset<FuseSO>(("id", "fuse"));
            _texts = _assets.Asset<GameTextSO>();
        }

        [TearDown]
        public void TearDown() => _assets.DestroyAll();

        [Test]
        public void Signature_TellsTheCasing_TheColors_AndTheOrderOfTheStages()
        {
            var redThenBlue = Mix(_capsule, new[] { Dose(_powder, 2), Dose(_red, 1) }, new[] { Dose(_blue, 1), Dose(_powder, 1) });
            Assert.AreEqual("capsule|powder:2+red:1/blue:1+powder:1|fuse", redThenBlue.RecipeSignature);

            var others = new[]
            {
                Mix(_capsule, new[] { Dose(_blue, 1), Dose(_powder, 1) }, new[] { Dose(_powder, 2), Dose(_red, 1) }),
                Mix(_capsule, new[] { Dose(_powder, 2), Dose(_green, 1) }, new[] { Dose(_blue, 1), Dose(_powder, 1) }),
                Mix(_capsule, new[] { Dose(_powder, 2), Dose(_red, 2) }, new[] { Dose(_blue, 1), Dose(_powder, 1) }),
                Mix(_tube, new[] { Dose(_powder, 2), Dose(_red, 1) }, new[] { Dose(_blue, 1), Dose(_powder, 1) })
            };
            CollectionAssert.AllItemsAreUnique(others.Append(redThenBlue).Select(recipe => recipe.RecipeSignature));
            Assert.AreEqual(redThenBlue.RecipeSignature,
                Mix(_capsule, new[] { Dose(_red, 1), Dose(_powder, 1), Dose(_powder, 1) }, new[] { Dose(_powder, 1), Dose(_blue, 1) }).RecipeSignature,
                "the loading order inside a stage does not matter");
        }

        [Test]
        public void Pigment_TakesUpRoom_ButDoesNotExplodeOnItsOwn()
        {
            Assert.AreEqual(MixValidity.Empty, Mix(_capsule, new[] { Dose(_red, 2) }).Validity, "no powder");
            Assert.AreEqual(MixValidity.Valid, Mix(_capsule, new[] { Dose(_powder, 1) }).Validity, "colour is optional");
            Assert.AreEqual(MixValidity.Valid, Mix(_capsule, new[] { Dose(_powder, 1), Dose(_red, 4) }).Validity);
            Assert.AreEqual(MixValidity.Overloaded, Mix(_capsule, new[] { Dose(_powder, 1), Dose(_red, 5) }).Validity);
            Assert.AreEqual(1, Mix(_capsule, new[] { Dose(_powder, 1) }, new[] { Dose(_blue, 1) }).FailedChamber);
        }

        [Test]
        public void Light_MixesThePigments_InProportion_AndKeepsItsStrength()
        {
            AssertColor(new Color(4f, 0f, 0f), _powder, _red);
            AssertColor(new Color(4f, 0f, 4f), _powder, _red, _blue);
            AssertColor(new Color(4f, 2f, 0f), _powder, _red, _red, _green);
            AssertColor(new Color(4f, 4f, 4f), _powder, _red, _green, _blue);
        }

        [Test]
        public void Light_WithoutPigments_IsTheOneOfThePowder()
        {
            TestAssets.Write(_powder, ("symbol", string.Empty));
            var so = new SerializedObject(_powder);
            so.FindProperty("sparkColor").colorValue = new Color(4f, 2.2f, 0.6f);
            so.ApplyModifiedPropertiesWithoutUndo();
            AssertColor(new Color(4f, 2.2f, 0.6f), _powder, _powder);
            Assert.IsFalse(Mix(_capsule, new[] { Dose(_powder, 2) }).Chambers[0].HasPigment);
            Assert.IsTrue(Mix(_capsule, new[] { Dose(_powder, 2), Dose(_red, 1) }).Chambers[0].HasPigment);
        }

        [Test]
        public void Price_AddsCapsuleSeparatorsPowderAndPigments() => Assert.AreEqual(18 + 2 + 3 * 2 + 2 * 4,
            Mix(_capsule, new[] { Dose(_powder, 2), Dose(_red, 1) }, new[] { Dose(_powder, 1), Dose(_blue, 1) }).SalePrice);

        [Test]
        public void Xp_IsTheOneOfItsSize_TimesWhatTheCasingIsWorth()
        {
            var config = _assets.Asset<ProgressionConfigSO>();
            Assert.AreEqual((10, 25), (config.BaseXp(Mix(_tube, new[] { Dose(_powder, 1) })), config.BaseXp(Mix(_capsule, new[] { Dose(_powder, 1) }))));
            var fullest = Mix(_capsule, new[] { Dose(_powder, 1), Dose(_red, 4) });
            Assert.AreEqual(45, config.BaseXp(fullest));
            Assert.AreEqual(225, config.DetonationXp(fullest, isFirstApproval: true));
        }

        [Test]
        public void Names_AgreeWithTheProduct()
        {
            var twice = Mix(_capsule, new[] { Dose(_powder, 1) }, new[] { Dose(_powder, 1) });
            Assert.AreEqual("bomba doble (aprobada)", _texts.FormatApproved(twice));
            Assert.AreEqual("fosforito (aprobado)", _texts.FormatApproved(Mix(_tube, new[] { Dose(_powder, 1) })));
            Assert.AreEqual("Bomba clásica", _texts.FormatGuideName(Mix(_capsule, new[] { Dose(_powder, 1) })));
        }

        [Test]
        public void ApprovedList_NamesTheCasing_AndEachColorByItsLetter()
        {
            var recipe = Mix(_capsule, new[] { Dose(_blue, 1), Dose(_powder, 2), Dose(_red, 1) }, new[] { Dose(_powder, 1) });
            StringAssert.StartsWith("Bomba doble (2 cámaras)", _texts.FormatApprovedGroup(recipe));
            // The colours are only a help: without them it reads the same.
            var plain = System.Text.RegularExpressions.Regex.Replace(GameTextSO.FormatApprovedMix(recipe), "<.*?>", string.Empty);
            Assert.AreEqual("2 A1 R1 + 1", plain);
        }

        [Test]
        public void EveryTierOfTheProject_IsWorthMoreThanTheFosforito_AndLeavesAProfit()
        {
            var config = AssetDatabase.LoadAssetAtPath<ProgressionConfigSO>("Assets/_PyroCrafter/Data/Config/ProgressionConfig.asset");
            var shop = AssetDatabase.LoadAssetAtPath<ShopConfigSO>("Assets/_PyroCrafter/Data/Config/ShopConfig.asset");
            var catalog = AssetDatabase.LoadAssetAtPath<ComponentCatalogSO>("Assets/_PyroCrafter/Data/Config/ComponentCatalog.asset");
            for (var stages = 1; stages <= 3; stages++)
            {
                var best = Read("penny_cracker", "black_powder:3", stages);
                var plainest = Read("plastic_capsule", "black_powder:1", stages);
                var fullest = Read("plastic_capsule", "black_powder:1+pigment_red:4", stages);
                Assert.AreEqual(MixValidity.Valid, fullest.Validity);
                Assert.Greater(plainest.SalePrice, best.SalePrice, $"{stages} stages");
                Assert.Greater(config.BaseXp(plainest), config.BaseXp(best), $"{stages} stages");
                foreach (var recipe in new[] { plainest, fullest }) Assert.Greater(recipe.SalePrice, 2f * Cost(recipe), recipe.RecipeSignature);
            }

            FireworkRecipe Read(string shell, string load, int stages) =>
                catalog.ReadRecipe($"{shell}|{string.Join("/", Enumerable.Repeat(load, stages))}|green_fuse");

            float Cost(FireworkRecipe recipe) => Unit(recipe.Shell) + Unit(recipe.Fuse) + (recipe.Chambers.Count - 1) * Unit(recipe.Shell.Separator)
                                                 + recipe.Chambers.Sum(chamber => chamber.Doses.Sum(dose => dose.Count * Unit(dose.Chemical)));

            float Unit(CraftComponentSO component)
            {
                var pack = shop.Packs.Single(candidate => candidate.Contents.Component == component);
                return pack.Price / (float)pack.Contents.Units;
            }
        }

        private void AssertColor(Color expected, params ChemicalSO[] doses)
        {
            var color = Mix(_capsule, doses.Select(chemical => Dose(chemical, 1)).ToArray()).Chambers[0].LightColor;
            for (var i = 0; i < 3; i++) Assert.AreEqual(expected[i], color[i], 1e-3f, $"{color}");
        }

        private ChemicalSO Pigment(string id, string symbol, Color color)
        {
            var pigment = _assets.Asset<ChemicalSO>(("id", id), ("symbol", symbol), ("isPigment", true), ("value", 4));
            var so = new SerializedObject(pigment);
            so.FindProperty("sparkColor").colorValue = color;
            so.ApplyModifiedPropertiesWithoutUndo();
            return pigment;
        }

        private FireworkRecipe Mix(ShellSO shell, params ChemicalDose[][] chambers) => new(shell, chambers, _fuse);

        private static ChemicalDose Dose(ChemicalSO chemical, int count) => new(chemical, count);
    }
}
