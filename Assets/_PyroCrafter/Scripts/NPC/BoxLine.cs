using System;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Workshop;
using UnityEngine;

namespace PyroCrafter.NPC
{
    /// <summary>Boxes from the door to the bench that needs them. What does not fit goes back to the door.</summary>
    public sealed class BoxLine : IHaulLine
    {
        /// <summary>The supplies within reach of one waypoint.</summary>
        [Serializable]
        public struct Bench
        {
            public Transform waypoint;
            public CraftPart[] supplies;
        }

        private readonly DeliveryPoint _delivery;
        private readonly Transform _byTheBoxes;
        private readonly Bench[] _benches;
        private readonly SupplyStock _stock;
        private readonly float _refillBelow;
        // Already emptied into its supply as much as it could be.
        private SupplyBox _leftover;

        /// <param name="benches">A material used on several is taken to the first one that has it: the supply is the same.</param>
        public BoxLine(DeliveryPoint delivery, Transform byTheBoxes, Bench[] benches, SupplyStock stock, float refillBelow) =>
            (_delivery, _byTheBoxes, _benches, _stock, _refillBelow) = (delivery, byTheBoxes, benches, stock, refillBelow);

        /// <summary>Otherwise they would come and go all day for a unit or two.</summary>
        public static bool IsWorthIt(int units, int capacity, int boxUnits, float refillBelow) =>
            capacity - units >= boxUnits || units <= capacity * refillBelow;

        // The highest one, so that no pile is pulled from under.
        public ICarryable FindNext(out Stop stop)
        {
            SupplyBox next = null;
            var boxes = _delivery.Boxes;
            for (var i = 0; i < boxes.Count; i++)
            {
                var box = boxes[i];
                if (!_delivery.IsWaiting(box) || FindSupply(box.Component, out _) == null) continue;
                if (!IsWorthIt(_stock.UnitsOf(box.Component), box.Component.StockCapacity, box.Units, _refillBelow)) continue;
                if (next == null || box.transform.position.y > next.transform.position.y) next = box;
            }

            stop = next != null ? new Stop(_byTheBoxes, next.transform.position) : default;
            return next;
        }

        public bool TryFindPlace(ICarryable item, out Stop stop)
        {
            var supply = FindOpenSupply((SupplyBox)item, out var waypoint);
            stop = supply != null ? new Stop(waypoint, supply.SupplyPosition) : new Stop(_byTheBoxes, _delivery.FindFreeSpot());
            return true;
        }

        public bool TryPut(ICarryable item)
        {
            var box = (SupplyBox)item;
            var supply = FindOpenSupply(box, out _);
            if (supply == null)
            {
                _leftover = null;
                _delivery.TakeBack(box);
                return true;
            }

            _leftover = box;
            // The same as when the player does it.
            return supply.Interact(box);
        }

        /// <returns>Null if the box has to go back.</returns>
        private CraftPart FindOpenSupply(SupplyBox box, out Transform waypoint)
        {
            waypoint = null;
            if (ReferenceEquals(box, _leftover) || _stock.UnitsOf(box.Component) == box.Component.StockCapacity) return null;
            return FindSupply(box.Component, out waypoint);
        }

        /// <returns>Null if there is no bench for it yet.</returns>
        private CraftPart FindSupply(CraftComponentSO component, out Transform waypoint)
        {
            foreach (var bench in _benches)
                foreach (var supply in bench.supplies)
                {
                    if (supply.Component != component || !supply.isActiveAndEnabled) continue;
                    waypoint = bench.waypoint;
                    return supply;
                }

            waypoint = null;
            return null;
        }
    }
}
