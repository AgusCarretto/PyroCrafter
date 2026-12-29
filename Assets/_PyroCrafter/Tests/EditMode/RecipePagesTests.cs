using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PyroCrafter.Data;
using PyroCrafter.UI;
using UnityEditor;

namespace PyroCrafter.Tests
{
    /// <summary>How the approved recipes are split into the pages of the book.</summary>
    public sealed class RecipePagesTests
    {
        private const int Lines = 12, Letters = 50;

        private GameTextSO _texts;
        private ComponentCatalogSO _catalog;

        [SetUp]
        public void SetUp()
        {
            _texts = AssetDatabase.LoadAssetAtPath<GameTextSO>("Assets/_PyroCrafter/Data/Config/GameText.asset");
            _catalog = AssetDatabase.LoadAssetAtPath<ComponentCatalogSO>("Assets/_PyroCrafter/Data/Config/ComponentCatalog.asset");
        }

        [Test]
        public void NothingApproved_HasNoPages() => CollectionAssert.IsEmpty(Split());

        [Test]
        public void AFewRecipes_ShareOnePage_TheSimplestLineFirst()
        {
            var page = Split("rocket_tube|black_powder:1+whistle_mix:1|green_fuse|guide_stick", "plastic_capsule|black_powder:1|green_fuse",
                "rocket_tube|black_powder:1|green_fuse|guide_stick", "penny_cracker|black_powder:2/black_powder:1|green_fuse",
                "penny_cracker|black_powder:1/black_powder:2|green_fuse").Single();
            StringAssert.Contains("</b>\n1+2  ·  2+1\n", page);
            var order = new[] { "Fosforito doble", "Bomba", "Cañita tranqui", "Cañita silbadora" }.Select(name => page.IndexOf(name, System.StringComparison.Ordinal)).ToArray();
            Assert.Greater(order[0], -1);
            CollectionAssert.IsOrdered(order);
        }

        [Test]
        public void ManyRecipes_AreAllThere_OnceEach_WithoutEverOverflowingAPage()
        {
            var signatures = ManyColors().ToArray();
            var pages = Split(signatures);
            Assert.Greater(pages.Count, 3);
            foreach (var page in pages)
            {
                var lines = Plain(page).Split('\n').Skip(1).ToArray();
                Assert.LessOrEqual(lines.Length, Lines);
                Assert.LessOrEqual(lines.Max(line => line.Length), Letters);
                StringAssert.StartsWith("\n<b>", page, "it always says what the list is about");
                Assert.IsFalse(page.EndsWith("</b>"), "a title alone at the bottom");
            }

            var listed = pages.SelectMany(page => Plain(page).Split('\n')).Where(line => line.Length > 0 && char.IsDigit(line[0]))
                .SelectMany(line => line.Split(new[] { "  ·  " }, System.StringSplitOptions.None)).ToArray();
            Assert.AreEqual(signatures.Length, listed.Length);
            StringAssert.Contains("sigue", pages[1]);
        }

        [Test]
        public void TheLatestColors_ComeFirst()
        {
            var page = Split("plastic_capsule|black_powder:1+pigment_red:1|green_fuse", "plastic_capsule|black_powder:2+pigment_red:2|green_fuse").Single();
            StringAssert.Contains("\n2 R2  ·  1 R1", Plain(page));
        }

        private static IEnumerable<string> ManyColors()
        {
            for (var red = 1; red <= 3; red++)
                for (var green = 1; green <= 3; green++)
                {
                    var load = $"black_powder:1+pigment_green:{green}+pigment_red:{red}";
                    yield return $"plastic_capsule|{load}|green_fuse";
                    yield return $"plastic_capsule|{load}/{load}/{load}|green_fuse";
                    yield return $"rocket_tube|{load}|green_fuse|guide_stick";
                    yield return $"rocket_tube|{load}+whistle_mix:1|green_fuse|guide_stick";
                    for (var blue = 1; blue <= 5; blue++) yield return $"rocket_tube|{load}/black_powder:1+pigment_blue:{blue}|green_fuse|guide_stick";
                }
        }

        private List<string> Split(params string[] signatures) =>
            RecipePages.Split(signatures.Select(signature => _catalog.ReadRecipe(signature)).ToList(), _texts, Lines, Letters);

        private static string Plain(string text) => Regex.Replace(text, "<.*?>", string.Empty);
    }
}
