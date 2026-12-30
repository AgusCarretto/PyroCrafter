using System.Collections;
using System.Collections.Generic;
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

namespace PyroCrafter.Tests
{
    /// <summary>The fourth line: from the skill to the shelf, and the jet it pours in the yard.</summary>
    public sealed class FountainLineTests
    {
        private static readonly Vector3 Yard = new(0f, 0.05f, -8f);

        private readonly List<FireworkTested> _tests = new();
        private readonly List<FireworkRewarded> _rewards = new();
        private readonly List<SaleCompleted> _sales = new();
        private readonly List<string> _notices = new();
        private Workbench _desk;
        private Workbench _bench;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _tests.Clear();
            _rewards.Clear();
            _sales.Clear();
            _notices.Clear();
            yield return TestScene.LoadNewGame();
            yield return Settle();
            EventBus.Subscribe<FireworkTested>(_tests.Add);
            EventBus.Subscribe<FireworkRewarded>(_rewards.Add);
            EventBus.Subscribe<SaleCompleted>(_sales.Add);
            EventBus.Subscribe<NoticeRaised>(OnNotice);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            EventBus.Unsubscribe<FireworkTested>(_tests.Add);
            EventBus.Unsubscribe<FireworkRewarded>(_rewards.Add);
            EventBus.Unsubscribe<SaleCompleted>(_sales.Add);
            EventBus.Unsubscribe<NoticeRaised>(OnNotice);
        }

        [UnityTest]
        public IEnumerator WholeLoop_Uncover_Restock_Build_Pour_Approve_Sell_SaveAndReload()
        {
            Assert.IsTrue(IsThere("Garage/Bench 4 Cover") && !IsThere("Garage/Bench 4"));
            Open();
            Assert.IsTrue(IsThere("Garage/Bench 4"));
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(IsThere("Garage/Bench 4 Cover"), "taken off");
            _desk.Unlock("quick_hands", "shelves", "seller");

            var session = _bench.Session;
            while (session.Stock.TryTake(_bench.Casing.Component)) { }
            session.Wallet.AddMoney(200m);
            Object.FindAnyObjectByType<ShopComputer>().Interact(null);
            Button("Restock Shop/FountainConePack/Buy").onClick.Invoke();
            Button("Restock Shop/Close").onClick.Invoke();
            var box = Object.FindAnyObjectByType<DeliveryPoint>().Boxes.Single();
            box.Grab(_bench.Hand);
            Assert.IsTrue(_bench.Casing.Interact(box));
            Assert.AreEqual(10, _bench.Units(_bench.Casing));

            Time.timeScale = 2f;
            var spare = new List<FireworkItem>();
            foreach (var (mix, name) in new[] { ("PP", "volcán"), ("PPAA", "volcán de color") })
            {
                var volcano = _bench.Craft(mix);
                spare.Add(_bench.Craft(mix));
                Assert.AreEqual($"{name} (sin probar)", volcano.DisplayName);
                var money = session.Wallet.Money;
                yield return Pour(volcano);
                var reward = _rewards[^1];
                Assert.IsTrue(reward.IsFirstApproval);
                Assert.AreEqual(volcano.Recipe.SalePrice / 2m, reward.Money, "half of its price");
                Assert.AreEqual(money + reward.Money, session.Wallet.Money);
                Assert.AreEqual($"{name} (aprobado)", spare[^1].DisplayName);
                // The first one pays five times what the next ones do.
                yield return Pour(_bench.Craft(mix));
                Assert.IsFalse(_rewards[^1].IsFirstApproval);
                Assert.AreEqual(reward.Xp, _rewards[^1].Xp * 5);
                Assert.AreEqual(reward.Money, _rewards[^1].Money);
            }

            var shelf = Object.FindAnyObjectByType<StandShelves>().Shelves[0];
            foreach (var volcano in spare) Assert.IsTrue(shelf.Interact(volcano));
            var counter = Object.FindAnyObjectByType<StandController>();
            counter.WelcomeCustomer();
            counter.Tick(2.3f);
            counter.Tick(0.3f);
            Assert.AreEqual(1, _sales.Count, "the seller charges for them too");
            yield return null;

            // One on the shelf, one in the hand, one in the yard, and another half made.
            var onShelf = Object.FindAnyObjectByType<StandShelves>().GetComponentsInChildren<FireworkItem>().Single().Recipe.RecipeSignature;
            Assert.IsTrue(Object.FindAnyObjectByType<PlayerInteractor>().TryHold(_bench.Craft("PR")));
            _bench.Craft("PV").PlaceOn(Yard, Quaternion.identity);
            _bench.Load("PRA");
            var left = _bench.Units(_bench.Casing);
            Object.FindAnyObjectByType<SaveService>().Save();
            Time.timeScale = 1f;
            yield return TestScene.Reload();
            yield return Settle();

            Assert.IsTrue(IsThere("Garage/Bench 4") && !IsThere("Garage/Bench 4 Cover"));
            _bench = new Workbench(ShellKind.Fountain);
            Assert.AreEqual(left, _bench.Units(_bench.Casing));
            Assert.AreEqual(onShelf, Object.FindAnyObjectByType<StandShelves>().GetComponentsInChildren<FireworkItem>().Single().Recipe.RecipeSignature);
            Assert.AreEqual("volcán de color (sin probar)", Object.FindAnyObjectByType<PlayerInteractor>().Held.Single().DisplayName);
            Assert.AreEqual(1, Object.FindObjectsByType<FireworkItem>().Count(item => Vector3.Distance(item.transform.position, Yard) < 0.2f));
            Assert.AreEqual((AssemblyStep.Open, 3), (_bench.Station.Step, _bench.Station.DoseCount));
            _bench.Station.Interact(null);
            _bench.Use(_bench.Fuse);
        }

