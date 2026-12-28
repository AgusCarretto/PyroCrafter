using PyroCrafter.Data;
using PyroCrafter.Economy;

namespace PyroCrafter.Workshop
{
    public enum RefillResult { Refilled, WrongSupply, AlreadyFull }

    /// <summary>What a delivery box holds, and the rules for emptying it onto the desk.</summary>
    public sealed class SupplyBatch
    {
        public CraftComponentSO Component { get; }
        public int Units { get; private set; }

        public SupplyBatch(CraftComponentSO component, int units) => (Component, Units) = (component, units);

        /// <summary>Moves as much as fits; the rest stays in the box.</summary>
        public RefillResult RefillInto(SupplyStock stock, CraftComponentSO target)
        {
            if (target != Component) return RefillResult.WrongSupply;
            var moved = stock.Add(target, Units);
            Units -= moved;
            return moved > 0 ? RefillResult.Refilled : RefillResult.AlreadyFull;
        }
    }
}
