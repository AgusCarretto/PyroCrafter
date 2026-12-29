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

        [SerializeField, Tooltip("Clothes, hair and skin, each with its own options.")] private Part[] parts = Array.Empty<Part>();

        public void Change()
        {
            foreach (var part in parts)
            {
                if (part.options.Length == 0) continue;
                var material = part.options[Random.Range(0, part.options.Length)];
                foreach (var target in part.renderers) target.sharedMaterial = material;
            }
        }
    }
}
