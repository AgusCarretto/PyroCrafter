using System;
using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// What stays in the yard after an explosion: haze that drifts away and a mark on the ground that fades.
    /// It belongs to the yard and not to each effect, which goes back to the pool much sooner.
    /// </summary>
    public sealed class YardAftermath : MonoBehaviour
    {
        // Higher than this it went off in the air, and leaves nothing on the ground.
        private const float MaxHeight = 0.7f;
        // Each mark lies a hair above the previous one, so two of them never flicker.
        private const float LayerGap = 0.0008f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField, Tooltip("Shared by every explosion.")] private ParticleSystem haze;
        [SerializeField, Tooltip("Flat pieces, reused from the oldest one.")] private Renderer[] marks = Array.Empty<Renderer>();
        [SerializeField, Min(0.1f)] private float markSeconds = 22f;
        [SerializeField, Min(0f), Tooltip("Metres for one measure of powder.")] private float markSize = 0.34f;
        [SerializeField, Min(0f), Tooltip("Metres added by each extra one.")] private float markGrowth = 0.05f;
        [SerializeField, Range(0f, 1f)] private float markOpacity = 0.7f;
        [SerializeField, Min(0)] private int hazePuffs = 5;

        private readonly RaycastHit[] _below = new RaycastHit[4];
        private float[] _madeAt;
        private MaterialPropertyBlock _tint;
        private Color _color;
        private int _next;
        private int _visible;

        private void Awake()
        {
            _madeAt = new float[marks.Length];
            _tint = new MaterialPropertyBlock();
            _color = marks[0].sharedMaterial.GetColor(BaseColor);
            foreach (var mark in marks) mark.gameObject.SetActive(false);
        }

        private void OnEnable() => EventBus.Subscribe<FireworkTested>(OnFireworkTested);

        private void OnDisable() => EventBus.Unsubscribe<FireworkTested>(OnFireworkTested);

        private void Update()
        {
            if (_visible == 0) return;
            for (var i = 0; i < marks.Length; i++)
            {
                if (!marks[i].gameObject.activeSelf) continue;
                var age = (Time.time - _madeAt[i]) / markSeconds;
                if (age >= 1f)
                {
                    marks[i].gameObject.SetActive(false);
                    _visible--;
                    continue;
                }

                // Clear at first, and gone little by little.
                Tint(marks[i], 1f - age * age);
            }
        }

        private void OnFireworkTested(FireworkTested test)
        {
            // One that fails at once only lets out a puff of its own.
            if (test.Place != BurstPlace.TestYard || test.Recipe.Chambers[0].Validity == MixValidity.Empty) return;

            haze.transform.position = test.Position + Vector3.up * 0.15f;
            haze.Emit(hazePuffs + test.Recipe.TotalDoses);
            if (TryFindGround(test.Position, out var ground)) LeaveMark(ground, markSize + markGrowth * (test.Recipe.TotalDoses - 1));
        }

        private bool TryFindGround(Vector3 from, out Vector3 point)
        {
            var hits = Physics.RaycastNonAlloc(from + Vector3.up * 0.05f, Vector3.down, _below, MaxHeight, GameLayers.AimMask, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < hits; i++)
            {
                // The firework itself is still there, and nothing that moves should carry a mark.
                if (_below[i].rigidbody != null || _below[i].normal.y < 0.9f) continue;
                point = _below[i].point;
                return true;
            }

            point = default;
            return false;
        }

        private void LeaveMark(Vector3 point, float size)
        {
            var mark = marks[_next];
            if (!mark.gameObject.activeSelf) _visible++;
            mark.gameObject.SetActive(true);
            mark.transform.SetPositionAndRotation(point + Vector3.up * (0.006f + _next * LayerGap), Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
            mark.transform.localScale = Vector3.one * size;
            Tint(mark, 1f);
            _madeAt[_next] = Time.time;
            _next = (_next + 1) % marks.Length;
        }

        private void Tint(Renderer mark, float strength)
        {
            _color.a = markOpacity * strength;
            _tint.SetColor(BaseColor, _color);
            mark.SetPropertyBlock(_tint);
        }
    }
}
