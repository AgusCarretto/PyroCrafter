using System;
using System.Collections;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.World;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>
    /// Workbench with one slot per kind of piece. Pieces go in any order and can be taken back;
    /// filling the last slot assembles the firework.
    /// </summary>
    public sealed class AssemblyStation : MonoBehaviour, IInteractable
    {
        [Serializable]
        private sealed class Slot
        {
            public Transform anchor;
            [NonSerialized] public CraftPart Part;
        }

        private const int MaxOutputs = 6;
        private const float OutputSpacing = 0.07f;
        private const float OutputCheckRadius = 0.025f;

        [SerializeField] private GameTextSO texts;
        [SerializeField] private Slot shellSlot;
        [SerializeField] private Slot chemicalSlot;
        [SerializeField] private Slot fuseSlot;
        [SerializeField, Tooltip("First spot for finished fireworks; the next ones line up along its X axis.")]
        private Transform output;
        [SerializeField, Min(0f)] private float assembleSeconds = 0.35f;

        private Slot[] _slots;
        private bool _isAssembling;

        public string InteractionLabel => texts.PlacePieceLabel;

        private void Awake() => _slots = new[] { shellSlot, chemicalSlot, fuseSlot };

        public bool CanInteract(ICarryable heldItem) =>
            !_isAssembling && heldItem is CraftPart part && SlotFor(part.Component) is { } slot && slot.Part == null;

        public bool Interact(ICarryable heldItem)
        {
            if (!CanInteract(heldItem)) return false;

            var part = (CraftPart)heldItem;
            var slot = SlotFor(part.Component);
            slot.Part = part;
            part.MountOn(slot.anchor);
            part.Grabbed += OnPartGrabbed;

            if (Array.TrueForAll(_slots, s => s.Part != null)) StartCoroutine(Assemble());
            return true;
        }

        private Slot SlotFor(CraftComponentSO component) => component switch
        {
            ShellSO => shellSlot,
            ChemicalSO => chemicalSlot,
            FuseSO => fuseSlot,
            _ => null
        };

        private void OnPartGrabbed(CarryableProp part) => Release(Array.Find(_slots, s => s.Part == part));

        private void Release(Slot slot)
        {
            slot.Part.Grabbed -= OnPartGrabbed;
            slot.Part = null;
        }

        private IEnumerator Assemble()
        {
            _isAssembling = true;
            var recipe = new FireworkRecipe((ShellSO)shellSlot.Part.Component,
                (ChemicalSO)chemicalSlot.Part.Component, (FuseSO)fuseSlot.Part.Component);

            // Grabbing a piece halfway through would leave a firework missing one.
            foreach (var slot in _slots) slot.Part.SetGrabbable(false);

            var center = shellSlot.Part.transform.position;
            for (var elapsed = 0f; elapsed < assembleSeconds; elapsed += Time.deltaTime)
            {
                var progress = Mathf.SmoothStep(0f, 1f, elapsed / assembleSeconds);
                SlideTo(center, chemicalSlot, progress);
                SlideTo(center, fuseSlot, progress);
                yield return null;
            }

            foreach (var slot in _slots)
            {
                var part = slot.Part;
                Release(slot);
                part.ReturnToSupply();
            }

            var firework = Instantiate(recipe.Shell.FireworkPrefab, transform.parent).GetComponent<FireworkItem>();
            firework.Initialize(recipe);
            firework.PlaceOn(FindFreeOutput(), output.rotation);
            _isAssembling = false;
        }

        private static void SlideTo(Vector3 center, Slot slot, float progress) =>
            slot.Part.transform.position = Vector3.Lerp(slot.anchor.position, center, progress);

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
