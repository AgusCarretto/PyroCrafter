using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// Draws the textures of the game in code: surfaces that repeat every tile, and the shapes of the interface.
    /// Always the same pixels, and only when the file is missing, so one painted by hand is never lost.
    /// </summary>
    internal static class ArtTextures
    {
        private const string Folder = "Assets/_PyroCrafter/Art/Textures";
        private const int SurfaceSize = 256;
        private const int ShapeSize = 128;

        /// <summary>One point of a surface: a tint for the colour of the material, and how high it stands out.</summary>
        private readonly struct Texel
        {
            public readonly Color Tint;
            public readonly float Height;

            public Texel(Color tint, float height) => (Tint, Height) = (tint, height);
            public Texel(float shade, float height) : this(new Color(shade, shade, shade), height) { }
        }

        public static Texture2D Surface(string name) => LoadSurface(name).Color;

        public static (Texture2D Color, Texture2D Normal) LoadSurface(string name)
        {
            var colorPath = $"{Folder}/{name}.png";
            var normalPath = $"{Folder}/{name}Normal.png";
            if (!File.Exists(colorPath) || !File.Exists(normalPath))
            {
                var texels = Draw(PatternOf(name));
                Save(colorPath, SurfaceSize, (x, y) => texels[x, y].Tint);
                Save(normalPath, SurfaceSize, (x, y) => NormalAt(texels, x, y));
                Import(colorPath, importer => importer.anisoLevel = 8);
                Import(normalPath, importer =>
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.anisoLevel = 8;
                });
            }

            return (AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath), AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
        }

        /// <summary>A white spot that fades towards its edge, for glows, haze and scorch marks.</summary>
        public static Texture2D SoftSpot(string name, bool isRagged)
        {
            var path = $"{Folder}/{name}.png";
            if (!File.Exists(path))
            {
                Save(path, ShapeSize, (x, y) =>
                {
                    var point = new Vector2(x + 0.5f, y + 0.5f) / ShapeSize - Vector2.one * 0.5f;
                    var distance = point.magnitude * 2f;
                    if (isRagged) distance += (Fbm(x / (float)ShapeSize, y / (float)ShapeSize, 5, 71) - 0.5f) * 0.7f;
                    var alpha = Mathf.SmoothStep(1f, 0f, distance);
                    return new Color(1f, 1f, 1f, isRagged ? alpha : alpha * alpha);
                });
                Import(path, importer =>
                {
                    importer.alphaIsTransparency = true;
                    importer.wrapMode = TextureWrapMode.Clamp;
                });
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <param name="border">Pixels of each side that do not stretch.</param>
        /// <param name="alphaAt">Coverage of a point, from (0, 0) at the bottom left to (1, 1).</param>
        public static Sprite Shape(string name, int border, Func<Vector2, float> alphaAt)
        {
            var path = $"{Folder}/{name}.png";
            if (!File.Exists(path))
            {
                Save(path, ShapeSize, (x, y) =>
                {
                    // Sixteen samples per pixel give a smooth edge whatever the shape.
                    var alpha = 0f;
                    for (var i = 0; i < 16; i++)
                        alpha += alphaAt(new Vector2(x + (i % 4 + 0.5f) / 4f, y + (i / 4 + 0.5f) / 4f) / ShapeSize);
                    return new Color(1f, 1f, 1f, alpha / 16f);
                });
                Import(path, importer =>
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    // Drawn at twice the size it is used, for screens above 1080p.
                    importer.spritePixelsPerUnit = 200f;
                    importer.spriteBorder = Vector4.one * border;
                    importer.alphaIsTransparency = true;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                });
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Func<float, float, Texel> PatternOf(string name) => name switch
        {
            "Planks" => Planks,
            "WoodGrain" => WoodGrain,
            "Plaster" => Plaster,
            "Tiles" => Tiles,
            "Asphalt" => Asphalt,
            "Grass" => Grass,
            "Dirt" => Dirt,
            "Concrete" => Concrete,
            "Cardboard" => Cardboard,
            "Fabric" => Fabric,
            "Shingles" => Shingles,
            "Siding" => Siding,
            "Bricks" => Bricks,
            "Pegboard" => Pegboard,
            "PaperWrap" => PaperWrap,
            "Crimp" => Crimp,
            "BandPrint" => BandPrint,
            "SpiralPrint" => SpiralPrint,
            "Cord" => Cord,
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null)
        };

        // Five boards per tile, each with its own tone and its own joint.
        private static Texel Planks(float u, float v)
        {
            const int boards = 5;
            var board = Mathf.FloorToInt(v * boards);
            var across = v * boards - board;
            var along = Mathf.Repeat(u + Hash(board, 3, 11), 1f);
            var seam = Mathf.Min(Mathf.Min(across, 1f - across) / 0.03f, Mathf.Min(along, 1f - along) / 0.005f);
            var grain = Grain(u, v, board * 7);
            var isSeam = Mathf.Clamp01(seam);
            return new Texel(Mathf.Lerp(0.42f, Mathf.Lerp(0.78f, 1f, Hash(board, 9, 5)) * Mathf.Lerp(0.84f, 1f, grain), isSeam),
                isSeam * 0.8f + grain * 0.2f);
        }

        private static Texel WoodGrain(float u, float v)
        {
            var grain = Grain(u, v, 40);
            return new Texel(Mathf.Lerp(0.78f, 1f, grain), grain * 0.35f);
        }

        private static float Grain(float u, float v, int seed)
        {
            var bend = Fbm(u, v, 2, seed) * 0.12f;
            var streaks = Noise(u, v + bend, 3, 48, seed + 1) * 0.55f + Noise(u, v + bend, 6, 96, seed + 2) * 0.25f;
            return Mathf.Clamp01(streaks + 0.2f * (0.5f + 0.5f * Mathf.Sin((v + bend) * Mathf.PI * 2f * 9f)));
        }

        private static Texel Plaster(float u, float v)
        {
            var lumps = Fbm(u, v, 12, 21);
            return new Texel(Mathf.Lerp(0.92f, 1f, Fbm(u, v, 3, 20)), lumps * 0.5f);
        }

        // Paving slabs of half a tile.
        private static Texel Tiles(float u, float v)
        {
            const int count = 2;
            int column = Mathf.FloorToInt(u * count), row = Mathf.FloorToInt(v * count);
            float x = u * count - column, y = v * count - row;
            var edge = Mathf.Min(Mathf.Min(x, 1f - x), Mathf.Min(y, 1f - y));
            var slab = Mathf.SmoothStep(0f, 1f, edge / 0.025f);
            var speckle = Noise(u, v, 128, 128, 31);
            var tone = Mathf.Lerp(0.86f, 1f, Hash(column, row, 30)) * Mathf.Lerp(0.93f, 1f, speckle) * Mathf.Lerp(0.95f, 1f, Fbm(u, v, 4, 32));
            return new Texel(Mathf.Lerp(0.6f, tone, slab), slab * 0.8f + speckle * 0.06f);
        }

        private static Texel Asphalt(float u, float v)
        {
            var stones = Noise(u, v, 96, 96, 41) * 0.6f + Noise(u, v, 128, 128, 42) * 0.4f;
            return new Texel(Mathf.Lerp(0.72f, 1f, stones) * Mathf.Lerp(0.88f, 1f, Fbm(u, v, 3, 43)), stones * 0.4f);
        }

        private static Texel Grass(float u, float v)
        {
            var patches = Fbm(u, v, 4, 51);
            var blades = Noise(u, v, 96, 48, 52) * 0.6f + Noise(u, v, 48, 96, 53) * 0.4f;
            var shade = Mathf.Lerp(0.72f, 1f, blades) * Mathf.Lerp(0.86f, 1f, patches);
            return new Texel(new Color(shade * Mathf.Lerp(0.88f, 1f, patches), shade, shade * 0.9f), blades * 0.6f);
        }

        private static Texel Dirt(float u, float v)
        {
            var ground = Fbm(u, v, 6, 61);
            var grit = Noise(u, v, 96, 96, 62);
            return new Texel(Mathf.Lerp(0.76f, 0.95f, ground) + grit * 0.07f, ground * 0.6f + grit * 0.12f);
        }

        private static Texel Concrete(float u, float v)
        {
            var stain = Fbm(u, v, 4, 65);
            var grit = Noise(u, v, 128, 128, 66);
            return new Texel(Mathf.Lerp(0.84f, 0.98f, stain) * Mathf.Lerp(0.95f, 1f, grit), grit * 0.15f + stain * 0.15f);
        }

        private static Texel Cardboard(float u, float v)
        {
            var ridges = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 2f * 40f);
            var fibres = Noise(u, v, 32, 128, 75);
            return new Texel(0.9f + ridges * 0.04f + fibres * 0.06f, ridges * 0.12f);
        }

        private static Texel Fabric(float u, float v)
        {
            const float threads = Mathf.PI * 2f * 32f;
            var weave = 0.5f + 0.5f * Mathf.Sin(u * threads) * Mathf.Sin(v * threads);
            return new Texel(Mathf.Lerp(0.86f, 1f, weave) * Mathf.Lerp(0.94f, 1f, Fbm(u, v, 4, 81)), weave * 0.35f);
        }

        // Rows of tiles, each one half a tile to the side of the one below.
        private static Texel Shingles(float u, float v)
        {
            const int rows = 4, columns = 4;
            var row = Mathf.FloorToInt(v * rows);
            var y = v * rows - row;
            var shifted = Mathf.Repeat(u + row % 2 * 0.5f / columns, 1f) * columns;
            var column = Mathf.FloorToInt(shifted);
            var x = shifted - column;
            var gap = Mathf.Clamp01(Mathf.Min(x, 1f - x) / 0.04f);
            // Thicker towards the lower edge, which rests on the row below.
            var slope = 1f - y;
            var lip = Mathf.Clamp01(y / 0.06f);
            return new Texel(Mathf.Lerp(0.55f, Mathf.Lerp(0.8f, 1f, Hash(column, row, 91)), gap * lip) * Mathf.Lerp(0.9f, 1f, slope),
                gap * lip * (0.4f + slope * 0.6f));
        }

        // Boards that overlap, each one a little out from under the one above.
        private static Texel Siding(float u, float v)
        {
            const int boards = 6;
            var board = Mathf.FloorToInt(v * boards);
            var y = v * boards - board;
            var grain = Grain(u, v, 140 + board * 5);
            var lip = Mathf.Clamp01(y / 0.07f);
            return new Texel(Mathf.Lerp(0.62f, Mathf.Lerp(0.94f, 1f, grain), lip) * Mathf.Lerp(0.95f, 1f, Hash(board, 4, 141)), lip * (1f - y * 0.55f) * 0.9f + grain * 0.08f);
        }

        private static Texel Bricks(float u, float v)
        {
            const int rows = 10, columns = 4;
            var row = Mathf.FloorToInt(v * rows);
            var shifted = Mathf.Repeat(u + row % 2 * 0.5f / columns, 1f) * columns;
            var column = Mathf.FloorToInt(shifted);
            float x = shifted - column, y = v * rows - row;
            var edge = Mathf.Min(Mathf.Min(x, 1f - x) * rows / columns, Mathf.Min(y, 1f - y));
            var brick = Mathf.SmoothStep(0f, 1f, (edge - 0.05f) / 0.07f);
            var grit = Noise(u, v, 96, 96, 161);
            var tone = Mathf.Lerp(0.78f, 1f, Hash(column, row, 160)) * Mathf.Lerp(0.93f, 1f, grit);
            return new Texel(Color.Lerp(new Color(0.94f, 0.96f, 1f) * 0.9f, new Color(tone, tone, tone), brick), brick * 0.8f + grit * 0.1f);
        }

        // Six holes across a tile.
        private static Texel Pegboard(float u, float v)
        {
            float x = Mathf.Repeat(u * 6f, 1f) - 0.5f, y = Mathf.Repeat(v * 6f, 1f) - 0.5f;
            var solid = Mathf.SmoothStep(0f, 1f, (Mathf.Sqrt(x * x + y * y) - 0.12f) / 0.06f);
            return new Texel(Mathf.Lerp(0.3f, Mathf.Lerp(0.93f, 1f, Fbm(u, v, 8, 151)), solid), solid);
        }

        // The next ones go around a tube once: u around it and v from the bottom to the top.

        // The edge of the sheet runs up the tube in a spiral.
        private static Texel PaperWrap(float u, float v)
        {
            var turn = Mathf.Repeat(u + v * 1f, 1f);
            var edge = Mathf.Clamp01(Mathf.Min(turn, 1f - turn) / 0.012f);
            var fibres = Noise(u, v, 24, 96, 171);
            return new Texel(Mathf.Lerp(0.72f, Mathf.Lerp(0.93f, 1f, fibres), edge), Mathf.Lerp(0f, 0.55f + turn * 0.25f, edge) + fibres * 0.05f);
        }

        // Cardboard folded over itself: eighteen pleats.
        private static Texel Crimp(float u, float v)
        {
            var fold = Mathf.Repeat(u * 18f, 1f);
            var crease = Mathf.Clamp01(fold / 0.18f);
            return new Texel(Mathf.Lerp(0.66f, 1f, crease) * Mathf.Lerp(0.92f, 1f, Noise(u, v, 48, 48, 175)), crease * (1f - fold * 0.5f));
        }

        // Two thin lines and a row of diamonds between them.
        private static Texel BandPrint(float u, float v)
        {
            var ink = new Color(0.5f, 0.16f, 0.16f);
            var line = Mathf.Min(Mathf.Abs(v - 0.13f), Mathf.Abs(v - 0.87f));
            var diamond = Mathf.Abs(Mathf.Repeat(u * 9f, 1f) - 0.5f) / 0.34f + Mathf.Abs(v - 0.5f) / 0.23f;
            var printed = Mathf.Max(1f - Mathf.SmoothStep(0f, 1f, (line - 0.035f) / 0.02f), 1f - Mathf.SmoothStep(0f, 1f, (diamond - 0.92f) / 0.1f));
            return new Texel(Color.Lerp(Color.white, ink, printed), 0.5f);
        }

        // Three wide stripes that climb around it, with a thin one next to each.
        private static Texel SpiralPrint(float u, float v)
        {
            var turn = Mathf.Repeat(u * 2f + v * 3f, 1f);
            var blue = new Color(0.2f, 0.38f, 0.7f);
            var cream = new Color(0.98f, 0.95f, 0.88f);
            var gold = new Color(0.95f, 0.72f, 0.26f);
            var color = Color.Lerp(blue, cream, Step(turn, 0.6f) * (1f - Step(turn, 0.985f)));
            color = Color.Lerp(color, gold, Step(turn, 0.75f) * (1f - Step(turn, 0.83f)));
            return new Texel(color, 0.5f + Noise(u, v, 32, 64, 181) * 0.06f);

            static float Step(float value, float from) => Mathf.SmoothStep(0f, 1f, (value - from) / 0.015f);
        }

        // Two threads twisted together.
        private static Texel Cord(float u, float v)
        {
            var twist = Mathf.Abs(Mathf.Sin((u * 2f + v * 7f) * Mathf.PI));
            return new Texel(Mathf.Lerp(0.55f, 1f, Mathf.Sqrt(twist)), Mathf.Sqrt(twist));
        }

        private static Texel[,] Draw(Func<float, float, Texel> pattern)
        {
            var texels = new Texel[SurfaceSize, SurfaceSize];
            for (var y = 0; y < SurfaceSize; y++)
            for (var x = 0; x < SurfaceSize; x++)
                texels[x, y] = pattern((x + 0.5f) / SurfaceSize, (y + 0.5f) / SurfaceSize);
            return texels;
        }

        private static Color NormalAt(Texel[,] texels, int x, int y)
        {
            const float strength = 2.5f;
            float At(int dx, int dy) => texels[(x + dx + SurfaceSize) % SurfaceSize, (y + dy + SurfaceSize) % SurfaceSize].Height;
            var normal = new Vector3((At(-1, 0) - At(1, 0)) * strength, (At(0, -1) - At(0, 1)) * strength, 1f).normalized;
            return new Color(normal.x * 0.5f + 0.5f, normal.y * 0.5f + 0.5f, normal.z * 0.5f + 0.5f);
        }

        private static float Fbm(float u, float v, int period, int seed) =>
            Noise(u, v, period, period, seed) * 0.55f + Noise(u, v, period * 2, period * 2, seed + 100) * 0.3f
            + Noise(u, v, period * 4, period * 4, seed + 200) * 0.15f;

        // Smooth random values that come back to the start after a whole number of cells, so the tile has no seams.
        private static float Noise(float u, float v, int periodU, int periodV, int seed)
        {
            float x = Mathf.Repeat(u, 1f) * periodU, y = Mathf.Repeat(v, 1f) * periodV;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = Mathf.SmoothStep(0f, 1f, x - x0), fy = Mathf.SmoothStep(0f, 1f, y - y0);
            float Cell(int dx, int dy) => Hash((x0 + dx) % periodU, (y0 + dy) % periodV, seed);
            return Mathf.Lerp(Mathf.Lerp(Cell(0, 0), Cell(1, 0), fx), Mathf.Lerp(Cell(0, 1), Cell(1, 1), fx), fy);
        }

        // Not UnityEngine.Random: the same place must always give the same value.
        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                var hash = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                hash = (hash ^ (hash >> 13)) * 1274126177u;
                return ((hash ^ (hash >> 16)) & 0xFFFF) / 65535f;
            }
        }

        private static void Save(string path, int size, Func<int, int, Color> colorAt)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                pixels[y * size + x] = colorAt(x, y);
            texture.SetPixels(pixels);
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
        }

        private static void Import(string path, Action<TextureImporter> configure)
        {
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            configure(importer);
            importer.SaveAndReimport();
        }
    }
}
