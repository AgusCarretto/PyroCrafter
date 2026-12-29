using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>How the maker works, at the first desk.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Maker Config", fileName = "MakerConfig")]
    public sealed class MakerConfigSO : ScriptableObject
    {
        /// <summary>As many as there is room for on the tray of the scene.</summary>
        public const int MaxTrayCapacity = 6;

        [SerializeField, Min(1f), Tooltip("Real seconds per firework. Clearly slower than the player.")] private float secondsPerUnit = 30f;
        [SerializeField, Range(1, MaxTrayCapacity), Tooltip("Finished ones that fit before they stop to wait.")] private int trayCapacity = MaxTrayCapacity;
        [SerializeField, Min(0), Tooltip("Not charged yet: kept here for when wages are balanced.")] private int dailyWage;

        public float SecondsPerUnit => secondsPerUnit;
        public int TrayCapacity => trayCapacity;
        public int DailyWage => dailyWage;
    }
}
