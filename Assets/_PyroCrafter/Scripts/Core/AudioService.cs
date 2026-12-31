using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using Random = UnityEngine.Random;

namespace PyroCrafter.Core
{
    // Saved by number inside prefabs: new ones only go at the end.
    public enum SoundId
    {
        FuseHiss, Pop, DryClick, HarshBurst, StandBell, CashIn, Purchase, Refill, Lighter, Approval, LevelUp, Whistle,
        StrongPop, Burst, SkyBurst, TipCharge, Crackle, Launch, HeavyLaunch, PutOnWood, PutOnConcrete, PaperRoll, PlasticClick, BoxThud,
        DoorUnlock, DoorOpen, DoorShut, Refuse, DayAmbience, NightAmbience, Fountain, RainBurst
    }

    /// <summary>
    /// Plays positional sounds through pooled sources, each with a slightly different pitch and never the same version twice in a row.
    /// Only so many are heard at once: when there is no room, the oldest one gives way.
    /// From inside a room, whatever happens outside arrives muffled. How loud each sound is belongs to its library.
    /// </summary>
    public sealed class AudioService : MonoBehaviour
    {
        // With the fuses that can burn at once and the ambience, as many as Unity mixes.
        private const int MaxVoices = 22;
        // Two of the same this close together are heard as a single louder one.
        private const float SameInstant = 0.02f;
        // To go through a door.
        private const float RoomSeconds = 0.35f;
        // Between the clicks that let a slider be set by ear.
        private const float SampleSeconds = 0.15f;

        [SerializeField] private PoolService pool;
        [SerializeField] private AudioSource sourcePrefab;
        [SerializeField, Tooltip("For what carries far.")] private AudioSource farSourcePrefab;
        [SerializeField] private SoundLibrarySO library;
        [SerializeField, Tooltip("Where the player hears from.")] private Transform ears;

        [Header("Inside and outside")]
        [SerializeField, Tooltip("In world space.")] private Bounds[] rooms = { };
        [SerializeField] private AudioMixerGroup indoors;
        [SerializeField] private AudioMixerGroup outdoors;
        [SerializeField, Tooltip("The mix while the player is outside.")] private AudioMixerSnapshot outsideMix;
        [SerializeField] private AudioMixerSnapshot insideMix;

        // From the oldest to the newest.
        private readonly List<Voice> _voices = new(MaxVoices);
        private readonly List<Voice> _loops = new();
        // Which version of each sound was the last one, by SoundId.
        private int[] _last;
        private float _effectsGain = 1f;
        private float _sampledAt;
        private bool _isInside;

        private readonly struct Voice
        {
            public readonly SoundId Sound;
            public readonly AudioSource Source;
            /// <summary>Which pool it goes back to.</summary>
            public readonly AudioSource Prefab;
            /// <summary>Before what the player chose in the settings.</summary>
            public readonly float Volume;
            public readonly float StartedAt, EndsAt;

            public Voice(SoundId sound, AudioSource source, AudioSource prefab, float volume, float startedAt, float endsAt) =>
                (Sound, Source, Prefab, Volume, StartedAt, EndsAt) = (sound, source, prefab, volume, startedAt, endsAt);
        }

        /// <summary>One-shots being heard right now.</summary>
        public int VoiceCount => _voices.Count;

        /// <summary>Whether the player is in one of the rooms, where the yard is heard through the walls.</summary>
        public bool IsInside => _isInside;

        private void Awake()
        {
            AudioListener.volume = VolumeSettings.GainOf(VolumeChannel.Master);
            _effectsGain = VolumeSettings.GainOf(VolumeChannel.Effects);
            _last = new int[library.Count];
            System.Array.Fill(_last, -1);
        }

        // The mixer does not take orders any earlier.
        private void Start() => Enter(IsInRoom(ears.position), 0f);

        private void OnEnable() => EventBus.Subscribe<VolumeChanged>(OnVolumeChanged);

        private void OnDisable() => EventBus.Unsubscribe<VolumeChanged>(OnVolumeChanged);

        private void Update()
        {
            var isInside = IsInRoom(ears.position);
            if (isInside != _isInside) Enter(isInside, RoomSeconds);
            for (var i = _voices.Count - 1; i >= 0; i--)
                if (Time.unscaledTime >= _voices[i].EndsAt) Free(i);
        }

        /// <summary>The first version of a sound.</summary>
        public AudioClip ClipOf(SoundId sound) => library.SoundOf(sound).Clips[0];

        /// <summary>In seconds, give or take its change of pitch.</summary>
        public float LengthOf(SoundId sound) => ClipOf(sound).length;

