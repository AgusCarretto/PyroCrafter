using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>A suggested recipe for the book. It guides the player; it never limits what can be built.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Recipe Guide", fileName = "RecipeGuide")]
    public sealed class RecipeGuideSO : ScriptableObject
    {
        [Serializable]
        private struct ChamberLoad
        {
            public ChemicalDose[] doses;
        }

        [SerializeField] private ShellSO shell;
        [SerializeField, Tooltip("In the order they are loaded.")] private ChamberLoad[] chambers;
        [SerializeField] private FuseSO fuse;
        [SerializeField, Tooltip("Short player-facing steps, in order. The book adds the numbers.")] private string[] steps;

        public IReadOnlyList<string> Steps => steps;

        public FireworkRecipe CreateRecipe() => new(shell, chambers.Select(chamber => chamber.doses), fuse);
    }
}
