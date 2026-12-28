using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>How often customers come to the stand and how long they put up with waiting. In real seconds.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Stand Config", fileName = "StandConfig")]
    public sealed class StandConfigSO : ScriptableObject
    {
        [SerializeField, Min(1f), Tooltip("From reaching the stand until giving up.")] private float patienceSeconds = 45f;
        [SerializeField, Min(0f), Tooltip("From the start of the game, or from dawn, until the first customer sets off.")]
        private float firstVisitDelay = 5f;
        [SerializeField, Min(0f), Tooltip("From one customer leaving the street until the next one sets off.")]
        private float secondsBetweenVisits = 15f;

        public float PatienceSeconds => patienceSeconds;
        public float FirstVisitDelay => firstVisitDelay;
        public float SecondsBetweenVisits => secondsBetweenVisits;
    }
}
