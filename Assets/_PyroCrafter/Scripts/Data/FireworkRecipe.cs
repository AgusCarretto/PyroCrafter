using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PyroCrafter.Data
{
    public enum MixValidity { Valid, Empty, Overloaded }

    /// <summary>How many measures of one powder go into a chamber.</summary>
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

    /// <summary>One explosion of a firework: the powder between two separators.</summary>
    public sealed class Chamber
    {
        /// <summary>One entry per powder, in the order they were first loaded.</summary>
        public IReadOnlyList<ChemicalDose> Doses { get; }
        public int TotalDoses { get; }
        public MixValidity Validity { get; }

        /// <summary>The same for any loading order.</summary>
        internal string Signature { get; }

        internal Chamber(IEnumerable<ChemicalDose> doses, int maxDoses)
        {
            var merged = new List<ChemicalDose>();
            foreach (var dose in doses) ChemicalDose.AddTo(merged, dose.Chemical, dose.Count);

            Doses = merged.AsReadOnly();
            TotalDoses = merged.Sum(dose => dose.Count);
            Validity = TotalDoses == 0 ? MixValidity.Empty :
                TotalDoses > maxDoses ? MixValidity.Overloaded : MixValidity.Valid;

            // Ordinal: a culture-aware sort could change the key between machines.
            Signature = string.Join("+", merged.OrderBy(dose => dose.Chemical.Id, StringComparer.Ordinal)
                .Select(dose => $"{dose.Chemical.Id}:{dose.Count}"));
        }
    }

    /// <summary>
    /// Everything that identifies a product. Immutable, so a finished firework cannot change
    /// when the station starts the next one.
    /// </summary>
    public sealed class FireworkRecipe
    {
        public ShellSO Shell { get; }

        /// <summary>In the order they go off. There is always at least one.</summary>
        public IReadOnlyList<Chamber> Chambers { get; }
        public FuseSO Fuse { get; }
        public int TotalDoses { get; }

        /// <summary>What a customer pays for one unit: the casing plus every separator and every measure of powder.</summary>
        public int SalePrice { get; }

        /// <summary>
        /// Stable key for approval and saves: casing|chamber/chamber|fuse. The loading order inside a chamber
        /// does not matter, but the order of the chambers does.
        /// </summary>
        public string RecipeSignature { get; }

        /// <summary>The first chamber that is not valid, where the chain breaks. -1 if all of them are.</summary>
        public int FailedChamber { get; } = -1;

        /// <summary>Valid only if every chamber is. Otherwise, what is wrong with the first one that fails.</summary>
        public MixValidity Validity => FailedChamber < 0 ? MixValidity.Valid : Chambers[FailedChamber].Validity;

        /// <summary>A firework with a single chamber.</summary>
        public FireworkRecipe(ShellSO shell, IEnumerable<ChemicalDose> doses, FuseSO fuse) : this(shell, new[] { doses }, fuse) { }

        public FireworkRecipe(ShellSO shell, IEnumerable<IEnumerable<ChemicalDose>> chambers, FuseSO fuse)
        {
            var built = chambers.Select(doses => new Chamber(doses, shell.MaxDoses)).ToList();
            Shell = shell;
            Chambers = built.AsReadOnly();
            Fuse = fuse;
            TotalDoses = built.Sum(chamber => chamber.TotalDoses);
            FailedChamber = built.FindIndex(chamber => chamber.Validity != MixValidity.Valid);

            var separatorValue = shell.Separator != null ? shell.Separator.Value : 0;
            SalePrice = shell.Value + separatorValue * (built.Count - 1)
                                    + built.Sum(chamber => chamber.Doses.Sum(dose => dose.Chemical.Value * dose.Count));
            RecipeSignature = $"{shell.Id}|{string.Join("/", built.Select(chamber => chamber.Signature))}|{fuse.Id}";
        }
    }
}
