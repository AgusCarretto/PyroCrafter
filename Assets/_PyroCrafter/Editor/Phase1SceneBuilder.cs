using System.Collections.Generic;
using System.IO;
using System.Linq;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.NPC;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Save;
using PyroCrafter.UI;
using PyroCrafter.Workshop;
using PyroCrafter.World;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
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
        private const string NavMeshPath = Root + "/Scenes/Neighborhood/NavMesh.asset";
        private const string InputPath = "Assets/InputSystem_Actions.inputactions";
        private const string GeneratedRootName = "[Generated] Phase 1";

        private const float WallHeight = 2.8f;
        private const float WallThickness = 0.15f;
        private const float DeskTop = 0.78f;
        private const float SidewalkTop = 0.08f;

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

            foreach (var folder in new[] { "Scenes/Neighborhood", "Data/Config", "Data/Chemicals", "Data/Fuses",
                         "Data/Shells", "Data/Separators", "Data/Skills", "Data/Packs", "Data/Guides", "Art/Materials", "Prefabs", "Settings" })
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

            var systems = Group("Systems", root);
            var session = BuildSession(systems, texts);
            var testZone = BuildTestZone(systems);

            var cycle = BuildDayNightCycle(Group("Day and Night", root));
            BuildTerrain(Group("Neighborhood", root));
            BuildRoom(Group("Bedroom", root), texts, cycle);
            var sounds = systems.GetComponentInChildren<AudioService>();
            var guides = BuildWorkshop(Group("Workshop", root), texts, session, testZone, sounds);
            var delivery = BuildDeliveryPoint(Group("Delivery Point", root), texts);
            var shopConfig = BuildShop(Group("Computer Desk", root), texts, session, delivery, sounds);
            BuildStand(Group("Stand", root), root, texts, session, sounds);
            BakeNavMesh(Group("Sidewalk NavMesh", root));
            BuildPlayer(root, texts, session, sounds);
            BuildSaving(systems, texts, session, cycle, delivery, root);
            BuildHud(root, texts, guides, shopConfig);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        private static GameSession BuildSession(Transform parent, GameTextSO texts)
        {
            var session = Group("Game Session", parent).gameObject.AddComponent<GameSession>();
            var so = new SerializedObject(session);
            Assign(so, "texts", texts);
            Assign(so, "progressionConfig", LoadOrCreate<ProgressionConfigSO>($"{Root}/Data/Config/ProgressionConfig.asset"));
            Assign(so, "skillTree", CreateSkillTree());
            so.ApplyModifiedPropertiesWithoutUndo();
            return session;
        }

        private static SkillTreeSO CreateSkillTree()
        {
            var single = Skill("PennyCracker1", "penny_cracker_1", "Fosforito", "Una cámara, una explosión", SkillBranch.Products, null, 0);
            Set(single, "startsUnlocked", so => so.boolValue = true);
            var twice = Skill("PennyCracker2", "penny_cracker_2", "Fosforito doble", "2 cámaras con un separador", SkillBranch.Products, single, 1,
                SkillEffect.Chambers, 2f);
            var thrice = Skill("PennyCracker3", "penny_cracker_3", "Fosforito triple", "3 cámaras con dos separadores", SkillBranch.Products, twice, 2,
                SkillEffect.Chambers, 3f);
            var bombs = Soon("Bombs", "bombs", "Bombas", "Con una luz antes de explotar", SkillBranch.Products, thrice);
            var rockets = Soon("Rockets", "rockets", "Cañitas", "Al cielo", SkillBranch.Products, bombs);
            var hands = Skill("QuickHands", "quick_hands", "Manos rápidas", "Enrollar y cerrar, más rápido", SkillBranch.Shop, null, 1,
                SkillEffect.HoldTime, 0.5f);
            var shelves = Released("Shelves", "shelves", "Estantes", "6 lugares junto al puesto", SkillBranch.Shop, hands, 1, SkillEffect.Shelves, 1f);
            var moreShelves = Skill("MoreShelves", "more_shelves", "Ampliar estantes", "6 lugares más: 12 en total", SkillBranch.Shop, shelves, 2,
                SkillEffect.Shelves, 2f);
            var carry = Released("CarryMore", "carry_more", "Carga doble", "2 fosforitos en la mano", SkillBranch.Shop, hands, 1,
                SkillEffect.CarryCapacity, 2f);
            var carryThree = Skill("CarryThree", "carry_three", "Carga triple", "3 fosforitos en la mano", SkillBranch.Shop, carry, 2,
                SkillEffect.CarryCapacity, 3f);
            var seller = Released("Seller", "seller", "Vendedor", "Cobra lo que hay en los estantes", SkillBranch.Staff, null, 2, SkillEffect.Seller, 1f);
            var maker = Soon("Maker", "maker", "Armador de fosforitos", "Fabrica recetas aprobadas", SkillBranch.Staff, seller);
            var logistics = Soon("Logistics", "logistics", "Logístico", "Trae y repone insumos", SkillBranch.Staff, maker);

            var nodes = new[] { single, twice, thrice, bombs, rockets, hands, shelves, moreShelves, carry, carryThree, seller, maker, logistics };
            // Always rewritten: a skill missing from it could not be unlocked nor loaded back.
            var tree = LoadOrCreate<SkillTreeSO>($"{Root}/Data/Config/SkillTree.asset");
            Set(tree, "nodes", list =>
            {
                list.arraySize = nodes.Length;
                for (var i = 0; i < nodes.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = nodes[i];
            });
            return tree;

            // One that used to be coming soon. Only written over then, so later changes made by hand survive.
            static SkillNodeSO Released(string file, string id, string name, string description, SkillBranch branch, SkillNodeSO parent, int cost,
                SkillEffect effect, float amount)
            {
                var node = Skill(file, id, name, description, branch, parent, cost, effect, amount);
                if (!node.IsComingSoon) return node;
                var so = new SerializedObject(node);
                so.FindProperty("isComingSoon").boolValue = false;
                so.FindProperty("displayName").stringValue = name;
                so.FindProperty("description").stringValue = description;
                so.FindProperty("cost").intValue = cost;
                so.FindProperty("effect").intValue = (int)effect;
                so.FindProperty("amount").floatValue = amount;
                so.ApplyModifiedPropertiesWithoutUndo();
                return node;
            }

            static SkillNodeSO Soon(string file, string id, string name, string description, SkillBranch branch, SkillNodeSO parent)
            {
                var node = Skill(file, id, name, description, branch, parent, 1);
                Set(node, "isComingSoon", so => so.boolValue = true);
                return node;
            }

            static SkillNodeSO Skill(string file, string id, string name, string description, SkillBranch branch, SkillNodeSO parent, int cost,
                SkillEffect effect = SkillEffect.None, float amount = 0f) =>
                LoadOrCreate<SkillNodeSO>($"{Root}/Data/Skills/{file}.asset", so =>
                {
                    so.FindProperty("id").stringValue = id;
                    so.FindProperty("displayName").stringValue = name;
                    so.FindProperty("description").stringValue = description;
                    so.FindProperty("branch").intValue = (int)branch;
                    Assign(so, "parent", parent);
                    so.FindProperty("cost").intValue = cost;
                    so.FindProperty("effect").intValue = (int)effect;
                    so.FindProperty("amount").floatValue = amount;
                });
        }

        private static TestZone BuildTestZone(Transform parent)
        {
            var pool = Group("Pool Service", parent).gameObject.AddComponent<PoolService>();
            var sounds = Group("Audio Service", parent).gameObject.AddComponent<AudioService>();
            var audioSo = new SerializedObject(sounds);
            Assign(audioSo, "pool", pool);
            Assign(audioSo, "sourcePrefab", LoadOrCreatePrefab("SoundSource", CreateSoundSource).GetComponent<AudioSource>());
            audioSo.ApplyModifiedPropertiesWithoutUndo();

            var zone = Group("Test Zone", parent);
            zone.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
            // The fenced yard, from the back wall of the house to the far fence.
            // Tall enough for anything thrown up or jumping between bursts.
            zone.localPosition = new Vector3(0f, 7.5f, -11.35f);
            var area = zone.gameObject.AddComponent<BoxCollider>();
            area.isTrigger = true;
            area.size = new Vector3(19.8f, 16f, 17.2f);

            var testZone = zone.gameObject.AddComponent<TestZone>();
            var so = new SerializedObject(testZone);
            Assign(so, "area", area);
            Assign(so, "pool", pool);
            Assign(so, "sounds", sounds);
            Assign(so, "effectPrefab", LoadOrCreatePrefab("PyroEffect", CreatePyroEffect).GetComponent<PyroEffect>());
            so.ApplyModifiedPropertiesWithoutUndo();
            return testZone;
        }

        private static GameObject CreateSoundSource()
        {
            var item = new GameObject("SoundSource");
            var source = item.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.minDistance = 2f;
            source.maxDistance = 45f;
            return item;
        }

        private static GameObject CreatePyroEffect()
        {
            const string particleShader = "Universal Render Pipeline/Particles/Unlit";

            var item = new GameObject("PyroEffect");
            var ember = Mat("Ember", "#FFC45A", particleShader, 4f);
            // White because the powder tints it at runtime.
            var spark = Mat("Spark", "#FFFFFF", particleShader);

            var fuseSparks = Particles("Fuse Sparks", ember, 90, new Vector2(0.15f, 0.35f), new Vector2(0.5f, 1.5f),
                new Vector2(0.008f, 0.016f), 0.6f);
            var main = fuseSparks.main;
            main.loop = true;
            var emission = fuseSparks.emission;
            emission.rateOverTime = 90f;
            Stretch(fuseSparks);

            var burstSparks = Particles("Burst Sparks", spark, 120, new Vector2(0.25f, 0.6f), new Vector2(1.6f, 2.8f),
                new Vector2(0.01f, 0.02f), 1f);
            Stretch(burstSparks);

            var fireball = Particles("Fireball", spark, 2, new Vector2(0.12f, 0.12f), Vector2.zero, new Vector2(0.24f, 0.24f), 0f);
            Spheres(fireball);

            // Slightly negative gravity makes the puffs rise.
            var smoke = Particles("Smoke", Mat("Smoke", "#DAD6CF"), 24, new Vector2(0.9f, 1.6f), new Vector2(0.12f, 0.4f),
                new Vector2(0.09f, 0.18f), -0.04f);
            Spheres(smoke);
            var growth = smoke.sizeOverLifetime;
            growth.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f)));

            var flash = Group("Flash", item.transform).gameObject.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.82f, 0.5f);
            flash.range = 6f;
            flash.enabled = false;

            var so = new SerializedObject(item.AddComponent<PyroEffect>());
            Assign(so, "fuseSparks", fuseSparks);
            Assign(so, "burstSparks", burstSparks);
            Assign(so, "fireball", fireball);
            Assign(so, "smoke", smoke);
            Assign(so, "flash", flash);
            so.ApplyModifiedPropertiesWithoutUndo();
            return item;

            // Nothing plays by itself: PyroEffect decides when and how much to emit.
            ParticleSystem Particles(string name, Material material, int max, Vector2 lifetime, Vector2 speed, Vector2 size, float gravity)
            {
                var system = Group(name, item.transform).gameObject.AddComponent<ParticleSystem>();
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var settings = system.main;
                settings.playOnAwake = false;
                settings.loop = false;
                settings.simulationSpace = ParticleSystemSimulationSpace.World;
                settings.maxParticles = max;
                settings.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
                settings.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
                settings.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
                settings.gravityModifier = gravity;

                var rate = system.emission;
                rate.rateOverTime = 0f;
                var shape = system.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.01f;
                var shrink = system.sizeOverLifetime;
                shrink.enabled = true;
                shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

                var renderer = system.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                return system;
            }

            static void Stretch(ParticleSystem system)
            {
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.03f;
                renderer.lengthScale = 1f;
            }

            // Solid balls instead of soft sprites, to match the low-poly look.
            static void Spheres(ParticleSystem system)
            {
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
                renderer.enableGPUInstancing = false;
            }
        }

        private static DayNightCycleManager BuildDayNightCycle(Transform parent)
        {
            var config = LoadOrCreate<DayNightConfigSO>($"{Root}/Data/Config/DayNightConfig.asset");

            var light = Group("Sun and Moon", parent).gameObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            RenderSettings.sun = light;
            // A gradient lights the interior evenly without baking.
            RenderSettings.ambientMode = AmbientMode.Trilight;

            var cycle = parent.gameObject.AddComponent<DayNightCycleManager>();
            var so = new SerializedObject(cycle);
            Assign(so, "config", config);
            Assign(so, "sunAndMoon", light);
            Assign(so, "dayVolume", GlobalVolume("Day Volume", parent, threshold: 1.1f, intensity: 0.2f, scatter: 0.5f));
            Assign(so, "nightVolume", GlobalVolume("Night Volume", parent, threshold: 0.8f, intensity: 1.5f, scatter: 0.6f));
            so.FindProperty("nightLamps").arraySize = 2;
            // Behind a corner of the test pad: it lights the pad without standing in the way.
            Assign(so, "nightLamps.Array.data[0]", NightLamp("YardLantern", CreateYardLantern, parent, new Vector3(2.9f, 0f, -13.9f)));
            Assign(so, "nightLamps.Array.data[1]", NightLamp("RoomLamp", CreateRoomLamp, parent, new Vector3(0f, 0f, 0.4f)));
            so.ApplyModifiedPropertiesWithoutUndo();

            // So the scene looks in the Editor like it does when the game starts.
            cycle.ShowHour(config.StartHour);
            return cycle;
        }

        // Only bloom: the rest comes from the default volume of the URP asset.
        private static Volume GlobalVolume(string name, Transform parent, float threshold, float intensity, float scatter)
        {
            var path = $"{Root}/Settings/{name.Replace(" ", "")}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                var bloom = profile.Add<Bloom>();
                bloom.threshold.Override(threshold);
                bloom.intensity.Override(intensity);
                bloom.scatter.Override(scatter);
                // Without this the override would be lost when the profile is saved.
                AssetDatabase.AddObjectToAsset(bloom, profile);
            }

            var volume = Group(name, parent).gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            return volume;
        }

        // Returns the part that is switched on at night.
        private static GameObject NightLamp(string prefab, System.Func<GameObject> create, Transform parent, Vector3 position)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(LoadOrCreatePrefab(prefab, create), parent);
            instance.transform.localPosition = position;
            return instance.transform.Find("Lamp").gameObject;
        }

        private static GameObject CreateYardLantern()
        {
            var lantern = new GameObject("YardLantern");
            Box("Post", lantern.transform, new Vector3(0f, 1.3f, 0f), new Vector3(0.1f, 2.6f, 0.1f), Mat("Wood", "#A9714B"));
            AddLamp(lantern.transform, height: 2.7f, intensity: 8f, range: 10f);
            return lantern;
        }

        private static GameObject CreateRoomLamp()
        {
            var lamp = new GameObject("RoomLamp");
            Decoration(Box("Cable", lamp.transform, new Vector3(0f, 2.7f, 0f), new Vector3(0.02f, 0.2f, 0.02f), Mat("Wood", "#A9714B")));
            // Fades out before it can show on the other side of the walls, which is cheaper than casting shadows.
            AddLamp(lamp.transform, height: 2.45f, intensity: 3f, range: 4.5f);
            return lamp;
        }

        private static void AddLamp(Transform parent, float height, float intensity, float range)
        {
            var glass = Vector3.up * height;
            Decoration(Box("Glass", parent, glass, new Vector3(0.18f, 0.18f, 0.18f), Mat("Paper", "#FBF7EC")));
            Decoration(Box("Cap", parent, glass + Vector3.up * 0.13f, new Vector3(0.28f, 0.06f, 0.28f), Mat("Wood", "#A9714B")));
            // One object, so switching it takes the glow and the light together. By day only the glass is left.
            var lamp = Decoration(Box("Lamp", parent, glass, new Vector3(0.2f, 0.2f, 0.2f),
                Mat("LampGlow", "#FFC27A", "Universal Render Pipeline/Unlit", 2f)));
            foreach (var piece in parent.GetComponentsInChildren<MeshRenderer>())
                if (piece.name != "Post") piece.shadowCastingMode = ShadowCastingMode.Off;

            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.72f, 0.42f);
            light.intensity = intensity;
            light.range = range;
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

        private static void BuildRoom(Transform parent, GameTextSO texts, DayNightCycleManager cycle)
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

            BuildBed(Group("Bed", parent), texts, cycle);
            BuildResignation(parent, texts);
        }

        private static void BuildBed(Transform bed, GameTextSO texts, DayNightCycleManager cycle)
        {
            Box("Frame", bed, new Vector3(2.15f, 0.2f, -1.35f), new Vector3(1.3f, 0.3f, 2.1f), Mat("Wood", "#A9714B"));
            Box("Mattress", bed, new Vector3(2.15f, 0.44f, -1.35f), new Vector3(1.2f, 0.2f, 2f), Mat("Fabric", "#5B8DD6"));
            Box("Pillow", bed, new Vector3(2.15f, 0.6f, -2.05f), new Vector3(0.8f, 0.14f, 0.4f), Mat("Paper", "#FBF7EC"));
            foreach (Transform piece in bed) piece.gameObject.layer = GameLayers.Interactable;

            var so = new SerializedObject(bed.gameObject.AddComponent<TimeSkipPoint>());
            Assign(so, "cycle", cycle);
            Assign(so, "texts", texts);
            so.ApplyModifiedPropertiesWithoutUndo();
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

        private static RecipeGuideSO[] BuildWorkshop(Transform parent, GameTextSO texts, GameSession session, TestZone testZone,
            AudioService sounds)
        {
            var powder = LoadOrCreate<ChemicalSO>($"{Root}/Data/Chemicals/BlackPowder.asset", so =>
            {
                so.FindProperty("id").stringValue = "black_powder";
                so.FindProperty("displayName").stringValue = "pólvora negra";
                so.FindProperty("sparkColor").colorValue = new Color(4f, 2.2f, 0.6f);
                so.FindProperty("value").intValue = 2;
                so.FindProperty("stockCapacity").intValue = 20;
            });
            var fuse = LoadOrCreate<FuseSO>($"{Root}/Data/Fuses/GreenFuse.asset", so =>
            {
                so.FindProperty("id").stringValue = "green_fuse";
                so.FindProperty("displayName").stringValue = "mecha corta";
                so.FindProperty("burnSeconds").floatValue = 2f;
            });
            var shell = LoadOrCreate<ShellSO>($"{Root}/Data/Shells/PennyCracker.asset", so =>
            {
                so.FindProperty("id").stringValue = "penny_cracker";
                so.FindProperty("displayName").stringValue = "cartón chico";
                so.FindProperty("productName").stringValue = "fosforito";
                so.FindProperty("value").intValue = 3;
                so.FindProperty("maxDoses").intValue = 3;
                Assign(so, "fireworkPrefab", LoadOrCreatePrefab("PennyCracker", () => CreatePennyCracker(texts)));
            });
            var separator = LoadOrCreate<SeparatorSO>($"{Root}/Data/Separators/PaperDisc.asset", so =>
            {
                so.FindProperty("id").stringValue = "separator";
                so.FindProperty("displayName").stringValue = "separador";
                so.FindProperty("value").intValue = 2;
                Assign(so, "requiredSkill", AssetDatabase.LoadAssetAtPath<SkillNodeSO>($"{Root}/Data/Skills/PennyCracker2.asset"));
            });
            if (shell.Separator == null) Set(shell, "separator", so => so.objectReferenceValue = separator);
            AddChamberLooksIfMissing(shell.FireworkPrefab);

            var guide = Guide("ClassicPennyCracker", 1);
            var doubleGuide = Guide("DoublePennyCracker", 1, 2);
            WriteStepsIfMissing(doubleGuide, "Desbloquealo en el árbol con [Tab] y comprá separadores", "Cartón, enrollar y 1 dosis, como siempre",
                "Llevá un separador al tubito: abre la cámara 2", "Cargá 2 dosis más y cerralo", "Mecha, y al patio: salta entre las dos explosiones");
            WriteStepsIfMissing(guide, "Poné el cartón en la base", "Mantené para enrollarlo",
                "Cargá la pólvora con el frasco", "Mantené para cerrar el tubito", "Colocá la mecha",
                "Apoyalo en el patio y encendelo");

            const float supplyZ = 2.24f;
            var sheetSize = new Vector3(0.11f, 0.006f, 0.09f);
            var sheet = CarryableBody("Cardboard", parent, sheetSize);
            Decoration(Box("Visual", sheet.transform, Vector3.zero, sheetSize, Mat("Tube", "#E4483F")));
            Part(sheet, shell, texts, session, sounds, new Vector3(-1.62f, DeskTop, supplyZ), sheetSize.y);

            var jarSize = new Vector3(0.08f, 0.1f, 0.08f);
            var jar = CarryableBody("Powder Jar", parent, jarSize);
            Cylinder("Visual", jar.transform, Vector3.zero, jarSize, Quaternion.identity, Mat("Powder", "#3A3D4A"));
            Part(jar, powder, texts, session, sounds, new Vector3(-1.4f, DeskTop, supplyZ), jarSize.y);

            var fuseSize = new Vector3(0.12f, 0.014f, 0.014f);
            var cord = CarryableBody("Fuse", parent, fuseSize);
            Cylinder("Visual", cord.transform, Vector3.zero, new Vector3(fuseSize.y, fuseSize.x, fuseSize.z),
                Quaternion.Euler(0f, 0f, 90f), Mat("Fuse", "#5FBF6A"));
            Part(cord, fuse, texts, session, sounds, new Vector3(-1.18f, DeskTop, supplyZ), fuseSize.y);

            var stackSize = new Vector3(0.05f, 0.03f, 0.05f);
            var stack = CarryableBody("Separator", parent, stackSize);
            Cylinder("Visual", stack.transform, Vector3.zero, stackSize, Quaternion.identity, Mat("Paper", "#FBF7EC"));
            Part(stack, separator, texts, session, sounds, new Vector3(-0.97f, DeskTop, supplyZ), stackSize.y);

            var station = BuildStation(parent, texts, session, testZone);
            BuildDiscardTray(parent, station, texts);
            BuildNotebook(parent, texts);
            return new[] { guide, doubleGuide };

            RecipeGuideSO Guide(string file, params int[] doses)
            {
                var asset = LoadOrCreate<RecipeGuideSO>($"{Root}/Data/Guides/{file}.asset", so =>
                {
                    Assign(so, "shell", shell);
                    Assign(so, "fuse", fuse);
                });
                // Also fills in guides from before there were chambers.
                var chambers = new SerializedObject(asset);
                if (chambers.FindProperty("chambers").arraySize > 0) return asset;
                chambers.FindProperty("chambers").arraySize = doses.Length;
                for (var i = 0; i < doses.Length; i++)
                {
                    var load = $"chambers.Array.data[{i}].doses";
                    chambers.FindProperty(load).arraySize = 1;
                    Assign(chambers, $"{load}.Array.data[0].chemical", powder);
                    chambers.FindProperty($"{load}.Array.data[0].count").intValue = doses[i];
                }

                chambers.ApplyModifiedPropertiesWithoutUndo();
                return asset;
            }
        }

        // One white band per chamber, so they can be told apart on the desk. Opened in place to keep the prefab's own changes.
        private static void AddChamberLooksIfMissing(GameObject prefab)
        {
            var path = AssetDatabase.GetAssetPath(prefab);
            if (prefab.transform.Find("Double Band") != null) return;

            using var scope = new PrefabUtility.EditPrefabContentsScope(path);
            var item = scope.prefabContentsRoot.transform;
            var looks = new[] { item.Find("Band").gameObject, Bands("Double Band", 0.018f, -0.018f), Bands("Triple Band", 0.027f, 0f, -0.027f) };
            var so = new SerializedObject(item.GetComponent<FireworkItem>());
            so.FindProperty("chamberLooks").arraySize = looks.Length;
            for (var i = 0; i < looks.Length; i++) Assign(so, $"chamberLooks.Array.data[{i}]", looks[i]);
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject Bands(string name, params float[] heights)
            {
                var group = Group(name, item);
                foreach (var height in heights)
                    Cylinder("Band", group, new Vector3(0f, height, 0f), new Vector3(0.037f, 0.014f, 0.037f), Quaternion.identity, Mat("Paper", "#FBF7EC"));
                group.gameObject.SetActive(false);
                return group.gameObject;
            }
        }

        private static void WriteStepsIfMissing(RecipeGuideSO guide, params string[] steps)
        {
            var so = new SerializedObject(guide);
            var list = so.FindProperty("steps");
            if (list.arraySize > 0) return;

            list.arraySize = steps.Length;
            for (var i = 0; i < steps.Length; i++) list.GetArrayElementAtIndex(i).stringValue = steps[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static AssemblyStation BuildStation(Transform parent, GameTextSO texts, GameSession session, TestZone testZone)
        {
            const float matTop = 0.012f;

            var root = Group("Assembly Station", parent);
            root.localPosition = new Vector3(-1.4f, DeskTop, 1.84f);
            Box("Mat", root, new Vector3(0f, matTop / 2f, 0f), new Vector3(0.3f, matTop, 0.26f), Mat("Mat", "#2F6F73"))
                .layer = GameLayers.Interactable;

            // Pivots sit on the mat, so punching the scale never lifts the work off it.
            var work = Group("Work", root);
            work.localPosition = new Vector3(0f, matTop, 0f);
            var red = Mat("Tube", "#E4483F");
            var dark = Mat("Powder", "#3A3D4A");
            var tubeSize = new Vector3(0.035f, 0.09f, 0.035f);
            var mouth = new Vector3(0f, tubeSize.y, 0f);

            var flat = Group("Flat Cardboard", work);
            Decoration(Box("Sheet", flat, new Vector3(0f, 0.003f, 0f), new Vector3(0.11f, 0.006f, 0.09f), red));

            var open = Tube("Open Tube");
            Cylinder("Mouth", open, mouth, new Vector3(0.029f, 0.001f, 0.029f), Quaternion.identity, dark);
            var powder = Decoration(GameObject.CreatePrimitive(PrimitiveType.Sphere)).transform;
            powder.name = "Powder";
            powder.SetParent(open, false);
            powder.localPosition = mouth;
            powder.localScale = new Vector3(0.031f, 0.01f, 0.031f);
            powder.GetComponent<MeshRenderer>().sharedMaterial = dark;

            var disc = Group("Separator", open);
            Cylinder("Disc", disc, mouth, new Vector3(0.033f, 0.004f, 0.033f), Quaternion.identity, Mat("Paper", "#FBF7EC"));
            var rings = new GameObject[2];
            for (var i = 0; i < rings.Length; i++)
            {
                rings[i] = Group($"Chamber Ring {i + 1}", open).gameObject;
                Cylinder("Ring", rings[i].transform, new Vector3(0f, tubeSize.y * (i + 1) / 3f, 0f), new Vector3(0.037f, 0.008f, 0.037f),
                    Quaternion.identity, Mat("Paper", "#FBF7EC"));
            }

            var closed = Tube("Sealed Tube");
            Cylinder("Cap", closed, mouth, new Vector3(0.037f, 0.012f, 0.037f), Quaternion.identity, Mat("Paper", "#FBF7EC"));

            var pour = Group("Pour Point", root);
            pour.localPosition = new Vector3(0.07f, 0.19f, 0f);
            var output = Group("Output", root);
            output.localPosition = new Vector3(0.24f, 0f, 0f);

            var station = root.gameObject.AddComponent<AssemblyStation>();
            var so = new SerializedObject(station);
            Assign(so, "texts", texts);
            Assign(so, "session", session);
            Assign(so, "testZone", testZone);
            Assign(so, "pourPoint", pour);
            Assign(so, "output", output);
            so.ApplyModifiedPropertiesWithoutUndo();

            var view = new SerializedObject(root.gameObject.AddComponent<AssemblyStationView>());
            Assign(view, "station", station);
            Assign(view, "flatCardboard", flat);
            Assign(view, "openTube", open);
            Assign(view, "sealedTube", closed);
            Assign(view, "powder", powder);
            Assign(view, "separator", disc);
            view.FindProperty("chamberRings").arraySize = rings.Length;
            for (var i = 0; i < rings.Length; i++) Assign(view, $"chamberRings.Array.data[{i}]", rings[i]);
            view.ApplyModifiedPropertiesWithoutUndo();
            return station;

            Transform Tube(string name)
            {
                var tube = Group(name, work);
                Cylinder("Body", tube, mouth / 2f, tubeSize, Quaternion.identity, red);
                // Lets the player aim at the tube itself, not only at the mat under it.
                tube.gameObject.layer = GameLayers.Interactable;
                var box = tube.gameObject.AddComponent<BoxCollider>();
                box.center = mouth / 2f;
                box.size = tubeSize;
                return tube;
            }
        }

        private static void BuildDiscardTray(Transform parent, AssemblyStation station, GameTextSO texts)
        {
            var tray = Group("Discard Tray", parent);
            tray.localPosition = new Vector3(-1.71f, DeskTop, 1.84f);
            var metal = Mat("Tray", "#8A93A3");
            Box("Base", tray, new Vector3(0f, 0.005f, 0f), new Vector3(0.16f, 0.01f, 0.2f), metal).layer = GameLayers.Interactable;
            foreach (var side in new[] { -1f, 1f })
            {
                Decoration(Box("Rim", tray, new Vector3(side * 0.077f, 0.014f, 0f), new Vector3(0.006f, 0.028f, 0.2f), metal));
                Decoration(Box("Rim", tray, new Vector3(0f, 0.014f, side * 0.097f), new Vector3(0.16f, 0.028f, 0.006f), metal));
            }

            WorldText("Label", tray, tray.position + Vector3.up * 0.012f, 0f, new Vector2(0.15f, 0.05f),
                texts.DiscardTrayLabel, 0.24f, Color.white);

            var so = new SerializedObject(tray.gameObject.AddComponent<DiscardTray>());
            Assign(so, "station", station);
            Assign(so, "texts", texts);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildNotebook(Transform parent, GameTextSO texts)
        {
            const float yaw = 12f;

            var notebook = Group("Recipe Notebook", parent);
            notebook.localPosition = new Vector3(-0.68f, DeskTop, 2.17f);
            notebook.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Decoration(Box("Pages", notebook, new Vector3(0.003f, 0.01f, 0f), new Vector3(0.164f, 0.014f, 0.214f), Mat("Paper", "#FBF7EC")));
            Box("Cover", notebook, new Vector3(0f, 0.01f, 0f), new Vector3(0.16f, 0.02f, 0.22f), Mat("Fabric", "#5B8DD6"))
                .layer = GameLayers.Interactable;
            WorldText("Label", notebook, notebook.position + Vector3.up * 0.022f, yaw, new Vector2(0.15f, 0.06f),
                texts.NotebookLabel, 0.28f, Color.white);

            var so = new SerializedObject(notebook.gameObject.AddComponent<RecipeNotebook>());
            Assign(so, "toggleAction", Action("ToggleRecipeBook"));
            Assign(so, "texts", texts);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Beside the front door and off the path, so a pile of boxes never blocks the way out.
        private static DeliveryPoint BuildDeliveryPoint(Transform point, GameTextSO texts)
        {
            point.localPosition = new Vector3(2.5f, 0.1f, 3f);
            var mat = Decoration(Box("Doormat", point, new Vector3(0.2f, -0.09f, 0.5f), new Vector3(0.9f, 0.02f, 1.5f), Mat("Mat", "#2F6F73")));
            mat.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var delivery = point.gameObject.AddComponent<DeliveryPoint>();
            var so = new SerializedObject(delivery);
            Assign(so, "boxPrefab", LoadOrCreatePrefab("SupplyBox", () => CreateSupplyBox(texts)).GetComponent<SupplyBox>());
            so.ApplyModifiedPropertiesWithoutUndo();
            return delivery;
        }

        private static GameObject CreateSupplyBox(GameTextSO texts)
        {
            var size = new Vector3(0.26f, 0.18f, 0.2f);
            var ink = new Color(0.17f, 0.19f, 0.28f);
            var item = CarryableBody("SupplyBox", null, size);
            var visual = Group("Visual", item.transform);
            Decoration(Box("Cardboard", visual, Vector3.zero, size, Mat("Cardboard", "#C99A62")));
            Decoration(Box("Tape", visual, Vector3.zero, new Vector3(size.x + 0.002f, size.y + 0.002f, 0.035f), Mat("Paper", "#FBF7EC")));

            // One on the side facing whoever carries it, one on top for when it is on the floor.
            Decoration(Box("Front Sticker", visual, new Vector3(0f, 0f, -size.z / 2f), new Vector3(0.22f, 0.12f, 0.004f), Mat("Paper", "#FBF7EC")));
            Decoration(Box("Top Sticker", visual, new Vector3(0f, size.y / 2f, 0f), new Vector3(0.22f, 0.006f, 0.14f), Mat("Paper", "#FBF7EC")));
            var front = WorldText("Front Label", visual, new Vector3(0f, 0f, -size.z / 2f - 0.003f), Quaternion.identity,
                new Vector2(0.21f, 0.11f), string.Empty, 0.32f, ink);
            var top = WorldText("Top Label", visual, new Vector3(0f, size.y / 2f + 0.004f, 0f), Quaternion.Euler(90f, 0f, 0f),
                new Vector2(0.21f, 0.12f), string.Empty, 0.32f, ink);

            var so = new SerializedObject(item.AddComponent<SupplyBox>());
            Assign(so, "texts", texts);
            Assign(so, "visual", visual);
            so.FindProperty("labels").arraySize = 2;
            Assign(so, "labels.Array.data[0]", front);
            Assign(so, "labels.Array.data[1]", top);
            so.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }

        // Against the left wall, clear of the way between both doors, the workbench and the bed.
        private static ShopConfigSO BuildShop(Transform desk, GameTextSO texts, GameSession session, DeliveryPoint delivery, AudioService sounds)
        {
            var shell = AssetDatabase.LoadAssetAtPath<ShellSO>($"{Root}/Data/Shells/PennyCracker.asset");
            var powder = AssetDatabase.LoadAssetAtPath<ChemicalSO>($"{Root}/Data/Chemicals/BlackPowder.asset");
            var fuse = AssetDatabase.LoadAssetAtPath<FuseSO>($"{Root}/Data/Fuses/GreenFuse.asset");
            var packs = new[]
            {
                Pack("CardboardPack", "Pack de cartones", shell, 10, 10),
                Pack("BlackPowderPack", "Frasco de pólvora negra", powder, 20, 10),
                Pack("FusePack", "Rollo de mecha", fuse, 10, 5)
            };
            var separatorPack = Pack("SeparatorPack", "Bolsa de separadores",
                AssetDatabase.LoadAssetAtPath<SeparatorSO>($"{Root}/Data/Separators/PaperDisc.asset"), 10, 5);
            var config = LoadOrCreate<ShopConfigSO>($"{Root}/Data/Config/ShopConfig.asset", so =>
            {
                so.FindProperty("packs").arraySize = packs.Length;
                so.FindProperty("emergencyPack").arraySize = packs.Length;
                for (var i = 0; i < packs.Length; i++)
                {
                    Assign(so, $"packs.Array.data[{i}]", packs[i]);
                    Assign(so, $"emergencyPack.Array.data[{i}].component", packs[i].Contents.Component);
                    so.FindProperty($"emergencyPack.Array.data[{i}].units").intValue = 2;
                }
            });
            // Not in the emergency pack: nobody gets stuck for the lack of separators.
            if (!config.Packs.Contains(separatorPack))
                Set(config, "packs", list =>
                {
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = separatorPack;
                });

            const float deskTop = 0.74f;
            var wood = Mat("Wood", "#A9714B");
            var dark = Mat("Powder", "#3A3D4A");
            desk.localPosition = new Vector3(-2.65f, 0.05f, -0.35f);
            Box("Top", desk, new Vector3(0f, deskTop - 0.02f, 0f), new Vector3(0.5f, 0.04f, 0.9f), wood);
            foreach (var z in new[] { -0.42f, 0.42f })
                Box("Side", desk, new Vector3(0f, (deskTop - 0.04f) / 2f, z), new Vector3(0.46f, deskTop - 0.04f, 0.05f), wood);

            var computer = Group("Computer", desk);
            computer.localPosition = new Vector3(0f, deskTop, 0f);
            Box("Base", computer, new Vector3(-0.1f, 0.01f, 0f), new Vector3(0.16f, 0.02f, 0.24f), dark);
            Box("Neck", computer, new Vector3(-0.13f, 0.08f, 0f), new Vector3(0.03f, 0.14f, 0.05f), dark);
            Box("Monitor", computer, new Vector3(-0.1f, 0.3f, 0f), new Vector3(0.04f, 0.34f, 0.56f), dark);
            Decoration(Box("Screen", computer, new Vector3(-0.078f, 0.3f, 0f), new Vector3(0.004f, 0.3f, 0.52f), Mat("Mat", "#2F6F73")));
            Box("Keyboard", computer, new Vector3(0.1f, 0.01f, 0f), new Vector3(0.13f, 0.02f, 0.36f), Mat("Tray", "#8A93A3"));
            Box("Mouse", computer, new Vector3(0.1f, 0.012f, 0.26f), new Vector3(0.09f, 0.024f, 0.055f), Mat("Tray", "#8A93A3"));
            foreach (Transform piece in computer) piece.gameObject.layer = GameLayers.Interactable;
            WorldText("Screen Text", computer, new Vector3(-0.074f, 0.3f, 0f), Quaternion.Euler(0f, -90f, 0f),
                new Vector2(0.5f, 0.28f), texts.ShopTitle, 0.6f, Color.white);

            var view = new SerializedObject(computer.gameObject.AddComponent<ShopComputer>());
            Assign(view, "texts", texts);
            Assign(view, "sounds", sounds);
            view.ApplyModifiedPropertiesWithoutUndo();

            var shop = new SerializedObject(desk.gameObject.AddComponent<SupplyShop>());
            Assign(shop, "texts", texts);
            Assign(shop, "session", session);
            Assign(shop, "config", config);
            Assign(shop, "delivery", delivery);
            shop.ApplyModifiedPropertiesWithoutUndo();
            return config;

            static SupplyPackSO Pack(string file, string displayName, CraftComponentSO component, int units, int price) =>
                LoadOrCreate<SupplyPackSO>($"{Root}/Data/Packs/{file}.asset", so =>
                {
                    so.FindProperty("displayName").stringValue = displayName;
                    Assign(so, "contents.component", component);
                    so.FindProperty("contents.units").intValue = units;
                    so.FindProperty("price").intValue = price;
                });
        }

        private static void BuildSaving(Transform parent, GameTextSO texts, GameSession session, DayNightCycleManager cycle,
            DeliveryPoint delivery, Transform root)
        {
            // Always rewritten: a material missing from it could not be loaded back.
            var catalog = LoadOrCreate<ComponentCatalogSO>($"{Root}/Data/Config/ComponentCatalog.asset");
            var components = AssetDatabase.FindAssets($"t:{nameof(CraftComponentSO)}", new[] { $"{Root}/Data" })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, System.StringComparer.Ordinal).ToArray();
            var list = new SerializedObject(catalog);
            list.FindProperty("components").arraySize = components.Length;
            for (var i = 0; i < components.Length; i++)
                Assign(list, $"components.Array.data[{i}]", AssetDatabase.LoadAssetAtPath<CraftComponentSO>(components[i]));
            list.ApplyModifiedPropertiesWithoutUndo();

            var sessionSo = new SerializedObject(session);
            Assign(sessionSo, "catalog", catalog);
            sessionSo.ApplyModifiedPropertiesWithoutUndo();

            var so = new SerializedObject(Group("Save Service", parent).gameObject.AddComponent<SaveService>());
            Assign(so, "quickSaveAction", Action("QuickSave"));
            Assign(so, "texts", texts);
            Assign(so, "catalog", catalog);
            Assign(so, "session", session);
            Assign(so, "cycle", cycle);
            Assign(so, "delivery", delivery);
            Assign(so, "station", root.GetComponentInChildren<AssemblyStation>());
            Assign(so, "shelves", root.GetComponentInChildren<StandShelves>());
            Assign(so, "player", root.GetComponentInChildren<PlayerInteractor>());
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // In front of the desk window, with the seller on the house side and the customer on the street side.
        private static void BuildStand(Transform stand, Transform root, GameTextSO texts, GameSession session, AudioService sounds)
        {
            var config = LoadOrCreate<StandConfigSO>($"{Root}/Data/Config/StandConfig.asset");
            var wood = Mat("Wood", "#A9714B");

            stand.localPosition = new Vector3(-1.4f, SidewalkTop, 8.5f);
            Box("Counter", stand, new Vector3(0f, 0.43f, 0f), new Vector3(1.8f, 0.86f, 0.55f), Mat("Roof", "#D1604D"))
                .layer = GameLayers.Interactable;
            Box("Counter Top", stand, new Vector3(0f, 0.885f, 0f), new Vector3(1.95f, 0.05f, 0.65f), wood)
                .layer = GameLayers.Interactable;
            foreach (var x in new[] { -0.9f, 0.9f })
                Box("Post", stand, new Vector3(x, 1.55f, 0f), new Vector3(0.06f, 1.3f, 0.06f), wood);
            // Striped like a market stall.
            for (var i = 0; i < 5; i++)
                Box("Awning", stand, new Vector3((i - 2) * 0.42f, 2.24f, 0f), new Vector3(0.42f, 0.07f, 1.1f),
                    i % 2 == 0 ? Mat("Roof", "#D1604D") : Mat("Paper", "#FBF7EC"));

            var controller = stand.gameObject.AddComponent<StandController>();
            var so = new SerializedObject(controller);
            Assign(so, "texts", texts);
            Assign(so, "session", session);
            Assign(so, "config", config);
            Assign(so, "shelves", BuildShelves(Group("Shelves", stand), texts, session));
            so.ApplyModifiedPropertiesWithoutUndo();

            var soundsSo = new SerializedObject(stand.gameObject.AddComponent<StandSounds>());
            Assign(soundsSo, "sounds", sounds);
            soundsSo.ApplyModifiedPropertiesWithoutUndo();

            BuildPedestrian(Group("Pedestrian", root), root, controller, config);
            BuildSeller(Group("Seller", stand), texts, session, controller, config);
        }

        // One at each side of the counter, open to the house and to the street. Off until unlocked, so the NavMesh never sees them.
        private static StandShelves BuildShelves(Transform parent, GameTextSO texts, GameSession session)
        {
            const int columns = 3;
            const float width = 0.9f, depth = 0.34f, board = 0.03f;
            var heights = new[] { 0.62f, 0.96f };
            var wood = Mat("Wood", "#A9714B");

            var shelves = new StandShelf[2];
            for (var s = 0; s < shelves.Length; s++)
            {
                var shelf = Group($"Shelf {s + 1}", parent);
                shelf.localPosition = new Vector3(s == 0 ? -1.6f : 1.6f, 0f, 0f);
                foreach (var x in new[] { -0.5f, 0.5f })
                foreach (var z in new[] { -0.5f, 0.5f })
                    Box("Post", shelf, new Vector3(x * width, 0.65f, z * depth), new Vector3(0.045f, 1.3f, 0.045f), wood).layer = GameLayers.Interactable;

                var spots = new List<Transform>();
                foreach (var height in heights)
                {
                    Box("Board", shelf, new Vector3(0f, height - board / 2f, 0f), new Vector3(width, board, depth), wood).layer = GameLayers.Interactable;
                    for (var column = 0; column < columns; column++)
                    {
                        var spot = Group($"Spot {spots.Count + 1}", shelf);
                        spot.localPosition = new Vector3((column - 1) * 0.28f, height, 0f);
                        spots.Add(spot);
                    }
                }

                shelves[s] = shelf.gameObject.AddComponent<StandShelf>();
                var shelfSo = new SerializedObject(shelves[s]);
                Assign(shelfSo, "texts", texts);
                Assign(shelfSo, "session", session);
                AssignAll(shelfSo, "spots", spots);
                shelfSo.ApplyModifiedPropertiesWithoutUndo();
                shelf.gameObject.SetActive(false);
            }

            var marker = Group("Reserved Marker", parent);
            var gem = Decoration(Box("Gem", marker, Vector3.zero, Vector3.one * 0.03f, Mat("Flame", "#FFB347", "Universal Render Pipeline/Unlit", 3f)));
            gem.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            gem.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            marker.gameObject.SetActive(false);

            var all = parent.gameObject.AddComponent<StandShelves>();
            var so = new SerializedObject(all);
            Assign(so, "session", session);
            AssignAll(so, "shelves", shelves);
            Assign(so, "marker", marker);
            so.ApplyModifiedPropertiesWithoutUndo();
            return all;
        }

        // On the house side and off centre, which leaves room for the player to serve too.
        private static void BuildSeller(Transform seller, GameTextSO texts, GameSession session, StandController stand, StandConfigSO config)
        {
            seller.localPosition = new Vector3(-0.5f, 0f, -0.72f);
            var body = Group("Body", seller);
            var figure = Group("Figure", body);
            var arm = BuildFigure(body, figure, Mat("Apron", "#3F8F6B"), Mat("Cardboard", "#C99A62"));

            var bar = Group("Service Bar", seller);
            bar.localPosition = new Vector3(0.5f, 1.3f, 0.72f);
            var back = Decoration(Box("Back", bar, Vector3.zero, new Vector3(0.5f, 0.05f, 0.01f), Mat("Powder", "#3A3D4A")));
            var fill = Group("Fill", bar);
            fill.localPosition = new Vector3(-0.24f, 0f, 0f);
            // Thicker than the back, so it is seen from both sides.
            var level = Decoration(Box("Level", fill, new Vector3(0.24f, 0f, 0f), new Vector3(0.48f, 0.034f, 0.016f),
                Mat("Flame", "#FFB347", "Universal Render Pipeline/Unlit", 3f)));
            foreach (var piece in new[] { back, level }) piece.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var so = new SerializedObject(seller.gameObject.AddComponent<SellerAgent>());
            Assign(so, "session", session);
            Assign(so, "stand", stand);
            Assign(so, "config", config);
            Assign(so, "texts", texts);
            Assign(so, "body", body.gameObject);
            Assign(so, "figure", figure);
            Assign(so, "arm", arm);
            Assign(so, "progressBar", bar.gameObject);
            Assign(so, "progressFill", fill);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <returns>The right arm, which turns from the shoulder.</returns>
        private static Transform BuildFigure(Transform body, Transform visual, Material shirt, Material cap)
        {
            body.gameObject.layer = GameLayers.Npc;
            var shape = body.gameObject.AddComponent<CapsuleCollider>();
            shape.center = new Vector3(0f, 0.86f, 0f);
            shape.height = 1.72f;
            shape.radius = 0.24f;

            var skin = Mat("Skin", "#E3AE86");
            foreach (var x in new[] { -0.09f, 0.09f })
                Cylinder("Leg", visual, new Vector3(x, 0.4f, 0f), new Vector3(0.15f, 0.8f, 0.15f), Quaternion.identity, Mat("Powder", "#3A3D4A"));
            Cylinder("Torso", visual, new Vector3(0f, 1.08f, 0f), new Vector3(0.42f, 0.6f, 0.28f), Quaternion.identity, shirt);
            Transform arm = null;
            foreach (var x in new[] { -0.25f, 0.25f })
            {
                arm = Group("Arm", visual);
                arm.localPosition = new Vector3(x, 1.34f, 0f);
                Cylinder("Sleeve", arm, new Vector3(0f, -0.28f, 0f), new Vector3(0.1f, 0.56f, 0.1f), Quaternion.identity, skin);
            }

            Ball("Head", visual, new Vector3(0f, 1.56f, 0f), new Vector3(0.28f, 0.32f, 0.28f), skin);
            Ball("Cap", visual, new Vector3(0f, 1.63f, -0.01f), new Vector3(0.31f, 0.22f, 0.31f), cap);
            // Shows which way they are facing.
            Decoration(Box("Visor", visual, new Vector3(0f, 1.63f, 0.17f), new Vector3(0.22f, 0.02f, 0.16f), cap));
            return arm;
        }

        private static void Ball(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var ball = Decoration(GameObject.CreatePrimitive(PrimitiveType.Sphere)).transform;
            ball.name = name;
            ball.SetParent(parent, false);
            ball.localPosition = position;
            ball.localScale = size;
            ball.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void BuildPedestrian(Transform pedestrian, Transform root, StandController stand, StandConfigSO config)
        {
            pedestrian.gameObject.layer = GameLayers.Npc;
            var body = Group("Body", pedestrian);
            BuildFigure(body, body, Mat("Fabric", "#5B8DD6"), Mat("Roof", "#D1604D"));

            var agent = pedestrian.gameObject.AddComponent<NavMeshAgent>();
            agent.radius = 0.25f;
            agent.height = 1.75f;
            agent.speed = 1.6f;
            agent.angularSpeed = 300f;
            // Off until they set off; PedestrianAgent turns it on.
            agent.enabled = false;

            var so = new SerializedObject(pedestrian.gameObject.AddComponent<PedestrianAgent>());
            Assign(so, "stand", stand);
            Assign(so, "config", config);
            Assign(so, "body", body.gameObject);
            Assign(so, "entrance", Spot("Street Entrance", new Vector3(-13f, SidewalkTop, 10.2f), 90f));
            Assign(so, "counterSpot", Spot("Customer Spot", new Vector3(-1.4f, SidewalkTop, 9.6f), 180f));
            Assign(so, "exit", Spot("Street Exit", new Vector3(13f, SidewalkTop, 10.2f), 90f));
            so.ApplyModifiedPropertiesWithoutUndo();

            pedestrian.position = new Vector3(-13f, SidewalkTop, 10.2f);
            body.gameObject.SetActive(false);

            Transform Spot(string name, Vector3 position, float yaw)
            {
                var spot = Group(name, root);
                spot.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                return spot;
            }
        }

        // Only the sidewalk, so nobody takes a shortcut across the street or the garden.
        private static void BakeNavMesh(Transform parent)
        {
            var surface = parent.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.center = new Vector3(0f, 0.8f, 9.5f);
            surface.size = new Vector3(29f, 2.2f, 3f);
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = GameLayers.AimMask;
            // The project does not sync by itself, so physics would not know the new colliders yet.
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            if (surface.navMeshData.sourceBounds.size == Vector3.zero)
                throw new System.InvalidOperationException("The sidewalk NavMesh came out empty.");

            // Overwritten in place: a new asset would change its GUID on every rebuild.
            var saved = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath);
            if (saved == null)
            {
                AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
                return;
            }

            surface.RemoveData();
            var baked = surface.navMeshData;
            EditorUtility.CopySerialized(baked, saved);
            saved.name = "NavMesh";
            surface.navMeshData = saved;
            surface.AddData();
            Object.DestroyImmediate(baked);
        }

        private static GameObject CreatePennyCracker(GameTextSO texts)
        {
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
            return item;
        }

        private static void BuildPlayer(Transform root, GameTextSO texts, GameSession session, AudioService sounds)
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
            cameraObject.AddComponent<CameraShake>();
            cameraObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;

            var hand = new GameObject("Hold Anchor").transform;
            hand.SetParent(cameraObject.transform);
            hand.localPosition = new Vector3(0.2f, -0.17f, 0.45f);
            // Fanned out to the right and further away, so the one in front is never covered.
            var anchors = new[] { hand, Group("Hold Anchor 2", cameraObject.transform), Group("Hold Anchor 3", cameraObject.transform) };
            for (var i = 1; i < anchors.Length; i++) anchors[i].localPosition = hand.localPosition + new Vector3(0.045f, 0f, 0.03f) * i;

            var walker = new SerializedObject(player.AddComponent<FirstPersonController>());
            Assign(walker, "moveAction", Action("Move"));
            Assign(walker, "lookAction", Action("Look"));
            Assign(walker, "jumpAction", Action("Jump"));
            Assign(walker, "sprintAction", Action("Sprint"));
            Assign(walker, "cameraPivot", cameraObject.transform);
            walker.ApplyModifiedPropertiesWithoutUndo();

            var interactor = new SerializedObject(player.AddComponent<PlayerInteractor>());
            Assign(interactor, "interactAction", Action("Interact"));
            Assign(interactor, "igniteAction", Action("Ignite"));
            Assign(interactor, "throwAction", Action("Throw"));
            Assign(interactor, "dropAction", Action("Drop"));
            Assign(interactor, "session", session);
            Assign(interactor, "lighter", BuildLighter(cameraObject.transform, sounds));
            Assign(interactor, "viewOrigin", cameraObject.transform);
            AssignAll(interactor, "holdAnchors", anchors);
            Assign(interactor, "texts", texts);
            interactor.ApplyModifiedPropertiesWithoutUndo();
        }

        // Beside the item in hand, with the flame reaching its fuse.
        private static Lighter BuildLighter(Transform view, AudioService sounds)
        {
            var root = Group("Lighter", view);
            root.localPosition = new Vector3(0.178f, -0.112f, 0.435f);
            root.localRotation = Quaternion.Euler(0f, 0f, -30f);
            var visual = Group("Visual", root);
            var metal = Mat("Tray", "#8A93A3");
            Decoration(Box("Body", visual, new Vector3(0f, -0.02f, 0f), new Vector3(0.026f, 0.04f, 0.013f), Mat("Roof", "#D1604D")));
            Decoration(Box("Chimney", visual, new Vector3(-0.003f, 0.005f, 0f), new Vector3(0.014f, 0.01f, 0.01f), metal));
            var wheel = Group("Wheel", visual);
            wheel.localPosition = new Vector3(0.008f, 0.004f, 0f);
            Cylinder("Rim", wheel, Vector3.zero, new Vector3(0.009f, 0.007f, 0.009f), Quaternion.Euler(0f, 0f, 90f), Mat("Powder", "#3A3D4A"));
            var lid = Group("Lid", visual);
            lid.localPosition = new Vector3(-0.013f, 0f, 0f);
            Decoration(Box("Cap", lid, new Vector3(0.013f, 0.009f, 0f), new Vector3(0.027f, 0.018f, 0.014f), metal));
            var flame = Decoration(GameObject.CreatePrimitive(PrimitiveType.Sphere)).transform;
            flame.name = "Glow";
            var flamePivot = Group("Flame", visual);
            flamePivot.localPosition = new Vector3(-0.003f, 0.01f, 0f);
            flame.SetParent(flamePivot, false);
            flame.localPosition = new Vector3(0f, 0.012f, 0f);
            flame.localScale = new Vector3(0.009f, 0.026f, 0.009f);
            flame.GetComponent<MeshRenderer>().sharedMaterial = Mat("Flame", "#FFB347", "Universal Render Pipeline/Unlit", 3f);
            foreach (var piece in visual.GetComponentsInChildren<MeshRenderer>()) piece.shadowCastingMode = ShadowCastingMode.Off;

            var lighter = root.gameObject.AddComponent<Lighter>();
            var so = new SerializedObject(lighter);
            Assign(so, "sounds", sounds);
            Assign(so, "visual", visual);
            Assign(so, "lid", lid);
            Assign(so, "wheel", wheel);
            Assign(so, "flame", flamePivot);
            so.ApplyModifiedPropertiesWithoutUndo();

            var jingles = new SerializedObject(view.gameObject.AddComponent<RewardSounds>());
            Assign(jingles, "sounds", sounds);
            jingles.ApplyModifiedPropertiesWithoutUndo();
            return lighter;
        }

        private static void BuildHud(Transform root, GameTextSO texts, RecipeGuideSO[] guides, ShopConfigSO shopConfig)
        {
            var hud = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)) { layer = LayerMask.NameToLayer("UI") };
            hud.transform.SetParent(root);
            hud.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = hud.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var center = new Vector2(0.5f, 0.5f);
            Panel("Crosshair", hud.transform, center, Vector2.zero, new Vector2(10f, 10f), new Color(1f, 1f, 1f, 0.85f), "Knob");
            var readout = Label("Craft Readout", hud.transform, center, new Vector2(0f, -240f), new Vector2(1100f, 50f), 30f,
                new Color(1f, 0.86f, 0.5f), TextAlignmentOptions.Center);
            var prompt = Label("Interaction Prompt", hud.transform, center, new Vector2(0f, -300f), new Vector2(1500f, 60f), 34f,
                Color.white, TextAlignmentOptions.Center);

            var bar = Panel("Hold Bar", hud.transform, center, new Vector2(0f, -345f), new Vector2(260f, 12f), new Color(0f, 0f, 0f, 0.55f));
            var fill = Panel("Fill", bar.transform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(260f, 12f), new Color(1f, 0.72f, 0.25f));

            var shade = new Color(0f, 0f, 0f, 0.55f);
            var top = new Vector2(0.5f, 1f);
            var notice = Panel("Notice", hud.transform, top, new Vector2(0f, -35f), new Vector2(980f, 70f), shade);
            var noticeLabel = Label("Text", notice.transform, center, Vector2.zero, new Vector2(940f, 60f), 32f,
                Color.white, TextAlignmentOptions.Center);
            var wallet = Panel("Wallet", hud.transform, Vector2.one, new Vector2(-40f, -35f), new Vector2(250f, 60f), shade);
            var walletLabel = Label("Text", wallet.transform, center, Vector2.zero, new Vector2(230f, 50f), 30f,
                Color.white, TextAlignmentOptions.Center);
            var clock = Panel("Clock", hud.transform, new Vector2(0f, 1f), new Vector2(40f, -35f), new Vector2(410f, 60f), shade);
            var clockLabel = Label("Text", clock.transform, center, Vector2.zero, new Vector2(390f, 50f), 30f,
                Color.white, TextAlignmentOptions.Center);

            // Down in the corner of the hand it talks about.
            var held = Panel("Hand Readout", hud.transform, new Vector2(1f, 0f), new Vector2(-40f, 35f), new Vector2(230f, 54f), shade);
            var heldLabel = Label("Text", held.transform, center, Vector2.zero, new Vector2(210f, 46f), 27f, Color.white, TextAlignmentOptions.Center);

            var view = new SerializedObject(hud.AddComponent<HudView>());
            Assign(view, "texts", texts);
            Assign(view, "handPanel", held.gameObject);
            Assign(view, "handLabel", heldLabel);
            Assign(view, "clockLabel", clockLabel);
            Assign(view, "noticePanel", notice.gameObject);
            Assign(view, "noticeLabel", noticeLabel);
            Assign(view, "walletLabel", walletLabel);
            Assign(view, "promptLabel", prompt);
            Assign(view, "readoutLabel", readout);
            Assign(view, "holdBar", bar.gameObject);
            Assign(view, "holdFill", fill.rectTransform);
            view.ApplyModifiedPropertiesWithoutUndo();

            BuildProgress(hud, texts);
            BuildStandAlert(hud, texts);
            // Before the book, which can still be read on top of it.
            BuildSkillTreeView(hud, texts);
            BuildRecipeBook(hud, texts, guides);
            BuildShopView(hud, texts, shopConfig);
            BuildPauseMenu(hud, texts);
            BuildRewardToast(hud, texts);
            // Last, so it is drawn over the screens: buying and saving answer through it.
            notice.transform.SetAsLastSibling();
            BuildEventSystem(root);
        }

        private static void BuildEventSystem(Transform root)
        {
            var events = new GameObject("Event System", typeof(EventSystem));
            events.transform.SetParent(root);
            var module = events.AddComponent<InputSystemUIInputModule>();
            module.point = Action("Point", "UI");
            module.leftClick = Action("Click", "UI");
            module.scrollWheel = Action("ScrollWheel", "UI");
            module.move = Action("Navigate", "UI");
            module.submit = Action("Submit", "UI");
        }

        private static readonly Color Ink = new(0.17f, 0.19f, 0.28f);
        private static readonly Color Page = new(0.98f, 0.96f, 0.91f, 0.98f);
        private static readonly Color Amber = new(1f, 0.72f, 0.25f);

        private static void BuildShopView(GameObject hud, GameTextSO texts, ShopConfigSO config)
        {
            var center = new Vector2(0.5f, 0.5f);
            var topLeft = new Vector2(0f, 1f);
            var panel = Panel("Restock Shop", hud.transform, center, Vector2.zero, new Vector2(900f, 700f), Page);
            var title = Label("Title", panel.transform, topLeft, new Vector2(45f, -35f), new Vector2(500f, 60f), 42f, Ink, TextAlignmentOptions.Left);
            var balance = Label("Balance", panel.transform, Vector2.one, new Vector2(-45f, -35f), new Vector2(300f, 60f), 34f, Ink, TextAlignmentOptions.Right);

            var row = Panel("Pack Template", panel.transform, new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(810f, 78f), new Color(0f, 0f, 0f, 0.06f));
            var packName = Label("Name", row.transform, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(500f, 60f), 28f, Ink, TextAlignmentOptions.Left);
            var (buy, buyText) = TextButton("Buy", row.transform, new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(265f, 58f), 28f);
            var rowView = row.gameObject.AddComponent<SupplyPackRow>();
            var rowSo = new SerializedObject(rowView);
            Assign(rowSo, "texts", texts);
            Assign(rowSo, "nameLabel", packName);
            Assign(rowSo, "buyButton", buy);
            Assign(rowSo, "buyLabel", buyText);
            rowSo.ApplyModifiedPropertiesWithoutUndo();
            row.gameObject.SetActive(false);

            var bottom = new Vector2(0.5f, 0f);
            var (emergency, emergencyText) = TextButton("Emergency Pack", panel.transform, bottom, new Vector2(0f, 125f), new Vector2(810f, 64f), 26f);
            var (close, closeText) = TextButton("Close", panel.transform, bottom, new Vector2(0f, 35f), new Vector2(280f, 64f), 28f);

            var view = new SerializedObject(hud.AddComponent<RestockShopView>());
            Assign(view, "texts", texts);
            Assign(view, "config", config);
            Assign(view, "panel", panel.gameObject);
            Assign(view, "titleLabel", title);
            Assign(view, "balanceLabel", balance);
            Assign(view, "rowTemplate", rowView);
            Assign(view, "emergencyButton", emergency);
            Assign(view, "emergencyLabel", emergencyText);
            Assign(view, "closeButton", close);
            Assign(view, "closeLabel", closeText);
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildPauseMenu(GameObject hud, GameTextSO texts)
        {
            var center = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);
            var panel = Panel("Pause Menu", hud.transform, center, Vector2.zero, new Vector2(560f, 430f), Page);
            var title = Label("Title", panel.transform, top, new Vector2(0f, -30f), new Vector2(480f, 60f), 42f, Ink, TextAlignmentOptions.Center);
            var size = new Vector2(470f, 72f);
            var (resume, resumeText) = TextButton("Continue", panel.transform, top, new Vector2(0f, -115f), size, 30f);
            var (save, saveText) = TextButton("Save", panel.transform, top, new Vector2(0f, -205f), size, 30f);
            var (restart, restartText) = TextButton("New Game", panel.transform, top, new Vector2(0f, -325f), size, 26f);
            restart.image.color = new Color(0.85f, 0.82f, 0.76f);

            var view = new SerializedObject(hud.AddComponent<PauseMenuView>());
            Assign(view, "pauseAction", Action("Pause"));
            Assign(view, "texts", texts);
            Assign(view, "panel", panel.gameObject);
            Assign(view, "titleLabel", title);
            Assign(view, "continueButton", resume);
            Assign(view, "continueLabel", resumeText);
            Assign(view, "saveButton", save);
            Assign(view, "saveLabel", saveText);
            Assign(view, "newGameButton", restart);
            Assign(view, "newGameLabel", restartText);
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static (Button, TMP_Text) TextButton(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, float fontSize)
        {
            var image = Panel(name, parent, anchor, position, size, Amber);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            // Otherwise the walking keys would move a selection around and Enter would press it.
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var label = Label("Text", image.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(20f, 10f), fontSize, Ink,
                TextAlignmentOptions.Center);
            return (button, label);
        }

        // Right under the notices, so both can be read at once.
        private static void BuildStandAlert(GameObject hud, GameTextSO texts)
        {
            var panel = Panel("Stand Alert", hud.transform, new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(560f, 70f),
                new Color(1f, 0.72f, 0.25f, 0.95f));
            var label = Label("Text", panel.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(530f, 60f), 36f,
                new Color(0.17f, 0.19f, 0.28f), TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;

            var view = new SerializedObject(hud.AddComponent<StandAlertView>());
            Assign(view, "texts", texts);
            Assign(view, "panel", panel.gameObject.AddComponent<CanvasGroup>());
            Assign(view, "label", label);
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        // Under the money.
        private static void BuildProgress(GameObject hud, GameTextSO texts)
        {
            var center = new Vector2(0.5f, 0.5f);
            var topLeft = new Vector2(0f, 1f);
            var panel = Panel("Progress", hud.transform, Vector2.one, new Vector2(-40f, -105f), new Vector2(330f, 74f), new Color(0f, 0f, 0f, 0.55f));
            var level = Label("Level", panel.transform, topLeft, new Vector2(18f, -8f), new Vector2(140f, 38f), 27f, Color.white, TextAlignmentOptions.Left);
            var xp = Label("XP", panel.transform, Vector2.one, new Vector2(-18f, -8f), new Vector2(170f, 38f), 23f, Color.white, TextAlignmentOptions.Right);
            var bar = Panel("Bar", panel.transform, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(294f, 12f), new Color(1f, 1f, 1f, 0.2f));
            var fill = Panel("Fill", bar.transform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(294f, 12f), new Color(0.42f, 0.8f, 0.55f));
            var points = Label("Skill Points", panel.transform, Vector2.one, new Vector2(0f, -80f), new Vector2(400f, 36f), 24f, Amber, TextAlignmentOptions.Right);
            points.fontStyle = FontStyles.Bold;

            var view = new SerializedObject(hud.AddComponent<ProgressView>());
            Assign(view, "texts", texts);
            Assign(view, "levelLabel", level);
            Assign(view, "xpLabel", xp);
            Assign(view, "fill", fill.rectTransform);
            Assign(view, "pointsLabel", points);
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        // Below the stand alert, so both can be read at once.
        private static void BuildRewardToast(GameObject hud, GameTextSO texts)
        {
            var panel = Panel("Reward Toast", hud.transform, new Vector2(0.5f, 1f), new Vector2(0f, -205f), new Vector2(760f, 84f), Amber);
            var label = Label("Text", panel.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(730f, 70f), 38f, Ink, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;

            var view = new SerializedObject(hud.AddComponent<RewardToastView>());
            Assign(view, "texts", texts);
            Assign(view, "panel", panel.gameObject.AddComponent<CanvasGroup>());
            Assign(view, "background", panel);
            Assign(view, "label", label);
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildSkillTreeView(GameObject hud, GameTextSO texts)
        {
            const float branchWidth = 580f;
            var center = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);
            var size = new Vector2(1800f, 980f);
            var panel = Panel("Skill Tree", hud.transform, center, Vector2.zero, size, Page);
            // It covers the walking view, so clicks stop here.
            panel.raycastTarget = true;
            var title = Label("Title", panel.transform, new Vector2(0f, 1f), new Vector2(45f, -25f), new Vector2(620f, 55f), 40f, Ink, TextAlignmentOptions.Left);
            var points = Label("Points", panel.transform, Vector2.one, new Vector2(-45f, -25f), new Vector2(520f, 55f), 32f, Ink, TextAlignmentOptions.Right);
            points.fontStyle = FontStyles.Bold;

            var lines = Area("Lines");
            var content = Area("Nodes");
            var root = Badge("Root", content, Vector2.zero, new Vector2(330f, 50f), Ink, Color.white, 27f);
            var branches = new TMP_Text[3];
            for (var i = 0; i < branches.Length; i++)
                branches[i] = Badge($"Branch {i + 1}", content, new Vector2((i - 1) * branchWidth, -88f), new Vector2(330f, 46f),
                    new Color(0.36f, 0.55f, 0.84f), Color.white, 25f);

            var line = Panel("Line Template", lines, top, Vector2.zero, new Vector2(5f, 10f), new Color(0.17f, 0.19f, 0.28f, 0.45f));
            line.rectTransform.pivot = center;
            line.gameObject.SetActive(false);

            var node = Panel("Node Template", content, top, Vector2.zero, new Vector2(280f, 104f), Color.white);
            node.rectTransform.pivot = center;
            node.raycastTarget = true;
            var button = node.gameObject.AddComponent<Button>();
            button.targetGraphic = node;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            // The colour of the node already says whether it can be pressed.
            var tints = button.colors;
            tints.disabledColor = Color.white;
            button.colors = tints;
            var name = Label("Name", node.transform, top, new Vector2(0f, -7f), new Vector2(268f, 32f), 23f, Ink, TextAlignmentOptions.Center);
            name.fontStyle = FontStyles.Bold;
            var description = Label("Description", node.transform, top, new Vector2(0f, -38f), new Vector2(268f, 28f), 16f, Ink, TextAlignmentOptions.Center);
            var status = Label("Status", node.transform, top, new Vector2(0f, -67f), new Vector2(268f, 30f), 19f, Ink, TextAlignmentOptions.Center);
            var nodeView = node.gameObject.AddComponent<SkillNodeView>();
            var nodeSo = new SerializedObject(nodeView);
            Assign(nodeSo, "texts", texts);
            Assign(nodeSo, "button", button);
            Assign(nodeSo, "background", node);
            Assign(nodeSo, "nameLabel", name);
            Assign(nodeSo, "descriptionLabel", description);
            Assign(nodeSo, "statusLabel", status);
            nodeSo.ApplyModifiedPropertiesWithoutUndo();
            node.gameObject.SetActive(false);

            var (close, closeText) = TextButton("Close", panel.transform, new Vector2(1f, 0f), new Vector2(-45f, 30f), new Vector2(280f, 64f), 28f);

            var view = new SerializedObject(hud.AddComponent<SkillTreeView>());
            Assign(view, "toggleAction", Action("ToggleSkillTree"));
            Assign(view, "texts", texts);
            Assign(view, "tree", AssetDatabase.LoadAssetAtPath<SkillTreeSO>($"{Root}/Data/Config/SkillTree.asset"));
            Assign(view, "panel", panel.gameObject);
            Assign(view, "titleLabel", title);
            Assign(view, "pointsLabel", points);
            Assign(view, "rootLabel", root);
            view.FindProperty("branchLabels").arraySize = branches.Length;
            for (var i = 0; i < branches.Length; i++) Assign(view, $"branchLabels.Array.data[{i}]", branches[i]);
            Assign(view, "closeButton", close);
            Assign(view, "closeLabel", closeText);
            Assign(view, "lines", lines);
            Assign(view, "content", content);
            Assign(view, "nodeTemplate", nodeView);
            Assign(view, "lineTemplate", line);
            view.ApplyModifiedPropertiesWithoutUndo();

            // Both start at the same point, so a position means the same in one and the other.
            RectTransform Area(string name)
            {
                var area = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                area.SetParent(panel.transform, false);
                area.anchorMin = area.anchorMax = area.pivot = top;
                area.anchoredPosition = new Vector2(0f, -90f);
                area.sizeDelta = Vector2.zero;
                return area;
            }

            // Placed by its label, which is what the view connects the lines to.
            static TMP_Text Badge(string name, Transform parent, Vector2 position, Vector2 size, Color color, Color textColor, float fontSize)
            {
                var middle = new Vector2(0.5f, 0.5f);
                Panel($"{name} Back", parent, middle, position, size, color);
                var label = Label(name, parent, middle, position, size, fontSize, textColor, TextAlignmentOptions.Center);
                label.fontStyle = FontStyles.Bold;
                return label;
            }
        }

        private static void BuildRecipeBook(GameObject hud, GameTextSO texts, RecipeGuideSO[] guides)
        {
            var ink = new Color(0.17f, 0.19f, 0.28f);
            var topLeft = new Vector2(0f, 1f);
            var paper = new Color(0.98f, 0.96f, 0.91f, 0.96f);
            // One page at each side, so it never covers the crosshair, the prompt or the item in hand.
            var book = new GameObject("Recipe Book", typeof(RectTransform)).GetComponent<RectTransform>();
            book.SetParent(hud.transform, false);
            book.anchorMin = Vector2.zero;
            book.anchorMax = Vector2.one;
            book.sizeDelta = Vector2.zero;
            var left = Panel("Guides Page", book, new Vector2(0f, 0.5f), new Vector2(40f, -45f), new Vector2(520f, 930f), paper);
            var title = Label("Title", left.transform, topLeft, new Vector2(35f, -20f), new Vector2(450f, 50f), 36f, ink, TextAlignmentOptions.TopLeft);
            var guidesText = Label("Guides", left.transform, topLeft, new Vector2(35f, -78f), new Vector2(450f, 835f), 20f, ink, TextAlignmentOptions.TopLeft);
            var right = Panel("Approved Page", book, new Vector2(1f, 0.5f), new Vector2(-40f, -70f), new Vector2(520f, 580f), paper);
            var approved = Label("Approved", right.transform, topLeft, new Vector2(35f, -25f), new Vector2(450f, 530f), 22f, ink, TextAlignmentOptions.TopLeft);

            var view = new SerializedObject(hud.AddComponent<RecipeBookView>());
            Assign(view, "texts", texts);
            view.FindProperty("guides").arraySize = guides.Length;
            for (var i = 0; i < guides.Length; i++) Assign(view, $"guides.Array.data[{i}]", guides[i]);
            Assign(view, "panel", book.gameObject);
            Assign(view, "titleLabel", title);
            Assign(view, "guidesLabel", guidesText);
            Assign(view, "approvedLabel", approved);
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        // Anchor and pivot share the same point, so position is the offset from that corner or edge.
        private static Image Panel(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color,
            string builtinSprite = null)
        {
            var image = new GameObject(name).AddComponent<Image>();
            if (builtinSprite != null) image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>($"UI/Skin/{builtinSprite}.psd");
            image.color = color;
            Place(image, parent, anchor, position, size);
            return image;
        }

        private static TextMeshProUGUI Label(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
            float fontSize, Color color, TextAlignmentOptions alignment)
        {
            var label = new GameObject(name).AddComponent<TextMeshProUGUI>();
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            Place(label, parent, anchor, position, size);
            return label;
        }

        private static void Place(Graphic graphic, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            graphic.raycastTarget = false;
            var rect = graphic.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Part(GameObject item, CraftComponentSO component, GameTextSO texts, GameSession session,
            AudioService sounds, Vector3 basePosition, float height)
        {
            item.transform.position = basePosition + Vector3.up * (height / 2f);
            var so = new SerializedObject(item.AddComponent<CraftPart>());
            Assign(so, "component", component);
            Assign(so, "texts", texts);
            Assign(so, "session", session);
            Assign(so, "sounds", sounds);
            Assign(so, "visual", item.transform.Find("Visual"));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Without this, a purely visual child would block the player's aim or fight the item's own collider.
        private static GameObject Decoration(GameObject visual)
        {
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            return visual;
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
            var visual = Decoration(GameObject.CreatePrimitive(PrimitiveType.Cylinder));
            visual.name = name;
            visual.transform.SetParent(parent, false);
            visual.transform.SetLocalPositionAndRotation(position, rotation);
            // Unity's cylinder is 2 units tall, so its Y scale is half the height.
            visual.transform.localScale = new Vector3(size.x, size.y / 2f, size.z);
            visual.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        // Lies flat on a horizontal surface, readable from the player's side of the desk.
        private static void WorldText(string name, Transform parent, Vector3 position, float yaw, Vector2 size,
            string text, float fontSize, Color color) =>
            WorldText(name, parent, parent.InverseTransformPoint(position),
                Quaternion.Inverse(parent.rotation) * Quaternion.Euler(90f, yaw, 0f), size, text, fontSize, color);

        // Unlike the one above, this one is placed relative to its parent.
        private static TextMeshPro WorldText(string name, Transform parent, Vector3 localPosition, Quaternion localRotation,
            Vector2 size, string text, float fontSize, Color color)
        {
            var label = new GameObject(name).AddComponent<TextMeshPro>();
            label.transform.SetParent(parent, false);
            label.transform.SetLocalPositionAndRotation(localPosition, localRotation);
            label.rectTransform.sizeDelta = size;
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            return label;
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

        private static Material Mat(string name, string hex, string shader = "Universal Render Pipeline/Lit",
            float glow = 1f)
        {
            var path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            // Existing materials are left alone so colours tuned by hand survive a rebuild.
            if (material != null) return material;

            ColorUtility.TryParseHtmlString(hex, out var color);
            material = new Material(Shader.Find(shader)) { color = color * glow };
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

        private static void Set(Object asset, string field, System.Action<SerializedProperty> change)
        {
            var so = new SerializedObject(asset);
            change(so.FindProperty(field));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Existing prefabs are left alone too: tune the effects in the prefab, not here.
        private static GameObject LoadOrCreatePrefab(string name, System.Func<GameObject> create)
        {
            var path = $"{Root}/Prefabs/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            var item = create();
            var prefab = PrefabUtility.SaveAsPrefabAsset(item, path);
            Object.DestroyImmediate(item);
            return prefab;
        }

        private static InputActionReference Action(string name, string map = "Player")
        {
            IEnumerable<InputActionReference> references =
                AssetDatabase.LoadAllAssetsAtPath(InputPath).OfType<InputActionReference>();
            // The importer also emits hidden duplicates for backwards compatibility.
            return references.First(r => (r.hideFlags & HideFlags.HideInHierarchy) == 0
                                         && r.action.actionMap.name == map && r.action.name == name);
        }

        private static void Assign(SerializedObject target, string field, Object value) =>
            target.FindProperty(field).objectReferenceValue = value;

        private static void AssignAll(SerializedObject target, string field, IReadOnlyList<Object> values)
        {
            var list = target.FindProperty(field);
            list.arraySize = values.Count;
            for (var i = 0; i < values.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
