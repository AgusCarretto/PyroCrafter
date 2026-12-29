using System.Collections.Generic;
using PyroCrafter.Core;
using UnityEngine;

namespace PyroCrafter.Editor
{
    /// <summary>The people: one body for everyone, and on top of it the hair, the clothes and the things that tell them apart.</summary>
    public static partial class Phase1SceneBuilder
    {
        // Seen from the side, a body is this much thinner than from the front.
        private const float BodySquash = 0.68f;
        private const float HeadBase = 1.45f;

        private enum HairStyle { Short, Long, Bun, Curly }

        /// <summary>The parts of a figure that are moved or dressed after building it.</summary>
        private sealed class Figure
        {
            // Left and right, turning from the hip and from the shoulder.
            public Transform[] Legs, Arms;
            public Transform Head;
            public readonly List<Renderer> Shirt = new(), Trousers = new(), Hair = new(), Skin = new(), Shoes = new();
        }

        private static Figure BuildFigure(Transform body, Transform visual, string shirt, string trousers, string hair, string skin, HairStyle? style = HairStyle.Short)
        {
            body.gameObject.layer = GameLayers.Npc;
            var shape = body.gameObject.AddComponent<CapsuleCollider>();
            shape.center = new Vector3(0f, 0.87f, 0f);
            shape.height = 1.74f;
            shape.radius = 0.24f;

            var figure = new Figure { Legs = new Transform[2], Arms = new Transform[2] };
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? -1f : 1f;
                var leg = Group("Leg", visual);
                leg.localPosition = new Vector3(side * 0.088f, 0.86f, 0f);
                figure.Trousers.Add(Turned("Trouser", leg, new Vector3(0f, -0.79f, 0f), ArtMeshes.Lathe("Trouser", 14, false,
                    (0.068f, 0f), (0.074f, 0.012f), (0.066f, 0.05f), (0.072f, 0.38f), (0.088f, 0.68f), (0.086f, 0.8f), (0.05f, 0.86f)), trousers));
                figure.Shoes.Add(Round("Shoe", leg, new Vector3(0f, -0.795f, 0.045f), new Vector3(0.118f, 0.115f, 0.262f), "Shoes"));
                Round("Sole", leg, new Vector3(0f, -0.838f, 0.045f), new Vector3(0.124f, 0.044f, 0.272f), "Trim");
                figure.Legs[i] = leg;

                var arm = Group("Arm", visual);
                arm.localPosition = new Vector3(side * 0.212f, 1.34f, 0f);
                figure.Shirt.Add(Turned("Sleeve", arm, new Vector3(side * 0.008f, -0.27f, 0f), ArtMeshes.Lathe("Sleeve", 12, false,
                    (0.04f, 0f), (0.056f, 0f), (0.057f, 0.015f), (0.055f, 0.12f), (0.062f, 0.24f), (0.048f, 0.295f), (0f, 0.315f)), shirt));
                // Never quite straight, or they would look like planks.
                var elbow = Group("Elbow", arm);
                elbow.localPosition = new Vector3(side * 0.01f, -0.25f, 0f);
                elbow.localRotation = Quaternion.Euler(-14f, 0f, 0f);
                figure.Skin.Add(Turned("Forearm", elbow, new Vector3(0f, -0.24f, 0f), ArtMeshes.Lathe("Forearm", 12, false,
                    (0.026f, 0f), (0.029f, 0.04f), (0.04f, 0.16f), (0.041f, 0.24f), (0.02f, 0.27f)), skin));
                figure.Skin.Add(Round("Hand", elbow, new Vector3(0f, -0.278f, 0.004f), new Vector3(0.062f, 0.1f, 0.078f), skin));
                figure.Skin.Add(Round("Thumb", elbow, new Vector3(-side * 0.012f, -0.262f, 0.042f), new Vector3(0.028f, 0.058f, 0.03f), skin));
                figure.Arms[i] = arm;
            }

