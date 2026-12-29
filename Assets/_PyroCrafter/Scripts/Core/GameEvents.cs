using System.Collections.Generic;
using PyroCrafter.Data;
using UnityEngine;

// Unity would rather have a build profile symbol, but this one is what every development build already has.
#pragma warning disable UAC0009

namespace PyroCrafter.Core
{
    /// <summary>What the player can do right now changed. An empty text means nothing to do.</summary>
    public readonly struct InteractionPromptChanged : IGameEvent
    {
        /// <summary>Between one action and the next, when there are several.</summary>
        public const string Separator = "    ";

        public readonly string Text;

        public InteractionPromptChanged(string text) => Text = text;
    }

    /// <summary>A hold interaction advanced, from 0 to 1. Zero also means it ended or was cancelled.</summary>
    public readonly struct HoldProgressChanged : IGameEvent
    {
        public readonly float Progress;

        public HoldProgressChanged(float progress) => Progress = progress;
    }

    /// <summary>The fireworks in the player's hand changed, or how many fit in it. Zero when it is empty or holds something else.</summary>
    public readonly struct HandChanged : IGameEvent
    {
        public readonly int Count, Capacity;

        public HandChanged(int count, int capacity) => (Count, Capacity) = (count, capacity);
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
        /// <summary>It answers something that could not be done, which is also heard.</summary>
        public readonly bool IsRefusal;

        public NoticeRaised(string text, bool isRefusal = false) => (Text, IsRefusal) = (text, isRefusal);
    }

    /// <summary>The player moved one of the volume sliders.</summary>
    public readonly struct VolumeChanged : IGameEvent
    {
        public readonly VolumeChannel Channel;

        public VolumeChanged(VolumeChannel channel) => Channel = channel;
    }

    /// <summary>The player asked to open or close the recipe book.</summary>
    public readonly struct RecipeBookToggled : IGameEvent { }

    public enum BurstPlace { TestYard, InHand, Elsewhere }

    /// <summary>
    /// A firework finished going off, well or badly: its recipe says which. Only in the test yard does it count,
    /// and it had to be there for every one of its explosions.
    /// </summary>
    public readonly struct FireworkTested : IGameEvent
    {
        public readonly FireworkRecipe Recipe;
        public readonly Vector3 Position;
        public readonly BurstPlace Place;

        public FireworkTested(FireworkRecipe recipe, Vector3 position, BurstPlace place = BurstPlace.TestYard) =>
            (Recipe, Position, Place) = (recipe, position, place);
    }

    /// <summary>A good test in the yard paid off. The first one of each recipe is a milestone.</summary>
    public readonly struct FireworkRewarded : IGameEvent
    {
        public readonly int Xp;
        public readonly decimal Money;
        public readonly bool IsFirstApproval;

        public FireworkRewarded(int xp, decimal money, bool isFirstApproval) =>
            (Xp, Money, IsFirstApproval) = (xp, money, isFirstApproval);
    }

    /// <summary>XP was earned or skill points spent, or the game just started.</summary>
    public readonly struct ProgressChanged : IGameEvent
    {
        public readonly int Level, Xp, XpForNextLevel, SkillPoints;

        public ProgressChanged(int level, int xp, int xpForNextLevel, int skillPoints) =>
            (Level, Xp, XpForNextLevel, SkillPoints) = (level, xp, xpForNextLevel, skillPoints);
    }

    /// <summary>The player went up one level. Going up several publishes one of these for each.</summary>
    public readonly struct LevelReached : IGameEvent
    {
        public readonly int Level;

        /// <summary>The ones won with this level, not the total.</summary>
        public readonly int SkillPoints;

        public LevelReached(int level, int skillPoints) => (Level, SkillPoints) = (level, skillPoints);
    }

    /// <summary>What can be done with one skill. Published for all of them when any may have changed.</summary>
    public readonly struct SkillStatusChanged : IGameEvent
    {
        public readonly SkillNodeSO Node;
        public readonly SkillStatus Status;

        public SkillStatusChanged(SkillNodeSO node, SkillStatus status) => (Node, Status) = (node, status);
    }

    /// <summary>The player asked to unlock a skill. The rules decide whether it happens.</summary>
    public readonly struct SkillRequested : IGameEvent
    {
        public readonly SkillNodeSO Node;

        public SkillRequested(SkillNodeSO node) => Node = node;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>Somebody trying things out wants skill points or money. Release builds do not even have it.</summary>
    public readonly struct DevGrantRequested : IGameEvent
    {
        public readonly int SkillPoints;
        public readonly decimal Money;

        public DevGrantRequested(int skillPoints, decimal money) => (SkillPoints, Money) = (skillPoints, money);
    }
#endif

    /// <summary>The skill tree was opened, or should close.</summary>
    public readonly struct SkillTreeToggled : IGameEvent
    {
        public readonly bool IsOpen;

        public SkillTreeToggled(bool isOpen) => IsOpen = isOpen;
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
        public readonly decimal Money;

        public WalletChanged(decimal money) => Money = money;
    }
}
