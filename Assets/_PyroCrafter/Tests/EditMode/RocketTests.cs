using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Pyrotechnics;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Tests
{
    /// <summary>The third product line: what a rocket is made of, what it is called and worth, and where it may be put.</summary>
    public sealed class RocketTests
    {
        private const int MaxDoses = 6;
        private const string Data = "Assets/_PyroCrafter/Data";

        private readonly TestAssets _assets = new();
        private ShellSO _rocket, _tube;
        private ChemicalSO _powder, _whistle, _red, _blue;
        private FuseSO _fuse;
        private GameTextSO _texts;
        private ComponentCatalogSO _catalog;

        [SetUp]
        public void SetUp()
        {
            var separator = _assets.Asset<SeparatorSO>(("id", "disc"), ("displayName", "separador"), ("value", 2));
            var stick = _assets.Asset<GuideStickSO>(("id", "stick"), ("displayName", "varilla guía"), ("value", 6));
            _rocket = _assets.Asset<ShellSO>(("id", "rocket"), ("displayName", "tubo de vuelo"), ("productName", "cañita"), ("isFeminine", true),
                ("kind", (int)ShellKind.Rocket), ("value", 40), ("stageValue", 40), ("maxDoses", MaxDoses), ("separator", separator), ("stick", stick),
                ("isThrowable", false), ("xpMultiplier", 7f));
            _tube = _assets.Asset<ShellSO>(("id", "tube"), ("productName", "fosforito"), ("value", 3), ("maxDoses", 3), ("separator", separator));
            _powder = Chemical("powder", null, 2, new Color(4f, 2f, 0.5f));
            _whistle = Chemical("whistle", "S", 24, new Color(3f, 3f, 3f), ("isWhistle", true));
            _red = Chemical("red", "R", 4, new Color(4f, 0f, 0f), ("isPigment", true));
            _blue = Chemical("blue", "A", 4, new Color(0f, 0f, 4f), ("isPigment", true));
            _fuse = _assets.Asset<FuseSO>(("id", "fuse"), ("displayName", "mecha corta"));
            _texts = _assets.Asset<GameTextSO>();
            _catalog = AssetDatabase.LoadAssetAtPath<ComponentCatalogSO>($"{Data}/Config/ComponentCatalog.asset");
        }

        [TearDown]
        public void TearDown() => _assets.DestroyAll();

        [Test]
        public void Signature_AlsoNamesTheStick_TheWhistle_AndEachColor()
        {
            var plain = Mix(_rocket, new[] { Dose(_powder, 2), Dose(_red, 1) });
            Assert.AreEqual("rocket|powder:2+red:1|fuse|stick", plain.RecipeSignature);
            var others = new[]
            {
                Mix(_rocket, new[] { Dose(_powder, 2), Dose(_red, 1), Dose(_whistle, 1) }),
                Mix(_rocket, new[] { Dose(_powder, 2), Dose(_blue, 1) }),
                Mix(_rocket, new[] { Dose(_powder, 2), Dose(_red, 1) }, new[] { Dose(_powder, 1), Dose(_blue, 1) }),
                Mix(_rocket, new[] { Dose(_powder, 1), Dose(_blue, 1) }, new[] { Dose(_powder, 2), Dose(_red, 1) })
            };
            Assert.AreEqual("rocket|powder:2+red:1+whistle:1|fuse|stick", others[0].RecipeSignature);
            CollectionAssert.AllItemsAreUnique(others.Append(plain).Select(recipe => recipe.RecipeSignature));
            Assert.AreEqual("tube|powder:2|fuse", Mix(_tube, new[] { Dose(_powder, 2) }).RecipeSignature, "the first lines keep theirs");
        }

        [TestCase("rocket_tube|black_powder:2+pigment_red:1+whistle_mix:1|green_fuse|guide_stick", true)]
        [TestCase("rocket_tube|black_powder:1/black_powder:2+pigment_blue:1+pigment_green:2|green_fuse|guide_stick", true)]
        [TestCase("rocket_tube||green_fuse|guide_stick", true)]
        [TestCase("rocket_tube|black_powder:1|green_fuse", false)]
        [TestCase("rocket_tube|black_powder:1|green_fuse|green_fuse", false)]
        [TestCase("penny_cracker|black_powder:1|green_fuse|guide_stick", false)]
        public void Catalog_ReadsRocketsBack(string signature, bool isKnown) =>
            Assert.AreEqual(isKnown ? signature : null, _catalog.ReadRecipe(signature)?.RecipeSignature);

        [Test]
        public void WhistleTakesUpRoom_ButNeitherExplodesNorColors()
        {
            Assert.AreEqual(MixValidity.Empty, Mix(_rocket, new[] { Dose(_whistle, 1) }).Validity);
            Assert.AreEqual(MixValidity.Empty, Mix(_rocket, new[] { Dose(_whistle, 1), Dose(_red, 2) }).Validity);
            Assert.AreEqual(MixValidity.Valid, Mix(_rocket, new[] { Dose(_powder, 1), Dose(_whistle, 1), Dose(_red, 4) }).Validity);
            Assert.AreEqual(MixValidity.Overloaded, Mix(_rocket, new[] { Dose(_powder, 1), Dose(_whistle, 1), Dose(_red, 5) }).Validity);
            Assert.AreEqual(1, Mix(_rocket, new[] { Dose(_powder, 1) }, new[] { Dose(_whistle, 1) }).FailedChamber);

            var recipe = Mix(_rocket, new[] { Dose(_powder, 1), Dose(_whistle, 1) });
            Assert.AreEqual(Mix(_rocket, new[] { Dose(_powder, 1) }).Chambers[0].LightColor, recipe.Chambers[0].LightColor);
            Assert.IsTrue(recipe.HasWhistle);
            Assert.IsFalse(Mix(_rocket, new[] { Dose(_powder, 1) }).HasWhistle);
        }

        [Test]
        public void Price_AddsTheStick_AndWhatTheRainIsWorth()
        {
            Assert.AreEqual(40 + 6 + 2, Mix(_rocket, new[] { Dose(_powder, 1) }).SalePrice);
            Assert.AreEqual(40 + 6 + 2 + 24, Mix(_rocket, new[] { Dose(_powder, 1), Dose(_whistle, 1) }).SalePrice);
            Assert.AreEqual(40 + 6 + 2 + 40 + 3 * 2 + 4, Mix(_rocket, new[] { Dose(_powder, 1) }, new[] { Dose(_powder, 2), Dose(_red, 1) }).SalePrice);
        }

        [Test]
        public void EachVersion_HasItsOwnName()
        {
            var plain = Mix(_rocket, new[] { Dose(_powder, 1) });
            Assert.AreEqual("cañita tranqui (sin probar)", _texts.FormatUntested(plain));
            Assert.AreEqual("cañita silbadora (aprobada)", _texts.FormatApproved(Mix(_rocket, new[] { Dose(_powder, 1), Dose(_whistle, 1) })));
            var rain = Mix(_rocket, new[] { Dose(_powder, 1), Dose(_whistle, 1) }, new[] { Dose(_powder, 1), Dose(_red, 2) });
            Assert.AreEqual("cañita de lluvia (aprobada)", _texts.FormatApproved(rain));
            StringAssert.EndsWith("+ varilla guía + mecha corta", _texts.FormatRecipe(plain));
            var listed = System.Text.RegularExpressions.Regex.Replace(GameTextSO.FormatApprovedMix(rain), "<.*?>", string.Empty);
            Assert.AreEqual("1 S1 + 1 R2", listed);
        }

        [Test]
        public void EachCasing_OnlyTakesItsOwnMaterials()
        {
            var (tube, capsule, rocket) = (Find<ShellSO>("penny_cracker"), Find<ShellSO>("plastic_capsule"), Find<ShellSO>("rocket_tube"));
            foreach (var id in new[] { "guide_stick", "whistle_mix" })
            {
                Assert.IsTrue(rocket.Takes(_catalog.Find(id)), id);
                Assert.IsFalse(tube.Takes(_catalog.Find(id)), id);
                Assert.IsFalse(capsule.Takes(_catalog.Find(id)), id);
                StringAssert.Contains("Banco 3", _texts.RefusalOf(_catalog.Find(id)));
            }

            foreach (var id in new[] { "pigment_red", "pigment_green", "pigment_blue" })
                Assert.AreEqual((false, true, true), (tube.Takes(_catalog.Find(id)), capsule.Takes(_catalog.Find(id)), rocket.Takes(_catalog.Find(id))), id);
            foreach (var id in new[] { "black_powder", "separator", "green_fuse" })
                foreach (var shell in new[] { tube, capsule, rocket }) Assert.IsTrue(shell.Takes(_catalog.Find(id)), id);
        }

        [Test]
        public void EveryVersionOfTheProject_IsWorthMoreThanTheOneBefore_AndThanItsBomb()
        {
            var config = AssetDatabase.LoadAssetAtPath<ProgressionConfigSO>($"{Data}/Config/ProgressionConfig.asset");
            var shop = AssetDatabase.LoadAssetAtPath<ShopConfigSO>($"{Data}/Config/ShopConfig.asset");
            const string bomb = "black_powder:1+pigment_red:4";
            // From the plainest load to the fullest one.
            var versions = new[]
            {
                ("A", Read("black_powder:1"), Read("black_powder:1+pigment_red:5")),
                ("B", Read("black_powder:1+whistle_mix:1"), Read("black_powder:1+pigment_red:4+whistle_mix:1")),
                ("C", Read("black_powder:1/black_powder:1"), Read("black_powder:1+pigment_red:5/black_powder:1+pigment_red:5"))
            };
            for (var i = 0; i < versions.Length; i++)
            {
                var (name, plainest, fullest) = versions[i];
                var before = i > 0 ? versions[i - 1].Item3 : null;
                var rival = _catalog.ReadRecipe($"plastic_capsule|{string.Join("/", Enumerable.Repeat(bomb, i + 1))}|green_fuse");
                foreach (var other in new[] { before, rival }.Where(other => other != null))
                {
                    Assert.Greater(plainest.SalePrice, other.SalePrice, $"{name}: price against {other.RecipeSignature}");
                    Assert.Greater(config.BaseXp(plainest), config.BaseXp(other), $"{name}: XP against {other.RecipeSignature}");
                }

                foreach (var recipe in new[] { plainest, fullest })
                {
                    Assert.AreEqual(MixValidity.Valid, recipe.Validity);
                    Assert.Greater(recipe.SalePrice, 2f * Cost(recipe), recipe.RecipeSignature);
                    Assert.AreEqual(5 * config.BaseXp(recipe), config.DetonationXp(recipe, isFirstApproval: true));
                    Assert.AreEqual(recipe.SalePrice / 2m, config.DetonationCash(recipe));
                    Assert.AreEqual(config.BaseXp(recipe) * 0.25f, config.SaleXp(recipe), 0.51f);
                }
            }

            FireworkRecipe Read(string load) => _catalog.ReadRecipe($"rocket_tube|{load}|green_fuse|guide_stick");

            float Cost(FireworkRecipe recipe) => Unit(recipe.Shell) + Unit(recipe.Shell.Stick) + Unit(recipe.Fuse)
                                                 + (recipe.Chambers.Count - 1) * Unit(recipe.Shell.Separator)
                                                 + recipe.Chambers.Sum(chamber => chamber.Doses.Sum(dose => dose.Count * Unit(dose.Chemical)));

            float Unit(CraftComponentSO component)
            {
                var pack = shop.Packs.Single(candidate => candidate.Contents.Component == component);
                return pack.Price / (float)pack.Contents.Units;
            }
        }

        [Test]
        public void Stand_OnlyTakesRockets_WhichCannotBeThrown()
        {
            var stand = _assets.Scene<LaunchStand>(("texts", _texts));
            TestAssets.Write(stand, ("spot", stand.transform));
            var rocket = Item("rocket_tube|black_powder:1|green_fuse|guide_stick");
            var bomb = Item("plastic_capsule|black_powder:1|green_fuse");
            try
            {
                Assert.AreEqual(InteractionKind.Tap, stand.GetInteraction(rocket).Kind);
                Assert.AreEqual(InteractionKind.None, stand.GetInteraction(bomb).Kind);
                Assert.AreEqual(InteractionKind.None, stand.GetInteraction(null).Kind);
                Assert.AreEqual((false, true), (rocket.CanThrow, bomb.CanThrow));
                Assert.IsNull(stand.Rocket);
            }
            finally
            {
                Object.DestroyImmediate(rocket.gameObject);
                Object.DestroyImmediate(bomb.gameObject);
            }

            FireworkItem Item(string signature)
            {
                var recipe = _catalog.ReadRecipe(signature);
                var item = Object.Instantiate(recipe.Shell.FireworkPrefab).GetComponent<FireworkItem>();
                item.Initialize(recipe, ProductStatus.Untested, null);
                return item;
            }
        }

        private T Find<T>(string id) where T : CraftComponentSO => (T)_catalog.Find(id);

        private ChemicalSO Chemical(string id, string symbol, int value, Color color, params (string, object)[] more)
        {
            var chemical = _assets.Asset<ChemicalSO>(more.Concat(new (string, object)[] { ("id", id), ("symbol", symbol ?? ""), ("value", value) }).ToArray());
            var so = new SerializedObject(chemical);
            so.FindProperty("sparkColor").colorValue = color;
            so.ApplyModifiedPropertiesWithoutUndo();
            return chemical;
        }

        private FireworkRecipe Mix(ShellSO shell, params ChemicalDose[][] chambers) => new(shell, chambers, _fuse);

        private static ChemicalDose Dose(ChemicalSO chemical, int count) => new(chemical, count);
    }
}
