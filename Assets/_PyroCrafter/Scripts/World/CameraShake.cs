using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.World
{
    /// <summary>Gives the camera a small jolt when an overloaded firework blows up nearby.</summary>
    public sealed class CameraShake : MonoBehaviour
    {
        private const int Vibrato = 24;

        [SerializeField, Min(0f)] private float seconds = 0.35f;
        [SerializeField, Min(0f), Tooltip("Metres of movement right next to the blast.")] private float strength = 0.05f;
        [SerializeField, Min(0.1f), Tooltip("Distance at which it is no longer felt.")] private float reach = 14f;

        private void OnEnable() => EventBus.Subscribe<FireworkTested>(OnFireworkTested);

        private void OnDisable() => EventBus.Unsubscribe<FireworkTested>(OnFireworkTested);

        private void OnFireworkTested(FireworkTested test)
        {
            if (test.Recipe.Validity != MixValidity.Overloaded) return;
            var closeness = 1f - Vector3.Distance(transform.position, test.Position) / reach;
            if (closeness <= 0f) return;

            // Completing the previous shake puts the camera back in place before starting another.
            transform.DOKill(true);
            transform.DOShakePosition(seconds, strength * closeness, Vibrato).SetLink(gameObject);
        }
    }
}
