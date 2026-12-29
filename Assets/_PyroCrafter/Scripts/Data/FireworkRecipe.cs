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

        /// <summary>
        /// The colour of a mix: its pigments by proportion, or the powder if there are none. As strong as what
        /// it is made of, because plain averaging would make every mix duller than its parts.
        /// </summary>
        public static Color MixColor(IReadOnlyList<ChemicalDose> doses, out bool hasPigment)
        {
            hasPigment = false;
            for (var i = 0; i < doses.Count; i++) hasPigment |= doses[i].chemical.IsPigment;

            var sum = Color.clear;
            var strength = 0f;
            var count = 0;
            for (var i = 0; i < doses.Count; i++)
            {
                var dose = doses[i];
                if (hasPigment ? !dose.chemical.IsPigment : !dose.chemical.Explodes) continue;
                sum += dose.chemical.SparkColor * dose.count;
                strength += dose.chemical.SparkColor.maxColorComponent * dose.count;
                count += dose.count;
            }

            if (count == 0 || sum.maxColorComponent <= 0f) return Color.black;
            var color = sum * (strength / count / sum.maxColorComponent);
            color.a = 1f;
            return color;
        }
    }

    /// <summary>One explosion of a firework: what is between two separators.</summary>
    public sealed class Chamber
    {
        /// <summary>One entry per powder or pigment, in the order they were first loaded.</summary>
        public IReadOnlyList<ChemicalDose> Doses { get; }
        public int TotalDoses { get; }
        public MixValidity Validity { get; }

        /// <summary>Of its sparks. Above 1, so that they glow. Black if there is nothing in it.</summary>
        public Color LightColor { get; }
        public bool HasPigment { get; }
        public bool HasWhistle { get; }

        /// <summary>The same for any loading order.</summary>
        internal string Signature { get; }

        internal Chamber(IEnumerable<ChemicalDose> doses, int maxDoses)
        {
            var merged = new List<ChemicalDose>();
            foreach (var dose in doses) ChemicalDose.AddTo(merged, dose.Chemical, dose.Count);

            Doses = merged.AsReadOnly();
            TotalDoses = merged.Sum(dose => dose.Count);
            LightColor = ChemicalDose.MixColor(merged, out var hasPigment);
            HasPigment = hasPigment;
            HasWhistle = merged.Any(dose => dose.Chemical.IsWhistle);
            // Neither pigments nor the whistle explode by themselves, however much there is.
            Validity = !merged.Any(dose => dose.Chemical.Explodes) ? MixValidity.Empty :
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

        /// <summary>Whether it whistles on its way up.</summary>
        public bool HasWhistle { get; }

        /// <summary>What a customer pays for one unit: the casing with its stick, every separator and every measure.</summary>
        public int SalePrice { get; }

        /// <summary>Everything one unit takes from the supplies. Each material appears once.</summary>
        public IReadOnlyList<SupplyAmount> Materials { get; }

        /// <summary>
        /// Stable key for approval and saves: casing|chamber/chamber|fuse, and |stick for what flies.
        /// The loading order inside a chamber does not matter, but the order of the chambers does.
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

            HasWhistle = built.Any(chamber => chamber.HasWhistle);

            var stageValue = shell.StageValue + (shell.Separator != null ? shell.Separator.Value : 0);
            SalePrice = shell.Value + (shell.Stick != null ? shell.Stick.Value : 0) + stageValue * (built.Count - 1)
                                    + built.Sum(chamber => chamber.Doses.Sum(dose => dose.Chemical.Value * dose.Count));
            Materials = ListMaterials().ToArray();
            RecipeSignature = $"{shell.Id}|{string.Join("/", built.Select(chamber => chamber.Signature))}|{fuse.Id}";
            // Only where there is one, so what was approved before there were rockets is still written the same.
            if (shell.Stick != null) RecipeSignature += $"|{shell.Stick.Id}";
        }

        private IEnumerable<SupplyAmount> ListMaterials()
        {
            yield return new SupplyAmount(Shell, 1);
            foreach (var chemical in Chambers.SelectMany(chamber => chamber.Doses).GroupBy(dose => dose.Chemical))
                yield return new SupplyAmount(chemical.Key, chemical.Sum(dose => dose.Count));
            if (Chambers.Count > 1 && Shell.Separator != null) yield return new SupplyAmount(Shell.Separator, Chambers.Count - 1);
            if (Shell.Stick != null) yield return new SupplyAmount(Shell.Stick, 1);
            yield return new SupplyAmount(Fuse, 1);
        }
    }
}
