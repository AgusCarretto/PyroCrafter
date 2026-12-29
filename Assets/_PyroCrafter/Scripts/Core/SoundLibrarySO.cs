using System;
using System.Collections.Generic;
using UnityEngine;

namespace PyroCrafter.Core
{
    /// <summary>Which files are behind each sound, and how much of it can be heard at once.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Sound Library")]
    public sealed class SoundLibrarySO : ScriptableObject
    {
        [Serializable]
        public sealed class Sound
        {
            [SerializeField, HideInInspector] private string name;
            [SerializeField, Tooltip("One of these is chosen each time.")] private AudioClip[] clips = { };
            [SerializeField, Min(1), Tooltip("Of this sound at the same time.")] private int maxVoices = 4;
            [SerializeField, Range(0f, 0.3f), Tooltip("How far from its own pitch it may go.")] private float pitchSpread = 0.06f;

            public IReadOnlyList<AudioClip> Clips => clips;
            public int MaxVoices => maxVoices;
            public float PitchSpread => pitchSpread;
        }

        [SerializeField, Tooltip("In the order of SoundId.")] private Sound[] sounds = { };

        public int Count => sounds.Length;

        public Sound SoundOf(SoundId sound) => sounds[(int)sound];
    }
}
