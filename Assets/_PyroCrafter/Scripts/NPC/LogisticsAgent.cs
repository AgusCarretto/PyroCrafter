using System.Collections.Generic;
using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Workshop;
using UnityEngine;

namespace PyroCrafter.NPC
{
    /// <summary>
    /// The one who carries things around. Turns up once hired, walks between waypoints to wherever their work says,
    /// and waits in a corner when there is nothing to do.
    /// </summary>
    public sealed class LogisticsAgent : MonoBehaviour, IInteractable
    {
        private const float TurnSpeed = 420f;

        [SerializeField] private GameSession session;
        [SerializeField] private LogisticsConfigSO config;
        [SerializeField] private GameTextSO texts;
        [SerializeField, Tooltip("Everything seen or touched. Off until they are hired.")] private GameObject body;
        [SerializeField] private FigureWalk walk;
        [SerializeField, Tooltip("What they carry hangs from here. Only this is moved to reach for things, never what is in it.")] private Transform hands;

        [Header("Boxes")]
        [SerializeField] private DeliveryPoint delivery;
        [SerializeField, Tooltip("From the first bench to the last.")] private BoxLine.Bench[] benches;

        [Header("Finished fireworks")]
        [SerializeField] private OutputTray tray;
        [SerializeField] private StandShelves shelves;

        [Header("Waypoints")]
        [SerializeField, Tooltip("Out of everyone's way.")] private Transform restSpot;
        [SerializeField] private Transform byTheBoxes;
        [SerializeField] private Transform byTheTray;
        [SerializeField, Tooltip("One per shelf, in the same order.")] private Transform[] byTheShelves;

        private readonly List<Transform> _route = new();
        // The next waypoint of the route. As many as there are means that they are there.
        private int _next;
        private Transform _lastWaypoint;
        private Transform _goal;
        private Vector3 _handsAtRest;
        private float _reaching;
        private string _status;

        /// <summary>Null until they are hired.</summary>
        public LogisticsWork Work { get; private set; }

        private void Awake()
        {
            body.SetActive(false);
            _handsAtRest = hands.localPosition;
        }

        private void OnEnable()
        {
            session.Skills.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => session.Skills.Changed -= Refresh;

        private void Update()
        {
            if (Work == null) return;
            Work.Plan();
            // With nowhere to leave what they carry, they wait where they are.
            if (Work.HasStop) GoTo(Work.Stop.Waypoint);
            else if (Work.Carried == null) GoTo(restSpot);
            Walk();
            if (Work.HasStop && _next == _route.Count) ReachOut();
            else if (_reaching > 0f) PullBack();
            walk.IsCarrying = Work.Carried != null || _reaching > 0f;
        }

        public Interaction GetInteraction(ICarryable heldItem) => Work == null
            ? Interaction.None
            : Interaction.Tap(Work.IsPaused ? texts.ResumeLabel : texts.PauseLabel).WithStatus(_status);

        public bool Interact(ICarryable heldItem)
        {
            Work?.TogglePause();
            return false;
        }

        private void Refresh()
        {
            if (Work != null || !session.Skills.HasLogistics) return;
            Work = new LogisticsWork(hands, new BoxLine(delivery, byTheBoxes, benches, session.Stock, config.RefillBelow),
                new ShelfLine(tray, byTheTray, shelves, byTheShelves));
            Work.Changed += Show;
            Show();
            _lastWaypoint = _goal = restSpot;
            transform.SetPositionAndRotation(restSpot.position, restSpot.rotation);
            body.SetActive(true);
        }

        // Made when something changes, because the prompt asks for it every frame.
        private void Show() => _status = texts.FormatLogisticsStatus(
            Work.Carried != null ? texts.FormatCarryingStatus(Work.Carried.DisplayName) :
            Work.IsPaused ? texts.PausedStatus :
            Work.Target != null ? texts.FormatFetchingStatus(Work.Target.DisplayName) : texts.IdleStatus);

        private void GoTo(Transform goal)
        {
            if (goal == _goal) return;
            _goal = goal;
            var isBetween = _next < _route.Count;
            WaypointRoute.Find(isBetween ? _route[_next] : _lastWaypoint, goal, _route);
            // Halfway to a waypoint, there is no need to get to it only to come back.
            if (isBetween && _route.Count > 1 && _route[1] == _lastWaypoint) _route.RemoveAt(0);
            _next = 0;
        }

        private void Walk()
        {
            if (_next == _route.Count)
            {
                Face(Work.HasStop ? Work.Stop.Point - transform.position : _goal.forward);
                return;
            }

            var target = _route[_next].position;
            Face(target - transform.position);
            transform.position = Vector3.MoveTowards(transform.position, target, config.WalkSpeed * Time.deltaTime);
            if (transform.position == target) _lastWaypoint = _route[_next++];
        }

        private void Face(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), TurnSpeed * Time.deltaTime);
        }

        // Whatever is in the hands moves with them, so nothing jumps from one place to another.
        private void ReachOut()
        {
            if (_reaching <= 0f) MoveHands(hands.DOMove(Work.Stop.Point, config.HandlingSeconds));
            _reaching += Time.deltaTime;
            if (_reaching < config.HandlingSeconds) return;
            Work.Reach();
            PullBack();
        }

        private void PullBack()
        {
            _reaching = 0f;
            MoveHands(hands.DOLocalMove(_handsAtRest, config.HandlingSeconds));
        }

        private void MoveHands(Tween move)
        {
            hands.DOKill();
            move.SetTarget(hands).SetEase(Ease.InOutSine).SetLink(hands.gameObject);
        }
    }
}
