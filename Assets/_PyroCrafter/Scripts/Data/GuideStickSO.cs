using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>The stick that keeps a rocket straight while it climbs. Its casing says which one it needs.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Guide Stick", fileName = "GuideStick")]
    public sealed class GuideStickSO : CraftComponentSO
    {
        [SerializeField, Min(0), Tooltip("What it adds to the price of the firework.")] private int value;

        public int Value => value;
    }
}
