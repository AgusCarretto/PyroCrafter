using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using UnityEngine;
using UnityEngine.AI;

namespace PyroCrafter.NPC
{
    /// <summary>
    /// A neighbour who walks up to the stand by day, waits to be served, and walks on.
    /// While waiting, using them is the same as using the counter.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class PedestrianAgent : MonoBehaviour, IInteractable
    {
        private enum State { Away, Approaching, Waiting, Leaving }

        private const float ArrivalTolerance = 0.05f;

        [SerializeField] private StandController stand;
        [SerializeField] private StandConfigSO config;
        [SerializeField, Tooltip("Everything seen or touched. Off while nobody is on the street.")] private GameObject body;
        [SerializeField, Tooltip("Optional. Changed for every visit.")] private FigureLook look;
        [SerializeField] private Transform entrance;
        [SerializeField, Tooltip("Where to stand while waiting, facing the counter.")] private Transform counterSpot;
        [SerializeField] private Transform exit;
        [SerializeField, Min(1f), Tooltip("Degrees per second when turning to the counter.")] private float turnSpeed = 240f;

        private NavMeshAgent _agent;
        private State _state;
        private float _untilNextVisit;
        private bool _isDay;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            GoAway();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<TimeChanged>(OnTimeChanged);
            stand.VisitEnded += Leave;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<TimeChanged>(OnTimeChanged);
            stand.VisitEnded -= Leave;
        }

        private void Update()
        {
            switch (_state)
            {
                case State.Away:
                    if (!_isDay) return;
                    _untilNextVisit -= Time.deltaTime;
                    if (_untilNextVisit <= 0f) Approach();
                    break;
                case State.Approaching:
                    if (!HasArrived()) return;
                    SetState(State.Waiting);
                    stand.WelcomeCustomer();
                    break;
                case State.Waiting:
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, counterSpot.rotation,
                        turnSpeed * Time.deltaTime);
                    break;
                case State.Leaving:
                    if (!HasArrived()) return;
                    GoAway();
                    _untilNextVisit = config.SecondsBetweenVisits;
                    break;
            }
        }

        // The stand answers for the customer, so its rules live in one place.
        public Interaction GetInteraction(ICarryable heldItem) =>
            _state == State.Waiting ? stand.GetInteraction(heldItem) : Interaction.None;

        public bool Interact(ICarryable heldItem) => _state == State.Waiting && stand.Interact(heldItem);

        private void OnTimeChanged(TimeChanged now)
        {
            if (now.IsDay == _isDay) return;
            _isDay = now.IsDay;

            if (_isDay) _untilNextVisit = config.FirstVisitDelay;
            else if (_state == State.Approaching)
            {
                stand.CancelVisit();
                Leave();
            }
            // Ending the visit is what makes a waiting customer leave.
            else if (_state == State.Waiting) stand.EndVisit();
        }

        private void Approach()
        {
            // Placed before turning the agent on, because that is when it attaches to the NavMesh.
            transform.SetPositionAndRotation(entrance.position, entrance.rotation);
            if (look != null) look.Change();
            SetPresent(true);
            WalkTo(counterSpot, State.Approaching);
            stand.ExpectCustomer();
        }

        private void Leave() => WalkTo(exit, State.Leaving);

        private void GoAway()
        {
            SetPresent(false);
            SetState(State.Away);
        }

        private void WalkTo(Transform destination, State state)
        {
            _agent.SetDestination(destination.position);
            SetState(state);
        }

        // Out of the player's aim while walking, so they never get in the way of what is behind them.
        private void SetState(State state)
        {
            _state = state;
            body.layer = state == State.Waiting ? GameLayers.Interactable : GameLayers.Npc;
        }

        // The agent is the one that needs the NavMesh; this component stays on to count down to the next visit.
        private void SetPresent(bool isPresent)
        {
            _agent.enabled = isPresent;
            body.SetActive(isPresent);
        }

        private bool HasArrived() =>
            !_agent.pathPending && _agent.remainingDistance <= _agent.stoppingDistance + ArrivalTolerance;
    }
}