        [UnityTest]
        public IEnumerator OnlyFromTheGround_NeverFromTheHandNorThrown()
        {
            Open();
            var volcano = _bench.Craft("PR");
            _bench.Hand.position = Yard + Vector3.up;
            volcano.Grab(_bench.Hand);
            Assert.IsFalse(volcano.CanThrow || volcano.CanIgnite);
            StringAssert.Contains("piso", volcano.RefusalToThrow);
            volcano.Ignite();
            Assert.AreEqual(volcano.RefusalToThrow, _notices.Last());
            StringAssert.Contains("[F]", _notices.Last());
            Assert.IsFalse(volcano.IsLit);

            volcano.PlaceOn(new Vector3(0f, 0.2f, 1f), Quaternion.identity);
            volcano.Ignite();
            Assert.AreEqual("Solo se enciende en el patio", _notices.Last());
            volcano.PlaceOn(Yard, Quaternion.Euler(90f, 0f, 0f));
            Assert.IsFalse(volcano.CanIgnite, "lying down");
            volcano.PlaceOn(Yard, Quaternion.identity);
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(volcano.CanIgnite, $"fell over: {volcano.transform.up}");
            Assert.IsFalse(Object.FindAnyObjectByType<LaunchStand>().TryPut(volcano), "that one is for rockets");
        }

