using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>How the one who carries things around works.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Logistics Config", fileName = "LogisticsConfig")]
    public sealed class LogisticsConfigSO : ScriptableObject
    {
        [SerializeField, Min(0.1f), Tooltip("In m/s.")] private float walkSpeed = 1.6f;
        [SerializeField, Min(0.05f), Tooltip("Seconds to pick something up or put it down.")] private float handlingSeconds = 0.4f;
        [SerializeField, Range(0f, 1f), Tooltip("A box that does not fit whole is brought only once the supply is down to this part of its capacity.")]
        private float refillBelow = 0.5f;
        [SerializeField, Min(0), Tooltip("Not charged yet: kept here for when wages are balanced.")] private int dailyWage;

        public float WalkSpeed => walkSpeed;
        public float HandlingSeconds => handlingSeconds;
        public float RefillBelow => refillBelow;
        public int DailyWage => dailyWage;
    }
}
