using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>A casing: decides which product comes out, from a tiny cracker to a 100-shot cake.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Shell", fileName = "Shell")]
    public sealed class ShellSO : CraftComponentSO
    {
        [SerializeField, Tooltip("Name of the finished firework, as shown to the player.")] private string productName;
        [SerializeField, Min(0)] private int value;
        [SerializeField, Tooltip("Prefab with a FireworkItem on its root.")] private GameObject fireworkPrefab;

        public string ProductName => productName;
        public int Value => value;
        public GameObject FireworkPrefab => fireworkPrefab;
    }
}
