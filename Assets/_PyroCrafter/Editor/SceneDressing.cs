using System.IO;
using System.Linq;
using PyroCrafter.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// What makes the blockout look like a place. Nearly all of it is only seen: it has no colliders,
    /// so it changes neither how the game plays nor the NavMesh.
    /// </summary>
    public static partial class Phase1SceneBuilder
    {
        // Physics still sees it, but the aim and the NavMesh do not.
        private const int IgnoreRaycastLayer = 2;

        private static void DressRoom(Transform parent)
        {
            const float floorTop = 0.05f;
            var trim = Mat("Trim");
            var dark = Mat("DarkWood");
            Seen("Ceiling", parent, new Vector3(0f, 2.785f, 0f), new Vector3(5.84f, 0.03f, 4.84f), Mat("Ceiling"));

            // Between the doors, all around.
            const float skirting = floorTop + 0.05f;
            foreach (var x in new[] { -2.91f, 2.91f }) Seen("Skirting", parent, new Vector3(x, skirting, 0f), new Vector3(0.025f, 0.1f, 4.84f), trim);
            foreach (var (from, to, z) in new[] { (-2.9f, 0.95f, 2.41f), (2.15f, 2.9f, 2.41f), (-2.9f, -2.15f, -2.41f), (-0.95f, 2.9f, -2.41f) })
                Seen("Skirting", parent, new Vector3((from + to) / 2f, skirting, z), new Vector3(to - from, 0.1f, 0.025f), trim);

            DressWindow(Group("Window", parent));
            Doorway("Front Door", parent, new Vector3(1.55f, 0f, 2.5f), hingeSide: -1f, outside: 1f);
            Doorway("Back Door", parent, new Vector3(-1.55f, 0f, -2.5f), hingeSide: -1f, outside: -1f);

            var rug = Group("Rug", parent);
            rug.localPosition = new Vector3(0.15f, floorTop, -0.35f);
            Seen("Edge", rug, new Vector3(0f, 0.004f, 0f), new Vector3(2.1f, 0.008f, 1.5f), Mat("Paper"));
            Seen("Weave", rug, new Vector3(0f, 0.007f, 0f), new Vector3(1.96f, 0.008f, 1.36f), Mat("Rug"));

            // The desk: a darker edge, a strip under the top and a block of drawers.
            Seen("Desk Edge", parent, new Vector3(-1.4f, DeskTop - 0.03f, 1.64f), new Vector3(1.82f, 0.064f, 0.02f), dark);
            Seen("Desk Apron", parent, new Vector3(-1.4f, DeskTop - 0.12f, 2.34f), new Vector3(1.6f, 0.13f, 0.03f), dark);
            var drawers = Group("Drawers", parent);
            drawers.localPosition = new Vector3(-0.81f, 0.52f, 2.02f);
            Seen("Body", drawers, Vector3.zero, new Vector3(0.38f, 0.38f, 0.6f), Mat("Wood"));
            foreach (var y in new[] { -0.09f, 0.09f })
            {
                Seen("Drawer", drawers, new Vector3(0f, y, -0.305f), new Vector3(0.34f, 0.16f, 0.02f), dark);
                Seen("Knob", drawers, new Vector3(0f, y, -0.325f), new Vector3(0.08f, 0.018f, 0.02f), Mat("Brass"));
            }

            Seen("Work Mat", parent, new Vector3(-1.4f, DeskTop + 0.001f, 1.87f), new Vector3(0.9f, 0.003f, 0.42f), Mat("Powder"));
            DressShelf(Group("Wall Shelf", parent));
            DressPoster(Group("Poster", parent));
        }

        private static void DressWindow(Transform window)
        {
            const float left = -2.2f, right = -0.6f, bottom = 1.05f, top = 2.1f, middle = (bottom + top) / 2f;
            var trim = Mat("Trim");
            window.localPosition = new Vector3((left + right) / 2f, 0f, 2.5f);
            const float width = right - left;
            foreach (var y in new[] { bottom, top }) Seen("Frame", window, new Vector3(0f, y, 0f), new Vector3(width + 0.14f, 0.07f, 0.2f), trim);
            foreach (var side in new[] { -0.5f, 0.5f })
                Seen("Frame", window, new Vector3(side * width, middle, 0f), new Vector3(0.07f, top - bottom, 0.2f), trim);
            // Off centre, so the stand can be seen between them while crafting.
            foreach (var x in new[] { -0.5f, 0.5f }) Seen("Bar", window, new Vector3(x, middle, 0f), new Vector3(0.04f, top - bottom, 0.045f), trim);
            Seen("Sill", window, new Vector3(0f, bottom + 0.01f, -0.1f), new Vector3(width + 0.24f, 0.04f, 0.16f), trim);
            // Solid, like any window.
            Quiet(Box("Glass", window, new Vector3(0f, middle, 0f), new Vector3(width, top - bottom, 0.014f), Mat("Glass")));

            var rod = Beam("Rod", window, new Vector3(-1.12f, 2.28f, -0.14f), new Vector3(1.12f, 2.28f, -0.14f), 0.022f, Mat("Brass"));
            rod.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            foreach (var side in new[] { -1f, 1f })
            for (var fold = 0; fold < 3; fold++)
                Seen("Curtain", window, new Vector3(side * (0.86f + fold * 0.1f), 1.63f, -0.13f - fold % 2 * 0.02f), new Vector3(0.11f, 1.3f, 0.04f), Mat("Blanket"));

            // Outside, under the sill.
            var box = Group("Flower Box", window);
            box.localPosition = new Vector3(0f, bottom - 0.14f, 0.2f);
            Seen("Box", box, Vector3.zero, new Vector3(1.4f, 0.17f, 0.2f), Mat("Terracotta"));
            for (var i = 0; i < 7; i++)
            {
                var x = (i - 3) * 0.19f;
                Ball("Leaves", box, new Vector3(x, 0.11f, 0f), new Vector3(0.22f, 0.17f, 0.2f), Mat(i % 2 == 0 ? "Leaves" : "LeavesLight"));
                Ball("Flower", box, new Vector3(x + 0.04f, 0.2f, i % 2 * 0.06f - 0.03f), Vector3.one * 0.06f, Mat(i % 3 == 0 ? "ShirtRed" : "Petals"));
            }
        }

        /// <param name="hingeSide">Which side of the opening the leaf hangs from: -1 left, 1 right.</param>
        /// <param name="outside">Which way it is open: 1 towards the street, -1 towards the yard.</param>
        private static void Doorway(string name, Transform parent, Vector3 position, float hingeSide, float outside)
        {
            const float width = 1.1f, height = 2.15f;
            var trim = Mat("Trim");
            var door = Group(name, parent);
            door.localPosition = position;
            foreach (var side in new[] { -0.5f, 0.5f })
                Seen("Jamb", door, new Vector3(side * (width + 0.08f), height / 2f, 0f), new Vector3(0.09f, height, 0.22f), trim);
            Seen("Lintel", door, new Vector3(0f, height + 0.045f, 0f), new Vector3(width + 0.17f, 0.09f, 0.22f), trim);
            Seen("Threshold", door, new Vector3(0f, 0.05f, outside * 0.08f), new Vector3(width, 0.02f, 0.2f), Mat("DarkWood"));

            // Wide open, along the wall of the garden and out of the way.
            var leaf = Group("Leaf", door);
            leaf.localPosition = new Vector3(hingeSide * (width / 2f + 0.03f), 1.09f, outside * 0.1f);
            leaf.localRotation = Quaternion.Euler(0f, hingeSide * outside * 8f, 0f);
            Box("Panel", leaf, new Vector3(0f, 0f, outside * 0.53f), new Vector3(0.05f, 2.06f, 1.04f), Mat("Door"));
            foreach (var y in new[] { -0.5f, 0.42f })
                Seen("Inset", leaf, new Vector3(0f, y, outside * 0.53f), new Vector3(0.062f, y < 0f ? 0.72f : 0.86f, 0.72f), Mat("Trim"));
            foreach (var y in new[] { -0.5f, 0.42f })
                Seen("Panel", leaf, new Vector3(0f, y, outside * 0.53f), new Vector3(0.07f, y < 0f ? 0.64f : 0.78f, 0.64f), Mat("Door"));
            foreach (var side in new[] { -1f, 1f })
                Ball("Knob", leaf, new Vector3(side * 0.06f, -0.06f, outside * 0.97f), Vector3.one * 0.06f, Mat("Brass"));
        }

        // Over the computer: what each thing on the desk is called, on bigger jars.
        private static void DressShelf(Transform shelf)
        {
            shelf.localPosition = new Vector3(-2.79f, 1.56f, -0.35f);
            Seen("Board", shelf, Vector3.zero, new Vector3(0.24f, 0.035f, 1.15f), Mat("Wood"));
            foreach (var z in new[] { -0.42f, 0.42f }) Seen("Bracket", shelf, new Vector3(-0.03f, -0.08f, z), new Vector3(0.16f, 0.13f, 0.03f), Mat("DarkMetal"));

            var jars = new[] { ("Chemicals/BlackPowder", "Powder"), ("Separators/PaperDisc", "JarBlue"), ("Fuses/GreenFuse", "Fuse"), ("Shells/PennyCracker", "JarRed") };
            for (var i = 0; i < jars.Length; i++)
            {
                var (asset, material) = jars[i];
                var component = AssetDatabase.LoadAssetAtPath<CraftComponentSO>($"{Root}/Data/{asset}.asset");
                var jar = Group("Jar", shelf);
                jar.localPosition = new Vector3(0f, 0.0175f, (i - 1.5f) * 0.27f);
                Cylinder("Glass", jar, new Vector3(0f, 0.085f, 0f), new Vector3(0.15f, 0.17f, 0.15f), Quaternion.identity, Mat(material));
                Cylinder("Lid", jar, new Vector3(0f, 0.183f, 0f), new Vector3(0.16f, 0.03f, 0.16f), Quaternion.identity, Mat("Brass"));
                Seen("Label", jar, new Vector3(0.073f, 0.085f, 0f), new Vector3(0.008f, 0.075f, 0.13f), Mat("Paper"));
                if (component != null)
                    WorldText("Name", jar, new Vector3(0.0785f, 0.085f, 0f), Quaternion.Euler(0f, -90f, 0f), new Vector2(0.125f, 0.07f),
                        GameTextSO.Capitalize(component.DisplayName), 0.22f, Ink);
            }
        }

        private static void DressPoster(Transform poster)
        {
            poster.localPosition = new Vector3(2.915f, 1.62f, 0.95f);
            Seen("Frame", poster, Vector3.zero, new Vector3(0.025f, 0.94f, 0.7f), Mat("DarkWood"));
            Seen("Sky", poster, new Vector3(-0.012f, 0f, 0f), new Vector3(0.012f, 0.86f, 0.62f), Mat("Powder"));
            foreach (var (center, size, material) in new[]
                     { (new Vector2(-0.06f, 0.14f), 0.2f, "Petals"), (new Vector2(0.14f, -0.08f), 0.13f, "ShirtRed"), (new Vector2(-0.13f, -0.17f), 0.1f, "MatLine") })
                for (var i = 0; i < 12; i++)
                {
                    var angle = i * Mathf.PI / 6f;
                    var ray = new Vector3(0f, Mathf.Sin(angle), Mathf.Cos(angle));
                    var middle = new Vector3(-0.0195f, center.y, center.x);
                    Quiet(Beam("Ray", poster, middle + ray * (size * 0.3f), middle + ray * size, 0.011f, Mat(material)));
                }
        }

        private static void DressHouse(Transform parent)
        {
            var stone = Mat("Concrete");
            foreach (var x in new[] { -3.09f, 3.09f }) Seen("Plinth", parent, new Vector3(x, 0.14f, 0f), new Vector3(0.05f, 0.28f, 5.22f), stone);
            foreach (var (from, to, z) in new[] { (-3.1f, 0.92f, 2.59f), (2.18f, 3.1f, 2.59f), (-3.1f, -2.18f, -2.59f), (-0.92f, 3.1f, -2.59f) })
                Seen("Plinth", parent, new Vector3((from + to) / 2f, 0.14f, z), new Vector3(to - from, 0.28f, 0.05f), stone);
            GableRoof(parent, new Vector3(0f, WallHeight + 0.2f, 0f), new Vector3(6.1f, 1.2f, 5.6f), Mat("Wall"), Mat("Roof"));

            var chimney = Group("Chimney", parent);
            chimney.localPosition = new Vector3(-1.9f, 3.9f, -0.9f);
            Seen("Stack", chimney, Vector3.zero, new Vector3(0.5f, 1.1f, 0.5f), Mat("Terracotta"));
            Seen("Cap", chimney, new Vector3(0f, 0.58f, 0f), new Vector3(0.6f, 0.08f, 0.6f), stone);
        }

        // The slabs stick out a little past the walls on every side.
        private static void GableRoof(Transform parent, Vector3 position, Vector3 size, Material wall, Material tiles)
        {
            var roof = Group("Gable Roof", parent);
            roof.localPosition = position;
            var gable = new GameObject("Gable", typeof(MeshFilter), typeof(MeshRenderer));
            gable.transform.SetParent(roof, false);
            gable.GetComponent<MeshFilter>().sharedMesh = ArtMeshes.Gable(size);
            gable.GetComponent<MeshRenderer>().sharedMaterial = wall;

            const float overhang = 0.35f, thickness = 0.09f;
            var angle = Mathf.Atan2(size.y, size.z / 2f);
            var length = new Vector2(size.y, size.z / 2f).magnitude + overhang;
            foreach (var side in new[] { -1f, 1f })
            {
                var down = new Vector3(0f, -Mathf.Sin(angle), side * Mathf.Cos(angle));
                var up = new Vector3(0f, Mathf.Cos(angle), side * Mathf.Sin(angle));
                var slab = Seen("Slab", roof, new Vector3(0f, size.y, 0f) + down * (length / 2f) + up * (thickness / 2f),
                    new Vector3(size.x + overhang * 2f, thickness, length), tiles);
                slab.transform.localRotation = Quaternion.LookRotation(down, up);
            }

            Seen("Ridge", roof, new Vector3(0f, size.y + 0.08f, 0f), new Vector3(size.x + overhang * 2f, 0.1f, 0.2f), tiles);
        }

        private static void DressStreet(Transform parent)
        {
            var curb = Mat("Curb");
            Seen("Curb", parent, new Vector3(0f, 0.045f, 11.06f), new Vector3(120f, 0.09f, 0.16f), curb);
            Seen("Far Curb", parent, new Vector3(0f, 0.045f, 17.0f), new Vector3(120f, 0.09f, 0.16f), curb);
            // Beyond the part that can be walked on, only to be looked at.
            foreach (var side in new[] { -1f, 1f })
            {
                Seen("Street", parent, new Vector3(side * 37.5f, 0.005f, 14f), new Vector3(45f, 0.03f, 6f), Mat("Street"));
                Seen("Sidewalk", parent, new Vector3(side * 37.5f, 0.03f, 9.5f), new Vector3(45f, 0.1f, 3f), Mat("Sidewalk"));
            }

            Seen("Far Sidewalk", parent, new Vector3(0f, 0.03f, 18.5f), new Vector3(120f, 0.1f, 3f), Mat("Sidewalk"));

            var paint = Mat("RoadPaint");
            const float roadTop = 0.021f;
            for (var x = -34f; x <= 34f; x += 2f)
                if (x is < 3.5f or > 8.5f) Quiet(Seen("Lane Dash", parent, new Vector3(x, roadTop, 14f), new Vector3(1f, 0.004f, 0.12f), paint));
            for (var i = 0; i < 6; i++)
                Quiet(Seen("Crossing", parent, new Vector3(6f, roadTop, 11.65f + i * 0.92f), new Vector3(3f, 0.004f, 0.5f), paint));

            var drain = Group("Drain", parent);
            drain.localPosition = new Vector3(-6f, roadTop, 11.4f);
            for (var i = 0; i < 6; i++) Quiet(Seen("Bar", drain, new Vector3((i - 2.5f) * 0.1f, 0f, 0f), new Vector3(0.05f, 0.006f, 0.32f), Mat("DarkMetal")));

            // Flat stones instead of a hard edge along the path to the door.
            foreach (var x in new[] { 0.86f, 2.24f })
                Seen("Path Edge", parent, new Vector3(x, 0.025f, 5.3f), new Vector3(0.1f, 0.06f, 5.4f), curb);
            foreach (var (x, z, scale) in new[] { (-2.7f, 3.0f, 1f), (-5.4f, 4.6f, 1.25f), (5.2f, 5.6f, 1.2f), (-7.6f, 6.6f, 0.9f), (8.6f, 3.6f, 1.1f) })
                Bush(parent, new Vector3(x, 0f, z), scale);
        }

        // The yard is the only place where fireworks may be lit, so it must be plain to see where it starts.
        private static void DressYard(Transform parent, GameTextSO texts)
        {
            const float front = -2.75f, side = 9.94f, back = -19.94f;
            Underneath(Quiet(Seen("Yard Ground", parent, new Vector3(0f, -0.047f, (front + back) / 2f), new Vector3(side * 2f, 0.1f, front - back), Mat("Dirt"))), 1);

            for (var i = 0; i < 10; i++)
            {
                FencePanel(parent, new Vector3(-10f, 0f, -1f - i * 2f), 90f);
                FencePanel(parent, new Vector3(10f, 0f, -1f - i * 2f), 90f);
                FencePanel(parent, new Vector3(-9f + i * 2f, 0f, -20f), 0f);
            }

            // A line of stones to step over, and flower boxes that leave a wide way in at each side of the house.
            foreach (var turn in new[] { -1f, 1f })
            {
                for (var i = 0; i < 7; i++)
                    Seen("Border Stone", parent, new Vector3(turn * (3.6f + i), 0.03f, front), new Vector3(0.94f, 0.07f, 0.16f), Mat(i % 2 == 0 ? "RoadPaint" : "WarningPaint"));
                foreach (var x in new[] { 4.1f, 9.1f })
                {
                    var planter = Group("Planter", parent);
                    planter.localPosition = new Vector3(turn * x, 0f, front);
                    Box("Box", planter, new Vector3(0f, 0.22f, 0f), new Vector3(1.4f, 0.44f, 0.4f), Mat("Wood"));
                    for (var i = 0; i < 5; i++)
                        Ball("Leaves", planter, new Vector3((i - 2) * 0.28f, 0.5f, 0f), new Vector3(0.36f, 0.34f, 0.36f), Mat(i % 2 == 0 ? "Leaves" : "LeavesLight"));
                }

                var sign = Group("Yard Sign", parent);
                sign.localPosition = new Vector3(turn * 5.15f, 0f, front);
                Seen("Post", sign, new Vector3(0f, 0.53f, 0f), new Vector3(0.07f, 1.06f, 0.07f), Mat("DarkWood"));
                Seen("Board", sign, new Vector3(0f, 1.25f, 0f), new Vector3(0.86f, 0.42f, 0.05f), Mat("WarningPaint"));
                Seen("Plate", sign, new Vector3(0f, 1.25f, 0f), new Vector3(0.8f, 0.36f, 0.058f), Mat("Paper"));
                foreach (var facing in new[] { -1f, 1f })
                    WorldText("Text", sign, new Vector3(0f, 1.25f, facing * 0.031f), Quaternion.Euler(0f, facing > 0f ? 180f : 0f, 0f),
                        new Vector2(0.78f, 0.34f), texts.YardSign, 1f, Ink).fontStyle = TMPro.FontStyles.Bold;
            }

            // The pad: a painted edge and a cone at each corner.
            const float pad = 2.5f, center = -11f, padTop = 0.032f;
            foreach (var edge in new[] { -1f, 1f })
            {
                Quiet(Seen("Pad Edge", parent, new Vector3(0f, padTop, center + edge * (pad - 0.12f)), new Vector3(pad * 2f - 0.1f, 0.004f, 0.12f), Mat("WarningPaint")));
                Quiet(Seen("Pad Edge", parent, new Vector3(edge * (pad - 0.12f), padTop, center), new Vector3(0.12f, 0.0045f, pad * 2f - 0.36f), Mat("WarningPaint")));
                foreach (var other in new[] { -1f, 1f })
                {
                    var cone = Group("Cone", parent);
                    cone.localPosition = new Vector3(edge * (pad + 0.3f), 0f, center + other * (pad + 0.3f));
                    Seen("Base", cone, new Vector3(0f, 0.02f, 0f), new Vector3(0.34f, 0.04f, 0.34f), Mat("ShirtRed"));
                    Solid("Body", cone, new Vector3(0f, 0.03f, 0f), ArtMeshes.Cone(0.125f, 0.025f, 0.46f), Mat("ShirtRed"));
                    Solid("Band", cone, new Vector3(0f, 0.2f, 0f), ArtMeshes.Cone(0.093f, 0.067f, 0.12f), Mat("RoadPaint"));
                }
            }

            foreach (var (x, z, scale) in new[] { (-9.1f, -18.9f, 1.3f), (9f, -19f, 1.1f), (-9.2f, -8.4f, 0.9f), (9.2f, -6.2f, 1f) })
                Bush(parent, new Vector3(x, 0f, z), scale);
        }

        // Two metres of boards in a single mesh: a fence has a hundred of them.
        private static void FencePanel(Transform parent, Vector3 position, float yaw)
        {
            var panel = Solid("Fence Panel", parent, position, ArtMeshes.Combine("Fence Panel", Enumerable.Range(0, 11)
                .Select(i => (new Vector3(0.155f, 1.5f + i % 2 * 0.06f, 0.03f), new Vector3((i - 5) * 0.182f, 0.8f, 0f)))
                .Append((new Vector3(2f, 0.09f, 0.045f), new Vector3(0f, 0.42f, 0f)))
                .Append((new Vector3(2f, 0.09f, 0.045f), new Vector3(0f, 1.22f, 0f)))
                .Append((new Vector3(0.1f, 1.7f, 0.1f), new Vector3(-1f, 0.85f, 0f))).ToArray()), Mat("Fence"));
            panel.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>The rest of the neighbourhood, past the limits of the game. It fades into the fog.</summary>
        private static void BuildBackdrop(Transform parent, Transform litWindows)
        {
            Underneath(Quiet(Seen("Far Grass", parent, new Vector3(0f, -0.07f, 0f), new Vector3(160f, 0.1f, 160f), Mat("Grass"))), 3);

            var walls = new[] { "NeighborBlue", "NeighborPink", "Wall", "NeighborGreen" };
            for (var i = 0; i < 5; i++)
                Neighbor(parent, litWindows, new Vector3((i - 2) * 11f + 1f, 0f, 24.5f + i % 2 * 0.8f), 180f, Mat(walls[i % 4]), Mat(i % 2 == 0 ? "RoofDark" : "Roof"), i);
            foreach (var side in new[] { -1f, 1f })
                Neighbor(parent, litWindows, new Vector3(side * 21f, 0f, 1f), 0f, Mat(side < 0f ? "NeighborGreen" : "NeighborPink"), Mat("RoofDark"), side < 0f ? 5 : 6);

            foreach (var (x, z, scale) in new[]
                     {
                         (-15.8f, 6f, 1f), (16f, 5f, 1.15f), (-16f, -7f, 1.25f), (16.5f, -9f, 1f), (-12f, -24f, 1.3f), (-3f, -25f, 1.05f), (6f, -24.5f, 1.35f),
                         (14f, -25f, 1.1f), (-15.5f, 20.6f, 0.95f), (-4.6f, 20.8f, 0.9f), (7f, 20.6f, 1f), (18f, 20.8f, 0.9f), (-28f, 5f, 1.2f), (29f, 4f, 1.2f)
                     })
                Tree(parent, new Vector3(x, 0f, z), scale);
        }

        private static void Neighbor(Transform parent, Transform litWindows, Vector3 position, float yaw, Material wall, Material roof, int index)
        {
            var house = Group("Neighbor", parent);
            house.localPosition = position;
            house.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Seen("Walls", house, new Vector3(0f, 1.5f, 0f), new Vector3(7f, 3f, 5.4f), wall);
            GableRoof(house, new Vector3(0f, 3f, 0f), new Vector3(7f, 1.5f, 5.4f), wall, roof);
            Seen("Door", house, new Vector3(0.2f, 1.05f, 2.71f), new Vector3(0.95f, 2.1f, 0.06f), Mat(index % 2 == 0 ? "Door" : "DarkWood"));
            foreach (var x in new[] { -2.1f, 2.2f })
            {
                Seen("Frame", house, new Vector3(x, 1.65f, 2.71f), new Vector3(1.4f, 1.2f, 0.06f), Mat("Trim"));
                Seen("Window", house, new Vector3(x, 1.65f, 2.72f), new Vector3(1.24f, 1.04f, 0.06f), Mat("WindowDark"));
                // Also at the side, which is all that is seen of the ones next door.
                var end = Mathf.Sign(x);
                Seen("Side Frame", house, new Vector3(end * 3.51f, 1.65f, 0.3f), new Vector3(0.06f, 1.2f, 1.4f), Mat("Trim"));
                Seen("Side Window", house, new Vector3(end * 3.52f, 1.65f, 0.3f), new Vector3(0.06f, 1.04f, 1.24f), Mat("WindowDark"));
                // Someone is not home, and someone is already asleep.
                if ((index + (x > 0f ? 1 : 0)) % 3 == 0) continue;
                var lit = Quiet(Seen("Lit Window", litWindows, house.TransformPoint(new Vector3(x, 1.65f, 2.755f)), new Vector3(1.2f, 1f, 0.01f), Mat("WindowLit")));
                lit.transform.rotation = house.rotation;
            }
        }

        private static void Tree(Transform parent, Vector3 position, float scale)
        {
            var tree = Group("Tree", parent);
            tree.localPosition = position;
            tree.localScale = Vector3.one * scale;
            Solid("Trunk", tree, Vector3.zero, ArtMeshes.Cone(0.2f, 0.11f, 2.4f, 8), Mat("DarkWood"));
            foreach (var (point, size, material) in new[]
                     {
                         (new Vector3(0f, 2.9f, 0f), 2.3f, "Leaves"), (new Vector3(0.7f, 2.5f, 0.3f), 1.5f, "LeavesLight"),
                         (new Vector3(-0.65f, 2.6f, -0.25f), 1.6f, "Leaves"), (new Vector3(0.1f, 3.6f, -0.1f), 1.5f, "LeavesLight")
                     })
                Ball("Leaves", tree, point, new Vector3(size, size * 0.85f, size), Mat(material));
        }

        private static void Bush(Transform parent, Vector3 position, float scale)
        {
            var bush = Group("Bush", parent);
            bush.localPosition = position;
            bush.localScale = Vector3.one * scale;
            Ball("Leaves", bush, new Vector3(0f, 0.24f, 0f), new Vector3(0.8f, 0.66f, 0.7f), Mat("Leaves"));
            Ball("Leaves", bush, new Vector3(0.32f, 0.17f, 0.12f), new Vector3(0.54f, 0.46f, 0.5f), Mat("LeavesLight"));
            Ball("Leaves", bush, new Vector3(-0.3f, 0.16f, -0.06f), new Vector3(0.5f, 0.44f, 0.52f), Mat("LeavesLight"));
        }

        private static void DressStand(Transform parent, Transform stand, Transform nightLights, GameTextSO texts)
        {
            // Boards and a white rail on both sides of the counter.
            foreach (var side in new[] { -1f, 1f })
            {
                for (var i = 0; i < 6; i++)
                    Seen("Board", parent, new Vector3((i - 2.5f) * 0.29f, 0.45f, side * 0.283f), new Vector3(0.27f, 0.72f, 0.02f), Mat("StandRed"));
                foreach (var y in new[] { 0.05f, 0.835f })
                    Seen("Rail", parent, new Vector3(0f, y, side * 0.287f), new Vector3(1.82f, 0.075f, 0.03f), Mat("Trim"));
            }

            // Over the awning, to be read from the street and from the house.
            foreach (var x in new[] { -0.62f, 0.62f }) Seen("Sign Post", parent, new Vector3(x, 2.4f, 0f), new Vector3(0.04f, 0.4f, 0.04f), Mat("DarkWood"));
            Seen("Sign", parent, new Vector3(0f, 2.68f, 0f), new Vector3(1.7f, 0.42f, 0.05f), Mat("DarkWood"));
            Seen("Sign Face", parent, new Vector3(0f, 2.68f, 0f), new Vector3(1.62f, 0.34f, 0.06f), Mat("Petals"));
            foreach (var facing in new[] { -1f, 1f })
            {
                var text = WorldText("Sign Text", parent, new Vector3(0f, 2.68f, facing * 0.0325f), Quaternion.Euler(0f, facing > 0f ? 180f : 0f, 0f),
                    new Vector2(1.56f, 0.32f), texts.StandSign, 2.6f, Ink);
                text.fontStyle = TMPro.FontStyles.Bold;
            }

            // Left of the seller, where nothing is put down.
            var till = Group("Till", parent);
            till.localPosition = new Vector3(0.78f, 0.91f, -0.08f);
            Seen("Box", till, new Vector3(0f, 0.05f, 0f), new Vector3(0.22f, 0.1f, 0.2f), Mat("DarkMetal"));
            Seen("Lid", till, new Vector3(0f, 0.105f, 0f), new Vector3(0.23f, 0.018f, 0.21f), Mat("Brass"));

            LightStand(nightLights, stand);
            // Small bulbs under the edge of the awning. They only glow: the light above is a single one.
            for (var i = 0; i < 8; i++)
            {
                var point = new Vector3((i - 3.5f) * 0.28f, 1.9f - Mathf.Sin(i * Mathf.PI / 7f) * 0.05f, 0.66f);
                Quiet(Ball("Bulb", parent, point, Vector3.one * 0.042f, Mat("Trim")).gameObject);
                Quiet(Ball("Lit Bulb", nightLights, stand.TransformPoint(point), Vector3.one * 0.05f, Mat("LampGlow")).gameObject);
                if (i < 7)
                    Quiet(Beam("Wire", parent, point + Vector3.up * 0.02f, new Vector3((i - 2.5f) * 0.28f, 1.92f - Mathf.Sin((i + 1) * Mathf.PI / 7f) * 0.05f, 0.66f), 0.007f, Mat("DarkMetal")));
            }
        }

        // Under the awning, for whoever is serving. Short, so it stays at the stand.
        private static void LightStand(Transform nightLights, Transform stand)
        {
            var light = Group("Stand Light", nightLights).gameObject.AddComponent<Light>();
            light.transform.position = stand.TransformPoint(new Vector3(0f, 1.95f, 0.15f));
            light.type = LightType.Point;
            light.color = new Color(1f, 0.74f, 0.45f);
            light.intensity = 1.8f;
            light.range = 3.4f;
        }

        private static GameObject CreateYardLantern()
        {
            var lantern = new GameObject("YardLantern");
            Box("Post", lantern.transform, new Vector3(0f, 1.3f, 0f), new Vector3(0.1f, 2.6f, 0.1f), Mat("DarkWood"));
            Seen("Foot", lantern.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.24f, 0.16f, 0.24f), Mat("Concrete"));
            AddLantern(lantern.transform, 2.74f, 0.2f, intensity: 9f, range: 10f);
            return lantern;
        }

        private static GameObject CreateRoomLamp()
        {
            var lamp = new GameObject("RoomLamp");
            Quiet(Seen("Cable", lamp.transform, new Vector3(0f, 2.66f, 0f), new Vector3(0.014f, 0.26f, 0.014f), Mat("DarkMetal")));
            Quiet(Solid("Shade", lamp.transform, new Vector3(0f, 2.36f, 0f), ArtMeshes.Cone(0.2f, 0.06f, 0.18f), Mat("Blanket")));
            // Fades out before it can show on the other side of the walls, which is cheaper than casting shadows.
            AddBulb(lamp.transform, new Vector3(0f, 2.34f, 0f), 0.12f, intensity: 8f, range: 5.2f, angle: 175f);
            return lamp;
        }

        // At the back corner of the desk, with its head over the work.
        private static GameObject CreateDeskLamp()
        {
            var lamp = new GameObject("DeskLamp");
            var metal = Mat("Brass");
            Vector3 elbow = new(0.02f, 0.3f, 0.02f), neck = new(0.3f, 0.5f, -0.2f);
            Solid("Base", lamp.transform, Vector3.zero, ArtMeshes.Cone(0.06f, 0.05f, 0.022f), Mat("DarkMetal"));
            Beam("Lower Arm", lamp.transform, new Vector3(0f, 0.02f, 0f), elbow, 0.014f, metal);
            Beam("Upper Arm", lamp.transform, elbow, neck, 0.014f, metal);
            Ball("Joint", lamp.transform, elbow, Vector3.one * 0.03f, Mat("DarkMetal"));
            var shade = Solid("Shade", lamp.transform, neck + new Vector3(0f, -0.075f, 0f), ArtMeshes.Cone(0.085f, 0.03f, 0.09f), Mat("Door"));
            Quiet(shade);
            AddBulb(lamp.transform, neck + new Vector3(0f, -0.075f, 0f), 0.06f, intensity: 0.65f, range: 2.4f, angle: 150f);
            return lamp;
        }

        private static GameObject CreateStreetLamp()
        {
            var lamp = new GameObject("StreetLamp");
            var metal = Mat("DarkMetal");
            Solid("Foot", lamp.transform, Vector3.zero, ArtMeshes.Cone(0.15f, 0.09f, 0.35f), metal);
            Solid("Pole", lamp.transform, Vector3.zero, ArtMeshes.Cone(0.06f, 0.04f, 3.4f), metal);
            Beam("Arm", lamp.transform, new Vector3(0f, 3.3f, 0f), new Vector3(0.95f, 3.56f, 1.2f), 0.05f, metal);
            Solid("Shade", lamp.transform, new Vector3(1f, 3.4f, 1.26f), ArtMeshes.Cone(0.24f, 0.07f, 0.16f), metal);
            AddBulb(lamp.transform, new Vector3(1f, 3.38f, 1.26f), 0.2f, intensity: 20f, range: 11f, angle: 150f);

            // Something to bump into, that neither the aim nor the NavMesh knows about.
            lamp.layer = IgnoreRaycastLayer;
            var post = lamp.AddComponent<CapsuleCollider>();
            post.center = new Vector3(0f, 1.7f, 0f);
            post.height = 3.4f;
            post.radius = 0.08f;
            return lamp;
        }

        // A square lantern on top of a post.
        private static void AddLantern(Transform parent, float height, float width, float intensity, float range)
        {
            var center = Vector3.up * height;
            var metal = Mat("DarkMetal");
            foreach (var x in new[] { -0.5f, 0.5f })
            foreach (var z in new[] { -0.5f, 0.5f })
                Quiet(Seen("Edge", parent, center + new Vector3(x * width, 0f, z * width), new Vector3(0.018f, 0.24f, 0.018f), metal));
            Quiet(Seen("Plate", parent, center + Vector3.down * 0.13f, new Vector3(width + 0.06f, 0.03f, width + 0.06f), metal));
            Quiet(Solid("Shade", parent, center + Vector3.up * 0.12f, ArtMeshes.Cone(0.2f, 0.03f, 0.12f, 4), metal)).transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            AddBulb(parent, center, 0.13f, intensity, range);
        }

        // By day only the glass is left. One object, so switching it takes the glow and the light together.
        /// <param name="angle">How wide it shines downwards, in degrees. Zero shines all around.</param>
        private static void AddBulb(Transform parent, Vector3 position, float size, float intensity, float range, float angle = 0f)
        {
            Ball("Bulb", parent, position, Vector3.one * (size * 0.94f), Mat("Trim"));
            Ball("Lamp", parent, position, Vector3.one * size, Mat("LampGlow"));
            Quiet(parent.Find("Bulb").gameObject);
            var lamp = Quiet(parent.Find("Lamp").gameObject);
            var light = lamp.AddComponent<Light>();
            light.type = angle > 0f ? LightType.Spot : LightType.Point;
            if (angle > 0f)
            {
                // A shade: without it, whatever is right above the bulb would burn out.
                lamp.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                light.spotAngle = angle;
                light.innerSpotAngle = angle * 0.45f;
            }

            light.color = new Color(1f, 0.74f, 0.45f);
            light.intensity = intensity;
            light.range = range;
        }

        // From before there was fog, or an orange dusk. Later changes made by hand survive.
        private static void UseNewSkyIfOld(DayNightConfigSO config)
        {
            // Looked up in the file: once loaded, a colour it never had already shows its default.
            if (File.ReadAllText(AssetDatabase.GetAssetPath(config)).Contains("skyHorizon:")) return;

            var so = new SerializedObject(config);
            var fresh = ScriptableObject.CreateInstance<DayNightConfigSO>();
            var defaults = new SerializedObject(fresh);
            foreach (var field in new[] { "sunColor", "twilightColor", "moonColor", "sunIntensity", "moonIntensity", "day", "dusk", "night" })
                so.CopyFromSerializedProperty(defaults.FindProperty(field));
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            Object.DestroyImmediate(fresh);
        }

        // Neutral keeps the colours of the materials, and rolls off what would burn instead of clipping it.
        private static void GradeIfMissing(VolumeProfile profile, bool isDay)
        {
            if (profile.Has<Tonemapping>()) return;

            Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var color = Add<ColorAdjustments>();
            color.postExposure.Override(isDay ? 0.12f : 0.2f);
            color.contrast.Override(isDay ? 8f : 6f);
            color.saturation.Override(isDay ? 8f : 4f);
            var balance = Add<WhiteBalance>();
            balance.temperature.Override(isDay ? 7f : -6f);
            var vignette = Add<Vignette>();
            vignette.intensity.Override(isDay ? 0.16f : 0.26f);
            vignette.smoothness.Override(0.5f);

            if (profile.TryGet<Bloom>(out var bloom))
            {
                bloom.threshold.Override(isDay ? 1.15f : 0.95f);
                bloom.intensity.Override(isDay ? 0.18f : 0.9f);
                bloom.scatter.Override(isDay ? 0.5f : 0.62f);
            }

            EditorUtility.SetDirty(profile);

            T Add<T>() where T : VolumeComponent
            {
                var component = profile.Add<T>();
                // Without this the override would be lost when the profile is saved.
                AssetDatabase.AddObjectToAsset(component, profile);
                return component;
            }
        }

        private static GameObject Seen(string name, Transform parent, Vector3 position, Vector3 size, Material material) =>
            Decoration(Box(name, parent, position, size, material));

        private static GameObject Quiet(GameObject visual)
        {
            visual.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return visual;
        }

        private static GameObject Solid(string name, Transform parent, Vector3 position, Mesh mesh, Material material)
        {
            var solid = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            solid.transform.SetParent(parent, false);
            solid.transform.localPosition = position;
            solid.GetComponent<MeshFilter>().sharedMesh = mesh;
            solid.GetComponent<MeshRenderer>().sharedMaterial = material;
            return solid;
        }

        private static GameObject Beam(string name, Transform parent, Vector3 from, Vector3 to, float thickness, Material material)
        {
            var beam = Decoration(GameObject.CreatePrimitive(PrimitiveType.Cylinder));
            beam.name = name;
            beam.transform.SetParent(parent, false);
            beam.transform.SetLocalPositionAndRotation((from + to) / 2f, Quaternion.FromToRotation(Vector3.up, to - from));
            beam.transform.localScale = new Vector3(thickness, Vector3.Distance(from, to) / 2f, thickness);
            beam.GetComponent<MeshRenderer>().sharedMaterial = material;
            return beam;
        }
    }
}
