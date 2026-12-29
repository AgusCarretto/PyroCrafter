using UnityEngine;

namespace PyroCrafter.NPC
{
    /// <summary>
    /// Swings arms and legs according to how fast the figure moves, and breathes while it stands still.
    /// It only follows; it never moves anyone.
    /// </summary>
    public sealed class FigureWalk : MonoBehaviour
    {
        private const float StepsPerMetre = 4.2f;
        private const float FullSwingSpeed = 1.4f;
        private const float Smoothing = 8f;
        // Both arms forward, a little inwards, under whatever is being held.
        private const float CarryPitch = -58f;
        private const float CarryYaw = 12f;
        private const float BreathRate = 1.9f;

        [SerializeField, Tooltip("Left and right pivots on the hips.")] private Transform[] legs;
        [SerializeField, Tooltip("Left and right pivots on the shoulders.")] private Transform[] arms;
        [SerializeField, Tooltip("Child with the meshes. Goes up and down a little with each step.")] private Transform figure;
        [SerializeField, Range(0f, 60f)] private float legSwing = 22f;
        [SerializeField, Range(0f, 60f)] private float armSwing = 20f;
        [SerializeField, Min(0f)] private float bounce = 0.025f;
        [SerializeField, Min(0f), Tooltip("Share of its height it grows with each breath.")] private float breath = 0.009f;
        [SerializeField, Range(0f, 20f), Tooltip("Degrees the arms drift while standing.")] private float idleSway = 2.5f;

        private Vector3 _lastPosition;
        private float _phase;
        private float _effort;
        private float _carrying;

        /// <summary>The arms go forward instead of swinging.</summary>
        public bool IsCarrying { get; set; }

        private void OnEnable() => _lastPosition = transform.position;

        private void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            var moved = Vector3.Distance(transform.position, _lastPosition);
            _lastPosition = transform.position;

            // Eases in and out, so stopping does not freeze a leg in the air.
            var effort = Mathf.Clamp01(moved / Time.deltaTime / FullSwingSpeed);
            var change = 1f - Mathf.Exp(-Smoothing * Time.deltaTime);
            _effort = Mathf.Lerp(_effort, effort, change);
            _carrying = Mathf.Lerp(_carrying, IsCarrying ? 1f : 0f, change);
            _phase = Mathf.Repeat(_phase + Mathf.Min(moved, 0.2f) * StepsPerMetre, Mathf.PI * 2f);

            var swing = Mathf.Sin(_phase) * _effort;
            var breathing = Mathf.Sin(Time.time * BreathRate) * (1f - _effort);
            for (var i = 0; i < legs.Length; i++)
            {
                var side = i % 2 == 0 ? 1f : -1f;
                legs[i].localRotation = Quaternion.Euler(swing * side * legSwing, 0f, 0f);
                arms[i].localRotation = Quaternion.Slerp(Quaternion.Euler(-swing * side * armSwing + breathing * idleSway, 0f, side * breathing * -0.8f),
                    Quaternion.Euler(CarryPitch, side * CarryYaw, 0f), _carrying);
            }

            figure.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Cos(_phase)) * bounce * _effort, 0f);
            figure.localScale = new Vector3(1f, 1f + breathing * breath, 1f);
        }
    }
}