            var hips = Turned("Hips", visual, new Vector3(0f, 0.8f, 0f), ArtMeshes.Lathe("Hips", 18, false,
                (0.08f, 0f), (0.15f, 0.025f), (0.17f, 0.09f), (0.163f, 0.17f), (0.1f, 0.18f)), trousers);
            var torso = Turned("Torso", visual, new Vector3(0f, 0.92f, 0f), ArtMeshes.Lathe("Torso", 18, false,
                (0.12f, 0f), (0.17f, 0f), (0.172f, 0.012f), (0.163f, 0.1f), (0.182f, 0.28f), (0.192f, 0.37f), (0.175f, 0.44f), (0.11f, 0.485f), (0.055f, 0.5f)), shirt);
            foreach (var part in new[] { hips, torso }) part.transform.localScale = new Vector3(1f, 1f, BodySquash);
            figure.Trousers.Add(hips);
            figure.Shirt.Add(torso);
            figure.Skin.Add(Turned("Neck", visual, new Vector3(0f, 1.37f, 0f), ArtMeshes.Lathe("Neck", 12, false, (0.062f, 0f), (0.05f, 0.05f), (0.05f, 0.14f)), skin));

            // Its own pivot at the neck, so it can nod.
            var head = Group("Head", visual);
            head.localPosition = new Vector3(0f, HeadBase, 0f);
            figure.Head = head;
            figure.Skin.Add(Turned("Face", head, Vector3.zero, ArtMeshes.Lathe("Face", 20, false,
                (0f, 0f), (0.05f, 0.008f), (0.088f, 0.045f), (0.114f, 0.11f), (0.121f, 0.17f), (0.114f, 0.225f), (0.085f, 0.272f), (0.045f, 0.294f), (0f, 0.3f)), skin));
            foreach (var x in new[] { -1f, 1f })
            {
                figure.Skin.Add(Round("Ear", head, new Vector3(x * 0.12f, 0.142f, -0.004f), new Vector3(0.026f, 0.052f, 0.036f), skin));
                Round("Eye", head, new Vector3(x * 0.042f, 0.158f, 0.107f), new Vector3(0.021f, 0.031f, 0.012f), "Eyes");
                figure.Hair.Add(Seen("Brow", head, new Vector3(x * 0.043f, 0.192f, 0.106f), new Vector3(0.036f, 0.0075f, 0.012f), Mat(hair)).GetComponent<Renderer>());
            }

            figure.Skin.Add(Round("Nose", head, new Vector3(0f, 0.128f, 0.119f), new Vector3(0.026f, 0.034f, 0.026f), skin));
            Quiet(Solid("Smile", head, new Vector3(0f, 0.09f, 0.11f), ArtMeshes.Smile(0.056f, 0.012f, 0.0065f), Mat("Mouth")));
            if (style is { } chosen) figure.Hair.AddRange(Hair(head, chosen, hair).GetComponentsInChildren<Renderer>());
            return figure;
        }

        // The top is the same for all: what changes is what falls from it.
        private static GameObject Hair(Transform head, HairStyle style, string material)
        {
            var hair = Group($"{style} Hair", head);
            Turned("Top", hair, new Vector3(0f, 0.196f, -0.012f), ArtMeshes.Lathe("Hair Top", 18, false,
                (0.118f, 0f), (0.126f, 0.006f), (0.125f, 0.035f), (0.098f, 0.084f), (0.052f, 0.112f), (0f, 0.12f)), material);
            HairBack(hair, style == HairStyle.Long, material);
            if (style == HairStyle.Curly)
            {
                const int curls = 15;
                for (var i = 0; i < curls; i++)
                {
                    // Evenly around the top, from the crown down to the hairline.
                    var around = i * 137.5f * Mathf.Deg2Rad;
                    var up = Mathf.Lerp(1f, 0.24f, i / (curls - 1f));
                    var away = Mathf.Sqrt(1f - up * up);
                    Curl(new Vector3(Mathf.Sin(around) * away * 0.115f, 0.196f + up * 0.108f, Mathf.Cos(around) * away * 0.115f - 0.014f), i);
                }

                return hair.gameObject;
            }

            // Swept to one side.
            var fringe = Round("Fringe", hair, new Vector3(0.022f, 0.232f, 0.078f), new Vector3(0.16f, 0.055f, 0.075f), material);
            fringe.transform.localRotation = Quaternion.Euler(-18f, 14f, -9f);
            if (style == HairStyle.Bun) Round("Bun", hair, new Vector3(0f, 0.3f, -0.095f), new Vector3(0.105f, 0.1f, 0.105f), material);
            return hair.gameObject;

            void Curl(Vector3 position, int seed)
            {
                var curl = Solid("Curl", hair, position, ArtMeshes.Blob(seed % 4), Mat(material));
                curl.transform.localScale = Vector3.one * 0.088f;
            }
        }

