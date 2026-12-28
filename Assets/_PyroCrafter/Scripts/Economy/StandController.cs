using System;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Pyrotechnics;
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
        [SerializeField, Tooltip("What customers choose from on their own. Optional.")] private StandShelves shelves;

        private IStandOperator _operator;
        private float _waited;
        private FireworkItem _reserved;
        private bool _isExpecting;

        /// <summary>The customer was served, gave up or was sent away, and should walk off.</summary>
        public event Action VisitEnded;

        public bool HasCustomer { get; private set; }

        /// <summary>
        /// What the customer chose from the shelves, or null. It stays there until it is paid for, so giving up only means
        /// forgetting it. The player may still take it back, and then the customer chooses again.
        /// </summary>
        public FireworkItem Reserved => _reserved != null && shelves.Holds(_reserved) ? _reserved : null;

        /// <summary>Who serves. Null hands the stand back to the player.</summary>
        public IStandOperator Operator
        {
            get => _operator ??= new ManualStandOperator(texts);
            set => _operator = value;
        }

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float deltaTime)
        {
            if (_isExpecting || HasCustomer) Reserve();
            if (!HasCustomer) return;

            _waited += deltaTime;
            if (_waited >= config.PatienceSeconds) EndVisit();
            else Operator.Attend(this, deltaTime);
        }

        /// <summary>Someone is on their way, and has already chosen.</summary>
        public void ExpectCustomer()
        {
            _isExpecting = true;
            Reserve();
        }

        /// <summary>Whoever was on their way is not coming.</summary>
        public void CancelVisit()
        {
            if (HasCustomer) EndVisit();
            else Release();
        }

        public void WelcomeCustomer()
        {
            if (HasCustomer) return;
            Reserve();
            _waited = 0f;
            HasCustomer = true;
            EventBus.Publish(new CustomerWaitingChanged(true));
        }

        public void EndVisit()
        {
            if (!HasCustomer) return;
            HasCustomer = false;
            Release();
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

        /// <summary>Sells what the customer chose from the shelves, under the same rules.</summary>
        public bool TrySellReserved()
        {
            // Kept apart because the sale ends the visit, and with it the reservation.
            var item = Reserved;
            if (item == null || !TrySell(item.Recipe)) return false;
            item.Consume();
            return true;
        }

        // Also while they wait: the shelves may be filled, or emptied, in the meantime.
        private void Reserve()
        {
            if (shelves == null || Reserved != null) return;
            _reserved = shelves.FindForSale();
            shelves.Mark(_reserved);
        }

        private void Release()
        {
            _isExpecting = false;
            _reserved = null;
            if (shelves != null) shelves.Mark(null);
        }

        public Interaction GetInteraction(ICarryable heldItem) => Operator.GetInteraction(this, heldItem);

        public bool Interact(ICarryable heldItem) => Operator.Interact(this, heldItem);
    }
}
