using PyroCrafter.Core;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>Rings the bell of the stand when a customer arrives, and the till when a sale is made.</summary>
    public sealed class StandSounds : MonoBehaviour
    {
        [SerializeField] private AudioService sounds;

        private void OnEnable()
        {
            EventBus.Subscribe<CustomerWaitingChanged>(OnCustomerWaitingChanged);
            EventBus.Subscribe<SaleCompleted>(OnSaleCompleted);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CustomerWaitingChanged>(OnCustomerWaitingChanged);
            EventBus.Unsubscribe<SaleCompleted>(OnSaleCompleted);
        }

        private void OnCustomerWaitingChanged(CustomerWaitingChanged change)
        {
            if (change.IsWaiting) sounds.PlayOnce(SoundId.StandBell, transform.position, 0.7f);
        }

        private void OnSaleCompleted(SaleCompleted sale) => sounds.PlayOnce(SoundId.CashIn, transform.position, 0.7f);
    }
}
