using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.NPC;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Workshop;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Tests
{
    /// <summary>What is carried first, what is never touched, and that nothing is lost or repeated on the way.</summary>
    public sealed class LogisticsTests
    {
        private readonly TestAssets _assets = new();
        private readonly List<GameObject> _objects = new();
        private GameTextSO _texts;
        private GameSession _session;
        private ShellSO _shell;
        private ChemicalSO _powder;
        private FuseSO _fuse;
        private OutputTray _tray;
        private StandShelf _shelf;
        private Transform _hands, _byTheTray, _byTheShelf;
        private FakeBoxes _boxes;
        private LogisticsWork _work;

        [SetUp]
        public void SetUp()
        {
            _texts = _assets.Asset<GameTextSO>();
            _shell = _assets.Asset<ShellSO>(("id", "shell"), ("maxDoses", 3));
            _powder = _assets.Asset<ChemicalSO>(("id", "powder"));
            _fuse = _assets.Asset<FuseSO>(("id", "fuse"));
            _session = _assets.Scene<GameSession>(("progressionConfig", _assets.Asset<ProgressionConfigSO>()));
            _tray = _assets.Scene<OutputTray>(("texts", _texts));
            GiveSpots(_tray, 4);
            _shelf = _assets.Scene<StandShelf>(("texts", _texts), ("session", _session));
            GiveSpots(_shelf, 2);
            var shelves = _assets.Scene<StandShelves>(("session", _session));
            var so = new SerializedObject(shelves);
            so.FindProperty("shelves").arraySize = 1;
            so.FindProperty("shelves.Array.data[0]").objectReferenceValue = _shelf;
            so.ApplyModifiedPropertiesWithoutUndo();

            _hands = Make("Hands").transform;
            _byTheTray = Make("By the tray").transform;
            _byTheShelf = Make("By the shelf").transform;
            _boxes = new FakeBoxes { Door = Make("Door").transform, Bench = Make("Bench").transform };
            _work = new LogisticsWork(_hands, _boxes, new ShelfLine(_tray, _byTheTray, shelves, new[] { _byTheShelf }));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _objects) Object.DestroyImmediate(item);
            _objects.Clear();
            _assets.DestroyAll();
        }

        [Test]
        public void Boxes_GoBeforeTheShelves()
        {
            var firework = OnTray(1);
            _boxes.Waiting.Add(new FakeBox());
            Assert.AreEqual(_boxes.Door, NextStop());
            Reach();
            Assert.AreEqual(_boxes.Bench, NextStop());
            Reach();
            Assert.AreEqual(1, _boxes.Delivered);

            Assert.AreEqual(_byTheTray, NextStop());
            Reach();
            Assert.AreSame(firework, _work.Carried);
            _boxes.Waiting.Add(new FakeBox());
            Assert.AreEqual(_byTheShelf, NextStop(), "one thing at a time: first what is already in the hands");
            Reach();
            Assert.AreSame(firework, _shelf.ItemAt(0));
            Assert.AreEqual(_boxes.Door, NextStop());
        }

        [Test]
        public void EverythingOnTheTray_EndsUpOnTheShelf_OneByOne_UntilItIsFull()
        {
            var all = new[] { OnTray(1), OnTray(2), OnTray(3) };
            for (var trip = 1; trip <= 2; trip++)
            {
                Assert.AreEqual(_byTheTray, NextStop());
                Reach();
                Assert.AreEqual(_byTheShelf, NextStop());
                Reach();
                Assert.AreEqual((trip, 3 - trip), (OnShelf, OnTheTray));
            }

            Assert.IsNull(NextStop(), "no room left on the shelf");
            CollectionAssert.AreEquivalent(all, _shelf.GetComponentsInChildren<FireworkItem>().Concat(_tray.GetComponentsInChildren<FireworkItem>()));
        }

        [Test]
        public void WhatWasNeverApproved_IsLeftAlone()
        {
            OnTray(1, isApproved: false);
            OnTray(0, isApproved: false);
            Assert.IsNull(NextStop());
            var good = OnTray(2);
            NextStop();
            Reach();
            Assert.AreSame(good, _work.Carried);
            NextStop();
            Reach();
            Assert.IsNull(NextStop());
            Assert.AreEqual((1, 2), (OnShelf, OnTheTray));
        }

        [Test]
        public void IfThePlayerTakesItFirst_TheyLookForSomethingElse()
        {
            var first = OnTray(1);
            Assert.AreEqual(_byTheTray, NextStop());
            Assert.AreSame(first, _work.Target);
            var player = Make("Player").transform;
            first.Grab(player);
            Assert.IsNull(NextStop());
            Assert.IsNull(_work.Target);
            Reach();
            Assert.IsNull(_work.Carried);
            Assert.AreEqual(player, first.transform.parent, "still in the player's hand");

            var second = OnTray(2);
            NextStop();
            Reach();
            Assert.AreSame(second, _work.Carried);
        }

        [Test]
        public void IfTheShelfFillsUpOnTheWay_ItGoesBackToTheTray()
        {
            var item = OnTray(1);
            NextStop();
            Reach();
            var others = new[] { Firework(2), Firework(3) };
            for (var i = 0; i < others.Length; i++) Assert.IsTrue(_shelf.TryPut(others[i], i));
            Assert.AreEqual(_byTheTray, NextStop());

            // And if the tray filled up as well, it stays in their hands until there is somewhere to put it.
            var late = Enumerable.Range(0, 4).Select(_ => OnTray(1)).ToArray();
            Assert.IsNull(NextStop());
            Reach();
            Assert.AreSame(item, _work.Carried);
            late[1].Grab(Make("Player").transform);
            Assert.AreEqual(_byTheTray, NextStop());
            Reach();
            Assert.AreSame(item, _tray.ItemAt(1));
            Assert.IsNull(_work.Carried);
        }

        [Test]
        public void Paused_TheyFinishWhatTheyCarry_AndStartNothingElse()
        {
            OnTray(1);
            OnTray(1);
            NextStop();
            Reach();
            _work.TogglePause();
            Assert.AreEqual(_byTheShelf, NextStop(), "never left holding something the player may need");
            Reach();
            Assert.IsNull(NextStop());
            Assert.AreEqual((1, 1), (OnShelf, OnTheTray));
            _work.TogglePause();
            Assert.AreEqual(_byTheTray, NextStop());
        }

        [TestCase(10, 10, 10, ExpectedResult = false, TestName = "Box_FullSupply")]
        [TestCase(9, 10, 10, ExpectedResult = false, TestName = "Box_RoomForAlmostNothing")]
        [TestCase(9, 10, 1, ExpectedResult = true, TestName = "Box_FitsWhole")]
        [TestCase(5, 10, 10, ExpectedResult = true, TestName = "Box_HalfEmptySupply")]
        [TestCase(0, 20, 20, ExpectedResult = true, TestName = "Box_EmptySupply")]
        public bool ABox_IsWorthTheTrip_IfItFitsOrTheSupplyIsLow(int units, int capacity, int boxUnits) =>
            BoxLine.IsWorthIt(units, capacity, boxUnits, refillBelow: 0.5f);

        [Test]
        public void Route_GoesUpToWhereTheWaysMeet_AndDownAgain()
        {
            var root = Make("Hall").transform;
            var (door, path, desk, room) = (Child(root), Child(null), Child(root), Child(null));
            path.SetParent(door);
            room.SetParent(desk);
            var route = new List<Transform>();
            WaypointRoute.Find(path, room, route);
            CollectionAssert.AreEqual(new[] { path, door, root, desk, room }, route);
            WaypointRoute.Find(room, desk, route);
            CollectionAssert.AreEqual(new[] { room, desk }, route);
            WaypointRoute.Find(door, door, route);
            CollectionAssert.AreEqual(new[] { door }, route);
        }

        private int OnShelf => Enumerable.Range(0, _shelf.SpotCount).Count(spot => _shelf.ItemAt(spot) != null);
        private int OnTheTray => Enumerable.Range(0, _tray.SpotCount).Count(spot => _tray.ItemAt(spot) != null);

        private Transform NextStop()
        {
            _work.Plan();
            return _work.HasStop ? _work.Stop.Waypoint : null;
        }

        private void Reach() => _work.Reach();

        private FireworkItem OnTray(int doses, bool isApproved = true)
        {
            var firework = Firework(doses, isApproved);
            Assert.IsTrue(_tray.TryPut(firework));
            return firework;
        }

        private FireworkItem Firework(int doses, bool isApproved = true)
        {
            var recipe = new FireworkRecipe(_shell, doses == 0 ? new ChemicalDose[0] : new[] { new ChemicalDose(_powder, doses) }, _fuse);
            // A recipe is approved as a whole, so what was not has to be another one.
            if (!isApproved && doses > 0) recipe = new FireworkRecipe(_shell, new[] { recipe.Chambers[0].Doses, recipe.Chambers[0].Doses }, _fuse);
            if (isApproved) _session.Products.RecordTest(recipe);
            var firework = Make("Firework", typeof(BoxCollider)).AddComponent<FireworkItem>();
            TestAssets.Write(firework, ("texts", _texts));
            firework.Initialize(recipe, _session.Products.StatusOf(recipe), null);
            return firework;
        }

        private GameObject Make(string name, params System.Type[] parts)
        {
            var item = new GameObject(name, parts);
            _objects.Add(item);
            return item;
        }

        private Transform Child(Transform parent)
        {
            var child = Make("Waypoint").transform;
            child.SetParent(parent);
            return child;
        }

        private static void GiveSpots(Component rack, int count)
        {
            var so = new SerializedObject(rack);
            so.FindProperty("spots").arraySize = count;
            for (var i = 0; i < count; i++)
            {
                var spot = new GameObject("Spot").transform;
                spot.SetParent(rack.transform);
                so.FindProperty($"spots.Array.data[{i}]").objectReferenceValue = spot;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Real boxes animate themselves, which needs Play Mode. Here only the turn they get matters.</summary>
        private sealed class FakeBoxes : IHaulLine
        {
            public readonly List<FakeBox> Waiting = new();
            public Transform Door, Bench;
            public int Delivered;

            public ICarryable FindNext(out Stop stop)
            {
                stop = new Stop(Door, Vector3.zero);
                return Waiting.FirstOrDefault(box => !box.IsHeld);
            }

            public bool TryFindPlace(ICarryable item, out Stop stop)
            {
                stop = new Stop(Bench, Vector3.zero);
                return true;
            }

            public bool TryPut(ICarryable item)
            {
                Delivered++;
                return Waiting.Remove((FakeBox)item);
            }
        }

        private sealed class FakeBox : ICarryable
        {
            public bool IsHeld;
            public string DisplayName => "box";
            public bool IsStackable => false;
            public void Grab(Transform holdAnchor) => IsHeld = true;
            public void PlaceOn(Vector3 surfacePoint, Quaternion rotation) => IsHeld = false;
            public void Drop(Vector3 position, Quaternion rotation) => IsHeld = false;
        }
    }
}
