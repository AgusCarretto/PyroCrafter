using PyroCrafter.Core;
using UnityEngine;

namespace PyroCrafter.World
{
    /// <summary>Birds by day and crickets by night, melting into each other when the light changes.</summary>
    public sealed class NeighborhoodAmbience : MonoBehaviour
    {
        [SerializeField] private AudioSource day;
        [SerializeField] private AudioSource night;
        [SerializeField, Range(0f, 1f)] private float volume = 0.5f;
        [SerializeField, Min(0.1f)] private float fadeSeconds = 7f;

        private float _target = -1f;
        private float _dayShare;
        private float _gain;

        /// <summary>From 0 at night to 1 by day.</summary>
        public float DayShare => _dayShare;

        private void OnEnable()
        {
            _gain = VolumeSettings.GainOf(VolumeChannel.Ambience);
            EventBus.Subscribe<TimeChanged>(OnTimeChanged);
            EventBus.Subscribe<VolumeChanged>(OnVolumeChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<TimeChanged>(OnTimeChanged);
            EventBus.Unsubscribe<VolumeChanged>(OnVolumeChanged);
        }

        private void Update()
        {
            if (_target < 0f || Mathf.Approximately(_dayShare, _target)) return;
            _dayShare = Mathf.MoveTowards(_dayShare, _target, Time.unscaledDeltaTime / fadeSeconds);
            Apply();
        }

        private void OnTimeChanged(TimeChanged time)
        {
            var isFirst = _target < 0f;
            _target = time.IsDay ? 1f : 0f;
            if (!isFirst) return;
            // The game opens at some hour: there is nothing to fade from.
            _dayShare = _target;
            Apply();
        }

        private void OnVolumeChanged(VolumeChanged change)
        {
            if (change.Channel != VolumeChannel.Ambience) return;
            _gain = VolumeSettings.GainOf(VolumeChannel.Ambience);
            Apply();
        }

        // Equal power, or it would sink in the middle of the change.
        private void Apply()
        {
            Set(day, Mathf.Sqrt(_dayShare));
            Set(night, Mathf.Sqrt(1f - _dayShare));
        }

        private void Set(AudioSource source, float share)
        {
            source.volume = share * volume * _gain;
            var isHeard = source.volume > 0f;
            if (isHeard == source.isPlaying) return;
            if (isHeard) source.Play();
            else source.Pause();
        }
    }
}
