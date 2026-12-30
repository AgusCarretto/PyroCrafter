using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Pyrotechnics;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>What each step sounds like. Paper rustles; plastic clicks.</summary>
    public sealed class AssemblySounds : MonoBehaviour
    {
        [SerializeField] private AssemblyStation station;
        [SerializeField] private AudioService sounds;

        private SoundId CasingSound => station.Casing.Kind is ShellKind.Tube or ShellKind.Fountain ? SoundId.PaperRoll : SoundId.PlasticClick;

        private void OnEnable()
        {
            station.CasingPlaced += OnCasingPlaced;
            station.Opened += OnCasingWorked;
            station.DoseAdded += OnDoseAdded;
            station.SeparatorPlaced += OnPiecePlaced;
            station.Closed += OnCasingWorked;
            station.StickAttached += OnPiecePlaced;
            station.FuseAttached += OnFuseAttached;
            station.Discarded += OnDiscarded;
        }

        private void OnDisable()
        {
            station.CasingPlaced -= OnCasingPlaced;
            station.Opened -= OnCasingWorked;
            station.DoseAdded -= OnDoseAdded;
            station.SeparatorPlaced -= OnPiecePlaced;
            station.Closed -= OnCasingWorked;
            station.StickAttached -= OnPiecePlaced;
            station.FuseAttached -= OnFuseAttached;
            station.Discarded -= OnDiscarded;
        }

        private void OnCasingPlaced() => Play(SoundId.PutOnWood, 0.45f);

        private void OnCasingWorked() => Play(CasingSound, 0.6f);

        private void OnDoseAdded(int doseCount) => Play(SoundId.Refill, 0.35f);

        private void OnPiecePlaced() => Play(SoundId.PlasticClick, 0.4f);

        private void OnFuseAttached(FireworkItem firework) => Play(SoundId.PutOnWood, 0.5f);

        private void OnDiscarded() => Play(SoundId.BoxThud, 0.4f);

        private void Play(SoundId sound, float volume) => sounds.PlayOnce(sound, station.transform.position, volume);
    }
}
