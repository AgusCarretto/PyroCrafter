using System;
using System.Collections.Generic;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Pyrotechnics;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    public enum AssemblyStep { Empty, Flat, Open, Sealed }

    /// <summary>
    /// Builds a firework step by step: cardboard, roll, measures of powder, seal, fuse.
    /// It never judges the mix: an empty or overloaded tube can be finished and fails later, when lit.
    /// </summary>
    public sealed class AssemblyStation : MonoBehaviour, IInteractable
    {
        private const int MaxOutputs = 6;
        private const float OutputSpacing = 0.07f;
        private const float OutputCheckRadius = 0.025f;

        [SerializeField] private GameTextSO texts;
        [SerializeField] private GameSession session;
        [SerializeField, Tooltip("Where the fireworks made here can be lit.")] private TestZone testZone;
        [SerializeField, Tooltip("Point the jar tips over.")] private Transform pourPoint;
        [SerializeField, Tooltip("First spot for finished fireworks; the next ones line up along its X axis.")]
        private Transform output;
        [SerializeField, Min(0.1f)] private float holdSeconds = 0.5f;

        private readonly List<ChemicalDose> _doses = new();
        private ShellSO _shell;

        // One event per step so visuals and sound can be polished separately.
        public event Action CardboardPlaced;
        public event Action Rolled;
        public event Action<int> DoseAdded;
        public event Action TubeSealed;
        public event Action<FireworkItem> FuseAttached;
        public event Action Discarded;

        public AssemblyStep Step { get; private set; }
        public int DoseCount { get; private set; }

        public Interaction GetInteraction(ICarryable heldItem)
        {
            var component = heldItem is CraftPart part ? part.Component : null;
            switch (Step)
            {
                case AssemblyStep.Empty:
                    return component is ShellSO
                        ? Interaction.Tap(texts.PlaceCardboardLabel)
                        : Interaction.Blocked(texts.NeedsCardboardHint);
                case AssemblyStep.Flat:
                    return heldItem == null
                        ? Interaction.Hold(texts.RollLabel, holdSeconds)
                        : Interaction.Blocked(texts.NeedsRollingHint);
                case AssemblyStep.Open when component is ChemicalSO:
                    return DoseCount < _shell.MaxPhysicalDoses
                        ? Interaction.Tap(texts.AddDoseLabel)
                        : Interaction.Blocked(texts.TubeFullHint);
                case AssemblyStep.Open:
                    return heldItem == null
                        ? Interaction.Hold(texts.SealLabel, holdSeconds)
                        : Interaction.Blocked(texts.NeedsSealingHint);
                default:
                    return component is FuseSO
                        ? Interaction.Tap(texts.AttachFuseLabel)
                        : Interaction.Blocked(texts.NeedsFuseHint);
            }
        }

        public bool Interact(ICarryable heldItem)
        {
            if (GetInteraction(heldItem).Kind is not (InteractionKind.Tap or InteractionKind.Hold)) return false;

            var part = heldItem as CraftPart;
            switch (Step)
            {
                case AssemblyStep.Empty:
                    PlaceCardboard(part);
                    return true;
                case AssemblyStep.Flat:
                    Roll();
                    return false;
                case AssemblyStep.Open when part != null:
                    AddDose(part);
                    return false;
                case AssemblyStep.Open:
                    Seal();
                    return false;
                default:
                    AttachFuse(part);
                    return true;
            }
        }

        /// <summary>Throws away whatever is on the station.</summary>
        public void Discard()
        {
            if (Step == AssemblyStep.Empty) return;
            Clear();
            Discarded?.Invoke();
        }

        private void PlaceCardboard(CraftPart cardboard)
        {
            _shell = (ShellSO)cardboard.Component;
            cardboard.ReturnToSupply();
            Step = AssemblyStep.Flat;
            CardboardPlaced?.Invoke();
        }

        private void Roll()
        {
            Step = AssemblyStep.Open;
            PublishLoad();
            Rolled?.Invoke();
        }

        private void AddDose(CraftPart jar)
        {
            ChemicalDose.AddTo(_doses, (ChemicalSO)jar.Component);
            DoseCount++;
            jar.Pour(pourPoint.position);
            PublishLoad();
            DoseAdded?.Invoke(DoseCount);
        }

        private void Seal()
        {
            Step = AssemblyStep.Sealed;
            TubeSealed?.Invoke();
        }

        private void AttachFuse(CraftPart fuse)
        {
            var recipe = new FireworkRecipe(_shell, _doses, (FuseSO)fuse.Component);
            fuse.ReturnToSupply();

            var firework = Instantiate(_shell.FireworkPrefab, transform.parent).GetComponent<FireworkItem>();
            firework.Initialize(recipe, session.Products.StatusOf(recipe), testZone);
            firework.PlaceOn(FindFreeOutput(), output.rotation);

            Clear();
            FuseAttached?.Invoke(firework);
        }

        private void Clear()
        {
            _shell = null;
            _doses.Clear();
            DoseCount = 0;
            Step = AssemblyStep.Empty;
            EventBus.Publish(new CraftReadoutChanged(string.Empty));
        }

        private void PublishLoad() =>
            EventBus.Publish(new CraftReadoutChanged(texts.FormatLoad(_doses, DoseCount, _shell.MaxDoses)));

        private Vector3 FindFreeOutput()
        {
            var spot = output.position;
            for (var i = 0; i < MaxOutputs; i++)
            {
                spot = output.position + output.right * (i * OutputSpacing);
                // Raised so the check sees items on the desk, not the desk itself.
                if (!Physics.CheckSphere(spot + Vector3.up * (OutputCheckRadius * 2f), OutputCheckRadius,
                        GameLayers.InteractableMask))
                    break;
            }

            return spot;
        }
    }
}