        private static Renderer HairBack(Transform parent, bool isLong, string material)
        {
            var back = Turned("Back", parent, new Vector3(0f, 0.08f, 0f), isLong
                ? ArtMeshes.Sheet("Hair Long", 112f, 1f, (0.13f, -0.17f), (0.142f, -0.12f), (0.137f, 0f), (0.129f, 0.09f), (0.122f, 0.15f))
                : ArtMeshes.Sheet("Hair Back", 98f, 1f, (0.112f, -0.012f), (0.122f, 0.012f), (0.127f, 0.07f), (0.124f, 0.15f)), material);
            back.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            return back;
        }

        private static GameObject Cap(Transform head, string material)
        {
            var cap = Group("Cap", head);
            Turned("Crown", cap, new Vector3(0f, 0.194f, -0.008f), ArtMeshes.Lathe("Cap Crown", 18, false,
                (0.126f, 0f), (0.134f, 0f), (0.135f, 0.012f), (0.133f, 0.05f), (0.108f, 0.1f), (0.056f, 0.126f), (0.012f, 0.131f), (0.012f, 0.138f), (0f, 0.14f)), material);
            var visor = Decoration(GameObject.CreatePrimitive(PrimitiveType.Cylinder));
            visor.name = "Visor";
            visor.transform.SetParent(cap, false);
            visor.transform.SetLocalPositionAndRotation(new Vector3(0f, 0.2f, 0.115f), Quaternion.Euler(9f, 0f, 0f));
            visor.transform.localScale = new Vector3(0.205f, 0.006f, 0.19f);
            visor.GetComponent<MeshRenderer>().sharedMaterial = Mat(material);
            return cap.gameObject;
        }

        // From the chest to over the knees, around the body.
        private static void Apron(Transform visual, string material, string pocket)
        {
            var apron = Group("Apron", visual);
            Turned("Skirt", apron, Vector3.zero, ArtMeshes.Sheet("Apron Skirt", 72f, BodySquash + 0.04f, (0.205f, 0.56f), (0.196f, 0.7f), (0.188f, 0.88f), (0.183f, 1.0f)), material);
            Turned("Bib", apron, Vector3.zero, ArtMeshes.Sheet("Apron Bib", 40f, BodySquash + 0.03f, (0.184f, 1f), (0.193f, 1.18f), (0.202f, 1.29f), (0.193f, 1.34f)), material);
            Turned("Belt", apron, Vector3.zero, ArtMeshes.Sheet("Apron Belt", 180f, BodySquash + 0.04f, (0.189f, 0.99f), (0.188f, 1.025f)), material);
            Turned("Pocket", apron, Vector3.zero, ArtMeshes.Sheet("Apron Pocket", 32f, BodySquash + 0.05f, (0.2f, 0.78f), (0.196f, 0.9f)), pocket);
            foreach (var x in new[] { -1f, 1f }) Beam("Strap", apron, new Vector3(x * 0.112f, 1.325f, 0.108f), new Vector3(x * 0.066f, 1.42f, 0.01f), 0.026f, Mat(material));
        }

