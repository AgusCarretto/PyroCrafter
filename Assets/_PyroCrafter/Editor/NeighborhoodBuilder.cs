using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// The rest of the block, past the limits of the game: only to be looked at, without colliders nor lights of its own.
    /// What shines at night is a glow that is switched on with the lamps.
    /// </summary>
    public static partial class Phase1SceneBuilder
    {
        // Further than this, a shadow is not seen and only costs.
        private const float ShadowsUpTo = 26f;

        private enum Front { Open, LowWall, Picket, Hedge }

        private readonly struct House
        {
            public readonly float Width, Depth;
            public readonly int Floors;
            public readonly bool IsSideways, HasGarage;
            public readonly string Wall, Roof;
            public readonly Front Front;

            /// <param name="isSideways">Whether the gable, and not the slope of the roof, looks at the street.</param>
            public House(float width, float depth, int floors, bool isSideways, bool hasGarage, string wall, string roof, Front front) =>
                (Width, Depth, Floors, IsSideways, HasGarage, Wall, Roof, Front) = (width, depth, floors, isSideways, hasGarage, wall, roof, front);
        }

        private static readonly House[] Houses =
        {
            new(7f, 5.4f, 1, false, true, "NeighborBlue", "RoofDark", Front.Picket),
            new(6.4f, 6f, 2, true, false, "NeighborCream", "Roof", Front.LowWall),
            new(8f, 5.6f, 1, true, true, "NeighborPink", "RoofBrown", Front.Hedge),
            new(6.8f, 6f, 2, false, true, "NeighborWhite", "RoofDark", Front.LowWall),
            new(7.4f, 5.4f, 1, false, false, "NeighborGreen", "Roof", Front.Picket),
            new(6f, 6f, 2, true, true, "NeighborBrick", "RoofDark", Front.Hedge)
        };

        /// <summary>It fades into the fog, and ends in hills instead of in a line.</summary>
        private static void BuildBackdrop(Transform parent, Transform litWindows)
        {
            Underneath(Quiet(Seen("Far Grass", parent, new Vector3(0f, -0.07f, 0f), new Vector3(220f, 0.1f, 220f), Mat("Grass"))), 3);
            var glows = new List<(Matrix4x4, Vector3)>();

            // Across the street, next door on both sides, and those behind the yard, which look the other way.
            float[] across = { -51f, -39.5f, -28f, -17f, -5.5f, 6f, 17.5f, 29f, 41f, 52f };
            for (var i = 0; i < across.Length; i++) BuildHouse(parent, glows, Houses[(i * 5 + 1) % 6], new Vector3(across[i], 0f, 25f + i * 2 % 3 * 0.4f), 180f, i);
            float[] nextDoor = { -46f, -34f, -22f, 22f, 34f, 46f };
            for (var i = 0; i < nextDoor.Length; i++) BuildHouse(parent, glows, Houses[(i * 2 + 1) % 6], new Vector3(nextDoor[i], 0f, 1.4f), 0f, i + 11);
            float[] behind = { -41f, -29f, -17.5f, -6f, 5.5f, 17f, 29f, 41f };
            for (var i = 0; i < behind.Length; i++) BuildHouse(parent, glows, Houses[(i * 7 + 3) % 6], new Vector3(behind[i], 0f, -32f - i % 3 * 0.7f), 180f, i + 20);

            foreach (var (x, z, scale) in new[]
                     {
                         (-16.4f, 6.2f, 1f), (16.8f, 5.4f, 1.15f), (-17f, -7f, 1.25f), (17f, -9f, 1.05f), (-13f, -24.4f, 1.3f), (-1.2f, -25.6f, 1.05f), (10.6f, -24.8f, 1.35f),
                         (23f, -25f, 1.1f), (-24f, -26f, 1.2f), (-11.3f, 21.4f, 0.95f), (0.4f, 21.2f, 0.9f), (11.8f, 21.3f, 1f), (23.4f, 21.2f, 0.95f), (-22.6f, 21.5f, 1.05f),
                         (-28f, 5f, 1.2f), (28f, 4.6f, 1.2f), (-35f, 21.4f, 1f), (35f, 21.6f, 1.1f), (-19f, -17f, 1.4f), (20f, -18f, 1.3f), (-40f, 6f, 1f), (40f, 6f, 1.1f),
                         (-30f, -10f, 1.5f), (31f, -8f, 1.4f), (-36f, -20f, 1.3f), (37f, -19f, 1.5f)
                     })
                Tree(parent, new Vector3(x, 0f, z), scale);

            // Where the lot ends, so that nobody walks into nothing.
            foreach (var side in new[] { -1f, 1f })
                for (var i = 0; i < 22; i++)
                    Leaves(parent, new Vector3(side * (15.35f + i % 2 * 0.12f), 0.5f, -19.6f + i * 1.25f), new Vector3(0.95f, 1.35f + i * 3 % 4 * 0.09f, 1.6f), i, i % 3 == 0);

            for (var i = 0; i < 5; i++) LampPost(parent, litWindows, glows, new Vector3(-40f + i * 18f, SidewalkTop, 17.55f), 180f);
            foreach (var x in new[] { -38f, -20.5f, 20.5f, 38f }) LampPost(parent, litWindows, glows, new Vector3(x, SidewalkTop, 10.6f), 0f);

            Car(parent, new Vector3(-13.2f, 0f, 21.6f), 176f, "CarRed");
            Car(parent, new Vector3(27.6f, 0f, 7.2f), 3f, "CarBlue");
            foreach (var (x, z, yaw) in new[] { (-3.2f, 19.6f, 180f), (8.6f, 19.6f, 180f), (-19.2f, 7.7f, 0f), (19.4f, 7.7f, 0f), (-25.5f, 19.6f, 180f) }) Mailbox(parent, new Vector3(x, 0f, z), yaw);
            foreach (var (x, z, material) in new[] { (-8.3f, 19.5f, "Apron"), (-7.6f, 19.55f, "Tray"), (14.6f, 19.5f, "Apron"), (24.6f, 7.8f, "Tray") }) Bin(parent, new Vector3(x, SidewalkTop - 0.02f, z), material);
            Hydrant(parent, new Vector3(2.2f, SidewalkTop, 17.7f));

            for (var i = 0; i < 18; i++)
            {
                var angle = i * Mathf.PI / 9f + 0.13f;
                var hill = Solid("Hill", parent, new Vector3(Mathf.Cos(angle) * 92f, -4f, Mathf.Sin(angle) * 92f), ArtMeshes.Blob(i % 4), Mat("Hills"));
                hill.transform.localScale = new Vector3(44f, 20f + i * 5 % 7 * 3.4f, 34f);
                hill.transform.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
            }

            WaterTower(parent, new Vector3(-31f, 0f, 52f));
            Quiet(Solid("Windows", litWindows, Vector3.zero, ArtMeshes.Merge("Lit Windows", glows), Mat("WindowLit")));
            foreach (var piece in parent.GetComponentsInChildren<MeshRenderer>())
            {
                var at = piece.bounds.ClosestPoint(Vector3.zero);
                if (at.magnitude > ShadowsUpTo) Quiet(piece.gameObject);
            }
        }

        // Its front looks towards its own +Z, with the path and the fence before it.
        private static void BuildHouse(Transform parent, List<(Matrix4x4, Vector3)> glows, House plan, Vector3 position, float yaw, int index)
        {
            var house = Group("House", parent);
            house.localPosition = position;
            house.localRotation = Quaternion.Euler(0f, yaw, 0f);
            float width = plan.Width, depth = plan.Depth, height = plan.Floors * 2.7f + 0.2f, front = depth / 2f;
            var (wall, trim) = (Mat(plan.Wall), Mat("Trim"));
            Seen("Walls", house, new Vector3(0f, height / 2f, 0f), new Vector3(width, height, depth), wall);
            Seen("Plinth", house, new Vector3(0f, 0.16f, 0f), new Vector3(width + 0.08f, 0.32f, depth + 0.08f), Mat("Concrete"));
            if (plan.IsSideways)
            {
                var turned = Group("Roof", house);
                turned.localRotation = Quaternion.Euler(0f, 90f, 0f);
                GableRoof(turned, new Vector3(0f, height, 0f), new Vector3(depth, width * 0.3f, width), wall, Mat(plan.Roof));
            }
            else GableRoof(house, new Vector3(0f, height, 0f), new Vector3(width, depth * 0.3f, depth), wall, Mat(plan.Roof));

            if (index % 2 == 0)
            {
                Seen("Chimney", house, new Vector3(width * 0.28f, height + depth * 0.24f, -depth * 0.18f), new Vector3(0.5f, 1.3f, 0.5f), Mat("NeighborBrick"));
                Seen("Chimney Cap", house, new Vector3(width * 0.28f, height + depth * 0.24f + 0.68f, -depth * 0.18f), new Vector3(0.62f, 0.08f, 0.62f), Mat("Concrete"));
            }

            // The door in the middle, and a garage taking the place of one of the windows.
            const float doorX = -0.25f;
            var garageX = width / 2f - 1.35f;
            Seen("Door Frame", house, new Vector3(doorX, 1.12f, front + 0.02f), new Vector3(1.14f, 2.24f, 0.07f), trim);
            Seen("Door", house, new Vector3(doorX, 1.08f, front + 0.04f), new Vector3(0.94f, 2.1f, 0.07f), Mat(index % 3 == 0 ? "Door" : index % 3 == 1 ? "DarkWood" : "StandRed"));
            Seen("Step", house, new Vector3(doorX, 0.07f, front + 0.4f), new Vector3(1.5f, 0.14f, 0.75f), Mat("Concrete"));
            Seen("Porch", house, new Vector3(doorX, 2.45f, front + 0.42f), new Vector3(1.8f, 0.09f, 0.95f), Mat(plan.Roof));
            foreach (var side in new[] { -0.8f, 0.8f }) Seen("Porch Post", house, new Vector3(doorX + side, 1.24f, front + 0.8f), new Vector3(0.08f, 2.4f, 0.08f), trim);
            Seen("Path", house, new Vector3(doorX, 0.005f, front + 1.6f), new Vector3(1.1f, 0.03f, 2.2f), Mat("Path"));
            if (plan.HasGarage)
            {
                Seen("Garage Frame", house, new Vector3(garageX, 1.12f, front + 0.02f), new Vector3(2.36f, 2.24f, 0.07f), trim);
                for (var i = 0; i < 4; i++)
                    Seen("Garage Door", house, new Vector3(garageX, 0.29f + i * 0.52f, front + 0.05f), new Vector3(2.14f, 0.49f, 0.06f), Mat(index % 2 == 0 ? "RollDoor" : "Plastic"));
                Seen("Driveway", house, new Vector3(garageX, 0.005f, front + 1.6f), new Vector3(2.3f, 0.03f, 3f), Mat("Concrete"));
            }

            for (var floor = 0; floor < plan.Floors; floor++)
            {
                var y = 1.6f + floor * 2.7f;
                Window(new Vector3(-width / 2f + 1.15f, y, front), 0f, 1.25f, floor);
                if (floor > 0 || !plan.HasGarage) Window(new Vector3(garageX, y, front), 0f, 1.25f, floor + 1);
                if (floor > 0) Window(new Vector3(doorX, y, front), 0f, 0.9f, floor + 3);
                foreach (var side in new[] { -1f, 1f }) Window(new Vector3(side * width / 2f, y, 0.5f), side * 90f, 1.2f, floor + (side > 0f ? 2 : 4));
                Window(new Vector3(-width * 0.24f, y, -front), 180f, 1.3f, floor + 5);
                Window(new Vector3(width * 0.24f, y, -front), 180f, 1.3f, floor + 7);
            }

            BuildFront();

            void Window(Vector3 at, float turn, float size, int number)
            {
                var window = Group("Window", house);
                window.localPosition = at;
                window.localRotation = Quaternion.Euler(0f, turn, 0f);
                Seen("Frame", window, new Vector3(0f, 0f, 0.015f), new Vector3(size + 0.16f, 1.26f, 0.06f), trim);
                Seen("Glass", window, new Vector3(0f, 0f, 0.03f), new Vector3(size, 1.1f, 0.06f), Mat("WindowDark"));
                Seen("Bar", window, new Vector3(0f, 0f, 0.055f), new Vector3(0.05f, 1.1f, 0.03f), trim);
                Seen("Sill", window, new Vector3(0f, -0.64f, 0.07f), new Vector3(size + 0.26f, 0.06f, 0.16f), trim);
                // Someone is not home, and someone is already asleep.
                if ((index * 3 + number * 5) % 7 > 3) return;
                foreach (var side in new[] { -1f, 1f })
                    glows.Add((window.localToWorldMatrix * Matrix4x4.Translate(new Vector3(side * (size / 4f + 0.006f), 0f, 0.063f)), new Vector3(size / 2f - 0.05f, 1.04f, 0.008f)));
            }

            void BuildFront()
            {
                // Up to the path on one side, and up to the driveway on the other.
                var line = front + 2.7f;
                foreach (var (from, to) in new[] { (-width / 2f - 1f, doorX - 0.65f), (doorX + 0.65f, plan.HasGarage ? garageX - 1.25f : width / 2f + 1f) })
                {
                    if (to - from < 0.5f) continue;
                    var (middle, length) = ((from + to) / 2f, to - from);
                    switch (plan.Front)
                    {
                        case Front.LowWall:
                            Seen("Wall", house, new Vector3(middle, 0.35f, line), new Vector3(length, 0.7f, 0.18f), wall);
                            Seen("Wall Cap", house, new Vector3(middle, 0.73f, line), new Vector3(length + 0.08f, 0.07f, 0.26f), Mat("Concrete"));
                            break;
                        case Front.Picket:
                            Seen("Rail", house, new Vector3(middle, 0.3f, line), new Vector3(length, 0.06f, 0.03f), Mat("Fence"));
                            Seen("Rail", house, new Vector3(middle, 0.62f, line), new Vector3(length, 0.06f, 0.03f), Mat("Fence"));
                            var count = Mathf.RoundToInt(length / 0.24f);
                            for (var i = 0; i <= count; i++)
                                Seen("Picket", house, new Vector3(from + i * length / count, 0.42f, line + 0.025f), new Vector3(0.11f, 0.84f, 0.025f), Mat("Fence"));
                            break;
                        case Front.Hedge:
                            var bushes = Mathf.Max(1, Mathf.RoundToInt(length / 0.8f));
                            for (var i = 0; i < bushes; i++)
                                Leaves(house, new Vector3(from + (i + 0.5f) * length / bushes, 0.4f, line), new Vector3(1.05f, 0.95f, 0.7f), index + i, i % 2 == 0);
                            break;
                        default:
                            Leaves(house, new Vector3(middle, 0.3f, front + 0.5f), new Vector3(1f, 0.8f, 0.8f), index, true);
                            break;
                    }
                }
            }
        }

        private static GameObject Leaves(Transform parent, Vector3 position, Vector3 size, int seed, bool isLight)
        {
            var leaves = Solid("Leaves", parent, position, ArtMeshes.Blob(seed % 4), Mat(isLight ? "LeavesLight" : "Leaves"));
            leaves.transform.localScale = size;
            leaves.transform.localRotation = Quaternion.Euler(0f, seed * 67f, 0f);
            return leaves;
        }

        private static void Tree(Transform parent, Vector3 position, float scale)
        {
            var tree = Group("Tree", parent);
            tree.localPosition = position;
            tree.localRotation = Quaternion.Euler(0f, position.x * 37f, 0f);
            tree.localScale = Vector3.one * scale;
            var seed = Mathf.Abs(Mathf.RoundToInt(position.x * 3f + position.z));
            Solid("Trunk", tree, Vector3.zero, ArtMeshes.Cone(0.2f, 0.1f, 2.5f, 7), Mat("DarkWood"));
            Beam("Branch", tree, new Vector3(0f, 1.6f, 0f), new Vector3(0.62f, 2.4f, 0.2f), 0.1f, Mat("DarkWood"));
            Leaves(tree, new Vector3(0f, 3f, 0f), new Vector3(2.7f, 2.3f, 2.7f), seed, false);
            Leaves(tree, new Vector3(0.85f, 2.6f, 0.3f), new Vector3(1.7f, 1.4f, 1.7f), seed + 1, true);
            Leaves(tree, new Vector3(-0.8f, 2.7f, -0.3f), new Vector3(1.8f, 1.5f, 1.8f), seed + 2, false);
            Leaves(tree, new Vector3(0.1f, 4.05f, -0.1f), new Vector3(1.75f, 1.5f, 1.75f), seed + 3, true);
        }

        private static void Bush(Transform parent, Vector3 position, float scale)
        {
            var bush = Group("Bush", parent);
            bush.localPosition = position;
            bush.localScale = Vector3.one * scale;
            Leaves(bush, new Vector3(0f, 0.27f, 0f), new Vector3(0.95f, 0.78f, 0.85f), 0, false);
            Leaves(bush, new Vector3(0.36f, 0.2f, 0.12f), new Vector3(0.62f, 0.54f, 0.6f), 1, true);
            Leaves(bush, new Vector3(-0.34f, 0.18f, -0.06f), new Vector3(0.6f, 0.5f, 0.6f), 2, true);
        }

        // The light on the ground is painted: a real one for each would cost more than the whole street.
        private static void LampPost(Transform parent, Transform nightLights, List<(Matrix4x4, Vector3)> glows, Vector3 position, float yaw)
        {
            var post = Group("Lamp Post", parent);
            post.localPosition = position;
            post.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var metal = Mat("DarkMetal");
            Solid("Foot", post, Vector3.zero, ArtMeshes.Cone(0.15f, 0.09f, 0.35f), metal);
            Solid("Pole", post, Vector3.zero, ArtMeshes.Cone(0.07f, 0.045f, 4.4f, 8), metal);
            Beam("Arm", post, new Vector3(0f, 4.3f, 0f), new Vector3(0f, 4.55f, 1.2f), 0.05f, metal);
            Seen("Head", post, new Vector3(0f, 4.55f, 1.35f), new Vector3(0.24f, 0.09f, 0.55f), metal);
            glows.Add((post.localToWorldMatrix * Matrix4x4.Translate(new Vector3(0f, 4.5f, 1.35f)), new Vector3(0.18f, 0.03f, 0.44f)));

            var pool = Quiet(Decoration(GameObject.CreatePrimitive(PrimitiveType.Quad)));
            pool.name = "Light Pool";
            pool.transform.SetParent(nightLights, false);
            var ground = post.TransformPoint(new Vector3(0f, 0f, 1.35f));
            pool.transform.SetPositionAndRotation(new Vector3(ground.x, 0.1f, ground.z), Quaternion.Euler(90f, 0f, 0f));
            pool.transform.localScale = new Vector3(8f, 6.5f, 1f);
            pool.GetComponent<MeshRenderer>().sharedMaterial = Mat("LampPool");
        }

        private static void Car(Transform parent, Vector3 position, float yaw, string paint)
        {
            var car = Group("Car", parent);
            car.localPosition = position;
            car.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Seen("Body", car, new Vector3(0f, 0.55f, 0f), new Vector3(1.68f, 0.5f, 3.9f), Mat(paint));
            Solid("Cabin", car, new Vector3(0f, 0.78f, -0.25f), ArtMeshes.Frustum(new Vector3(1.56f, 0.58f, 2.3f), new Vector2(1.26f, 1.35f)), Mat("WindowDark"));
            Seen("Top", car, new Vector3(0f, 1.36f, -0.25f), new Vector3(1.28f, 0.05f, 1.38f), Mat(paint));
            Seen("Bumper", car, new Vector3(0f, 0.38f, 0f), new Vector3(1.72f, 0.14f, 4.02f), Mat("Tray"));
            foreach (var x in new[] { -0.76f, 0.76f })
            foreach (var z in new[] { -1.2f, 1.22f })
            {
                Cylinder("Wheel", car, new Vector3(x, 0.32f, z), new Vector3(0.64f, 0.22f, 0.64f), Quaternion.Euler(0f, 0f, 90f), Mat("Powder"));
                Cylinder("Hub", car, new Vector3(x * 1.02f, 0.32f, z), new Vector3(0.32f, 0.22f, 0.32f), Quaternion.Euler(0f, 0f, 90f), Mat("Tray"));
            }

            foreach (var x in new[] { -0.58f, 0.58f })
            {
                Seen("Headlight", car, new Vector3(x, 0.6f, 1.95f), new Vector3(0.3f, 0.15f, 0.03f), Mat("Paper"));
                Seen("Tail Light", car, new Vector3(x, 0.62f, -1.95f), new Vector3(0.3f, 0.13f, 0.03f), Mat("JarRed"));
            }
        }

        private static void Mailbox(Transform parent, Vector3 position, float yaw)
        {
            var box = Group("Mailbox", parent);
            box.localPosition = position;
            box.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Seen("Post", box, new Vector3(0f, 0.5f, 0f), new Vector3(0.08f, 1f, 0.08f), Mat("DarkWood"));
            Seen("Box", box, new Vector3(0f, 1.05f, 0.06f), new Vector3(0.24f, 0.2f, 0.44f), Mat("StandRed"));
            Beam("Lid", box, new Vector3(0f, 1.13f, -0.16f), new Vector3(0f, 1.13f, 0.28f), 0.24f, Mat("StandRed"));
            Seen("Flag", box, new Vector3(0.14f, 1.2f, 0.12f), new Vector3(0.02f, 0.2f, 0.05f), Mat("Petals"));
        }

        private static void Bin(Transform parent, Vector3 position, string material)
        {
            var bin = Group("Bin", parent);
            bin.localPosition = position;
            Solid("Body", bin, Vector3.zero, ArtMeshes.Cone(0.2f, 0.27f, 0.8f, 10), Mat(material));
            Solid("Lid", bin, new Vector3(0f, 0.8f, 0f), ArtMeshes.Cone(0.29f, 0.16f, 0.1f, 10), Mat("DarkMetal"));
        }

        private static void Hydrant(Transform parent, Vector3 position)
        {
            var hydrant = Group("Hydrant", parent);
            hydrant.localPosition = position;
            Solid("Body", hydrant, Vector3.zero, ArtMeshes.Lathe("Hydrant", 12, false, (0.16f, 0f), (0.16f, 0.06f), (0.105f, 0.07f), (0.1f, 0.46f), (0.13f, 0.47f), (0.13f, 0.52f),
                (0.1f, 0.6f), (0.03f, 0.65f), (0.03f, 0.7f), (0f, 0.7f)), Mat("CarRed"));
            Cylinder("Sides", hydrant, new Vector3(0f, 0.38f, 0f), new Vector3(0.1f, 0.34f, 0.1f), Quaternion.Euler(0f, 0f, 90f), Mat("Petals"));
        }

        private static void WaterTower(Transform parent, Vector3 position)
        {
            var tower = Group("Water Tower", parent);
            tower.localPosition = position;
            var metal = Mat("RollDoor");
            foreach (var x in new[] { -1f, 1f })
            foreach (var z in new[] { -1f, 1f })
                Beam("Leg", tower, new Vector3(x * 2.4f, 0f, z * 2.4f), new Vector3(x * 1.5f, 11f, z * 1.5f), 0.32f, metal);
            Solid("Tank", tower, new Vector3(0f, 10.6f, 0f), ArtMeshes.Lathe("Water Tank", 18, false, (0f, 0f), (1.6f, 0.4f), (2.6f, 1.3f), (2.7f, 1.6f), (2.7f, 4.4f), (2.85f, 4.45f),
                (0.25f, 5.9f), (0f, 6f)), metal);
            Cylinder("Stripe", tower, new Vector3(0f, 13.6f, 0f), new Vector3(5.46f, 0.7f, 5.46f), Quaternion.identity, Mat("StandRed"));
        }
    }
}
