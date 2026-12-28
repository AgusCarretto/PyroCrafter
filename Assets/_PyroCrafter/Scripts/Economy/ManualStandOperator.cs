using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Pyrotechnics;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>The player serves in person, handing over the firework they are holding.</summary>
    public sealed class ManualStandOperator : IStandOperator
    {
        private readonly GameTextSO _texts;

        public ManualStandOperator(GameTextSO texts) => _texts = texts;

        public void Attend(StandController stand, float deltaTime) { }

        public Interaction GetInteraction(StandController stand, ICarryable heldItem)
        {
            // Without a customer the counter is just a surface to rest things on.
            if (!stand.HasCustomer) return Interaction.None;
            return heldItem is FireworkItem { IsLit: false }
                ? Interaction.Tap(_texts.SellLabel)
                : Interaction.Blocked(_texts.NeedsFireworkHint);
        }

        public bool Interact(StandController stand, ICarryable heldItem)
        {
            if (!stand.HasCustomer || heldItem is not FireworkItem { IsLit: false } firework) return false;
            if (!stand.TrySell(firework.Recipe))
            {
                EventBus.Publish(new NoticeRaised(_texts.NotApprovedNotice));
                return false;
            }

            // Destroying waits for the end of the frame; a save before that must not find what was just sold.
            firework.gameObject.SetActive(false);
            Object.Destroy(firework.gameObject);
            return true;
        }
    }
}
