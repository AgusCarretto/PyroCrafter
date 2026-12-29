using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Pyrotechnics;

namespace PyroCrafter.Economy
{
    /// <summary>The player serves in person: hands over the firework they are holding, or charges for the one the customer chose.</summary>
    public sealed class ManualStandOperator : IStandOperator
    {
        private readonly GameTextSO _texts;

        public ManualStandOperator(GameTextSO texts) => _texts = texts;

        public void Attend(StandController stand, float deltaTime) { }

        public Interaction GetInteraction(StandController stand, ICarryable heldItem)
        {
            // Without a customer the counter is just a surface to rest things on.
            if (!stand.HasCustomer) return Interaction.None;
            if (heldItem is FireworkItem { IsLit: false }) return Interaction.Tap(_texts.SellLabel);
            return stand.Reserved != null ? Interaction.Tap(_texts.ChargeLabel) : Interaction.Blocked(_texts.NeedsFireworkHint);
        }

        public bool Interact(StandController stand, ICarryable heldItem)
        {
            if (!stand.HasCustomer) return false;
            if (heldItem is not FireworkItem { IsLit: false } firework)
            {
                stand.TrySellReserved();
                return false;
            }

            if (!stand.TrySell(firework.Recipe))
            {
                EventBus.Publish(new NoticeRaised(_texts.NotApprovedNotice, true));
                return false;
            }

            firework.Consume();
            return true;
        }
    }
}
