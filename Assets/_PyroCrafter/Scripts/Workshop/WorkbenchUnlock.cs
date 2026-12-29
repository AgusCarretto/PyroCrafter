using DG.Tweening;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>
    /// A bench of the garage that waits for its skill. The table is always there, under a cover if it has one;
    /// what is worked with only appears once it is unlocked. Nothing about it is saved: it all follows from the skill.
    /// </summary>
    /// <remarks>
    /// In the scene the bench is on, and it is only hidden in Start: Unity does not batch what is inactive while it loads.
    /// Its Start is the first one, so SaveService already finds the bench only if it has to put something back on it.
    /// </remarks>
    [DefaultExecutionOrder(-110)]
    public sealed class WorkbenchUnlock : MonoBehaviour
    {
        private const float LiftSeconds = 0.35f;
        private const float FoldSeconds = 0.45f;

        [SerializeField] private GameSession session;
        [SerializeField] private SkillNodeSO skill;
        [SerializeField, Tooltip("The station, its supplies and everything else that comes with the skill.")] private GameObject bench;
        [SerializeField, Tooltip("What hides the table until then. Optional.")] private Transform cover;
        [SerializeField, Min(0f), Tooltip("How far up the cover is pulled before it is folded away, in metres.")] private float lift = 0.45f;

        private void Start()
        {
            var isUnlocked = session.Skills.IsUnlocked(skill);
            bench.SetActive(isUnlocked);
            if (cover != null) cover.gameObject.SetActive(!isUnlocked);
            session.Skills.Changed += OnSkillsChanged;
        }

        private void OnDestroy() => session.Skills.Changed -= OnSkillsChanged;

        private void OnSkillsChanged()
        {
            if (bench.activeSelf || !session.Skills.IsUnlocked(skill)) return;
            bench.SetActive(true);
            if (cover != null) TakeOff();
        }

        private void TakeOff()
        {
            foreach (var solid in cover.GetComponentsInChildren<Collider>()) solid.enabled = false;
            DOTween.Sequence()
                .Append(cover.DOLocalMoveY(cover.localPosition.y + lift, LiftSeconds).SetEase(Ease.OutQuad))
                .Append(cover.DOScale(new Vector3(0.15f, 0.05f, 0.4f), FoldSeconds).SetEase(Ease.InBack))
                .OnComplete(() => cover.gameObject.SetActive(false))
                .SetLink(cover.gameObject);
        }
    }
}
