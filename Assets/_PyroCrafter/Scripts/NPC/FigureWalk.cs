using UnityEngine;

namespace PyroCrafter.NPC
{
    /// <summary>Swings arms and legs according to how fast the figure moves. It only follows; it never moves anyone.</summary>
    public sealed class FigureWalk : MonoBehaviour
    {
        private const float StepsPerMetre = 4.2f;
        private const float FullSwingSpeed = 1.4f;
        private const float Smoothing = 8f;

        [SerializeField, Tooltip("Left and right pivots on the hips.")] private Transform[] legs;
        [SerializeField, Tooltip("Left and right pivots on the shoulders.")] private Transform[] arms;
        [SerializeField, Tooltip("Child with the meshes. Goes up and down a little with each step.")] private Transform figure;
        [SerializeField, Range(0f, 60f)] private float legSwing = 22f;
        [SerializeField, Range(0f, 60f)] private float armSwing = 20f;
        [SerializeField, Min(0f)] private float bounce = 0.025f;

        private Vector3 _lastPosition;
        private float _phase;
        private float _effort;

        private void OnEnable() => _lastPosition = transform.position;

        private void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            var moved = Vector3.Distance(transform.position, _lastPosition);
            _lastPosition = transform.position;

            // Eases in and out, so stopping does not freeze a leg in the air.
            var effort = Mathf.Clamp01(moved / Time.deltaTime / FullSwingSpeed);
            _effort = Mathf.Lerp(_effort, effort, 1f - Mathf.Exp(-Smoothing * Time.deltaTime));
            _phase = Mathf.Repeat(_phase + Mathf.Min(moved, 0.2f) * StepsPerMetre, Mathf.PI * 2f);

            var swing = Mathf.Sin(_phase) * _effort;
            for (var i = 0; i < legs.Length; i++)
            {
                var side = i % 2 == 0 ? 1f : -1f;
                legs[i].localRotation = Quaternion.Euler(swing * side * legSwing, 0f, 0f);
                arms[i].localRotation = Quaternion.Euler(-swing * side * armSwing, 0f, 0f);
            }

            figure.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Cos(_phase)) * bounce * _effort, 0f);
        }
    }
}
