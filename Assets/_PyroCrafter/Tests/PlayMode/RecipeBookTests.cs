using System.Collections;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Workshop;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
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
            yield return SceneManager.LoadSceneAsync("Neighborhood");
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
            for (var i = 0; i < 2; i++) EventBus.Publish(new RecipeApproved(Recipe(doses: 3)));

            var text = GameObject.Find("Approved").GetComponent<TMP_Text>().text;
            StringAssert.Contains("3 dosis de pólvora negra", text);
            Assert.AreEqual(text.IndexOf("3 dosis"), text.LastIndexOf("3 dosis"), "listed once");
            yield return null;
        }

        [UnityTest]
        public IEnumerator EveryPhase1Recipe_FitsOnThePage()
        {
            for (var doses = 1; doses <= 3; doses++) EventBus.Publish(new RecipeApproved(Recipe(doses)));
            EventBus.Publish(new RecipeBookToggled());
            yield return null;

            foreach (var section in new[] { "Guides", "Approved" })
            {
                var label = GameObject.Find(section).GetComponent<TMP_Text>();
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height, section);
            }
        }

        private static FireworkRecipe Recipe(int doses)
        {
            var parts = Object.FindObjectsByType<CraftPart>();
            var shell = (ShellSO)System.Array.Find(parts, p => p.Component is ShellSO).Component;
            var powder = (ChemicalSO)System.Array.Find(parts, p => p.Component is ChemicalSO).Component;
            var fuse = (FuseSO)System.Array.Find(parts, p => p.Component is FuseSO).Component;
            return new FireworkRecipe(shell, new[] { new ChemicalDose(powder, doses) }, fuse);
        }
    }
}
