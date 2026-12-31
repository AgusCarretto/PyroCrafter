using System.Linq;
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
    /// The third product line: its materials, its firework, the bench against the back wall of the garage, and the stand it flies from.
    /// </summary>
    public static partial class Phase1SceneBuilder
    {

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
            var rocket = LoadOrCreate<ShellSO>($"{Root}/Data/Shells/RocketTube.asset", so =>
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
            });
            UseFirework(rocket, "SkyRocket", () => CreateSkyRocket(texts), NewestRocketPart);
            return rocket;
        }

        // Opened in place, to keep whatever was tuned by hand in the rest of the prefab.
        private static void AddFlightIfMissing(GameObject prefab)
        {
            if (prefab.transform.Find("Bouquet") != null) return;
            using var scope = new PrefabUtility.EditPrefabContentsScope(AssetDatabase.GetAssetPath(prefab));
            var item = scope.prefabContentsRoot.transform;
            // Those of the first version, which flew much lower.
            foreach (var old in new[] { "Trail", "Exhaust", "Stars", "Rain" })
                if (item.Find(old) is { } piece) Object.DestroyImmediate(piece.gameObject);
            if (item.TryGetComponent<RocketFlight>(out var oldFlight)) Object.DestroyImmediate(oldFlight);

            var ember = Mat("Ember");
            var spark = Mat("Spark");
            var trail = Group("Trail", item).gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = ember;
            trail.time = 0.34f;
            trail.minVertexDistance = 0.15f;
            trail.widthCurve = AnimationCurve.Linear(0f, 0.11f, 1f, 0.02f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.emitting = false;

            var exhaust = Particles("Exhaust", item, ember, 150, new Vector2(0.25f, 0.65f), new Vector2(0.5f, 1.9f), new Vector2(0.016f, 0.045f), 0.5f);
            var burn = exhaust.main;
            burn.loop = true;
            var rate = exhaust.emission;
            rate.rateOverTime = 190f;
            var downwards = exhaust.shape;
            downwards.shapeType = ParticleSystemShapeType.Cone;
            downwards.angle = 16f;
            downwards.radius = 0.008f;
            downwards.rotation = new Vector3(90f, 0f, 0f);
            Stretch(exhaust);

            // A thin thread that stays behind for a moment. See-through, so there is little of it.
            var smoke = Particles("Flight Smoke", item, Mat("Smoke"), 90, new Vector2(0.9f, 1.5f), new Vector2(0.02f, 0.12f), new Vector2(0.4f, 0.6f), -0.01f);
            var puffs = smoke.main;
            puffs.loop = true;
            puffs.startColor = new Color(1f, 1f, 1f, 0.16f);
            var thread = smoke.emission;
            // By distance, or at this speed it would be a dotted line.
            thread.rateOverDistance = 3.2f;
            var spread = smoke.sizeOverLifetime;
            spread.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.5f));
            Fade(smoke, 0.12f);

            // They are seen from twenty metres away, so each one is much bigger than on the ground.
            var stars = Particles("Stars", item, spark, 160, new Vector2(0.8f, 1.5f), new Vector2(4f, 8f), new Vector2(0.1f, 0.19f), 0.22f);
            Stretch(stars);
            Brake(stars, 1f);

            // A sphere: all at about the same speed and from its surface, hanging for a moment and gone long before the ground.
            // Opaque and thin on purpose: see-through, it would paint the sky several times over.
            var bouquet = Particles("Bouquet", item, spark, 170, new Vector2(1.5f, 2.1f), new Vector2(9f, 10.5f), new Vector2(0.13f, 0.18f), 0.1f);
            var ball = bouquet.shape;
            ball.radius = 0.3f;
            ball.radiusThickness = 0f;
            var shrink = bouquet.sizeOverLifetime;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.85f), new Keyframe(1f, 0f)));
            Brake(bouquet, 1.7f);
            var tails = bouquet.trails;
            tails.enabled = true;
            tails.lifetime = 0.2f;
            tails.minVertexDistance = 0.15f;
            tails.dieWithParticles = true;
            tails.inheritParticleColor = true;
            // Never down to nothing: narrower than a pixel, it would break into dots.
            tails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.7f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
            bouquet.GetComponent<ParticleSystemRenderer>().trailMaterial = spark;

            var flight = item.gameObject.AddComponent<RocketFlight>();
            var so = new SerializedObject(flight);
            Assign(so, "trail", trail);
            Assign(so, "exhaust", exhaust);
            Assign(so, "smoke", smoke);
            Assign(so, "stars", stars);
            Assign(so, "bouquet", bouquet);
            so.ApplyModifiedPropertiesWithoutUndo();
            var effect = new SerializedObject(item.GetComponent<PyroEffect>());
            Assign(effect, "flight", flight);
            effect.FindProperty("skyGlowSize").floatValue = 11f;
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

        /// <returns>The stand, on a corner of the test pad: a tube held up by two crossed planks, with the stick inside it.</returns>
        private static LaunchStand BuildLaunchStand(Transform root, GameTextSO texts)
        {
            // The stick goes this deep into the tube, and the fuse hangs next to it.
            const float top = 0.46f, depth = 0.118f, padTop = 0.03f, plank = 0.038f;
            root.localPosition = new Vector3(1.3f, padTop, -12.2f);
            var wood = Mat("Wood");
            var metal = Mat("DarkMetal");
            var foot = Group("Foot", root);
            foot.localRotation = Quaternion.Euler(0f, 45f, 0f);
            // One over the other, notched where they cross.
            Aimable(Box("Plank", foot, new Vector3(0f, plank / 2f, 0f), new Vector3(0.62f, plank, 0.085f), wood));
            Aimable(Box("Plank", foot, new Vector3(0f, plank / 2f + 0.004f, 0f), new Vector3(0.085f, plank, 0.62f), wood));
            Seen("Block", root, new Vector3(0f, plank + 0.03f, 0f), new Vector3(0.1f, 0.06f, 0.1f), Mat("DarkWood"));
            for (var i = 0; i < 4; i++)
            {
                var way = Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward;
                Beam("Brace", root, way * 0.2f + Vector3.up * plank, way * 0.022f + Vector3.up * 0.25f, 0.014f, metal);
                Cylinder("Bolt", root, way * 0.2f + Vector3.up * (plank + 0.005f), new Vector3(0.026f, 0.006f, 0.026f), Quaternion.identity, Mat("Tray"));
            }

            Turned("Tube", root, Vector3.zero, ArtMeshes.Lathe("Launch Tube", 16, false,
                (0.0125f, plank), (0.0125f, top - 0.012f), (0.0145f, top - 0.01f), (0.0145f, top), (0.009f, top), (0.009f, top - 0.05f)), "Plastic");
            foreach (var y in new[] { 0.115f, 0.25f })
                Cylinder("Clamp", root, new Vector3(0f, y, 0f), new Vector3(0.036f, 0.02f, 0.036f), Quaternion.identity, metal);
            // Easier to aim at than something this thin, and hardly in the way.
            var aim = Group("Aim", root).gameObject;
            var around = aim.AddComponent<BoxCollider>();
            around.center = new Vector3(0f, 0.25f, 0f);
            around.size = new Vector3(0.13f, 0.42f, 0.13f);
            Aimable(aim);

            // Small, on one of the planks and towards the house, which is where one comes from.
            var sign = Group("Sign", root);
            sign.localPosition = new Vector3(0f, 0.075f, 0.17f);
            sign.localRotation = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(24f, 0f, 0f);
            Seen("Board", sign, Vector3.zero, new Vector3(0.17f, 0.07f, 0.01f), Mat("DarkWood"));
            Seen("Face", sign, new Vector3(0f, 0f, -0.004f), new Vector3(0.156f, 0.056f, 0.006f), Mat("Paper"));
            WorldText("Text", sign, new Vector3(0f, 0f, -0.0085f), Quaternion.identity, new Vector2(0.15f, 0.05f), texts.LaunchStandSign, 0.34f, Ink)
                .fontStyle = FontStyles.Bold;

            // Where the stick goes. Each rocket moves aside as much as it is wide.
            var spot = Group("Spot", root);
            spot.localPosition = new Vector3(0f, top - depth, 0f);
            var stand = root.gameObject.AddComponent<LaunchStand>();
            var so = new SerializedObject(stand);
            Assign(so, "texts", texts);
            Assign(so, "spot", spot);
            so.ApplyModifiedPropertiesWithoutUndo();
            return stand;

            static void Aimable(GameObject piece) => piece.layer = GameLayers.Interactable;
        }

        /// <returns>The guide of what is made there.</returns>
        private static RecipeGuideSO BuildThirdBench(Transform garage, GameTextSO texts, GameSession session, TestZone testZone, AudioService sounds)
        {
            var rocket = CreateRocketTube(texts);
            var bench = BenchAt("Bench 3", garage, BenchX, isTurned: true);
            DressThirdBench(Group("Details", bench), texts);

            const float supplyZ = 2.24f, spacing = 0.235f;
            var lying = Quaternion.Euler(0f, 0f, 90f);
            var place = 0;

            var tubeSize = new Vector3(RocketShape.BaseTube, RocketShape.BaseRadius * 2f, RocketShape.BaseRadius * 2f);
            var tube = CarryableBody("Rocket Tube", bench, tubeSize);
            Turned("Visual", tube.transform, new Vector3(RocketShape.BaseTube / 2f, 0f, 0f), RocketPaper(), "RocketPaper").transform.localRotation = lying;
            Supply(tube, rocket, tubeSize.y);

            var stickSize = new Vector3(0.21f, 0.02f, 0.03f);
            var sticks = CarryableBody("Guide Stick", bench, stickSize);
            // A single piece, because what runs out is faded as a whole.
            var stick = new Vector3(stickSize.x, 0.0075f, 0.0075f);
            Solid("Visual", sticks.transform, Vector3.zero, ArtMeshes.Combine("Guide Stick Bundle", (stick, new Vector3(0f, -0.006f, -0.01f)),
                (stick, new Vector3(0.004f, -0.006f, 0f)), (stick, new Vector3(-0.003f, -0.006f, 0.01f)),
                (stick, new Vector3(-0.002f, 0.002f, -0.005f)), (stick, new Vector3(0.005f, 0.002f, 0.005f))), Mat("PaleWood"));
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
            WorkMats(parent);
            BenchSign(parent, 1.7f, 2.425f, texts.ThirdBenchSign);

            // Three finished ones on the wall, at each side of the sign: tranquil, whistling and rain.
            var colors = new[] { "PigmentRed", "PigmentGreen", "PigmentBlue", "PigmentBlue", "PigmentRed", "PigmentGreen" };
            for (var i = 0; i < 6; i++)
            {
                var sample = Group("Sample", parent);
                sample.localPosition = new Vector3((i < 3 ? -0.92f : 0.64f) + i % 3 * 0.14f, 1.44f, 2.39f);
                sample.localScale = Vector3.one * 0.85f;
                var mixes = (i % 3) switch
                {
                    0 => new[] { Mix(("BlackPowder", 1), (colors[i], 1)) },
                    1 => new[] { Mix(("BlackPowder", 2), (colors[i], 2), ("WhistleMix", 1)) },
                    _ => new[] { Mix(("BlackPowder", 2), (colors[i], 2)), Mix(("BlackPowder", 2), (colors[i - 2], 2)) }
                };
                var shape = RocketPieces(sample, RocketStage.Guided);
                Freeze(shape, mixes, band => JarOf(mixes[Mathf.Min(band, mixes.Length - 1)][1].Chemical), new[] { "Band 1", "Band 2" }.Select(name => sample.Find(name).GetComponent<Renderer>()).ToArray());
            }

            Seen("Rail", parent, new Vector3(-0.78f, 1.61f, 2.415f), new Vector3(0.46f, 0.03f, 0.02f), Mat("DarkMetal"));
            Seen("Rail", parent, new Vector3(0.78f, 1.61f, 2.415f), new Vector3(0.46f, 0.03f, 0.02f), Mat("DarkMetal"));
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
            ReplaceStep(guide, "Desbloqueá Cañitas con [Tab]: aparece el Banco 3, frente al Banco 2", "Desbloqueá Cañitas con [Tab]: se destapa el Banco 3 del garage");
            WriteStepsIfMissing(guide, "Desbloqueá Cañitas con [Tab]: se destapa el Banco 3 del garage", "Poné el tubo de vuelo y mantené para abrirlo",
                "Cargá pólvora y colores. Con 1 dosis de silbido, silba al subir", "Con un separador y otra carga, termina en lluvia de color",
                "Mantené para cerrarlo, colocá la varilla guía y después la mecha",
                "Al patio: ponela en el soporte, o parada en el piso, y encendela. En la mano no se puede");
            return guide;
        }


    }
}
