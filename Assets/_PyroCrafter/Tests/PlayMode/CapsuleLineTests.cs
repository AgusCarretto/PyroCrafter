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
    /// <summary>The second product line: the room it opens, its bench, its supplies and the light before each explosion.</summary>
    public sealed class CapsuleLineTests
    {
        private static readonly string[] FirstLine = { "penny_cracker_2", "penny_cracker_3" };
        private static readonly Vector3 Yard = new(0f, 0.05f, -11f);
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private readonly List<FireworkTested> _tests = new();
        private readonly List<FireworkRewarded> _rewards = new();
        private readonly List<string> _notices = new();
        private Workbench _desk;
        private Workbench _bench;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _tests.Clear();
            _rewards.Clear();
            _notices.Clear();
            yield return TestScene.LoadNewGame();
            yield return Settle();
            EventBus.Subscribe<FireworkTested>(_tests.Add);
            EventBus.Subscribe<FireworkRewarded>(_rewards.Add);
            EventBus.Subscribe<NoticeRaised>(OnNotice);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            EventBus.Unsubscribe<FireworkTested>(_tests.Add);
            EventBus.Unsubscribe<FireworkRewarded>(_rewards.Add);
            EventBus.Unsubscribe<NoticeRaised>(OnNotice);
        }

        [UnityTest]
        public IEnumerator WholeLoop_Unlock_Restock_Build_Throw_Approve_ShowSell_SaveAndReload()
        {
            _desk.Unlock(FirstLine);
            _desk.Unlock("quick_hands", "shelves");
            Assert.IsNotNull(GameObject.Find("Annex/Closed"));
            Assert.IsNull(GameObject.Find("Annex/Open"));
            Assert.AreEqual(1, Object.FindObjectsByType<AssemblyStation>().Length);
            var shop = Object.FindAnyObjectByType<ShopComputer>();
            _desk.Session.Wallet.AddMoney(55m);
            shop.Interact(null);
            Assert.IsFalse(Button("Restock Shop/CapsulePack/Buy").interactable, "still locked");
            Button("Restock Shop/Close").onClick.Invoke();

            // The same way the player does it.
            while (_desk.Session.Progression.SkillPoints < 2) _desk.Session.Progression.AddXp(100);
            EventBus.Publish(new SkillTreeToggled(true));
            yield return null;
            Assert.AreEqual("Desbloquear por 2 puntos", Status("bombs"));
            Button("bombs").onClick.Invoke();
            Assert.AreEqual("Desbloqueado", Status("bombs"));
            Button("Skill Tree/Close").onClick.Invoke();
            Assert.IsNull(GameObject.Find("Annex/Closed"));
            Assert.IsNotNull(GameObject.Find("Annex/Open/Bench 2"));
            Assert.IsNotNull(_desk.Station, "the first desk stays");
            yield return null;
            _bench = new Workbench(ShellKind.Capsule);

            var red = _bench.Additive("pigment_red");
            for (var i = 0; i < 10; i++)
            {
                _bench.Session.Stock.TryTake(_bench.Casing.Component);
                _bench.Session.Stock.TryTake(red.Component);
            }

            Assert.AreEqual(InteractionKind.Blocked, _bench.Casing.GetInteraction(null).Kind, "none left");
            shop.Interact(null);
            Button("Restock Shop/CapsulePack/Buy").onClick.Invoke();
            Button("Restock Shop/RedPigmentPack/Buy").onClick.Invoke();
            Button("Restock Shop/Close").onClick.Invoke();
            Assert.AreEqual(0m, _bench.Session.Wallet.Money);
            foreach (var box in Object.FindAnyObjectByType<DeliveryPoint>().Boxes.ToArray())
            {
                box.Grab(_bench.Hand);
                Assert.IsTrue((box.Component == red.Component ? red : _bench.Casing).Interact(box), box.Component.DisplayName);
            }

            Assert.AreEqual((10, 10), (_bench.Units(_bench.Casing), _bench.Units(red)));

            var first = _bench.Craft("PRRA");
            var second = _bench.Craft("PRRA");
            Assert.AreEqual("plastic_capsule|black_powder:1+pigment_blue:1+pigment_red:2|green_fuse", first.Recipe.RecipeSignature);
            Assert.AreEqual((8, 6), (_bench.Units(_bench.Casing), _bench.Units(red)));
            StringAssert.Contains("bomba (sin probar)", first.DisplayName);

            Time.timeScale = 2f;
            yield return LightInHandAndThrow(first);
            yield return WaitForTests(1);
            Assert.AreEqual(BurstPlace.TestYard, _tests[0].Place);
            Assert.AreEqual(ProductStatus.ApprovedForSale, second.Status);
            Assert.AreEqual(16m, _bench.Session.Wallet.Money, "half of its price");
            Assert.AreEqual((200, true), (_rewards.Single().Xp, _rewards.Single().IsFirstApproval), "five times what it is worth");

            var third = _bench.Craft("PRRA");
            Assert.AreEqual(ProductStatus.ApprovedForSale, third.Status);
            var shelves = Object.FindAnyObjectByType<StandShelves>();
            Assert.IsTrue(shelves.Shelves[0].Interact(second));
            Assert.IsTrue(shelves.Shelves[0].Interact(third));
            var stand = Object.FindAnyObjectByType<StandController>();
            stand.WelcomeCustomer();
            stand.Interact(null);
            Assert.AreEqual(48m, _bench.Session.Wallet.Money);
            yield return null;

            _bench.Load("PV");
            _desk.Load(2);
            Object.FindAnyObjectByType<SaveService>().Save();
            yield return TestScene.Reload();
            yield return Settle();
            Assert.IsNull(GameObject.Find("Annex/Closed"));
            _bench = new Workbench(ShellKind.Capsule);
            Assert.AreEqual((AssemblyStep.Open, 2), (_bench.Station.Step, _bench.Station.DoseCount));
            Assert.AreEqual((AssemblyStep.Open, 2), (_desk.Station.Step, _desk.Station.DoseCount));
            Assert.AreEqual((6, 4), (_bench.Units(_bench.Casing), _bench.Units(_bench.Additive("pigment_red"))));
            var shown = Object.FindAnyObjectByType<StandShelves>().GetComponentsInChildren<FireworkItem>().Single();
            Assert.AreEqual("plastic_capsule|black_powder:1+pigment_blue:1+pigment_red:2|green_fuse", shown.Recipe.RecipeSignature);
            Assert.AreEqual(ProductStatus.ApprovedForSale, shown.Status);
            _bench.Station.Interact(null);
            _bench.Use(_bench.Fuse);
            Assert.IsTrue(Object.FindObjectsByType<FireworkItem>()
                .Any(item => item.Recipe.RecipeSignature == "plastic_capsule|black_powder:1+pigment_green:1|green_fuse"));
        }

        [UnityTest]
        public IEnumerator EachStage_LightsTheTip_WithItsOwnColor_AndThenExplodes()
        {
            Open("bombs_2");
            var firework = _bench.Craft("PRR", "PAA");
            firework.PlaceOn(Yard, Quaternion.identity);
            firework.Ignite();
            var effect = Object.FindAnyObjectByType<PyroEffect>().transform;
            var flash = effect.Find("Flash").GetComponent<Light>();
            var tip = effect.Find("Tip Sparks").GetComponent<ParticleSystem>();
            var tint = new MaterialPropertyBlock();

            // The second one lights up as soon as the first one explodes, so what tells them apart is the colour.
            var stages = new List<(Color Light, Color Sparks, float Seconds, float Brightest)>();
            var highest = 0f;
            for (var until = Time.time + 8f; _tests.Count == 0 && Time.time < until;)
            {
                yield return null;
                if (tip.isEmitting)
                {
                    tip.GetComponent<ParticleSystemRenderer>().GetPropertyBlock(tint);
                    var sparks = tint.GetColor(BaseColorId);
                    if (stages.Count == 0 || stages[^1].Sparks != sparks) stages.Add((flash.color, sparks, 0f, 0f));
                    var last = stages[^1];
                    stages[^1] = (flash.color, sparks, last.Seconds + Time.deltaTime, Mathf.Max(last.Brightest, flash.intensity));
                    Assert.AreEqual(LightShadows.None, flash.shadows);
                }

                if (firework != null) highest = Mathf.Max(highest, firework.transform.position.y);
            }

            Assert.AreEqual(2, stages.Count);
            foreach (var stage in stages)
            {
                Assert.AreEqual(0.9f, stage.Seconds, 0.15f);
                Assert.Greater(stage.Brightest, 2f, "lights up what is around");
            }

            foreach (var color in new[] { stages[0].Light, stages[0].Sparks }) Assert.Greater(color.r, 3f * color.b, "red first");
            foreach (var color in new[] { stages[1].Light, stages[1].Sparks }) Assert.Greater(color.b, 3f * color.r, "then blue");
            Assert.Greater(highest, 0.3f, "jumps from one to the other");
            Assert.AreEqual(ProductStatus.ApprovedForSale, _bench.Session.Products.StatusOf(_tests.Single().Recipe));
        }

        [UnityTest]
        public IEnumerator OnlyTheTriple_Crackles([Values(2, 3)] int stages)
        {
            Open("bombs_2", "bombs_3");
            Time.timeScale = 2f;
            var firework = _bench.Craft(Enumerable.Repeat("PV", stages).ToArray());
            firework.PlaceOn(Yard, Quaternion.identity);
            firework.Ignite();
            var crackle = Object.FindAnyObjectByType<PyroEffect>().transform.Find("Crackle").GetComponent<ParticleSystem>();
            yield return WaitForTests(1);
            var most = 0;
            for (var until = Time.time + 1.2f; Time.time < until;)
            {
                yield return null;
                most = Mathf.Max(most, crackle.particleCount);
            }

            if (stages < 3) Assert.AreEqual(0, most);
            else Assert.Greater(most, 5);
        }

        [UnityTest]
        public IEnumerator Stages_AreLimitedByTheirOwnSkill([Values(1, 2, 3)] int stages)
        {
            Open(new[] { "bombs_2", "bombs_3" }.Take(stages - 1).ToArray());
            _bench.Load(Enumerable.Repeat("P", stages).ToArray());
            _bench.Separator.Grab(_bench.Hand);
            Assert.AreEqual(InteractionKind.Blocked, _bench.Station.GetInteraction(_bench.Separator).Kind);
            Assert.IsFalse(_bench.Station.Interact(_bench.Separator));
            Assert.AreEqual(stages, _bench.Station.Chambers.Count);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PigmentsAlone_LightTheTip_ButFailAsEmpty()
        {
            Open();
            Time.timeScale = 2f;
            var firework = _bench.Craft("RR");
            _notices.Clear();
            firework.PlaceOn(Yard, Quaternion.identity);
            firework.Ignite();
            var tip = Object.FindAnyObjectByType<PyroEffect>().transform.Find("Tip Sparks").GetComponent<ParticleSystem>();
            var wasLit = false;
            for (var until = Time.time + 6f; _tests.Count == 0 && Time.time < until;)
            {
                yield return null;
                wasLit |= tip.isEmitting;
            }

            Assert.IsTrue(wasLit);
            Assert.AreEqual(MixValidity.Empty, _tests.Single().Recipe.Validity);
            Assert.AreEqual(0m, _bench.Session.Wallet.Money);
            Assert.AreEqual(ProductStatus.Untested, _bench.Session.Products.StatusOf(_tests[0].Recipe));
            Assert.AreEqual(1, _notices.Count);
        }

        [UnityTest]
        public IEnumerator Overloaded_CutsTheLightShort_AndPaysNothing()
        {
            Open();
            var firework = _bench.Craft("PPPRRR");
            _notices.Clear();
            firework.PlaceOn(Yard, Quaternion.identity);
            firework.Ignite();
            var tip = Object.FindAnyObjectByType<PyroEffect>().transform.Find("Tip Sparks").GetComponent<ParticleSystem>();
            var lit = 0f;
            for (var until = Time.time + 6f; _tests.Count == 0 && Time.time < until;)
            {
                yield return null;
                if (tip.isEmitting) lit += Time.deltaTime;
            }

            Assert.AreEqual(0.36f, lit, 0.12f);
            Assert.AreEqual(MixValidity.Overloaded, _tests.Single().Recipe.Validity);
            Assert.AreEqual(0m, _bench.Session.Wallet.Money);
            Assert.AreEqual(1, _notices.Count);
        }

        [UnityTest]
        public IEnumerator Discarding_ReturnsPowderAndPigments_AndTheCapsuleUnlessSealed([Values] bool isSealed)
        {
            Open("bombs_2");
            _bench.Load("PRRV", "PA");
            var supplies = new[] { _bench.Jar }.Concat(new[] { "pigment_red", "pigment_green", "pigment_blue" }.Select(_bench.Additive)).ToArray();
            CollectionAssert.AreEqual(new[] { 18, 8, 9, 9 }, supplies.Select(_bench.Units));
            Assert.AreEqual((9, 9), (_bench.Units(_bench.Casing), _bench.Units(_bench.Separator)));
            if (isSealed) _bench.Station.Interact(null);
            GameObject.Find("Bench 2/Discard Tray").GetComponent<DiscardTray>().Interact(null);
            Assert.AreEqual(AssemblyStep.Empty, _bench.Station.Step);
            CollectionAssert.AreEqual(new[] { 20, 10, 10, 10 }, supplies.Select(_bench.Units));
            Assert.AreEqual(isSealed ? (9, 9) : (10, 10), (_bench.Units(_bench.Casing), _bench.Units(_bench.Separator)));
            yield return null;
        }

        [UnityTest]
        public IEnumerator EachBench_WorksWithItsOwnCasing_AndColorOnlyGoesInCapsules()
        {
            Open();
            _bench.Casing.Grab(_desk.Hand);
            Assert.AreEqual(InteractionKind.Blocked, _desk.Station.GetInteraction(_bench.Casing).Kind);
            _bench.Casing.ReturnToSupply();
            _desk.Casing.Grab(_bench.Hand);
            Assert.AreEqual(InteractionKind.Blocked, _bench.Station.GetInteraction(_desk.Casing).Kind);
            _desk.Casing.ReturnToSupply();

            _desk.Load(1);
            var red = _bench.Additive("pigment_red");
            red.Grab(_desk.Hand);
            var refused = _desk.Station.GetInteraction(red);
            Assert.AreEqual(InteractionKind.Blocked, refused.Kind);
            StringAssert.Contains("Banco 2", refused.Label);
            Assert.IsFalse(_desk.Station.Interact(red));
            Assert.AreEqual((1, 10), (_desk.Station.DoseCount, _desk.Units(red)));
            // The powder is the same one, from either jar.
            _desk.Use(_bench.Jar);
            Assert.AreEqual(2, _desk.Station.DoseCount);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheMound_TakesTheColorOfTheMix()
        {
            Open();
            _bench.Load("P");
            var mound = GameObject.Find("Open Capsule/Powder").GetComponent<MeshRenderer>();
            var tint = new MaterialPropertyBlock();
            mound.GetPropertyBlock(tint);
            Assert.IsTrue(tint.isEmpty || tint.GetColor(BaseColorId).maxColorComponent < 0.3f, "plain powder");
            _bench.Use(_bench.Additive("pigment_green"));
            mound.GetPropertyBlock(tint);
            var color = tint.GetColor(BaseColorId);
            Assert.Greater(color.g, 1.5f * color.r);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheRoom_IsReachedOnFoot_FromTheBedroom()
        {
            var body = Camera.main.GetComponentInParent<CharacterController>();
            var walker = body.GetComponent<FirstPersonController>();
            walker.enabled = false;
            Open();
            Stand(body, new Vector3(-2.3f, 0.06f, 0.75f));
            yield return Walk(body, new Vector3(-4.65f, 0f, 0.75f));
            yield return Walk(body, new Vector3(-4.65f, 0f, 1.25f));
            var eyes = Camera.main.transform;
            Assert.Less(Vector3.Distance(eyes.position, _bench.Station.transform.position), 2f, "at the bench");
            yield return Walk(body, new Vector3(-4.65f, 0f, 0.75f));
            yield return Walk(body, new Vector3(-2.3f, 0f, 0.75f));
        }

        // The tree can be opened anywhere, even right where the room is about to appear.
        [UnityTest]
        public IEnumerator Opening_NeverTrapsThePlayer_NorWhatWasLeftThere(
            [ValueSource(nameof(SpotsOutside))] Vector3 spot)
        {
            var body = Camera.main.GetComponentInParent<CharacterController>();
            var item = _desk.Craft(1);
            _desk.Unlock(FirstLine);
            item.PlaceOn(new Vector3(spot.x, 0.02f, spot.z), Quaternion.identity);
            Stand(body, spot);
            yield return new WaitForSeconds(0.3f);
            _desk.Unlock("bombs");
            yield return new WaitForSeconds(1f);
            Assert.IsNotNull(GameObject.Find("Annex/Open"));
            var touching = Physics.OverlapCapsule(body.bounds.min + new Vector3(body.radius, body.radius + 0.1f, body.radius),
                body.bounds.max - Vector3.one * body.radius, body.radius * 0.7f, ~0, QueryTriggerInteraction.Ignore);
            CollectionAssert.IsEmpty(touching.Where(piece => piece != (Collider)body && piece.gameObject != item.gameObject).Select(piece => piece.name));
            Assert.Greater(body.transform.position.y, -0.1f);
            Assert.Greater(item.transform.position.y, spot.x < -2.9f ? 0.05f : -0.05f, "not lost under the floor");
            yield return Walk(body, body.transform.position + (body.transform.position.x > -2.9f ? Vector3.right : Vector3.back) * 0.5f);
        }

        private static readonly Vector3[] SpotsOutside =
        {
            new(-2.6f, 0.06f, -1f), new(-3.4f, 0.06f, 0.75f), new(-4.65f, 0.06f, 2.5f), new(-6.27f, 0.06f, 0.5f),
            new(-4.65f, 0.06f, -1.5f), new(-4.65f, 0.06f, 2f), new(-5.8f, 0.06f, -1.1f)
        };

        [UnityTest]
        public IEnumerator FixedPiecesOfTheRoom_AreDrawnTogether_AndItsLampHasNoShadows()
        {
            Open();
            yield return null;
            foreach (var path in new[] { "Annex/Open/Room/Annex Floor", "Annex/Open/Room/Bench Top", "Annex/Open/Details/Skirting" })
                Assert.IsTrue(GameObject.Find(path).GetComponent<MeshRenderer>().isPartOfStaticBatch, path);
            foreach (var lamp in GameObject.Find("Annex").GetComponentsInChildren<Light>(true))
                Assert.AreEqual(LightShadows.None, lamp.shadows);
            foreach (var label in GameObject.Find("Annex").GetComponentsInChildren<TMP_Text>(true).Where(label => label.textWrappingMode == TextWrappingModes.NoWrap))
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width, $"'{label.text}' does not fit");
        }

        [UnityTest]
        public IEnumerator TipLightAndBench_DoNotAllocatePerFrame()
        {
            Open();
            var firework = _bench.Craft("PRA");
            _bench.Load("PR");
            var red = _bench.Additive("pigment_red");
            AllocationAssert.IsFree(() => _bench.Station.GetInteraction(red), "aiming with a pigment");
            firework.PlaceOn(Yard, Quaternion.identity);
            firework.Ignite();
            var effect = Object.FindAnyObjectByType<PyroEffect>();
            var tip = effect.transform.Find("Tip Sparks").GetComponent<ParticleSystem>();
            for (var until = Time.time + 6f; !tip.isEmitting && Time.time < until;) yield return null;
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(tip.isEmitting);
            AllocationAssert.UpdateIsFree(effect);
        }

        /// <summary>Unlocks the line, and the tiers that follow.</summary>
        private void Open(params string[] tiers)
        {
            _desk.Unlock(FirstLine);
            _desk.Unlock("bombs");
            _desk.Unlock(tiers);
            _bench = new Workbench(ShellKind.Capsule);
        }

        private IEnumerator Settle()
        {
            yield return null;
            Object.FindAnyObjectByType<PedestrianAgent>().enabled = false;
            _desk = new Workbench();
        }

        private IEnumerator LightInHandAndThrow(FireworkItem firework)
        {
            _bench.Hand.position = Yard + new Vector3(0f, 1.4f, 2f);
            firework.Grab(_bench.Hand);
            Assert.IsTrue(firework.CanIgnite);
            Object.FindAnyObjectByType<Lighter>().Light(firework);
            for (var until = Time.time + 1f; !firework.IsLit && Time.time < until;) yield return null;
            Assert.IsTrue(firework.IsLit);
            firework.Throw(_bench.Hand.position, Quaternion.identity, new Vector3(0f, 1f, -4f));
        }

        private IEnumerator WaitForTests(int count)
        {
            for (var until = Time.time + 9f; _tests.Count < count && Time.time < until;) yield return null;
            Assert.AreEqual(count, _tests.Count, "fireworks that went off");
            yield return null;
        }

        private static void Stand(CharacterController body, Vector3 position)
        {
            body.enabled = false;
            body.transform.position = position;
            body.enabled = true;
        }

        private static IEnumerator Walk(CharacterController body, Vector3 target)
        {
            for (var until = Time.time + 3f; Time.time < until;)
            {
                var way = target - body.transform.position;
                way.y = 0f;
                if (way.magnitude < 0.05f) yield break;
                body.Move(Vector3.ClampMagnitude(way, 3f * Time.deltaTime) + Vector3.down * 0.02f);
                yield return null;
            }

            Assert.Fail($"something is in the way to {target}: stopped at {body.transform.position}");
        }

        private static string Status(string skill) => GameObject.Find($"{skill}/Status").GetComponent<TMP_Text>().text;

        private static Button Button(string path) => GameObject.Find(path).GetComponent<Button>();

        private void OnNotice(NoticeRaised notice) => _notices.Add(notice.Text);
    }
}