        /// <param name="pitch">Below 1, deeper and longer.</param>
        public void PlayOnce(SoundId sound, Vector3 position, float volume = 1f, float pitch = 1f) => PlayOnce(sound, position, volume, pitch, 1f);

        /// <summary>For what happens in the player's head, not in some place: rewards and refusals.</summary>
        public void PlayFlat(SoundId sound, float volume = 1f) => PlayOnce(sound, ears.position, volume, 1f, 0f);

        /// <summary>The caller owns the source until it hands it back with <see cref="StopLoop"/>.</summary>
        public AudioSource PlayLoop(SoundId sound, Vector3 position, float volume = 1f) => Hold(sound, position, volume, true);

        /// <summary>Like a loop, to move it or change its volume on the way, but it is only heard once. It also has to be handed back.</summary>
        public AudioSource PlayHeld(SoundId sound, Vector3 position, float volume = 1f) => Hold(sound, position, volume, false);

        /// <param name="source">One that has not been handed back yet.</param>
        public void SetVolume(AudioSource source, float volume)
        {
            for (var i = 0; i < _loops.Count; i++)
            {
                var loop = _loops[i];
                if (!ReferenceEquals(loop.Source, source)) continue;
                volume *= library.SoundOf(loop.Sound).Volume;
                _loops[i] = new Voice(loop.Sound, source, loop.Prefab, volume, loop.StartedAt, loop.EndsAt);
                source.volume = volume * _effectsGain;
                return;
            }
        }

        public void StopLoop(AudioSource source)
        {
            for (var i = _loops.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(_loops[i].Source, source)) continue;
                source.Stop();
                pool.Release(_loops[i].Prefab, source);
                _loops.RemoveAt(i);
            }
        }

        private AudioSource Hold(SoundId id, Vector3 position, float volume, bool isLoop)
        {
            var sound = library.SoundOf(id);
            volume *= sound.Volume;
            var source = Play(id, sound, position, volume, 1f, 1f, isLoop);
            _loops.Add(new Voice(id, source, PrefabOf(sound), volume, Time.unscaledTime, float.MaxValue));
            return source;
        }

        private void PlayOnce(SoundId id, Vector3 position, float volume, float pitch, float spatialBlend)
        {
            var sound = library.SoundOf(id);
            if (!MakeRoom(id, sound.MaxVoices)) return;
            volume *= sound.Volume * Random.Range(1f - sound.VolumeSpread, 1f);
            var source = Play(id, sound, position, volume, pitch, spatialBlend, false);
            // Unscaled because audio ignores the time scale.
            _voices.Add(new Voice(id, source, PrefabOf(sound), volume, Time.unscaledTime, Time.unscaledTime + source.clip.length / source.pitch));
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
            var voice = _voices[index];
            _voices.RemoveAt(index);
            voice.Source.Stop();
            pool.Release(voice.Prefab, voice.Source);
        }

        private AudioSource PrefabOf(SoundLibrarySO.Sound sound) => sound.Reach > 0f ? farSourcePrefab : sourcePrefab;

        private AudioSource Play(SoundId id, SoundLibrarySO.Sound sound, Vector3 position, float volume, float pitch, float spatialBlend, bool isLoop)
        {
            var source = pool.Get(PrefabOf(sound));
            source.transform.position = position;
            source.clip = sound.Clips[NextVersion(id, sound.Clips.Count)];
            source.volume = volume * _effectsGain;
            source.pitch = pitch * Random.Range(1f - sound.PitchSpread, 1f + sound.PitchSpread);
            source.spatialBlend = spatialBlend;
            if (sound.Reach > 0f) source.minDistance = sound.Reach;
            // What sounds in the player's head never goes through a wall.
            source.outputAudioMixerGroup = spatialBlend > 0f && !IsInRoom(position) ? outdoors : indoors;
            source.loop = isLoop;
            source.Play();
            return source;
        }

        // Any but the last one.
        private int NextVersion(SoundId sound, int count)
        {
            var last = _last[(int)sound];
            var next = count > 1 && last >= 0 ? (last + Random.Range(1, count)) % count : Random.Range(0, count);
            _last[(int)sound] = next;
            return next;
        }

        private bool IsInRoom(Vector3 position)
        {
            foreach (var room in rooms)
                if (room.Contains(position)) return true;
            return false;
        }

        private void Enter(bool isInside, float seconds)
        {
            _isInside = isInside;
            (isInside ? insideMix : outsideMix).TransitionTo(seconds);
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
