using System.Collections.Generic;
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
            foreach (var guide in guides)
            {
                var recipe = guide.CreateRecipe();
                AppendEntry(text, texts.FormatGuideName(recipe.Shell.ProductName), recipe);
                for (var i = 0; i < guide.Steps.Count; i++)
                    text.Append('\n').Append(i + 1).Append(". ").Append(guide.Steps[i]);
                text.Append("\n<i>").Append(texts.FormatOverloadNote(recipe.Shell.MaxDoses)).Append("</i>");
            }

            return text.ToString();
        }

        private string BuildApproved()
        {
            var text = StartSection(texts.ApprovedHeader);
            if (_approved.Count == 0) return text.Append('\n').Append(texts.NoApprovedRecipes).ToString();

            foreach (var recipe in _approved)
                AppendEntry(text, GameTextSO.Capitalize(recipe.Shell.ProductName), recipe);
            return text.ToString();
        }

        private static StringBuilder StartSection(string header) =>
            new StringBuilder("<size=130%><b>").Append(header).Append("</b></size>");

        private void AppendEntry(StringBuilder text, string title, FireworkRecipe recipe) =>
            text.Append("\n<b>").Append(title).Append("</b>\n").Append(texts.FormatRecipe(recipe));
    }
}
