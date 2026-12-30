using System;
using PyroCrafter.Core;
using UnityEngine;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>The backyard: the only place where fireworks can be lit.</summary>
    public sealed class TestZone : MonoBehaviour
    {
        [SerializeField, Tooltip("Trigger covering the yard. Its edges must stay aligned with the world axes.")]
        private BoxCollider area;
        [SerializeField] private PoolService pool;
        [SerializeField] private AudioService sounds;
        [SerializeField] private PyroEffect effectPrefab;

        // Cached so lighting a firework does not create a delegate each time.
        private Action<PyroEffect> _releaseEffect;

        /// <summary>Something went off well on the ground, at this point.</summary>
        public event Action<Vector3> WentOff;

        /// <summary>How many are burning, or still have sparks in the air.</summary>
        public int BurningCount { get; private set; }

        private void Awake() => _releaseEffect = effect =>
        {
            BurningCount--;
            pool.Release(effectPrefab, effect);
        };

        // Asked by position instead of tracking triggers: carrying an item turns its collisions off,
        // and the matching exit event would never arrive.
        public bool Contains(Vector3 position) => area.bounds.Contains(position);

        public Vector3 Middle => area.bounds.center;

        /// <summary>Where a firework is, for deciding whether its burst counts.</summary>
        public BurstPlace PlaceOf(FireworkItem firework) =>
            firework.IsHeld ? BurstPlace.InHand :
            Contains(firework.transform.position) ? BurstPlace.TestYard : BurstPlace.Elsewhere;

        /// <summary>Burns the fuse and sets the firework off. The result arrives as <see cref="FireworkTested"/>.</summary>
        public void StartTest(FireworkItem firework)
        {
            BurningCount++;
            pool.Get(effectPrefab).Play(firework, this, sounds, _releaseEffect);
        }

        public void Report(Vector3 position) => WentOff?.Invoke(position);
    }
}
