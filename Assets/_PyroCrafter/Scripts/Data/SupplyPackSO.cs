using System;
using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>Some units of one material.</summary>
    [Serializable]
    public struct SupplyAmount
    {
        [SerializeField] private CraftComponentSO component;
        [SerializeField, Min(1)] private int units;

        public CraftComponentSO Component => component;
        public int Units => units;

        public SupplyAmount(CraftComponentSO component, int units) => (this.component, this.units) = (component, units);
    }

    /// <summary>Something the online shop sells.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Supply Pack", fileName = "SupplyPack")]
    public sealed class SupplyPackSO : ScriptableObject
    {
        [SerializeField, Tooltip("Player-facing name.")] private string displayName;
        [SerializeField] private SupplyAmount contents;
        [SerializeField, Min(0)] private int price;

        public string DisplayName => displayName;
        public SupplyAmount Contents => contents;
        public int Price => price;
    }
}
