using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Workshop;
using PyroCrafter.Data;
using PyroCrafter.UI;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PyroCrafter.Tests
{
    public sealed class RecipeBookTests
    {
        // GameObject.Find only returns active objects, which is exactly "is the book open".
        private static GameObject OpenBook => GameObject.Find("Recipe Book");

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return TestScene.LoadNewGame();
        }

        [UnityTest]
        public IEnumerator Notebook_OpensAndClosesTheBook_WithoutPausing()
        {
            var notebook = Object.FindAnyObjectByType<RecipeNotebook>();
            Assert.IsNull(OpenBook, "starts closed");
            Assert.IsFalse(notebook.Interact(null));
            Assert.IsNotNull(OpenBook);
            Assert.AreEqual(1f, Time.timeScale);
            StringAssert.Contains("1 dosis de pólvora negra", GameObject.Find("Guides").GetComponent<TMP_Text>().text);
            notebook.Interact(null);
            Assert.IsNull(OpenBook);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ApprovedRecipes_AreListedOnce()
        {
            EventBus.Publish(new RecipeBookToggled());
            foreach (var mix in new[] { new[] { 3 }, new[] { 3 }, new[] { 1, 2 }, new[] { 2, 1 }, new[] { 1, 1, 3 } })
                EventBus.Publish(new RecipeApproved(Recipe(mix)));

            var text = GameObject.Find("Approved").GetComponent<TMP_Text>().text;
            StringAssert.Contains("Fosforito (1 cámara)  ·  dosis de pólvora negra</b>\n3\n", text);
            StringAssert.Contains("Fosforito doble (2 cámaras)  ·  dosis de pólvora negra</b>\n1+2  ·  2+1\n", text);
            StringAssert.Contains("Fosforito triple (3 cámaras)  ·  dosis de pólvora negra</b>\n1+1+3", text);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EveryRecipe_FitsOnThePage()
        {
            for (var a = 1; a <= 3; a++)
            {
                EventBus.Publish(new RecipeApproved(Recipe(a)));
                for (var b = 1; b <= 3; b++)
                {
                    EventBus.Publish(new RecipeApproved(Recipe(a, b)));
                    for (var c = 1; c <= 3; c++) EventBus.Publish(new RecipeApproved(Recipe(a, b, c)));
                }
            }

            EventBus.Publish(new RecipeBookToggled());
            yield return null;

            foreach (var section in new[] { "Guides", "Approved" })
            {
                var label = GameObject.Find(section).GetComponent<TMP_Text>();
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height, section);
            }
        }

        // Far more than anyone will try. Every one of them has to be somewhere, and no page may overflow.
        [UnityTest]
        public IEnumerator EveryRecipeOfTheThreeLines_IsOnSomePage_AndEachPageFits()
        {
            var bench = new Workbench();
            bench.Unlock("penny_cracker_2", "penny_cracker_3", "bombs", "rockets");
            var expected = new List<string>();
            for (var a = 1; a <= 3; a++)
            for (var b = 1; b <= 3; b++)
            for (var c = 1; c <= 3; c++)
                Approve(Recipe(a, b, c));

            var pigments = new[] { "pigment_red", "pigment_green", "pigment_blue" }
                .Select(id => (ChemicalSO)new Workbench(ShellKind.Capsule).Additive(id).Component).ToArray();
            foreach (var kind in new[] { ShellKind.Capsule, ShellKind.Rocket })
            {
                var line = new Workbench(kind);
                for (var stages = 1; stages <= (kind == ShellKind.Capsule ? 3 : 2); stages++)
                for (var code = 0; code < 40; code++)
                {
                    var mix = new[]
                    {
                        new ChemicalDose((ChemicalSO)line.Jar.Component, 2), new ChemicalDose(pigments[0], 1 + code % 4),
                        new ChemicalDose(pigments[1], 1 + code / 4 % 4), new ChemicalDose(pigments[2], 1 + code / 16)
                    };
                    Approve(new FireworkRecipe((ShellSO)line.Casing.Component, Enumerable.Repeat(mix, stages), (FuseSO)line.Fuse.Component));
                }
            }

            EventBus.Publish(new RecipeBookToggled());
            yield return null;
            var pages = Pager("Approved");
            Assert.Greater(pages.PageCount, 3);
            Assert.IsFalse(ButtonOf(pages, "Previous").interactable, "nothing before the first one");
            var label = GameObject.Find("Approved").GetComponent<TMP_Text>();
            var all = string.Empty;
            for (var page = 0; page < pages.PageCount; page++)
            {
                Assert.AreEqual(page, pages.Page);
                StringAssert.Contains($"{page + 1}/{pages.PageCount}", TextOf(pages, "Page"));
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height, $"page {page + 1}");
                all += label.text + "\n";
                Assert.AreEqual(page < pages.PageCount - 1, ButtonOf(pages, "Next").interactable);
                ButtonOf(pages, "Next").onClick.Invoke();
                yield return null;
            }

            StringAssert.DoesNotContain(" más", all);
            foreach (var name in new[] { "Fosforito triple", "Bomba (1", "Bomba doble", "Bomba triple", "Cañita tranqui", "Cañita de lluvia" })
                StringAssert.Contains(name, all);
            // The same colours can be in several lines, so what is compared is how many times each mix is there.
            foreach (var mix in expected.GroupBy(text => text))
                Assert.GreaterOrEqual(CountOf(mix.Key, all), mix.Count(), mix.Key);

            for (var i = 0; i < pages.PageCount; i++) ButtonOf(pages, "Previous").onClick.Invoke();
            Assert.AreEqual(0, pages.Page);

            void Approve(FireworkRecipe recipe)
            {
                expected.Add(GameTextSO.FormatApprovedMix(recipe));
                EventBus.Publish(new RecipeApproved(recipe));
            }
        }

        [UnityTest]
        public IEnumerator Guides_TurnTheirOwnPages_AndTellAboutTheStand()
        {
            EventBus.Publish(new RecipeBookToggled());
            yield return null;
            var guides = Pager("Guides");
            var label = GameObject.Find("Guides").GetComponent<TMP_Text>();
            Assert.AreEqual(3, guides.PageCount);
            StringAssert.Contains("Reacción en cadena", label.text);
            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height);
            ButtonOf(guides, "Next").onClick.Invoke();
            yield return null;
            StringAssert.Contains("Bomba clásica", label.text);
            StringAssert.Contains("Cañita tranqui", label.text);
            StringAssert.Contains("Banco 3", label.text);
            StringAssert.Contains("soporte", label.text);
            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height);
            ButtonOf(guides, "Next").onClick.Invoke();
            yield return null;
            StringAssert.Contains("Volcán de color", label.text);
            StringAssert.Contains("Banco 4", label.text);
            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height);
            Assert.IsFalse(Piece(Pager("Approved"), "Pager").gameObject.activeSelf, "a single page needs no buttons");
        }

        private static PagedText Pager(string section) =>
            GameObject.Find($"{section} Page").GetComponent<PagedText>();

        private static Button ButtonOf(PagedText paged, string name) => Piece(paged, name).GetComponent<Button>();

        private static string TextOf(PagedText paged, string name) => Piece(paged, name).GetComponentInChildren<TMP_Text>().text;

        private static Transform Piece(PagedText paged, string name) =>
            paged.GetComponentsInChildren<Transform>(true).First(piece => piece.name == name);

        private static int CountOf(string mix, string text) =>
            Regex.Matches(text, $@"(?<=^|  ·  ){Regex.Escape(mix)}(?=  ·  |$)", RegexOptions.Multiline).Count;

        private static FireworkRecipe Recipe(params int[] doses)
        {
            var parts = Object.FindObjectsByType<CraftPart>();
            var shell = (ShellSO)System.Array.Find(parts, p => p.Component is ShellSO { Kind: ShellKind.Tube }).Component;
            var powder = (ChemicalSO)System.Array.Find(parts, p => p.Component is ChemicalSO { Explodes: true }).Component;
            var fuse = (FuseSO)System.Array.Find(parts, p => p.Component is FuseSO).Component;
            return new FireworkRecipe(shell, doses.Select(count => new[] { new ChemicalDose(powder, count) }), fuse);
        }
    }
}
