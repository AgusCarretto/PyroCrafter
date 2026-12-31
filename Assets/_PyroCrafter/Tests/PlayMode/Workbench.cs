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
    /// <summary>A desk of the real scene, worked the way a player would.</summary>
    internal sealed class Workbench
    {
        public readonly AssemblyStation Station;
        public readonly GameSession Session = Object.FindAnyObjectByType<GameSession>();
        public readonly CraftPart Casing;
        /// <summary>Of powder.</summary>
        public readonly CraftPart Jar;
        /// <summary>Null on the bench of the volcanoes, which have a single chamber.</summary>
        public readonly CraftPart Separator;
        public readonly CraftPart Fuse;
        /// <summary>Only on the bench of the rockets; null on the others.</summary>
        public readonly CraftPart Stick;
        public readonly Transform Hand = new GameObject("Hand").transform;

        private readonly CraftPart[] _parts;

        /// <param name="kind">What is made there. All but the first one have to be unlocked already.</param>
        public Workbench(ShellKind kind = ShellKind.Tube)
        {
            Station = Object.FindObjectsByType<AssemblyStation>().Single(station => station.Casing.Kind == kind);
            _parts = Station.transform.parent.GetComponentsInChildren<CraftPart>();
            Casing = _parts.Single(part => part.Component is ShellSO);
            Jar = _parts.Single(part => part.Component is ChemicalSO { Explodes: true });
            Separator = _parts.SingleOrDefault(part => part.Component is SeparatorSO);
            Fuse = _parts.Single(part => part.Component is FuseSO);
            Stick = _parts.SingleOrDefault(part => part.Component is GuideStickSO);
        }

        /// <summary>A pigment, or the whistle.</summary>
        public CraftPart Additive(string id) => _parts.Single(part => part.Component.Id == id);

        /// <summary>One number per chamber.</summary>
        public FireworkItem Craft(params int[] doses) => Craft(PowderOnly(doses));

        /// <summary>One text per chamber: P is a measure of powder, and each pigment, like the whistle, goes by its own letter.</summary>
        public FireworkItem Craft(params string[] chambers)
        {
            var before = Object.FindObjectsByType<FireworkItem>();
            Load(chambers);
            Station.Interact(null);
            if (Stick != null) Use(Stick);
            Use(Fuse);
            return Object.FindObjectsByType<FireworkItem>().Except(before).Single();
        }

        /// <summary>One chamber, already on the desk and without spending any supplies.</summary>
        public FireworkItem Make(int doses, bool isApproved = true)
        {
            var mix = doses == 0 ? new ChemicalDose[0] : new[] { new ChemicalDose((ChemicalSO)Jar.Component, doses) };
            var recipe = new FireworkRecipe((ShellSO)Casing.Component, mix, (FuseSO)Fuse.Component);
            if (isApproved) Session.Products.RecordTest(recipe);
            return Station.RestoreOnDesk(recipe);
        }

        /// <summary>Everything but sealing it.</summary>
        public void Load(params int[] doses) => Load(PowderOnly(doses));

        public void Load(params string[] chambers)
        {
            Use(Casing);
            Station.Interact(null);
            for (var chamber = 0; chamber < chambers.Length; chamber++)
            {
                if (chamber > 0) Use(Separator);
                foreach (var measure in chambers[chamber])
                    Use(measure == 'P' ? Jar : _parts.Single(part => part.Component is ChemicalSO { Explodes: false } additive && additive.Symbol == $"{measure}"));
            }
        }

        public void Use(CraftPart part)
        {
            part.Grab(Hand);
            Assert.AreEqual(InteractionKind.Tap, Station.GetInteraction(part).Kind, $"{Station.Step} with {part}");
            Station.Interact(part);
        }

        /// <summary>Every jar and pile full again, for tests that make a lot.</summary>
        public void Refill()
        {
            foreach (var part in _parts) Session.Stock.Add(part.Component, 100);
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

        private static string[] PowderOnly(int[] doses) => doses.Select(count => new string('P', count)).ToArray();
    }
}
