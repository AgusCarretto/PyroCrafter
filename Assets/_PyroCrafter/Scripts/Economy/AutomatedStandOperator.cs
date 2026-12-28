using System;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Pyrotechnics;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>
    /// The employee: after a moment, charges for what the customer chose from the shelves.
    /// With nothing on them they just stand there, and the player can still serve in person.
    /// </summary>
    public sealed class AutomatedStandOperator : IStandOperator
    {
        private readonly ManualStandOperator _player;
        private readonly float _serviceSeconds;
        private FireworkItem _serving;
        private float _elapsed;

        /// <summary>Started or stopped serving.</summary>
        public event Action<bool> ServingChanged;

        /// <summary>From 0 to 1, how much of the service is done.</summary>
        public float Progress => _serving != null ? Mathf.Clamp01(_elapsed / _serviceSeconds) : 0f;

        public AutomatedStandOperator(StandController stand, GameTextSO texts, float serviceSeconds)
        {
            _player = new ManualStandOperator(texts);
            _serviceSeconds = serviceSeconds;
            // Whatever ends the visit, the next customer is served from the start.
            stand.VisitEnded += () => Serve(null);
        }

        public void Attend(StandController stand, float deltaTime)
        {
            var item = stand.Reserved;
            if (!ReferenceEquals(item, _serving)) Serve(item);
            if (item == null) return;

            _elapsed += deltaTime;
            if (_elapsed >= _serviceSeconds) stand.TrySellReserved();
        }

        public Interaction GetInteraction(StandController stand, ICarryable heldItem) => _player.GetInteraction(stand, heldItem);

        public bool Interact(StandController stand, ICarryable heldItem) => _player.Interact(stand, heldItem);

        private void Serve(FireworkItem item)
        {
            var wasServing = _serving is not null;
            _serving = item;
            _elapsed = 0f;
            var isServing = item is not null;
            if (wasServing != isServing) ServingChanged?.Invoke(isServing);
        }
    }
}
