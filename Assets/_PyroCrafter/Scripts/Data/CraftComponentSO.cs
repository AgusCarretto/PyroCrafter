using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>Anything a firework is made of. New kinds of piece extend this.</summary>
    public abstract class CraftComponentSO : ScriptableObject
    {
        [SerializeField, Tooltip("Part of recipe signatures and saves: unique, and never changed once released.")]
        private string id;
        [SerializeField, Tooltip("Player-facing name, in lower case.")] private string displayName;

        [SerializeField, Min(1), Tooltip("Units that fit on the desk. A new game starts full.")] private int stockCapacity = 10;
        [SerializeField, Tooltip("Cannot be bought or used until this skill is unlocked. Empty if it is always available.")]
        private SkillNodeSO requiredSkill;

        public string Id => id;
        public string DisplayName => displayName;
        public int StockCapacity => stockCapacity;
        public SkillNodeSO RequiredSkill => requiredSkill;
    }
}