        [UnityTest]
        public IEnumerator Jet_WakesUp_Peaks_AndDies_InItsOwnColor()
        {
            Open();
            var volcano = _bench.Craft("PPAA");
            volcano.PlaceOn(Yard, Quaternion.identity);
            var at = volcano.transform.position;
            volcano.Ignite();
            var effect = Object.FindAnyObjectByType<PyroEffect>();
            var jet = effect.GetComponent<FountainJet>();
            var column = effect.transform.Find("Jet").GetComponent<ParticleSystem>();
            for (var until = Time.time + 4f; !column.isEmitting && Time.time < until;) yield return null;
            Assert.IsTrue(column.isEmitting);
            var started = Time.time;
            var light = effect.GetComponentInChildren<Light>();
            Assert.AreEqual(LightShadows.None, light.shadows);
            Assert.Greater(light.color.b, light.color.r, "blue");
            Assert.Less(jet.Power, 0.25f, "low at first");
            var (peak, brightest, highest) = (0f, 0f, 0f);
            var sparks = new ParticleSystem.Particle[400];
            while (_tests.Count == 0 && Time.time < started + 7f)
            {
                peak = Mathf.Max(peak, jet.Power);
                brightest = Mathf.Max(brightest, light.intensity);
                for (var i = column.GetParticles(sparks) - 1; i >= 0; i--) highest = Mathf.Max(highest, sparks[i].position.y);
                yield return null;
            }

            Assert.That(Time.time - started, Is.InRange(4f, 5.2f), "seconds");
            Assert.Greater(peak, 0.95f);
            Assert.Greater(brightest, 3f);
            Assert.That(highest, Is.InRange(1.5f, 3.2f), "metres");
            Assert.AreEqual(BurstPlace.TestYard, _tests[0].Place);
            Assert.Less(Vector3.Distance(at, _tests[0].Position), 0.2f, "it did not move");
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(light.enabled);
            yield return new WaitForSeconds(2f);
            Assert.IsNull(Object.FindAnyObjectByType<PyroEffect>(), "back in the pool");
        }

        [UnityTest]
        public IEnumerator BadLoads_FailLikeAnyOther()
        {
            Open();
            Time.timeScale = 3f;
            foreach (var mix in new[] { "RR", "PPPPPP" })
            {
                var volcano = _bench.Craft(mix);
                Assert.AreNotEqual(MixValidity.Valid, volcano.Recipe.Validity);
                yield return Pour(volcano);
            }

            Assert.IsEmpty(_rewards);
            Assert.IsEmpty(_bench.Session.Products.ApprovedSignatures);
        }

        [UnityTest]
        public IEnumerator Bench_IsReachedOnFoot_ItsSignsFit_AndTheCarrierGetsThere()
        {
            Open();
            _desk.Unlock("quick_hands", "shelves", "seller", "maker", "logistics");
            var body = Camera.main.GetComponentInParent<CharacterController>();
            body.GetComponent<FirstPersonController>().enabled = false;
            Object.FindAnyObjectByType<GarageDoor>().Interact(null);
            yield return new WaitForSeconds(0.9f);
            body.enabled = false;
            body.transform.position = new Vector3(-2.3f, 0.06f, 0.75f);
            body.enabled = true;
            foreach (var target in new[] { new Vector3(-4.65f, 0f, 0.6f), new Vector3(-7.1f, 0f, 0.3f), new Vector3(-7.1f, 0f, -0.05f) })
            {
                for (var until = Time.time + 6f; Flat(target - body.transform.position).magnitude > 0.08f && Time.time < until;)
                {
                    body.Move(Vector3.ClampMagnitude(Flat(target - body.transform.position), 1f).normalized * (3f * Time.deltaTime) + Vector3.down * 0.02f);
                    yield return null;
                }

                Assert.Less(Flat(target - body.transform.position).magnitude, 0.15f, $"on the way to {target}");
            }

            Assert.Less(Vector3.Distance(Camera.main.transform.position, _bench.Station.transform.position), 2f);
            foreach (var label in GameObject.Find("Garage/Bench 4").GetComponentsInChildren<TMP_Text>(true).Where(label => label.textWrappingMode == TextWrappingModes.NoWrap))
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width, $"'{label.text}' does not fit");
            var pieces = GameObject.Find("Garage/Bench 4/Details").GetComponentsInChildren<MeshRenderer>().Where(piece => !piece.GetComponent<TMP_Text>()).ToArray();
            Assert.Greater(pieces.Count(piece => piece.isPartOfStaticBatch), 0.8f * pieces.Length);

