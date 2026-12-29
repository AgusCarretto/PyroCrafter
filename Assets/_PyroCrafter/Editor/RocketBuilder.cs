using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Workshop;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// The third product line: its materials, its firework, the bench against the back wall of the annex, and the stand it flies from.
    /// </summary>
    public static partial class Phase1SceneBuilder
    {
        // From the foot of the stick to the tip of the nose. The shelves of the stand leave 31 cm.
        private const float RocketHeight = 0.25f;
        private const float RocketTubeWidth = 0.03f, RocketTubeHeight = 0.095f, RocketNoseHeight = 0.03f;

        private static ShellSO CreateRocketTube(GameTextSO texts)
        {
            var skill = AssetDatabase.LoadAssetAtPath<SkillNodeSO>($"{Root}/Data/Skills/Rockets.asset");
            var stick = LoadOrCreate<GuideStickSO>($"{Root}/Data/Sticks/GuideStick.asset", so =>
            {
                so.FindProperty("id").stringValue = "guide_stick";
                so.FindProperty("displayName").stringValue = "varilla guía";
                Assign(so, "requiredSkill", skill);
                so.FindProperty("value").intValue = 6;
            });
            LoadOrCreate<ChemicalSO>($"{Root}/Data/Chemicals/WhistleMix.asset", so =>
            {
                so.FindProperty("id").stringValue = "whistle_mix";
                so.FindProperty("displayName").stringValue = "silbido";
                Assign(so, "requiredSkill", AssetDatabase.LoadAssetAtPath<SkillNodeSO>($"{Root}/Data/Skills/RocketsWhistle.asset"));
                so.FindProperty("sparkColor").colorValue = new Color(3f, 3.1f, 3.4f);
                so.FindProperty("value").intValue = 24;
                so.FindProperty("isWhistle").boolValue = true;
                so.FindProperty("symbol").stringValue = "S";
            });
            return LoadOrCreate<ShellSO>($"{Root}/Data/Shells/RocketTube.asset", so =>
            {
                so.FindProperty("id").stringValue = "rocket_tube";
                so.FindProperty("displayName").stringValue = "tubo de vuelo";
                Assign(so, "requiredSkill", skill);
                so.FindProperty("productName").stringValue = "cañita";
                so.FindProperty("isFeminine").boolValue = true;
                so.FindProperty("kind").intValue = (int)ShellKind.Rocket;
                so.FindProperty("value").intValue = 40;
                so.FindProperty("stageValue").intValue = 40;
                so.FindProperty("xpMultiplier").floatValue = 7f;
                so.FindProperty("maxDoses").intValue = 6;
                so.FindProperty("isThrowable").boolValue = false;
                Assign(so, "separator", AssetDatabase.LoadAssetAtPath<SeparatorSO>($"{Root}/Data/Separators/PaperDisc.asset"));
                Assign(so, "stick", stick);
                Assign(so, "fireworkPrefab", LoadOrCreatePrefab("SkyRocket", () => CreateSkyRocket(texts)));
            });
        }

        private static GameObject CreateSkyRocket(GameTextSO texts)
        {
            // Wide enough to stand on the ground, where it can also be lit.
            var item = CarryableBody("SkyRocket", null, new Vector3(0.044f, RocketHeight, 0.044f));
            RocketBody(item.transform, RocketHeight / 2f, withStick: true);
            var tail = RocketHeight / 2f - RocketNoseHeight - RocketTubeHeight;
            Cylinder("Fuse", item.transform, new Vector3(-0.006f, tail - 0.014f, 0f), new Vector3(0.006f, 0.034f, 0.006f), Quaternion.Euler(0f, 0f, -14f), Mat("Fuse"));
            var tip = Group("Fuse Tip", item.transform);
            tip.localPosition = new Vector3(-0.01f, tail - 0.03f, 0f);

            // From the nose down, which is the order they were loaded in.
            var looks = new[] { Bands("Band", 0f), Bands("Double Band", 0.012f, -0.012f) };
            var whistle = Group("Whistle", item.transform);
            Cylinder("Ring", whistle, new Vector3(0f, tail + 0.008f, 0f), new Vector3(0.034f, 0.014f, 0.034f), Quaternion.identity, Mat("Brass"));

            var so = new SerializedObject(item.AddComponent<FireworkItem>());
            Assign(so, "texts", texts);
            Assign(so, "fuseTip", tip);
            AssignAll(so, "chamberLooks", looks);
            Assign(so, "whistleLook", whistle.gameObject);
            so.ApplyModifiedPropertiesWithoutUndo();
            return item;

            GameObject Bands(string name, params float[] heights)
            {
                var group = Group(name, item.transform);
                foreach (var height in heights)
                    Cylinder("Stage", group, new Vector3(0f, tail + RocketTubeHeight * 0.58f + height, 0f), new Vector3(0.033f, 0.013f, 0.033f), Quaternion.identity, Mat("Paper"));
                return group.gameObject;
            }
        }

        // Hanging from the tip of its nose, so the same drawing works for the finished one and for the bench.
        private static void RocketBody(Transform parent, float top, bool withStick)
        {
            var tube = top - RocketNoseHeight - RocketTubeHeight / 2f;
            Cylinder("Tube", parent, new Vector3(0f, tube, 0f), new Vector3(RocketTubeWidth, RocketTubeHeight, RocketTubeWidth), Quaternion.identity, Mat("JarBlue"));
            Solid("Nose", parent, new Vector3(0f, top - RocketNoseHeight, 0f), ArtMeshes.Cone(RocketTubeWidth * 0.56f, 0.002f, RocketNoseHeight), Mat("Tube"));
            if (!withStick) return;
            const float length = RocketHeight - RocketNoseHeight - 0.02f;
            Cylinder("Stick", parent, new Vector3(0.018f, top - RocketHeight + length / 2f, 0f), new Vector3(0.007f, length, 0.007f), Quaternion.identity, Mat("Wood"));
        }

        // Opened in place, to keep whatever was tuned by hand in the prefab.
        private static void AddFlightIfMissing(GameObject prefab)
        {
            if (prefab.transform.Find("Rain") != null) return;
            using var scope = new PrefabUtility.EditPrefabContentsScope(AssetDatabase.GetAssetPath(prefab));
            var item = scope.prefabContentsRoot.transform;
            var ember = Mat("Ember");
            var spark = Mat("Spark");

            var trail = Group("Trail", item).gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = ember;
            trail.time = 0.5f;
            trail.minVertexDistance = 0.08f;
            trail.widthCurve = AnimationCurve.Linear(0f, 0.06f, 1f, 0f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.emitting = false;

            var exhaust = Particles("Exhaust", item, ember, 150, new Vector2(0.25f, 0.6f), new Vector2(0.5f, 1.7f), new Vector2(0.012f, 0.03f), 0.5f);
            var burn = exhaust.main;
            burn.loop = true;
            var rate = exhaust.emission;
            rate.rateOverTime = 170f;
            var downwards = exhaust.shape;
            downwards.shapeType = ParticleSystemShapeType.Cone;
            downwards.angle = 20f;
            downwards.radius = 0.008f;
            downwards.rotation = new Vector3(90f, 0f, 0f);
            Stretch(exhaust);

            // They are seen from ten metres away, so each one is much bigger than on the ground.
            var stars = Particles("Stars", item, spark, 150, new Vector2(0.7f, 1.4f), new Vector2(2f, 5f), new Vector2(0.05f, 0.1f), 0.3f);
            Stretch(stars);
            Brake(stars, 0.5f);

            // Opens up, hangs for a moment and comes down slowly. Opaque and thin: it covers half the sky, and see-through it would cost a lot.
            var rain = Particles("Rain", item, spark, 230, new Vector2(2.4f, 4.2f), new Vector2(2.5f, 6f), new Vector2(0.045f, 0.07f), 0.22f);
            var shrink = rain.sizeOverLifetime;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 0.8f), new Keyframe(1f, 0f)));
            Brake(rain, 0.9f);
            var tails = rain.trails;
            tails.enabled = true;
            tails.lifetime = 0.17f;
            tails.minVertexDistance = 0.08f;
            tails.dieWithParticles = false;
            tails.inheritParticleColor = true;
            // Never down to nothing: narrower than a pixel, it would break into dots.
            tails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.8f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
            rain.GetComponent<ParticleSystemRenderer>().trailMaterial = spark;

            var flight = item.gameObject.AddComponent<RocketFlight>();
            var so = new SerializedObject(flight);
            Assign(so, "trail", trail);
            Assign(so, "exhaust", exhaust);
            Assign(so, "stars", stars);
            Assign(so, "rain", rain);
            so.ApplyModifiedPropertiesWithoutUndo();
            var effect = new SerializedObject(item.GetComponent<PyroEffect>());
            Assign(effect, "flight", flight);
            effect.ApplyModifiedPropertiesWithoutUndo();

            static void Brake(ParticleSystem system, float drag)
            {
                var limit = system.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.limit = 100f;
                limit.dampen = 0f;
                limit.drag = drag;
                limit.multiplyDragByParticleSize = false;
                limit.multiplyDragByParticleVelocity = false;
            }
        }

        /// <returns>The guide of what is made there.</returns>
        private static RecipeGuideSO BuildThirdBench(Transform annex, Transform room, GameTextSO texts, GameSession session, TestZone testZone, AudioService sounds)
        {
            var rocket = CreateRocketTube(texts);
            BuildCrates(Group("Crates", annex));

            // Turned around, against the back wall: whoever works there has the other bench behind.
            var bench = Group("Bench 3", room);
            bench.localPosition = new Vector3(BenchX, 0f, 1f);
            bench.localRotation = Quaternion.Euler(0f, 180f, 0f);
            DressThirdBench(Group("Details", bench), texts);

            const float supplyZ = 2.24f, spacing = 0.235f;
            var lying = Quaternion.Euler(0f, 0f, 90f);
            var place = 0;

            var tubeSize = new Vector3(RocketTubeHeight, RocketTubeWidth, RocketTubeWidth);
            var tube = CarryableBody("Rocket Tube", bench, tubeSize);
            Cylinder("Visual", tube.transform, Vector3.zero, new Vector3(RocketTubeWidth, RocketTubeHeight, RocketTubeWidth), lying, Mat("JarBlue"));
            Supply(tube, rocket, tubeSize.y);

            var stickSize = new Vector3(0.19f, 0.02f, 0.03f);
            var sticks = CarryableBody("Guide Stick", bench, stickSize);
            // A single piece, because what runs out is faded as a whole.
            var stick = new Vector3(stickSize.x, 0.0075f, 0.0075f);
            Solid("Visual", sticks.transform, Vector3.zero, ArtMeshes.Combine("Guide Sticks", (stick, new Vector3(0f, -0.006f, -0.01f)),
                (stick, new Vector3(0.004f, -0.006f, 0f)), (stick, new Vector3(-0.003f, -0.006f, 0.01f)),
                (stick, new Vector3(-0.002f, 0.002f, -0.005f)), (stick, new Vector3(0.005f, 0.002f, 0.005f))), Mat("Wood"));
            Supply(sticks, rocket.Stick, stickSize.y);

            Jar("BlackPowder", "Powder");
            Jar("PigmentRed", "JarRed");
            Jar("PigmentGreen", "JarGreen");
            Jar("PigmentBlue", "JarBlue");
            Jar("WhistleMix", "Tray");

            var stackSize = new Vector3(0.05f, 0.03f, 0.05f);
            var stack = CarryableBody("Separator", bench, stackSize);
            Cylinder("Visual", stack.transform, Vector3.zero, stackSize, Quaternion.identity, Mat("Paper"));
            Supply(stack, rocket.Separator, stackSize.y);

            var fuseSize = new Vector3(0.12f, 0.014f, 0.014f);
            var cord = CarryableBody("Fuse", bench, fuseSize);
            Cylinder("Visual", cord.transform, Vector3.zero, new Vector3(fuseSize.y, fuseSize.x, fuseSize.z), lying, Mat("Fuse"));
            Supply(cord, AssetDatabase.LoadAssetAtPath<FuseSO>($"{Root}/Data/Fuses/GreenFuse.asset"), fuseSize.y);

            var station = BuildStation(bench, new Vector3(0f, DeskTop, 1.84f), texts, session, testZone, rocket, ShapeRocket);
            // They are tall: a step closer to the player, they do not hide the jars.
            station.transform.Find("Output").localPosition += Vector3.back * 0.1f;
            BuildDiscardTray(bench, new Vector3(-0.31f, DeskTop, 1.84f), station, texts);
            return CreateRocketGuide(rocket);

            void Jar(string file, string material)
            {
                var chemical = AssetDatabase.LoadAssetAtPath<ChemicalSO>($"{Root}/Data/Chemicals/{file}.asset");
                var size = new Vector3(0.08f, 0.1f, 0.08f);
                var jar = CarryableBody($"{file} Jar", bench, size);
                Cylinder("Visual", jar.transform, Vector3.zero, size, Quaternion.identity, Mat(material));
                DressJar(jar.transform.Find("Visual"), size, GameTextSO.Capitalize(chemical.DisplayName));
                Supply(jar, chemical, size.y);
            }

            // In the order they are used, from left to right.
            void Supply(GameObject item, CraftComponentSO component, float height)
            {
                var x = (place++ - 4f) * spacing;
                item.transform.rotation = bench.rotation;
                Part(item, component, texts, session, sounds, bench.TransformPoint(new Vector3(x, DeskTop, supplyZ)), height);
                SupplyTag(bench, x, component, 0.215f);
            }
        }

        private static void DressThirdBench(Transform parent, GameTextSO texts)
        {
            Box("Bench Top", parent, new Vector3(0f, DeskTop - 0.03f, 2.02f), new Vector3(2.16f, 0.06f, 0.75f), Mat("Plastic"));
            foreach (var x in new[] { -1.01f, 1.01f })
                Box("Bench Leg", parent, new Vector3(x, (DeskTop - 0.01f) / 2f, 2.02f), new Vector3(0.06f, DeskTop - 0.07f, 0.68f), Mat("DarkMetal"));
            Seen("Bench Edge", parent, new Vector3(0f, DeskTop - 0.03f, 1.64f), new Vector3(2.18f, 0.064f, 0.02f), Mat("WarningPaint"));
            Seen("Bench Apron", parent, new Vector3(0f, DeskTop - 0.13f, 2.32f), new Vector3(1.96f, 0.13f, 0.03f), Mat("DarkMetal"));
            Seen("Work Mat", parent, new Vector3(0f, DeskTop + 0.001f, 1.87f), new Vector3(1.1f, 0.003f, 0.42f), Mat("Powder"));
            Seen("Floor Mat", parent, new Vector3(0f, 0.056f, 1.1f), new Vector3(1.6f, 0.012f, 0.6f), Mat("Mat"));

            var sign = Group("Bench Sign", parent);
            sign.localPosition = new Vector3(0f, 1.7f, 2.41f);
            Seen("Board", sign, Vector3.zero, new Vector3(1f, 0.34f, 0.03f), Mat("DarkWood"));
            Seen("Face", sign, new Vector3(0f, 0f, -0.012f), new Vector3(0.94f, 0.28f, 0.02f), Mat("Petals"));
            WorldText("Text", sign, new Vector3(0f, 0f, -0.024f), Quaternion.identity, new Vector2(0.9f, 0.26f), texts.ThirdBenchSign, 1.8f, Ink)
                .fontStyle = FontStyles.Bold;

            // Three finished ones on the wall, at each side of the sign: tranquil, whistling and rain.
            for (var i = 0; i < 6; i++)
            {
                var sample = Group("Sample", parent);
                sample.localPosition = new Vector3((i < 3 ? -0.92f : 0.64f) + i % 3 * 0.14f, 1.56f, 2.39f);
                sample.localScale = Vector3.one * 1.15f;
                RocketBody(sample, RocketHeight, withStick: true);
            }

            Seen("Rail", parent, new Vector3(-0.78f, 1.61f, 2.415f), new Vector3(0.46f, 0.03f, 0.02f), Mat("DarkMetal"));
            Seen("Rail", parent, new Vector3(0.78f, 1.61f, 2.415f), new Vector3(0.46f, 0.03f, 0.02f), Mat("DarkMetal"));
        }

        // Where the bench will be. They are gone once it is there.
        private static void BuildCrates(Transform parent)
        {
            const float insideLeft = AnnexLeft + WallThickness / 2f, floorTop = 0.05f;
            foreach (var (x, y, z, size) in new[] { (0.36f, 0.2f, 0.36f, 0.4f), (0.34f, 0.55f, 0.35f, 0.3f), (0.84f, 0.17f, 0.32f, 0.34f) })
            {
                var at = new Vector3(insideLeft + x, floorTop + y, AnnexBack + z);
                Box("Crate", parent, at, new Vector3(size * 1.15f, size, size), Mat("Cardboard"));
                Seen("Tape", parent, at, new Vector3(0.06f, size + 0.004f, size + 0.004f), Mat("Tape"));
            }
        }

        // Upright in a ring, with the nose next to it while it is open. The stick lifts it off the bench.
        private static StationShape ShapeRocket(Transform work)
        {
            const float rim = RocketTubeHeight + 0.004f;
            var blue = Mat("JarBlue");
            var flat = Group("Closed Tube", work);
            Cylinder("Tube", flat, new Vector3(0f, RocketTubeWidth / 2f, 0f), new Vector3(RocketTubeWidth, RocketTubeHeight, RocketTubeWidth), Quaternion.Euler(0f, 0f, 90f), blue);

            var open = Held("Open Tube", rim);
            Cylinder("Body", open, new Vector3(0f, 0.004f + RocketTubeHeight / 2f, 0f), new Vector3(RocketTubeWidth, RocketTubeHeight, RocketTubeWidth), Quaternion.identity, blue);
            Cylinder("Mouth", open, new Vector3(0f, rim, 0f), new Vector3(0.026f, 0.001f, 0.026f), Quaternion.identity, Mat("Powder"));
            Solid("Nose", open, new Vector3(-0.07f, 0f, 0.02f), ArtMeshes.Cone(RocketTubeWidth * 0.56f, 0.002f, RocketNoseHeight), Mat("Tube"));
            var powder = Ball("Powder", open, new Vector3(0f, rim, 0f), new Vector3(0.027f, 0.01f, 0.027f), Mat("Powder"));
            var disc = Group("Separator", open);
            Cylinder("Disc", disc, new Vector3(0f, rim, 0f), new Vector3(0.029f, 0.004f, 0.029f), Quaternion.identity, Mat("Paper"));
            var ring = Group("Chamber Ring 1", open).gameObject;
            Cylinder("Ring", ring.transform, new Vector3(0f, rim * 0.5f, 0f), new Vector3(0.033f, 0.008f, 0.033f), Quaternion.identity, Mat("Paper"));

            const float sealedHeight = 0.004f + RocketTubeHeight + RocketNoseHeight;
            var closed = Held("Sealed Tube", sealedHeight);
            RocketBody(closed, sealedHeight, withStick: false);
            var guided = Held("Rocket", RocketHeight);
            RocketBody(guided, RocketHeight, withStick: true);
            return new StationShape
            {
                Flat = flat, Open = open, Closed = closed, Guided = guided, Powder = powder, Separator = disc, Rings = new[] { ring }, MoundPerDose = 0.005f
            };

            Transform Held(string name, float height)
            {
                var piece = Group(name, work);
                Cylinder("Holder", piece, new Vector3(0f, 0.005f, 0f), new Vector3(0.05f, 0.01f, 0.05f), Quaternion.identity, Mat("DarkMetal"));
                MakeAimable(piece, new Vector3(RocketTubeWidth, height, RocketTubeWidth));
                return piece;
            }
        }

        private static RecipeGuideSO CreateRocketGuide(ShellSO rocket)
        {
            var guide = LoadOrCreate<RecipeGuideSO>($"{Root}/Data/Guides/SkyRocket.asset", so =>
            {
                Assign(so, "shell", rocket);
                Assign(so, "fuse", AssetDatabase.LoadAssetAtPath<FuseSO>($"{Root}/Data/Fuses/GreenFuse.asset"));
                so.FindProperty("chambers").arraySize = 1;
                var mix = new[] { ("BlackPowder", 2), ("PigmentGreen", 2) };
                so.FindProperty("chambers.Array.data[0].doses").arraySize = mix.Length;
                for (var i = 0; i < mix.Length; i++)
                {
                    var dose = $"chambers.Array.data[0].doses.Array.data[{i}]";
                    Assign(so, $"{dose}.chemical", AssetDatabase.LoadAssetAtPath<ChemicalSO>($"{Root}/Data/Chemicals/{mix[i].Item1}.asset"));
                    so.FindProperty($"{dose}.count").intValue = mix[i].Item2;
                }
            });
            WriteStepsIfMissing(guide, "Desbloqueá Cañitas con [Tab]: aparece el Banco 3, frente al Banco 2", "Poné el tubo de vuelo y mantené para abrirlo",
                "Cargá pólvora y colores. Con 1 dosis de silbido, silba al subir", "Con un separador y otra carga, termina en lluvia de color",
                "Mantené para cerrarlo, colocá la varilla guía y después la mecha",
                "Al patio: ponela en el soporte, o parada en el piso, y encendela. En la mano no se puede");
            return guide;
        }

        private static void BuildThirdBenchExpansion(Transform annex, GameSession session, CharacterController player)
        {
            // With the width of the player around it, up to the back wall.
            var footprint = new Bounds();
            footprint.SetMinMax(new Vector3(BenchX - 1.5f, -1f, AnnexBack), new Vector3(BenchX + 1.5f, AnnexHeight, -0.25f));
            Expansion(annex, "Rockets", annex.Find("Crates").gameObject, annex.Find("Open/Bench 3").gameObject, session, player, footprint, annex.Find("Open/Arrival"));
        }

        /// <returns>The stand, on a corner of the test pad.</returns>
        private static LaunchStand BuildLaunchStand(Transform root, GameTextSO texts)
        {
            const float top = 0.47f, padTop = 0.03f;
            root.localPosition = new Vector3(1.3f, padTop, -12.2f);
            var metal = Mat("DarkMetal");
            Aimable(Box("Platform", root, new Vector3(0f, 0.03f, 0f), new Vector3(0.62f, 0.06f, 0.62f), metal));
            Quiet(Seen("Platform Edge", root, new Vector3(0f, 0.055f, 0f), new Vector3(0.64f, 0.02f, 0.64f), Mat("WarningPaint")));
            Aimable(Box("Body", root, new Vector3(0f, (0.06f + top) / 2f, 0f), new Vector3(0.24f, top - 0.06f, 0.24f), Mat("StandRed")));
            Seen("Plate", root, new Vector3(0f, top - 0.012f, 0f), new Vector3(0.27f, 0.024f, 0.27f), metal);
            foreach (var x in new[] { -0.2f, 0.2f })
            foreach (var z in new[] { -0.2f, 0.2f })
                Beam("Brace", root, new Vector3(x * 1.3f, 0.06f, z * 1.3f), new Vector3(x * 0.55f, top - 0.1f, z * 0.55f), 0.022f, metal);

            // The rail that keeps it straight, behind it as seen from the house. No colliders: they would get in the way of the aim.
            foreach (var x in new[] { -0.045f, 0.045f })
                Seen("Rail", root, new Vector3(x, top + 0.24f, -0.06f), new Vector3(0.016f, 0.48f, 0.016f), Mat("WarningPaint"));
            foreach (var y in new[] { 0.1f, 0.44f })
                Seen("Clamp", root, new Vector3(0f, top + y, -0.06f), new Vector3(0.12f, 0.022f, 0.022f), Mat("Tray"));

            // Towards the house, which is where it is seen from, and leaning back to be read standing next to it.
            // It shines by itself: at night the lantern is behind it.
            var sign = Group("Sign", root);
            sign.localPosition = new Vector3(0f, 0.17f, 0.33f);
            sign.localRotation = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(32f, 0f, 0f);
            Seen("Board", sign, Vector3.zero, new Vector3(0.54f, 0.21f, 0.02f), Mat("WarningPaint"));
            Seen("Face", sign, new Vector3(0f, 0f, -0.006f), new Vector3(0.5f, 0.17f, 0.02f), Mat("WindowLit"));
            WorldText("Text", sign, new Vector3(0f, 0f, -0.018f), Quaternion.identity, new Vector2(0.48f, 0.16f), texts.LaunchStandSign, 1.1f, Ink)
                .fontStyle = FontStyles.Bold;

            var spot = Group("Spot", root);
            spot.localPosition = new Vector3(0f, top, 0f);
            var stand = root.gameObject.AddComponent<LaunchStand>();
            var so = new SerializedObject(stand);
            Assign(so, "texts", texts);
            Assign(so, "spot", spot);
            so.ApplyModifiedPropertiesWithoutUndo();
            return stand;

            static void Aimable(GameObject piece) => piece.layer = GameLayers.Interactable;
        }
    }
}
