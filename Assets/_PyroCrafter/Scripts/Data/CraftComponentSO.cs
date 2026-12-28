using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>Anything a firework is made of. New kinds of piece extend this.</summary>
    public abstract class CraftComponentSO : ScriptableObject
    {
        [SerializeField, Tooltip("Part of recipe signatures and saves: unique, and never changed once released.")]
        private string id;
        [SerializeField, Tooltip("Player-facing name, in lower case.")] private string displayName;

        public string Id => id;
        public string DisplayName => displayName;
    }
}
