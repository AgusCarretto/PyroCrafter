using System.Collections.Generic;
using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>The spot by the front door where orders arrive. Knows every box that is still around.</summary>
    public sealed class DeliveryPoint : MonoBehaviour
    {
        private const int Columns = 2;
        private const int Rows = 4;
        private const float ColumnSpacing = 0.4f;
        private const float RowSpacing = 0.34f;
        private const float LayerHeight = 0.24f;
        private const int Layers = 5;

        [SerializeField] private SupplyBox boxPrefab;

        private static readonly Vector3 CheckHalfSize = new(0.12f, 0.08f, 0.1f);

        private readonly List<SupplyBox> _boxes = new();

        private void OnEnable() => EventBus.Subscribe<OrderPlaced>(OnOrderPlaced);

        private void OnDisable() => EventBus.Unsubscribe<OrderPlaced>(OnOrderPlaced);

        /// <summary>Boxes with something left in them, wherever the player took them.</summary>
        public IReadOnlyList<SupplyBox> Boxes
        {
            get
            {
                // An empty box is on its way out, or already destroyed.
                _boxes.RemoveAll(box => box == null || box.Units == 0);
                return _boxes;
            }
        }

        public int UnitsWaiting(CraftComponentSO component)
        {
            var units = 0;
            foreach (var box in Boxes)
                if (box.Component == component) units += box.Units;
            return units;
        }

        public SupplyBox Place(CraftComponentSO component, int units, Vector3 position, Quaternion rotation)
        {
            var box = Instantiate(boxPrefab, transform);
            box.Initialize(component, units);
            box.Drop(position, rotation);
            _boxes.Add(box);
            // So the next box of the same order already finds this spot taken.
            Physics.SyncTransforms();
            return box;
        }

        private void OnOrderPlaced(OrderPlaced order)
        {
            foreach (var item in order.Items) Place(item.Component, item.Units, FindFreeSpot(), transform.rotation);
        }

        private Vector3 FindFreeSpot()
        {
            var spot = transform.position;
            for (var i = 0; i < Columns * Rows * Layers; i++)
            {
                var layer = i / (Columns * Rows);
                var cell = i % (Columns * Rows);
                spot = transform.TransformPoint(cell % Columns * ColumnSpacing, layer * LayerHeight, cell / Columns * RowSpacing);
                if (!Physics.CheckBox(spot, CheckHalfSize, transform.rotation, GameLayers.InteractableMask)) break;
            }

            return spot;
        }
    }
}
