using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.NPC;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Save;
using PyroCrafter.Workshop;
using PyroCrafter.World;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PyroCrafter.Tests
{
    /// <summary>Running out, ordering online, carrying the box to the desk, and finding it all again after saving.</summary>
    public sealed class RestockTests
    {
        private GameSession _session;
        private AssemblyStation _station;
        private DayNightCycleManager _cycle;
        private DeliveryPoint _delivery;
        private CraftPart _cardboard, _jar, _fuse;
        private Transform _hand;
        private string _notice, _prompt;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            EventBus.Subscribe<NoticeRaised>(OnNotice);
            EventBus.Subscribe<InteractionPromptChanged>(OnPrompt);
            yield return TestScene.LoadNewGame();
            yield return FindEverything();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            EventBus.Unsubscribe<NoticeRaised>(OnNotice);
            EventBus.Unsubscribe<InteractionPromptChanged>(OnPrompt);
        }

        [UnityTest]
        public IEnumerator WholeLoop_Buy_Carry_Refill_Craft_Sell_SaveAndReload()
        {
            _session.Wallet.AddMoney(20);
            Take(_jar, 20);

            UseComputer();
            Click("BlackPowderPack/Buy");
            Assert.AreEqual(10, _session.Wallet.Money);
            Click("Close");
            Assert.IsNull(GameObject.Find("Restock Shop"));

            yield return new WaitForSeconds(0.5f);
            var box = _delivery.Boxes.Single();
            Assert.Less(Vector3.Distance(box.transform.position, new Vector3(1.55f, 0f, 2.6f)), 1.6f, "by the front door");
            Assert.That(box.GetComponentsInChildren<TMP_Text>().Select(label => label.text), Has.All.EqualTo("Pólvora negra\nx20"));

            box.Grab(_hand);
            Assert.IsTrue(_jar.Interact(box), "used up");
            Assert.AreEqual(20, Units(_jar));
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(box == null, "gone once empty");

            var firework = Craft(doses: 2);
            Assert.AreEqual((9, 18, 9), (Units(_cardboard), Units(_jar), Units(_fuse)));
            EventBus.Publish(new FireworkTested(firework.Recipe, Vector3.zero));
            Object.FindAnyObjectByType<PedestrianAgent>().enabled = false;
            var stand = Object.FindAnyObjectByType<StandController>();
            stand.WelcomeCustomer();
            firework.Grab(_hand);
            Assert.IsTrue(stand.Interact(firework));
            Assert.AreEqual(20.5m, _session.Wallet.Money, "half its price for the test, and all of it for the sale");

            // Something left at the door, so boxes are covered too.
            Buy("FusePack");
            yield return new WaitForSeconds(0.5f);
            var left = _delivery.Boxes.Single().transform.position;
            _cycle.SkipToNight();
            Object.FindAnyObjectByType<SaveService>().Save();
            StringAssert.Contains("guardada", _notice);

            yield return TestScene.Reload();
            yield return FindEverything();
            Assert.AreEqual((15.5m, 74), (_session.Wallet.Money, _session.Progression.Xp));
            Assert.AreEqual((9, 18, 9), (Units(_cardboard), Units(_jar), Units(_fuse)));
            Assert.AreEqual(21.5f, _cycle.Clock.Hour, 0.1f);
            Assert.IsFalse(_cycle.IsDay);
            Assert.AreEqual(ProductStatus.ApprovedForSale, Craft(doses: 2).Status, "still approved");
            StringAssert.Contains("$15,50", GameObject.Find("Wallet").GetComponentInChildren<TMP_Text>().text);
            EventBus.Publish(new RecipeBookToggled());
            StringAssert.Contains("dosis de pólvora negra</b>\n2", GameObject.Find("Approved").GetComponent<TMP_Text>().text);

            yield return new WaitForSeconds(0.5f);
            var restored = _delivery.Boxes.Single();
            Assert.AreEqual((_fuse.Component, 10), (restored.Component, restored.Units));
            Assert.Less(Vector3.Distance(left, restored.transform.position), 0.05f);
        }

        [UnityTest]
        public IEnumerator EmptySupply_CannotBeTaken_AndSaysWhereToGetMore()
        {
            yield return AimAt(_jar);
            StringAssert.Contains("pólvora negra (20/20)", _prompt);
            Take(_jar, 6);
            yield return AimAt(_jar);
            StringAssert.Contains("(14/20)", _prompt);
            Take(_jar, 14);
            yield return AimAt(_jar);
            StringAssert.Contains("Sin pólvora negra", _prompt);
            StringAssert.Contains("PC", _prompt);
            Assert.AreEqual(InteractionKind.Blocked, _jar.GetInteraction(null).Kind);
        }

        [UnityTest]
        public IEnumerator LastDose_LeavesAnEmptyJarInHand_ThatPoursNothing()
        {
            Take(_jar, 19);
            Use(_cardboard);
            _station.Interact(null);
            Use(_jar);
            Assert.AreEqual(1, _station.DoseCount);
            Assert.AreEqual(InteractionKind.Blocked, _station.GetInteraction(_jar).Kind);
            Assert.IsFalse(_station.Interact(_jar));
            Assert.AreEqual(1, _station.DoseCount);
            Assert.AreEqual(InteractionKind.Hold, _station.GetInteraction(null).Kind, "what is loaded can still be finished");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Discarding_GivesBackThePowder_AndTheCardboardUnlessSealed([Values] bool isSealed)
        {
            Use(_cardboard);
            _station.Interact(null);
            Use(_jar);
            Use(_jar);
            if (isSealed) _station.Interact(null);
            Assert.AreEqual((9, 18), (Units(_cardboard), Units(_jar)));

            _station.Discard();
            Assert.AreEqual((isSealed ? 9 : 10, 20), (Units(_cardboard), Units(_jar)));
            yield return null;
        }

        [UnityTest]
        public IEnumerator WrongBox_WarnsAndChangesNothing_AndAFullSupplyRefuses()
        {
            var box = _delivery.Place(_fuse.Component, 10, Vector3.up, Quaternion.identity);
            box.Grab(_hand);
            Take(_jar, 5);
            Assert.IsFalse(_jar.Interact(box));
            StringAssert.Contains("mecha corta", _notice);
            Assert.AreEqual((15, 10), (Units(_jar), box.Units));

            Assert.AreEqual(InteractionKind.Blocked, _fuse.GetInteraction(box).Kind, "already full");
            Take(_fuse, 4);
            Assert.IsFalse(_fuse.Interact(box), "keeps the rest");
            Assert.AreEqual((10, 6), (Units(_fuse), box.Units));
            StringAssert.Contains("x6", box.DisplayName);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EmergencyPack_IsOfferedOnce_UntilItsBoxesAreUsed()
        {
            UseComputer();
            Assert.IsNull(GameObject.Find("Emergency Pack"), "nothing is missing");
            Click("Close");

            Take(_cardboard, 10);
            UseComputer();
            Click("Emergency Pack");
            Assert.AreEqual(3, _delivery.Boxes.Count);
            Assert.IsTrue(_delivery.Boxes.All(box => box.Units == 2));
            Assert.IsNull(GameObject.Find("Emergency Pack"), "the cardboard is already at the door");
            Assert.AreEqual(0, _session.Wallet.Money);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ManyOrders_PileUpWithoutOverlapping()
        {
            _session.Wallet.AddMoney(100);
            for (var i = 0; i < 12; i++) Buy("FusePack");
            yield return new WaitForSeconds(1.5f);
            var spots = _delivery.Boxes.Select(box => box.transform.position).ToArray();
            Assert.AreEqual(12, spots.Length);
            for (var i = 0; i < spots.Length; i++)
            {
                Assert.Greater(spots[i].x, 2.2f, "keeps the path clear");
                for (var j = i + 1; j < spots.Length; j++) Assert.Greater(Vector3.Distance(spots[i], spots[j]), 0.15f);
            }
        }

        [UnityTest]
        public IEnumerator Shop_FreesTheMouse_AndStopsThePlayerFromActing()
        {
            yield return AimAt(_jar);
            Assert.IsNotEmpty(_prompt);
            UseComputer();
            yield return null;
            Assert.IsEmpty(_prompt);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
            Assert.AreEqual(1f, Time.timeScale, "the street does not wait");

            Click("CardboardPack/Buy");
            StringAssert.Contains("No te alcanza", _notice);
            Assert.IsEmpty(_delivery.Boxes);

            Click("Close");
            yield return null;
            yield return null;
            Assert.IsNotEmpty(_prompt);
        }

        [UnityTest]
        public IEnumerator Sleeping_And_ANewDay_SaveByThemselves()
        {
            var bed = Object.FindAnyObjectByType<TimeSkipPoint>();
            bed.Interact(null);
            yield return null;
            Assert.IsFalse(HasSave, "skipping to the night is not sleeping");
            bed.Interact(null);
            yield return null;
            Assert.IsTrue(HasSave, "slept");

            File.Delete(SavePath);
            _cycle.Clock.SkipTo(23.99f);
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(HasSave, "midnight");
        }

        [UnityTest]
        public IEnumerator FinishedFireworks_ComeBackWhereTheyWere_WithTheirRecipe()
        {
            var doses = new[] { 2, 0, 5 };
            var spots = new[] { new Vector3(0f, 0.06f, -11f), new Vector3(1f, 0.06f, -11f), new Vector3(-0.5f, 0.06f, 0f) };
            for (var i = 0; i < doses.Length; i++) Craft(doses[i]).PlaceOn(spots[i], Quaternion.Euler(0f, 40f, 0f));
            EventBus.Publish(new FireworkTested(Fireworks().Single(f => f.Recipe.TotalDoses == 2).Recipe, Vector3.zero));

            var burning = Craft(doses: 1);
            burning.PlaceOn(new Vector3(2f, 0.06f, -11f), Quaternion.identity);
            burning.Ignite();
            Assert.IsTrue(burning.IsLit);

            yield return new WaitForSeconds(0.5f);
            Object.FindAnyObjectByType<SaveService>().Save();
            yield return TestScene.Reload();
            yield return FindEverything();
            yield return new WaitForSeconds(0.5f);

            var restored = Fireworks();
            Assert.AreEqual(3, restored.Length, "all but the one that was burning");
            var validities = new[] { MixValidity.Valid, MixValidity.Empty, MixValidity.Overloaded };
            for (var i = 0; i < doses.Length; i++)
            {
                var firework = restored.Single(f => f.Recipe.TotalDoses == doses[i]);
                Assert.AreEqual(validities[i], firework.Recipe.Validity);
                Assert.AreEqual(i == 0 ? ProductStatus.ApprovedForSale : ProductStatus.Untested, firework.Status);
                var offset = firework.transform.position - spots[i];
                Assert.Less(new Vector2(offset.x, offset.z).magnitude, 0.05f);
                Assert.Less(Mathf.Abs(offset.y), 0.1f, "still standing on the floor");
                Assert.Less(Quaternion.Angle(Quaternion.Euler(0f, 40f, 0f), firework.transform.rotation), 3f);
            }

            var good = restored.Single(f => f.Recipe.TotalDoses == 2);
            Assert.IsTrue(good.CanIgnite, "can be lit like any other");
        }

        [UnityTest]
        public IEnumerator HalfBuiltFirework_IsStillOnTheStation(
            [Values(AssemblyStep.Flat, AssemblyStep.Open, AssemblyStep.Sealed)] AssemblyStep step)
        {
            Use(_cardboard);
            if (step >= AssemblyStep.Open)
            {
                _station.Interact(null);
                Use(_jar);
                Use(_jar);
            }

            if (step == AssemblyStep.Sealed) _station.Interact(null);
            Object.FindAnyObjectByType<SaveService>().Save();
            yield return TestScene.Reload();
            yield return FindEverything();

            Assert.AreEqual(step, _station.Step);
            var shown = step switch
            {
                AssemblyStep.Flat => "Flat Cardboard",
                AssemblyStep.Open => "Open Tube",
                _ => "Sealed Tube"
            };
            foreach (var look in new[] { "Flat Cardboard", "Open Tube", "Sealed Tube" })
                Assert.AreEqual(look == shown, GameObject.Find(look) != null, look);
            Assert.AreEqual(step == AssemblyStep.Open, GameObject.Find("Open Tube/Powder") != null, "powder on top");

            if (step == AssemblyStep.Flat)
            {
                _station.Interact(null);
                Use(_jar);
                Use(_jar);
            }

            if (step != AssemblyStep.Sealed) _station.Interact(null);
            Use(_fuse);
            Assert.AreEqual("penny_cracker|black_powder:2|green_fuse", Fireworks().Single().Recipe.RecipeSignature);
            Assert.AreEqual((9, 18, 9), (Units(_cardboard), Units(_jar), Units(_fuse)), "nothing paid twice");
        }

        [UnityTest]
        public IEnumerator EmergencyPack_WaitsWhileThereIsSomethingToSell()
        {
            var firework = Craft(doses: 1);
            Take(_cardboard, 9);
            var shop = Object.FindAnyObjectByType<SupplyShop>();
            Assert.IsTrue(shop.IsEmergencyPackAvailable, "an untested one cannot be sold");

            EventBus.Publish(new FireworkTested(firework.Recipe, Vector3.zero));
            Assert.IsFalse(shop.IsEmergencyPackAvailable, "sell that one first");

            Object.Destroy(firework.gameObject);
            yield return null;
            Assert.IsTrue(shop.IsEmergencyPackAvailable);
        }

        [UnityTest]
        public IEnumerator NewGame_ForgetsEverything()
        {
            _session.Wallet.AddMoney(50);
            Take(_jar, 7);
            Object.FindAnyObjectByType<SaveService>().Save();
            EventBus.Publish(new NewGameRequested());
            yield return null;
            yield return FindEverything();
            Assert.IsFalse(HasSave);
            Assert.AreEqual((0m, 20), (_session.Wallet.Money, Units(_jar)));
        }

        [UnityTest]
        public IEnumerator DamagedSave_StartsANewGame()
        {
            Directory.CreateDirectory(SaveService.Folder);
            File.WriteAllText(SavePath, "{ broken");
            yield return TestScene.Reload();
            yield return FindEverything();
            Assert.AreEqual((0m, 20), (_session.Wallet.Money, Units(_jar)));
            Assert.AreEqual(1, _cycle.Clock.Day);
        }

        [UnityTest]
        public IEnumerator AimingAtSupplies_DoesNotAllocate()
        {
            var box = _delivery.Place(_fuse.Component, 10, Vector3.up, Quaternion.identity);
            AllocationAssert.IsFree(() => _jar.GetInteraction(null), "aiming at the jar");
            AllocationAssert.IsFree(() => _jar.GetInteraction(box), "aiming with a box");
            Take(_jar, 20);
            AllocationAssert.IsFree(() => _jar.GetInteraction(null), "aiming at the empty jar");
            yield return null;
        }

        private static string SavePath => Path.Combine(SaveService.Folder, SaveFile.FileName);

        private static bool HasSave => File.Exists(SavePath);

        private IEnumerator FindEverything()
        {
            yield return null;
            _session = Object.FindAnyObjectByType<GameSession>();
            _station = Object.FindAnyObjectByType<AssemblyStation>();
            _cycle = Object.FindAnyObjectByType<DayNightCycleManager>();
            _delivery = Object.FindAnyObjectByType<DeliveryPoint>();
            var parts = Object.FindObjectsByType<CraftPart>();
            _cardboard = parts.Single(p => p.Component is ShellSO);
            _jar = parts.Single(p => p.Component is ChemicalSO);
            _fuse = parts.Single(p => p.Component is FuseSO);
            _hand = new GameObject("Hand").transform;
        }

        private static IEnumerator AimAt(CraftPart part) =>
            PlayerView.LookFrom(part.transform.position + new Vector3(0f, 0.8f, -0.8f), part.transform.position);

        private int Units(CraftPart part) => _session.Stock.UnitsOf(part.Component);

        private void Take(CraftPart part, int units)
        {
            for (var i = 0; i < units; i++) Assert.IsTrue(_session.Stock.TryTake(part.Component));
        }

        private void Use(CraftPart part)
        {
            part.Grab(_hand);
            _station.Interact(part);
        }

        private FireworkItem Craft(int doses)
        {
            var before = Fireworks();
            Use(_cardboard);
            _station.Interact(null);
            for (var i = 0; i < doses; i++) Use(_jar);
            _station.Interact(null);
            Use(_fuse);
            return Fireworks().Except(before).Single();
        }

        private static FireworkItem[] Fireworks() => Object.FindObjectsByType<FireworkItem>();

        private static void UseComputer() => Object.FindAnyObjectByType<ShopComputer>().Interact(null);

        private static void Buy(string pack)
        {
            UseComputer();
            Click($"{pack}/Buy");
            Click("Close");
        }

        // Inactive buttons are not found, just like the player could not press them.
        private static void Click(string path) =>
            GameObject.Find($"Restock Shop/{path}").GetComponent<Button>().onClick.Invoke();

        private void OnNotice(NoticeRaised notice) => _notice = notice.Text;

        private void OnPrompt(InteractionPromptChanged change) => _prompt = change.Text;
    }
}
