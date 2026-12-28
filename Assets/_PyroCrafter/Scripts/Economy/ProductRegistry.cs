using System;
using System.Collections.Generic;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Economy
{
    public enum ProductStatus
    {
        // Zero on purpose: anything never explicitly approved counts as untested.
        Untested = 0,
        ApprovedForSale = 1
    }

    /// <summary>Which recipes may be sold. Approval belongs to the recipe, never to a single unit.</summary>
    [Serializable]
    public sealed class ProductRegistry
    {
        [SerializeField] private List<string> approvedSignatures = new();

        public IReadOnlyList<string> ApprovedSignatures => approvedSignatures;

        public ProductStatus StatusOf(FireworkRecipe recipe) =>
            approvedSignatures.Contains(recipe.RecipeSignature) ? ProductStatus.ApprovedForSale : ProductStatus.Untested;

        /// <summary>Approves the recipe if its test went well.</summary>
        /// <returns>True only for the test that got it approved, so rewards are given once.</returns>
        public bool RecordTest(FireworkRecipe recipe)
        {
            if (recipe.Validity != MixValidity.Valid || StatusOf(recipe) == ProductStatus.ApprovedForSale) return false;
            approvedSignatures.Add(recipe.RecipeSignature);
            return true;
        }
    }
}
