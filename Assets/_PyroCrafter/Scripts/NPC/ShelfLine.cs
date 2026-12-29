using PyroCrafter.Core;
using PyroCrafter.Economy;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Workshop;
using UnityEngine;

namespace PyroCrafter.NPC
{
    /// <summary>What the maker finished, from their tray to the shelves. If those fill up on the way, it goes back to the tray.</summary>
    public sealed class ShelfLine : IHaulLine
    {
        private readonly OutputTray _tray;
        private readonly Transform _byTheTray;
        private readonly StandShelves _shelves;
        private readonly Transform[] _byTheShelves;

        /// <param name="byTheShelves">One per shelf, in the same order.</param>
        public ShelfLine(OutputTray tray, Transform byTheTray, StandShelves shelves, Transform[] byTheShelves) =>
            (_tray, _byTheTray, _shelves, _byTheShelves) = (tray, byTheTray, shelves, byTheShelves);

        public ICarryable FindNext(out Stop stop)
        {
            stop = default;
            if (!_shelves.TryFindFree(out _, out _)) return null;
            for (var i = 0; i < _tray.SpotCount; i++)
            {
                var item = _tray.ItemAt(i);
                if (item == null || item.Status != ProductStatus.ApprovedForSale) continue;
                stop = new Stop(_byTheTray, item.transform.position);
                return item;
            }

            return null;
        }

        public bool TryFindPlace(ICarryable item, out Stop stop)
        {
            stop = default;
            if (_shelves.TryFindFree(out var shelf, out var spot))
            {
                stop = new Stop(_byTheShelves[shelf], _shelves.Shelves[shelf].PositionOf(spot));
                return true;
            }

            spot = _tray.FreeSpot;
            if (spot < 0) return false;
            stop = new Stop(_byTheTray, _tray.PositionOf(spot));
            return true;
        }

        public bool TryPut(ICarryable item)
        {
            var firework = (FireworkItem)item;
            return _shelves.TryFindFree(out var shelf, out var spot) ? _shelves.TryPut(firework, shelf, spot) : _tray.TryPut(firework);
        }
    }
}
