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
    /// <summary>The third product line: its bench, its own supplies, the stand in the yard and the flight.</summary>
    public sealed class RocketLineTests
    {
        private static readonly string[] BeforeRockets = { "penny_cracker_2", "penny_cracker_3", "bombs" };
        private static readonly Vector3 Yard = new(0f, 0.16f, -11f);

        private readonly List<FireworkTested> _tests = new();
        private readonly List<FireworkRewarded> _rewards = new();
        private readonly List<SaleCompleted> _sales = new();
        private readonly List<string> _notices = new();
        private Workbench _desk;
        private Workbench _bench;
        private LaunchStand _stand;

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
        public IEnumerator WholeLoop_DevPoints_Unlock_Restock_Build_Launch_Approve_Sell_SaveAndReload()
        {
            _desk.Unlock(BeforeRockets);
            _desk.Unlock("quick_hands", "shelves", "seller");
            yield return null;
            var session = _desk.Session;
            Assert.IsFalse(IsThere("Annex/Open/Bench 3"));
            Assert.IsTrue(IsThere("Annex/Crates"));

            EventBus.Publish(new SkillTreeToggled(true));
            yield return null;
            var points = session.Progression.SkillPoints;
            var (level, xp) = (session.Progression.Level, session.Progression.Xp);
            ClickDev("[DEV] +5 SP");
            ClickDev("[DEV] +5 SP");
            Assert.AreEqual(points + 10, session.Progression.SkillPoints);
            Assert.AreEqual((level, xp), (session.Progression.Level, session.Progression.Xp), "only points");
            Assert.AreEqual("Desbloquear por 3 puntos", Status("rockets"), "the tree finds out at once");
            foreach (var skill in new[] { "rockets", "rockets_whistle", "rockets_rain" })
            {
                Button(skill).onClick.Invoke();
                Assert.AreEqual("Desbloqueado", Status(skill));
            }

            Assert.AreEqual(points, session.Progression.SkillPoints);
            var money = session.Wallet.Money;
            ClickDev("[DEV] +$100");
            ClickDev("[DEV] +$100");
            Assert.AreEqual(money + 200m, session.Wallet.Money);
            Button("Skill Tree/Close").onClick.Invoke();
            Assert.IsTrue(IsThere("Annex/Open/Bench 3"));
            Assert.IsFalse(IsThere("Annex/Crates"));
            Assert.IsTrue(IsThere("Annex/Open/Bench 2"));
            Assert.IsNotNull(_desk.Station);
            yield return null;
            _bench = new Workbench(ShellKind.Rocket);

            // Runs out of the three supplies of its own, and brings more from the shop.
            var whistle = _bench.Additive("whistle_mix");
            var own = new[] { _bench.Casing, _bench.Stick, whistle };
            foreach (var part in own)
            {
                while (session.Stock.TryTake(part.Component)) { }
                Assert.AreEqual(InteractionKind.Blocked, part.GetInteraction(null).Kind, "none left");
            }

            var shop = Object.FindAnyObjectByType<ShopComputer>();
            shop.Interact(null);
            foreach (var pack in new[] { "RocketTubePack", "GuideStickPack", "WhistleMixPack" })
                Button($"Restock Shop/{pack}/Buy").onClick.Invoke();
            Button("Restock Shop/Close").onClick.Invoke();
            Assert.AreEqual(money + 200m - 195m, session.Wallet.Money);
            foreach (var box in Object.FindAnyObjectByType<DeliveryPoint>().Boxes.ToArray())
            {
                box.Grab(_bench.Hand);
                Assert.IsTrue(own.Single(part => part.Component == box.Component).Interact(box), box.Component.DisplayName);
            }

            CollectionAssert.AreEqual(new[] { 10, 10, 10 }, own.Select(_bench.Units));

            // A, B and C, one after the other from the stand. Two of each, to see that the second is approved with the first.
            Time.timeScale = 2f;
            var versions = new[]
            {
                (Mix: new[] { "PR" }, Name: "cañita tranqui", Xp: 405, Cash: 26m),
                (Mix: new[] { "PRS" }, Name: "cañita silbadora", Xp: 740, Cash: 38m),
                (Mix: new[] { "PR", "PA" }, Name: "cañita de lluvia", Xp: 1155, Cash: 50m)
            };
            var spare = new List<FireworkItem>();
            foreach (var version in versions)
            {
                var rocket = _bench.Craft(version.Mix);
                spare.Add(_bench.Craft(version.Mix));
                Assert.AreEqual($"{version.Name} (sin probar)", rocket.DisplayName);
                StringAssert.EndsWith("|green_fuse|guide_stick", rocket.Recipe.RecipeSignature);
                money = session.Wallet.Money;
                rocket.Grab(_bench.Hand);
                Assert.IsTrue(_stand.Interact(rocket));
                Assert.IsTrue(rocket.CanIgnite);
                rocket.Ignite();
                yield return WaitForTests(_tests.Count + 1);
                Assert.AreEqual(BurstPlace.TestYard, _tests[^1].Place);
                Assert.AreEqual((version.Xp, version.Cash, true), (_rewards[^1].Xp, _rewards[^1].Money, _rewards[^1].IsFirstApproval), version.Name);
                Assert.AreEqual(money + version.Cash, session.Wallet.Money);
                Assert.AreEqual($"{version.Name} (aprobada)", spare[^1].DisplayName);
                Assert.IsNull(_stand.Rocket, "free for the next one");
            }

            CollectionAssert.AreEqual(new[] { 4, 4, 8 }, own.Select(_bench.Units));

            // The seller charges for one of them.
            var shelf = Object.FindAnyObjectByType<StandShelves>().Shelves[0];
            foreach (var rocket in spare) Assert.IsTrue(shelf.Interact(rocket));
            var counter = Object.FindAnyObjectByType<StandController>();
            counter.WelcomeCustomer();
            counter.Tick(2.3f);
            Assert.IsEmpty(_sales);
            counter.Tick(0.3f);
            Assert.AreEqual(52, _sales.Single().Price);
            yield return null;

            // One in each place where a rocket can be, and another one half made.
            var onShelf = spare[1].Recipe.RecipeSignature;
            var onStand = spare[2].Recipe.RecipeSignature;
            Assert.IsTrue(_stand.Interact(spare[2]));
            var held = _bench.Craft("PV");
            Assert.IsTrue(Object.FindAnyObjectByType<PlayerInteractor>().TryHold(held));
            _bench.Load("PRS", "PV");
            _bench.Station.Interact(null);
            _bench.Use(_bench.Stick);
            Assert.AreEqual(AssemblyStep.Guided, _bench.Station.Step);
            var left = own.Select(_bench.Units).ToArray();
            money = session.Wallet.Money;
            Object.FindAnyObjectByType<SaveService>().Save();
            Time.timeScale = 1f;
            yield return TestScene.Reload();
            yield return Settle();

            Assert.IsFalse(IsThere("Annex/Crates"));
            _bench = new Workbench(ShellKind.Rocket);
            Assert.AreEqual(money, _bench.Session.Wallet.Money);
            CollectionAssert.AreEqual(left, new[] { _bench.Casing, _bench.Stick, _bench.Additive("whistle_mix") }.Select(_bench.Units));
            Assert.AreEqual(onStand, _stand.Rocket.Recipe.RecipeSignature);
            Assert.AreEqual(ProductStatus.ApprovedForSale, _stand.Rocket.Status);
            Assert.IsTrue(_stand.Rocket.CanIgnite);
            var shown = Object.FindAnyObjectByType<StandShelves>().GetComponentsInChildren<FireworkItem>().Single();
            Assert.AreEqual(onShelf, shown.Recipe.RecipeSignature);
            Assert.AreEqual("cañita tranqui (sin probar)", Object.FindAnyObjectByType<PlayerInteractor>().Held.Single().DisplayName);
            Assert.AreEqual(AssemblyStep.Guided, _bench.Station.Step);
            _bench.Use(_bench.Fuse);
            Assert.AreEqual(1, Object.FindObjectsByType<FireworkItem>().Count(item => item.Recipe.RecipeSignature
                == "rocket_tube|black_powder:1+pigment_red:1+whistle_mix:1/black_powder:1+pigment_green:1|green_fuse|guide_stick"));
        }

        [UnityTest]
        public IEnumerator EachVersion_FliesHigher_AndOnlyTheOnesWithTheAdditiveWhistle()
        {
            Open("rockets_whistle", "rockets_rain");
            var whistle = Object.FindAnyObjectByType<AudioService>().ClipOf(SoundId.Whistle);
            var heights = new List<float>();
            foreach (var (mix, whistles) in new[] { (new[] { "PR" }, false), (new[] { "PRS" }, true), (new[] { "PV", "PA" }, false), (new[] { "PV", "PAS" }, true) })
            {
                var rocket = _bench.Craft(mix);
                Assert.IsTrue(_stand.TryPut(rocket));
                rocket.Ignite();
                var effect = Object.FindAnyObjectByType<PyroEffect>();
                var trail = effect.GetComponentInChildren<TrailRenderer>();
                var flash = effect.transform.Find("Flash").GetComponent<Light>();
                var start = rocket.transform.position;
                var (heard, longest, strayed, last, wasFalling) = (false, 0, 0f, start.y, false);
                while (rocket != null && _tests.Count == heights.Count)
                {
                    yield return null;
                    if (rocket == null) break;
                    var at = rocket.transform.position;
                    wasFalling |= at.y < last - 0.001f;
                    last = at.y;
                    strayed = Mathf.Max(strayed, new Vector2(at.x - start.x, at.z - start.z).magnitude);
                    longest = Mathf.Max(longest, trail.positionCount);
                    heard |= Object.FindObjectsByType<AudioSource>().Any(source => source.clip == whistle);
                    Assert.AreEqual(LightShadows.None, flash.shadows);
                }

                Assert.AreEqual(heights.Count + 1, _tests.Count);
                heights.Add(_tests[^1].Position.y - start.y);
                Assert.AreEqual(whistles, heard, string.Join("/", mix));
                Assert.IsFalse(wasFalling, "always upwards");
                Assert.Greater(longest, 5, "leaves a line behind");
                Assert.That(strayed, Is.InRange(0.15f, 1.6f), "a little sideways, never out of the yard");
                Assert.IsFalse(Object.FindObjectsByType<AudioSource>().Any(source => source.clip == whistle && source.isPlaying), "it stops at the top");
                Time.timeScale = 4f;
                yield return new WaitForSeconds(5f);
                Time.timeScale = 1f;
            }

            Assert.Greater(heights[0], 6f);
            Assert.Greater(heights[1], heights[0] + 0.5f);
            Assert.Greater(heights[2], heights[1] + 1.5f);
        }

        [UnityTest]
        public IEnumerator Rain_FallsSlowly_WithTrails_InEveryColorOfTheMix()
        {
            Open("rockets_rain");
            var rocket = _bench.Craft("PRR", "PAA");
            _stand.TryPut(rocket);
            rocket.Ignite();
            var rain = Object.FindAnyObjectByType<PyroEffect>().transform.Find("Rain").GetComponent<ParticleSystem>();
            Time.timeScale = 2f;
            yield return WaitForTests(1);
            Time.timeScale = 1f;
            var drops = new ParticleSystem.Particle[400];
            yield return new WaitForSeconds(0.3f);
            var count = rain.GetParticles(drops);
            Assert.Greater(count, 100);
            Assert.IsTrue(rain.trails.enabled);
            var colors = drops.Take(count).Select(drop => (Color)drop.startColor).ToArray();
            var (reds, blues) = (colors.Count(color => color.r > 2f * color.b), colors.Count(color => color.b > 2f * color.r));
            Assert.AreEqual(count, reds + blues);
            Assert.Less(Mathf.Abs(reds - blues), count / 5, "as much of one as of the other");

            var height = drops.Take(count).Average(drop => drop.position.y);
            yield return new WaitForSeconds(1.6f);
            count = rain.GetParticles(drops);
            Assert.Greater(count, 80, "still in the sky");
            Assert.Less(drops.Take(count).Average(drop => drop.position.y), height - 0.5f, "coming down");
            Assert.Less(drops.Take(count).Average(drop => drop.velocity.y), -0.5f);
            Assert.Greater(drops.Take(count).Average(drop => drop.velocity.y), -5f, "slowly");
        }

        [UnityTest]
        public IEnumerator BadLoads_FailOnTheGround_AndPayNothing([Values("RS", "PPPPPPP", "P/R", "P/PPPPPPP")] string load)
        {
            Open("rockets_whistle", "rockets_rain");
            Time.timeScale = 2f;
            var rocket = _bench.Craft(load.Split('/'));
            _stand.TryPut(rocket);
            _notices.Clear();
            var start = rocket.transform.position.y;
            rocket.Ignite();
            var highest = start;
            for (var until = Time.time + 9f; _tests.Count == 0 && Time.time < until;)
            {
                yield return null;
                if (rocket != null) highest = Mathf.Max(highest, rocket.transform.position.y);
            }

            Assert.AreEqual(start, highest, 0.01f, "never took off");
            Assert.AreEqual(load.Contains("PPP") ? MixValidity.Overloaded : MixValidity.Empty, _tests.Single().Recipe.Validity);
            Assert.AreEqual(ProductStatus.Untested, _bench.Session.Products.StatusOf(_tests[0].Recipe));
            Assert.AreEqual(0m, _bench.Session.Wallet.Money);
            Assert.IsEmpty(_rewards);
            Assert.AreEqual(1, _notices.Count);
        }

        [UnityTest]
        public IEnumerator Rocket_OnlyLightsStandingInTheYard()
        {
            Open();
            var rocket = _bench.Craft("PR");
            rocket.PlaceOn(new Vector3(0f, 0.2f, 1f), Quaternion.identity);
            rocket.Ignite();
            Assert.AreEqual("Solo se enciende en el patio", _notices.Last());

            rocket.PlaceOn(Yard, Quaternion.Euler(90f, 0f, 0f));
            Assert.IsFalse(rocket.CanIgnite);
            rocket.Ignite();
            StringAssert.Contains("soporte", _notices.Last());

            _bench.Hand.position = Yard + Vector3.up;
            rocket.Grab(_bench.Hand);
            Assert.IsFalse(rocket.CanIgnite || rocket.CanThrow);
            rocket.Ignite();
            StringAssert.Contains("En la mano no", _notices.Last());
            Assert.IsFalse(rocket.IsLit);

            // Without the stand, on the bare ground.
            rocket.PlaceOn(Yard, Quaternion.identity);
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(rocket.CanIgnite, $"fell over: {rocket.transform.up}");
            rocket.Ignite();
            Time.timeScale = 2f;
            yield return WaitForTests(1);
            Assert.Greater(_tests[0].Position.y, 6f);
            Assert.AreEqual(1, _rewards.Count);
        }

        [UnityTest]
        public IEnumerator Stand_HoldsOne_WhichCanBeTakenBack()
        {
            Open();
            var (first, second) = (_bench.Craft("P"), _bench.Craft("PR"));
            Assert.IsTrue(_stand.TryPut(first));
            Assert.AreSame(first, _stand.Rocket);
            Assert.Greater(first.transform.up.y, 0.99f);
            Assert.AreEqual(InteractionKind.Blocked, _stand.GetInteraction(second).Kind);
            Assert.IsFalse(_stand.TryPut(second));
            Assert.IsFalse(_stand.TryPut(_desk.Craft(1)), "not a rocket");
            first.Grab(_bench.Hand);
            Assert.IsNull(_stand.Rocket);
            Assert.IsTrue(_stand.TryPut(second));
            yield return new WaitForSeconds(0.5f);
            Assert.AreSame(second, _stand.Rocket);
        }

        [UnityTest]
        public IEnumerator OtherBenches_RefuseWhatIsOnlyForRockets_AndThisOneNeedsTheStick()
        {
            Open("rockets_whistle");
            var capsules = new Workbench(ShellKind.Capsule);
            var whistle = _bench.Additive("whistle_mix");
            _desk.Load(1);
            capsules.Load("P");
            foreach (var other in new[] { _desk, capsules })
            foreach (var part in new[] { whistle, _bench.Stick })
            {
                part.Grab(other.Hand);
                var refused = other.Station.GetInteraction(part);
                Assert.AreEqual(InteractionKind.Blocked, refused.Kind);
                StringAssert.Contains("Banco 3", refused.Label);
                Assert.IsFalse(other.Station.Interact(part));
                Assert.AreEqual(1, other.Station.DoseCount);
                part.ReturnToSupply();
            }

            Assert.AreEqual((10, 10), (_bench.Units(whistle), _bench.Units(_bench.Stick)), "nothing was spent");

            _bench.Load("PS");
            whistle.Grab(_bench.Hand);
            Assert.AreEqual(InteractionKind.Blocked, _bench.Station.GetInteraction(whistle).Kind, "one is enough");
            whistle.ReturnToSupply();
            _bench.Station.Interact(null);
            _bench.Fuse.Grab(_bench.Hand);
            var early = _bench.Station.GetInteraction(_bench.Fuse);
            Assert.AreEqual(InteractionKind.Blocked, early.Kind);
            StringAssert.Contains("varilla", early.Label);
            _bench.Fuse.ReturnToSupply();
            _bench.Use(_bench.Stick);
            Assert.AreEqual(9, _bench.Units(_bench.Stick));
            GameObject.Find("Bench 3/Discard Tray").GetComponent<DiscardTray>().Interact(null);
            Assert.AreEqual((10, 10, 9), (_bench.Units(_bench.Stick), _bench.Units(whistle), _bench.Units(_bench.Casing)), "all but the sealed tube");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Shelves_HoldRocketsUpright_WithoutGoingThroughAnything()
        {
            Open("rockets_rain");
            _desk.Unlock("quick_hands", "shelves", "more_shelves");
            var shelves = Object.FindAnyObjectByType<StandShelves>();
            var signature = new FireworkRecipe((ShellSO)_bench.Casing.Component,
                Enumerable.Repeat(new[] { new ChemicalDose((ChemicalSO)_bench.Jar.Component, 1) }, 2), (FuseSO)_bench.Fuse.Component);
            _bench.Session.Products.RecordTest(signature);
            var shown = new List<FireworkItem>();
            foreach (var shelf in shelves.Shelves.Where(shelf => shelf.gameObject.activeSelf))
                for (var spot = 0; spot < shelf.SpotCount; spot++)
                {
                    var rocket = _bench.Station.RestoreOnDesk(signature);
                    Assert.IsTrue(shelf.TryPut(rocket, spot));
                    shown.Add(rocket);
                }

            Assert.Greater(shown.Count, 5);
            yield return new WaitForSeconds(0.3f);
            Physics.SyncTransforms();
            foreach (var rocket in shown)
            {
                Assert.Greater(rocket.transform.up.y, 0.99f);
                var room = rocket.GetComponentsInChildren<Renderer>().Where(piece => piece.enabled).Select(piece => piece.bounds)
                    .Aggregate((all, next) => { all.Encapsulate(next); return all; });
                // Raised a little: it is resting on the board below.
                var touching = Physics.OverlapBox(room.center + Vector3.up * 0.01f, room.extents - Vector3.one * 0.005f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Where(piece => piece.GetComponentInParent<FireworkItem>() != rocket);
                CollectionAssert.IsEmpty(touching.Select(piece => piece.name));
            }
        }

        // The tree can be opened anywhere, even right where the bench is about to appear.
        [UnityTest]
        public IEnumerator TheBench_NeverAppearsOverThePlayer_NorOverWhatWasLeftThere(
            [ValueSource(nameof(SpotsInside))] Vector3 spot)
        {
            var body = Camera.main.GetComponentInParent<CharacterController>();
            var item = _desk.Craft(1);
            _desk.Unlock(BeforeRockets);
            yield return null;
            item.PlaceOn(new Vector3(spot.x, 0.08f, spot.z), Quaternion.identity);
            Stand(body, spot);
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(IsThere("Annex/Open/Bench 3"));
            _desk.Unlock("rockets");
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(IsThere("Annex/Open/Bench 3"));
            var touching = Physics.OverlapCapsule(body.bounds.min + new Vector3(body.radius, body.radius + 0.1f, body.radius),
                body.bounds.max - Vector3.one * body.radius, body.radius * 0.7f, ~0, QueryTriggerInteraction.Ignore);
            CollectionAssert.IsEmpty(touching.Where(piece => piece != (Collider)body && piece.gameObject != item.gameObject).Select(piece => piece.name));
            Assert.That(item.transform.position.y, Is.InRange(0.05f, 0.6f), "on the floor of the room");
            Assert.Greater(item.transform.position.z, -0.4f, "not under the bench");
            // Free to leave: to the middle of the room and out through the door.
            yield return Walk(body, new Vector3(-4.65f, 0f, 0.6f));
            yield return Walk(body, new Vector3(-4.65f, 0f, 0.75f));
            yield return Walk(body, new Vector3(-2.3f, 0f, 0.75f));
        }

        private static readonly Vector3[] SpotsInside =
        {
            new(-4.65f, 0.11f, -0.9f), new(-3.5f, 0.11f, -1.1f), new(-5f, 0.11f, -0.4f), new(-4.65f, 0.11f, 0.2f)
        };

        [UnityTest]
        public IEnumerator BothBenches_AreReachedOnFoot()
        {
            var body = Camera.main.GetComponentInParent<CharacterController>();
            body.GetComponent<FirstPersonController>().enabled = false;
            Open();
            var second = new Workbench(ShellKind.Capsule);
            Stand(body, new Vector3(-2.3f, 0.06f, 0.75f));
            yield return Walk(body, new Vector3(-4.65f, 0f, 0.75f));
            yield return Walk(body, new Vector3(-4.65f, 0f, -0.05f));
            Assert.Less(Vector3.Distance(Camera.main.transform.position, _bench.Station.transform.position), 2f);
            yield return Walk(body, new Vector3(-4.65f, 0f, 1.1f));
            Assert.Less(Vector3.Distance(Camera.main.transform.position, second.Station.transform.position), 2f);
            yield return Walk(body, new Vector3(-4.65f, 0f, 0.75f));
            yield return Walk(body, new Vector3(-2.3f, 0f, 0.75f));
        }

        [UnityTest]
        public IEnumerator FixedPieces_AreDrawnTogether_AndEverySignFits()
        {
            Open();
            yield return null;
            foreach (var path in new[] { "Bench 3/Details/Bench Top", "Bench 3/Details/Bench Sign/Board", "Launch Stand/Body", "Launch Stand/Plate" })
                Assert.IsTrue(GameObject.Find(path).GetComponent<MeshRenderer>().isPartOfStaticBatch, path);
            foreach (var place in new[] { "Bench 3", "Launch Stand" })
            {
                Assert.IsEmpty(GameObject.Find(place).GetComponentsInChildren<Light>(true), "the lamp of the room and the lantern are enough");
                foreach (var label in GameObject.Find(place).GetComponentsInChildren<TMP_Text>(true).Where(label => label.textWrappingMode == TextWrappingModes.NoWrap))
                    Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width, $"'{label.text}' does not fit");
            }
        }

        [UnityTest]
        public IEnumerator DevStrip_IsApartFromEverythingElse()
        {
            EventBus.Publish(new SkillTreeToggled(true));
            yield return new WaitForSeconds(0.4f);
            var panel = GameObject.Find("Skill Tree").transform;
            var strip = panel.Find("DevStrip");
            var buttons = strip.GetComponentsInChildren<Button>();
            CollectionAssert.AreEqual(new[] { "[DEV] +5 SP", "[DEV] +$100" }, buttons.Select(button => button.name));
            foreach (var button in buttons)
            {
                var label = button.GetComponentInChildren<TMP_Text>();
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width, label.text);
                foreach (var other in panel.GetComponentsInChildren<Graphic>()
                             .Where(other => !other.transform.IsChildOf(strip) && (other is TMP_Text || other.GetComponent<Button>() != null)))
                    Assert.IsFalse(WorldRect(button.transform).Overlaps(TextRect(other)), $"{button.name} covers {other.name}");
            }
        }

        [UnityTest]
        public IEnumerator FlightStandAndBench_DoNotAllocatePerFrame()
        {
            Open("rockets_whistle");
            var (rocket, next) = (_bench.Craft("PRS"), _bench.Craft("PV"));
            _bench.Load("PR");
            _bench.Station.Interact(null);
            _bench.Stick.Grab(_bench.Hand);
            AllocationAssert.IsFree(() => _bench.Station.GetInteraction(_bench.Stick), "aiming with the stick");
            AllocationAssert.IsFree(() => _stand.GetInteraction(next), "aiming at the free stand");
            _stand.TryPut(rocket);
            AllocationAssert.IsFree(() => _stand.GetInteraction(next), "aiming at the taken stand");
            AllocationAssert.IsFree(() => _ = rocket.CanIgnite, "aiming with the lighter");
            var start = rocket.transform.position.y;
            rocket.Ignite();
            for (var until = Time.time + 6f; rocket.transform.position.y < start + 1f && Time.time < until;) yield return null;
            Assert.Greater(rocket.transform.position.y, start + 1f);
            AllocationAssert.UpdateIsFree(Object.FindAnyObjectByType<PyroEffect>());
        }

        /// <summary>Unlocks the line, and the versions that follow.</summary>
        private void Open(params string[] versions)
        {
            _desk.Unlock(BeforeRockets);
            _desk.Unlock("rockets");
            _desk.Unlock(versions);
            _bench = new Workbench(ShellKind.Rocket);
        }

        private IEnumerator Settle()
        {
            yield return null;
            Object.FindAnyObjectByType<PedestrianAgent>().enabled = false;
            _desk = new Workbench();
            _stand = Object.FindAnyObjectByType<LaunchStand>();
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

        private static void ClickDev(string caption) =>
            GameObject.Find("Skill Tree/DevStrip").transform.Find(caption).GetComponent<Button>().onClick.Invoke();

        // What is written, not the box around it, which may be much wider.
        private static Rect TextRect(Graphic graphic)
        {
            if (graphic is not TMP_Text text) return WorldRect(graphic.transform);
            var (min, max) = (text.transform.TransformPoint(text.textBounds.min), text.transform.TransformPoint(text.textBounds.max));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Rect WorldRect(Transform target)
        {
            var corners = new Vector3[4];
            ((RectTransform)target).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        // With a path, Find also returns what is inactive.
        private static bool IsThere(string path) => GameObject.Find(path) is { activeInHierarchy: true };

        private static string Status(string skill) => GameObject.Find($"{skill}/Status").GetComponent<TMP_Text>().text;

        private static Button Button(string path) => GameObject.Find(path).GetComponent<Button>();

        private void OnNotice(NoticeRaised notice) => _notices.Add(notice.Text);
    }
}
