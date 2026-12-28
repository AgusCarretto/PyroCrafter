using NUnit.Framework;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Tests
{
    public sealed class ProductRegistryTests
    {
        private ShellSO _shell;
        private FuseSO _fuse;
        private ChemicalSO _black, _red;
        private ProductRegistry _registry;

        [SetUp]
        public void SetUp()
        {
            _shell = Create<ShellSO>("shell", "maxDoses", 3);
            _fuse = Create<FuseSO>("fuse");
            _black = Create<ChemicalSO>("black");
            _red = Create<ChemicalSO>("red");
            _registry = new ProductRegistry();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in new Object[] { _shell, _fuse, _black, _red }) Object.DestroyImmediate(asset);
        }

        [Test]
        public void Recipes_StartUntested() => Assert.AreEqual(ProductStatus.Untested, _registry.StatusOf(Black(1)));

        [Test]
        public void GoodTest_ApprovesTheRecipe_AndRewardsOnlyOnce()
        {
            Assert.IsTrue(_registry.RecordTest(Black(2)));
            Assert.AreEqual(ProductStatus.ApprovedForSale, _registry.StatusOf(Black(2)));
            Assert.IsFalse(_registry.RecordTest(Black(2)), "already approved");
            Assert.AreEqual(ProductStatus.ApprovedForSale, _registry.StatusOf(Black(2)));
        }

        [Test]
        public void Approval_IsPerMeasures()
        {
            _registry.RecordTest(Black(1));
            Assert.AreEqual(ProductStatus.Untested, _registry.StatusOf(Black(2)));
            Assert.IsTrue(_registry.RecordTest(Black(2)), "a different mix earns its own reward");
        }

        [Test]
        public void Approval_IgnoresLoadingOrder()
        {
            _registry.RecordTest(Recipe(new ChemicalDose(_black, 1), new ChemicalDose(_red, 1)));
            Assert.AreEqual(ProductStatus.ApprovedForSale,
                _registry.StatusOf(Recipe(new ChemicalDose(_red, 1), new ChemicalDose(_black, 1))));
        }

        [TestCase(0, MixValidity.Empty)]
        [TestCase(4, MixValidity.Overloaded)]
        [TestCase(5, MixValidity.Overloaded)]
        public void FailedTest_NeverApproves(int doses, MixValidity validity)
        {
            var recipe = Black(doses);
            Assert.AreEqual(validity, recipe.Validity);
            Assert.IsFalse(_registry.RecordTest(recipe));
            Assert.AreEqual(ProductStatus.Untested, _registry.StatusOf(recipe));
        }

        [Test]
        public void Approvals_SurviveSerialization()
        {
            _registry.RecordTest(Black(3));
            var restored = JsonUtility.FromJson<ProductRegistry>(JsonUtility.ToJson(_registry));
            Assert.AreEqual(ProductStatus.ApprovedForSale, restored.StatusOf(Black(3)));
            Assert.AreEqual(ProductStatus.Untested, restored.StatusOf(Black(1)));
        }

        [Test]
        public void Approval_IsPerChamberSequence()
        {
            FireworkRecipe Double(int first, int second) =>
                new(_shell, new[] { new[] { new ChemicalDose(_black, first) }, new[] { new ChemicalDose(_black, second) } }, _fuse);

            Assert.IsTrue(_registry.RecordTest(Double(1, 2)));
            Assert.AreEqual(ProductStatus.ApprovedForSale, _registry.StatusOf(Double(1, 2)));
            Assert.AreEqual(ProductStatus.Untested, _registry.StatusOf(Double(2, 1)));
            Assert.AreEqual(ProductStatus.Untested, _registry.StatusOf(Black(3)));
            Assert.IsFalse(_registry.RecordTest(Double(1, 4)), "one bad chamber is enough");
        }

        private FireworkRecipe Black(int doses) =>
            doses == 0 ? Recipe() : Recipe(new ChemicalDose(_black, doses));

        private FireworkRecipe Recipe(params ChemicalDose[] doses) => new(_shell, doses, _fuse);

        private static T Create<T>(string id, string field = null, int value = 0) where T : CraftComponentSO
        {
            var asset = ScriptableObject.CreateInstance<T>();
            var so = new SerializedObject(asset);
            so.FindProperty("id").stringValue = id;
            if (field != null) so.FindProperty(field).intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            return asset;
        }
    }
}
