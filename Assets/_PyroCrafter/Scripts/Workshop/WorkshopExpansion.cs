using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>
    /// A room that is walled up until its skill is unlocked. Nothing about it is saved: whether it is open follows from the skill.
    /// </summary>
    /// <remarks>
    /// In the scene it is always there, and it is only hidden in Start: Unity does not batch what is inactive while it loads.
    /// Its Start is the first one, so SaveService already finds the bench only if it has to put something back on it.
    /// </remarks>
    [DefaultExecutionOrder(-110)]
    public sealed class WorkshopExpansion : MonoBehaviour
    {
        [SerializeField] private GameSession session;
        [SerializeField] private SkillNodeSO skill;
        [SerializeField, Tooltip("The wall that is in its place until then.")] private GameObject closed;
        [SerializeField, Tooltip("The room, with the bench and everything on it.")] private GameObject open;

        [Header("For whoever is standing where it appears, and what they left there")]
        [SerializeField] private CharacterController player;
        [SerializeField, Tooltip("What the room takes up, walls included, in world space.")] private Bounds footprint;
        [SerializeField, Tooltip("Free spot to move them to.")] private Transform arrival;

        private void Start()
        {
            Show(session.Skills.IsUnlocked(skill));
            session.Skills.Changed += OnSkillsChanged;
        }

        private void OnDestroy() => session.Skills.Changed -= OnSkillsChanged;

        private void OnSkillsChanged()
        {
            if (open.activeSelf || !session.Skills.IsUnlocked(skill)) return;
            ClearTheWay();
            Show(true);
        }

        private void Show(bool isOpen)
        {
            closed.SetActive(!isOpen);
            open.SetActive(isOpen);
        }

        // Otherwise the walls, the floor or the bench would close around them.
        private void ClearTheWay()
        {
            if (footprint.Contains(player.transform.position)) MovePlayer();
            var spot = arrival.position + Vector3.forward * 0.4f;
            foreach (var piece in Physics.OverlapBox(footprint.center, footprint.extents, Quaternion.identity, GameLayers.InteractableMask))
            {
                // What is in the hand goes with the player.
                if (piece.attachedRigidbody is not { isKinematic: false } item) continue;
                spot.y += piece.bounds.size.y + 0.02f;
                item.position = spot;
            }
        }

        // The controller undoes any move made while it is on.
        private void MovePlayer()
        {
            player.enabled = false;
            player.transform.position = arrival.position;
            player.enabled = true;
        }
    }
}
