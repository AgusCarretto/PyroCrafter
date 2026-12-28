using DG.Tweening;
using PyroCrafter.Pyrotechnics;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>Shows the work in progress. Holds no rules, so the feel can change without touching them.</summary>
    public sealed class AssemblyStationView : MonoBehaviour
    {
        private const float PunchSeconds = 0.22f;

        [SerializeField] private AssemblyStation station;
        [SerializeField] private Transform flatCardboard;
        [SerializeField] private Transform openTube;
        [SerializeField] private Transform sealedTube;
        [SerializeField, Tooltip("Mound at the mouth of the open tube.")] private Transform powder;
        [SerializeField, Tooltip("Mound growth per measure, so overloading is visible.")] private float moundPerDose = 0.009f;

        private void OnEnable()
        {
            station.CardboardPlaced += OnCardboardPlaced;
            station.Rolled += OnRolled;
            station.DoseAdded += OnDoseAdded;
            station.TubeSealed += OnTubeSealed;
            station.FuseAttached += OnFuseAttached;
            station.Discarded += OnDiscarded;
            station.Restored += OnRestored;
            Show(null);
        }

        private void OnDisable()
        {
            station.CardboardPlaced -= OnCardboardPlaced;
            station.Rolled -= OnRolled;
            station.DoseAdded -= OnDoseAdded;
            station.TubeSealed -= OnTubeSealed;
            station.FuseAttached -= OnFuseAttached;
            station.Discarded -= OnDiscarded;
            station.Restored -= OnRestored;
        }

        private void OnCardboardPlaced() => Show(flatCardboard);

        private void OnRolled()
        {
            powder.gameObject.SetActive(false);
            Show(openTube);
        }

        private void OnDoseAdded(int doseCount)
        {
            powder.gameObject.SetActive(true);
            var scale = powder.localScale;
            scale.y = moundPerDose * doseCount;
            powder.localScale = scale;
            Punch(openTube);
        }

        private void OnTubeSealed() => Show(sealedTube);

        private void OnFuseAttached(FireworkItem firework) => Show(null);

        private void OnDiscarded() => Show(null);

        // Replays the steps up to where the work was left.
        private void OnRestored()
        {
            switch (station.Step)
            {
                case AssemblyStep.Flat:
                    OnCardboardPlaced();
                    break;
                case AssemblyStep.Open:
                    OnRolled();
                    if (station.DoseCount > 0) OnDoseAdded(station.DoseCount);
                    break;
                case AssemblyStep.Sealed:
                    OnTubeSealed();
                    break;
            }
        }

        private void Show(Transform current)
        {
            flatCardboard.gameObject.SetActive(flatCardboard == current);
            openTube.gameObject.SetActive(openTube == current);
            sealedTube.gameObject.SetActive(sealedTube == current);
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
