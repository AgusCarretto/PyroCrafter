using PyroCrafter.Core;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>The jingles for good news, and a small knock for what cannot be done. They are for the player, not for the street.</summary>
    public sealed class RewardSounds : MonoBehaviour
    {
        private const float Volume = 0.55f;
        private const float RefusalVolume = 0.35f;

        [SerializeField] private AudioService sounds;

        private void OnEnable()
        {
            EventBus.Subscribe<FireworkRewarded>(OnRewarded);
            EventBus.Subscribe<LevelReached>(OnLevelReached);
            EventBus.Subscribe<NoticeRaised>(OnNoticeRaised);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FireworkRewarded>(OnRewarded);
            EventBus.Unsubscribe<LevelReached>(OnLevelReached);
            EventBus.Unsubscribe<NoticeRaised>(OnNoticeRaised);
        }

        private void OnRewarded(FireworkRewarded reward) => Play(reward.IsFirstApproval ? SoundId.Approval : SoundId.CashIn);

        private void OnLevelReached(LevelReached _) => Play(SoundId.LevelUp);

        private void OnNoticeRaised(NoticeRaised notice)
        {
            if (notice.IsRefusal) sounds.PlayFlat(SoundId.Refuse, RefusalVolume);
        }

        private void Play(SoundId sound) => sounds.PlayFlat(sound, Volume);
    }
}
