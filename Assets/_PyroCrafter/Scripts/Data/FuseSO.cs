using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>A fuse: decides how long the player has to step back after lighting it.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Fuse", fileName = "Fuse")]
    public sealed class FuseSO : CraftComponentSO
    {
        [SerializeField, Min(0.1f)] private float burnSeconds = 2f;

        public float BurnSeconds => burnSeconds;
    }
}
