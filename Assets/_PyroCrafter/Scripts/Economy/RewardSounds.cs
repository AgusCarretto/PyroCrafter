using PyroCrafter.Core;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>The jingles for good news. It sits on the player's head: they are for the player, not for the street.</summary>
    public sealed class RewardSounds : MonoBehaviour
    {
        private const float Volume = 0.6f;

        [SerializeField] private AudioService sounds;

        private void OnEnable()
        {
            EventBus.Subscribe<FireworkRewarded>(OnRewarded);
            EventBus.Subscribe<LevelReached>(OnLevelReached);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FireworkRewarded>(OnRewarded);
            EventBus.Unsubscribe<LevelReached>(OnLevelReached);
        }

        private void OnRewarded(FireworkRewarded reward) => Play(reward.IsFirstApproval ? SoundId.Approval : SoundId.CashIn);

        private void OnLevelReached(LevelReached _) => Play(SoundId.LevelUp);

        private void Play(SoundId sound) => sounds.PlayOnce(sound, transform.position, Volume);
    }
}
