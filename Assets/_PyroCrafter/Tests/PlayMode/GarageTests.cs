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

namespace PyroCrafter.Tests
{
    /// <summary>The garage is there from the start: a locked door, and benches under a cover until their line is unlocked.</summary>
    public sealed class GarageTests
    {
        private static readonly Vector3 InFrontOfTheDoor = new(-2.3f, 0.06f, 0.75f);
        private static readonly Vector3 Inside = new(-4.65f, 0.1f, 0.5f);

        private readonly List<string> _notices = new();
        private Workbench _desk;
        private GarageDoor _door;
        private CharacterController _body;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _notices.Clear();
            yield return TestScene.LoadNewGame();
            yield return Settle();
            EventBus.Subscribe<NoticeRaised>(OnNotice);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            EventBus.Unsubscribe<NoticeRaised>(OnNotice);
        }

        [UnityTest]
        public IEnumerator TheDoor_IsLocked_SaysWhy_AndThenOpensAndShuts()
        {
            Assert.IsTrue(_door.IsLocked);
            Assert.IsTrue(IsThere("Garage/Door/Locked") && !IsThere("Garage/Door/Unlocked"), "red");
            Assert.AreEqual(InteractionKind.Tap, _door.GetInteraction(null).Kind);
            _door.Interact(null);
            StringAssert.Contains("[Tab]", _notices.Single());
            Assert.IsFalse(_door.IsOpen);
            Stand(InFrontOfTheDoor);
            yield return Push(Vector3.left, 0.8f);
            Assert.Greater(_body.transform.position.x, -3.2f, "nobody goes through it");

            Unlock("bombs");
            Assert.IsTrue(!IsThere("Garage/Door/Locked") && IsThere("Garage/Door/Unlocked"), "green");
            Assert.IsFalse(_door.IsOpen, "it waits for the player");
            var hinge = GameObject.Find("Garage/Door/Hinge").transform;
            var shut = hinge.localRotation;
            _door.Interact(null);
            yield return new WaitForSeconds(0.3f);
            Assert.That(Quaternion.Angle(shut, hinge.localRotation), Is.InRange(10f, 170f), "halfway");
            yield return new WaitForSeconds(0.7f);
            Assert.Greater(Quaternion.Angle(shut, hinge.localRotation), 90f);
            yield return Walk(Inside);
            yield return Walk(InFrontOfTheDoor);
            _door.Interact(null);
            yield return new WaitForSeconds(1f);
            Assert.Less(Quaternion.Angle(shut, hinge.localRotation), 1f);
            yield return Push(Vector3.left, 0.8f);
            Assert.Greater(_body.transform.position.x, -3.2f, "shut again");
            Assert.AreEqual(1, _notices.Count);
        }

        [UnityTest]
        public IEnumerator TheDoor_NeverTrapsWhoeverStandsInIt()
        {
            Unlock("bombs");
            _door.Interact(null);
            yield return new WaitForSeconds(0.9f);
            Stand(new Vector3(-3.1f, 0.06f, 0.75f));
            _door.Interact(null);
            yield return new WaitForSeconds(1.2f);
            yield return Walk(Inside);
            yield return null;
            yield return null;
            yield return Push(Vector3.right, 1.2f);
            Assert.Less(_body.transform.position.x, -3f, "solid once the doorway is free");
        }

        [UnityTest]
        public IEnumerator Unlocking_MovesNobody_AndBuildsNothing([Values(-2.6f, -2.3f)] float x)
        {
            Stand(new Vector3(x, 0.06f, 0.75f));
            yield return new WaitForSeconds(0.2f);
            var (place, walls) = (_body.transform.position, Walls());
            Unlock("bombs", "rockets");
            yield return new WaitForSeconds(0.5f);
            Assert.Less(Vector3.Distance(place, _body.transform.position), 0.01f);
            Assert.AreEqual(walls, Walls());
        }

        [UnityTest]
        public IEnumerator Benches_AreCovered_UntilTheirLineIsUnlocked()
        {
            Assert.IsTrue(IsThere("Garage/Bench 2 Table") && IsThere("Garage/Bench 3 Table") && IsThere("Garage/Bench 4 Table"));
            Assert.IsTrue(IsThere("Garage/Bench 3 Cover") && IsThere("Garage/Bench 4 Cover"));
            Assert.IsFalse(IsThere("Garage/Bench 2") || IsThere("Garage/Bench 3"));
            Unlock("bombs");
            Assert.IsTrue(IsThere("Garage/Bench 2") && !IsThere("Garage/Bench 3") && IsThere("Garage/Bench 3 Cover"));
            _desk.Unlock("rockets");
            Assert.IsTrue(IsThere("Garage/Bench 3"));
            yield return new WaitForSeconds(1.2f);
            Assert.IsFalse(IsThere("Garage/Bench 3 Cover"), "taken off");
            Assert.IsTrue(IsThere("Garage/Bench 4 Cover"));
        }

