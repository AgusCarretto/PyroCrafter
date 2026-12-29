using UnityEngine;

namespace PyroCrafter.Data
{
    public enum SkillBranch { Products, Shop, Staff }

    public enum SkillEffect
    {
        None,
        /// <summary>The amount is how many chambers a tube can have.</summary>
        Chambers,
        /// <summary>The amount multiplies how long rolling and sealing take.</summary>
        HoldTime,
        /// <summary>The amount is how many fireworks fit in the hand.</summary>
        CarryCapacity,
        /// <summary>The amount is how many shelves stand by the counter.</summary>
        Shelves,
        /// <summary>Somebody serves at the stand.</summary>
        Seller,
        /// <summary>The amount is how many chambers a capsule can have.</summary>
        CapsuleChambers,
        /// <summary>The amount is how many chambers a rocket can have. The second one is what rains from the sky.</summary>
        RocketChambers,
        /// <summary>Somebody makes approved fireworks at the first desk.</summary>
        Maker,
        /// <summary>Somebody carries boxes to the benches and what is finished to the shelves.</summary>
        Logistics
    }

    /// <summary>What can be done with a skill right now.</summary>
    public enum SkillStatus { ComingSoon, NeedsParent, TooExpensive, Available, Unlocked }

    /// <summary>One skill of the tree. The tree places it under its parent.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Skill Node", fileName = "Skill")]
    public sealed class SkillNodeSO : ScriptableObject
    {
        [SerializeField, Tooltip("Part of saves: unique, and never changed once released.")] private string id;
        [SerializeField, Tooltip("Player-facing name.")] private string displayName;
        [SerializeField, Tooltip("Player-facing, one short line.")] private string description;
        [SerializeField] private SkillBranch branch;
        [SerializeField, Tooltip("Must be unlocked first. Empty for the top of a branch.")] private SkillNodeSO parent;
        [SerializeField, Min(0), Tooltip("In skill points.")] private int cost = 1;
        [SerializeField, Tooltip("Shown, but cannot be unlocked yet.")] private bool isComingSoon;
        [SerializeField, Tooltip("Every game starts with it.")] private bool startsUnlocked;
        [SerializeField] private SkillEffect effect;
        [SerializeField, Tooltip("What it means depends on the effect.")] private float amount;

        public string Id => id;
        public string DisplayName => displayName;
        public string Description => description;
        public SkillBranch Branch => branch;
        public SkillNodeSO Parent => parent;
        public int Cost => cost;
        public bool IsComingSoon => isComingSoon;
        public bool StartsUnlocked => startsUnlocked;
        public SkillEffect Effect => effect;
        public float Amount => amount;
    }
}
