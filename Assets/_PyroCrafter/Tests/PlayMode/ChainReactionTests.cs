using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.NPC;
using PyroCrafter.Pyrotechnics;
using UnityEngine;
using UnityEngine.TestTools;

namespace PyroCrafter.Tests
{
    public sealed class ChainReactionTests
    {
        private static readonly Vector3 Middle = new(0f, 0.05f, -9f);

        private readonly List<FireworkTested> _tests = new();
        private readonly List<FireworkRewarded> _rewards = new();
        private Workbench _desk;
        private ChainReaction _chain;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _tests.Clear();
            _rewards.Clear();
            yield return TestScene.LoadNewGame();
            yield return null;
            Object.FindAnyObjectByType<PedestrianAgent>().enabled = false;
            _desk = new Workbench();
            _chain = Object.FindAnyObjectByType<ChainReaction>();
            EventBus.Subscribe<FireworkTested>(_tests.Add);
            EventBus.Subscribe<FireworkRewarded>(_rewards.Add);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            EventBus.Unsubscribe<FireworkTested>(_tests.Add);
            EventBus.Unsubscribe<FireworkRewarded>(_rewards.Add);
        }

        [UnityTest]
        public IEnumerator Neighbours_CatchFire_TheClosestFirst_AndTheRestDoNot()
        {
            var (near, far) = (Put(Middle + Vector3.right * 0.5f), Put(Middle + Vector3.left * 1.6f));
            var tooFar = Put(Middle + Vector3.forward * 2.4f);
            var held = Put(Middle);
            _desk.Hand.position = Middle + new Vector3(0.3f, 0.3f, 0.3f);
            held.Grab(_desk.Hand);
            // Right at the other side of the edge of the yard, but closer to it than the radius.
            var area = GameObject.Find("Test Zone").GetComponent<BoxCollider>().bounds;
            var outside = Put(Middle);
            yield return Explode(Middle);

            Assert.IsFalse(near.IsLit || far.IsLit, "not at the same instant");
            Assert.AreEqual(2, _chain.PendingCount);
            var from = Time.time;
            float nearAt = 0f, farAt = 0f;
            while (Time.time < from + 0.6f)
            {
                if (nearAt == 0f && near.IsLit) nearAt = Time.time - from;
                if (farAt == 0f && far.IsLit) farAt = Time.time - from;
                yield return null;
            }

            Assert.That(nearAt, Is.InRange(0.12f, 0.3f));
            Assert.That(farAt, Is.InRange(0.28f, 0.45f));
            Assert.Greater(farAt, nearAt + 0.05f);
            Assert.IsFalse(tooFar.IsLit || held.IsLit);

            IEnumerator Explode(Vector3 at)
            {
                // The last one made is the one that starts it, once the one outside has its place.
                outside.PlaceOn(new Vector3(area.max.x + 0.4f, 0.05f, Middle.z), Quaternion.identity);
                var first = Put(at);
                yield return new WaitForSeconds(0.4f);
                first.Ignite();
                yield return WaitForTests(1);
            }
        }

