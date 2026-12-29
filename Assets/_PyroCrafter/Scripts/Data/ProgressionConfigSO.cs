using System;
using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>What every good firework is worth, and how much XP each level takes.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Progression Config", fileName = "ProgressionConfig")]
    public sealed class ProgressionConfigSO : ScriptableObject
    {
        /// <summary>XP of a firework, from the lightest valid load to the fullest one. In between it grows evenly.</summary>
        [Serializable]
        private struct ChamberXp
        {
            [Min(0), Tooltip("With one dose in each chamber.")] public int lightest;
            [Min(0), Tooltip("With every chamber at its safe maximum.")] public int fullest;
        }

        private const int RoundingStep = 10;
        private const int MaxXpPerLevel = 1_000_000;

        [Header("XP")]
        [SerializeField, Tooltip("One entry per number of chambers: 1, 2, 3... The last one also covers anything bigger.")]
        private ChamberXp[] xpByChambers =
        {
            new() { lightest = 10, fullest = 18 }, new() { lightest = 30, fullest = 45 }, new() { lightest = 55, fullest = 80 }
        };
        [SerializeField, Min(1f), Tooltip("Times the XP of the same firework without the whistle.")] private float whistleXpFactor = 1.6f;
        [SerializeField, Min(1), Tooltip("Total, not extra: 5 means the first approval is worth 5 times the base XP.")]
        private int firstApprovalXpMultiplier = 5;
        [SerializeField, Range(0f, 1f), Tooltip("Share of the base XP earned by selling one. 0 leaves XP only for the yard.")]
        private float saleXpFraction = 0.25f;

        [Header("Money")]
        [SerializeField, Range(0f, 1f), Tooltip("Share of the sale price paid by every good firework set off in the yard.")]
        private float validDetonationCashFraction = 0.5f;

        [Header("Levels")]
        [SerializeField, Tooltip("XP to go from level 1 to 2, from 2 to 3, and so on.")]
        private int[] xpPerLevel = { 100, 160, 240, 350, 480 };
        [SerializeField, Min(1.01f), Tooltip("Past the table, each level takes this many times the previous one.")]
        private float growthAfterTable = 1.3f;
        [SerializeField, Min(0)] private int skillPointsPerLevel = 1;

        public int SkillPointsPerLevel => skillPointsPerLevel;

        public int BaseXp(FireworkRecipe recipe)
        {
            var chambers = recipe.Chambers.Count;
            var range = xpByChambers[Mathf.Min(chambers, xpByChambers.Length) - 1];
            var extraDoses = recipe.TotalDoses - chambers;
            var ofItsSize = Mathf.Lerp(range.lightest, range.fullest, extraDoses / (float)Mathf.Max(1, chambers * (recipe.Shell.MaxDoses - 1)));
            return Round(ofItsSize * recipe.Shell.XpMultiplier * (recipe.HasWhistle ? whistleXpFactor : 1f));
        }

        public int DetonationXp(FireworkRecipe recipe, bool isFirstApproval) =>
            BaseXp(recipe) * (isFirstApproval ? firstApprovalXpMultiplier : 1);

        public int SaleXp(FireworkRecipe recipe) => Round(BaseXp(recipe) * saleXpFraction);

        /// <summary>Rounded to the cent.</summary>
        public decimal DetonationCash(FireworkRecipe recipe) =>
            Math.Round(recipe.SalePrice * (decimal)validDetonationCashFraction, 2, MidpointRounding.AwayFromZero);

        /// <summary>XP needed to leave a level for the next one.</summary>
        public int XpToLeave(int level)
        {
            if (level <= xpPerLevel.Length) return xpPerLevel[level - 1];
            var grown = xpPerLevel[^1] * Math.Pow(growthAfterTable, level - xpPerLevel.Length);
            // Past any level a person could reach, it stops growing instead of overflowing.
            return grown >= MaxXpPerLevel ? MaxXpPerLevel : (int)Math.Ceiling(grown / RoundingStep) * RoundingStep;
        }

        private static int Round(float xp) => (int)Math.Round(xp, MidpointRounding.AwayFromZero);
    }
}
