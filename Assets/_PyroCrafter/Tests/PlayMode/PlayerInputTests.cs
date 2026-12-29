using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.NPC;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.UI;
using PyroCrafter.Workshop;
using PyroCrafter.World;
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
        public IEnumerator Rocket_IsNeitherLitNorThrownFromTheHand_OnlyFromTheStand()
        {
            _bench.Unlock("penny_cracker_2", "penny_cracker_3", "bombs", "rockets");
            var rocket = new Workbench(ShellKind.Rocket).Craft("PR");
            var notices = new List<string>();
            void Note(NoticeRaised notice) => notices.Add(notice.Text);
            EventBus.Subscribe<NoticeRaised>(Note);
            try
            {
                yield return TakeInTheYard(rocket);
                StringAssert.DoesNotContain("Encender", _prompt);
                StringAssert.DoesNotContain("Lanzar", _prompt);
                yield return Press(Key.F);
                yield return new WaitForSeconds(0.4f);
                yield return RightClick();
                Assert.IsTrue(rocket.IsHeld);
                Assert.IsFalse(rocket.IsLit);
                Assert.AreEqual(2, notices.Count);
                foreach (var notice in notices) StringAssert.Contains("soporte", notice);
            }
            finally
            {
                EventBus.Unsubscribe<NoticeRaised>(Note);
            }

            var stand = Object.FindAnyObjectByType<LaunchStand>();
            var top = stand.transform.position + new Vector3(0f, 0.3f, 0f);
            yield return PlayerView.LookFrom(top + new Vector3(0f, 1.1f, 1.3f), top);
            StringAssert.Contains("] Colocar en el soporte", _prompt);
            yield return Press(Key.E);
            Assert.AreSame(rocket, stand.Rocket);
            // Still aiming at the stand, not at the rocket, which is much thinner.
            StringAssert.Contains("[F] Encender", _prompt);
            yield return Press(Key.F);
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(rocket.IsLit);
        }

        [UnityTest]
        public IEnumerator Book_TurnsEachSideWithItsOwnKeys()
        {
            yield return Press(Key.R);
            var (guides, approved) = (Pages("Guides"), Pages("Approved"));
            var bench = new Workbench();
            for (var a = 1; a <= 3; a++)
            for (var b = 1; b <= 3; b++)
            for (var c = 1; c <= 3; c++)
            for (var kind = 0; kind < 6; kind++)
                EventBus.Publish(new RecipeApproved(Stack(bench, Enumerable.Repeat(new[] { a, b, c }, 1 + kind).SelectMany(doses => doses))));
            Assert.Greater(approved.PageCount, 1);

            yield return Press(Key.Digit2);
            Assert.AreEqual((1, 0), (guides.Page, approved.Page));
            yield return Press(Key.Digit4);
            Assert.AreEqual((1, 1), (guides.Page, approved.Page));
            yield return Press(Key.Digit1);
            yield return Press(Key.Digit1);
            Assert.AreEqual((0, 1), (guides.Page, approved.Page));
            yield return Press(Key.Digit3);
            Assert.AreEqual((0, 0), (guides.Page, approved.Page));

            yield return Press(Key.R);
            yield return Press(Key.Digit2);
            Assert.AreEqual(0, guides.Page, "closed, it does not listen");

            static PagedText Pages(string section) => GameObject.Find($"{section} Page").GetComponent<PagedText>();
        }

        private static FireworkRecipe Stack(Workbench bench, IEnumerable<int> doses) => new((ShellSO)bench.Casing.Component,
            doses.Select(count => new[] { new ChemicalDose((ChemicalSO)bench.Jar.Component, count) }), (FuseSO)bench.Fuse.Component);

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

        [UnityTest]
        public IEnumerator Hand_HoldsOneTwoThenThree()
        {
            Assert.IsNull(GameObject.Find("Hand Readout"), "hidden while empty");
            var row = PutInARow(4);
            yield return new WaitForSeconds(0.3f);

            for (var capacity = 1; capacity <= 3; capacity++)
            {
                if (capacity == 2) _bench.Unlock("quick_hands", "carry_more");
                if (capacity == 3) _bench.Unlock("carry_three");
                yield return Aim(row[capacity - 1]);
                yield return Press(Key.E);
                Assert.AreEqual(capacity, Hand.Held.Count);
                Assert.AreSame(row[capacity - 1], Hand.Held[^1], "the last one is in front");
                Assert.AreEqual($"En mano: {capacity}/{capacity}", Readout);

                // One more does not fit: E puts down the one in front, like it always did with a full hand.
                yield return Aim(row[capacity]);
                StringAssert.DoesNotContain("Agarrar", _prompt);
            }

            var spots = Hand.Held.Select(item => ((FireworkItem)item).transform.position).ToArray();
            for (var i = 0; i < spots.Length; i++)
            for (var j = i + 1; j < spots.Length; j++)
                Assert.Greater(Vector3.Distance(spots[i], spots[j]), 0.05f, "side by side");
            foreach (var spot in spots)
            {
                var onScreen = Camera.main.WorldToViewportPoint(spot);
                Assert.IsTrue(onScreen is { x: > 0f and < 1f, y: > 0f and < 1f, z: > 0f }, $"off the screen: {onScreen}");
            }

            AllocationAssert.UpdateIsFree(Hand);
        }

        [UnityTest]
        public IEnumerator Drop_LetsGoOfTheFrontOne_AndTheNextTakesItsPlace()
        {
            yield return FillTheHand(3);
            var (first, second, third) = ((FireworkItem)Hand.Held[0], (FireworkItem)Hand.Held[1], (FireworkItem)Hand.Held[2]);
            var front = third.transform.position;
            yield return Press(Key.G);
            Assert.IsFalse(third.IsHeld);
            Assert.IsTrue(first.IsHeld && second.IsHeld);
            Assert.AreEqual("En mano: 2/3", Readout);
            yield return new WaitForSeconds(0.4f);
            Assert.Less(Vector3.Distance(front, second.transform.position), 0.02f);
            yield return new WaitForSeconds(1f);
            Assert.Greater(third.transform.position.y, 0f, "on the ground, not under it");

            yield return Press(Key.G);
            yield return Press(Key.G);
            Assert.IsEmpty(Hand.Held);
            Assert.IsNull(GameObject.Find("Hand Readout"));
            yield return Press(Key.G);
            Assert.AreEqual(4, Object.FindObjectsByType<FireworkItem>().Length, "none lost, none twice");
        }

        [UnityTest]
        public IEnumerator LightingAndThrowing_OnlyUseTheFrontOne()
        {
            yield return FillTheHand(3);
            var items = Hand.Held.Cast<FireworkItem>().ToArray();
            yield return Press(Key.F);
            yield return new WaitForSeconds(0.4f);
            CollectionAssert.AreEqual(new[] { false, false, true }, items.Select(item => item.IsLit));

            yield return RightClick();
            CollectionAssert.AreEqual(new[] { true, true, false }, items.Select(item => item.IsHeld));
            CollectionAssert.AreEqual(items.Take(2), Hand.Held);
            yield return new WaitForSeconds(0.4f);
            Assert.IsFalse(items[1].IsLit, "the flame does not pass on");
        }

        [UnityTest]
        public IEnumerator BlowingUpInTheHand_KeepsTheOthers()
        {
            yield return FillTheHand(2);
            var items = Hand.Held.Cast<FireworkItem>().ToArray();
            yield return Press(Key.F);
            yield return new WaitForSeconds(2.6f);
            Assert.IsTrue(items[1] == null);
            Assert.AreSame(items[0], Hand.Held.Single());
            Assert.IsFalse(items[0].IsLit);
            Assert.AreEqual("En mano: 1/2", Readout);
        }

        [UnityTest]
        public IEnumerator Maker_ChangesRecipeWithAPress_AndPausesWhenHeld()
        {
            _bench.Unlock("seller", "maker", "quick_hands", "carry_more");
            var maker = Object.FindAnyObjectByType<MakerAgent>();
            var chest = maker.transform.position + new Vector3(0f, 1.25f, 0f);
            var eye = new Vector3(-1.5f, 1.65f, 0.9f);
            yield return PlayerView.LookFrom(eye, chest);
            Assert.AreEqual("Armador:  primero aprobá un fosforito en el patio", _prompt);
            yield return Press(Key.E);

            var simple = Approve(1);
            yield return null;
            StringAssert.StartsWith("Armador:  fosforito (1)  ·  Fabricando", _prompt);
            StringAssert.EndsWith("[Mantené E / Clic] Pausar", _prompt);
            StringAssert.DoesNotContain("Cambiar", _prompt, "there is nothing to change to");
            var strong = Approve(3);
            yield return null;
            StringAssert.StartsWith("Armador:  fosforito (3)  ·  Fabricando", _prompt);
            StringAssert.Contains("[E / Clic] Cambiar receta", _prompt);

            yield return Press(Key.E);
            Assert.AreEqual(simple.RecipeSignature, maker.Work.Recipe.RecipeSignature, _prompt);
            Assert.IsFalse(maker.Work.IsPaused);
            StringAssert.Contains("(1)", _prompt);
            yield return Press(Key.E, 0.7f);
            Assert.AreEqual((simple, true), (maker.Work.Recipe, maker.Work.IsPaused));
            StringAssert.Contains("Pausado", _prompt);
            StringAssert.Contains("Reanudar", _prompt);
            yield return Press(Key.E, 0.7f);
            Assert.IsFalse(maker.Work.IsPaused);

            // What is on the tray can be picked up one after the other.
            for (var i = 0; i < 2; i++) Assert.IsTrue(maker.Tray.TryPut(_bench.Station.Create(strong)));
            for (var i = 0; i < 2; i++)
            {
                var item = maker.Tray.ItemAt(i);
                yield return PlayerView.LookFrom(item.transform.position + new Vector3(0.35f, 0.75f, -0.6f), item.transform.position);
                StringAssert.Contains("Agarrar fosforito", _prompt);
                yield return Press(Key.E);
                Assert.AreSame(item, Hand.Held[^1]);
            }

            var plate = maker.Tray.transform.position + new Vector3(0f, 0.005f, -0.12f);
            yield return PlayerView.LookFrom(plate + new Vector3(0.3f, 0.8f, -0.4f), plate);
            StringAssert.StartsWith("Acá el Armador", _prompt);

            FireworkRecipe Approve(int doses)
            {
                var recipe = new FireworkRecipe((ShellSO)_bench.Casing.Component, new[] { new ChemicalDose((ChemicalSO)_bench.Jar.Component, doses) },
                    (FuseSO)_bench.Fuse.Component);
                EventBus.Publish(new FireworkTested(recipe, Vector3.zero));
                return recipe;
            }
        }

        [UnityTest]
        public IEnumerator Boxes_NeverShareTheHand()
        {
            _bench.Unlock("quick_hands", "carry_more", "carry_three");
            var delivery = Object.FindAnyObjectByType<DeliveryPoint>();
            var box = delivery.Place(_bench.Jar.Component, 5, Yard + new Vector3(1f, 0.2f, 0f), Quaternion.identity);
            var firework = PutInARow(1)[0];
            yield return new WaitForSeconds(0.5f);

            Assert.IsTrue(Hand.TryHold(box));
            Assert.IsFalse(Hand.TryHold(firework), "a firework on top of a box");
            Assert.IsNull(GameObject.Find("Hand Readout"), "it counts fireworks");
            yield return Press(Key.G);
            Assert.IsEmpty(Hand.Held);
            yield return null;

            Assert.IsTrue(Hand.TryHold(firework));
            Assert.IsFalse(Hand.TryHold(box), "a box on top of a firework");
            Assert.IsFalse(box.IsHeld);
            Assert.AreSame(firework, Hand.Held.Single());
        }

        [UnityTest]
        public IEnumerator Shelf_IsFilledFromTheFront_AndEmptiedWithTheHandFree()
        {
            _bench.Unlock("quick_hands", "carry_more", "shelves");
            var shelf = Object.FindAnyObjectByType<StandShelves>().Shelves[0];
            var (back, front) = (_bench.Make(1), _bench.Make(2));
            Hand.TryHold(back);
            Hand.TryHold(front);
            var board = shelf.transform.position + new Vector3(0f, 0.95f, 0f);
            yield return PlayerView.LookFrom(board + new Vector3(0f, 0.7f, -1.4f), board);
            StringAssert.Contains("Exhibir", _prompt);
            yield return Press(Key.E);
            Assert.AreSame(front, shelf.ItemAt(0));
            Assert.AreSame(back, Hand.Held.Single());
            yield return Press(Key.E);
            Assert.AreSame(back, shelf.ItemAt(1));
            Assert.IsEmpty(Hand.Held);

            yield return new WaitForSeconds(0.3f);
            yield return Aim(front);
            StringAssert.Contains("Agarrar", _prompt);
            yield return Press(Key.E);
            Assert.AreSame(front, Hand.Held.Single());
            Assert.IsNull(shelf.ItemAt(0));
            Assert.AreSame(back, shelf.ItemAt(1));
        }

        [UnityTest]
        public IEnumerator Selling_TakesOnlyTheFrontOne()
        {
            _bench.Unlock("quick_hands", "carry_more");
            var (back, front) = (_bench.Make(1), _bench.Make(2));
            Hand.TryHold(back);
            Hand.TryHold(front);
            var stand = Object.FindAnyObjectByType<StandController>();
            stand.WelcomeCustomer();
            var counter = stand.transform.position + new Vector3(0.4f, 0.9f, -0.2f);
            yield return PlayerView.LookFrom(counter + new Vector3(0f, 0.7f, -1.2f), counter);
            yield return Press(Key.E);
            Assert.IsFalse(stand.HasCustomer);
            Assert.AreEqual(front.Recipe.SalePrice, _bench.Session.Wallet.Money);
            Assert.AreSame(back, Hand.Held.Single());
        }

        private static PlayerInteractor Hand => Object.FindAnyObjectByType<PlayerInteractor>();

        private static string Readout => GameObject.Find("Hand Readout").GetComponentInChildren<TMPro.TMP_Text>().text;

        // The yard is where they can be lit.
        private FireworkItem[] PutInARow(int count)
        {
            var row = new FireworkItem[count];
            for (var i = 0; i < count; i++)
            {
                row[i] = _bench.Make(1);
                row[i].PlaceOn(Yard + Vector3.right * (0.5f * i), Quaternion.identity);
            }

            return row;
        }

        private IEnumerator FillTheHand(int count)
        {
            _bench.Unlock("quick_hands", "carry_more");
            if (count > 2) _bench.Unlock("carry_three");
            var row = PutInARow(count + 1);
            yield return new WaitForSeconds(0.2f);
            yield return PlayerView.LookFrom(Yard + new Vector3(0f, 1.5f, 1.2f), Yard + new Vector3(0f, 1.2f, -6f));
            for (var i = 0; i < count; i++) Assert.IsTrue(Hand.TryHold(row[i]));
            yield return new WaitForSeconds(0.3f);
        }

        private static IEnumerator Aim(FireworkItem item) =>
            PlayerView.LookFrom(item.transform.position + new Vector3(0f, 1.1f, 1.1f), item.transform.position);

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
