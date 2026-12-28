using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>Owns the state of the current game and applies to it what happens in the world.</summary>
    public sealed class GameSession : MonoBehaviour
    {
        [SerializeField] private GameTextSO texts;

        public Wallet Wallet { get; } = new();
        public ProductRegistry Products { get; } = new();

        private void OnEnable() => EventBus.Subscribe<FireworkTested>(OnFireworkTested);

        private void OnDisable() => EventBus.Unsubscribe<FireworkTested>(OnFireworkTested);

        // In Start because by then every view has subscribed.
        private void Start() => Wallet.PublishBalance();

        private void OnFireworkTested(FireworkTested test)
        {
            var recipe = test.Recipe;
            if (Products.RecordTest(recipe))
            {
                Wallet.AddResearchPoints(recipe.DiscoveryPoints);
                EventBus.Publish(new RecipeApproved(recipe));
                Notify(texts.FormatApproval(recipe.Shell.ProductName, recipe.DiscoveryPoints));
            }
            else if (recipe.Validity == MixValidity.Empty) Notify(texts.EmptyNotice);
            else if (recipe.Validity == MixValidity.Overloaded)
                Notify(texts.FormatOverload(recipe.TotalDoses, recipe.Shell.MaxDoses));
        }

        private static void Notify(string text) => EventBus.Publish(new NoticeRaised(text));
    }
}
