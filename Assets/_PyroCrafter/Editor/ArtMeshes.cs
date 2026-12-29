using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// Solid shapes at their real size: edges that catch the light, and textures measured in metres, so a plank looks the same
    /// on a shelf and on a floor. All of them live in a single asset and are shared by every object of the same size.
    /// </summary>
    [NoAutoStaticsCleanup] // Forget() does it, at the start of every rebuild.
    internal static class ArtMeshes
    {
        private const string Path = "Assets/_PyroCrafter/Art/Meshes/Shapes.asset";

        private static Dictionary<string, Mesh> _known;

        /// <summary>Looks the asset up again. The Editor keeps statics between rebuilds.</summary>
        public static void Forget() => _known = null;

        /// <summary>A box with chamfered edges, centred on its origin.</summary>
        /// <param name="isSharp">Without chamfers, for pieces that meet others and must not show the joint.</param>
        public static Mesh Box(Vector3 size, bool isSharp = false)
        {
            var bevel = isSharp ? 0f : Mathf.Min(0.012f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.22f);
            return Find($"{(isSharp ? "Sharp Box" : "Box")} {Name(size)}", () =>
            {
                var shape = new Shape();
                var half = size / 2f;
                var corners = new Dictionary<(int Face, Vector3Int Corner), int>();
                for (var face = 0; face < 6; face++)
                {
                    var axis = face / 2;
                    var normal = Vector3.zero;
                    normal[axis] = face % 2 == 0 ? 1f : -1f;
                    // The texture runs along the longer side, like the grain of a board.
                    int along = (axis + 1) % 3, across = (axis + 2) % 3;
                    if (size[along] < size[across]) (along, across) = (across, along);
                    foreach (var a in new[] { -1, 1 })
                    foreach (var b in new[] { -1, 1 })
                    {
                        var corner = Vector3Int.zero;
                        corner[axis] = (int)normal[axis];
                        corner[along] = a;
                        corner[across] = b;
                        var point = Vector3.Scale(half, corner);
                        point[along] -= a * bevel;
                        point[across] -= b * bevel;
                        corners[(face, corner)] = shape.Vertex(point, normal, new Vector2(point[along], point[across]));
                    }
                }

                int At(int axis, Vector3Int corner) => corners[(axis * 2 + (corner[axis] > 0 ? 0 : 1), corner)];
                Vector3Int Corner(int axis, int value, int other, int otherValue, int last, int lastValue)
                {
                    var corner = Vector3Int.zero;
                    corner[axis] = value;
                    corner[other] = otherValue;
                    corner[last] = lastValue;
                    return corner;
                }

                for (var axis = 0; axis < 3; axis++)
                {
                    int b = (axis + 1) % 3, c = (axis + 2) % 3;
                    foreach (var side in new[] { -1, 1 })
                    {
                        shape.Quad(At(axis, Corner(axis, side, b, -1, c, -1)), At(axis, Corner(axis, side, b, 1, c, -1)),
                            At(axis, Corner(axis, side, b, 1, c, 1)), At(axis, Corner(axis, side, b, -1, c, 1)));
                        // The strip between this face and the next one, sharing their corners so the light turns smoothly.
                        foreach (var other in new[] { -1, 1 })
                            shape.Quad(At(axis, Corner(axis, side, b, other, c, -1)), At(axis, Corner(axis, side, b, other, c, 1)),
                                At(b, Corner(axis, side, b, other, c, 1)), At(b, Corner(axis, side, b, other, c, -1)));
                    }
                }

                foreach (var x in new[] { -1, 1 })
                foreach (var y in new[] { -1, 1 })
                foreach (var z in new[] { -1, 1 })
                {
                    var corner = new Vector3Int(x, y, z);
                    shape.Triangle(At(0, corner), At(1, corner), At(2, corner));
                }

                return shape;
            });
        }

        /// <summary>A gable: a triangle standing on its base, with the ridge along X. Its origin is the middle of the base.</summary>
        public static Mesh Gable(Vector3 size) => Find($"Gable {Name(size)}", () =>
        {
            var shape = new Shape();
            float x = size.x / 2f, y = size.y, z = size.z / 2f;
            foreach (var side in new[] { -1f, 1f })
            {
                var normal = new Vector3(side, 0f, 0f);
                shape.Triangle(shape.Vertex(new Vector3(side * x, 0f, -z), normal, new Vector2(-z, 0f)),
                    shape.Vertex(new Vector3(side * x, 0f, z), normal, new Vector2(z, 0f)),
                    shape.Vertex(new Vector3(side * x, y, 0f), normal, new Vector2(0f, y)));
                var slope = new Vector3(0f, z, side * y).normalized;
                var length = new Vector2(y, z).magnitude;
                shape.Quad(shape.Vertex(new Vector3(-x, 0f, side * z), slope, new Vector2(-x, 0f)),
                    shape.Vertex(new Vector3(x, 0f, side * z), slope, new Vector2(x, 0f)),
                    shape.Vertex(new Vector3(x, y, 0f), slope, new Vector2(x, length)),
                    shape.Vertex(new Vector3(-x, y, 0f), slope, new Vector2(-x, length)));
            }

            return shape;
        });

        /// <summary>A round post that may narrow towards the top. Its origin is the middle of the base.</summary>
        public static Mesh Cone(float bottom, float top, float height, int sides = 16) => Find($"Cone {Name(new Vector3(bottom, top, height))} {sides}", () =>
        {
            var shape = new Shape();
            var lean = (bottom - top) / height;
            for (var i = 0; i < sides; i++)
            {
                Vector3 Around(int index)
                {
                    var angle = index * Mathf.PI * 2f / sides;
                    return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                }

                Vector3 from = Around(i), to = Around(i + 1);
                Vector3 up = Vector3.up * height, tilt = Vector3.up * lean;
                float u = i / (float)sides * bottom * Mathf.PI * 2f, step = bottom * Mathf.PI * 2f / sides;
                shape.Quad(shape.Vertex(from * bottom, (from + tilt).normalized, new Vector2(0f, u)),
                    shape.Vertex(to * bottom, (to + tilt).normalized, new Vector2(0f, u + step)),
                    shape.Vertex(to * top + up, (to + tilt).normalized, new Vector2(height, u + step)),
                    shape.Vertex(from * top + up, (from + tilt).normalized, new Vector2(height, u)));
                if (top > 0.001f)
                    shape.Triangle(shape.Vertex(up, Vector3.up, Vector2.zero), shape.Vertex(from * top + up, Vector3.up, new Vector2(from.x, from.z) * top),
                        shape.Vertex(to * top + up, Vector3.up, new Vector2(to.x, to.z) * top));
                shape.Triangle(shape.Vertex(Vector3.zero, Vector3.down, Vector2.zero), shape.Vertex(to * bottom, Vector3.down, new Vector2(to.x, to.z) * bottom),
                    shape.Vertex(from * bottom, Vector3.down, new Vector2(from.x, from.z) * bottom));
            }

            return shape;
        });

        /// <summary>Several boxes in one, for whatever is repeated all over the place.</summary>
        public static Mesh Combine(string name, params (Vector3 Size, Vector3 Position)[] boxes) => Find(name, () =>
        {
            var shape = new Shape();
            foreach (var (size, position) in boxes) shape.Add(Box(size), position);
            return shape;
        });

        private static Mesh Find(string name, System.Func<Shape> build)
        {
            _known ??= AssetDatabase.LoadAllAssetsAtPath(Path).OfType<Mesh>().GroupBy(mesh => mesh.name).ToDictionary(group => group.Key, group => group.First());
            if (_known.TryGetValue(name, out var mesh) && mesh != null) return mesh;

            mesh = build().ToMesh(name);
            if (AssetDatabase.LoadMainAssetAtPath(Path) == null)
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
                AssetDatabase.CreateAsset(mesh, Path);
            }
            else AssetDatabase.AddObjectToAsset(mesh, Path);
            _known[name] = mesh;
            return mesh;
        }

        private static string Name(Vector3 size) =>
            string.Join("x", new[] { size.x, size.y, size.z }.Select(side => side.ToString("0.###", CultureInfo.InvariantCulture)));

        private sealed class Shape
        {
            private readonly List<Vector3> _points = new();
            private readonly List<Vector3> _normals = new();
            private readonly List<Vector2> _uvs = new();
            private readonly List<int> _triangles = new();

            public int Vertex(Vector3 point, Vector3 normal, Vector2 uv)
            {
                _points.Add(point);
                _normals.Add(normal);
                _uvs.Add(uv);
                return _points.Count - 1;
            }

            public void Add(Mesh mesh, Vector3 offset)
            {
                var first = _points.Count;
                foreach (var point in mesh.vertices) _points.Add(point + offset);
                _normals.AddRange(mesh.normals);
                _uvs.AddRange(mesh.uv);
                foreach (var index in mesh.triangles) _triangles.Add(first + index);
            }

            public void Quad(int a, int b, int c, int d)
            {
                Triangle(a, b, c);
                Triangle(a, c, d);
            }

            // Turned to face the way its corners do, so nobody has to think about the winding.
            public void Triangle(int a, int b, int c)
            {
                var facing = Vector3.Cross(_points[b] - _points[a], _points[c] - _points[a]);
                if (Vector3.Dot(facing, _normals[a] + _normals[b] + _normals[c]) < 0f) (b, c) = (c, b);
                _triangles.AddRange(new[] { a, b, c });
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_points);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
