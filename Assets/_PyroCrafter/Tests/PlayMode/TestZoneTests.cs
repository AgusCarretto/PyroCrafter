using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.NPC;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Workshop;
using PyroCrafter.World;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PyroCrafter.Tests
{
    /// <summary>Lights real fireworks in the real yard: fuse, outcome, approval, rewards and pooling.</summary>
    public sealed class TestZoneTests
    {
        // Speeds up the waits. Tests that measure time or motion go back to 1.
        private const float Speed = 4f;

        private static readonly Vector3 Yard = new(0f, 0.03f, -11f);
        private static readonly Vector3 Sidewalk = new(0f, 0.08f, 9.5f);

        private readonly List<string> _notices = new();
        private readonly List<FireworkTested> _tests = new();
        private readonly List<string> _approvals = new();
        private AssemblyStation _station;
        private GameSession _session;
        private CraftPart _cardboard, _jar, _fuse;
        private Transform _hand;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _notices.Clear();
            _tests.Clear();
            _approvals.Clear();
            yield return TestScene.LoadNewGame();
            // The second bench hides in its first frame.
            yield return null;
            var parts = Object.FindObjectsByType<CraftPart>();
            _cardboard = parts.Single(p => p.Component is ShellSO);
            _jar = parts.Single(p => p.Component is ChemicalSO);
            _fuse = parts.Single(p => p.Component is FuseSO);
            _station = Object.FindAnyObjectByType<AssemblyStation>();
            _session = Object.FindAnyObjectByType<GameSession>();
            _hand = new GameObject("Hand").transform;
            // Its bell would count as one more sound in the tests that check the pool.
            Object.FindAnyObjectByType<PedestrianAgent>().enabled = false;
            EventBus.Subscribe<NoticeRaised>(OnNotice);
            EventBus.Subscribe<FireworkTested>(_tests.Add);
            EventBus.Subscribe<RecipeApproved>(OnApproval);
            Time.timeScale = Speed;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            EventBus.Unsubscribe<NoticeRaised>(OnNotice);
            EventBus.Unsubscribe<FireworkTested>(_tests.Add);
            EventBus.Unsubscribe<RecipeApproved>(OnApproval);
        }

        [UnityTest]
        public IEnumerator ValidFirework_ApprovesItsRecipe_ForEveryUnit_AndTheMilestoneOnce()
        {
            var tested = Craft(doses: 2, at: Yard);
            var sibling = Craft(doses: 2, at: Yard + Vector3.right);
            var other = Craft(doses: 1, at: Yard + Vector3.left);
            Assert.AreEqual(ProductStatus.Untested, tested.Status);

            tested.Ignite();
            yield return WaitForTests(1);
            Assert.AreEqual((70, 3.5m), (_session.Progression.Xp, _session.Wallet.Money));
            Assert.AreEqual(ProductStatus.ApprovedForSale, sibling.Status, "built before the approval");
            Assert.AreEqual(ProductStatus.Untested, other.Status, "different measures");
            Assert.AreEqual(ProductStatus.ApprovedForSale, Craft(doses: 2, at: Yard + Vector3.back).Status, "born approved");
            StringAssert.Contains("$3,50", GameObject.Find("Wallet").GetComponentInChildren<TMP_Text>().text);
            Assert.AreEqual("Nivel 1", GameObject.Find("Progress/Level").GetComponent<TMP_Text>().text);
            Assert.AreEqual("70/100 XP", GameObject.Find("Progress/XP").GetComponent<TMP_Text>().text);
            Assert.AreEqual("¡Receta aprobada! +70 XP · +$3,50", Toast);

            sibling.Ignite();
            yield return WaitForTests(2);
            Assert.AreEqual((84, 7m), (_session.Progression.Xp, _session.Wallet.Money), "five times the XP only once");
            Assert.AreEqual(1, _approvals.Count);
            Assert.IsTrue(tested == null && sibling == null, "used up");

            EventBus.Publish(new RecipeBookToggled());
            StringAssert.Contains("dosis de pólvora negra</b>\n2", GameObject.Find("Approved").GetComponent<TMP_Text>().text);
        }

        [UnityTest]
        public IEnumerator BadMix_NeverApproves_AndExplainsWhy([Values(0, 4, 5)] int doses)
        {
            var firework = Craft(doses, Yard);
            var recipe = firework.Recipe;
            firework.Ignite();
            yield return WaitForTests(1);

            Assert.AreEqual(recipe, _tests.Single().Recipe);
            Assert.AreEqual((0, 0m), (_session.Progression.Xp, _session.Wallet.Money));
            Assert.IsNull(Toast);
            Assert.IsEmpty(_approvals);
            Assert.AreEqual(ProductStatus.Untested, Craft(doses, Yard).Status);
            StringAssert.Contains(doses == 0 ? "pólvora" : $"{doses} dosis", _notices.Single());
        }

        [UnityTest]
        public IEnumerator Pop_GrowsALittleWithEachMeasure()
        {
            var sparks = new List<int>();
            Action<FireworkTested> countSparks = _ => sparks.Add(Object.FindAnyObjectByType<PyroEffect>()
                .transform.Find("Burst Sparks").GetComponent<ParticleSystem>().particleCount);
            EventBus.Subscribe(countSparks);
            try
            {
                for (var doses = 1; doses <= 3; doses++)
                {
                    Craft(doses, Yard).Ignite();
                    yield return WaitForTests(doses);
                    // One at a time, so the effect found is always the one that just went off.
                    yield return new WaitForSeconds(2.3f);
                }
            }
            finally
            {
                EventBus.Unsubscribe(countSparks);
            }

            Assert.Greater(sparks[0], 0);
            Assert.Greater(sparks[1], sparks[0]);
            Assert.Greater(sparks[2], sparks[1]);
            Assert.Less(sparks[2], sparks[0] * 2, "only a little");
            Assert.AreEqual((2, 110), (_session.Progression.Level, _session.Progression.Xp), "each amount is a recipe of its own");
        }

        [UnityTest]
        public IEnumerator Fuse_LastsAsLongAsItsRecipeSays_ButOverloadedGoesOffEarly()
        {
            Time.timeScale = 1f;
            var good = Craft(doses: 1, at: Yard);
            var bad = Craft(doses: 5, at: Yard + Vector3.right);
            var litAt = Time.time;
            good.Ignite();
            bad.Ignite();

            yield return WaitForTests(1);
            Assert.AreEqual(MixValidity.Overloaded, _tests[0].Recipe.Validity);
            Assert.Less(Time.time - litAt, 1.2f);
            yield return WaitForTests(2);
            Assert.AreEqual(2f, Time.time - litAt, 0.3f);
        }

        [UnityTest]
        public IEnumerator OutsideTheYard_ItDoesNotLight_AndSaysWhere()
        {
            var firework = Craft(doses: 1, at: Sidewalk);
            Assert.IsFalse(firework.CanIgnite);
            firework.Ignite();
            Assert.AreEqual(1, _notices.Count);
            StringAssert.Contains("patio", _notices[0]);
            Assert.IsNotNull(GameObject.Find("Notice"), "shown on the HUD");

            _hand.position = Sidewalk + Vector3.up;
            firework.Grab(_hand);
            firework.Ignite();
            Assert.AreEqual(2, _notices.Count, "in the hand it is the same");

            yield return new WaitForSeconds(3f);
            Assert.IsEmpty(_tests);
            firework.PlaceOn(Yard, Quaternion.identity);
            Assert.IsTrue(firework.CanIgnite, "can still be tested after a failed attempt");
        }

        [UnityTest]
        public IEnumerator Thrown_HardAtTheGround_NeverGoesIntoIt()
        {
            var firework = Craft(1, Yard);
            var size = firework.GetComponent<BoxCollider>().size;
            for (var i = 0; i < 8; i++)
            {
                firework.Throw(Yard + Vector3.up * (0.6f + i * 0.13f), Quaternion.Euler(i * 40f, 0f, i * 25f), new Vector3(0f, -22f, 2f));
                Assert.AreEqual(CollisionDetectionMode.ContinuousDynamic, firework.GetComponent<Rigidbody>().collisionDetectionMode);
                for (var step = 0; step < 25; step++)
                {
                    yield return new WaitForFixedUpdate();
                    // Even lying flat, its middle is half its thickness over the ground.
                    Assert.Greater(firework.GetComponent<Rigidbody>().position.y, size.x * 0.25f, $"throw {i}");
                }
            }
        }

        [UnityTest]
        public IEnumerator Fuse_BurnsDownToAnEmber_ThatGoesOutWithIt()
        {
            var firework = Craft(1, Yard);
            var (cord, ember) = (firework.transform.Find("Fuse"), firework.transform.Find("Fuse Tip/Ember"));
            Assert.IsFalse(ember.gameObject.activeSelf);
            var tip = firework.FuseTip.localPosition;
            firework.Ignite();
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(ember.gameObject.activeSelf);
            Assert.That(cord.localScale.y, Is.InRange(0.4f, 0.7f), "half of it is gone");
            Assert.Less(firework.FuseTip.localPosition.y, tip.y - 0.01f);
            yield return WaitForTests(1);
        }

        [UnityTest]
        public IEnumerator LitFirework_CannotBeLitAgainNorPickedUp()
        {
            var firework = Craft(doses: 1, at: Yard);
            firework.Ignite();
            Assert.IsFalse(firework.CanIgnite);
            Assert.AreNotEqual(GameLayers.Interactable, firework.gameObject.layer);
            firework.Ignite();
            yield return new WaitForSeconds(3f);
            Assert.AreEqual(1, _tests.Count);
            Assert.IsEmpty(_notices.Where(notice => notice.Contains("patio")));
        }

        [UnityTest]
        public IEnumerator Aiming_OffersTheLighter_AndNothingOnceLit()
        {
            string prompt = null;
            Action<InteractionPromptChanged> onPrompt = change => prompt = change.Text;
            EventBus.Subscribe(onPrompt);
            try
            {
                var firework = Craft(doses: 1, at: Yard);
                yield return AimAt(firework.transform);
                StringAssert.Contains("Agarrar", prompt);
                StringAssert.Contains("Encender", prompt);

                firework.Ignite();
                yield return null;
                yield return null;
                Assert.IsEmpty(prompt, "it could still be picked up while burning");
            }
            finally
            {
                EventBus.Unsubscribe(onPrompt);
            }
        }

        [UnityTest]
        public IEnumerator BurningAndAiming_DoNotAllocatePerFrame()
        {
            Time.timeScale = 1f;
            yield return AimAt(Craft(doses: 1, at: Yard).transform);
            Craft(doses: 5, at: Yard + Vector3.right).Ignite();
            yield return new WaitForSeconds(0.2f);

            AllocationAssert.UpdateIsFree(Object.FindAnyObjectByType<PyroEffect>());
            AllocationAssert.UpdateIsFree(Object.FindAnyObjectByType<AudioService>());
            AllocationAssert.UpdateIsFree(Object.FindAnyObjectByType<PlayerInteractor>());

            yield return WaitForTests(1);
            AllocationAssert.UpdateIsFree(Object.FindAnyObjectByType<PyroEffect>());
            AllocationAssert.UpdateIsFree(Object.FindAnyObjectByType<AudioService>());
        }

        [UnityTest]
        public IEnumerator EffectsAndSounds_GoBackToThePool_AndAreReused()
        {
            // Too far apart to light one another.
            var fireworks = new[] { Craft(1, Yard), Craft(1, Yard + Vector3.right * 2.2f), Craft(1, Yard + Vector3.left * 2.2f) };
            // What was heard while making them, and the jingles, take their time whatever the speed of the game.
            yield return new WaitForSecondsRealtime(1f);
            Assert.AreEqual(0, Sources(FindObjectsInactive.Exclude));
            var pooled = 0;
            for (var round = 0; round < fireworks.Length; round++)
            {
                fireworks[round].Ignite();
                Assert.AreEqual(1, Active<PyroEffect>(), "one effect per firework");
                Assert.AreEqual(1, Sources(FindObjectsInactive.Exclude), "fuse hiss");
                yield return WaitForTests(round + 1);
                yield return new WaitForSeconds(2.3f);
                yield return new WaitForSecondsRealtime(2f);
                Assert.AreEqual(0, Active<PyroEffect>());
                Assert.AreEqual(0, Sources(FindObjectsInactive.Exclude));
                // The first one makes those it needs: explosions have a pool of their own.
                if (round == 0) pooled = Sources(FindObjectsInactive.Include);
            }

            Assert.AreEqual(1, All<PyroEffect>(), "the same effect every round");
            Assert.AreEqual(pooled, Sources(FindObjectsInactive.Include), "no new sources either");
        }

        [UnityTest]
        public IEnumerator CameraShake_OnlyForOverloads_AndEndsWhereItStarted()
        {
            Time.timeScale = 1f;
            var view = Camera.main.transform;
            var rest = view.localPosition;
            var good = Craft(doses: 1, at: Yard).Recipe;
            var bad = Craft(doses: 5, at: Yard).Recipe;

            EventBus.Publish(new FireworkTested(good, view.position));
            yield return null;
            Assert.AreEqual(rest, view.localPosition);

            // Twice in a row, because interrupting a shake is what could leave the camera out of place.
            EventBus.Publish(new FireworkTested(bad, view.position));
            yield return null;
            yield return null;
            Assert.AreNotEqual(rest, view.localPosition);
            EventBus.Publish(new FireworkTested(bad, view.position));
            yield return new WaitForSeconds(0.6f);
            Assert.Less(Vector3.Distance(rest, view.localPosition), 0.0001f);
        }

        private FireworkItem Craft(int doses, Vector3 at)
        {
            var before = Object.FindObjectsByType<FireworkItem>();
            Use(_cardboard);
            _station.Interact(null);
            for (var i = 0; i < doses; i++) Use(_jar);
            _station.Interact(null);
            Use(_fuse);

            var firework = Object.FindObjectsByType<FireworkItem>().Except(before).Single();
            firework.PlaceOn(at, Quaternion.identity);
            return firework;
        }

        private void Use(CraftPart part)
        {
            part.Grab(_hand);
            _station.Interact(part);
        }

        private static IEnumerator AimAt(Transform target)
        {
            var view = Camera.main.transform;
            var body = view.GetComponentInParent<CharacterController>();
            body.enabled = false;
            body.transform.position = target.position + new Vector3(0f, 0f, 1f);
            body.enabled = true;
            // Aims only once standing still, or the ray would end up beside such a small target.
            yield return new WaitForSeconds(0.5f);
            view.LookAt(target);
            yield return null;
            yield return null;
            Assert.IsTrue(Physics.Raycast(view.position, view.forward, out var hit, 3f, GameLayers.AimMask,
                QueryTriggerInteraction.Ignore) && hit.transform == target, "aim is off");
        }

        private IEnumerator WaitForTests(int count)
        {
            var giveUpAt = Time.time + 6f;
            while (_tests.Count < count && Time.time < giveUpAt) yield return null;
            Assert.AreEqual(count, _tests.Count, "fireworks that went off");
            // Lets destroyed objects actually go away.
            yield return null;
        }

        // Inactive objects are not found, so null means nothing is being celebrated.
        private static string Toast => GameObject.Find("Reward Toast")?.GetComponentInChildren<TMP_Text>().text;

        // Without those of the ambience, which are always there.
        private static int Sources(FindObjectsInactive inactive) =>
            Object.FindObjectsByType<AudioSource>(inactive).Count(source => source.name.StartsWith("SoundSource"));

        private static int Active<T>() where T : Component => Object.FindObjectsByType<T>().Length;

        private static int All<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include).Length;

        private void OnNotice(NoticeRaised notice) => _notices.Add(notice.Text);

        private void OnApproval(RecipeApproved approval) => _approvals.Add(approval.Recipe.RecipeSignature);
    }
}
