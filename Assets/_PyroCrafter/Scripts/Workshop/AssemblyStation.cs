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
        public event Action Restored;

        public AssemblyStep Step { get; private set; }
        public int DoseCount { get; private set; }

        /// <summary>The cardboard being worked on, or null.</summary>
        public ShellSO Shell => _shell;
        public IReadOnlyList<ChemicalDose> Doses => _doses;

        public Interaction GetInteraction(ICarryable heldItem)
        {
            var part = heldItem as CraftPart;
            if (part != null && part.IsOutOfStock) return Interaction.Blocked(part.OutOfStockHint);

            var component = part != null ? part.Component : null;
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

        /// <summary>
        /// Takes apart whatever is on the station. All the powder goes back to the jar, and the cardboard too
        /// unless the tube was already sealed.
        /// </summary>
        public void Discard()
        {
            if (Step == AssemblyStep.Empty) return;
            foreach (var dose in _doses) session.Stock.Add(dose.Chemical, dose.Count);
            if (Step != AssemblyStep.Sealed) session.Stock.Add(_shell, 1);
            Clear();
            Discarded?.Invoke();
        }

        /// <summary>Puts back a finished firework from a saved game.</summary>
        public void RestoreFirework(FireworkRecipe recipe, Vector3 position, Quaternion rotation) =>
            Create(recipe).Drop(position, rotation);

        /// <summary>Puts back work in progress from a saved game. Its materials were already paid for.</summary>
        public void RestoreWork(AssemblyStep step, ShellSO shell, IEnumerable<ChemicalDose> doses)
        {
            Clear();
            _shell = shell;
            Step = step;
            foreach (var dose in doses)
            {
                _doses.Add(dose);
                DoseCount += dose.Count;
            }

            if (Step == AssemblyStep.Open) PublishLoad();
            Restored?.Invoke();
        }

        private FireworkItem Create(FireworkRecipe recipe)
        {
            var firework = Instantiate(recipe.Shell.FireworkPrefab, transform.parent).GetComponent<FireworkItem>();
            firework.Initialize(recipe, session.Products.StatusOf(recipe), testZone);
            return firework;
        }

        private void PlaceCardboard(CraftPart cardboard)
        {
            _shell = (ShellSO)cardboard.Component;
            session.Stock.TryTake(_shell);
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
            session.Stock.TryTake(jar.Component);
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
            session.Stock.TryTake(fuse.Component);
            fuse.ReturnToSupply();

            var firework = Create(recipe);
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
