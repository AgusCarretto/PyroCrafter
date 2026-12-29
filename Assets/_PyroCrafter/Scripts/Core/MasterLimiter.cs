using UnityEngine;

namespace PyroCrafter.Core
{
    /// <summary>
    /// Goes with the ears, after everything has been mixed: when several explosions pile up it turns them down together
    /// instead of letting them clip.
    /// </summary>
    [RequireComponent(typeof(AudioListener))]
    public sealed class MasterLimiter : MonoBehaviour
    {
        public const float Ceiling = 0.95f;
        private const float ReleaseSeconds = 0.18f;

        private float _level;
        private float _release;

        private void Awake() => _release = ReleasePerSample(AudioSettings.outputSampleRate);

        // On the audio thread: only arithmetic here.
        private void OnAudioFilterRead(float[] data, int channels) => Process(data, channels, _release, ref _level);

        public static float ReleasePerSample(int sampleRate) => 1f - Mathf.Exp(-1f / (ReleaseSeconds * sampleRate));

        /// <param name="level">Loudest it has been lately. Kept from one block to the next.</param>
        public static void Process(float[] data, int channels, float release, ref float level)
        {
            for (var i = 0; i + channels <= data.Length; i += channels)
            {
                var loudest = 0f;
                for (var channel = 0; channel < channels; channel++) loudest = Mathf.Max(loudest, Mathf.Abs(data[i + channel]));
                level = loudest > level ? loudest : level + (loudest - level) * release;
                if (level <= Ceiling) continue;
                var gain = Ceiling / level;
                for (var channel = 0; channel < channels; channel++) data[i + channel] *= gain;
            }
        }
    }
}
