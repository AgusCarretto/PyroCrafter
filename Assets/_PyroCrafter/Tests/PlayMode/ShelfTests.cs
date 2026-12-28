using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Economy;
using PyroCrafter.NPC;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Save;
using PyroCrafter.World;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PyroCrafter.Tests
{
    /// <summary>What goes on the shelves, who may take it, and how it is sold: by hand or by the seller.</summary>
    public sealed class ShelfTests
    {
        private readonly List<string> _notices = new();
        private readonly List<SaleCompleted> _sales = new();
        private Workbench _bench;
        private StandController _stand;
        private StandShelves _shelves;
        private PedestrianAgent _pedestrian;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _notices.Clear();
            _sales.Clear();
            EventBus.Subscribe<NoticeRaised>(OnNotice);
            EventBus.Subscribe<SaleCompleted>(_sales.Add);
            yield return TestScene.LoadNewGame();
            yield return null;
            FindEverything();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            EventBus.Unsubscribe<NoticeRaised>(OnNotice);
            EventBus.Unsubscribe<SaleCompleted>(_sales.Add);
        }

        [Test]
        public void ANewGame_HasNeitherShelvesNorSeller()
        {
            Assert.IsTrue(_shelves.Shelves.All(shelf => !shelf.gameObject.activeSelf));
            Assert.IsFalse(Seller.activeSelf);
            Assert.IsInstanceOf<ManualStandOperator>(_stand.Operator);
        }

        [UnityTest]
        public IEnumerator Shelf_OnlyTakesWhatMayBeSold_WithTheSameWordsAsTheCounter()
        {
            UnlockShelves(1);
            var shelf = _shelves.Shelves[0];
            // Untested, empty and overloaded.
            foreach (var doses in new[] { 1, 0, 5 })
            {
                var rejected = _bench.Make(doses, isApproved: false);
                rejected.Grab(_bench.Hand);
                Assert.IsFalse(shelf.Interact(rejected), $"{doses} doses");
                Assert.IsFalse(shelf.TryPut(rejected, 0));
                Assert.IsTrue(rejected.IsHeld, "stays in the hand");
            }

            Assert.AreEqual(3, _notices.Count);
            _stand.WelcomeCustomer();
            _stand.Interact(_bench.Make(2, isApproved: false));
            Assert.AreEqual(1, _notices.Distinct().Count(), "the same words, whatever is wrong with it");

            var approved = _bench.Make(3);
            Assert.AreEqual(InteractionKind.Tap, shelf.GetInteraction(approved).Kind);
            Assert.IsTrue(shelf.Interact(approved));
            Assert.AreSame(approved, shelf.ItemAt(0));
            Assert.AreEqual(4, _notices.Count);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Shelves_HoldSix_ThenTwelve_AndNoMore()
        {
            UnlockShelves(1);
            Assert.IsFalse(_shelves.Shelves[1].gameObject.activeSelf, "needs its own skill");
            Fill(_shelves.Shelves[0]);
            _bench.Unlock("more_shelves");
            Assert.IsTrue(_shelves.Shelves[1].gameObject.activeSelf);
            Fill(_shelves.Shelves[1]);

            var shown = _shelves.Shelves.SelectMany(Items).ToArray();
            Assert.AreEqual(12, shown.Distinct().Count());
            yield return new WaitForSeconds(0.5f);
            for (var i = 0; i < shown.Length; i++)
            for (var j = i + 1; j < shown.Length; j++)
                Assert.Greater(Vector3.Distance(shown[i].transform.position, shown[j].transform.position), 0.15f, "one per spot");

            void Fill(StandShelf shelf)
            {
                Assert.AreEqual(6, shelf.SpotCount);
                for (var i = 0; i < shelf.SpotCount; i++) Assert.IsTrue(shelf.Interact(_bench.Make(1)));
                var extra = _bench.Make(1);
                Assert.AreEqual(InteractionKind.Blocked, shelf.GetInteraction(extra).Kind);
                Assert.IsFalse(shelf.Interact(extra));
                Object.DestroyImmediate(extra.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator Customer_ChoosesFromTheShelf_AndThePlayerCharges()
        {
            UnlockShelves(1);
            var (first, second) = (Show(2), Show(1));
            Assert.IsNull(_stand.Reserved);
            _stand.ExpectCustomer();
            Assert.AreSame(first, _stand.Reserved, "already on the way");
            Assert.IsNotNull(Marker);
            Assert.Less(Vector3.Distance(Marker.transform.position, first.transform.position), 0.2f);

            _stand.WelcomeCustomer();
            Assert.AreSame(first, _stand.Reserved);
            Assert.AreEqual(InteractionKind.Tap, _stand.GetInteraction(null).Kind);
            var (price, xp) = (first.Recipe.SalePrice, _bench.Session.Progression.Xp);
            Assert.IsFalse(_stand.Interact(null), "there is nothing in the hand to give up");
            Assert.AreEqual(price, _bench.Session.Wallet.Money);
            Assert.Greater(_bench.Session.Progression.Xp, xp);
            Assert.IsFalse(_stand.HasCustomer);
            Assert.IsNull(Marker);

            _stand.Interact(null);
            yield return null;
            Assert.IsTrue(first == null, "handed over");
            CollectionAssert.AreEqual(new[] { second }, Items(_shelves.Shelves[0]));
            Assert.AreEqual(price, _bench.Session.Wallet.Money, "paid once");
        }

        [UnityTest]
        public IEnumerator GivingUp_LeavesTheItemForTheNextCustomer()
        {
            UnlockShelves(1);
            var item = Show(1);
            for (var visit = 0; visit < 3; visit++)
            {
                _stand.ExpectCustomer();
                if (visit < 2) _stand.WelcomeCustomer();
                Assert.AreSame(item, _stand.Reserved);
                if (visit == 0) _stand.Tick(46f);
                else _stand.CancelVisit();
                Assert.IsFalse(_stand.HasCustomer);
                Assert.IsNull(_stand.Reserved);
                Assert.IsNull(Marker);
                yield return null;
                Assert.IsNull(_stand.Reserved, "nobody is coming");
                Assert.AreSame(item, _shelves.Shelves[0].ItemAt(0));
            }

            Assert.AreEqual(0, _bench.Session.Wallet.Money);
        }

        [UnityTest]
        public IEnumerator Nightfall_ReleasesTheReservation([Values] bool isWaiting)
        {
            UnlockShelves(1);
            var item = Show(1);
            _pedestrian.enabled = true;
            Time.timeScale = 4f;
            yield return WaitUntil(() => _stand.Reserved != null, 7f, "chosen before arriving");
            Assert.IsFalse(_stand.HasCustomer);
            if (isWaiting) yield return WaitUntil(() => _stand.HasCustomer, 35f, "arrives");
            Object.FindAnyObjectByType<DayNightCycleManager>().SkipToNight();
            Assert.IsNull(_stand.Reserved);
            yield return new WaitForSeconds(1f);
            Assert.IsNull(_stand.Reserved);
            Assert.AreSame(item, _shelves.Shelves[0].ItemAt(0));
            Assert.AreEqual(0, _bench.Session.Wallet.Money);
        }

        [UnityTest]
        public IEnumerator TakingTheReservedOne_MakesTheCustomerChooseAgain()
        {
            UnlockShelves(1);
            var (first, second) = (Show(1), Show(2));
            _stand.WelcomeCustomer();
            first.Grab(_bench.Hand);
            Assert.IsNull(_shelves.Shelves[0].ItemAt(0));
            Assert.IsFalse(_stand.TrySellReserved(), "it is in the player's hand now");
            yield return null;
            Assert.AreSame(second, _stand.Reserved);

            second.Grab(_bench.Hand);
            yield return null;
            Assert.IsNull(_stand.Reserved);
            Assert.AreEqual(InteractionKind.Blocked, _stand.GetInteraction(null).Kind);
            var late = Show(3);
            yield return null;
            Assert.AreSame(late, _stand.Reserved, "put out while they waited");
        }

        [UnityTest]
        public IEnumerator SellingFromTheHand_LeavesTheShelfAlone()
        {
            UnlockShelves(1);
            var shown = Show(1);
            var held = _bench.Make(2);
            held.Grab(_bench.Hand);
            _stand.WelcomeCustomer();
            Assert.IsTrue(_stand.Interact(held));
            Assert.AreEqual(2, _sales.Single().Recipe.TotalDoses);
            yield return null;
            Assert.IsTrue(held == null);
            Assert.AreSame(shown, _shelves.Shelves[0].ItemAt(0));
            Assert.IsNull(_stand.Reserved);
        }

        [UnityTest]
        public IEnumerator Seller_ChargesAfterAMoment_OnceForEachCustomer()
        {
            UnlockShelves(1);
            _bench.Unlock("seller");
            Assert.IsTrue(Seller.activeSelf);
            Assert.IsInstanceOf<AutomatedStandOperator>(_stand.Operator);
            for (var i = 0; i < 3; i++) Show(2);
            yield return null;

            var price = Items(_shelves.Shelves[0])[0].Recipe.SalePrice;
            var levelsBefore = TotalXp;
            for (var sale = 1; sale <= 3; sale++)
            {
                _stand.WelcomeCustomer();
                _stand.Tick(2.3f);
                Assert.AreEqual(sale - 1, _sales.Count, "still wrapping it");
                Assert.IsNotNull(GameObject.Find("Service Bar"));
                _stand.Tick(0.3f);
                Assert.AreEqual(sale, _sales.Count);
                Assert.IsFalse(_stand.HasCustomer);
                _stand.Tick(10f);
                Assert.AreEqual(sale, _sales.Count, "nobody to sell to");
                yield return null;
                Assert.IsNull(GameObject.Find("Service Bar"));
                Assert.AreEqual(3 - sale, Items(_shelves.Shelves[0]).Length);
                Assert.AreEqual(3 - sale, Object.FindObjectsByType<FireworkItem>().Length);
            }

            Assert.AreEqual(price * 3, _bench.Session.Wallet.Money);
            Assert.AreEqual(12, TotalXp - levelsBefore, "a quarter of 14, rounded, for each one");
        }

        [UnityTest]
        public IEnumerator Seller_WithEmptyShelves_WaitsLikeAnyoneElse()
        {
            UnlockShelves(1);
            _bench.Unlock("seller");
            _stand.WelcomeCustomer();
            _stand.Tick(10f);
            Assert.IsTrue(_stand.HasCustomer);
            Assert.AreEqual(0, _bench.Session.Wallet.Money);
            Assert.IsNull(GameObject.Find("Service Bar"));

            var held = _bench.Make(1);
            Assert.IsTrue(_stand.Interact(held), "the player can still serve");
            Assert.AreEqual(held.Recipe.SalePrice, _bench.Session.Wallet.Money);

            _stand.WelcomeCustomer();
            Show(1);
            _stand.Tick(1f);
            _stand.Tick(2f);
            Assert.AreEqual(2, _sales.Count, "restocked while they waited");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Seller_WhoseItemIsTaken_StartsOverWithTheNextOne()
        {
            UnlockShelves(1);
            _bench.Unlock("seller");
            var first = Show(1);
            Show(2);
            _stand.WelcomeCustomer();
            _stand.Tick(2f);
            first.Grab(_bench.Hand);
            _stand.Tick(2f);
            Assert.IsEmpty(_sales);
            _stand.Tick(0.6f);
            Assert.AreEqual(2, _sales.Single().Recipe.TotalDoses);
            yield return null;
            Assert.IsTrue(first != null && first.IsHeld);
        }

        [UnityTest]
        public IEnumerator WithASeller_CustomersAreServedWhileThePlayerIsAway()
        {
            UnlockShelves(1);
            _bench.Unlock("seller");
            Show(1);
            Show(1);
            _pedestrian.enabled = true;
            Time.timeScale = 6f;
            yield return WaitUntil(() => _sales.Count == 2, 120f, "two sales");
            // The alert takes a moment to slide away.
            yield return new WaitForSeconds(1.5f);
            Assert.IsEmpty(Items(_shelves.Shelves[0]));
            Assert.IsNull(GameObject.Find("Stand Alert"));
        }

        [UnityTest]
        public IEnumerator ShelvesHandAndSkills_ComeBack_NothingLostNorRepeated()
        {
            _bench.Unlock("quick_hands", "shelves", "more_shelves", "carry_more", "carry_three", "seller");
            _shelves.Shelves[0].TryPut(_bench.Make(1), 0);
            _shelves.Shelves[0].TryPut(_bench.Make(2), 4);
            _shelves.Shelves[1].TryPut(_bench.Make(3), 5);
            var hand = Object.FindAnyObjectByType<PlayerInteractor>();
            foreach (var doses in new[] { 3, 0, 1 }) Assert.IsTrue(hand.TryHold(_bench.Make(doses)));
            _bench.Make(2).PlaceOn(new Vector3(0f, 0.06f, 0f), Quaternion.identity);
            _stand.WelcomeCustomer();

            // Twice, so what was restored is saved just as well.
            for (var round = 0; round < 2; round++)
            {
                Object.FindAnyObjectByType<SaveService>().Save();
                yield return TestScene.Reload();
                yield return null;
                FindEverything();
                yield return new WaitForSeconds(0.3f);

                Assert.AreEqual(7, Object.FindObjectsByType<FireworkItem>().Length);
                Assert.AreEqual(1, _shelves.Shelves[0].ItemAt(0).Recipe.TotalDoses);
                Assert.AreEqual(2, _shelves.Shelves[0].ItemAt(4).Recipe.TotalDoses);
                Assert.AreEqual(3, _shelves.Shelves[1].ItemAt(5).Recipe.TotalDoses);
                Assert.AreEqual(3, _shelves.Shelves.Sum(shelf => Items(shelf).Length));
                hand = Object.FindAnyObjectByType<PlayerInteractor>();
                CollectionAssert.AreEqual(new[] { 3, 0, 1 }, hand.Held.Select(item => ((FireworkItem)item).Recipe.TotalDoses));
                Assert.IsTrue(hand.Held.All(item => ((FireworkItem)item).IsHeld));
                Assert.IsInstanceOf<AutomatedStandOperator>(_stand.Operator);
                Assert.IsTrue(Seller.activeSelf);
                Assert.IsNull(_stand.Reserved);
            }
        }

        [UnityTest]
        public IEnumerator SavedItemsWithoutAPlace_EndUpOnTheDesk()
        {
            _bench.Unlock("quick_hands", "carry_more", "shelves");
            _shelves.Shelves[0].TryPut(_bench.Make(1), 0);
            var hand = Object.FindAnyObjectByType<PlayerInteractor>();
            hand.TryHold(_bench.Make(1));
            hand.TryHold(_bench.Make(2));
            // As if the skills had been taken out of the game.
            Object.FindAnyObjectByType<SaveService>().Save();
            var path = System.IO.Path.Combine(SaveService.Folder, "save.json");
            var json = System.IO.File.ReadAllText(path);
            json = json.Replace("\"carry_more\"", "\"gone_1\"").Replace("\"shelves\",", "\"gone_2\",").Replace("\"shelves\"\n", "\"gone_2\"\n").Replace("\"shelves\"]", "\"gone_2\"]");
            System.IO.File.WriteAllText(path, json);
            yield return TestScene.Reload();
            yield return null;
            FindEverything();
            yield return new WaitForSeconds(0.5f);

            Assert.IsFalse(_shelves.Shelves[0].gameObject.activeSelf);
            var all = Object.FindObjectsByType<FireworkItem>();
            Assert.AreEqual(3, all.Length);
            Assert.AreEqual(1, all.Count(item => item.IsHeld));
            foreach (var item in all.Where(item => !item.IsHeld))
                Assert.Less(Vector3.Distance(item.transform.position, _bench.Station.transform.position), 1.5f);
        }

        [UnityTest]
        public IEnumerator Serving_DoesNotAllocatePerFrame()
        {
            UnlockShelves(1);
            _bench.Unlock("seller");
            var item = Show(1);
            var held = _bench.Make(2);
            _stand.WelcomeCustomer();
            yield return null;
            Assert.AreSame(item, _stand.Reserved);
            AllocationAssert.IsFree(() => _stand.Tick(0.01f), "serving");
            AllocationAssert.UpdateIsFree(Object.FindAnyObjectByType<SellerAgent>());
            AllocationAssert.IsFree(() => _shelves.Shelves[0].GetInteraction(held), "aiming at a shelf");
            AllocationAssert.IsFree(() => _stand.GetInteraction(null), "aiming at the counter");
            Object.DestroyImmediate(item.gameObject);
            AllocationAssert.IsFree(() => _stand.Tick(0.01f), "waiting for something to be put out");
        }

        // Inactive objects are not found, so null means it is hidden.
        private static GameObject Marker => GameObject.Find("Reserved Marker");

        private static GameObject Seller => Object.FindAnyObjectByType<SellerAgent>().transform.Find("Body").gameObject;

        private int TotalXp
        {
            get
            {
                var progression = _bench.Session.Progression;
                return progression.Level * 100000 + progression.Xp;
            }
        }

        private void FindEverything()
        {
            _bench = new Workbench();
            _stand = Object.FindAnyObjectByType<StandController>();
            _shelves = Object.FindAnyObjectByType<StandShelves>();
            // Off, so customers only come when a test says so.
            _pedestrian = Object.FindAnyObjectByType<PedestrianAgent>();
            _pedestrian.enabled = false;
        }

        private void UnlockShelves(int count)
        {
            _bench.Unlock("quick_hands", "shelves");
            if (count > 1) _bench.Unlock("more_shelves");
        }

        private FireworkItem Show(int doses)
        {
            var item = _bench.Make(doses);
            Assert.IsTrue(_shelves.Shelves[0].Interact(item));
            return item;
        }

        private static FireworkItem[] Items(StandShelf shelf) =>
            Enumerable.Range(0, shelf.SpotCount).Select(shelf.ItemAt).Where(item => item != null).ToArray();

        private static IEnumerator WaitUntil(Func<bool> condition, float seconds, string what)
        {
            var giveUpAt = Time.time + seconds;
            while (!condition() && Time.time < giveUpAt) yield return null;
            Assert.IsTrue(condition(), what);
        }

        private void OnNotice(NoticeRaised notice) => _notices.Add(notice.Text);
    }
}