            for (var i = 0; i < 10; i++) _bench.Session.Stock.TryTake(_bench.Casing.Component);
            Object.FindAnyObjectByType<DeliveryPoint>().Place(_bench.Casing.Component, 10);
            Time.timeScale = 3f;
            for (var until = Time.time + 70f; _bench.Units(_bench.Casing) < 10 && Time.time < until;) yield return null;
            Assert.AreEqual(10, _bench.Units(_bench.Casing), "brought by the carrier");

            static Vector3 Flat(Vector3 way) => new(way.x, 0f, way.z);
        }

        // A real file from before the volcanoes, opened by the game itself.
        [UnityTest]
        public IEnumerator VersionSix_OpensWithEverything_AndTheNewBenchCovered()
        {
            _desk.Unlock("penny_cracker_2", "penny_cracker_3", "bombs", "rockets");
            _desk.Craft(1).PlaceOn(Yard, Quaternion.identity);
            Object.FindAnyObjectByType<SaveService>().Save();
            var path = Path.Combine(SaveService.Folder, "save.json");
            var now = $"\"version\": {SaveData.CurrentVersion}";
            var text = File.ReadAllText(path);
            if (!text.Contains(now)) now = now.Replace(" ", string.Empty);
            StringAssert.Contains(now, text);
            File.WriteAllText(path, text.Replace(now, "\"version\": 6"));
            yield return TestScene.Reload();
            yield return Settle();
            Assert.AreEqual(1, Object.FindObjectsByType<FireworkItem>().Length);
            Assert.IsTrue(IsThere("Garage/Bench 3") && IsThere("Garage/Bench 4 Cover") && !IsThere("Garage/Bench 4"));
            _desk.Unlock("fountains");
            _bench = new Workbench(ShellKind.Fountain);
            Assert.AreEqual(10, _bench.Units(_bench.Casing), "its supplies were never touched");
            Object.FindAnyObjectByType<SaveService>().Save();
            StringAssert.Contains(SaveData.CurrentVersion.ToString(), File.ReadAllText(path).Substring(0, 40));
        }

        [UnityTest]
        public IEnumerator JetAndBench_DoNotAllocatePerFrame()
        {
            Open();
            var volcano = _bench.Craft("PPR");
            _bench.Load("P");
            _bench.Jar.Grab(_bench.Hand);
            AllocationAssert.IsFree(() => _bench.Station.GetInteraction(_bench.Jar), "aiming with powder");
            volcano.PlaceOn(Yard, Quaternion.identity);
            volcano.Ignite();
            var effect = Object.FindAnyObjectByType<PyroEffect>();
            var jet = effect.GetComponent<FountainJet>();
            for (var until = Time.time + 6f; jet.Power < 0.5f && Time.time < until;) yield return null;
            Assert.Greater(jet.Power, 0.5f);
            AllocationAssert.UpdateIsFree(effect);
        }

        private void Open()
        {
            _desk.Unlock("penny_cracker_2", "penny_cracker_3", "bombs", "fountains");
            _bench = new Workbench(ShellKind.Fountain);
        }

        private IEnumerator Pour(FireworkItem volcano)
        {
            var count = _tests.Count + 1;
            volcano.PlaceOn(Yard, Quaternion.identity);
            yield return new WaitForSeconds(0.2f);
            volcano.Ignite();
            Assert.IsTrue(volcano.IsLit);
            for (var until = Time.time + 10f; _tests.Count < count && Time.time < until;) yield return null;
            Assert.AreEqual(count, _tests.Count, "it ended");
            yield return null;
        }

        private IEnumerator Settle()
        {
            yield return null;
            Object.FindAnyObjectByType<PedestrianAgent>().enabled = false;
            _desk = new Workbench();
        }

        private static bool IsThere(string path) => GameObject.Find(path) is { activeInHierarchy: true };

        private static Button Button(string path) => GameObject.Find(path).GetComponent<Button>();

        private void OnNotice(NoticeRaised notice) => _notices.Add(notice.Text);
    }
}
