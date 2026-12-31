using DG.Tweening;
using PyroCrafter.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PyroCrafter.World
{
    /// <summary>The player's lighter: it comes up, clicks open, sparks, and its flame lights the fuse.</summary>
    public sealed class Lighter : MonoBehaviour
    {
        private const float RiseSeconds = 0.12f;
        private const float OpenSeconds = 0.1f;
        private const float SparkSeconds = 0.1f;
        private const float BurnSeconds = 0.25f;
        private const float LidAngle = 115f;
        private const float WheelTurn = 200f;

        [SerializeField] private AudioService sounds;
        [SerializeField, Tooltip("Everything seen. Off while the lighter is in the pocket.")] private Transform visual;
        [SerializeField] private Transform lid;
        [SerializeField] private Transform wheel;
        [SerializeField] private Transform flame;
        [SerializeField, Tooltip("Where it comes from, relative to where it is used.")] private Vector3 pocketOffset = new(-0.04f, -0.22f, -0.04f);

        private Sequence _animation;
        private IIgnitable _target;

        private void Awake() => visual.gameObject.SetActive(false);

        /// <summary>Lights the target as soon as there is a flame. Ignored while already in use.</summary>
        public void Light(IIgnitable target)
        {
            if (_target != null) return;
            _target = target;

            _animation?.Kill();
            visual.gameObject.SetActive(true);
            visual.localPosition = pocketOffset;
            lid.localRotation = Quaternion.identity;
            wheel.localRotation = Quaternion.identity;
            flame.localScale = Vector3.zero;

            _animation = DOTween.Sequence()
                .Append(visual.DOLocalMove(Vector3.zero, RiseSeconds).SetEase(Ease.OutBack))
                .Append(lid.DOLocalRotate(new Vector3(0f, 0f, LidAngle), OpenSeconds).SetEase(Ease.OutBack))
                // Heard when the wheel turns, not before.
                .AppendCallback(Strike)
                .Append(wheel.DOLocalRotate(new Vector3(-WheelTurn, 0f, 0f), SparkSeconds, RotateMode.FastBeyond360))
                .Join(flame.DOScale(1f, SparkSeconds).SetEase(Ease.OutBack))
                .AppendCallback(LightTarget)
                .Append(flame.DOPunchScale(new Vector3(0.1f, 0.3f, 0.1f), BurnSeconds, 6))
                .Append(flame.DOScale(0f, RiseSeconds / 2f))
                .Append(visual.DOLocalMove(pocketOffset, RiseSeconds).SetEase(Ease.InQuad))
                .AppendCallback(() => visual.gameObject.SetActive(false))
                .SetLink(gameObject)
                // Killed sequences go away for good; keeping the reference must stay harmless.
                .SetRecyclable(false);
        }

        /// <summary>The target is no longer where the lighter was going to light it.</summary>
        public void Cancel(IIgnitable target)
        {
            if (target != null && ReferenceEquals(target, _target)) _target = null;
        }

        private void Strike() => sounds.PlayOnce(SoundId.Lighter, transform.position, 0.7f);

        private void LightTarget()
        {
            var target = _target;
            _target = null;
            if (target is Object item && item != null) target.Ignite();
        }
    }
}
