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

        /// <summary>Whatever comes out of a lathe: a profile turned around the Y axis, with smooth sides.</summary>
        /// <param name="isWrap">Whether the texture goes around it exactly once and from the bottom to the top, like a label. If not, it is measured in metres.</param>
        /// <param name="profile">Radius and height of each ring, from the bottom up. Repeating a ring makes a sharp edge there.</param>
        public static Mesh Lathe(string name, int sides, bool isWrap, params (float Radius, float Height)[] profile) => Find(name, () =>
        {
            var shape = new Shape();
            var (bottom, top) = (profile.Min(ring => ring.Height), profile.Max(ring => ring.Height));
            var along = 0f;
            for (var i = 0; i + 1 < profile.Length; i++)
            {
                var (from, to) = (profile[i], profile[i + 1]);
                var length = new Vector2(to.Radius - from.Radius, to.Height - from.Height).magnitude;
                if (length < 1e-6f) continue;
                for (var side = 0; side < sides; side++)
                    shape.Quad(At(i, from, side, along, i - 1, i), At(i, from, side + 1, along, i - 1, i),
                        At(i, to, side + 1, along + length, i, i + 1), At(i, to, side, along + length, i, i + 1));
                along += length;
            }

            return shape;

            // The normal of a ring is the mean of the two bands that share it. A repeated ring shares nothing.
            int At(int band, (float Radius, float Height) ring, int side, float at, int before, int after)
            {
                var slope = Slope(band);
                var other = before == band ? after : before;
                var smooth = (slope + Slope(other)).normalized;
                var angle = side * Mathf.PI * 2f / sides;
                var around = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var uv = isWrap
                    ? new Vector2(1f - side / (float)sides, Mathf.InverseLerp(bottom, top, ring.Height))
                    : new Vector2(at, side / (float)sides * Mathf.Max(ring.Radius, 0.01f) * Mathf.PI * 2f);
                // At the axis the ring is a point, and there it looks straight up or down.
                var normal = ring.Radius < 1e-5f ? Vector3.up * Mathf.Sign(slope.y) : around * smooth.x + Vector3.up * smooth.y;
                return shape.Vertex(around * ring.Radius + Vector3.up * ring.Height, normal, uv);
            }

            Vector2 Slope(int band)
            {
                if (band < 0 || band + 1 >= profile.Length) return Vector2.zero;
                var way = new Vector2(profile[band + 1].Radius - profile[band].Radius, profile[band + 1].Height - profile[band].Height);
                return way.sqrMagnitude < 1e-12f ? Vector2.zero : new Vector2(way.y, -way.x).normalized;
            }
        });

        /// <summary>Part of a turned shape, centred on +Z and seen from both sides: an apron, a vest, a scarf.</summary>
        /// <param name="halfAngle">How far around it goes to each side, in degrees.</param>
        /// <param name="squash">Depth against width.</param>
        public static Mesh Sheet(string name, float halfAngle, float squash, params (float Radius, float Height)[] profile) => Find(name, () =>
        {
            var shape = new Shape();
            var steps = Mathf.Max(4, Mathf.CeilToInt(halfAngle / 9f));
            for (var row = 0; row + 1 < profile.Length; row++)
            for (var step = 0; step < steps; step++)
            foreach (var side in new[] { 1f, -1f })
            {
                int Corner(int r, int s)
                {
                    var angle = Mathf.Lerp(-halfAngle, halfAngle, s / (float)steps) * Mathf.Deg2Rad;
                    // A hair thinner inside, so the two sides never fight for the same pixels.
                    var radius = profile[r].Radius - (side < 0f ? 0.003f : 0f);
                    var point = new Vector3(Mathf.Sin(angle) * radius, profile[r].Height, Mathf.Cos(angle) * radius * squash);
                    var normal = new Vector3(Mathf.Sin(angle) * squash, 0f, Mathf.Cos(angle)).normalized * side;
                    return shape.Vertex(point, normal, new Vector2(angle * profile[r].Radius, profile[r].Height));
                }

                shape.Quad(Corner(row, step), Corner(row, step + 1), Corner(row + 1, step + 1), Corner(row + 1, step));
            }

            return shape;
        });

        /// <summary>An uneven ball of few faces, for whatever grows. Its size is about one metre.</summary>
        public static Mesh Blob(int seed) => Find($"Blob {seed}", () =>
        {
            var shape = new Shape();
            const int rings = 6, sides = 9;
            var phase = seed * 1.7f;
            Vector3 Point(int ring, int side)
            {
                // Every other ring is turned half a step, which hides the poles.
                float pitch = ring * Mathf.PI / rings, yaw = (side % sides + ring % 2 * 0.5f) * Mathf.PI * 2f / sides;
                var way = new Vector3(Mathf.Sin(pitch) * Mathf.Cos(yaw), Mathf.Cos(pitch), Mathf.Sin(pitch) * Mathf.Sin(yaw));
                var lump = Mathf.Sin(way.x * 5f + phase) + Mathf.Sin(way.y * 6f + phase * 2f) + Mathf.Sin(way.z * 5.5f + phase * 3f);
                return way * (0.5f + lump * 0.028f);
            }

            for (var ring = 0; ring < rings; ring++)
            for (var side = 0; side < sides; side++)
            {
                Face(Point(ring, side), Point(ring, side + 1), Point(ring + 1, side));
                Face(Point(ring, side + 1), Point(ring + 1, side + 1), Point(ring + 1, side));
            }

            return shape;

            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-8f) return;
                // Between flat and round: it reads as leaves, and still shows its faces.
                var flat = ((a + b + c) / 3f).normalized;
                int Corner(Vector3 point) => shape.Vertex(point, (flat + point.normalized * 0.8f).normalized, new Vector2(point.x + point.z, point.y));
                shape.Triangle(Corner(a), Corner(b), Corner(c));
            }
        });

        /// <summary>A sheet thrown over something as big as this. It falls down to the ground in folds. Its origin is on the floor.</summary>
        public static Mesh Drape(Vector3 size) => Find($"Drape {Name(size)}", () =>
        {
            var shape = new Shape();
            const int steps = 96;
            float x = size.x / 2f, z = size.z / 2f, y = size.y;
            // How far out from the shape under it, how far up, and how deep its folds are.
            var rows = new (float In, float Out, float Height, float Fold)[]
            {
                (0f, 0f, y + 0.05f, 0f), (0.55f, 0f, y + 0.035f, 0.004f), (0.93f, 0f, y + 0.008f, 0.004f), (1f, 0.012f, y - 0.03f, 0.008f),
                (1f, 0.035f, y * 0.7f, 0.022f), (1f, 0.06f, y * 0.35f, 0.04f), (1f, 0.095f, 0.012f, 0.06f)
            };
            // Evenly along the four sides. Near a corner it looks diagonally, so the corners fall like cloth.
            (Vector2 Point, Vector2 Way) Edge(int step)
            {
                var at = step / (float)steps * (x + z) * 4f;
                var side = 0;
                while (side < 3 && at > (side % 2 == 0 ? x : z) * 2f) at -= (side++ % 2 == 0 ? x : z) * 2f;
                float half = side % 2 == 0 ? x : z, along = at - half;
                var turn = Mathf.Sign(along) * Mathf.Clamp01((Mathf.Abs(along) - half + 0.12f) / 0.12f);
                var (ahead, outwards) = side switch
                {
                    0 => (Vector2.right, Vector2.down), 1 => (Vector2.up, Vector2.right), 2 => (Vector2.left, Vector2.up), _ => (Vector2.down, Vector2.left)
                };
                var pulled = along - turn * 0.03f;
                return (ahead * pulled + outwards * ((side % 2 == 0 ? z : x) - Mathf.Abs(turn) * 0.03f), (outwards + ahead * turn).normalized);
            }

            var points = new Vector3[rows.Length, steps];
            for (var row = 0; row < rows.Length; row++)
            for (var step = 0; step < steps; step++)
            {
                var angle = step * Mathf.PI * 2f / steps;
                var (corner, way) = Edge(step);
                var fold = Mathf.Sin(angle * 17f) * 0.6f + Mathf.Sin(angle * 29f + 1.3f) * 0.4f;
                var away = rows[row].Out + rows[row].Fold * fold;
                var lump = row is 1 or 2 ? Mathf.Sin(angle * 3f + 0.8f) * 0.022f : 0f;
                points[row, step] = new Vector3(corner.x * rows[row].In + way.x * away, rows[row].Height + lump, corner.y * rows[row].In + way.y * away);
            }

            var corners = new int[rows.Length, steps + 1];
            for (var row = 0; row < rows.Length; row++)
            for (var step = 0; step <= steps; step++)
            {
                Vector3 At(int r, int s) => points[Mathf.Clamp(r, 0, rows.Length - 1), (s + steps) % steps];
                var normal = row == 0 ? Vector3.up : Vector3.Cross(At(row, step + 1) - At(row, step - 1), At(row - 1, step) - At(row + 1, step)).normalized;
                if (Vector3.Dot(normal, At(row, step) - Vector3.up * (y * 0.4f)) < 0f) normal = -normal;
                var point = At(row, step);
                corners[row, step] = shape.Vertex(point, normal, row < 3 ? new Vector2(point.x, point.z) : new Vector2(step * (x + z) * 4f / steps, point.y));
            }

            for (var row = 0; row + 1 < rows.Length; row++)
            for (var step = 0; step < steps; step++)
                shape.Quad(corners[row, step], corners[row, step + 1], corners[row + 1, step + 1], corners[row + 1, step]);
            return shape;
        });

        /// <summary>A box whose top is smaller than its base, like the cabin of a car. Its origin is the middle of the base.</summary>
        public static Mesh Frustum(Vector3 size, Vector2 top) => Find($"Frustum {Name(size)} {Name(top)}", () =>
        {
            var shape = new Shape();
            Vector3 Point(float x, float z, bool isTop) => isTop
                ? new Vector3(x * top.x / 2f, size.y, z * top.y / 2f)
                : new Vector3(x * size.x / 2f, 0f, z * size.z / 2f);
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var normal = Vector3.Cross(b - a, d - a).normalized;
                if (Vector3.Dot(normal, (a + c) / 2f - Vector3.up * (size.y / 2f)) < 0f) normal = -normal;
                var side = (b - a).normalized;
                var up = Vector3.Cross(normal, side);
                int Corner(Vector3 point) => shape.Vertex(point, normal, new Vector2(Vector3.Dot(point, side), Vector3.Dot(point, up)));
                shape.Quad(Corner(a), Corner(b), Corner(c), Corner(d));
            }

            foreach (var side in new[] { -1f, 1f })
            {
                Face(Point(side, -1f, false), Point(side, 1f, false), Point(side, 1f, true), Point(side, -1f, true));
                Face(Point(-1f, side, false), Point(1f, side, false), Point(1f, side, true), Point(-1f, side, true));
            }

            Face(Point(-1f, -1f, true), Point(1f, -1f, true), Point(1f, 1f, true), Point(-1f, 1f, true));
            return shape;
        });

        /// <summary>A thin arc that hangs down, facing forward: a smile.</summary>
        public static Mesh Smile(float width, float depth, float thickness) => Find($"Smile {Name(new Vector3(width, depth, thickness))}", () =>
        {
            var shape = new Shape();
            const int steps = 8;
            for (var i = 0; i < steps; i++)
            {
                Vector3 At(int step, float side)
                {
                    var t = step / (float)steps * 2f - 1f;
                    // Thinner at the ends.
                    return new Vector3(t * width / 2f, (t * t - 1f) * depth + side * thickness * (1f - t * t * 0.7f), -t * t * width * 0.16f);
                }

                int Corner(Vector3 point) => shape.Vertex(point, Vector3.forward, new Vector2(point.x, point.y));
                shape.Quad(Corner(At(i, -0.5f)), Corner(At(i + 1, -0.5f)), Corner(At(i + 1, 0.5f)), Corner(At(i, 0.5f)));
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

        /// <summary>Boxes in any place and direction, as a single one. For what is switched on and off all at once.</summary>
        public static Mesh Merge(string name, IReadOnlyList<(Matrix4x4 Pose, Vector3 Size)> boxes)
        {
            // Told apart by what is in it, so that moving one of them makes it again.
            var content = 17u;
            foreach (var (pose, size) in boxes)
                for (var i = 0; i < 15; i++)
                    content = unchecked(content * 31u + (uint)Mathf.RoundToInt((i < 12 ? pose[i % 3, i / 3] : size[i - 12]) * 1000f));
            return Find($"{name} {content:x8}", () =>
            {
                var shape = new Shape();
                foreach (var (pose, size) in boxes) shape.Add(Box(size, isSharp: true), pose);
                return shape;
            });
        }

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

            public void Add(Mesh mesh, Matrix4x4 pose)
            {
                var first = _points.Count;
                foreach (var point in mesh.vertices) _points.Add(pose.MultiplyPoint3x4(point));
                foreach (var normal in mesh.normals) _normals.Add(pose.MultiplyVector(normal).normalized);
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
