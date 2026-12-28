using System.Collections;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.NPC;
using PyroCrafter.Pyrotechnics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace PyroCrafter.Tests
{
    /// <summary>Real key presses, for the rules that live between the keyboard and the hand.</summary>
    public sealed class PlayerInputTests
    {
        private static readonly Vector3 Yard = new(0f, 0.03f, -11f);

        private Keyboard _keyboard;
        private Mouse _mouse;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
        private bool _runInBackground;
        private Workbench _bench;
        private string _prompt;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // The Editor may be behind other windows while the tests run.
            var settings = InputSystem.settings;
            (_background, _editorBehavior, _runInBackground) =
                (settings.backgroundBehavior, settings.editorInputBehaviorInPlayMode, Application.runInBackground);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Application.runInBackground = true;

            yield return TestScene.LoadNewGame();
            yield return null;
            _keyboard = InputSystem.AddDevice<Keyboard>("Test Keyboard");
            _mouse = InputSystem.AddDevice<Mouse>("Test Mouse");
            Object.FindAnyObjectByType<PedestrianAgent>().enabled = false;
            _bench = new Workbench();
            _prompt = string.Empty;
            EventBus.Subscribe<InteractionPromptChanged>(OnPrompt);
        }

        [TearDown]
        public void TearDown()
        {
            EventBus.Unsubscribe<InteractionPromptChanged>(OnPrompt);
            Time.timeScale = 1f;
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_mouse);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
            Application.runInBackground = _runInBackground;
        }

        [UnityTest]
        public IEnumerator Grab_Light_AndThrow()
        {
            var firework = _bench.Craft(1);
            yield return TakeInTheYard(firework);
            StringAssert.Contains("[F] Encender", _prompt);
            StringAssert.Contains("Lanzar", _prompt);

            yield return Press(Key.F);
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(firework.IsLit);
            Assert.IsTrue(firework.IsHeld);
            StringAssert.DoesNotContain("Encender", _prompt);

            yield return RightClick();
            Assert.IsFalse(firework.IsHeld);
            StringAssert.DoesNotContain("Lanzar", _prompt);
            var start = firework.transform.position;
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(Vector3.Distance(start, firework.transform.position), 0.8f, "flying");
        }

        [UnityTest]
        public IEnumerator BlowingUpInTheHand_LeavesItEmpty()
        {
            var firework = _bench.Craft(1);
            yield return TakeInTheYard(firework);
            yield return Press(Key.F);
            yield return new WaitForSeconds(2.6f);
            Assert.IsTrue(firework == null);
            Assert.IsEmpty(_prompt);

            yield return RightClick();
            var next = _bench.Craft(2);
            yield return TakeInTheYard(next);
            Assert.IsTrue(next.IsHeld, "the hand still works");
        }

        [UnityTest]
        public IEnumerator ThrownAtTheFeet_StaysOnTheGround()
        {
            var firework = _bench.Craft(1);
            yield return TakeInTheYard(firework);
            var body = Camera.main.GetComponentInParent<CharacterController>();
            body.enabled = true;
            PlayerView.LookAt(body.transform.position + new Vector3(0f, 0f, -0.05f));
            yield return null;
            yield return RightClick();
            yield return new WaitForSeconds(1.5f);
            Assert.IsFalse(firework.IsHeld);
            Assert.Greater(firework.transform.position.y, 0f);
            Assert.Less(Vector3.Distance(firework.transform.position, body.transform.position), 5f);
        }

        [UnityTest]
        public IEnumerator ThrowingBeforeTheFlame_DoesNotLightIt()
        {
            var firework = _bench.Craft(1);
            yield return TakeInTheYard(firework);
            yield return Press(Key.F);
            yield return RightClick();
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(firework.IsLit);
        }

        [UnityTest]
        public IEnumerator Tab_OpensTheTree_StopsThePlayer_AndDoesNotGetInTheWayOfOtherKeys()
        {
            var body = Camera.main.GetComponentInParent<CharacterController>().transform;
            yield return new WaitForSeconds(0.3f);
            yield return Press(Key.Tab);
            Assert.IsNotNull(GameObject.Find("Skill Tree"));
            Assert.AreEqual(1f, Time.timeScale);
            var at = body.position;
            yield return Press(Key.W, 0.3f);
            Assert.Less(Vector3.Distance(at, body.position), 0.01f);

            yield return Press(Key.R);
            Assert.IsNotNull(GameObject.Find("Recipe Book"));
            yield return Press(Key.R);
            Assert.IsNull(GameObject.Find("Recipe Book"));
            yield return Press(Key.F5);
            StringAssert.Contains("guardada", GameObject.Find("Notice").GetComponentInChildren<TMPro.TMP_Text>().text);

            yield return Press(Key.Escape);
            Assert.IsNull(GameObject.Find("Skill Tree"));
            Assert.IsNull(GameObject.Find("Pause Menu"), "one press, one screen");

            yield return Press(Key.Escape);
            Assert.IsNotNull(GameObject.Find("Pause Menu"));
            yield return Press(Key.Tab);
            Assert.IsNull(GameObject.Find("Skill Tree"), "not over the pause");
            yield return Press(Key.Escape);

            yield return Press(Key.Tab);
            yield return Press(Key.Tab);
            Assert.IsNull(GameObject.Find("Skill Tree"));
            yield return Press(Key.W, 0.3f);
            Assert.Greater(Vector3.Distance(at, body.position), 0.3f, "walks again");
        }

        private IEnumerator TakeInTheYard(FireworkItem firework)
        {
            firework.PlaceOn(Yard, Quaternion.identity);
            yield return new WaitForSeconds(0.2f);
            yield return PlayerView.LookFrom(firework.transform.position + new Vector3(0f, 1.2f, 1.2f), firework.transform.position);
            yield return Press(Key.E);
            Assert.IsTrue(firework.IsHeld);
            PlayerView.LookAt(Yard + new Vector3(0f, 1f, -6f));
            yield return null;
            yield return null;
        }

        private IEnumerator Press(Key key, float seconds = 0f)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            if (seconds > 0f) yield return new WaitForSeconds(seconds);
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        private IEnumerator RightClick()
        {
            InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Right));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState());
            yield return null;
            yield return null;
        }

        private void OnPrompt(InteractionPromptChanged change) => _prompt = change.Text;
    }
}
