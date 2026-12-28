using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>A suggested recipe for the book. It guides the player; it never limits what can be built.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Recipe Guide", fileName = "RecipeGuide")]
    public sealed class RecipeGuideSO : ScriptableObject
    {
        [SerializeField] private ShellSO shell;
        [SerializeField] private ChemicalDose[] doses;
        [SerializeField] private FuseSO fuse;

        public FireworkRecipe CreateRecipe() => new(shell, doses, fuse);
    }
}
