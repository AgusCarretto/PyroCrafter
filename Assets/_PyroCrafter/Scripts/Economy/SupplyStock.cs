using System;
using System.Collections.Generic;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>How much of each material is left on the desk. Anything never touched counts as full.</summary>
    [Serializable]
    public sealed class SupplyStock
    {
        [Serializable]
        private struct Entry
        {
            public string id;
            public int units;
        }

        [SerializeField] private List<Entry> entries = new();

        public event Action Changed;

        public int UnitsOf(CraftComponentSO component)
        {
            var index = IndexOf(component);
            return index < 0 ? component.StockCapacity : Mathf.Clamp(entries[index].units, 0, component.StockCapacity);
        }

        /// <returns>False if there was none left.</returns>
        public bool TryTake(CraftComponentSO component)
        {
            var units = UnitsOf(component);
            if (units == 0) return false;
            Set(component, units - 1);
            return true;
        }

        /// <returns>The first of these materials there is not enough of, or null if there is enough of all.</returns>
        public CraftComponentSO FindMissing(IReadOnlyList<SupplyAmount> materials)
        {
            for (var i = 0; i < materials.Count; i++)
                if (UnitsOf(materials[i].Component) < materials[i].Units) return materials[i].Component;
            return null;
        }

        /// <summary>All of them or none.</summary>
        /// <returns>False if there was not enough of something.</returns>
        public bool TryTake(IReadOnlyList<SupplyAmount> materials)
        {
            if (FindMissing(materials) != null) return false;
            foreach (var material in materials) Set(material.Component, UnitsOf(material.Component) - material.Units);
            return true;
        }

        /// <returns>How many units fit.</returns>
        public int Add(CraftComponentSO component, int units)
        {
            var current = UnitsOf(component);
            var added = Mathf.Min(units, component.StockCapacity - current);
            if (added > 0) Set(component, current + added);
            return added;
        }

        private void Set(CraftComponentSO component, int units)
        {
            var entry = new Entry { id = component.Id, units = units };
            var index = IndexOf(component);
            if (index < 0) entries.Add(entry);
            else entries[index] = entry;
            Changed?.Invoke();
        }

        private int IndexOf(CraftComponentSO component)
        {
            for (var i = 0; i < entries.Count; i++)
                if (entries[i].id == component.Id) return i;
            return -1;
        }
    }
}
