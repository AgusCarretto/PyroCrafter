using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Workshop;
using UnityEngine;

namespace PyroCrafter.Tests
{
    /// <summary>The desk of the real scene, worked the way a player would.</summary>
    internal sealed class Workbench
    {
        public readonly AssemblyStation Station = Object.FindAnyObjectByType<AssemblyStation>();
        public readonly GameSession Session = Object.FindAnyObjectByType<GameSession>();
        public readonly CraftPart Cardboard = Part<ShellSO>();
        public readonly CraftPart Jar = Part<ChemicalSO>();
        public readonly CraftPart Separator = Part<SeparatorSO>();
        public readonly CraftPart Fuse = Part<FuseSO>();
        public readonly Transform Hand = new GameObject("Hand").transform;

        /// <summary>One number per chamber.</summary>
        public FireworkItem Craft(params int[] doses)
        {
            var before = Object.FindObjectsByType<FireworkItem>();
            Load(doses);
            Station.Interact(null);
            Use(Fuse);
            return Object.FindObjectsByType<FireworkItem>().Except(before).Single();
        }

        /// <summary>One chamber, already on the desk and without spending any supplies.</summary>
        public FireworkItem Make(int doses, bool isApproved = true)
        {
            var mix = doses == 0 ? new ChemicalDose[0] : new[] { new ChemicalDose((ChemicalSO)Jar.Component, doses) };
            var recipe = new FireworkRecipe((ShellSO)Cardboard.Component, mix, (FuseSO)Fuse.Component);
            if (isApproved) Session.Products.RecordTest(recipe);
            return Station.RestoreOnDesk(recipe);
        }

        /// <summary>Everything but sealing it.</summary>
        public void Load(params int[] doses)
        {
            Use(Cardboard);
            Station.Interact(null);
            for (var chamber = 0; chamber < doses.Length; chamber++)
            {
                if (chamber > 0) Use(Separator);
                for (var i = 0; i < doses[chamber]; i++) Use(Jar);
            }
        }

        public void Use(CraftPart part)
        {
            part.Grab(Hand);
            Assert.AreEqual(InteractionKind.Tap, Station.GetInteraction(part).Kind, $"{Station.Step} with {part}");
            Station.Interact(part);
        }

        public int Units(CraftPart part) => Session.Stock.UnitsOf(part.Component);

        /// <summary>Unlocks a skill for free.</summary>
        public void Unlock(params string[] ids)
        {
            var tree = Resources.FindObjectsOfTypeAll<SkillTreeSO>().Single(asset => asset.Nodes.Count > 5);
            foreach (var id in ids)
            {
                var node = tree.Nodes.Single(candidate => candidate.Id == id);
                while (Session.Progression.SkillPoints < node.Cost) Session.Progression.AddXp(Session.Progression.XpForNextLevel);
                Assert.IsTrue(Session.Skills.TryUnlock(node), id);
            }
        }

        private static CraftPart Part<T>() => Object.FindObjectsByType<CraftPart>().Single(part => part.Component is T);
    }
}
