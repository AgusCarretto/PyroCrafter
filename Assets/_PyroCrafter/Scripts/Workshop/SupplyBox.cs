using DG.Tweening;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.World;
using TMPro;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>A delivery box. Carried to the matching material on the desk, it fills it up.</summary>
    public sealed class SupplyBox : CarryableProp
    {
        private const float VanishSeconds = 0.18f;
        private const float PopSeconds = 0.35f;

        [SerializeField] private GameTextSO texts;
        [SerializeField, Tooltip("Child with the mesh. Only this shrinks, so physics is never involved.")] private Transform visual;
        [SerializeField] private TMP_Text[] labels;

        private SupplyBatch _batch;
        private string _displayName;

        public CraftComponentSO Component => _batch.Component;
        public int Units => _batch.Units;
        public override string DisplayName => _displayName;

        public void Initialize(CraftComponentSO component, int units)
        {
            _batch = new SupplyBatch(component, units);
            Refresh();
            visual.DOScale(1f, PopSeconds).From(0.55f).SetEase(Ease.OutBack).SetLink(gameObject);
        }

        /// <summary>Leaves the box ready to be let go of if nothing is left in it.</summary>
        public RefillResult RefillInto(SupplyStock stock, CraftComponentSO target)
        {
            var result = _batch.RefillInto(stock, target);
            if (result != RefillResult.Refilled) return result;

            Refresh();
            visual.DOKill(true);
            if (Units > 0) visual.DOPunchScale(new Vector3(0.1f, -0.12f, 0.1f), PopSeconds, 6).SetLink(gameObject);
            else
                visual.DOScale(0f, VanishSeconds).SetEase(Ease.InBack).SetLink(gameObject)
                    .OnComplete(() => Destroy(gameObject));
            return result;
        }

        private void Refresh()
        {
            _displayName = texts.FormatBoxName(Component.DisplayName, Units);
            foreach (var label in labels) label.text = texts.FormatBoxLabel(Component.DisplayName, Units);
        }
    }
}
