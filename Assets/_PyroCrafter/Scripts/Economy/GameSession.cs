using System.Collections.Generic;
using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;

// Unity would rather have a build profile symbol, but this one is what every development build already has.
#pragma warning disable UAC0009

namespace PyroCrafter.Economy
{
    /// <summary>Owns the state of the current game and applies to it what happens in the world.</summary>
    public sealed class GameSession : MonoBehaviour
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField] private ComponentCatalogSO catalog;
        [SerializeField] private ProgressionConfigSO progressionConfig;
        [SerializeField] private SkillTreeSO skillTree;

        private ProgressionState _progressionState = new();
        private List<string> _unlockedSkills = new();
        private ProgressionService _progression;
        private SkillTreeService _skills;

        public Wallet Wallet { get; private set; } = new();
        public ProductRegistry Products { get; private set; } = new();
        public SupplyStock Stock { get; private set; } = new();

        // Made on demand: other components may ask while the scene is still waking up.
        public ProgressionService Progression => _progression ??= new ProgressionService(progressionConfig, _progressionState);
        public SkillTreeService Skills => _skills ??= new SkillTreeService(skillTree, _unlockedSkills, Progression);
        public IReadOnlyList<string> UnlockedSkills => _unlockedSkills;

        private void OnEnable()
        {
            EventBus.Subscribe<FireworkTested>(RecordTest);
            EventBus.Subscribe<SkillRequested>(OnSkillRequested);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            EventBus.Subscribe<DevGrantRequested>(Grant);
#endif
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FireworkTested>(RecordTest);
            EventBus.Unsubscribe<SkillRequested>(OnSkillRequested);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            EventBus.Unsubscribe<DevGrantRequested>(Grant);
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Through the same services as everything else, so it is shown and saved like what is earned.</summary>
        public void Grant(DevGrantRequested request)
        {
            if (request.SkillPoints > 0) Progression.GrantPoints(request.SkillPoints);
            if (request.Money > 0m) Wallet.AddMoney(request.Money);
        }
#endif

        // In Start because by then every view has subscribed.
        private void Start()
        {
            Wallet.PublishBalance();
            Progression.Publish();
            Skills.PublishStatuses();
            foreach (var signature in Products.ApprovedSignatures)
                if (catalog.ReadRecipe(signature) is { } recipe) EventBus.Publish(new RecipeApproved(recipe));
        }

        /// <summary>Continues a saved game. Only valid while the scene is waking up, before anyone reads the state.</summary>
        public void Restore(Wallet wallet, ProductRegistry products, SupplyStock stock, ProgressionState progression,
            List<string> unlockedSkills) =>
            (Wallet, Products, Stock, _progressionState, _unlockedSkills) = (wallet, products, stock, progression, unlockedSkills);

        /// <summary>Approves and rewards a firework that went off, or tells the player why it did not count.</summary>
        public void RecordTest(FireworkTested test)
        {
            var recipe = test.Recipe;
            // An empty first chamber never bursts, so there is nothing to say about the hand.
            if (test.Place == BurstPlace.InHand && recipe.Chambers[0].Validity != MixValidity.Empty) Notify(texts.BurstInHandNotice);
            else if (recipe.Validity != MixValidity.Valid) Notify(texts.FormatFailure(recipe));
            else if (test.Place == BurstPlace.Elsewhere) Notify(texts.BurstOutsideNotice);
            else Reward(recipe);
        }

        private void Reward(FireworkRecipe recipe)
        {
            var isFirstApproval = Products.RecordTest(recipe);
            var money = progressionConfig.DetonationCash(recipe);
            // Announced before the XP, so that a new level is told after what earned it.
            EventBus.Publish(new FireworkRewarded(progressionConfig.DetonationXp(recipe, isFirstApproval), money, isFirstApproval));
            if (money > 0m) Wallet.AddMoney(money);
            Progression.RewardDetonation(recipe, isFirstApproval);
            if (isFirstApproval) EventBus.Publish(new RecipeApproved(recipe));
        }

        private void OnSkillRequested(SkillRequested request)
        {
            var isUnlocked = Skills.TryUnlock(request.Node);
            Notify(isUnlocked ? texts.FormatSkillUnlocked(request.Node) : texts.FormatSkillStatus(request.Node, Skills.StatusOf(request.Node)), !isUnlocked);
        }

        private static void Notify(string text, bool isRefusal = false) => EventBus.Publish(new NoticeRaised(text, isRefusal));
    }
}
