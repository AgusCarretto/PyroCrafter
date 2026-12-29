using System.Collections.Generic;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Workshop;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>The rules of the online shop: packs cost money, and nobody is ever left without a way to keep going.</summary>
    public sealed class SupplyShop : MonoBehaviour
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField] private GameSession session;
        [SerializeField] private ShopConfigSO config;
        [SerializeField] private DeliveryPoint delivery;

        /// <summary>
        /// True when some material ran out, no box of it is waiting, and its own pack is too expensive. Comparing
        /// against the cheapest pack instead would strand a player who can only afford what they do not need.
        /// Only what the free pack brings counts: without separators, plain fireworks can still be made.
        /// Whoever still has an approved firework can sell it first.
        /// </summary>
        public bool IsEmergencyPackAvailable
        {
            get
            {
                foreach (var pack in config.Packs)
                {
                    var component = pack.Contents.Component;
                    if (!IsEssential(component)) continue;
                    if (session.Wallet.Money < pack.Price && session.Stock.UnitsOf(component) == 0
                                                          && delivery.UnitsWaiting(component) == 0)
                        return !HasSomethingToSell();
                }

                return false;
            }
        }

        private bool IsEssential(CraftComponentSO component)
        {
            foreach (var item in config.EmergencyPack)
                if (item.Component == component) return true;
            return false;
        }

        // Only asked while the shop is open, so searching the scene is fine.
        private static bool HasSomethingToSell()
        {
            foreach (var firework in FindObjectsByType<FireworkItem>())
                if (firework is { Status: ProductStatus.ApprovedForSale, IsLit: false }) return true;
            return false;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<ShopToggled>(OnShopToggled);
            EventBus.Subscribe<PackRequested>(OnPackRequested);
            EventBus.Subscribe<EmergencyPackRequested>(OnEmergencyPackRequested);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ShopToggled>(OnShopToggled);
            EventBus.Unsubscribe<PackRequested>(OnPackRequested);
            EventBus.Unsubscribe<EmergencyPackRequested>(OnEmergencyPackRequested);
        }

        public bool TryBuy(SupplyPackSO pack)
        {
            var component = pack.Contents.Component;
            if (!session.Skills.IsAvailable(component))
            {
                Notify(texts.FormatLockedSupply(component.RequiredSkill), true);
                return false;
            }

            if (!session.Wallet.TrySpend(pack.Price))
            {
                Notify(texts.NotEnoughMoneyNotice, true);
                return false;
            }

            Order(new[] { pack.Contents });
            return true;
        }

        public bool TryClaimEmergencyPack()
        {
            if (!IsEmergencyPackAvailable) return false;
            Order(config.EmergencyPack);
            return true;
        }

        private void Order(IReadOnlyList<SupplyAmount> items)
        {
            EventBus.Publish(new OrderPlaced(items));
            Notify(texts.OrderDeliveredNotice);
        }

        private void OnShopToggled(ShopToggled shop)
        {
            if (shop.IsOpen) PublishEmergencyOffer();
        }

        private void OnPackRequested(PackRequested request)
        {
            TryBuy(request.Pack);
            PublishEmergencyOffer();
        }

        private void OnEmergencyPackRequested(EmergencyPackRequested _)
        {
            TryClaimEmergencyPack();
            PublishEmergencyOffer();
        }

        private void PublishEmergencyOffer() => EventBus.Publish(new EmergencyPackOffered(IsEmergencyPackAvailable));

        private static void Notify(string text, bool isRefusal = false) => EventBus.Publish(new NoticeRaised(text, isRefusal));
    }
}
