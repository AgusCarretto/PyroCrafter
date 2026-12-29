using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>
    /// The door between the house and the garage. Locked until its skill is unlocked; from then on anyone opens it,
    /// the staff included. Nothing about it is saved: a game always starts with it shut.
    /// </summary>
    public sealed class GarageDoor : MonoBehaviour, IInteractable
    {
        [SerializeField] private GameSession session;
        [SerializeField] private SkillNodeSO skill;
        [SerializeField] private GameTextSO texts;
        [SerializeField] private AudioService sounds;
        [SerializeField, Tooltip("Pivot on the hinges.")] private Transform hinge;
        [SerializeField] private Collider leaf;
        [SerializeField, Tooltip("How far it swings, in degrees. Enough to rest along the wall.")] private float openAngle = -165f;
        [SerializeField, Min(0.05f)] private float swingSeconds = 0.75f;
        [SerializeField, Tooltip("Seen only while it is locked: the padlock and its red light.")] private GameObject lockedLook;
        [SerializeField, Tooltip("Seen only once it can be opened.")] private GameObject unlockedLook;

        [Header("Whoever works here")]
        [SerializeField, Tooltip("They find it shut, open it and shut it behind them.")] private Transform carrier;
        [SerializeField, Min(0.1f), Tooltip("How close to the doorway they reach for it, in metres.")] private float carrierReach = 0.95f;

        [Header("What it closes")]
        [SerializeField, Tooltip("The inside of the garage, in world space.")] private Bounds inside;

        private string _lockedNotice;
        private Vector3 _doorway;
        private Vector3 _leafSize;
        private bool _isHeldByCarrier;
        private bool _isSettling;
        private bool _hasStarted;

        public bool IsOpen { get; private set; }
        public bool IsLocked => !session.Skills.IsUnlocked(skill);

        private void Awake()
        {
            _lockedNotice = texts.FormatGarageLocked(skill);
            var bounds = leaf.bounds;
            (_doorway, _leafSize) = (bounds.center, bounds.extents);
        }

        private void OnEnable()
        {
            session.Skills.Changed += OnSkillsChanged;
            Show();
        }

        private void OnDisable() => session.Skills.Changed -= OnSkillsChanged;

        // By now the saved game is loaded: what it had unlocked makes no noise.
        private void Start() => _hasStarted = true;

        private void Update()
        {
            if (_isSettling) Settle();
            if (IsLocked) return;

            var isNear = carrier.gameObject.activeInHierarchy && IsAtTheDoorway(carrier.position);
            if (isNear && !IsOpen)
            {
                Swing(true);
                _isHeldByCarrier = true;
            }
            // Only if it was shut when they came: one left open by the player stays open.
            else if (!isNear && _isHeldByCarrier)
            {
                Swing(false);
                _isHeldByCarrier = false;
            }
        }

        // Works with something in hand, so supplies can be carried in.
        public Interaction GetInteraction(ICarryable heldItem) => Interaction.Tap(IsOpen ? texts.CloseDoorLabel : texts.OpenDoorLabel);

        public bool Interact(ICarryable heldItem)
        {
            if (IsLocked)
            {
                EventBus.Publish(new NoticeRaised(_lockedNotice, true));
                return false;
            }

            _isHeldByCarrier = false;
            Swing(!IsOpen);
            return false;
        }

        /// <summary>Whether something is where nobody can get to it: older games were saved before the garage was there.</summary>
        public bool IsShutIn(Vector3 position) => IsLocked && inside.Contains(position);

        private bool IsAtTheDoorway(Vector3 position)
        {
            var (x, z) = (position.x - _doorway.x, position.z - _doorway.z);
            return x * x + z * z < carrierReach * carrierReach;
        }

        private void OnSkillsChanged()
        {
            if (_hasStarted && lockedLook.activeSelf && !IsLocked) sounds.PlayOnce(SoundId.DoorUnlock, _doorway, 0.8f);
            Show();
        }

        private void Show()
        {
            lockedLook.SetActive(IsLocked);
            unlockedLook.SetActive(!IsLocked);
        }

        // Nobody is pushed nor trapped by it: it is only solid while shut.
        private void Swing(bool isOpen)
        {
            IsOpen = isOpen;
            _isSettling = false;
            leaf.excludeLayers = ~0;
            hinge.DOKill();
            var swing = hinge.DOLocalRotate(new Vector3(0f, isOpen ? openAngle : 0f, 0f), swingSeconds)
                .SetEase(isOpen ? Ease.OutCubic : Ease.InOutQuad).SetLink(hinge.gameObject);
            if (isOpen) sounds.PlayOnce(SoundId.DoorOpen, _doorway, 0.6f);
            else swing.OnComplete(OnShut);
        }

        private void OnShut()
        {
            _isSettling = true;
            sounds.PlayOnce(SoundId.DoorShut, _doorway, 0.6f);
        }

        // Waits for whoever is standing in the doorway to leave it.
        private void Settle()
        {
            if (Physics.CheckBox(_doorway, _leafSize, Quaternion.identity, 1 << GameLayers.Player)) return;
            _isSettling = false;
            leaf.excludeLayers = 0;
        }
    }
}
