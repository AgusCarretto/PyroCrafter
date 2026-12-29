using System.Collections.Generic;
using System.Linq;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.NPC;
using PyroCrafter.Workshop;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// The staff that works at home: the maker with their tray, and the one who carries things. Neither is solid for the player
    /// nor for what lies around, so nobody ever gets stuck in a doorway because of them.
    /// </summary>
    public static partial class Phase1SceneBuilder
    {
        // In the corner between the first desk and the way to the annex, where nobody walks.
        private static MakerAgent BuildMaker(Transform maker, Transform root, GameTextSO texts, GameSession session)
        {
            var config = LoadOrCreate<MakerConfigSO>($"{Root}/Data/Config/MakerConfig.asset");
            var tray = BuildOutputTray(Group("Tray", maker), texts, config);

            var agent = Group("Agent", maker);
            agent.localPosition = new Vector3(-2.62f, 0.05f, 2.02f);
            agent.localRotation = Quaternion.Euler(0f, 100f, 0f);
            var body = Group("Body", agent);
            var figure = Group("Figure", body);
            var person = BuildFigure(body, figure, "ShirtPlum", "Khaki", "HairBlack", "SkinTan");
            MakeStaff(body);
            // A leather apron and goggles up on the forehead.
            var leather = Mat("DarkWood");
            Seen("Apron", figure, new Vector3(0f, 1.0f, 0.115f), new Vector3(0.34f, 0.6f, 0.05f), leather);
            Seen("Pocket", figure, new Vector3(0f, 0.88f, 0.145f), new Vector3(0.22f, 0.13f, 0.012f), Mat("Cardboard"));
            foreach (var x in new[] { -0.12f, 0.12f }) Beam("Strap", figure, new Vector3(x, 1.28f, 0.12f), new Vector3(x * 0.8f, 1.4f, 0.02f), 0.03f, leather);
            Cylinder("Goggle Band", figure, new Vector3(0f, 1.645f, -0.012f), new Vector3(0.292f, 0.03f, 0.292f), Quaternion.identity, Mat("DarkMetal"));
            foreach (var x in new[] { -0.06f, 0.06f })
                Cylinder("Goggle", figure, new Vector3(x, 1.65f, 0.142f), new Vector3(0.085f, 0.035f, 0.085f), Quaternion.Euler(90f, 0f, 0f), Mat("Brass"));

            var (bar, fill) = StaffBar(agent, new Vector3(0f, 1.95f, 0f));

            var so = new SerializedObject(agent.gameObject.AddComponent<MakerAgent>());
            Assign(so, "session", session);
            Assign(so, "station", root.Find("Workshop").GetComponentInChildren<AssemblyStation>());
            Assign(so, "tray", tray);
            Assign(so, "config", config);
            Assign(so, "catalog", LoadOrCreate<ComponentCatalogSO>($"{Root}/Data/Config/ComponentCatalog.asset"));
            Assign(so, "texts", texts);
            AssignAll(so, "workplace", new[] { body.gameObject, tray.transform.parent.gameObject });
            Assign(so, "figure", figure);
            AssignAll(so, "arms", person.Arms);
            Assign(so, "progressBar", bar);
            Assign(so, "progressFill", fill);
            so.ApplyModifiedPropertiesWithoutUndo();
            return agent.GetComponent<MakerAgent>();
        }

        // At the end of the desk next to the maker. The spots are not children of what answers for the tray, so that
        // a firework on it can be picked up even with another one in the hand.
        private static OutputTray BuildOutputTray(Transform tray, GameTextSO texts, MakerConfigSO config)
        {
            const float width = 0.146f, depth = 0.3f;
            tray.localPosition = new Vector3(-2.206f, DeskTop, 1.99f);
            var plate = Box("Base", tray, new Vector3(0f, 0.005f, 0f), new Vector3(width, 0.01f, depth), Mat("Wood"));
            plate.layer = GameLayers.Interactable;
            foreach (var side in new[] { -1f, 1f })
            {
                Seen("Rim", tray, new Vector3(side * (width / 2f - 0.003f), 0.013f, 0f), new Vector3(0.006f, 0.026f, depth), Mat("DarkWood"));
                Seen("Rim", tray, new Vector3(0f, 0.013f, side * (depth / 2f - 0.003f)), new Vector3(width, 0.026f, 0.006f), Mat("DarkWood"));
            }

            WorldText("Label", tray, tray.position + new Vector3(0f, 0.012f, -0.115f), 0f, new Vector2(0.13f, 0.045f), texts.TrayLabel, 0.26f, Cream);

            var spots = new List<Transform>();
            for (var row = 0; row < MakerConfigSO.MaxTrayCapacity / 2; row++)
                foreach (var x in new[] { -0.034f, 0.034f })
                {
                    var spot = Group($"Spot {spots.Count + 1}", tray);
                    spot.localPosition = new Vector3(x, 0.01f, 0.105f - row * 0.075f);
                    spots.Add(spot);
                }

            var output = plate.AddComponent<OutputTray>();
            var so = new SerializedObject(output);
            Assign(so, "texts", texts);
            Assign(so, "config", config);
            AssignAll(so, "spots", spots);
            so.ApplyModifiedPropertiesWithoutUndo();
            return output;
        }

        private static LogisticsAgent BuildLogistics(Transform logistics, Transform root, GameTextSO texts, GameSession session,
            DeliveryPoint delivery, OutputTray tray)
        {
            // Hanging from one another: the way between any two of them is the only one there is. None on the sidewalk, which is the customers'.
            Physics.SyncTransforms();
            var hall = Waypoint("Hall", logistics, 1.2f, 1.35f);
            var rest = Waypoint("Rest Spot", hall, 0.55f, 2.08f, 180f);
            var desk = Waypoint("By Desk 1", hall, -0.9f, 1.2f);
            var byTheTray = Waypoint("By the Tray", desk, -2.1f, 1.25f);
            var annexDoor = Waypoint("Annex Door", desk, -2.5f, 0.75f);
            var annex = Waypoint("Annex", annexDoor, -3.6f, 0.75f);
            var secondBench = Waypoint("By Bench 2", annex, -4.65f, 1.2f);
            var thirdBench = Waypoint("By Bench 3", annex, -4.65f, -0.2f);
            var door = Waypoint("Front Door", hall, 1.5f, 2.05f);
            var porch = Waypoint("Porch", door, 1.5f, 3.1f);
            var boxes = Waypoint("By the Boxes", porch, 1.9f, 3.5f);
            var garden = Waypoint("Garden", porch, 1.4f, 7.15f);
            var rightShelf = Waypoint("Shelf 2 Corner", garden, 0.2f, 7.15f);
            var byRightShelf = Waypoint("By Shelf 2", rightShelf, 0.2f, 7.85f);
            var leftShelf = Waypoint("Shelf 1 Corner", rightShelf, -3f, 7.15f);
            var byLeftShelf = Waypoint("By Shelf 1", leftShelf, -3f, 7.85f);

            var agent = Group("Agent", logistics);
            agent.SetPositionAndRotation(rest.position, rest.rotation);
            var body = Group("Body", agent);
            var figure = Group("Figure", body);
            var person = BuildFigure(body, figure, "ShirtMustard", "Denim", "HairBlond", "Skin");
            MakeStaff(body);
            // A courier: cap, and a vest with two light stripes.
            var vest = Mat("ShirtRed");
            Seen("Vest", figure, new Vector3(0f, 1.12f, 0f), new Vector3(0.36f, 0.5f, 0.285f), vest);
            foreach (var y in new[] { 0.98f, 1.16f }) Seen("Stripe", figure, new Vector3(0f, y, 0f), new Vector3(0.364f, 0.035f, 0.289f), Mat("Trim"));
            Ball("Cap", figure, new Vector3(0f, 1.665f, -0.005f), new Vector3(0.3f, 0.17f, 0.31f), vest);
            Seen("Visor", figure, new Vector3(0f, 1.65f, 0.17f), new Vector3(0.21f, 0.018f, 0.14f), vest);
            var hands = Group("Hands", body);
            hands.localPosition = new Vector3(0f, 1.1f, 0.46f);

            var walk = body.gameObject.AddComponent<FigureWalk>();
            var walkSo = new SerializedObject(walk);
            Assign(walkSo, "figure", figure);
            AssignAll(walkSo, "legs", person.Legs);
            AssignAll(walkSo, "arms", person.Arms);
            walkSo.ApplyModifiedPropertiesWithoutUndo();

            var so = new SerializedObject(agent.gameObject.AddComponent<LogisticsAgent>());
            Assign(so, "session", session);
            Assign(so, "config", LoadOrCreate<LogisticsConfigSO>($"{Root}/Data/Config/LogisticsConfig.asset"));
            Assign(so, "texts", texts);
            Assign(so, "body", body.gameObject);
            Assign(so, "walk", walk);
            Assign(so, "hands", hands);
            Assign(so, "delivery", delivery);
            Assign(so, "tray", tray);
            Assign(so, "shelves", root.GetComponentInChildren<StandShelves>());
            Assign(so, "restSpot", rest);
            Assign(so, "byTheBoxes", boxes);
            Assign(so, "byTheTray", byTheTray);
            AssignAll(so, "byTheShelves", new[] { byLeftShelf, byRightShelf });
            var benches = new[] { ("Workshop", desk), ("Annex/Open/Bench 2", secondBench), ("Annex/Open/Bench 3", thirdBench) };
            so.FindProperty("benches").arraySize = benches.Length;
            for (var i = 0; i < benches.Length; i++)
            {
                Assign(so, $"benches.Array.data[{i}].waypoint", benches[i].Item2);
                AssignAll(so, $"benches.Array.data[{i}].supplies", root.Find(benches[i].Item1).GetComponentsInChildren<CraftPart>(true).ToArray());
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return agent.GetComponent<LogisticsAgent>();
        }

        // On whatever ground is there: floor, path or grass.
        private static Transform Waypoint(string name, Transform previous, float x, float z, float yaw = 0f)
        {
            var waypoint = Group(name, previous);
            if (!Physics.Raycast(new Vector3(x, 0.6f, z), Vector3.down, out var ground, 1f, 1 << GameLayers.Default))
                throw new System.InvalidOperationException($"There is no ground under the waypoint {name}.");
            waypoint.SetPositionAndRotation(ground.point, Quaternion.Euler(0f, yaw, 0f));
            return waypoint;
        }

        // To be talked to, but not to be bumped into.
        private static void MakeStaff(Transform body)
        {
            body.gameObject.layer = GameLayers.Interactable;
            body.GetComponent<CapsuleCollider>().excludeLayers = ~0;
        }

        private static (GameObject Bar, Transform Fill) StaffBar(Transform agent, Vector3 position)
        {
            var bar = Group("Progress Bar", agent);
            bar.localPosition = position;
            // Read from the room, whichever way they are facing.
            bar.rotation = Quaternion.identity;
            var back = Seen("Back", bar, Vector3.zero, new Vector3(0.36f, 0.045f, 0.01f), Mat("Powder"));
            var fill = Group("Fill", bar);
            fill.localPosition = new Vector3(-0.17f, 0f, 0f);
            // Thicker than the back, so it is seen from both sides.
            var level = Seen("Level", fill, new Vector3(0.17f, 0f, 0f), new Vector3(0.34f, 0.03f, 0.016f), Mat("Flame"));
            foreach (var piece in new[] { back, level }) piece.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return (bar.gameObject, fill);
        }
    }
}
