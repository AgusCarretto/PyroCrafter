using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>What goes in a chamber, by the measure: powder, which explodes, or a pigment, which only gives it a colour.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Chemical", fileName = "Chemical")]
    public sealed class ChemicalSO : CraftComponentSO
    {
        [SerializeField, ColorUsage(false, true), Tooltip("Above 1 so the sparks trigger Bloom.")]
        private Color sparkColor = Color.white;
        [SerializeField, Min(0)] private int value;
        [SerializeField, Tooltip("Takes up room like powder, but does not explode without it.")] private bool isPigment;
        [SerializeField, Tooltip("One letter that stands for a pigment where there is no room for its name.")] private string symbol;

        public Color SparkColor => sparkColor;
        public int Value => value;
        public bool IsPigment => isPigment;
        public string Symbol => symbol;
    }
}
