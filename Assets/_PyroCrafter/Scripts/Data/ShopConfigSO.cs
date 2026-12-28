using System.Collections.Generic;
using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>What the online shop offers.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Shop Config", fileName = "ShopConfig")]
    public sealed class ShopConfigSO : ScriptableObject
    {
        [SerializeField] private SupplyPackSO[] packs;
        [SerializeField, Tooltip("Free, for a player who ran out of something and cannot pay for more.")]
        private SupplyAmount[] emergencyPack;

        public IReadOnlyList<SupplyPackSO> Packs => packs;
        public IReadOnlyList<SupplyAmount> EmergencyPack => emergencyPack;
    }
}
