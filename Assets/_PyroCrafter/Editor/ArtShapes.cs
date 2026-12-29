using System;
using UnityEngine;

namespace PyroCrafter.Editor
{
    /// <summary>The white shapes the interface is made of. Each image gives them its own colour.</summary>
    internal static class ArtShapes
    {
        // In pixels of the sprite, which is drawn at half that size.
        private const int Border = 40;
        private const float Radius = 32f / 128f;
        private const float OutlineWidth = 4f / 128f;

        private static readonly Vector2 Middle = new(0.5f, 0.5f);

        /// <summary>Corners of 16 units. Their size is changed with the pixels per unit of each image.</summary>
        public static Sprite Round => ArtTextures.Shape("UiRound", Border, p => Rounded(p, Vector2.zero, Vector2.one, Radius));

        public static Sprite Outline => ArtTextures.Shape("UiOutline", Border, p =>
            Rounded(p, Vector2.zero, Vector2.one, Radius)
            - Rounded(p, Vector2.one * OutlineWidth, Vector2.one * (1f - OutlineWidth), Radius - OutlineWidth));

        public static Sprite Dot => ArtTextures.Shape("UiDot", 0, p => Circle(p, Middle, 0.48f));

        public static Sprite Icon(string name) => ArtTextures.Shape($"Icon{name}", 0, name switch
        {
            "Star" => Star,
            "Bell" => Bell,
            "Sun" => Sun,
            "Moon" => p => Circle(p, new Vector2(0.46f, 0.5f), 0.4f) * (1f - Circle(p, new Vector2(0.64f, 0.6f), 0.34f)),
            "Lock" => Lock,
            "Check" => p => Mathf.Max(Stroke(p, new Vector2(0.16f, 0.5f), new Vector2(0.4f, 0.25f), 0.075f),
                Stroke(p, new Vector2(0.4f, 0.25f), new Vector2(0.84f, 0.76f), 0.075f)),
            "Coin" => p => Circle(p, Middle, 0.46f) - Circle(p, Middle, 0.37f) + Circle(p, Middle, 0.3f)
                - Rounded(p, new Vector2(0.45f, 0.32f), new Vector2(0.55f, 0.68f), 0.04f),
            "Soon" => p => Circle(p, new Vector2(0.18f, 0.5f), 0.11f) + Circle(p, Middle, 0.11f) + Circle(p, new Vector2(0.82f, 0.5f), 0.11f),
            "Parcel" => p => Rounded(p, new Vector2(0.1f, 0.12f), new Vector2(0.9f, 0.88f), 0.08f)
                - Rounded(p, new Vector2(0.44f, 0.5f), new Vector2(0.56f, 0.88f), 0.01f)
                - Rounded(p, new Vector2(0.1f, 0.64f), new Vector2(0.44f, 0.68f), 0.01f)
                - Rounded(p, new Vector2(0.56f, 0.64f), new Vector2(0.9f, 0.68f), 0.01f),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null)
        });

        private static float Star(Vector2 point)
        {
            const float outer = 0.48f, inner = 0.21f, half = Mathf.PI / 5f;
            var at = point - new Vector2(0.5f, 0.47f);
            // Folded onto half a ray: 0 at its tip and "half" at the notch beside it.
            var angle = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(at.x, at.y) + half, half * 2f) - half);
            var folded = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * at.magnitude;
            var tip = new Vector2(outer, 0f);
            var edge = new Vector2(Mathf.Cos(half), Mathf.Sin(half)) * inner - tip;
            return edge.x * (folded.y - tip.y) - edge.y * (folded.x - tip.x) > 0f ? 1f : 0f;
        }

        private static float Bell(Vector2 point)
        {
            // Straight at the top and open at the mouth.
            var width = point.y > 0.56f ? 0f : Mathf.Lerp(0.36f, 0.26f, Mathf.Sqrt(Mathf.Clamp01((point.y - 0.26f) / 0.2f)));
            var body = point.y is > 0.26f and < 0.57f && Mathf.Abs(point.x - 0.5f) < width ? 1f : 0f;
            return Mathf.Max(Mathf.Max(body, Circle(point, new Vector2(0.5f, 0.56f), 0.26f) * (point.y > 0.55f ? 1f : 0f)),
                Mathf.Max(Circle(point, new Vector2(0.5f, 0.86f), 0.07f), Circle(point, new Vector2(0.5f, 0.17f), 0.085f)));
        }

        private static float Sun(Vector2 point)
        {
            var at = point - Middle;
            var ray = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(at.y, at.x) / (Mathf.PI * 2f) * 8f + 0.5f, 1f) - 0.5f) * at.magnitude;
            return at.magnitude < 0.23f || (at.magnitude is > 0.32f and < 0.47f && ray < 0.045f) ? 1f : 0f;
        }

        private static float Lock(Vector2 point)
        {
            var center = new Vector2(0.5f, 0.6f);
            var ring = Circle(point, center, 0.27f) - Circle(point, center, 0.17f);
            var body = Rounded(point, new Vector2(0.18f, 0.08f), new Vector2(0.82f, 0.56f), 0.07f);
            return Mathf.Max(point.y > 0.55f ? ring : 0f, body - Circle(point, new Vector2(0.5f, 0.32f), 0.07f));
        }

        private static float Circle(Vector2 point, Vector2 center, float radius) => (point - center).sqrMagnitude < radius * radius ? 1f : 0f;

        private static float Rounded(Vector2 point, Vector2 min, Vector2 max, float radius)
        {
            var center = (min + max) / 2f;
            var beyond = new Vector2(Mathf.Abs(point.x - center.x), Mathf.Abs(point.y - center.y)) - (max - min) / 2f + Vector2.one * radius;
            return Vector2.Max(beyond, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(beyond.x, beyond.y), 0f) <= radius ? 1f : 0f;
        }

        private static float Stroke(Vector2 point, Vector2 from, Vector2 to, float radius)
        {
            var along = Mathf.Clamp01(Vector2.Dot(point - from, to - from) / (to - from).sqrMagnitude);
            return Circle(point, Vector2.Lerp(from, to, along), radius);
        }
    }
}
