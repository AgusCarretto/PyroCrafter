using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.World;
using UnityEngine;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// A finished firework the player can carry and light in the test yard. Small ones can also be lit in the hand and thrown;
    /// those that fly have to be standing.
    /// </summary>
    public sealed class FireworkItem : CarryableProp, IIgnitable, IThrowable
    {
        private const float ThrowSpin = 6f;
        // Cosine of how much a rocket may lean and still count as standing.
        private const float MinUpright = 0.9f;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private GameTextSO texts;
        [SerializeField, Tooltip("Where the lighter touches and the sparks come out.")] private Transform fuseTip;
        [SerializeField, Tooltip("What tells apart one, two and three chambers, in that order. " +
            "In a capsule, each one has a band per chamber, from the first to go off to the last.")]
        private GameObject[] chamberLooks = { };

        [SerializeField, Tooltip("Seen only when it whistles. Optional.")] private GameObject whistleLook;

        // Cached because the interaction prompt reads it every frame.
        private string _displayName;
        private TestZone _testZone;

        public FireworkRecipe Recipe { get; private set; }
        public ProductStatus Status { get; private set; }
        public bool IsLit { get; private set; }
        public Transform FuseTip => fuseTip;
        public override string DisplayName => _displayName;
        // Whatever is burning has to stay at hand to be thrown, so nothing is put in front of it.
        public override bool IsStackable => !IsLit;
        public bool CanThrow => Recipe.Shell.IsThrowable;
        public bool CanIgnite => !IsLit && IsReadyToLight && _testZone.Contains(transform.position);

        private bool IsReadyToLight => IsHeld ? CanThrow : !Recipe.Shell.Flies || transform.up.y >= MinUpright;

        // Out of reach once lit: a burning fuse means stepping back, not picking it up.
        protected override int RestingLayer => IsLit ? GameLayers.Default : base.RestingLayer;

        private void OnEnable() => EventBus.Subscribe<RecipeApproved>(OnRecipeApproved);

        private void OnDisable() => EventBus.Unsubscribe<RecipeApproved>(OnRecipeApproved);

        /// <param name="status">Status of its recipe: new units of an approved one need no test of their own.</param>
        /// <param name="testZone">The only place where it can be lit.</param>
        public void Initialize(FireworkRecipe recipe, ProductStatus status, TestZone testZone)
        {
            Recipe = recipe;
            _testZone = testZone;
            for (var i = 0; i < chamberLooks.Length; i++) chamberLooks[i].SetActive(i == recipe.Chambers.Count - 1);
            if (recipe.Shell.TakesColor) ShowColors();
            if (whistleLook != null) whistleLook.SetActive(recipe.HasWhistle);
            SetStatus(status);
        }

        // Only pigments show. A band stays white with or without powder, so an empty chamber does not give itself away.
        private void ShowColors()
        {
            var bands = chamberLooks[Mathf.Min(Recipe.Chambers.Count, chamberLooks.Length) - 1].GetComponentsInChildren<MeshRenderer>();
            var tint = new MaterialPropertyBlock();
            for (var i = 0; i < bands.Length; i++)
            {
                var chamber = Recipe.Chambers[i];
                if (!chamber.HasPigment) continue;
                tint.SetColor(BaseColor, chamber.LightColor / chamber.LightColor.maxColorComponent);
                bands[i].SetPropertyBlock(tint);
            }
        }

        public void Ignite()
        {
            if (IsLit) return;
            if (!CanIgnite)
            {
                EventBus.Publish(new NoticeRaised(IsReadyToLight ? texts.OnlyInYardNotice : texts.NeedsStandNotice));
                return;
            }

            IsLit = true;
            if (!IsHeld) gameObject.layer = RestingLayer;
            // Nobody can knock it over while its fuse burns: it would take off sideways.
            if (Recipe.Shell.Flies) Body.isKinematic = true;
            _testZone.StartTest(this);
        }

        public void Throw(Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            Drop(position, rotation);
            Push(velocity, Random.insideUnitSphere * ThrowSpin);
        }

        /// <summary>Makes it jump and spin, whatever it was doing.</summary>
        public void Push(Vector3 velocity, Vector3 spin)
        {
            Body.AddForce(velocity, ForceMode.VelocityChange);
            Body.AddTorque(spin, ForceMode.VelocityChange);
        }

        /// <summary>Leaves whatever it was standing on. Its effect flies it from here.</summary>
        public void TakeOff() => Release();

        /// <summary>The next point of its flight.</summary>
        public void MoveTo(Vector3 position, Quaternion rotation) => transform.SetPositionAndRotation(position, rotation);

        /// <summary>Sold or used up.</summary>
        public void Consume()
        {
            // Destroying waits for the end of the frame; a save before that must not find what is already gone.
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        // Units built before the approval are the same recipe, so they are approved too.
        private void OnRecipeApproved(RecipeApproved approval)
        {
            if (approval.Recipe.RecipeSignature == Recipe.RecipeSignature) SetStatus(ProductStatus.ApprovedForSale);
        }

        private void SetStatus(ProductStatus status)
        {
            Status = status;
            _displayName = status == ProductStatus.ApprovedForSale ? texts.FormatApproved(Recipe) : texts.FormatUntested(Recipe);
        }
    }
}
