using System.Collections.Generic;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// A casing that shows what it has inside: it grows with every measure and takes the colours of its pigments.
    /// The finished firework and each step on its bench use the same one, so what is seen while making it is what comes out.
    /// Its origin is where it touches the ground.
    /// </summary>
    public abstract class FireworkShape : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField, Tooltip("Where it is filled, or where its sparks come out. It follows the edge as it grows.")] private Transform mouth;
        [SerializeField, Tooltip("What the player aims at, on a bench. A finished firework has its own.")] private BoxCollider aim;
        [SerializeField, Tooltip("Still being filled: without its lid, and only with what it has so far.")] private bool isOpen;

        private MaterialPropertyBlock _tint;

        /// <summary>In metres, as it was last shown.</summary>
        public float Height { get; private set; }
        /// <summary>From side to side.</summary>
        public float Width { get; private set; }
        /// <summary>Where the cord goes in, from its foot.</summary>
        public Vector3 FuseBase { get; private set; }
        public Transform Mouth => mouth;
        public abstract float MouthRadius { get; }

        protected bool IsOpen => isOpen;

        /// <param name="chambers">What is in each one, in the order they go off.</param>
        public void Show(IReadOnlyList<IReadOnlyList<ChemicalDose>> chambers)
        {
            (Width, Height, FuseBase) = Arrange(chambers, mouth);
            if (aim == null) return;
            aim.center = Vector3.up * (Height / 2f);
            aim.size = new Vector3(Width, Height, Width);
        }

        protected abstract (float Width, float Height, Vector3 FuseBase) Arrange(IReadOnlyList<IReadOnlyList<ChemicalDose>> chambers, Transform edge);

        /// <param name="color">Null leaves the one of its material.</param>
        protected void Paint(Renderer piece, Color? color)
        {
            _tint ??= new MaterialPropertyBlock();
            if (color is { } shade) _tint.SetColor(BaseColor, shade);
            piece.SetPropertyBlock(color.HasValue ? _tint : null);
        }

        /// <summary>The hue of something that glows, as strong as paint can be.</summary>
        protected static Color AsPaint(Color light)
        {
            var paint = light / light.maxColorComponent;
            paint.a = 1f;
            return paint;
        }

        protected static int CountOf(IReadOnlyList<ChemicalDose> doses)
        {
            var count = 0;
            for (var i = 0; i < doses.Count; i++) count += doses[i].Count;
            return count;
        }

        // Sideways only: everything along its length has a size of its own.
        protected static void Widen(Transform piece, float times) => piece.localScale = new Vector3(times, piece.localScale.y, times);
    }
}
