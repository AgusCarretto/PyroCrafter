using System.Collections.Generic;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Core
{
    /// <summary>What the player can do right now changed. An empty text means nothing to do.</summary>
    public readonly struct InteractionPromptChanged : IGameEvent
    {
        public readonly string Text;

        public InteractionPromptChanged(string text) => Text = text;
    }

    /// <summary>A hold interaction advanced, from 0 to 1. Zero also means it ended or was cancelled.</summary>
    public readonly struct HoldProgressChanged : IGameEvent
    {
        public readonly float Progress;

        public HoldProgressChanged(float progress) => Progress = progress;
    }

    /// <summary>Short-lived note about the firework being built. An empty text hides it.</summary>
    public readonly struct CraftReadoutChanged : IGameEvent
    {
        public readonly string Text;

        public CraftReadoutChanged(string text) => Text = text;
    }

    /// <summary>One short sentence the player should read now. It disappears on its own.</summary>
    public readonly struct NoticeRaised : IGameEvent
    {
        public readonly string Text;

        public NoticeRaised(string text) => Text = text;
    }

    /// <summary>The player asked to open or close the recipe book.</summary>
    public readonly struct RecipeBookToggled : IGameEvent { }

    /// <summary>A firework went off in the test yard, well or badly. Its recipe says which.</summary>
    public readonly struct FireworkTested : IGameEvent
    {
        public readonly FireworkRecipe Recipe;
        public readonly Vector3 Position;

        public FireworkTested(FireworkRecipe recipe, Vector3 position) => (Recipe, Position) = (recipe, position);
    }

    /// <summary>
    /// A recipe may now be sold. Published once per recipe, after its first good test,
    /// and again when a saved game that had it approved is loaded.
    /// </summary>
    public readonly struct RecipeApproved : IGameEvent
    {
        public readonly FireworkRecipe Recipe;

        public RecipeApproved(FireworkRecipe recipe) => Recipe = recipe;
    }

    /// <summary>
    /// The game clock reached another minute, or day turned into night or back.
    /// Also published when the game starts, so listeners never have to ask for the time.
    /// </summary>
    public readonly struct TimeChanged : IGameEvent
    {
        public readonly int Day, Hour, Minute;
        public readonly bool IsDay;

        public TimeChanged(int day, int hour, int minute, bool isDay) =>
            (Day, Hour, Minute, IsDay) = (day, hour, minute, isDay);
    }

    /// <summary>A customer is now waiting at the stand, or no longer is: served, tired of waiting or gone for the night.</summary>
    public readonly struct CustomerWaitingChanged : IGameEvent
    {
        public readonly bool IsWaiting;

        public CustomerWaitingChanged(bool isWaiting) => IsWaiting = isWaiting;
    }

    /// <summary>A customer paid for one unit.</summary>
    public readonly struct SaleCompleted : IGameEvent
    {
        public readonly FireworkRecipe Recipe;
        public readonly int Price;

        public SaleCompleted(FireworkRecipe recipe, int price) => (Recipe, Price) = (recipe, price);
    }

    /// <summary>The player went to bed and it is morning.</summary>
    public readonly struct PlayerSlept : IGameEvent { }

    /// <summary>The player asked to save now.</summary>
    public readonly struct SaveRequested : IGameEvent { }

    /// <summary>The player asked to forget the saved game and start over.</summary>
    public readonly struct NewGameRequested : IGameEvent { }

    /// <summary>A screen that needs the mouse opened or closed. Meanwhile the player neither walks, looks nor acts.</summary>
    public readonly struct ModalToggled : IGameEvent
    {
        public readonly bool IsOpen;

        public ModalToggled(bool isOpen) => IsOpen = isOpen;
    }

    /// <summary>The online shop was opened from the computer, or should close.</summary>
    public readonly struct ShopToggled : IGameEvent
    {
        public readonly bool IsOpen;

        public ShopToggled(bool isOpen) => IsOpen = isOpen;
    }

    /// <summary>The player pressed the buy button of a pack. The shop decides whether it is sold.</summary>
    public readonly struct PackRequested : IGameEvent
    {
        public readonly SupplyPackSO Pack;

        public PackRequested(SupplyPackSO pack) => Pack = pack;
    }

    /// <summary>The player asked for the free pack.</summary>
    public readonly struct EmergencyPackRequested : IGameEvent { }

    /// <summary>Whether the free pack can be claimed right now.</summary>
    public readonly struct EmergencyPackOffered : IGameEvent
    {
        public readonly bool IsAvailable;

        public EmergencyPackOffered(bool isAvailable) => IsAvailable = isAvailable;
    }

    /// <summary>An order went through. Each item arrives in its own box.</summary>
    public readonly struct OrderPlaced : IGameEvent
    {
        public readonly IReadOnlyList<SupplyAmount> Items;

        public OrderPlaced(IReadOnlyList<SupplyAmount> items) => Items = items;
    }

    /// <summary>The balance changed, or the game just started.</summary>
    public readonly struct WalletChanged : IGameEvent
    {
        public readonly int Money;
        public readonly int ResearchPoints;

        public WalletChanged(int money, int researchPoints) => (Money, ResearchPoints) = (money, researchPoints);
    }
}
