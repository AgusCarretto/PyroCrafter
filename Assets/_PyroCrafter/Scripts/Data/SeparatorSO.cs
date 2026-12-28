using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>The disc that closes one chamber and leaves room for another on top of it.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Separator", fileName = "Separator")]
    public sealed class SeparatorSO : CraftComponentSO
    {
        [SerializeField, Min(0), Tooltip("What each one adds to the price of the firework.")] private int value;

        public int Value => value;
    }
}
