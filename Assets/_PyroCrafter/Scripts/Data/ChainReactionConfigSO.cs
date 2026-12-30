using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>How an explosion lights whatever is next to it.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Chain Reaction Config", fileName = "ChainReactionConfig")]
    public sealed class ChainReactionConfigSO : ScriptableObject
    {
        [SerializeField, Min(0f), Tooltip("Metres. With 0 there is no chain.")] private float chainIgnitionRadius = 1.8f;
        [SerializeField, Tooltip("Seconds until the closest one catches fire, and until the furthest one does.")] private Vector2 delay = new(0.15f, 0.35f);
        [SerializeField, Min(1), Tooltip("With this many burning, the next ones wait for their turn.")] private int maxBurning = 8;

        public float ChainIgnitionRadius => chainIgnitionRadius;
        public int MaxBurning => maxBurning;

        /// <param name="distance">In metres, up to the radius.</param>
        public float DelayAt(float distance) => Mathf.Lerp(delay.x, delay.y, chainIgnitionRadius > 0f ? distance / chainIgnitionRadius : 0f);
    }
}
