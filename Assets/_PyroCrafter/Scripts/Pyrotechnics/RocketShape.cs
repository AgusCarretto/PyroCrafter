using System.Collections.Generic;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// A tube with a nose, on a stick. Each version is bigger than the one before, whatever its load, and has a nose of its own.
    /// The one that whistles wears a brass collar with holes, and each load, a wide band with the colour of its mix.
    /// </summary>
    public sealed class RocketShape : FireworkShape
    {
        /// <summary>What its pieces measure as they were made. Showing it stretches them from here.</summary>
        public const float BaseRadius = 0.0165f, BaseTube = 0.115f, BaseBand = 0.036f;
        public const float StickRadius = 0.0038f;

        // Inside its holder on the bench, without the stick.
        private const float HolderDepth = 0.004f;
        private const float BandGap = 0.01f;
        // From each end of the tube to its ties.
        private const float LowTie = 0.014f, LowTieOverWhistle = 0.033f, HighTie = 0.016f;
        // Against its height, so that it also stands by itself on the ground.
        private const float WidthShare = 0.15f;

        /// <summary>In metres.</summary>
        public readonly struct Size
        {
            public readonly float Radius, Tube, Nose, Tail;
            /// <summary>0 is the simple one, 1 the one that whistles, and 2 the one that rains.</summary>
            public readonly int Version;

            public float Height => Tail + Tube + Nose;

            public Size(int chambers, bool whistles, int doses)
            {
                Version = chambers > 1 ? 2 : whistles ? 1 : 0;
                var extra = Mathf.Max(0, doses - chambers);
                (Radius, Tube, Nose) = Version switch
                {
                    0 => (0.0165f + 0.0005f * extra, 0.115f + 0.0035f * extra, 0.045f),
                    1 => (0.0195f + 0.0004f * extra, 0.13f + 0.004f * extra, 0.06f),
                    _ => (0.0225f + 0.0003f * extra, 0.155f + 0.002f * extra, 0.075f)
                };
                Tail = 0.01f + 1.3f * Tube;
            }
        }

        [SerializeField] private Transform tube;
        [SerializeField, Tooltip("The fold at its bottom.")] private Transform fold;
        [SerializeField, Tooltip("On the tube once it is closed; next to it until then.")] private Transform nose;
        [SerializeField, Tooltip("One per version.")] private GameObject[] noses = { };
        [SerializeField] private GameObject whistle;
        [SerializeField, Tooltip("One per chamber, from the nose down.")] private Renderer[] bands = { };
        [SerializeField, Tooltip("Thin golden ones around the bands of the version that rains.")] private Transform[] trims = { };
        [SerializeField, Tooltip("Empty until it is tied on.")] private Transform stick;
        [SerializeField, Tooltip("What holds the stick, from the bottom up.")] private Transform[] ties = { };

        private float _radius = BaseRadius;

        public override float MouthRadius => _radius;

        /// <summary>From the middle of the tube to the middle of its stick.</summary>
        public float StickOffset => _radius + StickRadius;

        protected override (float, float, Vector3) Arrange(IReadOnlyList<IReadOnlyList<ChemicalDose>> chambers, Transform edge)
        {
            var (doses, whistles) = (0, false);
            foreach (var chamber in chambers)
            {
                doses += CountOf(chamber);
                foreach (var dose in chamber) whistles |= dose.Chemical.IsWhistle;
            }

            var size = new Size(chambers.Count, whistles, doses);
            _radius = size.Radius;
            var wide = size.Radius / BaseRadius;
            var bottom = stick != null ? size.Tail : HolderDepth;
            var top = bottom + size.Tube;

            tube.localPosition = Vector3.up * bottom;
            tube.localScale = new Vector3(wide, size.Tube / BaseTube, wide);
            if (fold != null) Place(fold, bottom, wide);
            if (edge != null) Place(edge, top, wide);
            for (var i = 0; i < noses.Length; i++) noses[i].SetActive(i == size.Version);
            Widen(nose, wide);
            if (!IsOpen) nose.localPosition = Vector3.up * top;
            whistle.SetActive(whistles);
            Place(whistle.transform, bottom, wide);

            var lowTie = whistles ? LowTieOverWhistle : LowTie;
            ShowBands(chambers, bottom + lowTie + 0.008f, top - HighTie - 0.011f, wide);
            if (stick != null) TieStick(top, bottom + lowTie, top - HighTie);

            var height = IsOpen ? top : top + size.Nose;
            return (Mathf.Max(WidthShare * height, 2f * size.Radius), height, new Vector3(-0.2f * size.Radius, bottom + 0.003f, 0f));
        }

        private void ShowBands(IReadOnlyList<IReadOnlyList<ChemicalDose>> chambers, float from, float to, float wide)
        {
            var height = Mathf.Min(BaseBand, (to - from - BandGap * (chambers.Count - 1)) / chambers.Count);
            var (middle, step) = ((from + to) / 2f, height + BandGap);
            for (var i = 0; i < bands.Length; i++)
            {
                // The one being loaded has none until there is something in it.
                var isShown = i < chambers.Count && (!IsOpen || i < chambers.Count - 1 || chambers[i].Count > 0);
                bands[i].gameObject.SetActive(isShown);
                if (!isShown) continue;
                bands[i].transform.localPosition = Vector3.up * (middle + ((chambers.Count - 1) / 2f - i) * step);
                bands[i].transform.localScale = new Vector3(wide, height / BaseBand, wide);
                // White without pigments, with or without powder: an empty chamber does not give itself away.
                var color = ChemicalDose.MixColor(chambers[i], out var hasPigment);
                Paint(bands[i], hasPigment ? AsPaint(color) : null);
            }

            for (var i = 0; i < trims.Length; i++)
            {
                trims[i].gameObject.SetActive(chambers.Count > 1);
                Place(trims[i], middle + ((trims.Length - 1) / 2f - i) * step, wide);
            }
        }

        // It runs along one side, up to the nose.
        private void TieStick(float length, params float[] heights)
        {
            stick.localPosition = new Vector3(StickOffset, length / 2f, 0f);
            // Unity's cylinder is 2 units tall and 1 wide.
            stick.localScale = new Vector3(2f * StickRadius, length / 2f, 2f * StickRadius);
            for (var i = 0; i < ties.Length; i++)
            {
                // Around the two of them, so it is longer that way.
                ties[i].localPosition = new Vector3(StickRadius, heights[i], 0f);
                ties[i].localScale = new Vector3((_radius + StickRadius + 0.0008f) / BaseRadius, 1f, (_radius + 0.001f) / BaseRadius);
            }
        }

        private static void Place(Transform piece, float height, float wide)
        {
            piece.localPosition = Vector3.up * height;
            Widen(piece, wide);
        }
    }
}
