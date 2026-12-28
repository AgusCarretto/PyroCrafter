using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.World
{
    /// <summary>The bed: by day it skips ahead to the night, by night it sleeps until morning.</summary>
    public sealed class TimeSkipPoint : MonoBehaviour, IInteractable
    {
        [SerializeField] private DayNightCycleManager cycle;
        [SerializeField] private GameTextSO texts;

        // Works with something in hand, so a firework can be carried straight from the desk into the night.
        public Interaction GetInteraction(ICarryable heldItem) =>
            Interaction.Tap(cycle.IsDay ? texts.SkipToNightLabel : texts.SleepLabel);

        public bool Interact(ICarryable heldItem)
        {
            if (cycle.IsDay)
            {
                cycle.SkipToNight();
                return false;
            }

            cycle.SleepUntilMorning();
            EventBus.Publish(new PlayerSlept());
            return false;
        }
    }
}
