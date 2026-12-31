using System;
using System.Collections.Generic;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Pyrotechnics;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>Their numbers are part of the save file. Guided is sealed and with its stick on: only what flies goes through it.</summary>
    public enum AssemblyStep { Empty, Flat, Open, Sealed, Guided }

    /// <summary>
    /// Builds a firework step by step: casing, open it up (cardboard is rolled), measures of powder and pigment, seal, stick if it flies, fuse.
    /// Each station works with one casing. With the right skill, separators split it into chambers that are loaded one
    /// after the other. It never judges the mix: an empty or overloaded one can be finished and fails later, when lit.
    /// </summary>
    public sealed class AssemblyStation : MonoBehaviour, IInteractable
    {
        private const float OutputCheckRadius = 0.025f;

        [SerializeField] private GameTextSO texts;
        [SerializeField] private GameSession session;
        [SerializeField, Tooltip("The only one it works with. It decides what goes in and what each step is called.")] private ShellSO casing;
        [SerializeField, Tooltip("Where the fireworks made here can be lit.")] private TestZone testZone;
        [SerializeField, Tooltip("Point the jar tips over.")] private Transform pourPoint;
        [SerializeField, Tooltip("First spot for finished fireworks; the next ones line up along its X axis.")]
        private Transform output;
        [SerializeField, Min(1)] private int maxOutputs = 6;
        [SerializeField, Min(0.01f), Tooltip("In metres. No less than what one of them takes up.")] private float outputSpacing = 0.07f;
        [SerializeField, Min(0.1f)] private float holdSeconds = 0.5f;

        // The last one is the one being loaded.
        private readonly List<List<ChemicalDose>> _chambers = new() { new List<ChemicalDose>() };

        // One event per step so visuals and sound can be polished separately.
        public event Action CasingPlaced;
        public event Action Opened;
        public event Action<int> DoseAdded;
        public event Action SeparatorPlaced;
        public event Action Closed;
        public event Action StickAttached;
        public event Action<FireworkItem> FuseAttached;
        public event Action Discarded;
        public event Action Restored;

        public AssemblyStep Step { get; private set; }

        /// <summary>Measures in the chamber being loaded.</summary>
        public int DoseCount { get; private set; }

        public ShellSO Casing => casing;
        public IReadOnlyList<IReadOnlyList<ChemicalDose>> Chambers => _chambers;

        private List<ChemicalDose> CurrentChamber => _chambers[^1];
        // Asked every frame while aiming with it, so no LINQ.
        private bool HasWhistle
        {
            get
            {
                foreach (var chamber in _chambers)
                    foreach (var dose in chamber)
                        if (dose.Chemical.IsWhistle) return true;
                return false;
            }
        }

        private int MaxChambers => session.Skills.MaxChambersOf(casing);
        private float HoldSeconds => holdSeconds * session.Skills.HoldTimeFactor;

        public Interaction GetInteraction(ICarryable heldItem)
        {
            var part = heldItem as CraftPart;
            if (part != null && part.IsUnavailable) return Interaction.Blocked(part.UnavailableHint);

            var component = part != null ? part.Component : null;
            if (component != null && !casing.Takes(component)) return Interaction.Blocked(texts.RefusalOf(component));

            var steps = texts.StepsOf(casing);
            switch (Step)
            {
                case AssemblyStep.Empty:
                    return component == casing
                        ? Interaction.Tap(steps.place)
                        : Interaction.Blocked(steps.needsCasing);
                case AssemblyStep.Flat:
                    return heldItem == null
                        ? Interaction.Hold(steps.open, HoldSeconds)
                        : Interaction.Blocked(steps.needsOpening);
                case AssemblyStep.Open when component is ChemicalSO { IsWhistle: true } && HasWhistle:
                    return Interaction.Blocked(texts.AlreadyWhistlesHint);
                case AssemblyStep.Open when component is ChemicalSO:
                    return DoseCount < casing.MaxPhysicalDoses
                        ? Interaction.Tap(texts.AddDoseLabel)
                        : Interaction.Blocked(steps.full);
                case AssemblyStep.Open when component is SeparatorSO:
                    return _chambers.Count < MaxChambers
                        ? Interaction.Tap(texts.PlaceSeparatorLabel)
                        : Interaction.Blocked(texts.NoMoreChambersHint);
                case AssemblyStep.Open:
                    return heldItem == null
                        ? Interaction.Hold(steps.seal, HoldSeconds)
                        : Interaction.Blocked(steps.needsSealing);
                case AssemblyStep.Sealed when casing.Stick != null:
                    return component == casing.Stick
                        ? Interaction.Tap(texts.AttachStickLabel)
                        : Interaction.Blocked(texts.NeedsStickHint);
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
                    PlaceCasing(part);
                    return true;
                case AssemblyStep.Flat:
                    Open();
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
                case AssemblyStep.Sealed when casing.Stick != null:
                    AttachStick(part);
                    return true;
                default:
                    AttachFuse(part);
                    return true;
            }
        }

        /// <summary>
        /// Takes apart whatever is on the station. Every measure goes back to its jar, and so do the separators
        /// and the casing unless it was already sealed. The stick is only tied on, so it can always be used again.
        /// </summary>
        public void Discard()
        {
            if (Step == AssemblyStep.Empty) return;
            foreach (var chamber in _chambers)
                foreach (var dose in chamber) session.Stock.Add(dose.Chemical, dose.Count);
            if (Step == AssemblyStep.Guided) session.Stock.Add(casing.Stick, 1);
            if (Step is AssemblyStep.Flat or AssemblyStep.Open)
            {
                session.Stock.Add(casing, 1);
                if (_chambers.Count > 1) session.Stock.Add(casing.Separator, _chambers.Count - 1);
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
        public void RestoreWork(AssemblyStep step, IEnumerable<List<ChemicalDose>> chambers)
        {
            Clear();
            Step = step;
            _chambers.Clear();
            _chambers.AddRange(chambers);
            if (_chambers.Count == 0) _chambers.Add(new List<ChemicalDose>());
            foreach (var dose in CurrentChamber) DoseCount += dose.Count;

            if (Step == AssemblyStep.Open) PublishLoad();
            Restored?.Invoke();
        }

        /// <summary>A finished firework out of nowhere, for whoever finds it a place. What is on the station stays as it is.</summary>
        public FireworkItem Create(FireworkRecipe recipe)
        {
            var firework = Instantiate(recipe.Shell.FireworkPrefab, transform.parent).GetComponent<FireworkItem>();
            firework.Initialize(recipe, session.Products.StatusOf(recipe), testZone);
            return firework;
        }

        private void PlaceCasing(CraftPart part)
        {
            session.Stock.TryTake(casing);
            part.ReturnToSupply();
            Step = AssemblyStep.Flat;
            CasingPlaced?.Invoke();
        }

        private void Open()
        {
            Step = AssemblyStep.Open;
            PublishLoad();
            Opened?.Invoke();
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
            Closed?.Invoke();
        }

        private void AttachStick(CraftPart stick)
        {
            session.Stock.TryTake(stick.Component);
            stick.ReturnToSupply();
            Step = AssemblyStep.Guided;
            StickAttached?.Invoke();
        }

        private void AttachFuse(CraftPart fuse)
        {
            var recipe = new FireworkRecipe(casing, _chambers, (FuseSO)fuse.Component);
            session.Stock.TryTake(fuse.Component);
            fuse.ReturnToSupply();

            var firework = Create(recipe);
            firework.PlaceOn(FindFreeOutput(), output.rotation);

            Clear();
            FuseAttached?.Invoke(firework);
        }

        private void Clear()
        {
            _chambers.Clear();
            _chambers.Add(new List<ChemicalDose>());
            DoseCount = 0;
            Step = AssemblyStep.Empty;
            EventBus.Publish(new CraftReadoutChanged(string.Empty));
        }

        private void PublishLoad() =>
            EventBus.Publish(new CraftReadoutChanged(texts.FormatLoad(_chambers.Count, MaxChambers, CurrentChamber, DoseCount, casing.MaxDoses)));

        private Vector3 FindFreeOutput()
        {
            var spot = output.position;
            for (var i = 0; i < maxOutputs; i++)
            {
                spot = output.position + output.right * (i * outputSpacing);
                // Raised so the check sees items on the desk, not the desk itself.
                if (!Physics.CheckSphere(spot + Vector3.up * (OutputCheckRadius * 2f), OutputCheckRadius,
                        GameLayers.InteractableMask))
                    break;
            }

            return spot;
        }
    }
}
