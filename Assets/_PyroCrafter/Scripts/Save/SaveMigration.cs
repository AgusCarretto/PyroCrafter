using System;
using System.Collections.Generic;
using PyroCrafter.Economy;
using PyroCrafter.Workshop;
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

        /// <summary>Until version 3 there was a single station.</summary>
        [Serializable]
        private sealed class OneStation
        {
            public SavedStation station = new();
        }

        /// <param name="data">What was read as if it were current. Null if it was not a save.</param>
        /// <param name="json">The same file, to look for what the current format no longer has.</param>
        public static void Apply(SaveData data, string json)
        {
            if (data == null) return;
            var desk = data.version < 4 ? JsonUtility.FromJson<OneStation>(json).station : null;
            // One step at a time, so each version only has to know about the next one.
            if (data.version == 1) FromOneToTwo(data, desk, json);
            // Version 3 added the shelves and the hand. Before, what was held was written as a loose firework, which still works.
            if (data.version == 2) data.version = 3;
            if (data.version == 3) FromThreeToFour(data, desk);
            // Version 5 added the step of the stick and the launch stand. Nothing older has either, and the third bench starts untouched.
            if (data.version == 4) data.version = 5;
            // Version 6 added the maker, their tray and the one who carries things. Nobody had been hired yet.
            if (data.version == 5) data.version = 6;
            // Version 7 added the fourth bench and its cones. It was under its cover: nothing on it, and its supplies count as never touched.
            if (data.version == 6) data.version = 7;
        }

        // The second bench and its materials need nothing: until it is unlocked, they count as never touched.
        private static void FromThreeToFour(SaveData data, SavedStation desk)
        {
            data.stations.Clear();
            if (desk.step != AssemblyStep.Empty) data.stations.Add(desk);
            data.version = 4;
        }

        private static void FromOneToTwo(SaveData data, SavedStation desk, string json)
        {
            var old = JsonUtility.FromJson<VersionOne>(json);
            data.wallet = new Wallet(old.wallet.money);
            // Finished fireworks need nothing: a recipe with one chamber is still written the same.
            desk.chambers = new List<SavedChamber> { new() { doses = old.station.doses } };
            var points = Math.Max(0, old.wallet.researchPoints);
            // The levels it is worth are worked out when the game starts.
            data.progression = new ProgressionState { xp = points * XpPerResearchPoint };
            data.version = 2;
            Debug.Log($"Save converted from version 1: {points} IP became {data.progression.xp} XP.");
        }
    }
}
