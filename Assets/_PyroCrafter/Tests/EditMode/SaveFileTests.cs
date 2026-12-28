using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Save;
using PyroCrafter.Workshop;
using PyroCrafter.World;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Tests
{
    public sealed class SaveFileTests
    {
        private string _folder;
        private SaveFile _file;
        private ComponentCatalogSO _catalog;
        private ChemicalSO _powder;

        private string FilePath => Path.Combine(_folder, SaveFile.FileName);

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Application.temporaryCachePath, "SaveFileTests");
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
            _file = new SaveFile(_folder);
            _catalog = AssetDatabase.LoadAssetAtPath<ComponentCatalogSO>("Assets/_PyroCrafter/Data/Config/ComponentCatalog.asset");
            _powder = (ChemicalSO)_catalog.Find("black_powder");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        public void Everything_SurvivesARoundTrip()
        {
            const string signature = "penny_cracker|black_powder:2|green_fuse";
            var data = Sample(money: 37);
            data.wallet.AddResearchPoints(15);
            data.products.RecordTest(_catalog.ReadRecipe(signature));
            data.clock.Advance(20);
            for (var i = 0; i < 6; i++) data.stock.TryTake(_powder);
            data.boxes.Add(new SavedBox { componentId = "green_fuse", units = 7, position = new Vector3(1f, 2f, 3f), yaw = 90f });

            Assert.IsTrue(_file.TryWrite(data));
            Assert.IsTrue(_file.TryRead(out var read));

            Assert.AreEqual(SaveData.CurrentVersion, read.version);
            Assert.AreEqual(37, read.wallet.Money);
            Assert.AreEqual(15, read.wallet.ResearchPoints);
            Assert.AreEqual(ProductStatus.ApprovedForSale, read.products.StatusOf(_catalog.ReadRecipe(signature)));
            Assert.AreEqual(2, read.clock.Day);
            Assert.AreEqual(6f, read.clock.Hour, 1e-4f);
            Assert.AreEqual(14, read.stock.UnitsOf(_powder));
            Assert.AreEqual(7, read.boxes.Single().units);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), read.boxes.Single().position);
        }

        [TestCase(0, MixValidity.Empty)]
        [TestCase(2, MixValidity.Valid)]
        [TestCase(5, MixValidity.Overloaded)]
        public void Firework_KeepsItsRecipeAndValidity(int doses, MixValidity validity)
        {
            var mix = doses == 0 ? new ChemicalDose[0] : new[] { new ChemicalDose(_powder, doses) };
            var recipe = new FireworkRecipe((ShellSO)_catalog.Find("penny_cracker"), mix, (FuseSO)_catalog.Find("green_fuse"));
            var data = Sample(money: 0);
            var rotation = Quaternion.Euler(10f, 20f, 30f);
            data.fireworks.Add(new SavedFirework { signature = recipe.RecipeSignature, position = Vector3.one, rotation = rotation });

            _file.TryWrite(data);
            _file.TryRead(out var read);
            var saved = read.fireworks.Single();
            var restored = _catalog.ReadRecipe(saved.signature);
            Assert.AreEqual(recipe.RecipeSignature, restored.RecipeSignature);
            Assert.AreEqual(doses, restored.TotalDoses);
            Assert.AreEqual(validity, restored.Validity);
            Assert.AreEqual(Vector3.one, saved.position);
            Assert.Less(Quaternion.Angle(rotation, saved.rotation), 0.1f);
        }

        [Test]
        public void Station_KeepsItsStepAndDoses()
        {
            var data = Sample(money: 0);
            data.station = new SavedStation
            {
                step = AssemblyStep.Open, shellId = "penny_cracker",
                doses = new List<SavedDose> { new() { chemicalId = "black_powder", count = 3 } }
            };
            _file.TryWrite(data);
            _file.TryRead(out var read);
            Assert.AreEqual((AssemblyStep.Open, "penny_cracker"), (read.station.step, read.station.shellId));
            Assert.AreEqual(("black_powder", 3), (read.station.doses.Single().chemicalId, read.station.doses.Single().count));
        }

        [Test]
        public void SaveFromBeforeFireworksWereKept_StillLoads()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(FilePath, "{ \"version\": 1, \"wallet\": { \"money\": 8 }, \"clock\": { \"day\": 2, \"hour\": 9.5 } }");
            Assert.IsTrue(_file.TryRead(out var read));
            Assert.AreEqual(8, read.wallet.Money);
            Assert.IsEmpty(read.fireworks);
            Assert.AreEqual(AssemblyStep.Empty, read.station.step);
        }

        [Test]
        public void Overwriting_KeepsTheLastSave_AndLeavesNoTemporaryFile()
        {
            _file.TryWrite(Sample(money: 1));
            _file.TryWrite(Sample(money: 2));
            _file.TryRead(out var read);
            Assert.AreEqual(2, read.wallet.Money);
            Assert.AreEqual(1, Directory.GetFiles(_folder).Length);
        }

        [Test]
        public void HalfWrittenTemporaryFile_DoesNotTouchTheRealSave()
        {
            _file.TryWrite(Sample(money: 9));
            File.WriteAllText(FilePath + ".tmp", "{ \"version\": 1, \"wal");
            Assert.IsTrue(_file.TryRead(out var read));
            Assert.AreEqual(9, read.wallet.Money);
            Assert.IsTrue(_file.TryWrite(Sample(money: 10)));
        }

        [Test]
        public void MissingFile_IsJustANewGame() => Assert.IsFalse(_file.TryRead(out _));

        [TestCase("")]
        [TestCase("not json")]
        [TestCase("{}")]
        [TestCase("{ \"version\": 1, \"wallet\": { \"mon")]
        [TestCase("{ \"version\": 999 }")]
        [TestCase("{ \"version\": 1, \"clock\": { \"day\": 1, \"hour\": 90.0 } }")]
        public void UnreadableFile_IsANewGame_AndIsKeptAside(string content)
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(FilePath, content);
            Assert.IsFalse(_file.TryRead(out _));
            Assert.IsFalse(File.Exists(FilePath));
            Assert.AreEqual(1, Directory.GetFiles(_folder).Length, "kept in case it can be rescued");
            Assert.IsTrue(_file.TryWrite(Sample(money: 3)), "can save again");
        }

        [Test]
        public void Delete_ForgetsTheGame()
        {
            _file.TryWrite(Sample(money: 3));
            _file.Delete();
            Assert.IsFalse(_file.TryRead(out _));
        }

        [TestCase("penny_cracker|black_powder:3|green_fuse", true)]
        [TestCase("penny_cracker||green_fuse", true)]
        [TestCase("removed_shell|black_powder:3|green_fuse", false)]
        [TestCase("penny_cracker|black_powder:x|green_fuse", false)]
        [TestCase("nonsense", false)]
        public void Catalog_RebuildsRecipesFromTheirSignature(string signature, bool isKnown) =>
            Assert.AreEqual(isKnown ? signature : null, _catalog.ReadRecipe(signature)?.RecipeSignature);

        [Test]
        public void Catalog_HasEveryProjectComponent()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:CraftComponentSO", new[] { "Assets/_PyroCrafter" }))
            {
                var component = AssetDatabase.LoadAssetAtPath<CraftComponentSO>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.AreEqual(component, _catalog.Find(component.Id), component.name);
            }
        }

        private static SaveData Sample(int money)
        {
            var data = new SaveData
            {
                wallet = new Wallet(), products = new ProductRegistry(), stock = new SupplyStock(), clock = new GameClock(10f)
            };
            data.wallet.AddMoney(money);
            return data;
        }
    }
}