        private static GameObject Vest(Transform visual, string material, bool isReflective)
        {
            var vest = Group("Vest", visual);
            // Open at the front: seen from behind, and then turned around.
            Back("Cloth", "Vest Cloth", material, (0.186f, 0.9f), (0.178f, 1.02f), (0.196f, 1.2f), (0.205f, 1.3f), (0.186f, 1.375f), (0.128f, 1.41f));
            if (isReflective)
            {
                Back("Stripe", "Vest Stripe Low", "Reflective", (0.186f, 0.97f), (0.184f, 1.012f));
                Back("Stripe", "Vest Stripe High", "Reflective", (0.196f, 1.14f), (0.201f, 1.18f));
            }

            return vest.gameObject;

            void Back(string name, string mesh, string look, params (float, float)[] profile) =>
                Turned(name, vest, Vector3.zero, ArtMeshes.Sheet(mesh, 160f, BodySquash + 0.05f, profile), look).transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        private static GameObject Backpack(Transform visual, string material)
        {
            var pack = Group("Backpack", visual);
            Seen("Bag", pack, new Vector3(0f, 1.16f, -0.205f), new Vector3(0.27f, 0.36f, 0.14f), Mat(material));
            Seen("Pocket", pack, new Vector3(0f, 1.08f, -0.285f), new Vector3(0.2f, 0.15f, 0.04f), Mat(material));
            Seen("Flap", pack, new Vector3(0f, 1.33f, -0.205f), new Vector3(0.25f, 0.05f, 0.13f), Mat("Leather"));
            foreach (var side in new[] { -1f, 1f })
                Strap(pack, 0.028f, new Vector3(side * 0.105f, 1.38f, -0.16f), new Vector3(side * 0.105f, 1.42f, -0.02f),
                    OnChest(side * 40f, 1.37f), OnChest(side * 36f, 1.29f), OnChest(side * 38f, 1.18f), OnChest(side * 52f, 1.06f), OnChest(side * 95f, 1.02f));

            return pack.gameObject;
        }

        private static GameObject ShoulderBag(Transform visual, string material)
        {
            var bag = Group("Shoulder Bag", visual);
            Seen("Bag", bag, new Vector3(0.222f, 0.84f, 0.02f), new Vector3(0.09f, 0.22f, 0.27f), Mat(material));
            Seen("Flap", bag, new Vector3(0.226f, 0.91f, 0.02f), new Vector3(0.095f, 0.1f, 0.28f), Mat("Leather"));
            Strap(bag, 0.024f, new Vector3(0.215f, 0.92f, 0.05f), OnChest(62f, 1.0f), OnChest(38f, 1.09f), OnChest(10f, 1.19f), OnChest(-20f, 1.29f), OnChest(-42f, 1.375f),
                new Vector3(-0.1f, 1.425f, -0.01f), OnChest(-140f, 1.365f), OnChest(-170f, 1.26f), OnChest(-205f, 1.13f), OnChest(-240f, 1.02f), new Vector3(0.215f, 0.92f, -0.03f));
            return bag.gameObject;
        }

        private static void Strap(Transform parent, float width, params Vector3[] points)
        {
            for (var i = 1; i < points.Length; i++) Beam("Strap", parent, points[i - 1], points[i], width, Mat("Leather"));
        }

        // Just over the clothes, a jacket included. The angle is around the body, from the front.
        private static Vector3 OnChest(float angle, float height)
        {
            var radius = height < 1.29f ? Mathf.Lerp(0.163f, 0.192f, Mathf.InverseLerp(1.02f, 1.29f, height)) : Mathf.Lerp(0.192f, 0.14f, Mathf.InverseLerp(1.29f, 1.385f, height));
            var direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            return new Vector3(direction.x * (radius + 0.014f), height, direction.z * (radius * BodySquash + 0.02f));
        }

        private static GameObject Scarf(Transform visual, string material)
        {
            var scarf = Group("Scarf", visual);
            Turned("Loop", scarf, new Vector3(0f, 1.385f, 0.004f), ArtMeshes.Lathe("Scarf", 16, false, (0.07f, 0f), (0.103f, 0.012f), (0.108f, 0.036f), (0.09f, 0.066f), (0.06f, 0.075f)), material);
            Seen("End", scarf, new Vector3(0.05f, 1.27f, 0.142f), new Vector3(0.06f, 0.25f, 0.022f), Mat(material)).transform.localRotation = Quaternion.Euler(4f, 0f, -4f);
            return scarf.gameObject;
        }

        private static GameObject Glasses(Transform head)
        {
            var glasses = Group("Glasses", head);
            foreach (var x in new[] { -1f, 1f })
            {
                Turned("Rim", glasses, new Vector3(x * 0.044f, 0.158f, 0.117f), ArtMeshes.Lathe("Rim", 16, false,
                    (0.024f, 0f), (0.03f, 0f), (0.03f, 0.006f), (0.024f, 0.006f), (0.024f, 0f)), "Shoes").transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Beam("Temple", glasses, new Vector3(x * 0.074f, 0.162f, 0.116f), new Vector3(x * 0.127f, 0.16f, -0.005f), 0.006f, Mat("Shoes"));
            }

            Beam("Bridge", glasses, new Vector3(-0.016f, 0.162f, 0.122f), new Vector3(0.016f, 0.162f, 0.122f), 0.006f, Mat("Shoes"));
            return glasses.gameObject;
        }

        private static Renderer Turned(string name, Transform parent, Vector3 position, Mesh mesh, string material) =>
            Solid(name, parent, position, mesh, Mat(material)).GetComponent<Renderer>();

        private static Renderer Round(string name, Transform parent, Vector3 position, Vector3 size, string material) => Ball(name, parent, position, size, Mat(material));
    }
}
