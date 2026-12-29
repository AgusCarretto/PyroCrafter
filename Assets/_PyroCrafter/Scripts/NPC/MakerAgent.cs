using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Workshop;
using UnityEngine;

namespace PyroCrafter.NPC
{
    /// <summary>The maker at the end of the first desk. Turns up once hired, shows how the work is going, and takes orders.</summary>
    public sealed class MakerAgent : MonoBehaviour, ITapOrHold
    {
        private const float BreathSeconds = 1.7f;
        private const float StrokeSeconds = 0.42f;
        private const float RestSeconds = 0.35f;
        private const float HoldSeconds = 0.5f;

        [SerializeField] private GameSession session;
        [SerializeField, Tooltip("The bench whose fireworks they make. What the player is doing on it is never touched.")] private AssemblyStation station;
        [SerializeField] private OutputTray tray;
        [SerializeField] private MakerConfigSO config;
        [SerializeField] private ComponentCatalogSO catalog;
        [SerializeField] private GameTextSO texts;
        [SerializeField, Tooltip("What appears with them: the body and the tray.")] private GameObject[] workplace;
        [SerializeField, Tooltip("Child with the meshes. Only this is animated.")] private Transform figure;
        [SerializeField, Tooltip("Left and right pivots on the shoulders.")] private Transform[] arms;
        [SerializeField, Tooltip("Whole bar, hidden while nothing is being made.")] private GameObject progressBar;
        [SerializeField, Tooltip("Pivot on its left edge; scaled on X from 0 to 1.")] private Transform progressFill;
        [SerializeField, Tooltip("Over the desk, while working.")] private Vector3 workingArm = new(-62f, 0f, 0f);
        [SerializeField, Min(0f), Tooltip("Degrees each arm goes up and down.")] private float stroke = 13f;

        private string _status;
        private bool _isWorking;

        public OutputTray Tray => tray;

        /// <summary>Null until they are hired.</summary>
        public MakerWork Work { get; private set; }

        private void Awake()
        {
            foreach (var part in workplace) part.SetActive(false);
            progressBar.SetActive(false);
        }

        private void OnEnable()
        {
            session.Skills.Changed += Refresh;
            EventBus.Subscribe<RecipeApproved>(OnRecipeApproved);
            Refresh();
        }

        private void OnDisable()
        {
            session.Skills.Changed -= Refresh;
            EventBus.Unsubscribe<RecipeApproved>(OnRecipeApproved);
        }

        private void Update()
        {
            if (Work == null) return;
            Work.Tick(Time.deltaTime);
            if (_isWorking) progressFill.localScale = new Vector3(Work.Progress, 1f, 1f);
        }

        // The texts are made when something changes, because this is asked every frame.
        public Interaction GetInteraction(ICarryable heldItem)
        {
            if (Work == null) return Interaction.None;
            if (Work.Recipe == null) return Interaction.Blocked(texts.MakerNeedsRecipeHint);
            var pause = Interaction.Hold(Work.IsPaused ? texts.ResumeLabel : texts.PauseLabel, HoldSeconds).WithStatus(_status);
            return Work.RecipeCount > 1 ? pause.OrTap(texts.NextRecipeLabel) : pause;
        }

        public bool Interact(ICarryable heldItem)
        {
            Work?.TogglePause();
            return false;
        }

        public void Tap() => Work?.ChooseNext();

        private void Refresh()
        {
            if (Work != null || !session.Skills.HasMaker) return;
            Work = new MakerWork(station.Casing, session.Products, session.Stock, () => tray.FreeSpot >= 0, config.SecondsPerUnit);
            Work.Changed += Show;
            Work.Finished += recipe => tray.TryPut(station.Create(recipe));

            foreach (var part in workplace) part.SetActive(true);
            figure.DOScaleY(1.015f, BreathSeconds).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(figure.gameObject);
            foreach (var signature in session.Products.ApprovedSignatures)
                if (catalog.ReadRecipe(signature) is { } recipe) Work.Learn(recipe);
        }

        private void OnRecipeApproved(RecipeApproved approval) => Work?.Learn(approval.Recipe);

        private void Show()
        {
            _status = texts.FormatMakerStatus(Work.Recipe, Work.State switch
            {
                MakerState.Paused => texts.PausedStatus,
                MakerState.TrayFull => texts.TrayFullStatus,
                MakerState.NoStock => texts.FormatNoStockStatus(Work.Missing.DisplayName),
                _ => texts.MakingStatus
            });

            var isWorking = Work.State == MakerState.Making;
            if (isWorking == _isWorking) return;
            _isWorking = isWorking;
            progressBar.SetActive(isWorking);
            for (var i = 0; i < arms.Length; i++) Move(arms[i], isWorking, i);
        }

        // One arm goes up while the other goes down, as if rolling something between the hands.
        private void Move(Transform arm, bool isWorking, int side)
        {
            arm.DOKill();
            if (!isWorking)
            {
                arm.DOLocalRotate(Vector3.zero, RestSeconds).SetEase(Ease.OutQuad).SetLink(arm.gameObject);
                return;
            }

            var lift = Vector3.right * (side == 0 ? stroke : -stroke);
            arm.DOLocalRotate(workingArm + lift, RestSeconds).SetEase(Ease.OutQuad).SetLink(arm.gameObject).OnComplete(() =>
                arm.DOLocalRotate(workingArm - lift, StrokeSeconds).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(arm.gameObject));
        }
    }
}
