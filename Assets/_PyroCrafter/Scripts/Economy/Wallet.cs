using System;
using PyroCrafter.Core;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>The player's two currencies: cash and research points.</summary>
    [Serializable]
    public sealed class Wallet
    {
        [SerializeField] private int money;
        [SerializeField] private int researchPoints;

        public int Money => money;
        public int ResearchPoints => researchPoints;

        public void AddMoney(int amount)
        {
            money += amount;
            PublishBalance();
        }

        /// <returns>False, leaving the balance as it was, if there is not enough.</returns>
        public bool TrySpend(int amount)
        {
            if (amount > money) return false;
            money -= amount;
            PublishBalance();
            return true;
        }

        public void AddResearchPoints(int amount)
        {
            researchPoints += amount;
            PublishBalance();
        }

        public void PublishBalance() => EventBus.Publish(new WalletChanged(money, researchPoints));
    }
}
