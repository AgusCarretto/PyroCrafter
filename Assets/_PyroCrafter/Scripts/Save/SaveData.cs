using System;
using System.Collections.Generic;
using PyroCrafter.Economy;
using PyroCrafter.Workshop;
using PyroCrafter.World;
using UnityEngine;

namespace PyroCrafter.Save
{
    /// <summary>Everything a saved game keeps. Field names are part of the file format.</summary>
    [Serializable]
    public sealed class SaveData
    {
        /// <summary>
        /// Raise it when a field changes its name or meaning, and convert older files in <see cref="SaveMigration"/>.
        /// A new field needs neither: older files just leave it at its default.
        /// </summary>
        public const int CurrentVersion = 7;

        public int version = CurrentVersion;
        public Wallet wallet;
        public ProductRegistry products;
        public SupplyStock stock;
        public GameClock clock;
        public ProgressionState progression = new();
        public List<string> unlockedSkills = new();
        public List<SavedBox> boxes = new();
        /// <summary>The loose ones. Those on the shelves and in the hand are kept apart, so each one is written once.</summary>
        public List<SavedFirework> fireworks = new();
        public List<SavedShelfItem> shelves = new();
        /// <summary>Recipes of the fireworks the player was holding, from the back to the front.</summary>
        public List<string> hand = new();
        /// <summary>Recipe of the rocket on the launch stand. Empty if there is none.</summary>
        public string launchStand = string.Empty;
        /// <summary>Only those with something on them.</summary>
        public List<SavedStation> stations = new();
        public SavedMaker maker = new();
        /// <summary>What the maker had finished and nobody had taken yet.</summary>
        public List<SavedTrayItem> tray = new();
        public SavedLogistics logistics = new();

        /// <summary>False for files that parsed but make no sense, or come from a newer version of the game.</summary>
        public bool IsUsable => version is > 0 and <= CurrentVersion && wallet is { Money: >= 0 } && products != null
                                && stock != null && clock is { IsValid: true }
                                && progression is { IsValid: true } && unlockedSkills != null;
    }

    /// <summary>A delivery box that still had something in it.</summary>
    [Serializable]
    public struct SavedBox
    {
        public string componentId;
        public int units;
        public Vector3 position;
        public float yaw;
    }

    /// <summary>A finished firework. Its validity and approval follow from the recipe, so they are not stored twice.</summary>
    [Serializable]
    public struct SavedFirework
    {
        public string signature;
        public Vector3 position;
        public Quaternion rotation;
    }

    /// <summary>A firework on show at the stand.</summary>
    [Serializable]
    public struct SavedShelfItem
    {
        public int shelf;
        public int spot;
        public string signature;
    }

    /// <summary>A firework on the tray of the maker.</summary>
    [Serializable]
    public struct SavedTrayItem
    {
        public int spot;
        public string signature;
    }

    /// <summary>What the maker was at. Their materials are only spent once a unit is finished, so there are none to keep.</summary>
    [Serializable]
    public sealed class SavedMaker
    {
        /// <summary>Recipe the player chose. Empty if they never did.</summary>
        public string recipe = string.Empty;
        public bool isPaused;
        /// <summary>From 0 to 1, of the unit being made.</summary>
        public float progress;
    }

    /// <summary>
    /// The one who carries things around. Where they were is not kept: they start from their corner, and what they
    /// had in their hands goes back to where it came from. It is only written here, never with the other boxes and fireworks.
    /// </summary>
    [Serializable]
    public sealed class SavedLogistics
    {
        public bool isPaused;
        /// <summary>Of the box they carried. Empty if there was none.</summary>
        public string componentId = string.Empty;
        public int units;
        /// <summary>Recipe of the firework they carried. Empty if there was none.</summary>
        public string firework = string.Empty;
    }

    /// <summary>
    /// What was on an assembly station. Each one works with a single casing, which is enough to tell them apart.
    /// The stick of a rocket is told by the step. There is no fuse: adding it finishes the firework.
    /// </summary>
    [Serializable]
    public sealed class SavedStation
    {
        public AssemblyStep step;
        public string shellId;
        /// <summary>In loading order. The last one was still being loaded, unless the tube was sealed.</summary>
        public List<SavedChamber> chambers = new();
    }

    [Serializable]
    public struct SavedChamber
    {
        public List<SavedDose> doses;
    }

    [Serializable]
    public struct SavedDose
    {
        public string chemicalId;
        public int count;
    }
}
