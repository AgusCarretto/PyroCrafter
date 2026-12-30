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
using PyroCrafter.Save;
using PyroCrafter.Workshop;
using PyroCrafter.World;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PyroCrafter.Tests
{
    /// <summary>The maker and the one who carries things, in the real house: what they make, move, wait for and save.</summary>
    public sealed class StaffTests
    {
        private static readonly string[] Hiring = { "quick_hands", "shelves", "seller", "maker", "logistics" };

        private readonly List<SaleCompleted> _sales = new();
        private Workbench _desk;
        private MakerAgent _maker;
        private LogisticsAgent _logistics;
        private StandShelves _shelves;
        private DeliveryPoint _delivery;
        private PedestrianAgent _pedestrian;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _sales.Clear();
            yield return TestScene.LoadNewGame();
            yield return Settle();
            EventBus.Subscribe<SaleCompleted>(_sales.Add);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            EventBus.Unsubscribe<SaleCompleted>(_sales.Add);
        }

        [UnityTest]
        public IEnumerator WholeLoop_Hire_Make_Carry_Sell_Restock_SaveAndReload()
        {
            Assert.IsFalse(IsThere("Maker/Tray") || IsThere("Maker/Agent/Body") || IsThere("Logistics/Agent/Body"));
            EventBus.Publish(new SkillTreeToggled(true));
            yield return null;
            for (var i = 0; i < 3; i++) ClickDev("[DEV] +5 SP");
            foreach (var skill in Hiring)
            {
                Button(skill).onClick.Invoke();
                Assert.AreEqual("Desbloqueado", Status(skill));
            }

            Button("Skill Tree/Close").onClick.Invoke();
            Assert.IsTrue(IsThere("Maker/Tray") && IsThere("Maker/Agent/Body") && IsThere("Logistics/Agent/Body"));

            Time.timeScale = 8f;
            yield return new WaitForSeconds(40f);
            Assert.IsEmpty(Fireworks, "nothing has been approved yet");
            var approved = _desk.Craft(2);
            EventBus.Publish(new FireworkTested(approved.Recipe, Vector3.zero));
            approved.Consume();
            Assert.AreEqual((9, 18, 9), Stock);

            _pedestrian.enabled = true;
            yield return WaitUntil(() => _sales.Count == 2, 260f, "two sales without the player touching anything");
            Assert.IsTrue(_sales.All(sale => sale.Recipe.RecipeSignature == approved.Recipe.RecipeSignature));
            _pedestrian.enabled = false;

            // Every unit came out of the supplies, and is still somewhere or was sold.
            Assert.IsEmpty(_delivery.Boxes);
            var made = 9 - _desk.Units(_desk.Casing);
            Assert.AreEqual((9 - made, 18 - made * 2, 9 - made), Stock);
            Assert.AreEqual(made, Fireworks.Length + _sales.Count);

            // An order. The powder is already low enough for the whole box.
            _maker.Work.TogglePause();
            _desk.Session.Wallet.AddMoney(100m);
            while (_desk.Units(_desk.Jar) > 3) _desk.Session.Stock.TryTake(_desk.Jar.Component);
            Object.FindAnyObjectByType<ShopComputer>().Interact(null);
            Button("Restock Shop/BlackPowderPack/Buy").onClick.Invoke();
            Button("Restock Shop/Close").onClick.Invoke();
            Assert.AreEqual(1, _delivery.Boxes.Count);
            yield return WaitUntil(() => _logistics.Work.Carried is SupplyBox, 60f, "picking up the box");
            var total = Fireworks.Length;
            Object.FindAnyObjectByType<SaveService>().Save();

            Time.timeScale = 1f;
            yield return TestScene.Reload();
            yield return Settle();
            Time.timeScale = 8f;
            Assert.IsNull(_logistics.Work.Carried);
            Assert.AreEqual(20, _delivery.Boxes.Single().Units, "back at the door, once");
            Assert.AreEqual((3, total), (_desk.Units(_desk.Jar), Fireworks.Length));
            Assert.IsTrue(_maker.Work.IsPaused);
            // 17 fit and 3 are left, which go back to the door.
            yield return WaitUntil(() => _delivery.Boxes.Single().Units == 3 && !_delivery.Boxes[0].IsHeld, 90f, "refilling the jar");
            Assert.AreEqual(20, _desk.Units(_desk.Jar));
            Assert.IsTrue(_delivery.IsWaiting(_delivery.Boxes.Single()));
        }

        [UnityTest]
        public IEnumerator Maker_FillsTheTray_AndWaits_WithoutTouchingThePlayersWork()
        {
            _desk.Unlock("seller", "maker", "penny_cracker_2");
            _desk.Load(3, 1);
            var recipe = Approve(1, 2);
            Assert.AreEqual((9, 16, 9, 10), (_desk.Units(_desk.Casing), _desk.Units(_desk.Jar), _desk.Units(_desk.Separator), _desk.Units(_desk.Fuse)));
            Time.timeScale = 10f;
            yield return new WaitForSeconds(20f);
            Assert.IsEmpty(Fireworks, "slower than that");
            yield return WaitUntil(() => _maker.Work.State != MakerState.Making, 220f, "running out of something or of room");

            // 16 measures are 5 units and one left over.
            Assert.AreEqual(MakerState.NoStock, _maker.Work.State);
            Assert.AreEqual((4, 1, 4, 5), (_desk.Units(_desk.Casing), _desk.Units(_desk.Jar), _desk.Units(_desk.Separator), _desk.Units(_desk.Fuse)));
            Assert.AreEqual(5, OnTheTray.Length);
            _desk.Session.Stock.Add(_desk.Jar.Component, 10);
            yield return WaitUntil(() => OnTheTray.Length == 6, 40f, "the sixth one");
            yield return new WaitForSeconds(60f);
            Assert.AreEqual(MakerState.TrayFull, _maker.Work.State);
            Assert.AreEqual((6, 3, 8), (Fireworks.Length, _desk.Units(_desk.Casing), _desk.Units(_desk.Jar)));
            foreach (var item in OnTheTray)
            {
                Assert.AreEqual((recipe.RecipeSignature, ProductStatus.ApprovedForSale), (item.Recipe.RecipeSignature, item.Status));
                Assert.AreEqual(GameLayers.Interactable, item.gameObject.layer);
            }

            Assert.AreEqual((AssemblyStep.Open, 2, 1), (_desk.Station.Step, _desk.Station.Chambers.Count, _desk.Station.DoseCount), "just as the player left it");
            _desk.Station.Interact(null);
            _desk.Use(_desk.Fuse);
            Assert.AreEqual(7, Fireworks.Length);

            // Taking one makes room for another.
            OnTheTray[2].Grab(_desk.Hand);
            yield return WaitUntil(() => _maker.Work.State == MakerState.TrayFull, 40f, "filling the gap");
            Assert.AreEqual((8, 2, 5), (Fireworks.Length, _desk.Units(_desk.Casing), _desk.Units(_desk.Jar)));
        }

        [UnityTest]
        public IEnumerator Boxes_GoToTheirOwnBench_AndTheRestComesBackToTheDoor()
        {
            _desk.Unlock(Hiring);
            _desk.Unlock("penny_cracker_2", "penny_cracker_3", "bombs", "rockets");
            var (bombs, rockets) = (new Workbench(ShellKind.Capsule), new Workbench(ShellKind.Rocket));
            Spend(bombs.Casing, 10);
            Spend(rockets.Stick, 6);
            Spend(_desk.Fuse, 2);
            Order((bombs.Casing, 10), (rockets.Stick, 10), (_desk.Fuse, 10));
            Time.timeScale = 6f;
            var held = new HashSet<string>();
            var goingHome = 0;
            yield return WaitUntil(() =>
            {
                if (_logistics.Work.Carried is SupplyBox box) held.Add(box.Component.Id);
                goingHome = _logistics.Work.Target == null && _logistics.Work.Carried == null ? goingHome + 1 : 0;
                return goingHome > 200;
            }, 150f, "all of it");

            CollectionAssert.AreEquivalent(new[] { bombs.Casing.Component.Id, rockets.Stick.Component.Id }, held, "ten fuses are not worth the trip for two");
            Assert.AreEqual((10, 10, 8), (_desk.Units(bombs.Casing), _desk.Units(rockets.Stick), _desk.Units(_desk.Fuse)));
            CollectionAssert.AreEquivalent(new[] { (rockets.Stick.Component, 4), (_desk.Fuse.Component, 10) }, _delivery.Boxes.Select(box => (box.Component, box.Units)));
            Assert.IsTrue(_delivery.Boxes.All(_delivery.IsWaiting));
            yield return WaitUntil(IsResting, 30f, "back in the corner");
        }

        [UnityTest]
        public IEnumerator WhatThePlayerTakes_IsThePlayers()
        {
            _desk.Unlock(Hiring);
            var recipe = Approve(1);
            _maker.Work.TogglePause();
            var item = Finish(recipe);
            Order((_desk.Jar, 20));
            Spend(_desk.Jar, 20);
            yield return new WaitForSeconds(0.5f);
            var box = _delivery.Boxes.Single();
            Assert.AreSame(box, _logistics.Work.Target, "boxes first");
            var player = Object.FindAnyObjectByType<PlayerInteractor>();
            Assert.IsTrue(player.TryHold(box));
            yield return null;
            Assert.AreSame(item, _logistics.Work.Target);
            Time.timeScale = 6f;
            yield return WaitUntil(() => _logistics.Work.Carried != null, 40f, "picking up the firework");
            Assert.AreSame(item, _logistics.Work.Carried);
            Assert.IsTrue(item.IsHeld);
            CollectionAssert.AreEqual(new[] { box }, player.Held);

            // Left inside the house, it is the player's business.
            box.Drop(new Vector3(0f, 0.3f, -1.5f), Quaternion.identity);
            yield return WaitUntil(() => _shelves.Holds(item), 40f, "putting it on the shelf");
            yield return WaitUntil(IsResting, 40f, "going back");
            Assert.AreEqual((20, 0), (_delivery.Boxes.Single().Units, _desk.Units(_desk.Jar)));
            Assert.Less(Vector3.Distance(box.transform.position, new Vector3(0f, 0.15f, -1.5f)), 0.5f);

            // Loose fireworks, approved or not, in the yard or on the desk, stay where they are.
            var loose = new[] { _desk.Make(1), _desk.Make(2, isApproved: false) };
            loose[1].PlaceOn(new Vector3(0f, 0.03f, -11f), Quaternion.identity);
            yield return new WaitForSeconds(5f);
            Assert.IsTrue(loose.All(firework => !firework.IsHeld));
            Assert.IsNull(_logistics.Work.Target);
        }

        [UnityTest]
        public IEnumerator ABoxInThePlayersHand_IsLeftAlone_EvenWhereOrdersArrive()
        {
            _desk.Unlock(Hiring);
            Spend(_desk.Jar, 20);
            Order((_desk.Jar, 20));
            yield return new WaitForSeconds(0.5f);
            var box = _delivery.Boxes.Single();
            Assert.AreSame(box, _logistics.Work.Target);
            var arrival = box.transform.position;
            var player = Object.FindAnyObjectByType<PlayerInteractor>();
            Assert.IsTrue(player.TryHold(box));
            yield return new WaitForSeconds(0.5f);
            // From the garden and facing the house, so no wall pushes them away.
            var body = player.GetComponentInParent<CharacterController>();
            body.transform.rotation = Quaternion.LookRotation(Vector3.back);
            Stand(body, body.transform.position + Flat(arrival - box.transform.position));
            // Physics has to find out about each move, or the box shows up halfway between both places.
            yield return new WaitForSeconds(0.1f);
            Assert.Less(Vector3.Distance(Flat(arrival), Flat(box.transform.position)), 0.1f, "right over the place it was in");
            Assert.IsNull(_logistics.Work.Target);

            box.Drop(box.transform.position, Quaternion.identity);
            yield return new WaitForSeconds(0.1f);
            Assert.AreSame(box, _logistics.Work.Target, "once it is let go of there, it is waiting again");
        }

        [UnityTest]
        public IEnumerator SavedHalfway_NothingIsLostNorRepeated([Values] bool isPaused)
        {
            _desk.Unlock(Hiring);
            _desk.Unlock("penny_cracker_2");
            Approve(3);
            var chosen = Approve(1, 1);
            _maker.Work.ChooseNext();
            _maker.Work.ChooseNext();
            _maker.Work.Restore(chosen.RecipeSignature, true, 0.6f);
            for (var i = 0; i < 3; i++) Finish(chosen);
            Time.timeScale = 6f;
            yield return WaitUntil(() => _logistics.Work.Carried != null, 40f, "picking one up");
            if (isPaused) _logistics.Work.TogglePause();
            Assert.AreEqual((2, 3), (OnTheTray.Length, Fireworks.Length));
            Object.FindAnyObjectByType<SaveService>().Save();
            Time.timeScale = 1f;

            // Twice, so what was restored is saved just as well.
            for (var round = 0; round < 2; round++)
            {
                yield return TestScene.Reload();
                yield return Settle();
                Assert.AreEqual((3, 3), (OnTheTray.Length, Fireworks.Length));
                Assert.IsTrue(OnTheTray.All(item => item.Status == ProductStatus.ApprovedForSale && item.Recipe.RecipeSignature == chosen.RecipeSignature));
                Assert.AreEqual((chosen.RecipeSignature, true, isPaused), (_maker.Work.ChosenSignature, _maker.Work.IsPaused, _logistics.Work.IsPaused));
                Assert.AreEqual(0.6f, _maker.Work.Progress, 0.001f);
                Object.FindAnyObjectByType<SaveService>().Save();
            }

            Time.timeScale = 6f;
            if (isPaused)
            {
                yield return new WaitForSeconds(10f);
                Assert.AreEqual(3, OnTheTray.Length);
                _logistics.Work.TogglePause();
            }

            yield return WaitUntil(() => OnTheTray.Length == 0 && _logistics.Work.Carried == null, 150f, "all three on the shelf");
            Assert.AreEqual(3, Fireworks.Count(_shelves.Holds));
        }

        [UnityTest]
        public IEnumerator PausedOnTheWay_TheyDeliverFirst_ThenRest()
        {
            _desk.Unlock(Hiring);
            var recipe = Approve(1);
            _maker.Work.TogglePause();
            for (var i = 0; i < 2; i++) Finish(recipe);
            Time.timeScale = 6f;
            yield return WaitUntil(() => _logistics.Work.Carried != null, 40f, "picking one up");
            _logistics.Interact(null);
            Assert.IsTrue(_logistics.Work.IsPaused);
            yield return WaitUntil(IsResting, 60f, "resting");
            Assert.AreEqual((1, 1), (OnTheTray.Length, Fireworks.Count(_shelves.Holds)));
            StringAssert.Contains("Pausado", _logistics.GetInteraction(null).Status);
            Assert.AreEqual("Reanudar", _logistics.GetInteraction(null).Label);
        }

        [UnityTest]
        public IEnumerator EveryWay_IsClearOfWallsAndFurniture_AndEndsWithinReach()
        {
            _desk.Unlock(Hiring);
            _desk.Unlock("more_shelves", "penny_cracker_2", "penny_cracker_3", "bombs", "rockets", "fountains");
            // They open it when they get there.
            Object.FindAnyObjectByType<GarageDoor>().Interact(null);
            yield return new WaitForSeconds(1.2f);
            Physics.SyncTransforms();
            var waypoints = GameObject.Find("Logistics/Hall").GetComponentsInChildren<Transform>();
            Assert.AreEqual(17, waypoints.Length);
            foreach (var waypoint in waypoints)
            {
                Assert.IsTrue(Physics.Raycast(waypoint.position + Vector3.up * 0.5f, Vector3.down, out var ground, 1f, 1 << GameLayers.Default));
                Assert.AreEqual(0.5f, ground.distance, 0.02f, $"{waypoint.name} is not on the ground");
                Assert.Less(waypoint.position.z, 8f, "the sidewalk is for the customers");
                if (waypoint.name == "Hall") continue;
                var (from, way) = (waypoint.parent.position, waypoint.position - waypoint.parent.position);
                // Shoulders and head. Whatever is lower than a knee does not stop anyone from walking by.
                var hits = Physics.CapsuleCastAll(from + Vector3.up * 0.45f, from + Vector3.up * 1.5f, 0.2f, way.normalized, way.magnitude,
                    GameLayers.AimMask, QueryTriggerInteraction.Ignore).Where(hit => hit.collider.GetComponentInParent<LogisticsAgent>() == null);
                CollectionAssert.IsEmpty(hits.Select(hit => hit.collider.name), $"on the way to {waypoint.name}");
            }

            Assert.Less(Vector3.Distance(Flat("By the Tray"), Flat(OnTheTraySpot(0))), 1f);
            Assert.Less(Vector3.Distance(Flat("By Bench 3"), Flat(new Workbench(ShellKind.Rocket).Stick.transform.position)), 1.3f);
            Assert.Less(Vector3.Distance(Flat("By Bench 4"), Flat(new Workbench(ShellKind.Fountain).Station.transform.position)), 1.3f);
            Assert.Less(Vector3.Distance(Flat("By Shelf 1"), Flat(_shelves.Shelves[0].PositionOf(0))), 0.9f);
            Assert.Less(Vector3.Distance(Flat("By Shelf 2"), Flat(_shelves.Shelves[1].PositionOf(5))), 0.9f);

            // Nor can the customers come in: their ground is still only the sidewalk.
            foreach (var waypoint in waypoints) Assert.IsFalse(NavMesh.SamplePosition(waypoint.position, out _, 0.12f, NavMesh.AllAreas), waypoint.name);
        }

        [UnityTest]
        public IEnumerator Staff_CanBeTalkedTo_ButNeverBlockThePlayer()
        {
            _desk.Unlock(Hiring);
            yield return null;
            Physics.SyncTransforms();
            var body = Camera.main.GetComponentInParent<CharacterController>();
            body.GetComponent<FirstPersonController>().enabled = false;
            // Straight through the one in the corner, and out of the maker's place.
            Stand(body, new Vector3(0.55f, 0.06f, 1.2f));
            yield return Walk(body, new Vector3(0.55f, 0f, 2.05f));
            Stand(body, new Vector3(-2.62f, 0.06f, 2.02f));
            yield return null;
            yield return Walk(body, new Vector3(-2.62f, 0f, 1.3f));

            foreach (var agent in new Component[] { _maker, _logistics })
            {
                var chest = agent.transform.position + Vector3.up * 1.2f;
                Assert.IsTrue(Physics.Raycast(chest + new Vector3(0.4f, 0.3f, -1.2f), new Vector3(-0.4f, -0.3f, 1.2f), out var hit, 3f, GameLayers.AimMask));
                Assert.AreSame(agent, hit.collider.GetComponentInParent<IInteractable>());
            }
        }

        [UnityTest]
        public IEnumerator Working_DoesNotAllocatePerFrame()
        {
            _desk.Unlock(Hiring);
            Approve(1);
            var recipe = Approve(2);
            Finish(recipe);
            Order((_desk.Fuse, 10));
            yield return new WaitForSeconds(0.5f);
            AllocationAssert.UpdateIsFree(_maker);
            AllocationAssert.UpdateIsFree(_logistics);
            AllocationAssert.IsFree(() => _maker.GetInteraction(null), "aiming at the maker");
            AllocationAssert.IsFree(() => _logistics.GetInteraction(null), "aiming at the other one");
            Time.timeScale = 6f;
            yield return WaitUntil(() => _logistics.Work.Carried != null, 40f, "picking it up");
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.6f);
            AllocationAssert.UpdateIsFree(_logistics);
        }

        private FireworkItem[] Fireworks => Object.FindObjectsByType<FireworkItem>();

        private FireworkItem[] OnTheTray =>
            Enumerable.Range(0, _maker.Tray.SpotCount).Select(_maker.Tray.ItemAt).Where(item => item != null).ToArray();

        private (int, int, int) Stock => (_desk.Units(_desk.Casing), _desk.Units(_desk.Jar), _desk.Units(_desk.Fuse));

        private bool IsResting() => _logistics.Work.Carried == null
                                    && Vector3.Distance(_logistics.transform.position, GameObject.Find("Rest Spot").transform.position) < 0.01f;

        private Vector3 OnTheTraySpot(int spot) => _maker.Tray.PositionOf(spot);

        private static Vector3 Flat(string waypoint) => Flat(GameObject.Find(waypoint).transform.position);

        private static Vector3 Flat(Vector3 point) => new(point.x, 0f, point.z);

        /// <summary>As if it had gone off well in the yard. Nothing is spent.</summary>
        private FireworkRecipe Approve(params int[] doses)
        {
            var recipe = new FireworkRecipe((ShellSO)_desk.Casing.Component,
                doses.Select(count => new[] { new ChemicalDose((ChemicalSO)_desk.Jar.Component, count) }), (FuseSO)_desk.Fuse.Component);
            EventBus.Publish(new FireworkTested(recipe, Vector3.zero));
            return recipe;
        }

        /// <summary>One already on the tray, without spending any supplies.</summary>
        private FireworkItem Finish(FireworkRecipe recipe)
        {
            var item = _desk.Station.Create(recipe);
            Assert.IsTrue(_maker.Tray.TryPut(item));
            return item;
        }

        private void Spend(CraftPart part, int units)
        {
            for (var i = 0; i < units; i++) Assert.IsTrue(_desk.Session.Stock.TryTake(part.Component));
        }

        private static void Order(params (CraftPart Part, int Units)[] items) =>
            EventBus.Publish(new OrderPlaced(items.Select(item => new SupplyAmount(item.Part.Component, item.Units)).ToArray()));

        private IEnumerator Settle()
        {
            yield return null;
            _desk = new Workbench();
            _maker = Object.FindAnyObjectByType<MakerAgent>();
            _logistics = Object.FindAnyObjectByType<LogisticsAgent>();
            _shelves = Object.FindAnyObjectByType<StandShelves>();
            _delivery = Object.FindAnyObjectByType<DeliveryPoint>();
            _pedestrian = Object.FindAnyObjectByType<PedestrianAgent>();
            // Off, so customers only come when a test says so.
            _pedestrian.enabled = false;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float seconds, string what)
        {
            for (var until = Time.time + seconds; Time.time < until;)
            {
                if (condition()) yield break;
                yield return null;
            }

            Assert.Fail($"Timed out waiting for: {what}");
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

        // With a path, Find also returns what is inactive.
        private static bool IsThere(string path) => GameObject.Find(path) is { activeInHierarchy: true };

        private static string Status(string skill) => GameObject.Find($"{skill}/Status").GetComponent<TMP_Text>().text;

        private static Button Button(string path) => GameObject.Find(path).GetComponent<Button>();
    }
}
