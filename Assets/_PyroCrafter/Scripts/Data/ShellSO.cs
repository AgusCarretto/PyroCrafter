using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>A casing: decides which product comes out, from a tiny cracker to a 100-shot cake.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Shell", fileName = "Shell")]
    public sealed class ShellSO : CraftComponentSO
    {
        private const int OverloadMargin = 2;

        [SerializeField, Tooltip("Name of the finished firework, as shown to the player.")] private string productName;
        [SerializeField, Min(0)] private int value;
        [SerializeField, Min(1), Tooltip("Measures it takes safely.")] private int maxDoses = 3;
        [SerializeField, Tooltip("Prefab with a FireworkItem on its root.")] private GameObject fireworkPrefab;

        public string ProductName => productName;
        public int Value => value;
        public int MaxDoses => maxDoses;

        /// <summary>Measures that physically fit. The margin lets the player overload it on purpose.</summary>
        public int MaxPhysicalDoses => maxDoses + OverloadMargin;
        public GameObject FireworkPrefab => fireworkPrefab;
    }
}
