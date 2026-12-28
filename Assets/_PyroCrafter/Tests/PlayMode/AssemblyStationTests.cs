using System.Collections;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Data;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Workshop;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PyroCrafter.Tests
{
    /// <summary>Runs against the real scene, so it also covers the wiring done by the scene builder.</summary>
    public sealed class AssemblyStationTests
    {
        private AssemblyStation _station;
        private CraftPart _shell, _chemical, _fuse;
        private Transform _hand;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return SceneManager.LoadSceneAsync("Neighborhood");
            var parts = Object.FindObjectsByType<CraftPart>();
            _shell = parts.Single(p => p.Component is ShellSO);
            _chemical = parts.Single(p => p.Component is ChemicalSO);
            _fuse = parts.Single(p => p.Component is FuseSO);
            _station = Object.FindAnyObjectByType<AssemblyStation>();
            _hand = new GameObject("Hand").transform;
        }

        [UnityTest]
        public IEnumerator IncompleteSet_DoesNotAssemble()
        {
            Assert.IsFalse(_station.CanInteract(null), "empty hands");
            Put(_shell);
            Put(_fuse);
            yield return WaitForAssembly();
            Assert.IsEmpty(Fireworks());
        }

        [UnityTest]
        public IEnumerator AnyOrder_ProducesUntestedFirework_AndRestocks([Values(0, 1, 2)] int first)
        {
            var parts = new[] { _shell, _chemical, _fuse };
            var supplies = parts.Select(p => p.transform.position).ToArray();
            for (var i = 0; i < parts.Length; i++) Put(parts[(first + i) % parts.Length]);
            yield return WaitForAssembly();

            var firework = Fireworks().Single();
            Assert.AreEqual(ProductStatus.Untested, firework.Status);
            Assert.AreSame(_shell.Component, firework.Recipe.Shell);
            Assert.AreSame(_chemical.Component, firework.Recipe.Chemical);
            Assert.AreSame(_fuse.Component, firework.Recipe.Fuse);
            Assert.IsNotNull(firework.FuseTip);
            for (var i = 0; i < parts.Length; i++)
                Assert.Less(Vector3.Distance(supplies[i], parts[i].transform.position), 0.02f, parts[i].name);
        }

        [UnityTest]
        public IEnumerator GrabbingAPieceBack_FreesItsSlot()
        {
            Put(_shell);
            Put(_chemical);
            _shell.Grab(_hand);
            Assert.IsTrue(_station.CanInteract(_shell));

            Put(_fuse);
            yield return WaitForAssembly();
            Assert.IsEmpty(Fireworks(), "the casing is still in hand");

            Put(_shell);
            yield return WaitForAssembly();
            Assert.AreEqual(1, Fireworks().Length);
        }

        [UnityTest]
        public IEnumerator CraftingRepeatedly_LinesUpFireworksWithoutOverlap()
        {
            for (var i = 0; i < 3; i++)
            {
                Put(_shell);
                Put(_chemical);
                Put(_fuse);
                yield return WaitForAssembly();
            }

            var positions = Fireworks().Select(f => f.transform.position).OrderBy(p => p.x).ToArray();
            Assert.AreEqual(3, positions.Length);
            for (var i = 1; i < positions.Length; i++) Assert.Greater(positions[i].x - positions[i - 1].x, 0.04f);
        }

        private void Put(CraftPart part)
        {
            part.Grab(_hand);
            Assert.IsTrue(_station.CanInteract(part), part.name);
            Assert.IsTrue(_station.Interact(part), part.name);
        }

        private static IEnumerator WaitForAssembly() { yield return new WaitForSeconds(0.7f); }

        private static FireworkItem[] Fireworks() => Object.FindObjectsByType<FireworkItem>();
    }
}
