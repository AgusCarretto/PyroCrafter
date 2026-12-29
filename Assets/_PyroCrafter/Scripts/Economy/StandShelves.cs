using System;
using System.Collections.Generic;
using PyroCrafter.Pyrotechnics;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>All the shelves of the stand. Each one appears with its skill.</summary>
    public sealed class StandShelves : MonoBehaviour
    {
        [SerializeField] private GameSession session;
        [SerializeField, Tooltip("In the order they are unlocked.")] private StandShelf[] shelves = Array.Empty<StandShelf>();
        [SerializeField, Tooltip("Shown over what a customer has chosen.")] private Transform marker;
        [SerializeField, Min(0f), Tooltip("Over the top of the firework, in metres.")] private float markerGap = 0.055f;
        [SerializeField, Min(0f), Tooltip("Over the board at most, so that it does not go into the one above.")] private float maxMarkerHeight = 0.275f;

        public IReadOnlyList<StandShelf> Shelves => shelves;

        private void OnEnable()
        {
            session.Skills.Changed += Refresh;
            Refresh();
            Mark(null);
        }

        private void OnDisable() => session.Skills.Changed -= Refresh;

        /// <returns>The first firework that may be sold, or null.</returns>
        public FireworkItem FindForSale()
        {
            foreach (var shelf in shelves)
            {
                if (!shelf.isActiveAndEnabled) continue;
                for (var i = 0; i < shelf.SpotCount; i++)
                {
                    var item = shelf.ItemAt(i);
                    if (item != null && session.Products.StatusOf(item.Recipe) == ProductStatus.ApprovedForSale) return item;
                }
            }

            return null;
        }

        /// <returns>False if there is no room on any of them.</returns>
        public bool TryFindFree(out int shelf, out int spot)
        {
            for (shelf = 0; shelf < shelves.Length; shelf++)
            {
                spot = shelves[shelf].isActiveAndEnabled ? shelves[shelf].FreeSpot : -1;
                if (spot >= 0) return true;
            }

            shelf = spot = -1;
            return false;
        }

        public bool Holds(FireworkItem item) => TryLocate(item, out _, out _);

        public bool TryLocate(FireworkItem item, out int shelf, out int spot)
        {
            for (shelf = 0; shelf < shelves.Length; shelf++)
            {
                spot = shelves[shelf].SpotOf(item);
                if (spot >= 0) return true;
            }

            shelf = spot = -1;
            return false;
        }

        /// <summary>Puts one on a spot of its own, such as those of a saved game.</summary>
        /// <returns>False if that spot is not there any more, or is taken.</returns>
        public bool TryPut(FireworkItem item, int shelf, int spot) =>
            shelf >= 0 && shelf < shelves.Length && shelves[shelf].isActiveAndEnabled && shelves[shelf].TryPut(item, spot);

        /// <summary>Points at the one that is spoken for. Null hides it.</summary>
        public void Mark(FireworkItem item)
        {
            marker.gameObject.SetActive(item != null);
            if (item == null) return;
            var spot = item.transform.parent.position;
            var top = item.GetComponent<Collider>().bounds.max.y + markerGap;
            marker.position = new Vector3(spot.x, Mathf.Min(top, spot.y + maxMarkerHeight), spot.z);
        }

        private void Refresh()
        {
            for (var i = 0; i < shelves.Length; i++) shelves[i].gameObject.SetActive(i < session.Skills.ShelfCount);
        }
    }
}
