using System.Collections;
using System.Collections.Generic;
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

namespace PyroCrafter.Tests
{
    /// <summary>Fireworks with several chambers: unlocking, building, throwing, bouncing and getting paid.</summary>
    public sealed class ChamberTests
    {
        private const float Speed = 3f;

        private static readonly Vector3 Yard = new(0f, 0.03f, -11f);

        private readonly List<FireworkTested> _tests = new();
        private readonly List<string> _notices = new();
        private readonly List<string> _readouts = new();
        private Workbench _bench;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _tests.Clear();
            _notices.Clear();
            _readouts.Clear();
            yield return TestScene.LoadNewGame();
            yield return Settle();
            EventBus.Subscribe<FireworkTested>(_tests.Add);
            EventBus.Subscribe<NoticeRaised>(OnNotice);
            EventBus.Subscribe<CraftReadoutChanged>(OnReadout);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            EventBus.Unsubscribe<FireworkTested>(_tests.Add);
            EventBus.Unsubscribe<NoticeRaised>(OnNotice);
            EventBus.Unsubscribe<CraftReadoutChanged>(OnReadout);
        }

        [UnityTest]
        public IEnumerator WholeLoop_LevelUp_Unlock_Restock_BuildDouble_Throw_Approve_Repeat_Sell_SaveAndReload()
        {
            Time.timeScale = Speed;
            // Two different single recipes are enough for the first point.
            for (var doses = 1; doses <= 2; doses++)
            {
                var single = _bench.Craft(doses);
                single.PlaceOn(Yard, Quaternion.identity);
                single.Ignite();
                yield return WaitForTests(doses);
            }

            AssertProgress(level: 2, xp: 20, points: 1, money: 6m);

            Assert.AreEqual(InteractionKind.Blocked, _bench.Separator.GetInteraction(null).Kind);
            StringAssert.Contains("Fosforito doble", _bench.Separator.GetInteraction(null).Label);
            Object.FindAnyObjectByType<ShopComputer>().Interact(null);
            Assert.IsFalse(Button("Restock Shop/SeparatorPack/Buy").interactable);
            Button("Restock Shop/Close").onClick.Invoke();

            EventBus.Publish(new SkillTreeToggled(true));
            yield return null;
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
            Button("penny_cracker_2").onClick.Invoke();
            Assert.AreEqual("Desbloqueado", GameObject.Find("penny_cracker_2/Status").GetComponent<TMP_Text>().text);
            Assert.AreEqual("Cuesta 2 puntos", GameObject.Find("penny_cracker_3/Status").GetComponent<TMP_Text>().text);
            Button("Skill Tree/Close").onClick.Invoke();
            Assert.IsNull(GameObject.Find("Skill Tree"));
            AssertProgress(level: 2, xp: 20, points: 0, money: 6m);

            for (var i = 0; i < 10; i++) _bench.Session.Stock.TryTake(_bench.Separator.Component);
            Assert.AreEqual(InteractionKind.Blocked, _bench.Separator.GetInteraction(null).Kind, "none left");
            Object.FindAnyObjectByType<ShopComputer>().Interact(null);
            Button("Restock Shop/SeparatorPack/Buy").onClick.Invoke();
            Button("Restock Shop/Close").onClick.Invoke();
            var box = Object.FindAnyObjectByType<DeliveryPoint>().Boxes.Single();
            box.Grab(_bench.Hand);
            Assert.IsTrue(_bench.Separator.Interact(box));
            Assert.AreEqual(10, _bench.Units(_bench.Separator));

            var first = _bench.Craft(1, 2);
            var second = _bench.Craft(1, 2);
            var third = _bench.Craft(1, 2);
            Assert.AreEqual(7, _bench.Units(_bench.Separator));
            Assert.AreEqual("penny_cracker|black_powder:1/black_powder:2|green_fuse", first.Recipe.RecipeSignature);
            StringAssert.Contains("fosforito doble (sin probar)", first.DisplayName);
            CollectionAssert.Contains(_readouts, "Cámara 1/2 · Carga: 1/3 · Pólvora negra x1");
            CollectionAssert.Contains(_readouts, "Cámara 2/2 · Carga: 2/3 · Pólvora negra x2");

            yield return LightInHandAndThrow(first);
            yield return WaitForTests(3);
            Assert.AreEqual(BurstPlace.TestYard, _tests[2].Place);
            // 34 x 5, and half of 11.
            AssertProgress(level: 3, xp: 30, points: 1, money: 6.5m);
            Assert.AreEqual(ProductStatus.ApprovedForSale, second.Status);

            yield return LightInHandAndThrow(second);
            yield return WaitForTests(4);
            AssertProgress(level: 3, xp: 64, points: 1, money: 12m);

            var stand = Object.FindAnyObjectByType<StandController>();
            stand.WelcomeCustomer();
            Assert.IsTrue(stand.Interact(third));
            AssertProgress(level: 3, xp: 73, points: 1, money: 23m);

            var kept = _bench.Craft(2, 0);
            kept.PlaceOn(Yard, Quaternion.identity);
            _bench.Load(3, 1);
            Object.FindAnyObjectByType<SaveService>().Save();
            yield return TestScene.Reload();
            yield return Settle();

            AssertProgress(level: 3, xp: 73, points: 1, money: 23m);
            Assert.AreEqual(2, _bench.Session.Skills.MaxChambers);
            Assert.AreEqual(5, _bench.Units(_bench.Separator));
            var restored = Object.FindAnyObjectByType<FireworkItem>();
            Assert.AreEqual((MixValidity.Empty, 1), (restored.Recipe.Validity, restored.Recipe.FailedChamber));
            Assert.AreEqual(1, _bench.Station.DoseCount, "back in the second chamber");
            Assert.IsNotNull(GameObject.Find("Open Tube/Separator"));
            _bench.Station.Interact(null);
            _bench.Use(_bench.Fuse);
            Assert.IsTrue(Object.FindObjectsByType<FireworkItem>()
                .Any(item => item.Recipe.RecipeSignature == "penny_cracker|black_powder:3/black_powder:1|green_fuse"));
        }

