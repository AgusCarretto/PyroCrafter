using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>A powder: decides how the firework looks and what discovering it is worth.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Chemical", fileName = "Chemical")]
    public sealed class ChemicalSO : CraftComponentSO
    {
        [SerializeField, ColorUsage(false, true), Tooltip("Above 1 so the sparks trigger Bloom.")]
        private Color sparkColor = Color.white;
        [SerializeField, Min(0)] private int value;
        [SerializeField, Min(0), Tooltip("Research points it adds to each new recipe that gets approved.")] private int discoveryPoints;

        public Color SparkColor => sparkColor;
        public int Value => value;
        public int DiscoveryPoints => discoveryPoints;
    }
}
