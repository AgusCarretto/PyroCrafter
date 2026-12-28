using System.Linq;
using NUnit.Framework;
using PyroCrafter.Data;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Tests
{
    public sealed class FireworkRecipeTests
    {
        private const int MaxDoses = 3;

        private ShellSO _shell;
        private FuseSO _fuse;
        private ChemicalSO _black, _red;

        [SetUp]
        public void SetUp()
        {
            _shell = Create<ShellSO>("shell");
            var so = new SerializedObject(_shell);
            so.FindProperty("maxDoses").intValue = MaxDoses;
            so.ApplyModifiedPropertiesWithoutUndo();
            _fuse = Create<FuseSO>("fuse");
            _black = Create<ChemicalSO>("black");
            _red = Create<ChemicalSO>("red");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in new Object[] { _shell, _fuse, _black, _red }) Object.DestroyImmediate(asset);
        }

        [TestCase(0, MixValidity.Empty)]
        [TestCase(1, MixValidity.Valid)]
        [TestCase(MaxDoses, MixValidity.Valid)]
        [TestCase(MaxDoses + 1, MixValidity.Overloaded)]
        [TestCase(MaxDoses + 2, MixValidity.Overloaded)]
        public void Validity_DependsOnTotalDoses(int doses, MixValidity expected)
        {
            var recipe = Recipe(Enumerable.Repeat(new ChemicalDose(_black, 1), doses).ToArray());
            Assert.AreEqual(doses, recipe.TotalDoses);
            Assert.AreEqual(expected, recipe.Validity);
        }

        [Test]
        public void Validity_CountsEveryChemical() =>
            Assert.AreEqual(MixValidity.Overloaded, Recipe(new ChemicalDose(_black, 2), new ChemicalDose(_red, 2)).Validity);

        [Test]
        public void MaxPhysicalDoses_LeavesRoomToOverload() => Assert.AreEqual(MaxDoses + 2, _shell.MaxPhysicalDoses);

        [Test]
        public void Signature_IgnoresLoadingOrder()
        {
            var a = Recipe(new ChemicalDose(_black, 1), new ChemicalDose(_red, 1), new ChemicalDose(_black, 1));
            var b = Recipe(new ChemicalDose(_red, 1), new ChemicalDose(_black, 2));
            Assert.AreEqual(a.RecipeSignature, b.RecipeSignature);
            Assert.AreEqual("shell|black:2+red:1|fuse", a.RecipeSignature);
        }

        [Test]
        public void Signature_ChangesWithMeasures() =>
            Assert.AreNotEqual(Recipe(new ChemicalDose(_black, 1)).RecipeSignature,
                Recipe(new ChemicalDose(_black, 2)).RecipeSignature);

        [Test]
        public void Doses_KeepLoadingOrder_WithOneEntryPerChemical()
        {
            var recipe = Recipe(new ChemicalDose(_red, 1), new ChemicalDose(_black, 1), new ChemicalDose(_red, 1));
            CollectionAssert.AreEqual(new[] { _red, _black }, recipe.Doses.Select(dose => dose.Chemical));
            CollectionAssert.AreEqual(new[] { 2, 1 }, recipe.Doses.Select(dose => dose.Count));
        }

        [Test]
        public void ProjectComponents_HaveUniqueIds()
        {
            var ids = Load<CraftComponentSO>().Select(component => component.Id).ToArray();
            Assert.IsNotEmpty(ids);
            CollectionAssert.AllItemsAreUnique(ids);
            Assert.IsFalse(ids.Any(string.IsNullOrWhiteSpace), "every component needs an id");
        }

        [Test]
        public void ProjectGuides_AreValidRecipes()
        {
            var guides = Load<RecipeGuideSO>();
            Assert.IsNotEmpty(guides);
            foreach (var guide in guides) Assert.AreEqual(MixValidity.Valid, guide.CreateRecipe().Validity, guide.name);
        }

        private FireworkRecipe Recipe(params ChemicalDose[] doses) => new(_shell, doses, _fuse);

        private static T Create<T>(string id) where T : CraftComponentSO
        {
            var asset = ScriptableObject.CreateInstance<T>();
            var so = new SerializedObject(asset);
            so.FindProperty("id").stringValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            return asset;
        }

        private static T[] Load<T>() where T : Object =>
            AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { "Assets/_PyroCrafter" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
    }
}
