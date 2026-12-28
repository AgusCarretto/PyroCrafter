using System;
using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>
    /// The rules of the stand: one customer at a time, limited patience, and only approved recipes are sold.
    /// Serving is up to its <see cref="IStandOperator"/>, which cannot get around those rules.
    /// </summary>
    public sealed class StandController : MonoBehaviour, IInteractable
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField] private GameSession session;
        [SerializeField] private StandConfigSO config;

        private IStandOperator _operator;
        private float _waited;

        /// <summary>The customer was served, gave up or was sent away, and should walk off.</summary>
        public event Action VisitEnded;

        public bool HasCustomer { get; private set; }

        /// <summary>Who serves. Null hands the stand back to the player.</summary>
        public IStandOperator Operator
        {
            get => _operator ??= new ManualStandOperator(texts);
            set => _operator = value;
        }

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float deltaTime)
        {
            if (!HasCustomer) return;

            _waited += deltaTime;
            if (_waited >= config.PatienceSeconds) EndVisit();
            else Operator.Attend(this, deltaTime);
        }

        public void WelcomeCustomer()
        {
            if (HasCustomer) return;
            _waited = 0f;
            HasCustomer = true;
            EventBus.Publish(new CustomerWaitingChanged(true));
        }

        public void EndVisit()
        {
            if (!HasCustomer) return;
            HasCustomer = false;
            EventBus.Publish(new CustomerWaitingChanged(false));
            VisitEnded?.Invoke();
        }

        /// <summary>Sells one unit to the waiting customer. The caller gives up the item only if this succeeds.</summary>
        public bool TrySell(FireworkRecipe recipe)
        {
            // Asked to the registry, never to the item: it is the only authority on what may be sold.
            if (!HasCustomer || session.Products.StatusOf(recipe) != ProductStatus.ApprovedForSale) return false;

            session.Wallet.AddMoney(recipe.SalePrice);
            session.Progression.RewardSale(recipe);
            EventBus.Publish(new SaleCompleted(recipe, recipe.SalePrice));
            EndVisit();
            return true;
        }

        public Interaction GetInteraction(ICarryable heldItem) => Operator.GetInteraction(this, heldItem);

        public bool Interact(ICarryable heldItem) => Operator.Interact(this, heldItem);
    }
}
