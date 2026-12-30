using System;
using System.Collections.Generic;
using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>Which skills are unlocked, what they cost, and what they change in the rest of the game.</summary>
    public sealed class SkillTreeService
    {
        private readonly SkillTreeSO _tree;
        private readonly List<string> _unlocked;
        private readonly ProgressionService _progression;

        /// <summary>A skill was unlocked.</summary>
        public event Action Changed;

        /// <summary>How many chambers a tube can have.</summary>
        public int MaxChambers { get; private set; }

        /// <summary>The same for a capsule. Zero until there is where to make one.</summary>
        public int MaxCapsuleChambers { get; private set; }

        /// <summary>The same for a rocket.</summary>
        public int MaxRocketChambers { get; private set; }

        /// <summary>Multiplies the time it takes to roll and seal.</summary>
        public float HoldTimeFactor { get; private set; }

        /// <summary>How many fireworks the player can hold at once.</summary>
        public int CarryCapacity { get; private set; }

        /// <summary>How many shelves there are at the stand.</summary>
        public int ShelfCount { get; private set; }

        public bool HasSeller { get; private set; }
        public bool HasMaker { get; private set; }
        public bool HasLogistics { get; private set; }

        /// <param name="unlocked">Ids of the unlocked skills. Kept up to date, so it is also what gets saved.</param>
        public SkillTreeService(SkillTreeSO tree, List<string> unlocked, ProgressionService progression)
        {
            (_tree, _unlocked, _progression) = (tree, unlocked, progression);
            // A point won or spent changes what can be afforded.
            progression.Changed += PublishStatuses;
            ApplyEffects();
        }

        public SkillStatus StatusOf(SkillNodeSO node)
        {
            if (IsUnlocked(node)) return SkillStatus.Unlocked;
            if (node.IsComingSoon) return SkillStatus.ComingSoon;
            if (node.Parent != null && !IsUnlocked(node.Parent)) return SkillStatus.NeedsParent;
            return _progression.SkillPoints < node.Cost ? SkillStatus.TooExpensive : SkillStatus.Available;
        }

        public bool IsUnlocked(SkillNodeSO node) => node.StartsUnlocked || _unlocked.Contains(node.Id);

        public int MaxChambersOf(ShellSO shell) => shell.Kind switch
        {
            ShellKind.Capsule => MaxCapsuleChambers,
            ShellKind.Rocket => MaxRocketChambers,
            ShellKind.Fountain => 1,
            _ => MaxChambers
        };

        /// <summary>Whether a material can already be bought and used.</summary>
        public bool IsAvailable(CraftComponentSO component) =>
            component.RequiredSkill == null || IsUnlocked(component.RequiredSkill);

        /// <returns>False if it is already unlocked, or something is missing. Nothing is spent then.</returns>
        public bool TryUnlock(SkillNodeSO node)
        {
            if (StatusOf(node) != SkillStatus.Available) return false;
            // Before paying, because that already announces the new statuses.
            _unlocked.Add(node.Id);
            ApplyEffects();
            _progression.TrySpendPoints(node.Cost);
            Changed?.Invoke();
            return true;
        }

        public void PublishStatuses()
        {
            foreach (var node in _tree.Nodes) EventBus.Publish(new SkillStatusChanged(node, StatusOf(node)));
        }

        // Kept instead of looked up, because the station asks every frame.
        private void ApplyEffects()
        {
            MaxChambers = 1;
            MaxCapsuleChambers = 0;
            MaxRocketChambers = 0;
            HoldTimeFactor = 1f;
            CarryCapacity = 1;
            ShelfCount = 0;
            HasSeller = false;
            HasMaker = false;
            HasLogistics = false;
            foreach (var node in _tree.Nodes)
            {
                if (!IsUnlocked(node)) continue;
                var amount = Mathf.RoundToInt(node.Amount);
                switch (node.Effect)
                {
                    case SkillEffect.Chambers: MaxChambers = Mathf.Max(MaxChambers, amount); break;
                    case SkillEffect.CapsuleChambers: MaxCapsuleChambers = Mathf.Max(MaxCapsuleChambers, amount); break;
                    case SkillEffect.RocketChambers: MaxRocketChambers = Mathf.Max(MaxRocketChambers, amount); break;
                    case SkillEffect.HoldTime: HoldTimeFactor *= node.Amount; break;
                    case SkillEffect.CarryCapacity: CarryCapacity = Mathf.Max(CarryCapacity, amount); break;
                    case SkillEffect.Shelves: ShelfCount = Mathf.Max(ShelfCount, amount); break;
                    case SkillEffect.Seller: HasSeller = true; break;
                    case SkillEffect.Maker: HasMaker = true; break;
                    case SkillEffect.Logistics: HasLogistics = true; break;
                }
            }
        }
    }
}
