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

        // From the foot of the stick to the tip of the nose. The shelves of the stand leave 31 cm.
        private const float RocketHeight = 0.28f;
        private const float RocketTubeWidth = 0.024f, RocketTubeHeight = 0.092f, RocketNoseHeight = 0.037f;
        // Where the tube starts, from the foot of the stick.
        private const float RocketTail = RocketHeight - RocketNoseHeight - RocketTubeHeight;

        private static void UseFirework(ShellSO shell, string prefab, System.Func<GameObject> create)
        {
            var firework = LoadOrCreatePrefab(prefab, create, NewestFireworkPart);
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

        private static GameObject CreateSkyRocket(GameTextSO texts)
        {
            // Wide enough to stand on the ground, where it can also be lit.
            var item = CarryableBody("SkyRocket", null, new Vector3(0.044f, RocketHeight, 0.044f));
            var body = Group("Body", item.transform);
            body.localPosition = Vector3.down * RocketHeight / 2f;
            RocketTubeAndNose(body, RocketTail);
            RocketStick(body);

            // From the nose down, which is the order they were loaded in.
            var looks = new[] { Look("Band", 1), Look("Double Band", 2) };
            var whistle = Group("Whistle", item.transform);
            whistle.localPosition = body.localPosition;
            RocketWhistle(whistle, RocketTail);
            return Firework(item, texts, new Vector3(-0.002f, RocketTail - RocketHeight / 2f + 0.003f, 0f), Quaternion.Euler(0f, 0f, 166f), looks, whistle: whistle.gameObject);

            GameObject Look(string name, int stages)
            {
                var look = Group(name, item.transform);
                look.localPosition = body.localPosition;
                RocketStages(look, RocketTail, stages);
                return look.gameObject;
            }
        }

        /// <param name="tail">Height of the bottom of the tube.</param>
        private static void RocketTubeAndNose(Transform parent, float tail)
        {
            Turned("Tube", parent, new Vector3(0f, tail, 0f), RocketPaper(), "RocketPaper");
            Turned("Tail", parent, new Vector3(0f, tail, 0f), ArtMeshes.Lathe("Rocket Tail", 18, true,
                (0f, 0.006f), (0.005f, 0.005f), (0.009f, -0.0005f), (0.0122f, 0f), (0.0127f, 0.0015f), (0.0127f, 0.007f), (0.0118f, 0.008f)), "KraftFold");
            RocketNose(parent, new Vector3(0f, tail + RocketTubeHeight, 0f));
        }

        private static Mesh RocketPaper() => ArtMeshes.Lathe("Rocket Paper", 18, true, (0f, 0f), (0.012f, 0f), (0.012f, 0f), (0.012f, RocketTubeHeight), (0.012f, RocketTubeHeight), (0f, RocketTubeHeight));

        private static void RocketNose(Transform parent, Vector3 position) => Turned("Nose", parent, position, ArtMeshes.Lathe("Rocket Nose", 20, false,
            (0f, 0f), (0.0136f, 0f), (0.0136f, 0f), (0.0139f, 0.003f), (0.0131f, 0.0095f), (0.011f, 0.0185f), (0.0078f, 0.0272f), (0.0042f, 0.0338f), (0.0015f, 0.0365f), (0f, RocketNoseHeight)), "NosePaint");

        private static void RocketStick(Transform parent)
        {
            const float length = RocketHeight - RocketNoseHeight - 0.012f;
            Cylinder("Stick", parent, new Vector3(0.0148f, length / 2f, 0f), new Vector3(0.0052f, length, 0.0052f), Quaternion.identity, Mat("PaleWood"));
            foreach (var height in new[] { 0.024f, 0.07f })
                Turned("Tie", parent, new Vector3(0.0024f, RocketTail + height, 0f), ArtMeshes.Lathe("Rocket Tie", 18, false,
                    (0.0146f, -0.003f), (0.0152f, -0.0022f), (0.0152f, 0.0022f), (0.0146f, 0.003f)), "Tape").transform.localScale = new Vector3(1f, 1f, 0.84f);
        }

        // The rings come first: each one takes the colour of its own load. What follows is the same for all.
        private static void RocketStages(Transform parent, float tail, int stages)
        {
            for (var i = 0; i < stages; i++)
                Turned("Stage", parent, new Vector3(0f, tail + 0.047f + (stages - 1 - 2 * i) * 0.0075f, 0f), ArtMeshes.Lathe("Rocket Ring", 20, false,
                    (0.0118f, -0.0055f), (0.0133f, -0.0045f), (0.0137f, 0f), (0.0133f, 0.0045f), (0.0118f, 0.0055f)), "ColorRing");
            Turned("Collar", parent, new Vector3(0f, tail + RocketTubeHeight - 0.0055f, 0f), ArtMeshes.Lathe("Rocket Collar", 20, false,
                (0.0118f, 0f), (0.0129f, 0.0008f), (0.0133f, 0.0055f)), stages > 1 ? "Brass" : "Paper");
        }

        // It whistles through the holes.
        private static void RocketWhistle(Transform parent, float tail)
        {
            Turned("Ring", parent, new Vector3(0f, tail + 0.0085f, 0f), ArtMeshes.Lathe("Rocket Whistle", 20, false,
                (0.0118f, 0f), (0.0152f, 0.0012f), (0.0157f, 0.003f), (0.0148f, 0.0045f), (0.0145f, 0.009f), (0.0155f, 0.0105f), (0.015f, 0.012f), (0.0118f, 0.0128f)), "Brass");
            for (var i = 0; i < 6; i++)
            {
                var way = Quaternion.Euler(0f, 30f + i * 60f, 0f) * Vector3.forward;
                Round("Hole", parent, way * 0.0141f + Vector3.up * (tail + 0.0152f), Vector3.one * 0.0038f, "Powder");
            }
        }

        // Upright in a ring, with the nose next to it while it is open. The stick lifts it off the bench.
        private static StationShape ShapeRocket(Transform work)
        {
            const float foot = 0.004f, rim = foot + RocketTubeHeight;
            var flat = Group("Closed Tube", work);
            Turned("Tube", flat, new Vector3(RocketTubeHeight / 2f, RocketTubeWidth / 2f, 0f), RocketPaper(), "RocketPaper").transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            var open = Held("Open Tube", rim);
            Turned("Body", open, new Vector3(0f, foot, 0f), ArtMeshes.Lathe("Rocket Open", 18, true, (0.012f, 0f), (0.012f, RocketTubeHeight), (0.0103f, RocketTubeHeight), (0.0103f, RocketTubeHeight - 0.01f)), "RocketPaper");
            Cylinder("Mouth", open, new Vector3(0f, rim - 0.003f, 0f), new Vector3(0.0205f, 0.001f, 0.0205f), Quaternion.identity, Mat("Powder"));
            RocketNose(open, new Vector3(-0.06f, 0f, 0.02f));
            var powder = Ball("Powder", open, new Vector3(0f, rim, 0f), new Vector3(0.0215f, 0.01f, 0.0215f), Mat("Powder"));
            var disc = Group("Separator", open);
            Cylinder("Disc", disc, new Vector3(0f, rim, 0f), new Vector3(0.0235f, 0.004f, 0.0235f), Quaternion.identity, Mat("Paper"));
            var ring = Group("Chamber Ring 1", open).gameObject;
            Cylinder("Ring", ring.transform, new Vector3(0f, rim * 0.5f, 0f), new Vector3(0.027f, 0.008f, 0.027f), Quaternion.identity, Mat("Paper"));

            var closed = Held("Sealed Tube", rim + RocketNoseHeight);
            RocketTubeAndNose(closed, foot);
            var guided = Held("Rocket", RocketHeight);
            RocketTubeAndNose(guided, RocketTail);
            RocketStick(guided);
            return new StationShape
            {
                Flat = flat, Open = open, Closed = closed, Guided = guided, Powder = powder, Separator = disc, Rings = new[] { ring }, MoundPerDose = 0.005f
            };

            Transform Held(string name, float height)
            {
                var piece = Group(name, work);
                Cylinder("Holder", piece, new Vector3(0f, 0.005f, 0f), new Vector3(0.05f, 0.01f, 0.05f), Quaternion.identity, Mat("DarkMetal"));
                MakeAimable(piece, new Vector3(0.03f, height, 0.03f));
                return piece;
            }
        }

        // ---- What all of them share

        /// <param name="fuseBase">Where the cord goes in.</param>
        /// <param name="lens">What lights up before each explosion. Optional.</param>
        /// <param name="whistle">Seen only on those that whistle. Optional.</param>
        private static GameObject Firework(GameObject item, GameTextSO texts, Vector3 fuseBase, Quaternion fuseLean, GameObject[] looks, Renderer lens = null, GameObject whistle = null)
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
            Assign(so, "whistleLook", whistle);
            so.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }
    }
}
