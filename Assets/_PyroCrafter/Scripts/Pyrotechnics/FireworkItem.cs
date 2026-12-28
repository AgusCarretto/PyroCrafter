using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.World;
using UnityEngine;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>A finished firework the player can carry, and light in the test yard.</summary>
    public sealed class FireworkItem : CarryableProp, IIgnitable
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField, Tooltip("Where the lighter touches and the sparks come out.")] private Transform fuseTip;

        // Cached because the interaction prompt reads it every frame.
        private string _displayName;
        private TestZone _testZone;

        public FireworkRecipe Recipe { get; private set; }
        public ProductStatus Status { get; private set; }
        public bool IsLit { get; private set; }
        public Transform FuseTip => fuseTip;
        public override string DisplayName => _displayName;
        public bool CanIgnite => !IsLit && !IsHeld && _testZone.Contains(transform.position);

        private void OnEnable() => EventBus.Subscribe<RecipeApproved>(OnRecipeApproved);

        private void OnDisable() => EventBus.Unsubscribe<RecipeApproved>(OnRecipeApproved);

        /// <param name="status">Status of its recipe: new units of an approved one need no test of their own.</param>
        /// <param name="testZone">The only place where it can be lit.</param>
        public void Initialize(FireworkRecipe recipe, ProductStatus status, TestZone testZone)
        {
            Recipe = recipe;
            _testZone = testZone;
            SetStatus(status);
        }

        public void Ignite()
        {
            if (IsLit) return;
            if (!CanIgnite)
            {
                EventBus.Publish(new NoticeRaised(texts.IgniteInYardNotice));
                return;
            }

            IsLit = true;
            // Out of reach from here on: a burning fuse means stepping back, not picking it up.
            gameObject.layer = GameLayers.Default;
            _testZone.StartTest(this);
        }

        // Units built before the approval are the same recipe, so they are approved too.
        private void OnRecipeApproved(RecipeApproved approval)
        {
            if (approval.Recipe.RecipeSignature == Recipe.RecipeSignature) SetStatus(ProductStatus.ApprovedForSale);
        }

        private void SetStatus(ProductStatus status)
        {
            Status = status;
            var productName = Recipe.Shell.ProductName;
            _displayName = status == ProductStatus.ApprovedForSale
                ? texts.FormatApproved(productName)
                : texts.FormatUntested(productName);
        }
    }
}
