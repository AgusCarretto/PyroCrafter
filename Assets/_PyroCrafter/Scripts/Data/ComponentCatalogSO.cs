using System;
using System.Collections.Generic;
using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>Every material in the game, so a save file can name them by id.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Component Catalog", fileName = "ComponentCatalog")]
    public sealed class ComponentCatalogSO : ScriptableObject
    {
        [SerializeField] private CraftComponentSO[] components;

        /// <returns>Null if no material has that id.</returns>
        public CraftComponentSO Find(string id) => Array.Find(components, component => component.Id == id);

        /// <summary>The opposite of <see cref="FireworkRecipe.RecipeSignature"/>.</summary>
        /// <returns>Null if the signature is malformed or names a material that no longer exists.</returns>
        public FireworkRecipe ReadRecipe(string signature)
        {
            var parts = signature.Split('|');
            if (parts.Length is < 3 or > 4 || Find(parts[0]) is not ShellSO shell || Find(parts[2]) is not FuseSO fuse) return null;
            if ((shell.Stick != null ? shell.Stick.Id : null) != (parts.Length > 3 ? parts[3] : null)) return null;

            var chambers = new List<List<ChemicalDose>>();
            foreach (var chamber in parts[1].Split('/'))
            {
                var doses = new List<ChemicalDose>();
                foreach (var entry in chamber.Split('+', StringSplitOptions.RemoveEmptyEntries))
                {
                    var dose = entry.Split(':');
                    if (dose.Length != 2 || Find(dose[0]) is not ChemicalSO chemical || !int.TryParse(dose[1], out var count))
                        return null;
                    doses.Add(new ChemicalDose(chemical, count));
                }

                chambers.Add(doses);
            }

            return new FireworkRecipe(shell, chambers, fuse);
        }
    }
}
