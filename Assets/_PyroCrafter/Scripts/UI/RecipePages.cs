using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using PyroCrafter.Data;

namespace PyroCrafter.UI
{
    /// <summary>Splits the approved recipes into pages: under a title per product, as many on each line as fit.</summary>
    public static class RecipePages
    {
        private const string Separator = "  ·  ";
        private static readonly Regex Tags = new("<.*?>");

        /// <param name="linesPerPage">Titles included.</param>
        /// <param name="lettersPerLine">Without counting the tags, which are not seen.</param>
        /// <returns>None if there are no recipes. Each page starts with a line break, to go under a header.</returns>
        public static List<string> Split(IEnumerable<FireworkRecipe> approved, GameTextSO texts, int linesPerPage, int lettersPerLine)
        {
            var pages = new List<string>();
            var page = new StringBuilder();
            var free = linesPerPage;

            // The simplest products first.
            foreach (var group in approved.OrderBy(recipe => recipe.Shell.Value).ThenBy(recipe => recipe.Chambers.Count)
                         .ThenBy(recipe => recipe.HasWhistle).GroupBy(texts.FormatApprovedGroup))
            {
                // A title alone at the bottom would say nothing.
                if (free < 2) TurnPage();
                WriteLine($"<b>{group.Key}</b>");
                foreach (var line in FillLines(ListMixes(group), lettersPerLine))
                {
                    if (free == 0)
                    {
                        TurnPage();
                        WriteLine($"<b>{texts.FormatContinuedGroup(group.First())}</b>");
                    }

                    WriteLine(line);
                }
            }

            if (page.Length > 0) TurnPage();
            return pages;

            void WriteLine(string line)
            {
                page.Append('\n').Append(line);
                free--;
            }

            void TurnPage()
            {
                pages.Add(page.ToString());
                page.Clear();
                free = linesPerPage;
            }
        }

        // With colours there can be thousands, so the latest ones come first.
        private static IEnumerable<string> ListMixes(IGrouping<string, FireworkRecipe> group)
        {
            var mixes = group.Select(GameTextSO.FormatApprovedMix);
            return group.First().Shell.TakesColor ? mixes.Reverse() : mixes.OrderBy(mix => mix, StringComparer.Ordinal);
        }

        private static IEnumerable<string> FillLines(IEnumerable<string> mixes, int letters)
        {
            var line = string.Empty;
            var used = 0;
            foreach (var mix in mixes)
            {
                var length = Tags.Replace(mix, string.Empty).Length;
                if (used > 0 && used + Separator.Length + length > letters)
                {
                    yield return line;
                    line = string.Empty;
                    used = 0;
                }

                line = used > 0 ? line + Separator + mix : mix;
                used += used > 0 ? Separator.Length + length : length;
            }

            if (used > 0) yield return line;
        }
    }
}
