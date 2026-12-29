using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;

namespace PyroCrafter.UI
{
    /// <summary>
    /// Recipe book overlay. It never pauses the game nor captures input, and it only informs:
    /// nothing here limits what can be built.
    /// </summary>
    public sealed class RecipeBookView : MonoBehaviour
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField] private RecipeGuideSO[] guides;
        [SerializeField, Tooltip("Child toggled on and off; this component must stay enabled to hear events.")]
        private GameObject panel;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text guidesLabel;
        [SerializeField] private TMP_Text approvedLabel;
        [SerializeField] private Color headerColor = new(1f, 0.71f, 0.22f);

        [SerializeField, Tooltip("How many recipes with colours are listed for one, two and three chambers. There can be thousands.")]
        private int[] colorRecipesShown = { 12, 8, 4 };

        private readonly List<FireworkRecipe> _approved = new();

        private void Awake()
        {
            titleLabel.text = texts.BookTitle;
            guidesLabel.text = BuildGuides();
            approvedLabel.text = BuildApproved();
            panel.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<RecipeBookToggled>(OnToggled);
            EventBus.Subscribe<RecipeApproved>(OnRecipeApproved);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<RecipeBookToggled>(OnToggled);
            EventBus.Unsubscribe<RecipeApproved>(OnRecipeApproved);
        }

        private void OnToggled(RecipeBookToggled _) => panel.SetActive(!panel.activeSelf);

        private void OnRecipeApproved(RecipeApproved approval)
        {
            if (_approved.Exists(known => known.RecipeSignature == approval.Recipe.RecipeSignature)) return;
            _approved.Add(approval.Recipe);
            approvedLabel.text = BuildApproved();
        }

        private string BuildGuides()
        {
            var text = StartSection(texts.GuidesHeader);
            ShellSO noted = null;
            foreach (var guide in guides)
            {
                var recipe = guide.CreateRecipe();
                text.Append("\n<b>").Append(texts.FormatGuideName(recipe)).Append("</b>\n").Append(texts.FormatRecipe(recipe));
                for (var i = 0; i < guide.Steps.Count; i++)
                    text.Append('\n').Append(i + 1).Append(". ").Append(guide.Steps[i]);
                // Once per casing: it says the same for every guide that uses it, and the page is short.
                if (recipe.Shell != noted) text.Append("\n<i>").Append(texts.FormatOverloadNote(recipe.Shell.MaxDoses)).Append("</i>");
                noted = recipe.Shell;
                text.Append('\n');
            }

            return text.Append('\n').Append(texts.BookTips).ToString();
        }

        private string BuildApproved()
        {
            var text = StartSection(texts.ApprovedHeader);
            if (_approved.Count == 0) return text.Append('\n').Append(texts.NoApprovedRecipes).ToString();

            // One line per group, with the simplest products first.
            foreach (var group in _approved.OrderBy(recipe => recipe.Shell.Value).ThenBy(recipe => recipe.Chambers.Count)
                         .GroupBy(texts.FormatApprovedGroup))
                text.Append("\n<b>").Append(group.Key).Append("</b>\n").Append(string.Join("  ·  ", ListMixes(group.ToList())));
            return text.ToString();
        }

        private IEnumerable<string> ListMixes(List<FireworkRecipe> group)
        {
            var mixes = group.Select(GameTextSO.FormatApprovedMix);
            if (!group[0].Shell.TakesColor) return mixes.OrderBy(mix => mix, StringComparer.Ordinal);

            // The latest ones, because all of them would never fit.
            var shown = colorRecipesShown[Mathf.Min(group[0].Chambers.Count, colorRecipesShown.Length) - 1];
            mixes = mixes.Reverse().Take(shown);
            return group.Count > shown ? mixes.Append(texts.FormatMoreApproved(group.Count - shown)) : mixes;
        }

        private StringBuilder StartSection(string header) => new StringBuilder("<size=130%><b><color=#")
            .Append(ColorUtility.ToHtmlStringRGB(headerColor)).Append('>').Append(header).Append("</color></b></size>");
    }
}
