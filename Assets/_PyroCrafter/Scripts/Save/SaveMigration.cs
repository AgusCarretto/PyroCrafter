using System;
using System.Collections.Generic;
using PyroCrafter.Economy;
using UnityEngine;

namespace PyroCrafter.Save
{
    /// <summary>Turns saves from older versions into the current format. Whatever kept its name and meaning is already read.</summary>
    internal static class SaveMigration
    {
        // An approved recipe used to give 5 points; today the simplest one gives 50 XP the first time.
        private const int XpPerResearchPoint = 10;

        /// <summary>Only what changed in version 2: money in whole units, research points, and a single chamber.</summary>
        [Serializable]
        private sealed class VersionOne
        {
            public OldWallet wallet = new();
            public OldStation station = new();
        }

        [Serializable]
        private sealed class OldWallet
        {
            public int money;
            public int researchPoints;
        }

        [Serializable]
        private sealed class OldStation
        {
            public List<SavedDose> doses = new();
        }

        /// <param name="data">What was read as if it were current. Null if it was not a save.</param>
        /// <param name="json">The same file, to look for what the current format no longer has.</param>
        public static void Apply(SaveData data, string json)
        {
            if (data is not { version: 1 }) return;

            var old = JsonUtility.FromJson<VersionOne>(json);
            data.wallet = new Wallet(old.wallet.money);
            // Finished fireworks need nothing: a recipe with one chamber is still written the same.
            data.station.chambers = new List<SavedChamber> { new() { doses = old.station.doses } };
            var points = Math.Max(0, old.wallet.researchPoints);
            // The levels it is worth are worked out when the game starts.
            data.progression = new ProgressionState { xp = points * XpPerResearchPoint };
            data.version = SaveData.CurrentVersion;
            Debug.Log($"Save converted from version 1: {points} IP became {data.progression.xp} XP.");
        }
    }
}
