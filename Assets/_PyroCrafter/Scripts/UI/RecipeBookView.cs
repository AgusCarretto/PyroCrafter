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
        [SerializeField] private PagedText guidePages;
        [SerializeField] private PagedText approvedPages;
        [SerializeField] private Color headerColor = new(1f, 0.71f, 0.22f);
        [SerializeField, Min(1)] private int guidesPerPage = 2;
        [SerializeField, Min(2), Tooltip("Of approved recipes, under the header.")] private int linesPerPage = 28;
        [SerializeField, Min(10), Tooltip("Of approved recipes.")] private int lettersPerLine = 50;

        private readonly List<FireworkRecipe> _approved = new();

        private void Awake()
        {
            titleLabel.text = texts.BookTitle;
            guidePages.Show(BuildGuides());
            ShowApproved();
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
            ShowApproved();
        }

        private List<string> BuildGuides()
        {
            var pages = new List<string>();
            for (var first = 0; first < guides.Length; first += guidesPerPage)
            {
                var text = new StringBuilder(FormatHeader(texts.GuidesHeader));
                ShellSO noted = null;
                foreach (var guide in guides.Skip(first).Take(guidesPerPage))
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

                // What is true for all of them, on the page that opens first.
                if (first == 0) text.Append('\n').Append(texts.BookTips);
                pages.Add(text.ToString());
            }

            return pages;
        }

        private void ShowApproved()
        {
            var header = FormatHeader(texts.ApprovedHeader);
            var pages = RecipePages.Split(_approved, texts, linesPerPage, lettersPerLine);
            if (pages.Count == 0) pages.Add("\n" + texts.NoApprovedRecipes);
            approvedPages.Show(pages.ConvertAll(page => header + page));
        }

        private string FormatHeader(string header) =>
            $"<size=130%><b><color=#{ColorUtility.ToHtmlStringRGB(headerColor)}>{header}</color></b></size>";
    }
}
