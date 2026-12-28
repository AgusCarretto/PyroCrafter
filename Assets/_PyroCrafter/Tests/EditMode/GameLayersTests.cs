using NUnit.Framework;
using PyroCrafter.Core;
using UnityEngine;

namespace PyroCrafter.Tests
{
    public sealed class GameLayersTests
    {
        [TestCase(GameLayers.Interactable, "Interactable")]
        [TestCase(GameLayers.HeldItem, "HeldItem")]
        [TestCase(GameLayers.Player, "Player")]
        [TestCase(GameLayers.Npc, "NPC")]
        public void Constant_MatchesProjectSettings(int layer, string expectedName) =>
            Assert.AreEqual(expectedName, LayerMask.LayerToName(layer));

        [Test]
        public void HeldItem_DoesNotCollideWithPlayer() =>
            Assert.IsTrue(Physics.GetIgnoreLayerCollision(GameLayers.HeldItem, GameLayers.Player));
    }
}
