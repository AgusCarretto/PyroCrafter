using System.Collections.Generic;
using System.Linq;
using PyroCrafter.Data;
using PyroCrafter.Pyrotechnics;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// How every firework is drawn, finished and on its bench. The pieces are turned on a lathe, with their origin at the base.
    /// </summary>
    public static partial class Phase1SceneBuilder
    {
        // Only the current prefabs have it: without it, they are made again.
        private const string NewestFireworkPart = "Fuse Tip/Ember";

        private const float CrackerWidth = 0.035f, CrackerHeight = 0.09f;
        private const float BombWidth = 0.054f, BombHeight = 0.09f;

        private static void UseFirework(ShellSO shell, string prefab, System.Func<GameObject> create, string newestPart = NewestFireworkPart)
        {
            var firework = LoadOrCreatePrefab(prefab, create, newestPart);
            if (shell.FireworkPrefab != firework) Set(shell, "fireworkPrefab", so => so.objectReferenceValue = firework);
        }

        // ---- The first line: rolled cardboard

        private static GameObject CreatePennyCracker(GameTextSO texts)
        {
            var item = CarryableBody("PennyCracker", null, new Vector3(CrackerWidth, CrackerHeight, CrackerWidth));
            var body = Group("Body", item.transform);
            body.localPosition = Vector3.down * CrackerHeight / 2f;
            CrackerTube(body);
            var looks = new[]
            {
                Bands("Band", "PrintCream", 0.034f, 0f), Bands("Double Band", "PrintGold", 0.0165f, 0.0145f, -0.0145f),
                Bands("Triple Band", "PrintTeal", 0.0125f, 0.0195f, 0f, -0.0195f)
            };
            return Firework(item, texts, new Vector3(0f, 0.04f, 0f), Quaternion.Euler(0f, 0f, -14f), looks);

            GameObject Bands(string name, string material, float height, params float[] places)
            {
                var group = Group(name, item.transform);
                foreach (var place in places)
                    Turned("Band", group, new Vector3(0f, place, 0f), ArtMeshes.Lathe($"Print Band {height * 1000f:0.0}", 20, true,
                        (0.0174f, -height / 2f), (0.0181f, 0.0008f - height / 2f), (0.0181f, height / 2f - 0.0008f), (0.0174f, height / 2f)), material);
                return group.gameObject;
            }
        }

        // Closed at both ends by folding the cardboard inwards. The folds are a single piece, which goes through the inside of the tube.
        private static void CrackerTube(Transform parent)
        {
            Turned("Tube", parent, Vector3.zero, ArtMeshes.Lathe("Cracker Tube", 20, true, (0.0172f, 0.005f), (0.0174f, 0.006f), (0.0174f, 0.084f), (0.0172f, 0.085f)), "CrackerPaper");
            Turned("Folds", parent, Vector3.zero, ArtMeshes.Lathe("Cracker Folds", 20, true,
                (0f, 0.0045f), (0.0105f, 0.004f), (0.0135f, 0.0008f), (0.016f, 0f), (0.0179f, 0.0018f), (0.0182f, 0.0075f), (0.0176f, 0.009f), (0.0155f, 0.0095f),
                (0.0155f, 0.0805f), (0.0176f, 0.081f), (0.0182f, 0.0825f), (0.0179f, 0.0882f), (0.016f, 0.09f), (0.0135f, 0.0892f), (0.0105f, 0.086f), (0f, 0.0855f)), "KraftFold");
        }

        private static StationShape ShapeTube(Transform work)
        {
            var mouth = new Vector3(0f, CrackerHeight, 0f);
            var flat = Group("Flat Cardboard", work);
            Seen("Sheet", flat, new Vector3(0f, 0.003f, 0f), new Vector3(0.11f, 0.006f, 0.09f), Mat("CrackerPaper"));

            var open = Tube("Open Tube");
            Turned("Body", open, Vector3.zero, ArtMeshes.Lathe("Cracker Open", 20, true,
                (0.0174f, 0f), (0.0174f, 0.089f), (0.017f, 0.09f), (0.0147f, 0.09f), (0.0145f, 0.089f), (0.0145f, 0.08f)), "CrackerPaper");
            Cylinder("Mouth", open, new Vector3(0f, 0.086f, 0f), new Vector3(0.0288f, 0.001f, 0.0288f), Quaternion.identity, Mat("Powder"));
            var powder = Ball("Powder", open, mouth, new Vector3(0.0295f, 0.01f, 0.0295f), Mat("Powder"));

            var disc = Group("Separator", open);
            Cylinder("Disc", disc, mouth, new Vector3(0.033f, 0.004f, 0.033f), Quaternion.identity, Mat("Paper"));
            var rings = new GameObject[2];
            for (var i = 0; i < rings.Length; i++)
            {
                rings[i] = Group($"Chamber Ring {i + 1}", open).gameObject;
                Cylinder("Ring", rings[i].transform, new Vector3(0f, CrackerHeight * (i + 1) / 3f, 0f), new Vector3(0.037f, 0.008f, 0.037f), Quaternion.identity, Mat("Paper"));
            }

            var closed = Tube("Sealed Tube");
            CrackerTube(closed);
            return new StationShape { Flat = flat, Open = open, Closed = closed, Powder = powder, Separator = disc, Rings = rings, MoundPerDose = 0.009f };

            Transform Tube(string name)
            {
                var tube = Group(name, work);
                MakeAimable(tube, new Vector3(CrackerWidth, CrackerHeight, CrackerWidth));
                return tube;
            }
        }

        // ---- The second line: moulded plastic

        private static GameObject CreateColorBomb(GameTextSO texts)
        {
            var item = CarryableBody("ColorBomb", null, new Vector3(BombWidth, BombHeight, BombWidth));
            var body = Group("Body", item.transform);
            body.localPosition = Vector3.down * BombHeight / 2f;
            var lens = BombShell(body);
            // From the top down, which is the order they go off in.
            var looks = new[] { Bands("Band", 0f), Bands("Double Band", 0.0095f, -0.0095f), Bands("Triple Band", 0.0148f, 0f, -0.0148f) };
            return Firework(item, texts, new Vector3(0f, 0.0455f, 0f), Quaternion.Euler(0f, 0f, -14f), looks, lens);

            GameObject Bands(string name, params float[] places)
            {
                var group = Group(name, item.transform);
                foreach (var place in places)
                    Turned("Stage", group, new Vector3(0f, place - 0.0075f, 0f), ArtMeshes.Lathe("Bomb Ring", 24, false,
                        (0.0246f, -0.0052f), (0.0262f, -0.0046f), (0.027f, -0.0025f), (0.027f, 0.0025f), (0.0262f, 0.0046f), (0.0246f, 0.0052f)), "ColorRing");
                return group.gameObject;
            }
        }

        /// <returns>The lens at the top, which lights up before each explosion.</returns>
        private static Renderer BombShell(Transform parent)
        {
            Turned("Capsule", parent, Vector3.zero, ArtMeshes.Lathe("Bomb Body", 24, false, (0.0248f, 0.01f), (0.0248f, 0.066f)), "BombPlastic");
            Turned("Foot", parent, Vector3.zero, BombFoot(), "BombRim");
            return BombLid(parent, 0.0635f);
        }

        private static Mesh BombFoot() => ArtMeshes.Lathe("Bomb Foot", 24, false,
            (0f, 0.002f), (0.018f, 0.002f), (0.0195f, 0f), (0.0235f, 0f), (0.0262f, 0.0025f), (0.027f, 0.006f), (0.0266f, 0.0105f), (0.0244f, 0.0125f));

        private static Renderer BombLid(Transform parent, float bottom)
        {
            var place = Vector3.up * bottom;
            Turned("Lid", parent, place, ArtMeshes.Lathe("Bomb Lid", 24, false,
                (0f, 0.0005f), (0.0244f, 0f), (0.0266f, 0.002f), (0.027f, 0.0055f), (0.0258f, 0.0085f), (0.0215f, 0.0125f), (0.0165f, 0.0155f), (0.0145f, 0.0165f)), "BombRim");
            Turned("Nozzle", parent, place, ArtMeshes.Lathe("Bomb Nozzle", 20, false,
                (0.0155f, 0.0145f), (0.0158f, 0.016f), (0.0152f, 0.0205f), (0.0138f, 0.0225f), (0.0118f, 0.0225f), (0.0112f, 0.021f)), "Brass");
            return Turned("Lens", parent, place, ArtMeshes.Lathe("Bomb Lens", 20, false,
                (0.0116f, 0.021f), (0.011f, 0.0242f), (0.0085f, 0.0268f), (0.0045f, 0.0283f), (0f, 0.0288f)), "Lens");
        }

        // In a single piece, because what runs out is faded as a whole.
        private static Renderer BombWhole(string name, Transform parent, Vector3 position, Quaternion rotation)
        {
            var whole = Turned(name, parent, position, ArtMeshes.Lathe("Bomb Whole", 24, false,
                (0f, -0.045f), (0.0235f, -0.045f), (0.0262f, -0.0425f), (0.027f, -0.039f), (0.0266f, -0.0345f), (0.0248f, -0.0325f), (0.0248f, -0.0325f),
                (0.0248f, 0.0185f), (0.0248f, 0.0185f), (0.0266f, 0.0205f), (0.027f, 0.024f), (0.0258f, 0.027f), (0.0215f, 0.031f), (0.0155f, 0.034f), (0.0155f, 0.034f),
                (0.0152f, 0.039f), (0.0138f, 0.041f), (0.0085f, 0.0435f), (0f, 0.045f)), "BombPlastic");
            whole.transform.localRotation = rotation;
            return whole;
        }

        private static StationShape ShapeCapsule(Transform work)
        {
            const float rim = 0.055f;
            var flat = Group("Closed Capsule", work);
            BombWhole("Whole", flat, new Vector3(0f, BombWidth / 2f, 0f), Quaternion.Euler(0f, 0f, 90f));

            var open = Half("Open Capsule", rim);
            Turned("Body", open, Vector3.zero, ArtMeshes.Lathe("Bomb Cup", 24, false,
                (0.0248f, 0.01f), (0.0248f, rim - 0.001f), (0.0242f, rim), (0.0227f, rim), (0.0225f, rim - 0.001f), (0.0225f, rim - 0.01f)), "BombPlastic");
            Turned("Foot", open, Vector3.zero, BombFoot(), "BombRim");
            Cylinder("Mouth", open, new Vector3(0f, rim - 0.004f, 0f), new Vector3(0.045f, 0.001f, 0.045f), Quaternion.identity, Mat("Powder"));
            var lid = Group("Lid", open);
            lid.localPosition = new Vector3(-0.078f, 0f, 0.02f);
            BombLid(lid, 0f);
            var powder = Ball("Powder", open, new Vector3(0f, rim, 0f), new Vector3(0.0445f, 0.01f, 0.0445f), Mat("Powder"));

            var disc = Group("Separator", open);
            Cylinder("Disc", disc, new Vector3(0f, rim, 0f), new Vector3(0.05f, 0.004f, 0.05f), Quaternion.identity, Mat("Paper"));
            var rings = new GameObject[2];
            for (var i = 0; i < rings.Length; i++)
            {
                rings[i] = Group($"Chamber Ring {i + 1}", open).gameObject;
                Cylinder("Ring", rings[i].transform, new Vector3(0f, 0.027f + i * 0.013f, 0f), new Vector3(0.053f, 0.006f, 0.053f), Quaternion.identity, Mat("Paper"));
            }

            var closed = Half("Sealed Capsule", BombHeight);
            BombShell(closed);
            return new StationShape { Flat = flat, Open = open, Closed = closed, Powder = powder, Separator = disc, Rings = rings, MoundPerDose = 0.007f };

            Transform Half(string name, float height)
            {
                var half = Group(name, work);
                MakeAimable(half, new Vector3(BombWidth, height, BombWidth));
                return half;
            }
        }

        // ---- The third line: a tube with a nose, on a stick

        // Only the current prefab has it.
        private const string NewestRocketPart = "Body/Trim 3";
        private const float HolderHeight = 0.01f, HolderWidth = 0.066f;

        private static GameObject CreateSkyRocket(GameTextSO texts)
        {
            var size = new RocketShape.Size(1, false, 1);
            var item = CarryableBody("SkyRocket", null, new Vector3(0.05f, size.Height, 0.05f));
            var body = Group("Body", item.transform);
            body.localPosition = Vector3.down * size.Height / 2f;
            var shape = RocketPieces(body, RocketStage.Guided);
            return Firework(item, texts, new Vector3(-0.003f, size.Tail - size.Height / 2f + 0.003f, 0f), Quaternion.Euler(0f, 0f, 166f), new GameObject[0], shape: shape);
        }

        private enum RocketStage { Open, Closed, Guided }

        // Everything is made for the simplest one. The shape stretches it and shows what each recipe has.
        private static RocketShape RocketPieces(Transform parent, RocketStage stage, BoxCollider aim = null)
        {
            const float radius = RocketShape.BaseRadius, length = RocketShape.BaseTube;
            var isOpen = stage == RocketStage.Open;
            var so = new SerializedObject(parent.gameObject.AddComponent<RocketShape>());
            so.FindProperty("isOpen").boolValue = isOpen;
            Assign(so, "aim", aim);
            Assign(so, "tube", Turned("Tube", parent, Vector3.zero, isOpen
                ? ArtMeshes.Lathe("Rocket Cup", 22, true, (radius, 0f), (radius, length), (radius - 0.0022f, length), (radius - 0.0022f, length - 0.01f))
                : RocketPaper(), "RocketPaper").transform);
            if (!isOpen)
                Assign(so, "fold", Turned("Tail", parent, Vector3.zero, ArtMeshes.Lathe("Rocket Fold", 22, true,
                    (0f, 0.007f), (0.007f, 0.006f), (0.0125f, -0.0005f), (0.0167f, 0f), (0.0174f, 0.002f), (0.0174f, 0.008f), (0.0163f, 0.0093f)), "KraftFold").transform);

            var nose = Group("Nose", parent);
            // It waits next to the tube until it is closed.
            if (isOpen) nose.localPosition = new Vector3(-0.085f, 0f, 0.025f);
            Assign(so, "nose", nose);
            AssignAll(so, "noses", RocketNoses(nose));

            // It whistles through the holes.
            var whistle = Group("Whistle", parent);
            Turned("Ring", whistle, Vector3.zero, ArtMeshes.Lathe("Rocket Whistle Collar", 24, false,
                (radius, 0.004f), (0.0212f, 0.0052f), (0.0221f, 0.0075f), (0.0205f, 0.0098f), (0.02f, 0.0198f), (0.0218f, 0.022f), (0.0208f, 0.0242f), (radius, 0.0252f)), "Brass");
            for (var i = 0; i < 6; i++)
            {
                var way = Quaternion.Euler(0f, 30f + i * 60f, 0f) * Vector3.forward;
                Round("Hole", whistle, way * 0.0194f + Vector3.up * 0.0148f, Vector3.one * 0.0062f, "Powder");
            }

            Assign(so, "whistle", whistle.gameObject);

            const float half = RocketShape.BaseBand / 2f;
            var bands = new Renderer[2];
            for (var i = 0; i < bands.Length; i++)
                bands[i] = Turned($"Band {i + 1}", parent, Vector3.zero, ArtMeshes.Lathe("Rocket Band", 24, false,
                    (radius, -half), (0.018f, 0.001f - half), (0.0187f, 0.004f - half), (0.0187f, half - 0.004f), (0.018f, half - 0.001f), (radius, half)), "ColorRing");
            AssignAll(so, "bands", bands);
            var trims = new Transform[3];
            for (var i = 0; i < trims.Length; i++)
                trims[i] = Turned($"Trim {i + 1}", parent, Vector3.zero, ArtMeshes.Lathe("Rocket Trim", 24, false,
                    (radius, -0.0032f), (0.0189f, -0.0024f), (0.0196f, 0f), (0.0189f, 0.0024f), (radius, 0.0032f)), "Brass").transform;
            AssignAll(so, "trims", trims);

            if (isOpen) Assign(so, "mouth", Group("Mouth", parent));
            if (stage == RocketStage.Guided)
            {
                Cylinder("Stick", parent, Vector3.zero, Vector3.one, Quaternion.identity, Mat("PaleWood"));
                Assign(so, "stick", parent.Find("Stick"));
                var ties = new Transform[2];
                for (var i = 0; i < ties.Length; i++)
                    ties[i] = Turned($"Tie {i + 1}", parent, Vector3.zero, ArtMeshes.Lathe("Rocket Binding", 24, false,
                        (radius, -0.0045f), (0.0171f, -0.0034f), (0.0171f, 0.0034f), (radius, 0.0045f)), "Tape").transform;
                AssignAll(so, "ties", ties);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            var shape = parent.GetComponent<RocketShape>();
            shape.Show(new[] { new ChemicalDose[0] });
            return shape;
        }

        private static Mesh RocketPaper()
        {
            const float radius = RocketShape.BaseRadius, length = RocketShape.BaseTube;
            return ArtMeshes.Lathe("Rocket Tube Paper", 22, true, (0f, 0f), (radius, 0f), (radius, 0f), (radius, length), (radius, length), (0f, length));
        }

        // A plain cone; a rounder one over a brass collar; and a great one over a flared skirt, with a golden band and tip.
        private static GameObject[] RocketNoses(Transform parent)
        {
            var simple = Group("Simple", parent);
            Turned("Cone", simple, Vector3.zero, ArtMeshes.Lathe("Rocket Nose A", 24, false,
                (0f, 0f), (0.0186f, 0f), (0.0186f, 0f), (0.0189f, 0.0025f), (0.0014f, 0.0442f), (0f, 0.045f)), "NosePaint");

            var round = Group("Round", parent);
            Turned("Collar", round, Vector3.zero, ArtMeshes.Lathe("Rocket Collar B", 24, false,
                (0f, 0f), (0.0192f, 0f), (0.0203f, 0.0016f), (0.0203f, 0.0074f), (0.0192f, 0.009f), (0.017f, 0.009f)), "Brass");
            Turned("Cone", round, Vector3.zero, ArtMeshes.Lathe("Rocket Nose B", 24, false,
                (0.0182f, 0.0085f), (0.0184f, 0.013f), (0.0172f, 0.024f), (0.0143f, 0.036f), (0.0098f, 0.047f), (0.0046f, 0.0558f), (0f, 0.06f)), "NosePaint");

            var great = Group("Great", parent);
            Turned("Skirt", great, Vector3.zero, ArtMeshes.Lathe("Rocket Skirt C", 24, false,
                (0f, 0f), (0.0196f, 0f), (0.0232f, 0.003f), (0.0238f, 0.0062f), (0.0228f, 0.009f), (0.019f, 0.0102f)), "Brass");
            Turned("Cone", great, Vector3.zero, ArtMeshes.Lathe("Rocket Nose C", 24, false,
                (0.0216f, 0.0085f), (0.0219f, 0.015f), (0.0208f, 0.028f), (0.0178f, 0.042f), (0.0132f, 0.055f), (0.0072f, 0.0665f), (0.0036f, 0.071f)), "NosePaint");
            Turned("Band", great, Vector3.zero, ArtMeshes.Lathe("Rocket Nose Band C", 24, false,
                (0.0207f, 0.0265f), (0.0217f, 0.0275f), (0.0193f, 0.0385f), (0.0183f, 0.0385f)), "PrintGold");
            Turned("Tip", great, Vector3.zero, ArtMeshes.Lathe("Rocket Tip C", 16, false,
                (0.0052f, 0.068f), (0.0054f, 0.0695f), (0.0036f, 0.073f), (0f, 0.075f)), "Brass");
            return new[] { simple.gameObject, round.gameObject, great.gameObject };
        }

        // Upright in a ring, with the nose next to it while it is open. The stick lifts it off the bench.
        private static StationShape ShapeRocket(Transform work)
        {
            const float radius = RocketShape.BaseRadius;
            var flat = Group("Closed Tube", work);
            Turned("Tube", flat, new Vector3(RocketShape.BaseTube / 2f, radius, 0f), RocketPaper(), "RocketPaper").transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            var open = Held("Open Tube", RocketStage.Open);
            var mouth = open.Mouth;
            Cylinder("Inside", mouth, new Vector3(0f, -0.003f, 0f), new Vector3(0.0286f, 0.001f, 0.0286f), Quaternion.identity, Mat("Powder"));
            var powder = Ball("Powder", mouth, Vector3.zero, new Vector3(0.0296f, 0.01f, 0.0296f), Mat("Powder"));
            var disc = Group("Separator", mouth);
            Cylinder("Disc", disc, Vector3.zero, new Vector3(0.0322f, 0.004f, 0.0322f), Quaternion.identity, Mat("Paper"));

            var closed = Held("Sealed Tube", RocketStage.Closed);
            var guided = Held("Rocket", RocketStage.Guided);
            // Its own bands already tell which chambers are closed.
            return new StationShape
            {
                Flat = flat, Open = open.transform, Closed = closed.transform, Guided = guided.transform, Powder = powder, Separator = disc, Rings = new GameObject[0],
                MoundPerDose = 0.005f, Shapes = new FireworkShape[] { open, closed, guided }, OutputSpacing = 0.085f, MaxOutputs = 6
            };

            RocketShape Held(string name, RocketStage stage)
            {
                var piece = Group(name, work);
                Cylinder("Holder", piece, new Vector3(0f, HolderHeight / 2f, 0f), new Vector3(HolderWidth, HolderHeight, HolderWidth), Quaternion.identity, Mat("DarkMetal"));
                MakeAimable(piece, new Vector3(0.03f, 0.1f, 0.03f));
                return RocketPieces(piece, stage, piece.GetComponent<BoxCollider>());
            }
        }

        /// <summary>One to look at, for good: what it does not show is taken out, and its colours are those of the jars.</summary>
        private static void Freeze(FireworkShape shape, IReadOnlyList<ChemicalDose>[] chambers, System.Func<int, string> materialOf, IReadOnlyList<Renderer> painted)
        {
            shape.Show(chambers);
            for (var i = 0; i < painted.Count; i++)
            {
                painted[i].SetPropertyBlock(null);
                painted[i].sharedMaterial = Mat(materialOf(i));
            }

            foreach (var piece in shape.GetComponentsInChildren<Transform>(true))
                if (piece != null && !piece.gameObject.activeSelf) Object.DestroyImmediate(piece.gameObject);
            Object.DestroyImmediate(shape);
        }

        private static ChemicalDose[] Mix(params (string File, int Count)[] doses) =>
            doses.Select(dose => new ChemicalDose(AssetDatabase.LoadAssetAtPath<ChemicalSO>($"{Root}/Data/Chemicals/{dose.File}.asset"), dose.Count)).ToArray();

        private static string JarOf(ChemicalSO chemical) => chemical.Id switch
        {
            "pigment_red" => "JarRed",
            "pigment_green" => "JarGreen",
            "pigment_blue" => "JarBlue",
            _ => "PrintGold"
        };

        // ---- What all of them share

        /// <param name="fuseBase">Where the cord goes in.</param>
        /// <param name="lens">What lights up before each explosion. Optional.</param>
        /// <param name="shape">For those that grow with what they have inside. Optional.</param>
        private static GameObject Firework(GameObject item, GameTextSO texts, Vector3 fuseBase, Quaternion fuseLean, GameObject[] looks, Renderer lens = null, FireworkShape shape = null)
        {
            const float length = 0.034f;
            var cord = Turned("Fuse", item.transform, fuseBase, ArtMeshes.Lathe("Cord", 10, true,
                (0.0031f, 0f), (0.003f, length - 0.002f), (0.0022f, length), (0f, length)), "Cord").transform;
            cord.localRotation = fuseLean;
            var tip = Group("Fuse Tip", item.transform);
            tip.localPosition = fuseBase + fuseLean * Vector3.up * length;
            var ember = Round("Ember", tip, Vector3.zero, Vector3.one * 0.0085f, "EmberCore");
            Quiet(ember.gameObject).SetActive(false);

            var so = new SerializedObject(item.AddComponent<FireworkItem>());
            Assign(so, "texts", texts);
            Assign(so, "fuseTip", tip);
            Assign(so, "cord", cord);
            Assign(so, "ember", ember.transform);
            Assign(so, "lens", lens);
            AssignAll(so, "chamberLooks", looks);
            Assign(so, "shape", shape);
            so.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }
    }
}
