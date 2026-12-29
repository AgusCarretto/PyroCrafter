using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PyroCrafter.Core
{
    public enum SoundId { FuseHiss, Pop, DryClick, HarshBurst, StandBell, CashIn, Purchase, Refill, Lighter, Approval, LevelUp, Whistle }

    /// <summary>Plays positional sounds through pooled sources, each with a slightly different pitch.</summary>
    public sealed class AudioService : MonoBehaviour
    {
        private const float MinPitch = 0.9f;
        private const float MaxPitch = 1.1f;

        [SerializeField] private PoolService pool;
        [SerializeField] private AudioSource sourcePrefab;

        private readonly List<OneShot> _oneShots = new();
        private AudioClip[] _clips;

        private readonly struct OneShot
        {
            public readonly AudioSource Source;
            public readonly float EndsAt;

            public OneShot(AudioSource source, float endsAt) => (Source, EndsAt) = (source, endsAt);
        }

        private void Awake()
        {
            _clips = new AudioClip[Enum.GetValues(typeof(SoundId)).Length];
            for (var i = 0; i < _clips.Length; i++) _clips[i] = PlaceholderSounds.Create((SoundId)i);
        }

        // Clips made in code are not assets, so nothing else would free them.
        private void OnDestroy()
        {
            foreach (var clip in _clips) Destroy(clip);
        }

        private void Update()
        {
            for (var i = _oneShots.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime < _oneShots[i].EndsAt) continue;
                pool.Release(sourcePrefab, _oneShots[i].Source);
                _oneShots.RemoveAt(i);
            }
        }

        public AudioClip ClipOf(SoundId sound) => _clips[(int)sound];

        public void PlayOnce(SoundId sound, Vector3 position, float volume = 1f)
        {
            var source = Play(sound, position, volume, false);
            // Unscaled because audio ignores the time scale.
            _oneShots.Add(new OneShot(source, Time.unscaledTime + source.clip.length / source.pitch));
        }

        /// <summary>The caller owns the source until it hands it back with <see cref="StopLoop"/>.</summary>
        public AudioSource PlayLoop(SoundId sound, Vector3 position, float volume = 1f) =>
            Play(sound, position, volume, true);

        public void StopLoop(AudioSource source)
        {
            source.Stop();
            pool.Release(sourcePrefab, source);
        }

        private AudioSource Play(SoundId sound, Vector3 position, float volume, bool loop)
        {
            var source = pool.Get(sourcePrefab);
            source.transform.position = position;
            source.clip = ClipOf(sound);
            source.volume = volume;
            source.pitch = Random.Range(MinPitch, MaxPitch);
            source.loop = loop;
            source.Play();
            return source;
        }
    }
}
