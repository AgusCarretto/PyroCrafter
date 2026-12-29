using DG.Tweening;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using UnityEngine;

namespace PyroCrafter.NPC
{
    /// <summary>The seller behind the counter. Turns up once hired, and shows what their operator is doing.</summary>
    public sealed class SellerAgent : MonoBehaviour
    {
        private const float BreathSeconds = 1.6f;
        private const float MoveSeconds = 0.3f;
        private const float StrokeSeconds = 0.38f;
        private const float NodSeconds = 0.6f;

        [SerializeField] private GameSession session;
        [SerializeField] private StandController stand;
        [SerializeField] private StandConfigSO config;
        [SerializeField] private GameTextSO texts;
        [SerializeField, Tooltip("Everything seen or touched. Off until they are hired.")] private GameObject body;
        [SerializeField, Tooltip("Child with the meshes. Only this is animated.")] private Transform figure;
        [SerializeField, Tooltip("Pivot on the shoulder.")] private Transform arm;
        [SerializeField, Tooltip("Pivot on the neck.")] private Transform head;
        [SerializeField, Tooltip("Whole bar, hidden while nobody is being served.")] private GameObject progressBar;
        [SerializeField, Tooltip("Pivot on its left edge; scaled on X from 0 to 1.")] private Transform progressFill;
        [SerializeField] private Vector3 servingArm = new(-75f, 0f, 0f);
        [SerializeField, Tooltip("Degrees the arm goes up and down while counting the change.")] private float servingStroke = 11f;
        [SerializeField, Tooltip("Degrees of the nod to each customer.")] private float nod = 12f;
        [SerializeField, Tooltip("Degrees the body leans over the counter while serving.")] private float servingLean = 7f;

        private AutomatedStandOperator _operator;

        private void Awake()
        {
            body.SetActive(false);
            progressBar.SetActive(false);
        }

        private void OnEnable()
        {
            session.Skills.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => session.Skills.Changed -= Refresh;

        private void Update()
        {
            if (progressBar.activeSelf) progressFill.localScale = new Vector3(_operator.Progress, 1f, 1f);
        }

        private void Refresh()
        {
            if (_operator != null || !session.Skills.HasSeller) return;
            _operator = new AutomatedStandOperator(stand, texts, config.ServiceSeconds);
            _operator.ServingChanged += ShowServing;
            stand.Operator = _operator;

            body.SetActive(true);
            figure.DOScaleY(1.015f, BreathSeconds).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(figure.gameObject);
        }

        private void ShowServing(bool isServing)
        {
            progressBar.SetActive(isServing);
            progressFill.localScale = new Vector3(0f, 1f, 1f);
            // Not the figure's scale, which is breathing all along.
            arm.DOKill();
            var reach = arm.DOLocalRotate(isServing ? servingArm : Vector3.zero, MoveSeconds).SetEase(Ease.OutBack).SetLink(arm.gameObject);
            if (isServing)
                reach.OnComplete(() => arm.DOLocalRotate(servingArm + Vector3.right * servingStroke, StrokeSeconds).SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo).SetLink(arm.gameObject));
            head.DOKill(true);
            head.DOPunchRotation(new Vector3(nod, 0f, 0f), NodSeconds, 1, 0f).SetLink(head.gameObject);
            body.transform.DOKill();
            body.transform.DOLocalRotate(new Vector3(isServing ? servingLean : 0f, 0f, 0f), MoveSeconds).SetEase(Ease.OutQuad).SetLink(body);
        }
    }
}
