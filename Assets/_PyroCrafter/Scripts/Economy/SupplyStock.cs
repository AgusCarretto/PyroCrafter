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
