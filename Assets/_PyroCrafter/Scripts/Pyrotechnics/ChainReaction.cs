using System.Collections.Generic;
using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// Every good explosion in the yard lights the fireworks resting next to it, the closest ones first. From then on each one
    /// is on its own: it burns its fuse, counts and pays like any other. What is already lit is never lit again, so it always ends.
    /// </summary>
    public sealed class ChainReaction : MonoBehaviour
    {
        // In m/s. Faster than this it is still falling or rolling.
        private const float RestingSpeed = 0.4f;
        // Until the next try, when there are too many burning.
        private const float RetrySeconds = 0.2f;

        [SerializeField] private ChainReactionConfigSO config;
        [SerializeField] private TestZone testZone;

        private readonly Collider[] _near = new Collider[64];
        private readonly List<Pending> _pending = new();

        private readonly struct Pending
        {
            public readonly FireworkItem Item;
            public readonly float At;

            public Pending(FireworkItem item, float at) => (Item, At) = (item, at);
        }

        /// <summary>How many are about to catch fire.</summary>
        public int PendingCount => _pending.Count;

        private void OnEnable() => testZone.WentOff += OnWentOff;

        private void OnDisable()
        {
            testZone.WentOff -= OnWentOff;
            _pending.Clear();
        }

        private void Update()
        {
            for (var i = _pending.Count - 1; i >= 0; i--)
            {
                if (Time.time < _pending[i].At) continue;
                var item = _pending[i].Item;
                // Anything may have happened meanwhile: sold, picked up, lit by hand or thrown out of the yard.
                if (item != null && CanCatch(item))
                {
                    if (testZone.BurningCount >= config.MaxBurning)
                    {
                        _pending[i] = new Pending(item, Time.time + RetrySeconds);
                        continue;
                    }

                    item.Ignite();
                }

                _pending.RemoveAt(i);
            }
        }

        private void OnWentOff(Vector3 position)
        {
            // Whatever is lit is on another layer, and so is whatever is held.
            var count = Physics.OverlapSphereNonAlloc(position, config.ChainIgnitionRadius, _near, 1 << GameLayers.Interactable, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (!_near[i].TryGetComponent<FireworkItem>(out var item) || !CanCatch(item) || IsPending(item)) continue;
                var distance = Vector3.Distance(position, item.transform.position);
                // The sphere only has to touch it; this is measured to its middle.
                if (distance <= config.ChainIgnitionRadius) _pending.Add(new Pending(item, Time.time + config.DelayAt(distance)));
            }
        }

        // It already answers for the yard, for not being lit and for standing, if it has to.
        private static bool CanCatch(FireworkItem item) => !item.IsHeld && item.IsResting(RestingSpeed) && item.CanIgnite;

        private bool IsPending(FireworkItem item)
        {
            foreach (var pending in _pending)
                if (ReferenceEquals(pending.Item, item)) return true;
            return false;
        }
    }
}
