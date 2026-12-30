using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Workshop;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// The fourth product line: a paper cone that pours sparks from the ground. Its material, its firework, its bench next to
    /// the third one, and what lights whatever is around.
    /// </summary>
    public static partial class Phase1SceneBuilder
    {
        private const float ConeWidth = 0.078f, ConeHeight = 0.088f;
        private const float ConeBase = 0.0375f, ConeTop = 0.0115f;

        private static ShellSO CreateCone(GameTextSO texts)
        {
            var cone = LoadOrCreate<ShellSO>($"{Root}/Data/Shells/FountainCone.asset", so =>
            {
                so.FindProperty("id").stringValue = "fountain_cone";
                so.FindProperty("displayName").stringValue = "cono de volcán";
                Assign(so, "requiredSkill", AssetDatabase.LoadAssetAtPath<SkillNodeSO>($"{Root}/Data/Skills/Fountains.asset"));
                so.FindProperty("productName").stringValue = "volcán";
                so.FindProperty("kind").intValue = (int)ShellKind.Fountain;
                so.FindProperty("value").intValue = 28;
                so.FindProperty("xpMultiplier").floatValue = 5f;
                so.FindProperty("maxDoses").intValue = 5;
                so.FindProperty("isThrowable").boolValue = false;
            });
            UseFirework(cone, "Volcano", () => CreateVolcano(texts));
            return cone;
        }

        // ---- How it looks

        private static GameObject CreateVolcano(GameTextSO texts)
        {
            var item = CarryableBody("Volcano", null, new Vector3(ConeWidth, ConeHeight, ConeWidth));
            var body = Group("Body", item.transform);
            body.localPosition = Vector3.down * ConeHeight / 2f;
            VolcanoBody(body);
            // White with only powder; otherwise, the colour that it will pour.
            var look = Group("Color Band", item.transform);
            look.localPosition = body.localPosition;
            VolcanoRing(look);
            return Firework(item, texts, new Vector3(0f, ConeHeight / 2f - 0.004f, 0f), Quaternion.Euler(0f, 0f, -12f), new[] { look.gameObject });
        }

        // How wide the cone is at some height.
        private static float ConeRadius(float height) => Mathf.Lerp(ConeBase, ConeTop, height / 0.08f);

        private static void VolcanoBody(Transform parent)
        {
            Turned("Cone", parent, Vector3.zero, ArtMeshes.Lathe("Volcano Cone", 28, true, (ConeRadius(0.004f), 0.004f), (ConeRadius(0.08f), 0.08f)), "ConePaper");
            Turned("Foot", parent, Vector3.zero, ArtMeshes.Lathe("Volcano Foot", 28, true,
                (0f, 0.003f), (0.03f, 0.003f), (0.033f, 0f), (0.0375f, 0f), (0.039f, 0.0018f), (0.039f, 0.005f), (0.0372f, 0.0072f), (0.035f, 0.0072f)), "KraftFold");
            // Printed, just over the paper.
            Turned("Print", parent, Vector3.zero, ArtMeshes.Lathe("Volcano Print", 28, true,
                (ConeRadius(0.018f), 0.018f), (ConeRadius(0.018f) + 0.0006f, 0.0186f), (ConeRadius(0.04f) + 0.0006f, 0.0394f), (ConeRadius(0.04f), 0.04f)), "PrintGold");
            VolcanoNozzle(parent, Vector3.zero);
        }

        private static void VolcanoNozzle(Transform parent, Vector3 position) => Turned("Nozzle", parent, position, ArtMeshes.Lathe("Volcano Nozzle", 24, false,
            (0.0128f, 0.0765f), (0.0142f, 0.0775f), (0.0142f, 0.081f), (0.0122f, 0.0825f), (0.0112f, ConeHeight), (0.0082f, ConeHeight), (0.0078f, 0.085f), (0f, 0.0845f)), "Brass");

        private static void VolcanoRing(Transform parent) => Turned("Ring", parent, Vector3.zero, ArtMeshes.Lathe("Volcano Ring", 28, false,
            (ConeRadius(0.05f), 0.05f), (ConeRadius(0.0515f) + 0.0016f, 0.0515f), (ConeRadius(0.0605f) + 0.0016f, 0.0605f), (ConeRadius(0.062f), 0.062f)), "ColorRing");

        // It is filled from the top. The nozzle waits next to it.
        private static StationShape ShapeCone(Transform work)
        {
            const float rim = 0.058f;
            var mouth = ConeRadius(rim);
            var flat = Group("Folded Cone", work);
            Turned("Sheet", flat, Vector3.zero, ArtMeshes.Lathe("Volcano Folded", 28, true, (0f, 0f), (0.045f, 0f), (0.045f, 0.004f), (0.012f, 0.009f), (0f, 0.009f)), "ConePaper");

            var open = Cone("Open Cone", rim);
            Turned("Body", open, Vector3.zero, ArtMeshes.Lathe("Volcano Open", 28, true,
                (ConeBase, 0f), (mouth, rim), (mouth - 0.0018f, rim), (mouth - 0.0014f, rim - 0.01f)), "ConePaper");
            Cylinder("Mouth", open, new Vector3(0f, rim - 0.005f, 0f), new Vector3(mouth * 2f - 0.003f, 0.001f, mouth * 2f - 0.003f), Quaternion.identity, Mat("Powder"));
            VolcanoNozzle(open, new Vector3(-0.082f, -0.0765f, 0.02f));
            var powder = Ball("Powder", open, new Vector3(0f, rim - 0.002f, 0f), new Vector3(mouth * 2f - 0.004f, 0.01f, mouth * 2f - 0.004f), Mat("Powder"));

            var closed = Cone("Sealed Cone", ConeHeight);
            VolcanoBody(closed);
            // It has a single chamber, so nothing divides it.
            return new StationShape
            {
                Flat = flat, Open = open, Closed = closed, Powder = powder, Separator = Group("No Separator", open), Rings = new GameObject[0], MoundPerDose = 0.006f
            };

            Transform Cone(string name, float height)
            {
                var cone = Group(name, work);
                MakeAimable(cone, new Vector3(ConeWidth, height, ConeWidth));
                return cone;
            }
        }

        // ---- What it does

        // Opened in place, to keep whatever was tuned by hand in the rest of the prefab.
        private static void AddFountainIfMissing(GameObject prefab)
        {
            if (prefab.transform.Find("Jet") != null) return;
            using var scope = new PrefabUtility.EditPrefabContentsScope(AssetDatabase.GetAssetPath(prefab));
            var item = scope.prefabContentsRoot.transform;

            // Opaque and thin: see-through, a column this dense would paint the same pixels dozens of times.
            var jet = Stream("Jet", 300, 330f, new Vector2(0.45f, 0.95f), new Vector2(0.012f, 0.03f), 7f, "Spark");
            var sprinkle = Stream("Sprinkle", 130, 110f, new Vector2(0.6f, 1.15f), new Vector2(0.008f, 0.018f), 24f, "Ember");

            var smoke = Particles("Fountain Smoke", item, Mat("Smoke"), 26, new Vector2(1.4f, 2.2f), new Vector2(0.5f, 1.1f), new Vector2(0.35f, 0.6f), -0.03f);
            var puffs = smoke.main;
            puffs.loop = true;
            puffs.startColor = new Color(1f, 1f, 1f, 0.13f);
            var rate = smoke.emission;
            rate.rateOverTime = 9f;
            Upwards(smoke, 14f);
            var spread = smoke.sizeOverLifetime;
            spread.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.8f));
            Fade(smoke, 0.2f);

            var fountain = item.gameObject.AddComponent<FountainJet>();
            var so = new SerializedObject(fountain);
            Assign(so, "jet", jet);
            Assign(so, "sprinkle", sprinkle);
            Assign(so, "smoke", smoke);
            so.ApplyModifiedPropertiesWithoutUndo();
            var effect = new SerializedObject(item.GetComponent<PyroEffect>());
            Assign(effect, "fountain", fountain);
            effect.ApplyModifiedPropertiesWithoutUndo();

            ParticleSystem Stream(string name, int max, float perSecond, Vector2 lifetime, Vector2 size, float angle, string material)
            {
                var stream = Particles(name, item, Mat(material), max, lifetime, new Vector2(3f, 5f), size, 1f);
                var main = stream.main;
                main.loop = true;
                var emission = stream.emission;
                emission.rateOverTime = perSecond;
                Upwards(stream, angle);
                Stretch(stream);
                return stream;
            }

            static void Upwards(ParticleSystem system, float angle)
            {
                var cone = system.shape;
                cone.shapeType = ParticleSystemShapeType.Cone;
                cone.angle = angle;
                cone.radius = 0.008f;
                cone.rotation = new Vector3(-90f, 0f, 0f);
            }
        }

        private static void BuildChainReaction(Transform parent, TestZone testZone)
        {
            var so = new SerializedObject(parent.gameObject.AddComponent<ChainReaction>());
            Assign(so, "config", LoadOrCreate<ChainReactionConfigSO>($"{Root}/Data/Config/ChainReactionConfig.asset"));
            Assign(so, "testZone", testZone);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- Its bench

        /// <returns>The guide of what is made there.</returns>
        private static RecipeGuideSO BuildFourthBench(Transform garage, GameTextSO texts, GameSession session, TestZone testZone, AudioService sounds)
        {
            var cone = CreateCone(texts);
            var bench = BenchAt("Bench 4", garage, FourthBenchX, isTurned: true);
            DressFourthBench(Group("Details", bench), texts);

            const float supplyZ = 2.24f, spacing = 0.32f;
            var place = 0;

            var coneSize = new Vector3(ConeWidth, 0.08f, ConeWidth);
            var cones = CarryableBody("Fountain Cone", bench, coneSize);
            // Three, one inside the other. A single piece, because what runs out is faded as a whole.
            Turned("Visual", cones.transform, Vector3.down * 0.04f, ArtMeshes.Lathe("Volcano Stack", 28, true,
                (0.03f, 0f), (0.0375f, 0f), (0.0345f, 0.008f), (0.0375f, 0.008f), (0.0345f, 0.016f), (0.0375f, 0.016f), (0.0125f, 0.08f), (0.0095f, 0.08f)), "ConePaper");
            Supply(cones, cone, coneSize.y);

            Jar("BlackPowder", "Powder");
            Jar("PigmentRed", "JarRed");
            Jar("PigmentGreen", "JarGreen");
            Jar("PigmentBlue", "JarBlue");

            var fuseSize = new Vector3(0.12f, 0.014f, 0.014f);
            var cord = CarryableBody("Fuse", bench, fuseSize);
            Cylinder("Visual", cord.transform, Vector3.zero, new Vector3(fuseSize.y, fuseSize.x, fuseSize.z), Quaternion.Euler(0f, 0f, 90f), Mat("Fuse"));
            Supply(cord, AssetDatabase.LoadAssetAtPath<FuseSO>($"{Root}/Data/Fuses/GreenFuse.asset"), fuseSize.y);

            var station = BuildStation(bench, new Vector3(0f, DeskTop, 1.84f), texts, session, testZone, cone, ShapeCone);
            BuildDiscardTray(bench, new Vector3(-0.31f, DeskTop, 1.84f), station, texts);
            return CreateVolcanoGuide(cone);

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
                var x = (place++ - 2.5f) * spacing;
                item.transform.rotation = bench.rotation;
                Part(item, component, texts, session, sounds, bench.TransformPoint(new Vector3(x, DeskTop, supplyZ)), height);
                SupplyTag(bench, x, component, 0.27f);
            }
        }

        private static void DressFourthBench(Transform parent, GameTextSO texts)
        {
            WorkMats(parent);
            BenchSign(parent, 1.7f, 2.425f, texts.FourthBenchSign);

            // Finished ones at each side of the sign: gold, and a colour.
            foreach (var side in new[] { -1f, 1f })
            {
                Seen("Shelf", parent, new Vector3(side * 0.78f, 1.5f, 2.35f), new Vector3(0.46f, 0.02f, 0.15f), Mat("Wood"));
                for (var i = 0; i < 2; i++)
                {
                    var sample = Group("Sample", parent);
                    sample.localPosition = new Vector3(side * 0.78f + (i - 0.5f) * 0.2f, 1.51f, 2.35f);
                    sample.localScale = Vector3.one * 1.4f;
                    VolcanoBody(sample);
                    VolcanoRing(sample);
                }
            }
        }

        private static RecipeGuideSO CreateVolcanoGuide(ShellSO cone)
        {
            var guide = LoadOrCreate<RecipeGuideSO>($"{Root}/Data/Guides/Volcano.asset", so =>
            {
                Assign(so, "shell", cone);
                Assign(so, "fuse", AssetDatabase.LoadAssetAtPath<FuseSO>($"{Root}/Data/Fuses/GreenFuse.asset"));
                so.FindProperty("chambers").arraySize = 1;
                var mix = new[] { ("BlackPowder", 2), ("PigmentBlue", 2) };
                so.FindProperty("chambers.Array.data[0].doses").arraySize = mix.Length;
                for (var i = 0; i < mix.Length; i++)
                {
                    var dose = $"chambers.Array.data[0].doses.Array.data[{i}]";
                    Assign(so, $"{dose}.chemical", AssetDatabase.LoadAssetAtPath<ChemicalSO>($"{Root}/Data/Chemicals/{mix[i].Item1}.asset"));
                    so.FindProperty($"{dose}.count").intValue = mix[i].Item2;
                }
            });
            WriteStepsIfMissing(guide, "Desbloqueá Volcanes con [Tab]: se destapa el Banco 4 del garage", "Poné el cono y mantené para armarlo",
                "Cargá pólvora: sola, el chorro es dorado. Con pigmentos, toma su color", "Mantené para cerrarlo y poné la mecha",
                "Al patio: parado en el piso, y encendelo. En la mano no se puede",
                "Reacción en cadena: en su mejor momento enciende lo que esté apoyado cerca");
            return guide;
        }
    }
}
