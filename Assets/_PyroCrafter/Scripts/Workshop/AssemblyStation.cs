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
    /// With the right skill, separators split the tube into chambers that are loaded one after the other.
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

        // The last one is the one being loaded.
        private readonly List<List<ChemicalDose>> _chambers = new() { new List<ChemicalDose>() };
        private ShellSO _shell;

        // One event per step so visuals and sound can be polished separately.
        public event Action CardboardPlaced;
        public event Action Rolled;
        public event Action<int> DoseAdded;
        public event Action SeparatorPlaced;
        public event Action TubeSealed;
        public event Action<FireworkItem> FuseAttached;
        public event Action Discarded;
        public event Action Restored;

        public AssemblyStep Step { get; private set; }

        /// <summary>Measures in the chamber being loaded.</summary>
        public int DoseCount { get; private set; }

        /// <summary>The cardboard being worked on, or null.</summary>
        public ShellSO Shell => _shell;
        public IReadOnlyList<IReadOnlyList<ChemicalDose>> Chambers => _chambers;

        private List<ChemicalDose> CurrentChamber => _chambers[^1];
        private float HoldSeconds => holdSeconds * session.Skills.HoldTimeFactor;

        public Interaction GetInteraction(ICarryable heldItem)
        {
            var part = heldItem as CraftPart;
            if (part != null && part.IsUnavailable) return Interaction.Blocked(part.UnavailableHint);

            var component = part != null ? part.Component : null;
            switch (Step)
            {
                case AssemblyStep.Empty:
                    return component is ShellSO
                        ? Interaction.Tap(texts.PlaceCardboardLabel)
                        : Interaction.Blocked(texts.NeedsCardboardHint);
                case AssemblyStep.Flat:
                    return heldItem == null
                        ? Interaction.Hold(texts.RollLabel, HoldSeconds)
                        : Interaction.Blocked(texts.NeedsRollingHint);
                case AssemblyStep.Open when component is ChemicalSO:
                    return DoseCount < _shell.MaxPhysicalDoses
                        ? Interaction.Tap(texts.AddDoseLabel)
                        : Interaction.Blocked(texts.TubeFullHint);
                case AssemblyStep.Open when component is SeparatorSO:
                    return _chambers.Count < session.Skills.MaxChambers
                        ? Interaction.Tap(texts.PlaceSeparatorLabel)
                        : Interaction.Blocked(texts.NoMoreChambersHint);
                case AssemblyStep.Open:
                    return heldItem == null
                        ? Interaction.Hold(texts.SealLabel, HoldSeconds)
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
                case AssemblyStep.Open when part != null && part.Component is SeparatorSO:
                    PlaceSeparator(part);
                    return true;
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
        /// Takes apart whatever is on the station. All the powder goes back to the jar, and so do the separators
        /// and the cardboard unless the tube was already sealed.
        /// </summary>
        public void Discard()
        {
            if (Step == AssemblyStep.Empty) return;
            foreach (var chamber in _chambers)
                foreach (var dose in chamber) session.Stock.Add(dose.Chemical, dose.Count);
            if (Step != AssemblyStep.Sealed)
            {
                session.Stock.Add(_shell, 1);
                if (_chambers.Count > 1) session.Stock.Add(_shell.Separator, _chambers.Count - 1);
            }

            Clear();
            Discarded?.Invoke();
        }

        /// <summary>Puts back a finished firework from a saved game.</summary>
        public void RestoreFirework(FireworkRecipe recipe, Vector3 position, Quaternion rotation) =>
            Create(recipe).Drop(position, rotation);

        /// <summary>The same, on a free spot of the desk.</summary>
        public FireworkItem RestoreOnDesk(FireworkRecipe recipe)
        {
            var firework = Create(recipe);
            firework.PlaceOn(FindFreeOutput(), output.rotation);
            // So the next one already finds this spot taken.
            Physics.SyncTransforms();
            return firework;
        }

        /// <summary>Puts back work in progress from a saved game. Its materials were already paid for.</summary>
        public void RestoreWork(AssemblyStep step, ShellSO shell, IEnumerable<List<ChemicalDose>> chambers)
        {
            Clear();
            _shell = shell;
            Step = step;
            _chambers.Clear();
            _chambers.AddRange(chambers);
            if (_chambers.Count == 0) _chambers.Add(new List<ChemicalDose>());
            foreach (var dose in CurrentChamber) DoseCount += dose.Count;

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
            ChemicalDose.AddTo(CurrentChamber, (ChemicalSO)jar.Component);
            DoseCount++;
            jar.Pour(pourPoint.position);
            PublishLoad();
            DoseAdded?.Invoke(DoseCount);
        }

        private void PlaceSeparator(CraftPart separator)
        {
            session.Stock.TryTake(separator.Component);
            separator.ReturnToSupply();
            _chambers.Add(new List<ChemicalDose>());
            DoseCount = 0;
            PublishLoad();
            SeparatorPlaced?.Invoke();
        }

        private void Seal()
        {
            Step = AssemblyStep.Sealed;
            TubeSealed?.Invoke();
        }

        private void AttachFuse(CraftPart fuse)
        {
            var recipe = new FireworkRecipe(_shell, _chambers, (FuseSO)fuse.Component);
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
            _chambers.Clear();
            _chambers.Add(new List<ChemicalDose>());
            DoseCount = 0;
            Step = AssemblyStep.Empty;
            EventBus.Publish(new CraftReadoutChanged(string.Empty));
        }

        private void PublishLoad() =>
            EventBus.Publish(new CraftReadoutChanged(texts.FormatLoad(_chambers.Count, session.Skills.MaxChambers,
                CurrentChamber, DoseCount, _shell.MaxDoses)));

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
