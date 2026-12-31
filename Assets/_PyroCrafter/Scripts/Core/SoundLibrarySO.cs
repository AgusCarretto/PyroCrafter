using System;
using System.Collections.Generic;
using UnityEngine;

namespace PyroCrafter.Core
{
    /// <summary>
    /// Which files are behind each sound, how loud it is, how far it carries and how much of it can be heard at once.
    /// This is the place to set them by ear: it can be changed while playing, and it stays.
    /// </summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Sound Library")]
    public sealed class SoundLibrarySO : ScriptableObject
    {
        [Serializable]
        public sealed class Sound
        {
            [SerializeField, HideInInspector] private string name;
            [SerializeField, Tooltip("One of these is chosen each time.")] private AudioClip[] clips = { };
            [SerializeField, Range(0f, 1f), Tooltip("On top of what each use of it asks for.")] private float volume = 1f;
            [SerializeField, Min(1), Tooltip("Of this sound at the same time.")] private int maxVoices = 4;
            [SerializeField, Range(0f, 0.3f), Tooltip("How far from its own pitch it may go.")] private float pitchSpread = 0.06f;
            [SerializeField, Range(0f, 0.3f), Tooltip("How much quieter it may be.")] private float volumeSpread;
            [SerializeField, Min(0f), Tooltip("Metres at which it starts to fade, like a real explosion: heard from anywhere. At 0, it is one of those only heard close by.")]
            private float reach;

            public IReadOnlyList<AudioClip> Clips => clips;
            public float Volume => volume;
            public int MaxVoices => maxVoices;
            public float PitchSpread => pitchSpread;
            public float VolumeSpread => volumeSpread;
            public float Reach => reach;
        }

        [SerializeField, HideInInspector] private int version;
        [SerializeField, Tooltip("In the order of SoundId.")] private Sound[] sounds = { };

        public int Count => sounds.Length;

        public Sound SoundOf(SoundId sound) => sounds[(int)sound];
    }
}
