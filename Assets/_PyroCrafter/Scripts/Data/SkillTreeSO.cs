using System;
using System.Collections.Generic;
using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>Every skill in the game, parents before their children.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Skill Tree", fileName = "SkillTree")]
    public sealed class SkillTreeSO : ScriptableObject
    {
        [SerializeField] private SkillNodeSO[] nodes = Array.Empty<SkillNodeSO>();

        public IReadOnlyList<SkillNodeSO> Nodes => nodes;
    }
}
