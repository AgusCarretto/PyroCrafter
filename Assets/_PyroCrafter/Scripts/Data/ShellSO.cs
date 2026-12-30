using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>
    /// How a casing is put together, which also decides its product line: what goes in it, the skills that split it
    /// into chambers and the words of its station.
    /// </summary>
    public enum ShellKind
    {
        /// <summary>Cardboard to be rolled. Only powder goes in.</summary>
        Tube,
        /// <summary>Two halves of plastic. It takes pigments, and its tip lights up before each explosion.</summary>
        Capsule,
        /// <summary>A tube that flies on a stick and goes off up in the sky. It takes pigments and the whistle mix.</summary>
        Rocket,
        /// <summary>A paper cone that pours sparks from the ground instead of exploding. It takes pigments.</summary>
        Fountain
    }

    /// <summary>A casing: decides which product comes out, from a tiny cracker to a 100-shot cake.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Shell", fileName = "Shell")]
    public sealed class ShellSO : CraftComponentSO
    {
        private const int OverloadMargin = 2;

        [SerializeField, Tooltip("Name of the finished firework, as shown to the player.")] private string productName;
        [SerializeField, Tooltip("Its product name is feminine in Spanish, so that whatever describes it agrees.")] private bool isFeminine;
        [SerializeField] private ShellKind kind;
        [SerializeField, Min(0)] private int value;
        [SerializeField, Min(0f), Tooltip("Times the XP of a simple tube with the same chambers.")] private float xpMultiplier = 1f;
        [SerializeField, Min(1), Tooltip("Measures each chamber takes safely.")] private int maxDoses = 3;
        [SerializeField, Tooltip("What divides it into chambers.")] private SeparatorSO separator;
        [SerializeField, Min(0), Tooltip("What each chamber after the first one adds to the price, besides the separator.")] private int stageValue;
        [SerializeField, Tooltip("What keeps it straight in the air. Empty for whatever does not fly.")] private GuideStickSO stick;
        [SerializeField, Tooltip("Small enough to be lit in the hand and thrown.")] private bool isThrowable = true;
        [SerializeField, Tooltip("Prefab with a FireworkItem on its root.")] private GameObject fireworkPrefab;

        public string ProductName => productName;
        public bool IsFeminine => isFeminine;
        public ShellKind Kind => kind;

        /// <summary>Whether pigments fit in it.</summary>
        public bool TakesColor => kind != ShellKind.Tube;

        /// <summary>Whether its tip lights up before each explosion, with the colour that is coming.</summary>
        public bool LightsTip => kind == ShellKind.Capsule;

        /// <summary>Whether it goes up before it explodes. It has to be lit standing, and never from the hand.</summary>
        public bool Flies => kind == ShellKind.Rocket;

        /// <summary>Whether it stays where it is and lets out a jet, instead of exploding.</summary>
        public bool Pours => kind == ShellKind.Fountain;

        /// <summary>Whether it can only be lit standing.</summary>
        public bool NeedsToStand => Flies || Pours;
        public int Value => value;
        public float XpMultiplier => xpMultiplier;
        public int MaxDoses => maxDoses;

        public SeparatorSO Separator => separator;
        public int StageValue => stageValue;
        public GuideStickSO Stick => stick;
        public bool IsThrowable => isThrowable;

        /// <summary>Measures that physically fit in a chamber. The margin lets the player overload it on purpose.</summary>
        public int MaxPhysicalDoses => maxDoses + OverloadMargin;
        public GameObject FireworkPrefab => fireworkPrefab;

        /// <summary>Whether a material can be part of what is made with this casing. Asked every frame.</summary>
        public bool Takes(CraftComponentSO material) => material switch
        {
            ChemicalSO { IsPigment: true } => TakesColor,
            ChemicalSO { IsWhistle: true } => Flies,
            GuideStickSO => material == stick,
            _ => true
        };
    }
}
