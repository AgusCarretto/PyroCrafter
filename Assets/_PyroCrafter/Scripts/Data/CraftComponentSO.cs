using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>Anything a firework is made of. New kinds of piece extend this.</summary>
    public abstract class CraftComponentSO : ScriptableObject
    {
        [SerializeField, Tooltip("Name of the loose piece, as shown to the player.")] private string displayName;

        public string DisplayName => displayName;
    }
}
