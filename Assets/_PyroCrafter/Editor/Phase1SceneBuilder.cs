using System.Collections.Generic;
using System.IO;
using System.Linq;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.UI;
using PyroCrafter.Workshop;
using PyroCrafter.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// Builds the Phase 1 blockout. Safe to run again: it only replaces the generated root,
    /// so anything added by hand outside of it is kept.
    /// </summary>
    public static class Phase1SceneBuilder
    {
        private const string Root = "Assets/_PyroCrafter";
        private const string ScenePath = Root + "/Scenes/Neighborhood.unity";
        private const string TextPath = Root + "/Data/Config/GameText.asset";
        private const string MaterialFolder = Root + "/Art/Materials";
        private const string InputPath = "Assets/InputSystem_Actions.inputactions";
        private const string GeneratedRootName = "[Generated] Phase 1";

        private const float WallHeight = 2.8f;
        private const float WallThickness = 0.15f;
        private const float DeskTop = 0.78f;

        private readonly struct Opening
        {
            public readonly float From, To, Bottom, Top;

            public Opening(float from, float to, float bottom, float top) =>
                (From, To, Bottom, Top) = (from, to, bottom, top);
        }

        [MenuItem("PyroCrafter/Rebuild Phase 1 Scene")]
        public static void Rebuild()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            foreach (var folder in new[] { "Scenes", "Data/Config", "Data/Chemicals", "Data/Fuses",
                         "Data/Shells", "Art/Materials", "Prefabs" })
                Directory.CreateDirectory($"{Root}/{folder}");
            AssetDatabase.Refresh();

            var scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

            foreach (var old in scene.GetRootGameObjects().Where(go => go.name == GeneratedRootName))
                Object.DestroyImmediate(old);

            var root = new GameObject(GeneratedRootName).transform;
            var texts = LoadOrCreate<GameTextSO>(TextPath);
            // Writes the defaults of any text added since the asset was created.
            EditorUtility.SetDirty(texts);

            BuildLighting(root);
            BuildTerrain(Group("Neighborhood", root));
            BuildRoom(Group("Bedroom", root), texts);
            BuildWorkshop(Group("Workshop", root), texts);
            BuildPlayer(root, texts);
            BuildHud(root);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        private static void BuildLighting(Transform root)
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(root);
            sun.transform.rotation = Quaternion.Euler(48f, 152f, 0f);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.84f);
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;

            // A gradient lights the interior evenly without baking.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.34f, 0.32f, 0.30f);
        }

        // +Z is the street, -Z the backyard. Ground level is y = 0.
        private static void BuildTerrain(Transform parent)
        {
            Box("Grass", parent, new Vector3(0f, -0.1f, 0f), new Vector3(30f, 0.2f, 44f), Mat("Grass", "#7CB95C"));
            Box("Front Path", parent, new Vector3(1.55f, 0.01f, 5.3f), new Vector3(1.3f, 0.04f, 5.5f), Mat("Path", "#D9C7A3"));
            Box("Sidewalk", parent, new Vector3(0f, 0.03f, 9.5f), new Vector3(30f, 0.1f, 3f), Mat("Sidewalk", "#C9CCD1"));
            Box("Street", parent, new Vector3(0f, 0.005f, 14f), new Vector3(30f, 0.03f, 6f), Mat("Street", "#4B4F5C"));
            Box("Test Pad", parent, new Vector3(0f, 0.01f, -11f), new Vector3(5f, 0.04f, 5f), Mat("Dirt", "#B98B5E"));

            var fence = Mat("Fence", "#E8E2D4");
            Box("Fence Left", parent, new Vector3(-10f, 0.8f, -10f), new Vector3(0.12f, 1.6f, 20f), fence);
            Box("Fence Right", parent, new Vector3(10f, 0.8f, -10f), new Vector3(0.12f, 1.6f, 20f), fence);
            Box("Fence Back", parent, new Vector3(0f, 0.8f, -20f), new Vector3(20f, 1.6f, 0.12f), fence);

            Limit("Limit Left", parent, new Vector3(-15f, 3f, 0f), new Vector3(0.5f, 6f, 44f));
            Limit("Limit Right", parent, new Vector3(15f, 3f, 0f), new Vector3(0.5f, 6f, 44f));
            Limit("Limit Back", parent, new Vector3(0f, 3f, -20.3f), new Vector3(30f, 6f, 0.5f));
            Limit("Limit Street", parent, new Vector3(0f, 3f, 17f), new Vector3(30f, 6f, 0.5f));
        }

        private static void BuildRoom(Transform parent, GameTextSO texts)
        {
            var walls = Mat("Wall", "#F2D8B8");
            var wood = Mat("Wood", "#A9714B");

            Box("Floor", parent, new Vector3(0f, 0f, 0f), new Vector3(6f, 0.1f, 5f), Mat("Floor", "#C58F63"));
            Box("Roof", parent, new Vector3(0f, WallHeight + 0.1f, 0f), new Vector3(6.6f, 0.2f, 5.6f), Mat("Roof", "#D1604D"));
            Box("Wall Left", parent, new Vector3(-3f, WallHeight / 2f, 0f), new Vector3(WallThickness, WallHeight, 5f), walls);
            Box("Wall Right", parent, new Vector3(3f, WallHeight / 2f, 0f), new Vector3(WallThickness, WallHeight, 5f), walls);
            // The window sits over the desk so the future stand is visible while crafting.
            WallAlongX("Wall Front", parent, 2.5f, walls,
                new Opening(-2.2f, -0.6f, 1.05f, 2.1f), new Opening(1f, 2.1f, 0f, 2.15f));
            WallAlongX("Wall Back", parent, -2.5f, walls, new Opening(-2.1f, -1f, 0f, 2.15f));

            Box("Desk Top", parent, new Vector3(-1.4f, DeskTop - 0.03f, 2.02f), new Vector3(1.8f, 0.06f, 0.75f), wood);
            foreach (var x in new[] { -2.22f, -0.58f })
                Box("Desk Side", parent, new Vector3(x, (DeskTop - 0.01f) / 2f, 2.02f), new Vector3(0.06f, DeskTop - 0.07f, 0.7f), wood);

            Box("Bed Frame", parent, new Vector3(2.15f, 0.2f, -1.35f), new Vector3(1.3f, 0.3f, 2.1f), wood);
            Box("Mattress", parent, new Vector3(2.15f, 0.44f, -1.35f), new Vector3(1.2f, 0.2f, 2f), Mat("Fabric", "#5B8DD6"));
            Box("Pillow", parent, new Vector3(2.15f, 0.6f, -2.05f), new Vector3(0.8f, 0.14f, 0.4f), Mat("Paper", "#FBF7EC"));

            BuildResignation(parent, texts);
        }

        private static void BuildResignation(Transform parent, GameTextSO texts)
        {
            var cardboard = Mat("Cardboard", "#C99A62");
            var box = Group("Office Box", parent);
            box.localPosition = new Vector3(-0.15f, 0.05f, 2.1f);
            Box("Bottom", box, new Vector3(0f, 0.01f, 0f), new Vector3(0.5f, 0.02f, 0.35f), cardboard);
            Box("Front", box, new Vector3(0f, 0.15f, -0.17f), new Vector3(0.5f, 0.3f, 0.02f), cardboard);
            Box("Back", box, new Vector3(0f, 0.15f, 0.17f), new Vector3(0.5f, 0.3f, 0.02f), cardboard);
            Box("Left", box, new Vector3(-0.24f, 0.15f, 0f), new Vector3(0.02f, 0.3f, 0.35f), cardboard);
            Box("Right", box, new Vector3(0.24f, 0.15f, 0f), new Vector3(0.02f, 0.3f, 0.35f), cardboard);
            Box("Folder", box, new Vector3(-0.08f, 0.2f, 0.02f), new Vector3(0.04f, 0.32f, 0.26f), Mat("Fabric", "#5B8DD6"));
            Box("Notebook", box, new Vector3(0.05f, 0.17f, 0f), new Vector3(0.05f, 0.28f, 0.22f), Mat("Roof", "#D1604D"));

            var letter = Box("Resignation Letter", parent, new Vector3(-2f, DeskTop + 0.002f, 1.98f),
                new Vector3(0.21f, 0.004f, 0.29f), Mat("Paper", "#FBF7EC"));
            letter.transform.localRotation = Quaternion.Euler(0f, -8f, 0f);

            WorldText("Letter Text", parent, new Vector3(-2f, DeskTop + 0.006f, 1.98f), -8f, new Vector2(0.19f, 0.26f),
                texts.ResignationLetter, 0.18f, new Color(0.17f, 0.19f, 0.28f));
        }

        private static void BuildWorkshop(Transform parent, GameTextSO texts)
        {
            var powder = LoadOrCreate<ChemicalSO>($"{Root}/Data/Chemicals/BlackPowder.asset", so =>
            {
                so.FindProperty("displayName").stringValue = "frasco de pólvora";
                so.FindProperty("sparkColor").colorValue = new Color(4f, 2.2f, 0.6f);
                so.FindProperty("value").intValue = 2;
                so.FindProperty("discoveryPoints").intValue = 5;
            });
            var fuse = LoadOrCreate<FuseSO>($"{Root}/Data/Fuses/GreenFuse.asset", so =>
            {
                so.FindProperty("displayName").stringValue = "mecha";
                so.FindProperty("burnSeconds").floatValue = 2f;
            });
            var shell = LoadOrCreate<ShellSO>($"{Root}/Data/Shells/PennyCracker.asset", so =>
            {
                so.FindProperty("displayName").stringValue = "tubito";
                so.FindProperty("productName").stringValue = "fosforito";
                so.FindProperty("value").intValue = 3;
                Assign(so, "fireworkPrefab", LoadOrCreatePennyCracker(texts));
            });

            // Each supply sits right behind the slot it belongs to.
            const float supplyZ = 2.24f;
            Part("Powder Jar", parent, powder, new Vector3(-1.55f, DeskTop, supplyZ), new Vector3(0.08f, 0.1f, 0.08f),
                Quaternion.identity, Mat("Powder", "#3A3D4A"));
            Part("Tube", parent, shell, new Vector3(-1.4f, DeskTop, supplyZ), new Vector3(0.035f, 0.09f, 0.035f),
                Quaternion.identity, Mat("Tube", "#E4483F"));
            Part("Fuse", parent, fuse, new Vector3(-1.25f, DeskTop, supplyZ), new Vector3(0.12f, 0.014f, 0.014f),
                Quaternion.Euler(0f, 0f, 90f), Mat("Fuse", "#5FBF6A"));

            BuildStation(parent, texts);
        }

        private static void BuildStation(Transform parent, GameTextSO texts)
        {
            const float matTop = 0.012f;

            var station = Group("Assembly Station", parent);
            station.localPosition = new Vector3(-1.4f, DeskTop, 1.84f);

            var mat = Box("Mat", station, new Vector3(0f, matTop / 2f, 0f), new Vector3(0.5f, matTop, 0.26f), Mat("Mat", "#2F6F73"));
            mat.layer = GameLayers.Interactable;

            var so = new SerializedObject(station.gameObject.AddComponent<AssemblyStation>());
            Assign(so, "texts", texts);
            Assign(so, "chemicalSlot.anchor", Slot("Chemical Slot", -0.15f, texts.ChemicalSlotLabel));
            Assign(so, "shellSlot.anchor", Slot("Shell Slot", 0f, texts.ShellSlotLabel));
            Assign(so, "fuseSlot.anchor", Slot("Fuse Slot", 0.15f, texts.FuseSlotLabel));

            var output = Group("Output", station);
            output.localPosition = new Vector3(0.32f, 0f, 0f);
            Assign(so, "output", output);
            so.ApplyModifiedPropertiesWithoutUndo();

            Transform Slot(string name, float x, string label)
            {
                var slot = Group(name, station);
                slot.localPosition = new Vector3(x, matTop, 0.025f);
                var mark = Box("Mark", slot, Vector3.zero, new Vector3(0.13f, 0.002f, 0.13f), Mat("Mat Slot", "#4FA3A5"));
                // Decoration only: its collider would hide the mat from the player's aim.
                Object.DestroyImmediate(mark.GetComponent<Collider>());
                WorldText("Label", slot, slot.position + new Vector3(0f, 0.002f, -0.095f), 0f, new Vector2(0.15f, 0.04f),
                    label, 0.22f, Color.white);
                return slot;
            }
        }

        private static GameObject LoadOrCreatePennyCracker(GameTextSO texts)
        {
            const string path = Root + "/Prefabs/PennyCracker.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            var size = new Vector3(0.035f, 0.09f, 0.035f);
            var item = CarryableBody("PennyCracker", null, size);
            Cylinder("Tube", item.transform, Vector3.zero, size, Quaternion.identity, Mat("Tube", "#E4483F"));
            Cylinder("Band", item.transform, Vector3.zero, new Vector3(0.037f, 0.03f, 0.037f), Quaternion.identity, Mat("Paper", "#FBF7EC"));
            Cylinder("Fuse", item.transform, new Vector3(0.004f, 0.06f, 0f), new Vector3(0.006f, 0.035f, 0.006f),
                Quaternion.Euler(0f, 0f, -14f), Mat("Fuse", "#5FBF6A"));
            var tip = Group("Fuse Tip", item.transform);
            tip.localPosition = new Vector3(0.008f, 0.077f, 0f);

            var so = new SerializedObject(item.AddComponent<FireworkItem>());
            Assign(so, "texts", texts);
            Assign(so, "fuseTip", tip);
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(item, path);
            Object.DestroyImmediate(item);
            return prefab;
        }

        private static void BuildPlayer(Transform root, GameTextSO texts)
        {
            var player = new GameObject("Player") { layer = GameLayers.Player, tag = "Player" };
            player.transform.SetParent(root);
            player.transform.position = new Vector3(-1.4f, 0.06f, 0.2f);

            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.75f;
            controller.radius = 0.28f;
            controller.center = new Vector3(0f, 0.875f, 0f);
            controller.stepOffset = 0.3f;

            var cameraObject = new GameObject("Player Camera") { tag = "MainCamera" };
            cameraObject.transform.SetParent(player.transform);
            cameraObject.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 70f;
            // Close enough that the item in hand is never clipped.
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 500f;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;

            var hand = new GameObject("Hold Anchor").transform;
            hand.SetParent(cameraObject.transform);
            hand.localPosition = new Vector3(0.2f, -0.17f, 0.45f);

            var walker = new SerializedObject(player.AddComponent<FirstPersonController>());
            Assign(walker, "moveAction", Action("Move"));
            Assign(walker, "lookAction", Action("Look"));
            Assign(walker, "jumpAction", Action("Jump"));
            Assign(walker, "sprintAction", Action("Sprint"));
            Assign(walker, "cameraPivot", cameraObject.transform);
            walker.ApplyModifiedPropertiesWithoutUndo();

            var interactor = new SerializedObject(player.AddComponent<PlayerInteractor>());
            Assign(interactor, "interactAction", Action("Interact"));
            Assign(interactor, "viewOrigin", cameraObject.transform);
            Assign(interactor, "holdAnchor", hand);
            Assign(interactor, "texts", texts);
            interactor.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildHud(Transform root)
        {
            var hud = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler)) { layer = LayerMask.NameToLayer("UI") };
            hud.transform.SetParent(root);
            hud.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = hud.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var crosshair = new GameObject("Crosshair").AddComponent<Image>();
            crosshair.transform.SetParent(hud.transform, false);
            crosshair.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            crosshair.color = new Color(1f, 1f, 1f, 0.85f);
            crosshair.raycastTarget = false;
            crosshair.rectTransform.sizeDelta = new Vector2(10f, 10f);

            var prompt = new GameObject("Interaction Prompt").AddComponent<TextMeshProUGUI>();
            prompt.transform.SetParent(hud.transform, false);
            prompt.rectTransform.anchoredPosition = new Vector2(0f, -300f);
            prompt.rectTransform.sizeDelta = new Vector2(900f, 60f);
            prompt.fontSize = 34f;
            prompt.alignment = TextAlignmentOptions.Center;
            prompt.raycastTarget = false;

            var view = new SerializedObject(hud.AddComponent<HudView>());
            Assign(view, "promptLabel", prompt);
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Part(string name, Transform parent, CraftComponentSO component, Vector3 basePosition,
            Vector3 size, Quaternion visualRotation, Material material)
        {
            var part = CarryableBody(name, parent, size);
            part.transform.position = basePosition + Vector3.up * (size.y / 2f);
            Cylinder("Visual", part.transform, Vector3.zero, Abs(Quaternion.Inverse(visualRotation) * size), visualRotation, material);

            var so = new SerializedObject(part.AddComponent<CraftPart>());
            Assign(so, "component", component);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Unscaled root with scaled visual children, so the item keeps its size when parented to the hand.
        private static GameObject CarryableBody(string name, Transform parent, Vector3 size)
        {
            var item = new GameObject(name) { layer = GameLayers.Interactable };
            item.transform.SetParent(parent);
            item.AddComponent<BoxCollider>().size = size;

            var body = item.AddComponent<Rigidbody>();
            body.mass = 0.1f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            // These items are small enough to tunnel through the desk with discrete detection.
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            return item;
        }

        private static void Cylinder(string name, Transform parent, Vector3 position, Vector3 size, Quaternion rotation, Material material)
        {
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visual.name = name;
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(parent, false);
            visual.transform.SetLocalPositionAndRotation(position, rotation);
            // Unity's cylinder is 2 units tall, so its Y scale is half the height.
            visual.transform.localScale = new Vector3(size.x, size.y / 2f, size.z);
            visual.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // Lies flat on a horizontal surface, readable from the player's side of the desk.
        private static void WorldText(string name, Transform parent, Vector3 position, float yaw, Vector2 size,
            string text, float fontSize, Color color)
        {
            var label = new GameObject(name).AddComponent<TextMeshPro>();
            label.transform.SetParent(parent);
            label.transform.SetPositionAndRotation(position, Quaternion.Euler(90f, yaw, 0f));
            label.rectTransform.sizeDelta = size;
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
        }

        private static void WallAlongX(string name, Transform parent, float z, Material material, params Opening[] openings)
        {
            var wall = Group(name, parent);
            var x = -3f;
            foreach (var opening in openings.OrderBy(o => o.From))
            {
                Piece(x, opening.From, 0f, WallHeight);
                Piece(opening.From, opening.To, 0f, opening.Bottom);
                Piece(opening.From, opening.To, opening.Top, WallHeight);
                x = opening.To;
            }

            Piece(x, 3f, 0f, WallHeight);

            void Piece(float fromX, float toX, float fromY, float toY)
            {
                if (toX - fromX < 0.01f || toY - fromY < 0.01f) return;
                Box("Piece", wall, new Vector3((fromX + toX) / 2f, (fromY + toY) / 2f, z),
                    new Vector3(toX - fromX, toY - fromY, WallThickness), material);
            }
        }

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            return box;
        }

        private static void Limit(string name, Transform parent, Vector3 position, Vector3 size)
        {
            var limit = new GameObject(name);
            limit.transform.SetParent(parent, false);
            limit.transform.localPosition = position;
            limit.AddComponent<BoxCollider>().size = size;
        }

        private static Transform Group(string name, Transform parent)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static Material Mat(string name, string hex)
        {
            var path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            // Existing materials are left alone so colours tuned by hand survive a rebuild.
            if (material != null) return material;

            ColorUtility.TryParseHtmlString(hex, out var color);
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
            material.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // Existing assets are left alone so values tuned by hand survive a rebuild.
        private static T LoadOrCreate<T>(string path, System.Action<SerializedObject> setDefaults = null) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            if (setDefaults != null)
            {
                var so = new SerializedObject(asset);
                setDefaults(so);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static InputActionReference Action(string name)
        {
            IEnumerable<InputActionReference> references =
                AssetDatabase.LoadAllAssetsAtPath(InputPath).OfType<InputActionReference>();
            // The importer also emits hidden duplicates for backwards compatibility.
            return references.First(r => (r.hideFlags & HideFlags.HideInHierarchy) == 0
                                         && r.action.actionMap.name == "Player" && r.action.name == name);
        }

        private static void Assign(SerializedObject target, string field, Object value) =>
            target.FindProperty(field).objectReferenceValue = value;
    }
}
