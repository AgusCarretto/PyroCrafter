using System.Linq;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.World;
using UnityEngine;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// A finished firework the player can carry and light in the test yard. Small ones can also be lit in the hand and thrown;
    /// those that fly or pour have to be standing.
    /// </summary>
    public sealed class FireworkItem : CarryableProp, IIgnitable, IThrowable
    {
        private const float ThrowSpin = 6f;
        // Cosine of how much something may lean and still count as standing.
        private const float MinUpright = 0.9f;
        // What is left of a cord that burnt down, so the last ember still has something to sit on.
        private const float CordStub = 0.1f;
        // What fits in the hand as it is. From there up, it moves aside.
        private const float HandWidth = 0.08f, HandHeight = 0.14f;
        private const float EmberPulse = 0.3f, EmberRate = 23f;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private GameTextSO texts;
        [SerializeField, Tooltip("Where the lighter touches and the sparks come out.")] private Transform fuseTip;
        [SerializeField, Tooltip("Burns down from its end. Its origin is where it goes in.")] private Transform cord;
        [SerializeField, Tooltip("At the tip, seen only while the fuse burns.")] private Transform ember;
        [SerializeField, Tooltip("Lights up before each explosion. Optional.")] private Renderer lens;
        [SerializeField, Tooltip("What tells apart one, two and three chambers, in that order. " +
            "Where colours show, each one starts with a band per chamber, from the first to go off to the last.")]
        private GameObject[] chamberLooks = { };

        [SerializeField, Tooltip("For those that grow with what they have inside. The others have looks.")] private FireworkShape shape;

        // Cached because the interaction prompt reads it every frame.
        private string _displayName;
        private TestZone _testZone;
        private Vector3 _wholeCord;
        private Vector3 _emberSize;
        private MaterialPropertyBlock _lensLight;

        public FireworkRecipe Recipe { get; private set; }
        public ProductStatus Status { get; private set; }
        public bool IsLit { get; private set; }
        public Transform FuseTip => fuseTip;
        /// <summary>Where a jet comes out.</summary>
        public Vector3 Mouth => shape != null ? shape.Mouth.position : fuseTip.position;
        public float MouthRadius => shape != null ? shape.MouthRadius : 0f;
        /// <summary>How far from its middle its stick is, for whatever holds it by it.</summary>
        public float StickOffset => shape is RocketShape rocket ? rocket.StickOffset : 0f;
        /// <summary>From side to side, in metres.</summary>
        public float Width => GetComponent<BoxCollider>().size.x;
        public override string DisplayName => _displayName;
        // Whatever is burning has to stay at hand to be thrown, so nothing is put in front of it.
        public override bool IsStackable => !IsLit;
        public bool CanThrow => Recipe.Shell.IsThrowable;
        public string RefusalToThrow => texts.NeedsStandNoticeOf(Recipe.Shell);
        public bool CanIgnite => !IsLit && IsReadyToLight && _testZone.Contains(transform.position);

        private bool IsReadyToLight => IsHeld ? CanThrow : !Recipe.Shell.NeedsToStand || transform.up.y >= MinUpright;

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
            if (shape != null) Fit();
            else if (recipe.Shell.TakesColor) ShowColors();
            SetStatus(status);
        }

        // Its middle is always in the middle of what it takes up, and the cord goes wherever its end is now.
        private void Fit()
        {
            shape.Show(Recipe.Chambers.Select(chamber => chamber.Doses).ToArray());
            GetComponent<BoxCollider>().size = new Vector3(shape.Width, shape.Height, shape.Width);
            var foot = Vector3.down * (shape.Height / 2f);
            shape.transform.localPosition = foot;
            var length = fuseTip.localPosition - cord.localPosition;
            cord.localPosition = foot + shape.FuseBase;
            fuseTip.localPosition = cord.localPosition + length;
        }

        // The big ones are held lower or further to the side, so that they never cover what is in front.
        protected override void OnGrabbed()
        {
            if (shape == null) return;
            var aside = Mathf.Max(0f, shape.Width - HandWidth) / 2f;
            transform.localPosition = new Vector3(aside, Mathf.Min(0f, HandHeight - shape.Height / 2f), aside);
        }

        // Only pigments show. A band stays white with or without powder, so an empty chamber does not give itself away.
        private void ShowColors()
        {
            var bands = chamberLooks[Mathf.Min(Recipe.Chambers.Count, chamberLooks.Length) - 1].GetComponentsInChildren<MeshRenderer>();
            var tint = new MaterialPropertyBlock();
            for (var i = 0; i < Recipe.Chambers.Count; i++)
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
                EventBus.Publish(new NoticeRaised(IsReadyToLight ? texts.OnlyInYardNotice : RefusalToThrow, true));
                return;
            }

            IsLit = true;
            _wholeCord = fuseTip.localPosition - cord.localPosition;
            _emberSize = ember.localScale;
            ember.gameObject.SetActive(true);
            if (!IsHeld) gameObject.layer = RestingLayer;
            // Nobody can knock it over while its fuse burns: it would take off sideways.
            if (Recipe.Shell.NeedsToStand) Body.isKinematic = true;
            _testZone.StartTest(this);
        }

        /// <param name="speed">In m/s. Slower than this counts as still.</param>
        public bool IsResting(float speed) => Body.isKinematic || Body.linearVelocity.sqrMagnitude < speed * speed;

        /// <summary>The cord gets shorter, with a live ember at its end.</summary>
        /// <param name="share">How much of it is gone, from 0 to 1.</param>
        public void BurnFuse(float share)
        {
            var left = Mathf.Lerp(1f, CordStub, share);
            cord.localScale = new Vector3(1f, left, 1f);
            fuseTip.localPosition = cord.localPosition + _wholeCord * left;
            ember.localScale = _emberSize * (1f + EmberPulse * Mathf.Sin(Time.time * EmberRate));
        }

        /// <summary>The fire is inside now.</summary>
        public void EndFuse() => ember.gameObject.SetActive(false);

        /// <summary>For those that have a lens. Black puts it out.</summary>
        public void LightLens(Color light)
        {
            if (lens == null) return;
            _lensLight ??= new MaterialPropertyBlock();
            _lensLight.SetColor(EmissionColor, light);
            lens.SetPropertyBlock(_lensLight);
        }

        public void Throw(Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            Drop(position, rotation);
            // As thin as it is, at this speed it would go into the ground before anything noticed.
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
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
