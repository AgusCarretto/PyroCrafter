using PyroCrafter.Data;
using PyroCrafter.World;
using UnityEngine;

namespace PyroCrafter.Pyrotechnics
{
    public enum ProductStatus
    {
        // Zero on purpose: anything never explicitly approved counts as untested.
        Untested = 0,
        ApprovedForSale = 1
    }

    /// <summary>The combination of pieces that identifies a product. Approval applies to the recipe.</summary>
    public readonly struct FireworkRecipe
    {
        public readonly ShellSO Shell;
        public readonly ChemicalSO Chemical;
        public readonly FuseSO Fuse;

        public FireworkRecipe(ShellSO shell, ChemicalSO chemical, FuseSO fuse) =>
            (Shell, Chemical, Fuse) = (shell, chemical, fuse);
    }

    /// <summary>A finished firework the player can carry, and light once block 1C adds the lighter.</summary>
    public sealed class FireworkItem : CarryableProp
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField, Tooltip("Where the lighter touches and the sparks come out.")] private Transform fuseTip;

        // Cached because the interaction prompt reads it every frame.
        private string _displayName;

        public FireworkRecipe Recipe { get; private set; }
        public ProductStatus Status { get; private set; }
        public Transform FuseTip => fuseTip;
        public override string DisplayName => _displayName;

        public void Initialize(FireworkRecipe recipe)
        {
            Recipe = recipe;
            Status = ProductStatus.Untested;
            _displayName = texts.FormatUntested(recipe.Shell.ProductName);
        }
    }
}
