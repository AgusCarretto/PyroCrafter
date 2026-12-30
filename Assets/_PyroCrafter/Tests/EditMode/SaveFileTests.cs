using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Save;
using PyroCrafter.Workshop;
using PyroCrafter.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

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
            data.wallet.AddMoney(0.5m);
            data.progression = new ProgressionState { level = 3, xp = 41, skillPoints = 2 };
            data.unlockedSkills.Add("penny_cracker_2");
            data.products.RecordTest(_catalog.ReadRecipe(signature));
            data.clock.Advance(20);
            for (var i = 0; i < 6; i++) data.stock.TryTake(_powder);
            data.boxes.Add(new SavedBox { componentId = "green_fuse", units = 7, position = new Vector3(1f, 2f, 3f), yaw = 90f });

            data.shelves.Add(new SavedShelfItem { shelf = 1, spot = 4, signature = signature });
            data.hand.AddRange(new[] { signature, "penny_cracker||green_fuse" });
            const string rocket = "rocket_tube|black_powder:1+whistle_mix:1/black_powder:2+pigment_red:1|green_fuse|guide_stick";
            data.launchStand = rocket;
            data.shelves.Add(new SavedShelfItem { shelf = 0, spot = 2, signature = rocket });
            data.maker = new SavedMaker { recipe = signature, isPaused = true, progress = 0.4f };
            data.tray.Add(new SavedTrayItem { spot = 3, signature = signature });
            data.logistics = new SavedLogistics { isPaused = true, componentId = "green_fuse", units = 6 };

            Assert.IsTrue(_file.TryWrite(data));
            Assert.IsTrue(_file.TryRead(out var read));

            Assert.AreEqual(7, SaveData.CurrentVersion);
            Assert.AreEqual(SaveData.CurrentVersion, read.version);
            Assert.AreEqual(rocket, read.launchStand);
            Assert.AreEqual((signature, true, 0.4f), (read.maker.recipe, read.maker.isPaused, read.maker.progress));
            Assert.AreEqual((3, signature), (read.tray.Single().spot, read.tray.Single().signature));
            Assert.AreEqual((true, "green_fuse", 6, string.Empty),
                (read.logistics.isPaused, read.logistics.componentId, read.logistics.units, read.logistics.firework));
            Assert.AreEqual(rocket, _catalog.ReadRecipe(read.shelves[1].signature).RecipeSignature);
            var shown = read.shelves[0];
            Assert.AreEqual((1, 4, signature), (shown.shelf, shown.spot, shown.signature));
            CollectionAssert.AreEqual(new[] { signature, "penny_cracker||green_fuse" }, read.hand, "in order");
            Assert.AreEqual(37.5m, read.wallet.Money);
            Assert.AreEqual((3, 41, 2), (read.progression.level, read.progression.xp, read.progression.skillPoints));
            Assert.AreEqual("penny_cracker_2", read.unlockedSkills.Single());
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
        public void EachStation_KeepsItsStepAndDoses()
        {
            var data = Sample(money: 0);
            data.stations.Add(new SavedStation
            {
                step = AssemblyStep.Open, shellId = "penny_cracker",
                chambers = new List<SavedChamber> { Load(3), Load(), Load(1) }
            });
            var colored = Load(1);
            colored.doses.Add(new SavedDose { chemicalId = "pigment_blue", count = 2 });
            data.stations.Add(new SavedStation
            {
                step = AssemblyStep.Sealed, shellId = "plastic_capsule", chambers = new List<SavedChamber> { colored }
            });
            data.stations.Add(new SavedStation
            {
                step = AssemblyStep.Guided, shellId = "rocket_tube", chambers = new List<SavedChamber> { Load(1), Load(2) }
            });
            _file.TryWrite(data);
            _file.TryRead(out var read);
            Assert.AreEqual(3, read.stations.Count);
            Assert.AreEqual((4, "rocket_tube", 2), ((int)read.stations[2].step, read.stations[2].shellId, read.stations[2].chambers.Count));
            var (tubes, capsules) = (read.stations[0], read.stations[1]);
            Assert.AreEqual((AssemblyStep.Open, "penny_cracker"), (tubes.step, tubes.shellId));
            CollectionAssert.AreEqual(new[] { 3, 0, 1 }, tubes.chambers.Select(chamber => chamber.doses.Sum(dose => dose.count)));
            Assert.AreEqual("black_powder", tubes.chambers[0].doses.Single().chemicalId);
            Assert.AreEqual((AssemblyStep.Sealed, "plastic_capsule"), (capsules.step, capsules.shellId));
            CollectionAssert.AreEqual(new[] { ("black_powder", 1), ("pigment_blue", 2) },
                capsules.chambers.Single().doses.Select(dose => (dose.chemicalId, dose.count)));
        }

        [Test]
        public void VersionOne_IsConverted_WithoutLosingAnything()
        {
            WriteByHand(@"{ ""version"": 1, ""wallet"": { ""money"": 37, ""researchPoints"": 15 },
                ""products"": { ""approvedSignatures"": [ ""penny_cracker|black_powder:2|green_fuse"" ] },
                ""stock"": { ""entries"": [ { ""id"": ""black_powder"", ""units"": 14 } ] },
                ""clock"": { ""day"": 2, ""hour"": 9.5 },
                ""boxes"": [ { ""componentId"": ""green_fuse"", ""units"": 7 } ],
                ""fireworks"": [ { ""signature"": ""penny_cracker|black_powder:1|green_fuse"" } ],
                ""station"": { ""step"": 2, ""shellId"": ""penny_cracker"", ""doses"": [ { ""chemicalId"": ""black_powder"", ""count"": 3 } ] } }");
            LogAssert.Expect(LogType.Log, new Regex("15 IP.*150 XP"));
            Assert.IsTrue(_file.TryRead(out var read));

            Assert.AreEqual(SaveData.CurrentVersion, read.version);
            Assert.AreEqual(37m, read.wallet.Money);
            Assert.AreEqual((1, 150, 0), (read.progression.level, read.progression.xp, read.progression.skillPoints));
            Assert.IsEmpty(read.unlockedSkills);
            Assert.AreEqual(ProductStatus.ApprovedForSale,
                read.products.StatusOf(_catalog.ReadRecipe("penny_cracker|black_powder:2|green_fuse")));
            Assert.AreEqual(14, read.stock.UnitsOf(_powder));
            Assert.AreEqual(2, read.clock.Day);
            Assert.AreEqual(7, read.boxes.Single().units);
            Assert.AreEqual(1, _catalog.ReadRecipe(read.fireworks.Single().signature).Chambers.Count);
            Assert.AreEqual(AssemblyStep.Open, read.stations.Single().step);
            Assert.AreEqual(3, read.stations.Single().chambers.Single().doses.Single().count);

            _file.TryWrite(read);
            Assert.IsTrue(_file.TryRead(out read), "no second conversion");
            Assert.AreEqual((37m, 150), (read.wallet.Money, read.progression.xp));
        }

        [Test]
        public void VersionTwo_IsConverted_WithEmptyShelvesAndHand()
        {
            WriteByHand(@"{ ""version"": 2, ""wallet"": { ""cents"": 3750 }, ""clock"": { ""day"": 4, ""hour"": 9.5 },
                ""progression"": { ""level"": 3, ""xp"": 41, ""skillPoints"": 2 }, ""unlockedSkills"": [ ""penny_cracker_2"" ],
                ""fireworks"": [ { ""signature"": ""penny_cracker|black_powder:1/black_powder:2|green_fuse"" } ],
                ""station"": { ""step"": 2, ""shellId"": ""penny_cracker"", ""chambers"": [ { ""doses"": [ { ""chemicalId"": ""black_powder"", ""count"": 3 } ] } ] } }");
            Assert.IsTrue(_file.TryRead(out var read));

            Assert.AreEqual(SaveData.CurrentVersion, read.version);
            Assert.AreEqual(37.5m, read.wallet.Money);
            Assert.AreEqual((3, 41, 2), (read.progression.level, read.progression.xp, read.progression.skillPoints), "not converted twice");
            Assert.AreEqual("penny_cracker_2", read.unlockedSkills.Single());
            Assert.AreEqual(2, _catalog.ReadRecipe(read.fireworks.Single().signature).Chambers.Count);
            Assert.AreEqual(3, read.stations.Single().chambers.Single().doses.Single().count);
            Assert.IsEmpty(read.shelves);
            Assert.IsEmpty(read.hand);
        }

        [Test]
        public void VersionThree_IsConverted_KeepingTheWorkOnTheDesk()
        {
            const string signature = "penny_cracker|black_powder:2|green_fuse";
            WriteByHand(@"{ ""version"": 3, ""wallet"": { ""cents"": 3750 }, ""clock"": { ""day"": 4, ""hour"": 9.5 },
                ""products"": { ""approvedSignatures"": [ """ + signature + @""" ] },
                ""stock"": { ""entries"": [ { ""id"": ""black_powder"", ""units"": 14 } ] },
                ""progression"": { ""level"": 5, ""xp"": 41, ""skillPoints"": 2 }, ""unlockedSkills"": [ ""penny_cracker_2"", ""shelves"" ],
                ""boxes"": [ { ""componentId"": ""green_fuse"", ""units"": 7 } ],
                ""shelves"": [ { ""shelf"": 0, ""spot"": 3, ""signature"": """ + signature + @""" } ], ""hand"": [ """ + signature + @""" ],
                ""station"": { ""step"": 2, ""shellId"": ""penny_cracker"",
                    ""chambers"": [ { ""doses"": [ { ""chemicalId"": ""black_powder"", ""count"": 3 } ] }, { ""doses"": [] } ] } }");
            Assert.IsTrue(_file.TryRead(out var read));

            Assert.AreEqual(SaveData.CurrentVersion, read.version);
            var station = read.stations.Single();
            Assert.AreEqual((AssemblyStep.Open, "penny_cracker", 2), (station.step, station.shellId, station.chambers.Count));
            Assert.AreEqual(3, station.chambers[0].doses.Single().count);
            Assert.AreEqual((37.5m, 5, 41, 2), (read.wallet.Money, read.progression.level, read.progression.xp, read.progression.skillPoints));
            CollectionAssert.AreEqual(new[] { "penny_cracker_2", "shelves" }, read.unlockedSkills);
            Assert.AreEqual(ProductStatus.ApprovedForSale, read.products.StatusOf(_catalog.ReadRecipe(signature)));
            Assert.AreEqual((14, 7), (read.stock.UnitsOf(_powder), read.boxes.Single().units));
            Assert.AreEqual((3, signature), (read.shelves.Single().spot, read.hand.Single()));
            // The bench of the bombs did not exist: it starts full, like any other supply never touched.
            Assert.AreEqual(10, read.stock.UnitsOf(_catalog.Find("plastic_capsule")));

            _file.TryWrite(read);
            Assert.IsTrue(_file.TryRead(out read));
            Assert.AreEqual(1, read.stations.Count, "not converted twice");
        }

        [Test]
        public void VersionFour_IsConverted_KeepingEveryBench()
        {
            const string bomb = "plastic_capsule|black_powder:1+pigment_red:2|green_fuse";
            WriteByHand(@"{ ""version"": 4, ""wallet"": { ""cents"": 12050 }, ""clock"": { ""day"": 6, ""hour"": 21.5 },
                ""products"": { ""approvedSignatures"": [ """ + bomb + @""" ] },
                ""stock"": { ""entries"": [ { ""id"": ""pigment_red"", ""units"": 3 } ] },
                ""progression"": { ""level"": 9, ""xp"": 41, ""skillPoints"": 2 }, ""unlockedSkills"": [ ""penny_cracker_2"", ""penny_cracker_3"", ""bombs"" ],
                ""boxes"": [ { ""componentId"": ""plastic_capsule"", ""units"": 7 } ],
                ""shelves"": [ { ""shelf"": 0, ""spot"": 3, ""signature"": """ + bomb + @""" } ], ""hand"": [ """ + bomb + @""" ],
                ""stations"": [
                    { ""step"": 2, ""shellId"": ""penny_cracker"", ""chambers"": [ { ""doses"": [ { ""chemicalId"": ""black_powder"", ""count"": 3 } ] } ] },
                    { ""step"": 3, ""shellId"": ""plastic_capsule"", ""chambers"": [ { ""doses"": [ { ""chemicalId"": ""pigment_red"", ""count"": 2 } ] } ] } ] }");
            Assert.IsTrue(_file.TryRead(out var read));

            Assert.AreEqual(SaveData.CurrentVersion, read.version);
            CollectionAssert.AreEqual(new[] { (AssemblyStep.Open, "penny_cracker"), (AssemblyStep.Sealed, "plastic_capsule") },
                read.stations.Select(station => (station.step, station.shellId)));
            Assert.AreEqual((120.5m, 9, 2), (read.wallet.Money, read.progression.level, read.progression.skillPoints));
            CollectionAssert.AreEqual(new[] { "penny_cracker_2", "penny_cracker_3", "bombs" }, read.unlockedSkills);
            Assert.AreEqual(ProductStatus.ApprovedForSale, read.products.StatusOf(_catalog.ReadRecipe(bomb)));
            Assert.AreEqual((bomb, bomb), (read.shelves.Single().signature, read.hand.Single()));
            Assert.AreEqual((3, 7), (read.stock.UnitsOf(_catalog.Find("pigment_red")), read.boxes.Single().units));
            Assert.IsEmpty(read.launchStand);
            // What the rockets need starts full, like any other supply never touched.
            foreach (var id in new[] { "rocket_tube", "guide_stick", "whistle_mix" }) Assert.AreEqual(10, read.stock.UnitsOf(_catalog.Find(id)), id);

            _file.TryWrite(read);
            Assert.IsTrue(_file.TryRead(out read));
            Assert.AreEqual(2, read.stations.Count);
        }

        [Test]
        public void VersionFive_IsConverted_WithNobodyHiredYet()
        {
            const string rocket = "rocket_tube|black_powder:2|green_fuse|guide_stick";
            WriteByHand(@"{ ""version"": 5, ""wallet"": { ""cents"": 99 }, ""clock"": { ""day"": 8, ""hour"": 12.0 },
                ""products"": { ""approvedSignatures"": [ """ + rocket + @""" ] }, ""stock"": { ""entries"": [ { ""id"": ""guide_stick"", ""units"": 3 } ] },
                ""progression"": { ""level"": 12, ""xp"": 5, ""skillPoints"": 4 }, ""unlockedSkills"": [ ""seller"", ""rockets"" ],
                ""boxes"": [ { ""componentId"": ""green_fuse"", ""units"": 7 } ], ""launchStand"": """ + rocket + @""",
                ""fireworks"": [ { ""signature"": """ + rocket + @""" } ],
                ""stations"": [ { ""step"": 4, ""shellId"": ""rocket_tube"", ""chambers"": [ { ""doses"": [ { ""chemicalId"": ""black_powder"", ""count"": 2 } ] } ] } ] }");
            Assert.IsTrue(_file.TryRead(out var read));
            Assert.AreEqual(SaveData.CurrentVersion, read.version);
            Assert.AreEqual((string.Empty, false, 0f), (read.maker.recipe, read.maker.isPaused, read.maker.progress));
            Assert.IsEmpty(read.tray);
            Assert.AreEqual((false, string.Empty, 0, string.Empty),
                (read.logistics.isPaused, read.logistics.componentId, read.logistics.units, read.logistics.firework));

            Assert.AreEqual((0.99m, 12, 4), (read.wallet.Money, read.progression.level, read.progression.skillPoints));
            CollectionAssert.AreEqual(new[] { "seller", "rockets" }, read.unlockedSkills);
            Assert.AreEqual((rocket, rocket, 7), (read.launchStand, read.fireworks.Single().signature, read.boxes.Single().units));
            Assert.AreEqual((AssemblyStep.Guided, 3), (read.stations.Single().step, read.stock.UnitsOf(_catalog.Find("guide_stick"))));

            _file.TryWrite(read);
            Assert.IsTrue(_file.TryRead(out read));
            Assert.AreEqual((7, 1), (read.version, read.stations.Count));
        }

        [Test]
        public void VersionSix_IsConverted_WithTheFourthBenchStillCovered()
        {
            const string cracker = "penny_cracker|black_powder:1|green_fuse";
            WriteByHand(@"{ ""version"": 6, ""wallet"": { ""cents"": 4250 }, ""clock"": { ""day"": 9, ""hour"": 15.0 },
                ""products"": { ""approvedSignatures"": [ """ + cracker + @""" ] }, ""stock"": { ""entries"": [ { ""id"": ""pigment_red"", ""units"": 2 } ] },
                ""progression"": { ""level"": 14, ""xp"": 7, ""skillPoints"": 3 }, ""unlockedSkills"": [ ""bombs"", ""maker"", ""logistics"" ],
                ""stations"": [ { ""step"": 1, ""shellId"": ""plastic_capsule"", ""chambers"": [] } ],
                ""maker"": { ""recipe"": """ + cracker + @""", ""isPaused"": true, ""progress"": 0.5 },
                ""tray"": [ { ""spot"": 1, ""signature"": """ + cracker + @""" } ],
                ""logistics"": { ""isPaused"": true, ""componentId"": ""green_fuse"", ""units"": 4, ""firework"": """" } }");
            Assert.IsTrue(_file.TryRead(out var read));
            Assert.AreEqual(SaveData.CurrentVersion, read.version);
            Assert.AreEqual((cracker, true, 0.5f), (read.maker.recipe, read.maker.isPaused, read.maker.progress));
            Assert.AreEqual((1, cracker), (read.tray.Single().spot, read.tray.Single().signature));
            Assert.AreEqual((true, "green_fuse", 4), (read.logistics.isPaused, read.logistics.componentId, read.logistics.units));
            Assert.AreEqual((42.5m, 14, 3), (read.wallet.Money, read.progression.level, read.progression.skillPoints));
            CollectionAssert.AreEqual(new[] { "bombs", "maker", "logistics" }, read.unlockedSkills);
            Assert.AreEqual("plastic_capsule", read.stations.Single().shellId);
            // Its cones start full, like any other supply never touched.
            var cone = _catalog.Find("fountain_cone");
            Assert.AreEqual((cone.StockCapacity, 2), (read.stock.UnitsOf(cone), read.stock.UnitsOf(_catalog.Find("pigment_red"))));

            _file.TryWrite(read);
            Assert.IsTrue(_file.TryRead(out read));
            Assert.AreEqual((7, 1), (read.version, read.stations.Count));
        }

        [Test]
        public void VersionThree_WithAnEmptyDesk_HasNoWorkToKeep()
        {
            WriteByHand(@"{ ""version"": 3, ""clock"": { ""day"": 1, ""hour"": 9.5 }, ""station"": { ""step"": 0, ""shellId"": """", ""chambers"": [] } }");
            Assert.IsTrue(_file.TryRead(out var read));
            Assert.IsEmpty(read.stations);
        }

        [Test]
        public void SaveFromBeforeFireworksWereKept_StillLoads()
        {
            WriteByHand("{ \"version\": 1, \"wallet\": { \"money\": 8 }, \"clock\": { \"day\": 2, \"hour\": 9.5 } }");
            Assert.IsTrue(_file.TryRead(out var read));
            Assert.AreEqual(8, read.wallet.Money);
            Assert.IsEmpty(read.fireworks);
            Assert.IsEmpty(read.stations);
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
        [TestCase("{ \"version\": 1, \"wallet\": { \"money\": -5 }, \"clock\": { \"day\": 1, \"hour\": 9.0 } }")]
        [TestCase("{ \"version\": 2, \"clock\": { \"day\": 1, \"hour\": 9.0 }, \"progression\": { \"level\": 0 } }")]
        public void UnreadableFile_IsANewGame_AndIsKeptAside(string content)
        {
            WriteByHand(content);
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
        [TestCase("penny_cracker|black_powder:3/black_powder:1|green_fuse", true)]
        [TestCase("penny_cracker|/black_powder:1/|green_fuse", true)]
        [TestCase("plastic_capsule|black_powder:2+pigment_red:1/black_powder:1+pigment_blue:1+pigment_green:1|green_fuse", true)]
        [TestCase("penny_cracker|black_powder:1/oops|green_fuse", false)]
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

        private void WriteByHand(string content)
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(FilePath, content);
        }

        private static SavedChamber Load(int doses = 0)
        {
            var chamber = new SavedChamber { doses = new List<SavedDose>() };
            if (doses > 0) chamber.doses.Add(new SavedDose { chemicalId = "black_powder", count = doses });
            return chamber;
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
