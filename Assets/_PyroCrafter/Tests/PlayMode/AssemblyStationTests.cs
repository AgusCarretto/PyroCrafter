using System.Collections;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Workshop;
using UnityEngine;
using UnityEngine.TestTools;

namespace PyroCrafter.Tests
{
    /// <summary>Runs against the real scene, so it also covers the wiring done by the scene builder.</summary>
    public sealed class AssemblyStationTests
    {
        private AssemblyStation _station;
        private DiscardTray _tray;
        private CraftPart _cardboard, _jar, _fuse;
        private Transform _hand;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return TestScene.LoadNewGame();
            // The second bench hides in its first frame.
            yield return null;
            var parts = Object.FindObjectsByType<CraftPart>();
            _cardboard = parts.Single(p => p.Component is ShellSO);
            _jar = parts.Single(p => p.Component is ChemicalSO);
            _fuse = parts.Single(p => p.Component is FuseSO);
            _station = Object.FindAnyObjectByType<AssemblyStation>();
            _tray = Object.FindAnyObjectByType<DiscardTray>();
            _hand = new GameObject("Hand").transform;
        }

        [UnityTest]
        public IEnumerator EachStep_OnlyAcceptsWhatItNeeds()
        {
            AssertKinds(cardboard: InteractionKind.Tap);
            Use(_cardboard, taken: true);
            AssertKinds(emptyHand: InteractionKind.Hold);
            Use(null);
            AssertKinds(emptyHand: InteractionKind.Hold, jar: InteractionKind.Tap);
            Use(null);
            AssertKinds(fuse: InteractionKind.Tap);
            yield return null;
        }

        [UnityTest]
        public IEnumerator FullRecipe_ProducesUntestedFirework_AndRestocks()
        {
            var cardboardSupply = _cardboard.transform.position;
            var fuseSupply = _fuse.transform.position;
            Craft(doses: 2);
            yield return new WaitForSeconds(0.3f);

            var firework = Fireworks().Single();
            Assert.AreEqual(ProductStatus.Untested, firework.Status);
            Assert.AreEqual(MixValidity.Valid, firework.Recipe.Validity);
            Assert.AreEqual("penny_cracker|black_powder:2|green_fuse", firework.Recipe.RecipeSignature);
            Assert.AreEqual(AssemblyStep.Empty, _station.Step);
            Assert.Less(Vector3.Distance(cardboardSupply, _cardboard.transform.position), 0.02f);
            Assert.Less(Vector3.Distance(fuseSupply, _fuse.transform.position), 0.02f);
        }

        [UnityTest]
        public IEnumerator Restocking_WorksAfterCarryingTheItemAround([Values(1, 2, 3, 5, 8)] int framesInHand)
        {
            var supply = _cardboard.transform.position;
            _hand.position = new Vector3(-1.2f, 1.45f, 1.6f);
            _cardboard.Grab(_hand);
            for (var i = 0; i < framesInHand; i++)
            {
                _hand.position += Vector3.right * 0.01f;
                yield return null;
            }

            Assert.IsTrue(_station.Interact(_cardboard));
            yield return new WaitForSeconds(0.4f);
            Assert.Less(Vector3.Distance(supply, _cardboard.transform.position), 0.02f, "fell from the hand instead");
        }

        [UnityTest]
        public IEnumerator Overloading_IsAllowedUpToThePhysicalLimit()
        {
            var shell = (ShellSO)_cardboard.Component;
            Use(_cardboard, taken: true);
            Use(null);
            for (var i = 0; i < shell.MaxPhysicalDoses; i++) Use(_jar);
            Assert.AreEqual(InteractionKind.Blocked, _station.GetInteraction(_jar).Kind);
            Assert.IsFalse(_station.Interact(_jar));
            Use(null);
            Use(_fuse, taken: true);
            yield return null;

            var recipe = Fireworks().Single().Recipe;
            Assert.AreEqual(shell.MaxPhysicalDoses, recipe.TotalDoses);
            Assert.AreEqual(MixValidity.Overloaded, recipe.Validity);
        }

        [UnityTest]
        public IEnumerator SealingWithoutPowder_IsAllowed()
        {
            Craft(doses: 0);
            yield return null;
            Assert.AreEqual(MixValidity.Empty, Fireworks().Single().Recipe.Validity);
        }

        [UnityTest]
        public IEnumerator Discard_EmptiesTheStation_WithoutCarryingDosesOver()
        {
            Assert.AreEqual(InteractionKind.None, _tray.GetInteraction(null).Kind);
            Use(_cardboard, taken: true);
            Use(null);
            Use(_jar);
            Use(_jar);
            Assert.AreEqual(InteractionKind.Tap, _tray.GetInteraction(_jar).Kind);
            Assert.IsFalse(_tray.Interact(_jar), "the jar stays in hand");
            Assert.AreEqual(AssemblyStep.Empty, _station.Step);

            Craft(doses: 1);
            yield return null;
            Assert.AreEqual(1, Fireworks().Single().Recipe.TotalDoses);
        }

        [UnityTest]
        public IEnumerator CraftingRepeatedly_LinesUpFireworksWithoutOverlap()
        {
            for (var i = 0; i < 3; i++)
            {
                Craft(doses: 1);
                yield return new WaitForSeconds(0.1f);
            }

            var positions = Fireworks().Select(f => f.transform.position).OrderBy(p => p.x).ToArray();
            Assert.AreEqual(3, positions.Length);
            for (var i = 1; i < positions.Length; i++) Assert.Greater(positions[i].x - positions[i - 1].x, 0.04f);
        }

        private void Craft(int doses)
        {
            Use(_cardboard, taken: true);
            Use(null);
            for (var i = 0; i < doses; i++) Use(_jar);
            Use(null);
            Use(_fuse, taken: true);
        }

        private void Use(CraftPart held, bool taken = false)
        {
            if (held != null) held.Grab(_hand);
            Assert.AreNotEqual(InteractionKind.Blocked, _station.GetInteraction(held).Kind, $"{_station.Step} with {held}");
            Assert.AreEqual(taken, _station.Interact(held), $"{_station.Step} with {held}");
        }

        private void AssertKinds(InteractionKind emptyHand = InteractionKind.Blocked, InteractionKind cardboard = InteractionKind.Blocked,
            InteractionKind jar = InteractionKind.Blocked, InteractionKind fuse = InteractionKind.Blocked)
        {
            Assert.AreEqual(emptyHand, _station.GetInteraction(null).Kind, $"{_station.Step}, empty hand");
            Assert.AreEqual(cardboard, _station.GetInteraction(_cardboard).Kind, $"{_station.Step}, cardboard");
            Assert.AreEqual(jar, _station.GetInteraction(_jar).Kind, $"{_station.Step}, jar");
            Assert.AreEqual(fuse, _station.GetInteraction(_fuse).Kind, $"{_station.Step}, fuse");
        }

        private static FireworkItem[] Fireworks() => Object.FindObjectsByType<FireworkItem>();
    }
}
