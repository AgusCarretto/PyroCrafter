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
    /// The second product line: its materials, its firework, and the room with the second bench, walled up until it is unlocked.
    /// The room is on the side of the house away from the bed and the door, and outside of the yard and the sidewalk.
    /// </summary>
    public static partial class Phase1SceneBuilder
    {
        // Seen from inside. The wall shared with the house is at x = -3.
        private const float AnnexLeft = -6.275f, AnnexBack = -1.5f, AnnexFront = 2.5f, AnnexHeight = 2.5f;
        private const float BenchX = -4.65f;
        private static readonly Opening AnnexDoor = new(0.2f, 1.3f, 0f, 2.15f);

        private static ShellSO CreateCapsule(GameTextSO texts)
        {
            var skill = AssetDatabase.LoadAssetAtPath<SkillNodeSO>($"{Root}/Data/Skills/Bombs.asset");
            Pigment("PigmentRed", "pigment_red", "pigmento rojo", "R", new Color(4.4f, 0.12f, 0.1f));
            Pigment("PigmentGreen", "pigment_green", "pigmento verde", "V", new Color(0.5f, 4.6f, 0.7f));
            Pigment("PigmentBlue", "pigment_blue", "pigmento azul", "A", new Color(0.45f, 1.1f, 6f));
            return LoadOrCreate<ShellSO>($"{Root}/Data/Shells/PlasticCapsule.asset", so =>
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
                Assign(so, "fireworkPrefab", LoadOrCreatePrefab("ColorBomb", () => CreateColorBomb(texts)));
            });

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

        private static GameObject CreateColorBomb(GameTextSO texts)
        {
            var item = CarryableBody("ColorBomb", null, new Vector3(0.054f, 0.09f, 0.054f));
            Pill("Capsule", item.transform, Vector3.zero, Quaternion.identity);
            Ball("Bulb", item.transform, new Vector3(0f, 0.046f, 0f), Vector3.one * 0.016f, Mat("Trim"));
            Cylinder("Fuse", item.transform, new Vector3(0.004f, 0.064f, 0f), new Vector3(0.006f, 0.032f, 0.006f), Quaternion.Euler(0f, 0f, -14f), Mat("Fuse"));
            var tip = Group("Fuse Tip", item.transform);
            tip.localPosition = new Vector3(0.008f, 0.08f, 0f);

            // From the top down, which is the order they go off in.
            var looks = new[] { Bands("Band", 0f), Bands("Double Band", 0.009f, -0.009f), Bands("Triple Band", 0.0145f, 0f, -0.0145f) };
            var so = new SerializedObject(item.AddComponent<FireworkItem>());
            Assign(so, "texts", texts);
            Assign(so, "fuseTip", tip);
            AssignAll(so, "chamberLooks", looks);
            so.ApplyModifiedPropertiesWithoutUndo();
            return item;

            GameObject Bands(string name, params float[] heights)
            {
                var group = Group(name, item.transform);
                foreach (var height in heights)
                    Cylinder("Stage", group, new Vector3(0f, height, 0f), new Vector3(0.056f, 0.011f, 0.056f), Quaternion.identity, Mat("Paper"));
                return group.gameObject;
            }
        }

        // 9 cm tall and 5 wide, like the finished firework.
        private static GameObject Pill(string name, Transform parent, Vector3 position, Quaternion rotation)
        {
            var pill = Decoration(GameObject.CreatePrimitive(PrimitiveType.Capsule));
            pill.name = name;
            pill.transform.SetParent(parent, false);
            pill.transform.SetLocalPositionAndRotation(position, rotation);
            pill.transform.localScale = new Vector3(0.052f, 0.045f, 0.052f);
            pill.GetComponent<MeshRenderer>().sharedMaterial = Mat("Capsule");
            return pill;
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
        private static RecipeGuideSO BuildAnnex(Transform annex, Transform open, GameTextSO texts, GameSession session, TestZone testZone, AudioService sounds)
        {
            var capsule = CreateCapsule(texts);
            var closed = Group("Closed", annex);
            Box("Wall Left", closed, new Vector3(-3f, WallHeight / 2f, 0f), new Vector3(WallThickness, WallHeight, 5f), Mat("Wall"));
            Seen("Skirting", closed, new Vector3(-2.91f, 0.1f, 0f), new Vector3(0.025f, 0.1f, 4.84f), Mat("Trim"));
            Seen("Plinth", closed, new Vector3(-3.09f, 0.14f, 0f), new Vector3(0.05f, 0.28f, 5.22f), Mat("Concrete"));

            BuildAnnexRoom(Group("Room", open));
            DressAnnex(Group("Details", open), texts);
            BuildSecondBench(Group("Bench 2", open), texts, session, testZone, sounds, capsule);
            return CreateBombGuide(capsule);
        }

        private static void BuildExpansion(Transform annex, GameSession session, CharacterController player)
        {
            var open = annex.Find("Open");
            var arrival = Group("Arrival", open);
            arrival.localPosition = new Vector3(BenchX, 0.06f, 0.6f);
            // Up to the shared wall, and past the others by the width of the player.
            var footprint = new Bounds();
            footprint.SetMinMax(new Vector3(AnnexLeft - 0.4f, -1f, AnnexBack - 0.4f), new Vector3(-2.9f, AnnexHeight, AnnexFront + 0.4f));

            var so = new SerializedObject(annex.gameObject.AddComponent<WorkshopExpansion>());
            Assign(so, "session", session);
            Assign(so, "skill", AssetDatabase.LoadAssetAtPath<SkillNodeSO>($"{Root}/Data/Skills/Bombs.asset"));
            Assign(so, "closed", annex.Find("Closed").gameObject);
            Assign(so, "open", open.gameObject);
            Assign(so, "player", player);
            so.FindProperty("footprint").boundsValue = footprint;
            Assign(so, "arrival", arrival);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildAnnexRoom(Transform parent)
        {
            var walls = Mat("Wall");
            const float width = -3f - AnnexLeft, middleX = (AnnexLeft - 3f) / 2f, middleZ = (AnnexBack + AnnexFront) / 2f, depth = AnnexFront - AnnexBack;
            WallAlong("House Wall", parent, alongX: false, -3f, -2.5f, 2.5f, WallHeight, walls, AnnexDoor);
            // The corners belong to the side wall.
            const float corner = WallThickness / 2f;
            WallAlong("Front Wall", parent, alongX: true, AnnexFront, AnnexLeft + corner, -3f - corner, AnnexHeight, walls,
                new Opening(BenchX - 0.8f, BenchX + 0.8f, 1.05f, 2.1f));
            WallAlong("Back Wall", parent, alongX: true, AnnexBack, AnnexLeft + corner, -3f - corner, AnnexHeight, walls);
            WallAlong("Side Wall", parent, alongX: false, AnnexLeft, AnnexBack - corner, AnnexFront + corner, AnnexHeight, walls);

            Box("Annex Floor", parent, new Vector3(middleX, 0f, middleZ), new Vector3(width, 0.1f, depth), Mat("Floor"));
            Box("Annex Roof", parent, new Vector3(middleX - 0.12f, AnnexHeight + 0.07f, middleZ), new Vector3(width + 0.09f, 0.14f, depth + 0.5f), Mat("Trim"));

            Box("Bench Top", parent, new Vector3(BenchX, DeskTop - 0.03f, 2.02f), new Vector3(2.1f, 0.06f, 0.75f), Mat("Plastic"));
            foreach (var x in new[] { -0.98f, 0.98f })
                Box("Bench Leg", parent, new Vector3(BenchX + x, (DeskTop - 0.01f) / 2f, 2.02f), new Vector3(0.06f, DeskTop - 0.07f, 0.68f), Mat("DarkMetal"));
        }

        private static void DressAnnex(Transform parent, GameTextSO texts)
        {
            const float insideLeft = AnnexLeft + WallThickness / 2f, houseSide = -3f - WallThickness / 2f, floorTop = 0.05f;
            const float middleX = (insideLeft + houseSide) / 2f, middleZ = (AnnexBack + AnnexFront) / 2f, width = houseSide - insideLeft, depth = AnnexFront - AnnexBack;
            var trim = Mat("Trim");
            var stone = Mat("Concrete");
            Seen("Ceiling", parent, new Vector3(middleX, AnnexHeight - 0.015f, middleZ), new Vector3(width, 0.03f, depth - WallThickness), Mat("Ceiling"));
            Seen("Roof Tiles", parent, new Vector3(middleX - 0.12f, AnnexHeight + 0.155f, middleZ), new Vector3(width + 0.1f, 0.04f, depth + 0.42f), Mat("Roof"));

            // The way in, framed on both sides, with the skirting of the bedroom up to it.
            const float doorMiddle = 0.75f, doorWidth = 1.1f;
            foreach (var side in new[] { -0.5f, 0.5f })
                Seen("Jamb", parent, new Vector3(-3f, 1.075f, doorMiddle + side * (doorWidth + 0.08f)), new Vector3(0.2f, 2.15f, 0.09f), trim);
            Seen("Lintel", parent, new Vector3(-3f, 2.195f, doorMiddle), new Vector3(0.2f, 0.09f, doorWidth + 0.17f), trim);
            Seen("Threshold", parent, new Vector3(-3f, 0.05f, doorMiddle), new Vector3(0.18f, 0.02f, doorWidth), Mat("DarkWood"));
            foreach (var x in new[] { -2.91f, houseSide - 0.012f })
            foreach (var (from, to) in new[] { (x > -3f ? -2.42f : AnnexBack + 0.08f, 0.11f), (1.39f, 2.42f) })
                Seen("Skirting", parent, new Vector3(x, 0.1f, (from + to) / 2f), new Vector3(0.025f, 0.1f, to - from), trim);
            Seen("Skirting", parent, new Vector3(insideLeft + 0.012f, 0.1f, middleZ), new Vector3(0.025f, 0.1f, depth - 0.16f), trim);
            foreach (var z in new[] { AnnexBack + 0.088f, AnnexFront - 0.088f })
                Seen("Skirting", parent, new Vector3(middleX, 0.1f, z), new Vector3(width, 0.1f, 0.025f), trim);

            Seen("Plinth", parent, new Vector3(AnnexLeft - 0.09f, 0.14f, middleZ), new Vector3(0.05f, 0.28f, depth + 0.22f), stone);
            foreach (var z in new[] { AnnexBack - 0.09f, AnnexFront + 0.09f })
                Seen("Plinth", parent, new Vector3((AnnexLeft - 3.1f) / 2f - 0.05f, 0.14f, z), new Vector3(-3.1f - AnnexLeft + 0.1f, 0.28f, 0.05f), stone);
            Seen("Plinth", parent, new Vector3(-3.09f, 0.14f, (-2.61f + AnnexBack) / 2f), new Vector3(0.05f, 0.28f, AnnexBack + 2.61f), stone);

            DressWindow(Group("Window", parent), BenchX);
            Seen("Bench Edge", parent, new Vector3(BenchX, DeskTop - 0.03f, 1.64f), new Vector3(2.12f, 0.064f, 0.02f), Mat("JarBlue"));
            Seen("Bench Apron", parent, new Vector3(BenchX, DeskTop - 0.13f, 2.32f), new Vector3(1.9f, 0.13f, 0.03f), Mat("DarkMetal"));
            Seen("Work Mat", parent, new Vector3(BenchX, DeskTop + 0.001f, 1.87f), new Vector3(1.1f, 0.003f, 0.42f), Mat("Powder"));
            Seen("Floor Mat", parent, new Vector3(BenchX, floorTop + 0.006f, 1.1f), new Vector3(1.6f, 0.012f, 0.8f), Mat("Mat"));

            // Facing the way in, so it says what this is from the bedroom.
            var sign = Group("Bench Sign", parent);
            sign.localPosition = new Vector3(insideLeft + 0.02f, 1.64f, doorMiddle);
            Seen("Board", sign, Vector3.zero, new Vector3(0.03f, 0.34f, 1f), Mat("DarkWood"));
            Seen("Face", sign, new Vector3(0.012f, 0f, 0f), new Vector3(0.02f, 0.28f, 0.94f), Mat("Petals"));
            WorldText("Text", sign, new Vector3(0.024f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f), new Vector2(0.9f, 0.26f), texts.SecondBenchSign, 1.8f, Ink)
                .fontStyle = FontStyles.Bold;

            var shelf = Group("Wall Shelf", parent);
            shelf.localPosition = new Vector3(insideLeft + 0.12f, 1.12f, doorMiddle);
            Seen("Board", shelf, Vector3.zero, new Vector3(0.24f, 0.035f, 1.2f), Mat("Wood"));
            foreach (var z in new[] { -0.45f, 0.45f }) Seen("Bracket", shelf, new Vector3(-0.03f, -0.08f, z), new Vector3(0.16f, 0.13f, 0.03f), Mat("DarkMetal"));
            var jars = new[] { "JarRed", "JarGold", "JarGreen", "JarBlue" };
            for (var i = 0; i < jars.Length; i++)
            {
                var z = (i - 1.5f) * 0.28f;
                Cylinder("Glass", shelf, new Vector3(0f, 0.1f, z), new Vector3(0.14f, 0.165f, 0.14f), Quaternion.identity, Mat(jars[i]));
                Cylinder("Lid", shelf, new Vector3(0f, 0.196f, z), new Vector3(0.15f, 0.028f, 0.15f), Quaternion.identity, Mat("Brass"));
            }

            // In the corner nobody walks through.
            foreach (var (x, y, z, size) in new[] { (0.36f, 0.2f, 0.36f, 0.4f), (0.34f, 0.55f, 0.35f, 0.3f), (0.84f, 0.17f, 0.32f, 0.34f) })
            {
                var at = new Vector3(insideLeft + x, floorTop + y, AnnexBack + z);
                Box("Crate", parent, at, new Vector3(size * 1.15f, size, size), Mat("Cardboard"));
                Seen("Tape", parent, at, new Vector3(0.06f, size + 0.004f, size + 0.004f), Mat("Tape"));
            }
        }

        private static GameObject CreateAnnexLamp()
        {
            var lamp = new GameObject("AnnexLamp");
            Quiet(Seen("Cable", lamp.transform, new Vector3(0f, 2.4f, 0f), new Vector3(0.014f, 0.16f, 0.014f), Mat("DarkMetal")));
            Quiet(Solid("Shade", lamp.transform, new Vector3(0f, 2.18f, 0f), ArtMeshes.Cone(0.2f, 0.06f, 0.16f), Mat("JarBlue")));
            // No shadows, and short enough to stay in its room.
            AddBulb(lamp.transform, new Vector3(0f, 2.16f, 0f), 0.11f, intensity: 7.5f, range: 3.2f, angle: 170f);
            return lamp;
        }

        private static void BuildSecondBench(Transform bench, GameTextSO texts, GameSession session, TestZone testZone, AudioService sounds, ShellSO capsule)
        {
            const float supplyZ = 2.24f;
            bench.localPosition = new Vector3(BenchX, 0f, 0f);

            var capsuleSize = new Vector3(0.09f, 0.052f, 0.052f);
            var pill = CarryableBody("Capsule", bench, capsuleSize);
            Pill("Visual", pill.transform, Vector3.zero, Quaternion.Euler(0f, 0f, 90f));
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

        // In a ring that holds it upright, with the other half next to it while it is open.
        private static StationShape ShapeCapsule(Transform work)
        {
            const float radius = 0.026f, rim = 0.055f;
            var plastic = Mat("Capsule");
            var flat = Group("Closed Capsule", work);
            Pill("Pill", flat, new Vector3(0f, radius, 0f), Quaternion.Euler(0f, 0f, 90f));

            var open = Half("Open Capsule", rim);
            Ball("Bottom", open, new Vector3(0f, radius, 0f), Vector3.one * (radius * 2f), plastic);
            Cylinder("Body", open, new Vector3(0f, (radius + rim) / 2f, 0f), new Vector3(radius * 2f, rim - radius, radius * 2f), Quaternion.identity, plastic);
            Cylinder("Mouth", open, new Vector3(0f, rim, 0f), new Vector3(0.045f, 0.001f, 0.045f), Quaternion.identity, Mat("Powder"));
            Ball("Lid", open, new Vector3(-0.075f, 0f, 0.02f), Vector3.one * (radius * 2f), plastic);
            var powder = Ball("Powder", open, new Vector3(0f, rim, 0f), new Vector3(0.044f, 0.01f, 0.044f), Mat("Powder"));

            var disc = Group("Separator", open);
            Cylinder("Disc", disc, new Vector3(0f, rim, 0f), new Vector3(0.05f, 0.004f, 0.05f), Quaternion.identity, Mat("Paper"));
            var rings = new GameObject[2];
            for (var i = 0; i < rings.Length; i++)
            {
                rings[i] = Group($"Chamber Ring {i + 1}", open).gameObject;
                Cylinder("Ring", rings[i].transform, new Vector3(0f, 0.03f + i * 0.013f, 0f), new Vector3(0.055f, 0.006f, 0.055f), Quaternion.identity, Mat("Paper"));
            }

            var closed = Half("Sealed Capsule", 0.09f);
            Pill("Pill", closed, new Vector3(0f, 0.045f, 0f), Quaternion.identity);
            Ball("Bulb", closed, new Vector3(0f, 0.091f, 0f), Vector3.one * 0.016f, Mat("Trim"));
            return new StationShape { Flat = flat, Open = open, Closed = closed, Powder = powder, Separator = disc, Rings = rings, MoundPerDose = 0.007f };

            Transform Half(string name, float height)
            {
                var half = Group(name, work);
                Cylinder("Holder", half, new Vector3(0f, 0.005f, 0f), new Vector3(0.062f, 0.01f, 0.062f), Quaternion.identity, Mat("DarkMetal"));
                MakeAimable(half, new Vector3(radius * 2f, height, radius * 2f));
                return half;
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
            WriteStepsIfMissing(guide, "Desbloqueá Bombas con [Tab]: se abre el Banco 2", "Poné la cápsula y mantené para abrirla",
                "Cargá pólvora y colores: se mezclan, y sin pólvora no explota", "Con un separador, otra etapa con su propio color",
                "Mantené para cerrarla y poné la mecha", "Al patio: la punta se ilumina y después explota");
            return guide;
        }
    }
}
