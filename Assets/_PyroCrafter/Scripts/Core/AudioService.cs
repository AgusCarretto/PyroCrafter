using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PyroCrafter.Core
{
    // Saved by number inside prefabs: new ones only go at the end.
    public enum SoundId
    {
        FuseHiss, Pop, DryClick, HarshBurst, StandBell, CashIn, Purchase, Refill, Lighter, Approval, LevelUp, Whistle,
        StrongPop, Burst, SkyBurst, TipCharge, Crackle, Launch, Climb, PutOnWood, PutOnConcrete, PaperRoll, PlasticClick, BoxThud,
        DoorUnlock, DoorOpen, DoorShut, Refuse, DayAmbience, NightAmbience, Fountain
    }

    /// <summary>
    /// Plays positional sounds through pooled sources, each with a slightly different pitch. Only so many are heard at once:
    /// when there is no room, the oldest one gives way.
    /// </summary>
    public sealed class AudioService : MonoBehaviour
    {
        private const int MaxVoices = 24;
        // Two of the same this close together are heard as a single louder one.
        private const float SameInstant = 0.02f;
        // Between the clicks that let a slider be set by ear.
        private const float SampleSeconds = 0.15f;

        [SerializeField] private PoolService pool;
        [SerializeField] private AudioSource sourcePrefab;
        [SerializeField] private SoundLibrarySO library;
        [SerializeField, Tooltip("Where the player hears from.")] private Transform ears;

        // From the oldest to the newest.
        private readonly List<Voice> _voices = new(MaxVoices);
        private readonly List<Voice> _loops = new();
        private float _effectsGain = 1f;
        private float _sampledAt;

        private readonly struct Voice
        {
            public readonly SoundId Sound;
            public readonly AudioSource Source;
            /// <summary>Before what the player chose in the settings.</summary>
            public readonly float Volume;
            public readonly float StartedAt, EndsAt;

            public Voice(SoundId sound, AudioSource source, float volume, float startedAt, float endsAt) =>
                (Sound, Source, Volume, StartedAt, EndsAt) = (sound, source, volume, startedAt, endsAt);
        }

        /// <summary>One-shots being heard right now.</summary>
        public int VoiceCount => _voices.Count;

        private void Awake()
        {
            AudioListener.volume = VolumeSettings.GainOf(VolumeChannel.Master);
            _effectsGain = VolumeSettings.GainOf(VolumeChannel.Effects);
        }

        private void OnEnable() => EventBus.Subscribe<VolumeChanged>(OnVolumeChanged);

        private void OnDisable() => EventBus.Unsubscribe<VolumeChanged>(OnVolumeChanged);

        private void Update()
        {
            for (var i = _voices.Count - 1; i >= 0; i--)
                if (Time.unscaledTime >= _voices[i].EndsAt) Free(i);
        }

        /// <summary>The first version of a sound.</summary>
        public AudioClip ClipOf(SoundId sound) => library.SoundOf(sound).Clips[0];

        public void PlayOnce(SoundId sound, Vector3 position, float volume = 1f) => PlayOnce(sound, position, volume, 1f);

        /// <summary>For what happens in the player's head, not in some place: rewards and refusals.</summary>
        public void PlayFlat(SoundId sound, float volume = 1f) => PlayOnce(sound, ears.position, volume, 0f);

        /// <summary>The caller owns the source until it hands it back with <see cref="StopLoop"/>.</summary>
        public AudioSource PlayLoop(SoundId sound, Vector3 position, float volume = 1f)
        {
            var source = Play(library.SoundOf(sound), position, volume, 1f, true);
            _loops.Add(new Voice(sound, source, volume, Time.unscaledTime, float.MaxValue));
            return source;
        }

        public void StopLoop(AudioSource source)
        {
            for (var i = _loops.Count - 1; i >= 0; i--)
                if (ReferenceEquals(_loops[i].Source, source)) _loops.RemoveAt(i);
            source.Stop();
            pool.Release(sourcePrefab, source);
        }

        private void PlayOnce(SoundId id, Vector3 position, float volume, float spatialBlend)
        {
            var sound = library.SoundOf(id);
            if (!MakeRoom(id, sound.MaxVoices)) return;
            var source = Play(sound, position, volume, spatialBlend, false);
            // Unscaled because audio ignores the time scale.
            _voices.Add(new Voice(id, source, volume, Time.unscaledTime, Time.unscaledTime + source.clip.length / source.pitch));
        }

        // The sources themselves are never queried: this runs in the middle of an explosion.
        private bool MakeRoom(SoundId sound, int maxVoices)
        {
            int count = 0, oldest = -1;
            for (var i = 0; i < _voices.Count; i++)
            {
                if (_voices[i].Sound != sound) continue;
                if (oldest < 0) oldest = i;
                count++;
                if (Time.unscaledTime - _voices[i].StartedAt < SameInstant && count >= maxVoices / 2) return false;
            }

            if (count >= maxVoices) Free(oldest);
            else if (_voices.Count >= MaxVoices) Free(0);
            return true;
        }

        private void Free(int index)
        {
            var source = _voices[index].Source;
            _voices.RemoveAt(index);
            source.Stop();
            pool.Release(sourcePrefab, source);
        }

        private AudioSource Play(SoundLibrarySO.Sound sound, Vector3 position, float volume, float spatialBlend, bool isLoop)
        {
            var source = pool.Get(sourcePrefab);
            source.transform.position = position;
            source.clip = sound.Clips[Random.Range(0, sound.Clips.Count)];
            source.volume = volume * _effectsGain;
            source.pitch = Random.Range(1f - sound.PitchSpread, 1f + sound.PitchSpread);
            source.spatialBlend = spatialBlend;
            source.loop = isLoop;
            source.Play();
            return source;
        }

        private void OnVolumeChanged(VolumeChanged change)
        {
            // The ambience is always on, so that one needs no sample.
            if (change.Channel == VolumeChannel.Ambience) return;
            AudioListener.volume = VolumeSettings.GainOf(VolumeChannel.Master);
            _effectsGain = VolumeSettings.GainOf(VolumeChannel.Effects);
            foreach (var voice in _voices) voice.Source.volume = voice.Volume * _effectsGain;
            foreach (var loop in _loops) loop.Source.volume = loop.Volume * _effectsGain;
            if (Time.unscaledTime - _sampledAt < SampleSeconds) return;
            _sampledAt = Time.unscaledTime;
            PlayFlat(SoundId.PlasticClick, 0.5f);
        }
    }
}
