using DG.Tweening;
using PyroCrafter.Data;
using PyroCrafter.Pyrotechnics;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>Shows the work in progress. Holds no rules, so the feel can change without touching them.</summary>
    public sealed class AssemblyStationView : MonoBehaviour
    {
        private const float PunchSeconds = 0.22f;
        // From the edge of the casing to where the jar tips over.
        private static readonly Vector3 PourOffset = new(0.07f, 0.09f, 0f);
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private AssemblyStation station;
        [SerializeField, Tooltip("As it is put on the mat: a sheet of cardboard, or a closed capsule.")] private Transform flat;
        [SerializeField] private Transform open;
        [SerializeField] private Transform closed;
        [SerializeField, Tooltip("With its stick on. Empty for what does not fly.")] private Transform guided;
        [SerializeField, Tooltip("Mound at the mouth of the open casing. It takes the colour of the pigments.")] private MeshRenderer powder;
        [SerializeField, Tooltip("Disc at the mouth, on top of the chambers already closed.")] private Transform separator;
        [SerializeField, Tooltip("One ring per closed chamber, around the open casing.")] private GameObject[] chamberRings;
        [SerializeField, Tooltip("Mound growth per measure, so overloading is visible.")] private float moundPerDose = 0.009f;

        [SerializeField, Tooltip("Those of the pieces above that grow with what goes in. The first one is the open one.")] private FireworkShape[] shapes = { };
        [SerializeField, Tooltip("Kept over the edge of the open casing as it grows.")] private Transform pourPoint;

        private MaterialPropertyBlock _tint;

        private void Awake() => _tint = new MaterialPropertyBlock();

        private void OnEnable()
        {
            station.CasingPlaced += OnCasingPlaced;
            station.Opened += OnOpened;
            station.DoseAdded += OnDoseAdded;
            station.SeparatorPlaced += OnSeparatorPlaced;
            station.Closed += OnClosed;
            station.StickAttached += OnStickAttached;
            station.FuseAttached += OnFuseAttached;
            station.Discarded += OnDiscarded;
            station.Restored += OnRestored;
            Show(null);
        }

        private void OnDisable()
        {
            station.CasingPlaced -= OnCasingPlaced;
            station.Opened -= OnOpened;
            station.DoseAdded -= OnDoseAdded;
            station.SeparatorPlaced -= OnSeparatorPlaced;
            station.Closed -= OnClosed;
            station.StickAttached -= OnStickAttached;
            station.FuseAttached -= OnFuseAttached;
            station.Discarded -= OnDiscarded;
            station.Restored -= OnRestored;
        }

        private void OnCasingPlaced() => Show(flat);

        private void OnOpened()
        {
            ShowChamber();
            Show(open);
        }

        private void OnSeparatorPlaced()
        {
            ShowChamber();
            Punch(open);
        }

        // A new chamber starts empty, with the disc of the previous one in sight.
        private void ShowChamber()
        {
            Fit();
            var full = station.Chambers.Count - 1;
            powder.gameObject.SetActive(false);
            separator.gameObject.SetActive(full > 0);
            for (var i = 0; i < chamberRings.Length; i++) chamberRings[i].SetActive(i < full);
        }

        private void OnDoseAdded(int doseCount)
        {
            Fit();
            powder.gameObject.SetActive(true);
            var scale = powder.transform.localScale;
            scale.y = moundPerDose * doseCount;
            powder.transform.localScale = scale;
            var color = ChemicalDose.MixColor(station.Chambers[^1], out var hasPigment);
            // Its own dark grey until there is some colour in it.
            if (hasPigment) _tint.SetColor(BaseColor, color / color.maxColorComponent);
            powder.SetPropertyBlock(hasPigment ? _tint : null);
            Punch(open);
        }

        private void OnClosed()
        {
            Fit();
            Show(closed);
        }

        private void OnStickAttached()
        {
            Fit();
            Show(guided);
        }

        private void Fit()
        {
            foreach (var shape in shapes) shape.Show(station.Chambers);
            if (shapes.Length == 0) return;
            var edge = shapes[0].transform.localPosition + shapes[0].Mouth.localPosition;
            pourPoint.localPosition = pourPoint.parent.InverseTransformPoint(shapes[0].transform.parent.TransformPoint(edge)) + PourOffset;
        }

        private void OnFuseAttached(FireworkItem firework) => Show(null);

        private void OnDiscarded() => Show(null);

        // Replays the steps up to where the work was left.
        private void OnRestored()
        {
            switch (station.Step)
            {
                case AssemblyStep.Flat:
                    OnCasingPlaced();
                    break;
                case AssemblyStep.Open:
                    OnOpened();
                    if (station.DoseCount > 0) OnDoseAdded(station.DoseCount);
                    break;
                case AssemblyStep.Sealed:
                    OnClosed();
                    break;
                case AssemblyStep.Guided:
                    OnStickAttached();
                    break;
            }
        }

        private void Show(Transform current)
        {
            flat.gameObject.SetActive(flat == current);
            open.gameObject.SetActive(open == current);
            closed.gameObject.SetActive(closed == current);
            if (guided != null) guided.gameObject.SetActive(guided == current);
            if (current != null) Punch(current);
        }

        private static void Punch(Transform target)
        {
            // Completing the previous punch first keeps quick taps from drifting the scale.
            target.DOKill(true);
            target.DOPunchScale(new Vector3(0.18f, -0.12f, 0.18f), PunchSeconds, 6).SetLink(target.gameObject);
        }
    }
}
