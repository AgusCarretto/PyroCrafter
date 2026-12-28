using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PyroCrafter.Data
{
    public enum MixValidity { Valid, Empty, Overloaded }

    /// <summary>How many measures of one powder go into a firework.</summary>
    [Serializable]
    public struct ChemicalDose
    {
        [SerializeField] private ChemicalSO chemical;
        [SerializeField, Min(1)] private int count;

        public ChemicalSO Chemical => chemical;
        public int Count => count;

        public ChemicalDose(ChemicalSO chemical, int count) => (this.chemical, this.count) = (chemical, count);

        /// <summary>Adds to the powder's existing entry, or appends one, so each powder appears once.</summary>
        public static void AddTo(List<ChemicalDose> doses, ChemicalSO chemical, int count = 1)
        {
            var index = doses.FindIndex(dose => dose.chemical == chemical);
            if (index < 0) doses.Add(new ChemicalDose(chemical, count));
            else doses[index] = new ChemicalDose(chemical, doses[index].count + count);
        }
    }

    /// <summary>
    /// Everything that identifies a product. Immutable, so a finished firework cannot change
    /// when the station starts the next one.
    /// </summary>
    public sealed class FireworkRecipe
    {
        public ShellSO Shell { get; }

        /// <summary>One entry per powder, in the order they were first loaded.</summary>
        public IReadOnlyList<ChemicalDose> Doses { get; }
        public FuseSO Fuse { get; }
        public int TotalDoses { get; }

        /// <summary>Research points for approving it. Each powder counts once, however many measures it has.</summary>
        public int DiscoveryPoints { get; }

        /// <summary>What a customer pays for one unit: the casing plus every measure of powder.</summary>
        public int SalePrice { get; }

        /// <summary>
        /// Stable key for approval, discoveries and saves. Two mixes with the same measures share it,
        /// whatever the loading order.
        /// </summary>
        public string RecipeSignature { get; }

        public MixValidity Validity =>
            TotalDoses == 0 ? MixValidity.Empty :
            TotalDoses > Shell.MaxDoses ? MixValidity.Overloaded : MixValidity.Valid;

        public FireworkRecipe(ShellSO shell, IEnumerable<ChemicalDose> doses, FuseSO fuse)
        {
            var merged = new List<ChemicalDose>();
            foreach (var dose in doses) ChemicalDose.AddTo(merged, dose.Chemical, dose.Count);

            Shell = shell;
            Doses = merged.AsReadOnly();
            Fuse = fuse;
            TotalDoses = merged.Sum(dose => dose.Count);
            DiscoveryPoints = merged.Sum(dose => dose.Chemical.DiscoveryPoints);

            SalePrice = shell.Value + merged.Sum(dose => dose.Chemical.Value * dose.Count);

            // Ordinal: a culture-aware sort could change the key between machines.
            var mix = merged.OrderBy(dose => dose.Chemical.Id, StringComparer.Ordinal)
                .Select(dose => $"{dose.Chemical.Id}:{dose.Count}");
            RecipeSignature = $"{shell.Id}|{string.Join("+", mix)}|{fuse.Id}";
        }
    }
}
