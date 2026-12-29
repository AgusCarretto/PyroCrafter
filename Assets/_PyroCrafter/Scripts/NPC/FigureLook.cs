using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PyroCrafter.NPC
{
    /// <summary>Dresses a figure differently every time, so the same neighbour does not seem to come back all day.</summary>
    public sealed class FigureLook : MonoBehaviour
    {
        [Serializable]
        private struct Part
        {
            public Renderer[] renderers;
            [Tooltip("One of these is chosen each time.")] public Material[] options;
        }

        /// <summary>Things that cannot go together: hair styles, or what hangs from the shoulders.</summary>
        [Serializable]
        private struct Extra
        {
            [Range(0f, 1f), Tooltip("Of having any of them.")] public float chance;
            public GameObject[] options;
        }

        [SerializeField, Tooltip("Clothes, hair and skin, each with its own options.")] private Part[] parts = Array.Empty<Part>();
        [SerializeField, Tooltip("At most one of each group is seen.")] private Extra[] extras = Array.Empty<Extra>();
        [SerializeField, Tooltip("Shortest and tallest, against the usual height.")] private Vector2 height = new(0.94f, 1.04f);

        // Also for the first one, which would otherwise have every hair style at once.
        private void Awake() => Change();

        public void Change()
        {
            foreach (var part in parts)
            {
                if (part.options.Length == 0) continue;
                var material = part.options[Random.Range(0, part.options.Length)];
                foreach (var target in part.renderers) target.sharedMaterial = material;
            }

            foreach (var extra in extras)
            {
                var chosen = Random.value <= extra.chance ? Random.Range(0, extra.options.Length) : -1;
                for (var i = 0; i < extra.options.Length; i++) extra.options[i].SetActive(i == chosen);
            }

            transform.localScale = Vector3.one * Random.Range(height.x, height.y);
        }
    }
}
