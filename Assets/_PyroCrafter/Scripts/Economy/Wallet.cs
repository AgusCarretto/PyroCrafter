using System;
using PyroCrafter.Core;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>The player's money. Kept in whole cents, so halves and quarters never drift.</summary>
    [Serializable]
    public sealed class Wallet
    {
        private const decimal CentsPerUnit = 100m;

        [SerializeField] private long cents;

        public decimal Money => cents / CentsPerUnit;

        public Wallet() { }

        public Wallet(decimal money) => cents = ToCents(money);

        public void AddMoney(decimal amount)
        {
            cents += ToCents(amount);
            PublishBalance();
        }

        /// <returns>False, leaving the balance as it was, if there is not enough.</returns>
        public bool TrySpend(decimal amount)
        {
            var price = ToCents(amount);
            if (price > cents) return false;
            cents -= price;
            PublishBalance();
            return true;
        }

        public void PublishBalance() => EventBus.Publish(new WalletChanged(Money));

        private static long ToCents(decimal money) => (long)Math.Round(money * CentsPerUnit, MidpointRounding.AwayFromZero);
    }
}
