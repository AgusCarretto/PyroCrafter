using System.Collections;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Workshop;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PyroCrafter.Tests
{
    /// <summary>How far the player can use things, and that walls still get in the way.</summary>
    public sealed class PlayerReachTests
    {
        private string _prompt;
        private Transform _jar;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _prompt = string.Empty;
            EventBus.Subscribe<InteractionPromptChanged>(OnPrompt);
            yield return SceneManager.LoadSceneAsync("Neighborhood");
            yield return null;
            _jar = Object.FindObjectsByType<CraftPart>().Single(part => part.Component is ChemicalSO).transform;
        }

        [TearDown]
        public void TearDown() => EventBus.Unsubscribe<InteractionPromptChanged>(OnPrompt);

        [UnityTest]
        public IEnumerator Desk_CanBeUsedFromAStepBack_ButNotFromAcrossTheRoom()
        {
            yield return PlayerView.LookFrom(_jar.position + new Vector3(0f, 1f, -2.7f), _jar.position);
            StringAssert.Contains("Agarrar", _prompt);

            yield return PlayerView.LookFrom(_jar.position + new Vector3(0f, 1f, -3.6f), _jar.position);
            Assert.IsEmpty(_prompt);
        }

        [UnityTest]
        public IEnumerator Walls_BlockTheReach()
        {
            // From the front garden, under the window: well within reach, but behind the wall.
            var eye = new Vector3(_jar.position.x, 0.6f, 3.6f);
            Assert.Less(Vector3.Distance(eye, _jar.position), 2f);
            yield return PlayerView.LookFrom(eye, _jar.position);
            Assert.IsEmpty(_prompt);
        }

        private void OnPrompt(InteractionPromptChanged change) => _prompt = change.Text;
    }

    /// <summary>Puts the player's eyes somewhere, with walking and gravity out of the way.</summary>
    internal static class PlayerView
    {
        public static IEnumerator LookFrom(Vector3 eye, Vector3 target)
        {
            var view = Camera.main.transform;
            var body = view.GetComponentInParent<CharacterController>();
            body.GetComponent<World.FirstPersonController>().enabled = false;
            body.enabled = false;
            body.transform.position += eye - view.position;
            LookAt(target);
            // One frame to aim and publish the prompt, and another so the test always runs after it.
            yield return null;
            yield return null;
        }

        public static void LookAt(Vector3 target) => Camera.main.transform.LookAt(target);
    }
}
