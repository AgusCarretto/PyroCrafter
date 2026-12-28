using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.World;
using UnityEngine;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>A finished firework the player can carry, throw, and light in the test yard.</summary>
    public sealed class FireworkItem : CarryableProp, IIgnitable, IThrowable
    {
        private const float ThrowSpin = 6f;

        [SerializeField] private GameTextSO texts;
        [SerializeField, Tooltip("Where the lighter touches and the sparks come out.")] private Transform fuseTip;
        [SerializeField, Tooltip("What tells apart one, two and three chambers, in that order.")] private GameObject[] chamberLooks = { };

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
        public bool CanIgnite => !IsLit && (!IsHeld || CanThrow) && _testZone.Contains(transform.position);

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
            SetStatus(status);
        }

        public void Ignite()
        {
            if (IsLit) return;
            if (!CanIgnite)
            {
                EventBus.Publish(new NoticeRaised(texts.OnlyInYardNotice));
                return;
            }

            IsLit = true;
            if (!IsHeld) gameObject.layer = RestingLayer;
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
            var productName = texts.FormatProduct(Recipe);
            _displayName = status == ProductStatus.ApprovedForSale
                ? texts.FormatApproved(productName)
                : texts.FormatUntested(productName);
        }
    }
}
