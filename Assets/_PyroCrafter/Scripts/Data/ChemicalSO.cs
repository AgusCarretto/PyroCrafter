using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>What goes in a chamber, by the measure: powder, which explodes; a pigment, which only gives it a colour; or the whistle mix.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Chemical", fileName = "Chemical")]
    public sealed class ChemicalSO : CraftComponentSO
    {
        [SerializeField, ColorUsage(false, true), Tooltip("Above 1 so the sparks trigger Bloom.")]
        private Color sparkColor = Color.white;
        [SerializeField, Min(0)] private int value;
        [SerializeField, Tooltip("Takes up room like powder, but does not explode without it.")] private bool isPigment;
        [SerializeField, Tooltip("Makes a rocket whistle on its way up. It does not explode without powder either.")] private bool isWhistle;
        [SerializeField, Tooltip("One letter that stands for it where there is no room for its name.")] private string symbol;

        public Color SparkColor => sparkColor;
        public int Value => value;
        public bool IsPigment => isPigment;
        public bool IsWhistle => isWhistle;

        /// <summary>What a chamber cannot go off without.</summary>
        public bool Explodes => !isPigment && !isWhistle;
        public string Symbol => symbol;
    }
}
