using System.Collections;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Workshop;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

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

        private static FireworkRecipe Recipe(params int[] doses)
        {
            var parts = Object.FindObjectsByType<CraftPart>();
            var shell = (ShellSO)System.Array.Find(parts, p => p.Component is ShellSO).Component;
            var powder = (ChemicalSO)System.Array.Find(parts, p => p.Component is ChemicalSO).Component;
            var fuse = (FuseSO)System.Array.Find(parts, p => p.Component is FuseSO).Component;
            return new FireworkRecipe(shell, doses.Select(count => new[] { new ChemicalDose(powder, count) }), fuse);
        }
    }
}
