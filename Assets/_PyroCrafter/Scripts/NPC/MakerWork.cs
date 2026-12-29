using System;
using System.Collections.Generic;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using UnityEngine;

namespace PyroCrafter.NPC
{
    public enum MakerState { NoRecipe, Paused, TrayFull, NoStock, Making }

    /// <summary>
    /// The rules of the maker: which recipes they may make, when they have to wait, and what each unit costs.
    /// Materials are only taken once a unit is finished, and all at the same time: whatever stops them halfway,
    /// nothing is lost, and the player can use the same supplies meanwhile.
    /// </summary>
    public sealed class MakerWork
    {
        private readonly ShellSO _casing;
        private readonly ProductRegistry _products;
        private readonly SupplyStock _stock;
        private readonly Func<bool> _hasRoom;
        private readonly float _secondsPerUnit;
        // The most valuable first.
        private readonly List<FireworkRecipe> _recipes = new();
        private FireworkRecipe _chosen;
        private bool _isPaused;
        private float _elapsed;
        private (MakerState, FireworkRecipe, CraftComponentSO) _announced;

        /// <summary>The state, the recipe or what is missing is no longer the same.</summary>
        public event Action Changed;

        /// <summary>A unit is ready, and already paid for. There is room for it.</summary>
        public event Action<FireworkRecipe> Finished;

        /// <param name="casing">Of the bench they work at. They make nothing else.</param>
        /// <param name="hasRoom">Whether one more finished firework fits.</param>
        public MakerWork(ShellSO casing, ProductRegistry products, SupplyStock stock, Func<bool> hasRoom, float secondsPerUnit) =>
            (_casing, _products, _stock, _hasRoom, _secondsPerUnit) = (casing, products, stock, hasRoom, secondsPerUnit);

        public int RecipeCount => _recipes.Count;

        /// <summary>What the player chose; until then, the most valuable one. Null if there is none.</summary>
        public FireworkRecipe Recipe => _chosen ?? (_recipes.Count > 0 ? _recipes[0] : null);

        /// <summary>Empty while nobody chose, so that a better recipe can still take its place.</summary>
        public string ChosenSignature => _chosen != null ? _chosen.RecipeSignature : string.Empty;

        public bool IsPaused => _isPaused;

        /// <summary>From 0 to 1, how much of the current unit is done.</summary>
        public float Progress => Mathf.Clamp01(_elapsed / _secondsPerUnit);

        /// <summary>The first material that ran out, or null.</summary>
        public CraftComponentSO Missing => Recipe != null ? _stock.FindMissing(Recipe.Materials) : null;

        public MakerState State =>
            Recipe == null ? MakerState.NoRecipe :
            _isPaused ? MakerState.Paused :
            !_hasRoom() ? MakerState.TrayFull :
            Missing != null ? MakerState.NoStock : MakerState.Making;

        /// <summary>Adds a recipe to what they can make. Ignored if it is not approved, or not for their bench.</summary>
        public void Learn(FireworkRecipe recipe)
        {
            if (recipe.Shell != _casing || _products.StatusOf(recipe) != ProductStatus.ApprovedForSale || Find(recipe.RecipeSignature) != null) return;
            var before = Recipe;
            var place = _recipes.FindIndex(known => known.SalePrice < recipe.SalePrice);
            _recipes.Insert(place < 0 ? _recipes.Count : place, recipe);
            if (Recipe != before) _elapsed = 0f;
            Announce();
        }

        /// <summary>Goes through the recipes, from the most to the least valuable, and around again.</summary>
        public void ChooseNext()
        {
            if (_recipes.Count == 0) return;
            var before = Recipe;
            _chosen = _recipes[(_recipes.IndexOf(before) + 1) % _recipes.Count];
            if (_chosen != before) _elapsed = 0f;
            Announce();
        }

        public void TogglePause()
        {
            _isPaused = !_isPaused;
            Announce();
        }

        /// <summary>Goes on from a saved game. Its approved recipes have to be known by now.</summary>
        public void Restore(string chosenSignature, bool isPaused, float progress)
        {
            _chosen = Find(chosenSignature);
            _isPaused = isPaused;
            _elapsed = Mathf.Clamp01(progress) * _secondsPerUnit;
            Announce();
        }

        public void Tick(float deltaTime)
        {
            if (State == MakerState.Making)
            {
                _elapsed += deltaTime;
                if (_elapsed >= _secondsPerUnit && _stock.TryTake(Recipe.Materials))
                {
                    _elapsed = 0f;
                    Finished?.Invoke(Recipe);
                }
            }

            Announce();
        }

        private FireworkRecipe Find(string signature)
        {
            foreach (var recipe in _recipes)
                if (recipe.RecipeSignature == signature) return recipe;
            return null;
        }

        private void Announce()
        {
            var now = (State, Recipe, Missing);
            if (now.State == _announced.Item1 && now.Recipe == _announced.Item2 && now.Missing == _announced.Item3) return;
            _announced = now;
            Changed?.Invoke();
        }
    }
}
