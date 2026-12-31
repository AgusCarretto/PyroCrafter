using System.Linq;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Workshop;
using PyroCrafter.World;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// The garage next to the house, always there behind a door that opens with the second product line; and that line:
    /// its materials, its firework and its bench. It is outside of the yard and the sidewalk.
    /// </summary>
    public static partial class Phase1SceneBuilder
    {
        // Seen from inside. The wall shared with the house is at x = -3.
        private const float GarageLeft = -8.6f, GarageBack = -1.5f, GarageFront = 2.5f, GarageHeight = 2.8f;
        private const float BenchX = -4.65f, FourthBenchX = -7.1f;
        private const float RollDoorX = -7.1f, RollDoorWidth = 2.3f;

        // In world space.
        private static Bounds InsideOfGarage
        {
            get
            {
                var inside = new Bounds();
                inside.SetMinMax(new Vector3(GarageLeft - 0.1f, -0.5f, GarageBack - 0.1f), new Vector3(-3.05f, GarageHeight, GarageFront + 0.1f));
                return inside;
            }
        }

        private static readonly Opening DoorOpening = new(0.2f, 1.3f, 0f, 2.15f);

        private static ShellSO CreateCapsule(GameTextSO texts)
        {
            var skill = AssetDatabase.LoadAssetAtPath<SkillNodeSO>($"{Root}/Data/Skills/Bombs.asset");
            Pigment("PigmentRed", "pigment_red", "pigmento rojo", "R", new Color(4.4f, 0.12f, 0.1f));
            Pigment("PigmentGreen", "pigment_green", "pigmento verde", "V", new Color(0.5f, 4.6f, 0.7f));
            Pigment("PigmentBlue", "pigment_blue", "pigmento azul", "A", new Color(0.45f, 1.1f, 6f));
            var capsule = LoadOrCreate<ShellSO>($"{Root}/Data/Shells/PlasticCapsule.asset", so =>
            {
                so.FindProperty("id").stringValue = "plastic_capsule";
                so.FindProperty("displayName").stringValue = "cápsula plástica";
                Assign(so, "requiredSkill", skill);
                so.FindProperty("productName").stringValue = "bomba";
                so.FindProperty("isFeminine").boolValue = true;
                so.FindProperty("kind").intValue = (int)ShellKind.Capsule;
                so.FindProperty("value").intValue = 18;
                so.FindProperty("xpMultiplier").floatValue = 2.5f;
                so.FindProperty("maxDoses").intValue = 5;
                Assign(so, "separator", AssetDatabase.LoadAssetAtPath<SeparatorSO>($"{Root}/Data/Separators/PaperDisc.asset"));
            });
            UseFirework(capsule, "ColorBomb", () => CreateColorBomb(texts));
            return capsule;

            void Pigment(string file, string id, string name, string symbol, Color color) =>
                LoadOrCreate<ChemicalSO>($"{Root}/Data/Chemicals/{file}.asset", so =>
                {
                    so.FindProperty("id").stringValue = id;
                    so.FindProperty("displayName").stringValue = name;
                    Assign(so, "requiredSkill", skill);
                    so.FindProperty("sparkColor").colorValue = color;
                    so.FindProperty("value").intValue = 4;
                    so.FindProperty("isPigment").boolValue = true;
                    so.FindProperty("symbol").stringValue = symbol;
                });
        }

        // Opened in place, to keep whatever was tuned by hand in the prefab.
        private static void AddColorLightIfMissing(GameObject prefab)
        {
            if (prefab.transform.Find("Tip Glow") != null) return;
            using var scope = new PrefabUtility.EditPrefabContentsScope(AssetDatabase.GetAssetPath(prefab));
            var item = scope.prefabContentsRoot.transform;
            var spark = Mat("Spark");

            var glow = Particles("Tip Glow", item, Mat("Glow"), 10, new Vector2(0.16f, 0.2f), Vector2.zero, new Vector2(0.34f, 0.5f), 0f);
            var halo = glow.main;
            halo.loop = true;
            halo.startColor = new Color(1f, 1f, 1f, 0.16f);
            var pulse = glow.emission;
            pulse.rateOverTime = 34f;
            Fade(glow, 0.3f);

            var sparks = Particles("Tip Sparks", item, spark, 90, new Vector2(0.16f, 0.4f), new Vector2(0.6f, 1.7f), new Vector2(0.007f, 0.014f), 0.5f);
            var fountain = sparks.main;
            fountain.loop = true;
            var rate = sparks.emission;
            rate.rateOverTime = 130f;
            Stretch(sparks);

            // Starts once the main burst is fading, and goes on by itself in little volleys.
            var crackle = Particles("Crackle", item, spark, 150, new Vector2(0.07f, 0.2f), new Vector2(0f, 0.5f), new Vector2(0.022f, 0.05f), 0.2f);
            var length = crackle.main;
            length.duration = 1.2f;
            var cloud = crackle.shape;
            cloud.radius = 0.8f;
            var volleys = crackle.emission;
            var times = new[] { 0.24f, 0.33f, 0.41f, 0.52f, 0.6f, 0.73f, 0.88f, 1.02f };
            var bursts = new ParticleSystem.Burst[times.Length];
            for (var i = 0; i < times.Length; i++) bursts[i] = new ParticleSystem.Burst(times[i], 8, 20);
            volleys.SetBursts(bursts);

            var so = new SerializedObject(item.GetComponent<PyroEffect>());
            Assign(so, "tipGlow", glow);
            Assign(so, "tipSparks", sparks);
            Assign(so, "crackle", crackle);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <returns>The guide of what is made there.</returns>
        private static RecipeGuideSO BuildGarage(Transform garage, GameTextSO texts, GameSession session, TestZone testZone, AudioService sounds)
        {
            var capsule = CreateCapsule(texts);
            BuildGarageWalls(Group("Room", garage));
            DressGarage(Group("Details", garage));
            BenchTable(BenchAt("Bench 2 Table", garage, BenchX, isTurned: false), "JarBlue");
            BenchTable(BenchAt("Bench 3 Table", garage, BenchX, isTurned: true), "WarningPaint");
            BenchTable(BenchAt("Bench 4 Table", garage, FourthBenchX, isTurned: true), "ShirtRed");

            var bench = BenchAt("Bench 2", garage, BenchX, isTurned: false);
            DressSecondBench(Group("Details", bench), texts);
            BuildSecondBench(bench, texts, session, testZone, sounds, capsule);
            return CreateBombGuide(capsule);
        }

        // Turned ones are against the back wall: whoever works there has the others behind.
        private static Transform BenchAt(string name, Transform garage, float x, bool isTurned)
        {
            var bench = Group(name, garage);
            bench.localPosition = new Vector3(x, 0f, isTurned ? 1f : 0f);
            if (isTurned) bench.localRotation = Quaternion.Euler(0f, 180f, 0f);
            return bench;
        }

        private static void BenchTable(Transform bench, string edge)
        {
            Box("Bench Top", bench, new Vector3(0f, DeskTop - 0.03f, 2.02f), new Vector3(2.16f, 0.06f, 0.75f), Mat("Plastic"));
            foreach (var x in new[] { -1.01f, 1.01f })
                Box("Bench Leg", bench, new Vector3(x, (DeskTop - 0.01f) / 2f, 2.02f), new Vector3(0.06f, DeskTop - 0.07f, 0.68f), Mat("DarkMetal"));
            Seen("Bench Edge", bench, new Vector3(0f, DeskTop - 0.03f, 1.64f), new Vector3(2.18f, 0.064f, 0.02f), Mat(edge));
            Seen("Bench Apron", bench, new Vector3(0f, DeskTop - 0.13f, 2.32f), new Vector3(1.96f, 0.13f, 0.03f), Mat("DarkMetal"));
            Seen("Bench Shelf", bench, new Vector3(0f, 0.2f, 2.08f), new Vector3(1.96f, 0.03f, 0.5f), Mat("Wood"));
        }

        /// <param name="wall">How far from the bench the wall behind it is.</param>
        private static void BenchSign(Transform parent, float height, float wall, string text)
        {
            var sign = Group("Bench Sign", parent);
            sign.localPosition = new Vector3(0f, height, wall - 0.015f);
            Seen("Board", sign, Vector3.zero, new Vector3(1f, 0.34f, 0.03f), Mat("DarkWood"));
            Seen("Face", sign, new Vector3(0f, 0f, -0.012f), new Vector3(0.94f, 0.28f, 0.02f), Mat("Petals"));
            WorldText("Text", sign, new Vector3(0f, 0f, -0.024f), Quaternion.identity, new Vector2(0.9f, 0.26f), text, 1.8f, Ink)
                .fontStyle = FontStyles.Bold;
        }

        private static void WorkMats(Transform parent)
        {
            Seen("Work Mat", parent, new Vector3(0f, DeskTop + 0.001f, 1.87f), new Vector3(1.1f, 0.003f, 0.42f), Mat("Powder"));
            Seen("Floor Mat", parent, new Vector3(0f, 0.056f, 1.1f), new Vector3(1.6f, 0.012f, 0.6f), Mat("Mat"));
        }

        private static void DressSecondBench(Transform parent, GameTextSO texts)
        {
            WorkMats(parent);
            BenchSign(parent, 2.44f, GarageFront - WallThickness / 2f, texts.SecondBenchSign);
        }

        /// <summary>A sheet over a table that is not used yet, taped, and with a card that says what will be there.</summary>
        private static Transform BuildCover(string name, Transform bench, GameTextSO texts, string line)
        {
            const float width = 2.2f, height = 0.98f, depth = 0.76f;
            var cover = Group(name, bench.parent);
            cover.SetPositionAndRotation(bench.TransformPoint(new Vector3(0f, 0.05f, 1.99f)), bench.rotation);
            Solid("Sheet", cover, Vector3.zero, ArtMeshes.Drape(new Vector3(width, height, depth)), Mat("Canvas"));
            // Solid, so that nothing thrown on it gets lost underneath.
            Limit("Shape", cover, new Vector3(0f, height / 2f, 0f), new Vector3(width, height, depth));

            const float front = -depth / 2f;
            foreach (var (y, tilt) in new[] { (0.79f, 2.2f), (0.34f, -1.6f) })
            {
                var tape = Quiet(Seen("Tape", cover, new Vector3(0f, y, front - 0.085f), new Vector3(width + 0.16f, 0.05f, 0.006f), Mat("WarningPaint")));
                tape.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            }

            var card = Group("Card", cover);
            card.localPosition = new Vector3(0f, 0.575f, front - 0.1f);
            card.localRotation = Quaternion.Euler(6f, 0f, 1.5f);
            Seen("Board", card, Vector3.zero, new Vector3(0.66f, 0.26f, 0.012f), Mat("Cardboard"));
            WorldText("Text", card, new Vector3(0f, 0f, -0.0075f), Quaternion.identity, new Vector2(0.62f, 0.24f), texts.FormatCovered(line), 0.95f, Ink)
                .fontStyle = FontStyles.Bold;

            var crate = Group("Crate", cover);
            crate.localPosition = new Vector3(0.62f, height + 0.17f, 0.02f);
            crate.localRotation = Quaternion.Euler(0f, 14f, 0f);
            Box("Box", crate, Vector3.zero, new Vector3(0.42f, 0.28f, 0.34f), Mat("Cardboard"));
            Seen("Tape", crate, Vector3.zero, new Vector3(0.06f, 0.284f, 0.344f), Mat("Tape"));
            return cover;
        }

        private static void Unlockable(Transform garage, string skill, GameSession session, Transform bench, Transform cover)
        {
            var so = new SerializedObject(garage.gameObject.AddComponent<WorkbenchUnlock>());
            Assign(so, "session", session);
            Assign(so, "skill", AssetDatabase.LoadAssetAtPath<SkillNodeSO>($"{Root}/Data/Skills/{skill}.asset"));
            Assign(so, "bench", bench.gameObject);
            Assign(so, "cover", cover);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildGarageWalls(Transform parent)
        {
            var walls = Mat("Siding");
            const float width = -3f - GarageLeft, middleX = (GarageLeft - 3f) / 2f, middleZ = (GarageBack + GarageFront) / 2f, depth = GarageFront - GarageBack;
            WallAlong("House Wall", parent, alongX: false, -3f, -2.5f, 2.5f, WallHeight, Mat("Wall"), DoorOpening);
            // The corners belong to the side wall.
            const float corner = WallThickness / 2f;
            WallAlong("Front Wall", parent, alongX: true, GarageFront, GarageLeft + corner, -3f - corner, GarageHeight, walls,
                new Opening(BenchX - 0.8f, BenchX + 0.8f, 1.05f, 2.1f));
            WallAlong("Back Wall", parent, alongX: true, GarageBack, GarageLeft + corner, -3f - corner, GarageHeight, walls);
            WallAlong("Side Wall", parent, alongX: false, GarageLeft, GarageBack - corner, GarageFront + corner, GarageHeight, walls);
            Box("Garage Floor", parent, new Vector3(middleX, 0f, middleZ), new Vector3(width, 0.1f, depth), Mat("GarageFloor"));
            Box("Garage Roof", parent, new Vector3(middleX - 0.06f, GarageHeight + 0.05f, middleZ), new Vector3(width + 0.03f, 0.1f, depth + 0.4f), Mat("Trim"));
        }

        private static void DressGarage(Transform parent)
        {
            const float insideLeft = GarageLeft + WallThickness / 2f, houseSide = -3f - WallThickness / 2f, floorTop = 0.05f;
            const float middleX = (insideLeft + houseSide) / 2f, middleZ = (GarageBack + GarageFront) / 2f, width = houseSide - insideLeft, depth = GarageFront - GarageBack;
            var trim = Mat("Trim");
            var stone = Mat("Concrete");
            var dark = Mat("DarkWood");

            // Beams under the boards, and its own roof, lower than the one of the house.
            Seen("Ceiling", parent, new Vector3(middleX, GarageHeight - 0.015f, middleZ), new Vector3(width, 0.03f, depth - WallThickness), Mat("Wood"));
            for (var i = 0; i < 5; i++)
                Seen("Beam", parent, new Vector3(insideLeft + 0.55f + i * 1.1f, GarageHeight - 0.1f, middleZ), new Vector3(0.13f, 0.15f, depth - WallThickness), dark);
            GableRoof(parent, new Vector3(middleX - 0.02f, GarageHeight + 0.1f, middleZ), new Vector3(width + 0.2f, 0.72f, depth + 0.36f), Mat("Siding"), Mat("Roof"));

            // The way in, framed on both sides, with the skirting of the bedroom up to it.
            const float doorMiddle = 0.75f, doorWidth = 1.1f, doorTop = 2.15f;
            foreach (var side in new[] { -0.5f, 0.5f })
                Seen("Jamb", parent, new Vector3(-3f, doorTop / 2f, doorMiddle + side * (doorWidth + 0.08f)), new Vector3(0.2f, doorTop, 0.09f), trim);
            Seen("Lintel", parent, new Vector3(-3f, doorTop + 0.045f, doorMiddle), new Vector3(0.2f, 0.09f, doorWidth + 0.17f), trim);
            Seen("Threshold", parent, new Vector3(-3f, 0.05f, doorMiddle), new Vector3(0.18f, 0.02f, doorWidth), dark);
            foreach (var x in new[] { -2.91f, houseSide - 0.012f })
            foreach (var (from, to) in new[] { (x > -3f ? -2.42f : GarageBack + 0.08f, 0.11f), (1.39f, 2.42f) })
                Seen("Skirting", parent, new Vector3(x, 0.1f, (from + to) / 2f), new Vector3(0.025f, 0.1f, to - from), trim);

            Seen("Plinth", parent, new Vector3(GarageLeft - 0.09f, 0.14f, middleZ), new Vector3(0.05f, 0.28f, depth + 0.22f), stone);
            Seen("Plinth", parent, new Vector3((GarageLeft - 3.1f) / 2f - 0.05f, 0.14f, GarageBack - 0.09f), new Vector3(-3.1f - GarageLeft + 0.1f, 0.28f, 0.05f), stone);
            foreach (var (from, to) in new[] { (GarageLeft - 0.1f, RollDoorX - RollDoorWidth / 2f - 0.1f), (RollDoorX + RollDoorWidth / 2f + 0.1f, -3.1f) })
                Seen("Plinth", parent, new Vector3((from + to) / 2f, 0.14f, GarageFront + 0.09f), new Vector3(to - from, 0.28f, 0.05f), stone);
            Seen("Plinth", parent, new Vector3(-3.09f, 0.14f, (-2.61f + GarageBack) / 2f), new Vector3(0.05f, 0.28f, GarageBack + 2.61f), stone);

            DressWindow(Group("Window", parent), BenchX, hasCurtains: false);
            DressRollDoor(Group("Roll Door", parent));
            DressToolWall(Group("Tool Wall", parent), insideLeft);
            DressRack(Group("Rack", parent), insideLeft);

            // Where the car would go.
            foreach (var x in new[] { -1.02f, 1.02f })
                Quiet(Seen("Floor Line", parent, new Vector3(RollDoorX + x, floorTop + 0.002f, 1.3f), new Vector3(0.07f, 0.004f, 2.1f), Mat("WarningPaint")));

        }

        // It never opens: it is what tells a garage from a room.
        private static void DressRollDoor(Transform door)
        {
            const float height = 2.3f, slat = 0.2f;
            var trim = Mat("Trim");
            var metal = Mat("DarkMetal");
            door.localPosition = new Vector3(RollDoorX, 0f, GarageFront);
            var slats = Enumerable.Range(0, 11).Select(i => (new Vector3(RollDoorWidth, slat - 0.012f, 0.05f), new Vector3(0f, 0.12f + i * slat, 0f)))
                .Append((new Vector3(RollDoorWidth, 0.07f, 0.07f), new Vector3(0f, 0.035f, 0f))).ToArray();
            var mesh = ArtMeshes.Combine("Roll Door", slats);
            foreach (var side in new[] { -1f, 1f })
                Solid("Slats", door, new Vector3(0f, 0.03f, side * 0.085f), mesh, Mat("RollDoor"));
            // Outside: a frame, a handle and a stone ramp. Inside: its rails and the drum it rolls on.
            foreach (var side in new[] { -1f, 1f })
            {
                Seen("Frame", door, new Vector3(side * (RollDoorWidth / 2f + 0.05f), height / 2f, 0.09f), new Vector3(0.12f, height, 0.1f), trim);
                Seen("Rail", door, new Vector3(side * (RollDoorWidth / 2f + 0.02f), height / 2f, -0.1f), new Vector3(0.07f, height, 0.08f), metal);
            }

            Seen("Frame", door, new Vector3(0f, height + 0.06f, 0.09f), new Vector3(RollDoorWidth + 0.22f, 0.14f, 0.1f), trim);
            Cylinder("Drum", door, new Vector3(0f, height + 0.13f, -0.21f), new Vector3(0.28f, RollDoorWidth + 0.06f, 0.28f), Quaternion.Euler(0f, 0f, 90f), Mat("RollDoor"));
            foreach (var side in new[] { -1f, 1f })
                Seen("Bracket", door, new Vector3(side * (RollDoorWidth / 2f + 0.05f), height + 0.13f, -0.2f), new Vector3(0.03f, 0.32f, 0.3f), metal);
            Beam("Chain", door, new Vector3(RollDoorWidth / 2f - 0.12f, height, -0.34f), new Vector3(RollDoorWidth / 2f - 0.12f, 0.95f, -0.34f), 0.012f, Mat("Brass"));
            foreach (var side in new[] { -1f, 1f })
                Seen("Handle", door, new Vector3(0f, 0.36f, side * 0.13f), new Vector3(0.3f, 0.035f, 0.04f), metal);
            Seen("Ramp", door, new Vector3(0f, 0.014f, 0.45f), new Vector3(RollDoorWidth + 0.3f, 0.05f, 0.8f), Mat("Concrete"));
        }

        // A board with holes and what hangs from it, over nothing: the floor under it is where one walks.
        private static void DressToolWall(Transform wall, float insideLeft)
        {
            var steel = Mat("Tray");
            var handle = Mat("ShirtRed");
            wall.localPosition = new Vector3(insideLeft, 1.55f, 0.35f);
            Seen("Board", wall, new Vector3(0.015f, 0f, 0f), new Vector3(0.03f, 0.92f, 1.5f), Mat("Pegboard"));
            foreach (var y in new[] { -0.47f, 0.47f }) Seen("Edge", wall, new Vector3(0.02f, y, 0f), new Vector3(0.045f, 0.04f, 1.56f), Mat("DarkWood"));
            foreach (var z in new[] { -0.77f, 0.77f }) Seen("Edge", wall, new Vector3(0.02f, 0f, z), new Vector3(0.045f, 0.98f, 0.04f), Mat("DarkWood"));

            var hammer = Tool("Hammer", -0.58f, 0.1f);
            Beam("Handle", hammer, new Vector3(0f, -0.2f, 0f), new Vector3(0f, 0.12f, 0f), 0.028f, Mat("Wood"));
            Seen("Head", hammer, new Vector3(0f, 0.13f, 0f), new Vector3(0.045f, 0.05f, 0.15f), steel);
            var saw = Tool("Saw", -0.22f, 0.16f);
            Solid("Blade", saw, new Vector3(0f, -0.02f, 0.04f), ArtMeshes.Box(new Vector3(0.006f, 0.1f, 0.36f)), steel).transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            Seen("Handle", saw, new Vector3(0f, 0.01f, -0.2f), new Vector3(0.03f, 0.13f, 0.09f), handle);
            foreach (var (z, length) in new[] { (0.2f, 0.17f), (0.29f, 0.2f), (0.38f, 0.23f) })
            {
                var wrench = Tool("Wrench", z, 0.12f);
                Seen("Bar", wrench, new Vector3(0f, -length / 2f, 0f), new Vector3(0.012f, length, 0.024f), steel);
                foreach (var end in new[] { 0f, -length })
                    Cylinder("End", wrench, new Vector3(0f, end, 0f), new Vector3(0.05f, 0.014f, 0.05f), Quaternion.Euler(0f, 0f, 90f), steel);
            }

            for (var i = 0; i < 4; i++)
            {
                var driver = Tool("Screwdriver", -0.5f + i * 0.1f, -0.2f);
                Beam("Handle", driver, new Vector3(0f, 0f, 0f), new Vector3(0f, 0.09f, 0f), 0.028f, Mat(i % 2 == 0 ? "Petals" : "JarBlue"));
                Beam("Tip", driver, new Vector3(0f, -0.1f, 0f), Vector3.zero, 0.009f, steel);
            }

            Cylinder("Cable", wall, new Vector3(0.05f, -0.2f, 0.42f), new Vector3(0.26f, 0.05f, 0.26f), Quaternion.Euler(0f, 0f, 90f), Mat("WarningPaint"));
            Cylinder("Cable Hole", wall, new Vector3(0.052f, -0.2f, 0.42f), new Vector3(0.14f, 0.052f, 0.14f), Quaternion.Euler(0f, 0f, 90f), Mat("Pegboard"));

            Transform Tool(string name, float z, float y)
            {
                var tool = Group(name, wall);
                tool.localPosition = new Vector3(0.05f, y, z);
                return tool;
            }
        }

        // Metal shelves in the front corner, with what every garage ends up keeping.
        private static void DressRack(Transform rack, float insideLeft)
        {
            const float width = 1.15f, depth = 0.38f;
            rack.localPosition = new Vector3(insideLeft + 0.22f, 0.05f, 1.75f);
            var metal = Mat("Tray");
            foreach (var x in new[] { -0.5f, 0.5f })
            foreach (var z in new[] { -0.5f, 0.5f })
                Seen("Post", rack, new Vector3(x * depth, 0.95f, z * width), new Vector3(0.035f, 1.9f, 0.035f), metal);
            foreach (var y in new[] { 0.18f, 0.72f, 1.26f, 1.8f })
                Seen("Shelf", rack, new Vector3(0f, y, 0f), new Vector3(depth, 0.03f, width), metal);
            // One solid for all of it: nobody has to squeeze between the shelves.
            Limit("Shape", rack, new Vector3(0f, 0.95f, 0f), new Vector3(depth + 0.03f, 1.9f, width + 0.03f));

            foreach (var (y, z, size, material) in new[]
                     {
                         (0.195f, -0.28f, new Vector3(0.32f, 0.3f, 0.44f), "Cardboard"), (0.195f, 0.28f, new Vector3(0.3f, 0.24f, 0.36f), "Wood"),
                         (0.735f, -0.3f, new Vector3(0.28f, 0.2f, 0.4f), "ShirtRed"), (1.275f, 0.25f, new Vector3(0.3f, 0.26f, 0.42f), "Cardboard"),
                         (1.815f, 0f, new Vector3(0.32f, 0.2f, 0.6f), "Cardboard")
                     })
            {
                Seen("Box", rack, new Vector3(0f, y + size.y / 2f, z), size, Mat(material));
                if (material == "Cardboard") Seen("Tape", rack, new Vector3(0f, y + size.y / 2f, z), new Vector3(size.x + 0.004f, size.y + 0.004f, 0.05f), Mat("Tape"));
            }

            foreach (var (y, z, material) in new[] { (0.735f, 0.08f, "JarBlue"), (0.735f, 0.27f, "JarGreen"), (0.735f, 0.45f, "Petals"), (1.275f, -0.38f, "JarRed"), (1.275f, -0.16f, "Trim") })
            {
                Cylinder("Paint Can", rack, new Vector3(0f, y + 0.09f, z), new Vector3(0.16f, 0.18f, 0.16f), Quaternion.identity, Mat("Tray"));
                Cylinder("Label", rack, new Vector3(0f, y + 0.09f, z), new Vector3(0.163f, 0.1f, 0.163f), Quaternion.identity, Mat(material));
            }
        }

        private static GameObject CreateGarageLamp()
        {
            var lamp = new GameObject("GarageLamp");
            var metal = Mat("DarkMetal");
            foreach (var x in new[] { -0.4f, 0.4f }) Quiet(Seen("Cable", lamp.transform, new Vector3(x, 2.62f, 0f), new Vector3(0.012f, 0.2f, 0.012f), metal));
            Quiet(Seen("Shade", lamp.transform, new Vector3(0f, 2.51f, 0f), new Vector3(1.15f, 0.05f, 0.24f), Mat("Trim")));
            // No shadows, and short enough to stay in its half of the garage.
            AddBulb(lamp.transform, new Vector3(0f, 2.47f, 0f), 0.05f, intensity: 9.5f, range: 3.5f, angle: 170f);
            var tube = lamp.transform.Find("Lamp");
            tube.localScale = new Vector3(0.98f, 0.12f, 0.05f);
            lamp.transform.Find("Bulb").localScale = new Vector3(0.96f, 0.047f, 0.11f);
            return lamp;
        }

        private static GarageDoor BuildGarageDoor(Transform door, GameTextSO texts, GameSession session, AudioService sounds)
        {
            const float width = 1.09f, height = 2.12f;
            // On the garage side of the wall, so that it can rest against it.
            door.localPosition = new Vector3(-3.1f, 0.03f, 0.205f);
            var hinge = Group("Hinge", door);
            var paint = Mat("Door");
            var trim = Mat("Trim");
            var leaf = Box("Leaf", hinge, new Vector3(0f, height / 2f, width / 2f), new Vector3(0.045f, height, width), paint);
            leaf.layer = GameLayers.Interactable;
            foreach (var y in new[] { 0.55f, 1.52f })
            {
                Seen("Inset", hinge, new Vector3(0f, y, width / 2f), new Vector3(0.054f, y < 1f ? 0.74f : 0.86f, 0.78f), trim);
                Seen("Panel", hinge, new Vector3(0f, y, width / 2f), new Vector3(0.062f, y < 1f ? 0.66f : 0.78f, 0.7f), paint);
            }

            foreach (var y in new[] { 0.25f, 1.05f, 1.87f })
                Cylinder("Hinge Pin", hinge, new Vector3(-0.025f, y, 0.005f), new Vector3(0.026f, 0.13f, 0.026f), Quaternion.identity, Mat("Brass"));
            foreach (var side in new[] { -1f, 1f })
            {
                Seen("Lock Plate", hinge, new Vector3(side * 0.025f, 1.0f, width - 0.09f), new Vector3(0.008f, 0.2f, 0.055f), Mat("Brass"));
                Cylinder("Handle Neck", hinge, new Vector3(side * 0.045f, 1.03f, width - 0.09f), new Vector3(0.02f, 0.05f, 0.02f), Quaternion.Euler(0f, 0f, 90f), Mat("Brass"));
                Beam("Handle", hinge, new Vector3(side * 0.068f, 1.03f, width - 0.08f), new Vector3(side * 0.068f, 1.025f, width - 0.21f), 0.022f, Mat("Brass"));
            }

            // At eye level, for whoever comes from the bedroom.
            var sign = Group("Sign", hinge);
            sign.localPosition = new Vector3(0.036f, 1.62f, width / 2f);
            Seen("Board", sign, Vector3.zero, new Vector3(0.016f, 0.2f, 0.56f), Mat("Petals"));
            WorldText("Text", sign, new Vector3(0.0095f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f), new Vector2(0.54f, 0.18f), texts.GarageSign, 1.1f, Ink)
                .fontStyle = FontStyles.Bold;

            // A small light on the frame, and a padlock that goes away with the red one.
            var box = Seen("Light Box", door, new Vector3(0.215f, 1.4f, width + 0.05f), new Vector3(0.03f, 0.13f, 0.07f), Mat("DarkMetal"));
            var locked = Group("Locked", door).gameObject;
            var unlocked = Group("Unlocked", door).gameObject;
            var light = box.transform.localPosition + new Vector3(0.016f, 0f, 0f);
            Quiet(Ball("Light", locked.transform, light, Vector3.one * 0.045f, Mat("LightRed")).gameObject);
            Quiet(Ball("Light", unlocked.transform, light, Vector3.one * 0.045f, Mat("LightGreen")).gameObject);
            Seen("Hasp", locked.transform, new Vector3(0.035f, 1.2f, width - 0.06f), new Vector3(0.012f, 0.045f, 0.2f), Mat("Tray"));
            Seen("Padlock", locked.transform, new Vector3(0.062f, 1.13f, width - 0.1f), new Vector3(0.04f, 0.085f, 0.085f), Mat("Brass"));
            foreach (var z in new[] { -0.026f, 0.026f })
                Beam("Shackle", locked.transform, new Vector3(0.062f, 1.16f, width - 0.1f + z), new Vector3(0.062f, 1.215f, width - 0.1f + z), 0.012f, Mat("Tray"));
            Beam("Shackle", locked.transform, new Vector3(0.062f, 1.215f, width - 0.131f), new Vector3(0.062f, 1.215f, width - 0.069f), 0.012f, Mat("Tray"));
            Cylinder("Keyhole", locked.transform, new Vector3(0.083f, 1.125f, width - 0.1f), new Vector3(0.016f, 0.002f, 0.016f), Quaternion.Euler(0f, 0f, 90f), Mat("Powder"));

            var component = door.gameObject.AddComponent<GarageDoor>();
            var so = new SerializedObject(component);
            Assign(so, "session", session);
            Assign(so, "skill", AssetDatabase.LoadAssetAtPath<SkillNodeSO>($"{Root}/Data/Skills/Bombs.asset"));
            Assign(so, "texts", texts);
            Assign(so, "sounds", sounds);
            Assign(so, "hinge", hinge);
            Assign(so, "leaf", leaf.GetComponent<Collider>());
            Assign(so, "lockedLook", locked);
            Assign(so, "unlockedLook", unlocked);
            so.FindProperty("inside").boundsValue = InsideOfGarage;
            so.ApplyModifiedPropertiesWithoutUndo();
            return component;
        }

        private static void BuildSecondBench(Transform bench, GameTextSO texts, GameSession session, TestZone testZone, AudioService sounds, ShellSO capsule)
        {
            const float supplyZ = 2.24f;
            var capsuleSize = new Vector3(0.09f, 0.052f, 0.052f);
            var pill = CarryableBody("Capsule", bench, capsuleSize);
            BombWhole("Visual", pill.transform, Vector3.zero, Quaternion.Euler(0f, 0f, 90f));
            Supply(pill, capsule, -0.84f, capsuleSize.y);

            Jar("BlackPowder", -0.56f, "Powder");
            Jar("PigmentRed", -0.28f, "JarRed");
            Jar("PigmentGreen", 0f, "JarGreen");
            Jar("PigmentBlue", 0.28f, "JarBlue");

            var stackSize = new Vector3(0.05f, 0.03f, 0.05f);
            var stack = CarryableBody("Separator", bench, stackSize);
            Cylinder("Visual", stack.transform, Vector3.zero, stackSize, Quaternion.identity, Mat("Paper"));
            Supply(stack, capsule.Separator, 0.56f, stackSize.y);

            var fuseSize = new Vector3(0.12f, 0.014f, 0.014f);
            var cord = CarryableBody("Fuse", bench, fuseSize);
            Cylinder("Visual", cord.transform, Vector3.zero, new Vector3(fuseSize.y, fuseSize.x, fuseSize.z), Quaternion.Euler(0f, 0f, 90f), Mat("Fuse"));
            Supply(cord, AssetDatabase.LoadAssetAtPath<FuseSO>($"{Root}/Data/Fuses/GreenFuse.asset"), 0.84f, fuseSize.y);

            var station = BuildStation(bench, new Vector3(0f, DeskTop, 1.84f), texts, session, testZone, capsule, ShapeCapsule);
            BuildDiscardTray(bench, new Vector3(-0.31f, DeskTop, 1.84f), station, texts);

            void Jar(string file, float x, string material)
            {
                var chemical = AssetDatabase.LoadAssetAtPath<ChemicalSO>($"{Root}/Data/Chemicals/{file}.asset");
                var size = new Vector3(0.08f, 0.1f, 0.08f);
                var jar = CarryableBody($"{file} Jar", bench, size);
                Cylinder("Visual", jar.transform, Vector3.zero, size, Quaternion.identity, Mat(material));
                DressJar(jar.transform.Find("Visual"), size, GameTextSO.Capitalize(chemical.DisplayName));
                Supply(jar, chemical, x, size.y);
            }

            void Supply(GameObject item, CraftComponentSO component, float x, float height)
            {
                Part(item, component, texts, session, sounds, bench.TransformPoint(new Vector3(x, DeskTop, supplyZ)), height);
                SupplyTag(bench, x, component, 0.25f);
            }
        }

        private static RecipeGuideSO CreateBombGuide(ShellSO capsule)
        {
            var guide = LoadOrCreate<RecipeGuideSO>($"{Root}/Data/Guides/ColorBomb.asset", so =>
            {
                Assign(so, "shell", capsule);
                Assign(so, "fuse", AssetDatabase.LoadAssetAtPath<FuseSO>($"{Root}/Data/Fuses/GreenFuse.asset"));
                so.FindProperty("chambers").arraySize = 1;
                var mix = new[] { ("BlackPowder", 1), ("PigmentRed", 2), ("PigmentBlue", 1) };
                so.FindProperty("chambers.Array.data[0].doses").arraySize = mix.Length;
                for (var i = 0; i < mix.Length; i++)
                {
                    var dose = $"chambers.Array.data[0].doses.Array.data[{i}]";
                    Assign(so, $"{dose}.chemical", AssetDatabase.LoadAssetAtPath<ChemicalSO>($"{Root}/Data/Chemicals/{mix[i].Item1}.asset"));
                    so.FindProperty($"{dose}.count").intValue = mix[i].Item2;
                }
            });
            ReplaceStep(guide, "Desbloqueá Bombas con [Tab]: se abre el Banco 2", "Desbloqueá Bombas con [Tab]: destraba la puerta del garage");
            WriteStepsIfMissing(guide, "Desbloqueá Bombas con [Tab]: destraba la puerta del garage", "Poné la cápsula y mantené para abrirla",
                "Cargá pólvora y colores: se mezclan, y sin pólvora no explota", "Con un separador, otra etapa con su propio color",
                "Mantené para cerrarla y poné la mecha", "Al patio: la punta se ilumina y después explota");
            return guide;
        }
    }
}
