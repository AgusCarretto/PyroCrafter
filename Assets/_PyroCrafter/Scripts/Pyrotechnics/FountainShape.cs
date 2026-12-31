using System.Collections.Generic;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// A paper cone over thick layers, one per measure: golden for the powder, and each pigment with its own colour.
    /// A new layer goes in below the others and is wider than them, so the volcano gets taller and broader at once.
    /// </summary>
    public sealed class FountainShape : FireworkShape
    {
        /// <summary>In metres. The pieces are made with these.</summary>
        public const float FootHeight = 0.01f, LayerHeight = 0.032f, LayerGrowth = 0.01f, TopRadius = 0.0445f, FootEdge = 0.0035f;
        /// <summary>Of the cone on top: closed, with its nozzle, and as high as it is filled.</summary>
        public const float CraterHeight = 0.06f, NozzleHeight = 0.018f, RimHeight = 0.045f;
        public const float NozzleRadius = 0.0115f, CraterTop = 0.02f;

        // Two layers alike are still two.
        private const float DarkerLayer = 0.8f;
        private static readonly Color PowderPaint = new(0.957f, 0.72f, 0.2f);

        [SerializeField, Tooltip("From the top one, which is the narrowest, down.")] private Renderer[] layers = { };
        [SerializeField] private Transform foot;
        [SerializeField, Tooltip("What always goes on top of the layers.")] private Transform crater;

        // From the bottom up. Kept to be filled again.
        private readonly List<Color> _paints = new();

        public override float MouthRadius => NozzleRadius;

        public static float WidthOf(int doses) => 2f * (TopRadius + LayerGrowth * doses + FootEdge);

        public static float HeightOf(int doses) => FootHeight + LayerHeight * doses + CraterHeight + NozzleHeight;

        protected override (float, float, Vector3) Arrange(IReadOnlyList<IReadOnlyList<ChemicalDose>> chambers, Transform edge)
        {
            _paints.Clear();
            foreach (var chamber in chambers)
            {
                // The same recipe always looks the same, whatever the order it was loaded in.
                var sorted = new List<ChemicalDose>(chamber);
                sorted.Sort((a, b) => a.Chemical.IsPigment != b.Chemical.IsPigment
                    ? a.Chemical.IsPigment.CompareTo(b.Chemical.IsPigment)
                    : string.CompareOrdinal(a.Chemical.Id, b.Chemical.Id));
                foreach (var dose in sorted)
                    for (var i = 0; i < dose.Count; i++) _paints.Add(dose.Chemical.IsPigment ? AsPaint(dose.Chemical.SparkColor) : PowderPaint);
            }

            // Once closed, an empty one looks like the simplest of all.
            if (_paints.Count == 0 && !IsOpen) _paints.Add(PowderPaint);
            var count = Mathf.Min(_paints.Count, layers.Length);
            for (var i = 0; i < layers.Length; i++)
            {
                layers[i].gameObject.SetActive(i < count);
                if (i >= count) continue;
                var fromBottom = count - 1 - i;
                layers[i].transform.localPosition = Vector3.up * (FootHeight + LayerHeight * fromBottom);
                var paint = _paints[fromBottom] * (fromBottom % 2 == 0 ? 1f : DarkerLayer);
                paint.a = 1f;
                Paint(layers[i], paint);
            }

            Widen(foot, WidthOf(count) / WidthOf(0));
            var top = FootHeight + LayerHeight * count;
            crater.localPosition = Vector3.up * top;
            var height = IsOpen ? top + RimHeight : HeightOf(count);
            if (edge != null) edge.localPosition = Vector3.up * height;
            return (WidthOf(count), height, Vector3.up * (height - 0.004f));
        }
    }
}