        [UnityTest]
        public IEnumerator TheCarrier_OpensTheDoor_AndShutsItBehind()
        {
            Unlock("quick_hands", "shelves", "seller", "maker", "logistics", "bombs");
            var bench = new Workbench(ShellKind.Capsule);
            for (var i = 0; i < 10; i++) bench.Session.Stock.TryTake(bench.Casing.Component);
            var delivery = Object.FindAnyObjectByType<DeliveryPoint>();
            delivery.Place(bench.Casing.Component, 10);
            Time.timeScale = 3f;
            var wasOpen = false;
            for (var until = Time.time + 60f; bench.Units(bench.Casing) < 10 && Time.time < until;)
            {
                wasOpen |= _door.IsOpen;
                yield return null;
            }

            Assert.AreEqual(10, bench.Units(bench.Casing), "it got to the bench");
            Assert.IsTrue(wasOpen);
            for (var until = Time.time + 20f; _door.IsOpen && Time.time < until;) yield return null;
            Assert.IsFalse(_door.IsOpen, "as it was");
        }

        // Older games were saved when there was only grass there.
        [UnityTest]
        public IEnumerator WhatWasSavedInsideALockedGarage_ComesBackWithinReach()
        {
            Unlock("bombs");
            var item = _desk.Craft(1);
            item.PlaceOn(Inside, Quaternion.identity);
            Object.FindAnyObjectByType<DeliveryPoint>().Place(_desk.Jar.Component, 5, Inside + Vector3.left, Quaternion.identity);
            Object.FindAnyObjectByType<SaveService>().Save();
            var path = Path.Combine(SaveService.Folder, "save.json");
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"bombs\"", "\"gone\""));
            yield return TestScene.Reload();
            yield return Settle();
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(_door.IsLocked);
            var firework = Object.FindAnyObjectByType<FireworkItem>();
            Assert.Less(Vector3.Distance(firework.transform.position, _desk.Station.transform.position), 1.5f);
            Assert.Greater(Object.FindAnyObjectByType<DeliveryPoint>().Boxes.Single().transform.position.x, -3f);
        }

        [UnityTest]
        public IEnumerator FixedPieces_AreDrawnTogether_LampsHaveNoShadows_AndEverySignFits()
        {
            yield return null;
            var garage = GameObject.Find("Garage/Room").transform.parent.gameObject;
            foreach (var path in new[] { "Room", "Details", "Bench 2 Table", "Bench 3 Table", "Bench 4 Table" })
            {
                // Unity leaves out the odd one that has nothing to be joined to.
                var pieces = garage.transform.Find(path).GetComponentsInChildren<MeshRenderer>().Where(piece => !piece.GetComponent<TMP_Text>()).ToArray();
                Assert.Greater(pieces.Count(piece => piece.isPartOfStaticBatch), 0.9f * pieces.Length, path);
            }

            foreach (var piece in garage.transform.Find("Door").GetComponentsInChildren<MeshRenderer>()) Assert.IsFalse(piece.isPartOfStaticBatch, piece.name);
            foreach (var lamp in garage.GetComponentsInChildren<Light>(true)) Assert.AreEqual(LightShadows.None, lamp.shadows);
            foreach (var label in garage.GetComponentsInChildren<TMP_Text>(true).Where(label => label.textWrappingMode == TextWrappingModes.NoWrap))
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width, $"'{label.text}' does not fit");
        }

        [UnityTest]
        public IEnumerator TheDoor_DoesNotAllocatePerFrame()
        {
            Unlock("bombs");
            yield return null;
            AllocationAssert.UpdateIsFree(_door);
            AllocationAssert.IsFree(() => _door.GetInteraction(null), "aiming at the door");
        }

        private void Unlock(params string[] ids) => _desk.Unlock(ids.Contains("bombs") ? new[] { "penny_cracker_2", "penny_cracker_3" }.Concat(ids).ToArray() : ids);

        private IEnumerator Settle()
        {
            yield return null;
            Object.FindAnyObjectByType<PedestrianAgent>().enabled = false;
            _desk = new Workbench();
            _door = Object.FindAnyObjectByType<GarageDoor>();
            _body = Camera.main.GetComponentInParent<CharacterController>();
            _body.GetComponent<FirstPersonController>().enabled = false;
        }

        private void Stand(Vector3 position)
        {
            _body.enabled = false;
            _body.transform.position = position;
            _body.enabled = true;
        }

        private IEnumerator Push(Vector3 way, float metres)
        {
            for (var walked = 0f; walked < metres; walked += 3f * Time.deltaTime)
            {
                _body.Move(way * (3f * Time.deltaTime) + Vector3.down * 0.02f);
                yield return null;
            }
        }

        private IEnumerator Walk(Vector3 target)
        {
            for (var until = Time.time + 3f; Time.time < until;)
            {
                var way = target - _body.transform.position;
                way.y = 0f;
                if (way.magnitude < 0.05f) yield break;
                _body.Move(Vector3.ClampMagnitude(way, 3f * Time.deltaTime) + Vector3.down * 0.02f);
                yield return null;
            }

            Assert.Fail($"something is in the way to {target}: stopped at {_body.transform.position}");
        }

        private static int Walls() => GameObject.Find("Garage/Room").GetComponentsInChildren<Collider>().Length;

        private static bool IsThere(string path) => GameObject.Find(path) is { activeInHierarchy: true };

        private void OnNotice(NoticeRaised notice) => _notices.Add(notice.Text);
    }
}