        [UnityTest]
        public IEnumerator Chambers_AreLimitedByTheSkill([Values(1, 2, 3)] int maxChambers)
        {
            if (maxChambers > 1) _bench.Unlock("penny_cracker_2");
            if (maxChambers > 2) _bench.Unlock("penny_cracker_3");
            _bench.Load(Enumerable.Repeat(1, maxChambers).ToArray());
            _bench.Separator.Grab(_bench.Hand);
            Assert.AreEqual(InteractionKind.Blocked, _bench.Station.GetInteraction(_bench.Separator).Kind);
            Assert.IsFalse(_bench.Station.Interact(_bench.Separator));
            Assert.AreEqual(maxChambers, _bench.Station.Chambers.Count);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Discarding_ReturnsSeparators_UnlessSealed([Values] bool isSealed)
        {
            _bench.Unlock("penny_cracker_2", "penny_cracker_3");
            _bench.Load(2, 0, 5);
            Assert.AreEqual((9, 13, 8), Stock);
            if (isSealed) _bench.Station.Interact(null);
            _bench.Station.Discard();
            Assert.AreEqual(isSealed ? (9, 20, 8) : (10, 20, 10), Stock);

            _bench.Load(1);
            Assert.AreEqual(1, _bench.Station.Chambers.Count, "nothing carried over");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Bursts_ComeOneByOne_AndMakeItJump()
        {
            _bench.Unlock("penny_cracker_2", "penny_cracker_3");
            var firework = _bench.Craft(1, 2, 3);
            firework.PlaceOn(Yard, Quaternion.identity);
            firework.Ignite();
            var flash = Object.FindAnyObjectByType<PyroEffect>().transform.Find("Flash").GetComponent<Light>();

            var burstTimes = new List<float>();
            var highest = 0f;
            var turned = 0f;
            var wasLit = false;
            for (var until = Time.time + 6f; _tests.Count == 0 && Time.time < until;)
            {
                yield return null;
                if (flash.enabled && !wasLit) burstTimes.Add(Time.time);
                wasLit = flash.enabled;
                if (firework == null) continue;
                highest = Mathf.Max(highest, firework.transform.position.y);
                turned = Mathf.Max(turned, Quaternion.Angle(Quaternion.identity, firework.transform.rotation));
            }

            Assert.AreEqual(3, burstTimes.Count);
            for (var i = 1; i < 3; i++) Assert.AreEqual(0.45f, burstTimes[i] - burstTimes[i - 1], 0.12f);
            Assert.Greater(highest, 0.3f, "jumped");
            Assert.Greater(turned, 20f, "spun");
            Assert.AreEqual(ProductStatus.ApprovedForSale, _bench.Session.Products.StatusOf(_tests.Single().Recipe));
        }

        [UnityTest]
        public IEnumerator ABadChamber_BreaksTheChain_AndPaysNothing([Values(0, 5)] int secondChamber)
        {
            Time.timeScale = Speed;
            _bench.Unlock("penny_cracker_2");
            var before = (_bench.Session.Progression.Level, _bench.Session.Progression.Xp);
            var firework = _bench.Craft(2, secondChamber);
            firework.PlaceOn(Yard, Quaternion.identity);
            _notices.Clear();
            firework.Ignite();
            yield return WaitForTests(1);
            StringAssert.StartsWith("Cámara 2: ", _notices.Single());
            Assert.AreEqual(before, (_bench.Session.Progression.Level, _bench.Session.Progression.Xp));
            Assert.AreEqual(0m, _bench.Session.Wallet.Money);
            Assert.AreEqual(ProductStatus.Untested, _bench.Session.Products.StatusOf(_tests[0].Recipe));
        }

        [UnityTest]
        public IEnumerator InTheHand_ItShakesAndWarns_WithoutRewardNorApproval()
        {
            _bench.Unlock("penny_cracker_2");
            var before = _bench.Session.Progression.Xp;
            var view = Camera.main.transform;
            var rest = view.localPosition;
            var firework = _bench.Craft(1, 1);
            _notices.Clear();
            _bench.Hand.position = Yard + Vector3.up;
            firework.Grab(_bench.Hand);
            Assert.IsTrue(firework.CanIgnite);
            firework.Ignite();

            var shook = 0f;
            for (var until = Time.time + 2.6f; Time.time < until;)
            {
                yield return null;
                shook = Mathf.Max(shook, Vector3.Distance(rest, view.localPosition));
            }

            Assert.AreEqual(BurstPlace.InHand, _tests.Single().Place, "the second chamber goes with the first");
            Assert.IsTrue(firework == null);
            // The player's head is at the desk, on the other side of the wall, but still within earshot.
            Assert.Greater(shook, 0f);
            StringAssert.Contains("mano", _notices.Single());
            Assert.AreEqual((before, 0m), (_bench.Session.Progression.Xp, _bench.Session.Wallet.Money));
            Assert.AreEqual(ProductStatus.Untested, _bench.Session.Products.StatusOf(_tests[0].Recipe));
        }

        [UnityTest]
        public IEnumerator Burning_CannotBeSold()
        {
            var approved = _bench.Craft(1);
            _bench.Session.Products.RecordTest(approved.Recipe);
            _bench.Hand.position = Yard + Vector3.up;
            approved.Grab(_bench.Hand);
            approved.Ignite();
            var stand = Object.FindAnyObjectByType<StandController>();
            stand.WelcomeCustomer();
            Assert.AreEqual(InteractionKind.Blocked, stand.GetInteraction(approved).Kind);
            Assert.IsFalse(stand.Interact(approved));
            Assert.AreEqual(0m, _bench.Session.Wallet.Money);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ThrownOutOfTheYard_DoesNotCount()
        {
            Time.timeScale = Speed;
            var firework = _bench.Craft(1);
            _bench.Hand.position = Yard + Vector3.up;
            firework.Grab(_bench.Hand);
            firework.Ignite();
            firework.Drop(new Vector3(12f, 0.1f, -11f), Quaternion.identity);
            yield return WaitForTests(1);
            Assert.AreEqual(BurstPlace.Elsewhere, _tests[0].Place);
            Assert.AreEqual((0, 0m), (_bench.Session.Progression.Xp, _bench.Session.Wallet.Money));
        }

        [UnityTest]
        public IEnumerator Thrown_NeverGoesThroughFloorsOrWalls()
        {
            var starts = new[]
            {
                (From: new Vector3(0f, 1.4f, -11f), Way: Vector3.down),
                (From: new Vector3(0f, 0.3f, -11f), Way: new Vector3(0.1f, -1f, 0f)),
                (From: new Vector3(9.6f, 1f, -11f), Way: Vector3.right),
                (From: new Vector3(0f, 1f, -19.7f), Way: Vector3.back),
                (From: new Vector3(0f, 1f, -3f), Way: Vector3.forward),
                (From: new Vector3(0f, 1.4f, 0f), Way: new Vector3(1f, -0.4f, 0f)),
                (From: new Vector3(0f, 2.5f, 0f), Way: Vector3.up)
            };
            var firework = _bench.Craft(1);
            foreach (var (from, way) in starts)
            {
                firework.Throw(from, Quaternion.identity, way.normalized * 8f);
                Assert.AreEqual(GameLayers.Interactable, firework.gameObject.layer, "can be picked up again");
                for (var until = Time.time + 1.5f; Time.time < until;)
                {
                    yield return new WaitForFixedUpdate();
                    var at = firework.transform.position;
                    // A hard landing sinks it for a single physics step, but never deeper than its own half.
                    Assert.Greater(at.y, -0.045f, $"through the floor from {from}");
                    if (from.z < -2.5f)
                        Assert.IsTrue(Mathf.Abs(at.x) < 10f && at.z > -20f && at.z < -2.4f, $"out of the yard from {from}: {at}");
                    else Assert.IsTrue(Mathf.Abs(at.x) < 3f && at.y < 2.8f, $"out of the room from {from}: {at}");
                }

                Assert.Greater(firework.transform.position.y, 0f, $"it ends up resting on the floor from {from}");
            }
        }

        [UnityTest]
        public IEnumerator QuickHands_HalvesTheHoldTime()
        {
            _bench.Use(_bench.Cardboard);
            Assert.AreEqual(0.5f, _bench.Station.GetInteraction(null).HoldSeconds, 1e-4f);
            _bench.Unlock("quick_hands");
            Assert.AreEqual(0.25f, _bench.Station.GetInteraction(null).HoldSeconds, 1e-4f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SkillTree_ShowsEveryNode_WithoutOverlaps()
        {
            EventBus.Publish(new SkillTreeToggled(true));
            yield return new WaitForSeconds(0.4f);
            var panel = WorldRect(GameObject.Find("Skill Tree"));
            var branch = GameObject.Find("Branch 1");
            Assert.AreEqual("Productos / Taller", branch.GetComponent<TMP_Text>().text);
            Assert.Greater(branch.transform.GetSiblingIndex(), GameObject.Find("Branch 1 Back").transform.GetSiblingIndex(), "behind its badge");
            var nodes = Object.FindObjectsByType<Button>().Where(button => button.transform.parent.name == "Nodes").ToArray();
            Assert.AreEqual(13, nodes.Length);
            Assert.AreEqual(4, nodes.Count(node => node.GetComponentsInChildren<TMP_Text>().Any(label => label.text == "Próximamente")));
            for (var i = 0; i < nodes.Length; i++)
            {
                var rect = WorldRect(nodes[i].gameObject);
                Assert.IsTrue(panel.Contains(rect.min) && panel.Contains(rect.max), $"{nodes[i].name} is off the page");
                for (var j = i + 1; j < nodes.Length; j++)
                    Assert.IsFalse(rect.Overlaps(WorldRect(nodes[j].gameObject)), $"{nodes[i].name} covers {nodes[j].name}");
                foreach (var label in nodes[i].GetComponentsInChildren<TMP_Text>())
                    Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width, $"'{label.text}' does not fit");
            }
        }

        [UnityTest]
        public IEnumerator BurningAndBuilding_DoNotAllocatePerFrame()
        {
            _bench.Unlock("penny_cracker_2");
            var firework = _bench.Craft(1, 1);
            _bench.Load(1, 1);
            AllocationAssert.IsFree(() => _bench.Station.GetInteraction(_bench.Separator), "aiming with a separator");
            _bench.Hand.position = Yard + Vector3.up;
            firework.Grab(_bench.Hand);
            AllocationAssert.IsFree(() => _ = firework.CanIgnite, "holding it in the yard");
            firework.PlaceOn(Yard, Quaternion.identity);
            firework.Ignite();
            // Between the first burst and the second one.
            yield return new WaitForSeconds(2.2f);
            Assert.IsEmpty(_tests);
            AllocationAssert.UpdateIsFree(Object.FindAnyObjectByType<PyroEffect>());
        }

        private (int, int, int) Stock => (_bench.Units(_bench.Cardboard), _bench.Units(_bench.Jar), _bench.Units(_bench.Separator));

        private IEnumerator Settle()
        {
            yield return null;
            Object.FindAnyObjectByType<PedestrianAgent>().enabled = false;
            _bench = new Workbench();
        }

        private IEnumerator LightInHandAndThrow(FireworkItem firework)
        {
            _bench.Hand.position = Yard + new Vector3(0f, 1.4f, 2f);
            firework.Grab(_bench.Hand);
            var lighter = Object.FindAnyObjectByType<Lighter>();
            lighter.Light(firework);
            Assert.IsFalse(firework.IsLit, "not before there is a flame");
            Assert.IsNotNull(GameObject.Find("Lighter/Visual"));
            for (var until = Time.time + 1f; !firework.IsLit && Time.time < until;) yield return null;
            Assert.IsTrue(firework.IsLit);
            firework.Throw(_bench.Hand.position, Quaternion.identity, new Vector3(0f, 1f, -4f));
            Assert.AreEqual(GameLayers.Default, firework.gameObject.layer, "nobody picks up a burning fuse");
        }

        private IEnumerator WaitForTests(int count)
        {
            for (var until = Time.time + 6f; _tests.Count < count && Time.time < until;) yield return null;
            Assert.AreEqual(count, _tests.Count, "fireworks that went off");
            yield return null;
        }

        private void AssertProgress(int level, int xp, int points, decimal money)
        {
            var progress = _bench.Session.Progression;
            Assert.AreEqual((level, xp, points, money), (progress.Level, progress.Xp, progress.SkillPoints, _bench.Session.Wallet.Money));
            Assert.AreEqual($"Nivel {level}", GameObject.Find("Progress/Level").GetComponent<TMP_Text>().text);
        }

        private static Button Button(string path) => GameObject.Find(path).GetComponent<Button>();

        private static Rect WorldRect(GameObject target)
        {
            var corners = new Vector3[4];
            ((RectTransform)target.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private void OnNotice(NoticeRaised notice) => _notices.Add(notice.Text);

        private void OnReadout(CraftReadoutChanged change) => _readouts.Add(change.Text);
    }
}
