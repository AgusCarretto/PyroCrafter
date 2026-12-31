using System.Linq;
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
        // Only the current prefab has it.
        private const string NewestVolcanoPart = "Body/Tier 7";
        private const int VolcanoLayers = 7;
        // The empty cone, before anything goes in.
        private const float ConeWidth = 0.11f, ConeHeight = 0.1f;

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
            UseFirework(cone, "Volcano", () => CreateVolcano(texts), NewestVolcanoPart);
            return cone;
        }

        // ---- How it looks

        private static GameObject CreateVolcano(GameTextSO texts)
        {
            var (width, height) = (FountainShape.WidthOf(1), FountainShape.HeightOf(1));
            var item = CarryableBody("Volcano", null, new Vector3(width, height, width));
            var body = Group("Body", item.transform);
            body.localPosition = Vector3.down * height / 2f;
            var shape = VolcanoPieces(body, isOpen: false);
            return Firework(item, texts, new Vector3(0f, height / 2f - 0.004f, 0f), Quaternion.Euler(0f, 0f, -12f), new GameObject[0], shape: shape);
        }

        // How wide the cone on top is, from where it meets the layers.
        private static float CraterRadius(float height) => Mathf.Lerp(FountainShape.TopRadius, FountainShape.CraterTop, height / FountainShape.CraterHeight);

        // The shape shows as many layers as there are measures, and paints them.
        private static FountainShape VolcanoPieces(Transform parent, bool isOpen, BoxCollider aim = null)
        {
            const float top = FountainShape.TopRadius, growth = FountainShape.LayerGrowth, tall = FountainShape.LayerHeight, bulge = 0.003f;
            var so = new SerializedObject(parent.gameObject.AddComponent<FountainShape>());
            so.FindProperty("isOpen").boolValue = isOpen;
            Assign(so, "aim", aim);

            var edge = top + FountainShape.FootEdge;
            Assign(so, "foot", Turned("Foot", parent, Vector3.zero, ArtMeshes.Lathe("Volcano Plate", 32, true,
                (0f, 0.002f), (edge - 0.008f, 0.002f), (edge - 0.005f, 0f), (edge - 0.001f, 0f), (edge, 0.002f), (edge, 0.0085f), (edge - 0.0015f, 0.0105f), (edge - 0.012f, 0.0105f)), "KraftFold").transform);

            // Swollen, with a deep crease between one and the next, so each one is seen on its own.
            var layers = new Renderer[VolcanoLayers];
            for (var i = 0; i < layers.Length; i++)
            {
                var (above, below) = (top + growth * i, top + growth * (i + 1));
                layers[i] = Turned($"Tier {i + 1}", parent, Vector3.zero, ArtMeshes.Lathe($"Volcano Tier {i + 1}", 32, false,
                    (below - 0.0045f, 0f), (below - 0.0008f, 0.0012f), (below + bulge - 0.0008f, 0.006f), (Mathf.Lerp(below, above, 0.5f) + bulge, tall * 0.52f),
                    (above + bulge - 0.0006f, tall - 0.0058f), (above - 0.0006f, tall - 0.001f), (above - 0.006f, tall)), "ColorRing");
            }

            AssignAll(so, "layers", layers);

            var crater = Group("Crater", parent);
            Assign(so, "crater", crater);
            var high = isOpen ? FountainShape.RimHeight : FountainShape.CraterHeight;
            var rim = CraterRadius(high);
            Turned("Cone", crater, Vector3.zero, isOpen
                ? ArtMeshes.Lathe("Volcano Cup", 32, true, (top - 0.001f, 0f), (rim, high), (rim - 0.0022f, high), (rim - 0.0018f, high - 0.01f))
                : ArtMeshes.Lathe("Volcano Crater", 32, true, (top - 0.001f, 0f), (rim, high)), "ConePaper");
            // Printed, just over the paper.
            Turned("Print", crater, Vector3.zero, ArtMeshes.Lathe("Volcano Label", 32, true,
                (CraterRadius(0.012f), 0.012f), (CraterRadius(0.012f) + 0.0008f, 0.0128f), (CraterRadius(0.03f) + 0.0008f, 0.0292f), (CraterRadius(0.03f), 0.03f)), "PrintGold");
            if (!isOpen) VolcanoNozzle(crater, Vector3.zero);
            Assign(so, "mouth", Group("Mouth", parent));
            so.ApplyModifiedPropertiesWithoutUndo();
            var shape = parent.GetComponent<FountainShape>();
            shape.Show(new[] { new ChemicalDose[0] });
            return shape;
        }

        /// <param name="position">Of the bottom of the cone it goes on.</param>
        private static void VolcanoNozzle(Transform parent, Vector3 position)
        {
            const float from = FountainShape.CraterHeight, to = from + FountainShape.NozzleHeight, inside = FountainShape.NozzleRadius;
            Turned("Nozzle", parent, position, ArtMeshes.Lathe("Volcano Spout", 28, false,
                (0.0218f, from - 0.005f), (0.0238f, from - 0.0035f), (0.0238f, from + 0.003f), (0.0205f, from + 0.0055f), (0.018f, to - 0.003f), (0.0184f, to), (0.0184f, to),
                (inside, to), (inside, to), (inside - 0.0005f, to - 0.007f), (0f, to - 0.0075f)), "Brass");
        }

        // It is filled from the top. The nozzle waits next to it.
        private static StationShape ShapeCone(Transform work)
        {
            var flat = Group("Folded Cone", work);
            Turned("Sheet", flat, Vector3.zero, ArtMeshes.Lathe("Volcano Sheet", 32, true, (0f, 0f), (0.062f, 0f), (0.062f, 0.005f), (0.018f, 0.012f), (0f, 0.012f)), "ConePaper");

            var open = Cone("Open Cone", true);
            // Out of the way of the widest one.
            VolcanoNozzle(open.transform, new Vector3(-0.128f, 0.005f - FountainShape.CraterHeight, 0.07f));
            var rim = CraterRadius(FountainShape.RimHeight);
            Cylinder("Inside", open.Mouth, new Vector3(0f, -0.005f, 0f), new Vector3(rim * 2f - 0.004f, 0.001f, rim * 2f - 0.004f), Quaternion.identity, Mat("Powder"));
            var powder = Ball("Powder", open.Mouth, new Vector3(0f, -0.002f, 0f), new Vector3(rim * 2f - 0.005f, 0.01f, rim * 2f - 0.005f), Mat("Powder"));

            var closed = Cone("Sealed Cone", false);
            // It has a single chamber, so nothing divides it.
            return new StationShape
            {
                Flat = flat, Open = open.transform, Closed = closed.transform, Powder = powder, Separator = Group("No Separator", open.transform), Rings = new GameObject[0],
                // The layers already grow with each measure.
                MoundPerDose = 0.004f, Shapes = new FireworkShape[] { open, closed }, OutputSpacing = 0.21f, MaxOutputs = 4
            };

            FountainShape Cone(string name, bool isOpen)
            {
                var cone = Group(name, work);
                MakeAimable(cone, new Vector3(ConeWidth, ConeHeight, ConeWidth));
                return VolcanoPieces(cone, isOpen, cone.GetComponent<BoxCollider>());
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

            var coneSize = new Vector3(ConeWidth, ConeHeight, ConeWidth);
            var cones = CarryableBody("Fountain Cone", bench, coneSize);
            // Three, one inside the other. A single piece, because what runs out is faded as a whole.
            Turned("Visual", cones.transform, Vector3.down * ConeHeight / 2f, ArtMeshes.Lathe("Volcano Cone Stack", 32, true,
                (0.045f, 0f), (0.055f, 0f), (0.0505f, 0.011f), (0.055f, 0.011f), (0.0505f, 0.022f), (0.055f, 0.022f), (0.0205f, 0.1f), (0.0165f, 0.1f)), "ConePaper");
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

            // Finished ones at each side of the sign: a simple one next to one with everything it takes.
            foreach (var side in new[] { -1f, 1f })
            {
                Seen("Shelf", parent, new Vector3(side * 0.8f, 1.5f, 2.31f), new Vector3(0.5f, 0.02f, 0.23f), Mat("Wood"));
                for (var i = 0; i < 2; i++)
                {
                    var sample = Group("Sample", parent);
                    sample.localPosition = new Vector3(side * 0.8f + (i == 0 ? -0.15f : 0.09f), 1.51f, 2.31f);
                    var mix = i == 0 ? Mix(("BlackPowder", 1))
                        : side < 0f ? Mix(("BlackPowder", 2), ("PigmentBlue", 2), ("PigmentRed", 1)) : Mix(("BlackPowder", 2), ("PigmentGreen", 3));
                    // From the bottom up, which is how they are painted; the pieces go from the top down.
                    var jars = mix.SelectMany(dose => Enumerable.Repeat(JarOf(dose.Chemical), dose.Count)).ToArray();
                    var shape = VolcanoPieces(sample, isOpen: false);
                    var layers = Enumerable.Range(1, jars.Length).Select(layer => sample.Find($"Tier {layer}").GetComponent<Renderer>()).ToArray();
                    Freeze(shape, new[] { mix }, layer => jars[jars.Length - 1 - layer], layers);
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