        [UnityTest]
        public IEnumerator OutsideTheYard_NothingCatches_AndNothingStartsAChain()
        {
            var zone = Object.FindAnyObjectByType<TestZone>();
            var edge = GameObject.Find("Test Zone").GetComponent<BoxCollider>().bounds.max.z;
            // By the wall of the house: one at each side of the line.
            var inside = new Vector3(5f, 0.05f, edge - 0.3f);
            var outside = Put(new Vector3(5f, 0.05f, edge + 0.3f));
            outside.GetComponent<Rigidbody>().isKinematic = true;
            Assert.IsFalse(zone.Contains(outside.transform.position));
            var first = Put(inside);
            first.GetComponent<Rigidbody>().isKinematic = true;
            Assert.IsTrue(zone.Contains(first.transform.position));
            first.Ignite();
            yield return WaitForTests(1);
            Assert.AreEqual(0, _chain.PendingCount);
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(outside.IsLit);

            // A bad one does not light anything either.
            var neighbour = Put(Middle + Vector3.right * 0.5f);
            var empty = _desk.Craft(0);
            empty.PlaceOn(Middle, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            empty.Ignite();
            yield return WaitForTests(2);
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(neighbour.IsLit);
        }

        [UnityTest]
        public IEnumerator ALongLine_GoesOffOnce_EachOnePays_AndItEnds()
        {
            const int count = 6;
            var line = Enumerable.Range(0, count).Select(i => Put(new Vector3(i * 1.3f - 3.2f, 0.05f, -9f))).ToArray();
            yield return new WaitForSeconds(0.3f);
            line[0].Ignite();
            Time.timeScale = 2f;
            yield return WaitForTests(count);
            Assert.AreEqual(count, _rewards.Count);
            Assert.AreEqual(1, _rewards.Count(reward => reward.IsFirstApproval));
            Assert.IsTrue(_tests.Zip(_tests.Skip(1), (one, next) => one.Position.x < next.Position.x).All(isInOrder => isInOrder), "one after the other");
            yield return new WaitForSeconds(4f);
            Assert.AreEqual((count, 0, 0), (_tests.Count, _chain.PendingCount, Object.FindAnyObjectByType<TestZone>().BurningCount), "and it is over");
        }

        [UnityTest]
        public IEnumerator Pending_AreLeftAlone_IfTheyAreTakenAway()
        {
            var taken = Put(Middle + Vector3.right * 1.5f);
            var sold = Put(Middle + Vector3.left * 1.5f);
            var first = Put(Middle);
            yield return new WaitForSeconds(0.3f);
            first.Ignite();
            yield return WaitForTests(1);
            Assert.AreEqual(2, _chain.PendingCount);
            taken.Grab(_desk.Hand);
            sold.Consume();
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(taken.IsLit);
            Assert.AreEqual(0, _chain.PendingCount);
        }

        [UnityTest]
        public IEnumerator Crowds_WaitForTheirTurn()
        {
            const int crowd = 14;
            _desk.Unlock("penny_cracker_2");
            var recipe = _desk.Make(1).Recipe;
            for (var i = 0; i < crowd; i++)
                _desk.Station.RestoreOnDesk(recipe).PlaceOn(Middle + Quaternion.Euler(0f, i * 360f / crowd, 0f) * Vector3.forward * (0.7f + i % 2 * 0.6f), Quaternion.identity);
            var first = _desk.Station.RestoreOnDesk(recipe);
            first.PlaceOn(Middle, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            first.Ignite();
            var zone = Object.FindAnyObjectByType<TestZone>();
            var most = 0;
            Time.timeScale = 2f;
            for (var until = Time.time + 40f; _tests.Count < crowd + 1 && Time.time < until;)
            {
                most = Mathf.Max(most, zone.BurningCount);
                yield return null;
            }

            Assert.AreEqual(crowd + 1, _tests.Count, "all of them, in the end");
            Assert.LessOrEqual(most, 8);
            AllocationAssert.UpdateIsFree(_chain);
        }

        [UnityTest]
        public IEnumerator Lines_LightOneAnother()
        {
            _desk.Unlock("penny_cracker_2", "penny_cracker_3", "bombs", "rockets", "fountains");
            var bomb = new Workbench(ShellKind.Capsule).Craft("PR");
            var volcano = new Workbench(ShellKind.Fountain).Craft("PPV");
            var rocket = new Workbench(ShellKind.Rocket).Craft("PA");
            var first = Put(Middle);
            bomb.PlaceOn(Middle + Vector3.right * 1.3f, Quaternion.identity);
            volcano.PlaceOn(Middle + Vector3.right * 2.6f, Quaternion.identity);
            rocket.PlaceOn(Middle + Vector3.right * 3.9f, Quaternion.identity);
            yield return new WaitForSeconds(0.4f);
            first.Ignite();
            Time.timeScale = 2f;
            yield return WaitForTests(4);
            Assert.AreEqual(4, _rewards.Count);
            CollectionAssert.AreEquivalent(new[] { ShellKind.Tube, ShellKind.Capsule, ShellKind.Fountain, ShellKind.Rocket }, _tests.Select(test => test.Recipe.Shell.Kind));
        }

        private FireworkItem Put(Vector3 at)
        {
            var item = _desk.Make(1, isApproved: false);
            item.PlaceOn(at, Quaternion.identity);
            return item;
        }

        private IEnumerator WaitForTests(int count)
        {
            for (var until = Time.time + 20f; _tests.Count < count && Time.time < until;) yield return null;
            Assert.GreaterOrEqual(_tests.Count, count, "fireworks that went off");
        }
    }
}
