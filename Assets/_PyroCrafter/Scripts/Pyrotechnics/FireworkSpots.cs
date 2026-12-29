using UnityEngine;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// Places with one firework each. One is taken while a firework is its child, so grabbing it already frees the place,
    /// and a firework can never be in two at once.
    /// </summary>
    internal sealed class FireworkSpots
    {
        private readonly Transform[] _spots;
        private readonly FireworkItem[] _items;

        public FireworkSpots(Transform[] spots) => (_spots, _items) = (spots, new FireworkItem[spots.Length]);

        public int Count => _spots.Length;

        /// <returns>What is on a spot, or null.</returns>
        public FireworkItem ItemAt(int spot)
        {
            var item = _items[spot];
            return item != null && item.isActiveAndEnabled && item.transform.parent == _spots[spot] ? item : null;
        }

        /// <returns>The spot it is on, or -1.</returns>
        public int SpotOf(FireworkItem item)
        {
            for (var i = 0; i < Count; i++)
                if (ReferenceEquals(ItemAt(i), item)) return i;
            return -1;
        }

        /// <param name="limit">Only the first ones count.</param>
        /// <returns>The first free one, or -1.</returns>
        public int FirstFree(int limit = int.MaxValue)
        {
            for (var i = 0; i < Count && i < limit; i++)
                if (ItemAt(i) == null) return i;
            return -1;
        }

        /// <returns>False, leaving it where it was, if there is no such spot or it is taken.</returns>
        public bool TryPut(FireworkItem item, int spot)
        {
            if (spot < 0 || spot >= Count || ItemAt(spot) != null) return false;
            item.StoreAt(_spots[spot]);
            _items[spot] = item;
            return true;
        }

        public Vector3 PositionOf(int spot) => _spots[spot].position;
    }
}
