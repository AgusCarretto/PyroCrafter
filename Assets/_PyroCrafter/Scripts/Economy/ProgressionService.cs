using System;
using PyroCrafter.Core;
using PyroCrafter.Data;

// Unity would rather have a build profile symbol, but this one is what every development build already has.
#pragma warning disable UAC0009

namespace PyroCrafter.Economy
{
    /// <summary>What a saved game keeps about the player's progress.</summary>
    [Serializable]
    public sealed class ProgressionState
    {
        public int level = 1;
        /// <summary>Towards the next level, not since the start of the game.</summary>
        public int xp;
        /// <summary>Not spent yet.</summary>
        public int skillPoints;

        public bool IsValid => level >= 1 && xp >= 0 && skillPoints >= 0;
    }

    /// <summary>Turns XP into levels, and levels into skill points.</summary>
    public sealed class ProgressionService
    {
        private readonly ProgressionConfigSO _config;

        /// <summary>XP, level or points changed.</summary>
        public event Action Changed;

        public ProgressionState State { get; }
        public int Level => State.level;
        public int Xp => State.xp;
        public int XpForNextLevel => _config.XpToLeave(State.level);
        public int SkillPoints => State.skillPoints;

        public ProgressionService(ProgressionConfigSO config, ProgressionState state)
        {
            _config = config;
            State = state;
            // XP converted from an older save, or a curve that got easier, may be worth more than one level.
            // Silent: this happens while the scene wakes up, before anyone can show or play anything.
            LevelUp(isAnnounced: false);
        }

        public void AddXp(int amount)
        {
            if (amount <= 0) return;
            State.xp += amount;
            LevelUp(isAnnounced: true);
            Publish();
        }

        /// <returns>The XP earned.</returns>
        public int RewardDetonation(FireworkRecipe recipe, bool isFirstApproval) => Reward(_config.DetonationXp(recipe, isFirstApproval));

        /// <returns>The XP earned.</returns>
        public int RewardSale(FireworkRecipe recipe) => Reward(_config.SaleXp(recipe));

        /// <returns>False, leaving them as they were, if there are not enough.</returns>
        public bool TrySpendPoints(int amount)
        {
            if (amount > State.skillPoints) return false;
            State.skillPoints -= amount;
            Publish();
            return true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Points out of nowhere, to try things out.</summary>
        public void GrantPoints(int amount)
        {
            if (amount <= 0) return;
            State.skillPoints += amount;
            Publish();
        }
#endif

        public void Publish()
        {
            Changed?.Invoke();
            EventBus.Publish(new ProgressChanged(Level, Xp, XpForNextLevel, SkillPoints));
        }

        private int Reward(int xp)
        {
            AddXp(xp);
            return xp;
        }

        private void LevelUp(bool isAnnounced)
        {
            while (State.xp >= XpForNextLevel)
            {
                State.xp -= XpForNextLevel;
                State.level++;
                State.skillPoints += _config.SkillPointsPerLevel;
                if (isAnnounced) EventBus.Publish(new LevelReached(State.level, _config.SkillPointsPerLevel));
            }
        }
    }
}
