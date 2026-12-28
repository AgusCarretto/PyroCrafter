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
        /// Raise it when a field changes its name or meaning, and convert older files right after reading them.
        /// A new field needs neither: older files just leave it at its default.
        /// </summary>
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public Wallet wallet;
        public ProductRegistry products;
        public SupplyStock stock;
        public GameClock clock;
        public List<SavedBox> boxes = new();
        public List<SavedFirework> fireworks = new();
        public SavedStation station = new();

        /// <summary>False for files that parsed but make no sense, or come from a newer version of the game.</summary>
        public bool IsUsable => version is > 0 and <= CurrentVersion && wallet is { Money: >= 0 } && products != null
                                && stock != null && clock is { IsValid: true };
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

    /// <summary>What was on the assembly station. There is no fuse: adding it finishes the firework.</summary>
    [Serializable]
    public sealed class SavedStation
    {
        public AssemblyStep step;
        public string shellId;
        public List<SavedDose> doses = new();
    }

    [Serializable]
    public struct SavedDose
    {
        public string chemicalId;
        public int count;
    }
}
