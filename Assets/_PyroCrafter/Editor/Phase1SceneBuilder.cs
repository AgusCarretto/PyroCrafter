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
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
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
    [NoAutoStaticsCleanup] // Its only statics are tables that never change.
    public static partial class Phase1SceneBuilder
    {
        private const string Root = "Assets/_PyroCrafter";
        private const string ScenePath = Root + "/Scenes/Neighborhood.unity";
        private const string TextPath = Root + "/Data/Config/GameText.asset";
        private const string NavMeshPath = Root + "/Scenes/Neighborhood/NavMesh.asset";
        private const string InputPath = "Assets/InputSystem_Actions.inputactions";
        private const string GeneratedRootName = "[Generated] Phase 1";

        private const float WallHeight = 2.8f;
        private const float WallThickness = 0.15f;
        private const float DeskTop = 0.78f;
        private const float SidewalkTop = 0.08f;
        private const float SmallPiece = 0.12f;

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
                         "Data/Shells", "Data/Separators", "Data/Sticks", "Data/Skills", "Data/Packs", "Data/Guides", "Art/Materials", "Art/Textures", "Art/Meshes", "Prefabs", "Settings" })
                Directory.CreateDirectory($"{Root}/{folder}");
            AssetDatabase.Refresh();
            ArtMeshes.Forget();

            var scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

            foreach (var old in scene.GetRootGameObjects().Where(go => go.name == GeneratedRootName))
                Object.DestroyImmediate(old);

            var root = new GameObject(GeneratedRootName).transform;
            var texts = LoadOrCreate<GameTextSO>(TextPath);
            UpgradeTexts(texts);
            // Writes the defaults of any text added since the asset was created.
            EditorUtility.SetDirty(texts);

            var systems = Group("Systems", root);
            var session = BuildSession(systems, texts);
            var testZone = BuildTestZone(systems);

            var litWindows = Group("Lit Windows", root).gameObject;
            var standLights = Group("Stand Lights", root).gameObject;
            var garage = Group("Garage", root);
            var garageLamps = new[] { BenchX, FourthBenchX }.Select(x => NightLamp("GarageLamp", CreateGarageLamp, garage, new Vector3(x, 0f, 0.5f)));
            var cycle = BuildDayNightCycle(Group("Day and Night", root), garageLamps.Append(litWindows).Append(standLights).ToArray());
            BuildTerrain(Group("Neighborhood", root), texts);
            BuildBackdrop(Group("Backdrop", root), litWindows.transform);
            BuildRoom(Group("Bedroom", root), texts, cycle);
            var sounds = systems.GetComponentInChildren<AudioService>();
            var guides = BuildWorkshop(Group("Workshop", root), texts, session, testZone, sounds);
            guides.Add(BuildGarage(garage, texts, session, testZone, sounds));
            guides.Add(BuildThirdBench(garage, texts, session, testZone, sounds));
            guides.Add(BuildFourthBench(garage, texts, session, testZone, sounds));
            foreach (var station in root.GetComponentsInChildren<AssemblyStation>(true))
            {
                var so = new SerializedObject(station.gameObject.AddComponent<AssemblySounds>());
                Assign(so, "station", station);
                Assign(so, "sounds", sounds);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            Unlockable(garage, "Bombs", session, garage.Find("Bench 2"), null);
            Unlockable(garage, "Rockets", session, garage.Find("Bench 3"), BuildCover("Bench 3 Cover", garage.Find("Bench 3 Table"), texts, "Cañitas"));
            Unlockable(garage, "Fountains", session, garage.Find("Bench 4"), BuildCover("Bench 4 Cover", garage.Find("Bench 4 Table"), texts, "Volcanes"));
            var door = BuildGarageDoor(Group("Door", garage), texts, session, sounds);
            var launchStand = BuildLaunchStand(Group("Launch Stand", root), texts);
            var delivery = BuildDeliveryPoint(Group("Delivery Point", root), texts);
            var shopConfig = BuildShop(Group("Computer Desk", root), texts, session, delivery, sounds);
            BuildStand(Group("Stand", root), root, standLights.transform, texts, session, sounds);
            BakeNavMesh(Group("Sidewalk NavMesh", root));
            var maker = BuildMaker(Group("Maker", root), root, texts, session);
            var logistics = BuildLogistics(Group("Logistics", root), root, texts, session, delivery, maker.Tray);
            Set(door, "carrier", so => so.objectReferenceValue = logistics.transform.Find("Body"));
            var player = BuildPlayer(root, texts, session, sounds);
            Set(sounds, "ears", so => so.objectReferenceValue = player.GetComponentInChildren<AudioListener>().transform);
            BuildSaving(systems, texts, session, cycle, delivery, launchStand, root, maker, logistics, door);
            BuildHud(root, texts, guides, shopConfig);
            foreach (var group in new[] { "Neighborhood", "Backdrop", "Bedroom", "Computer Desk", "Stand", "Launch Stand",
                         "Garage/Room", "Garage/Details", "Garage/Bench 2 Table", "Garage/Bench 3 Table", "Garage/Bench 4 Table",
                         "Garage/Bench 2/Details", "Garage/Bench 3/Details", "Garage/Bench 4/Details" })
                MarkFixed(root.Find(group));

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
            var progression = LoadOrCreate<ProgressionConfigSO>($"{Root}/Data/Config/ProgressionConfig.asset");
            // Writes the defaults of any value added since the asset was created.
            EditorUtility.SetDirty(progression);
            Assign(so, "progressionConfig", progression);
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
            var bombs = Released("Bombs", "bombs", "Bombas", "Banco 2: cápsulas con luz de color", SkillBranch.Products, thrice, 2,
                SkillEffect.CapsuleChambers, 1f);
            var bombsTwice = Skill("Bombs2", "bombs_2", "Bomba doble", "2 etapas, cada una con su color", SkillBranch.Products, bombs, 2,
                SkillEffect.CapsuleChambers, 2f);
            var bombsThrice = Skill("Bombs3", "bombs_3", "Bomba triple", "3 etapas, más fuertes y con crepitar", SkillBranch.Products, bombsTwice, 3,
                SkillEffect.CapsuleChambers, 3f);
            var rockets = Released("Rockets", "rockets", "Cañitas", "Banco 3: suben y explotan en el cielo", SkillBranch.Products, bombs, 3,
                SkillEffect.RocketChambers, 1f);
            var rocketsWhistle = Skill("RocketsWhistle", "rockets_whistle", "Cañita silbadora", "Aditivo de silbido para la subida", SkillBranch.Products, rockets, 3);
            var rocketsRain = Skill("RocketsRain", "rockets_rain", "Cañita de lluvia", "2 cámaras: más alto y con lluvia", SkillBranch.Products, rockets, 4,
                SkillEffect.RocketChambers, 2f);
            var fountains = Skill("Fountains", "fountains", "Volcanes", "Banco 4: chispas desde el piso", SkillBranch.Products, bombs, 3);
            var hands = Skill("QuickHands", "quick_hands", "Manos rápidas", "Enrollar y cerrar, más rápido", SkillBranch.Shop, null, 1,
                SkillEffect.HoldTime, 0.5f);
            var shelves = Released("Shelves", "shelves", "Estantes", "6 lugares junto al puesto", SkillBranch.Shop, hands, 1, SkillEffect.Shelves, 1f);
            var moreShelves = Skill("MoreShelves", "more_shelves", "Ampliar estantes", "6 lugares más: 12 en total", SkillBranch.Shop, shelves, 2,
                SkillEffect.Shelves, 2f);
            var carry = Released("CarryMore", "carry_more", "Carga doble", "2 productos en la mano", SkillBranch.Shop, hands, 1,
                SkillEffect.CarryCapacity, 2f);
            var carryThree = Skill("CarryThree", "carry_three", "Carga triple", "3 productos en la mano", SkillBranch.Shop, carry, 2,
                SkillEffect.CarryCapacity, 3f);
            var seller = Released("Seller", "seller", "Vendedor", "Cobra lo que hay en los estantes", SkillBranch.Staff, null, 2, SkillEffect.Seller, 1f);
            var maker = Released("Maker", "maker", "Armador", "Fabrica fosforitos ya aprobados", SkillBranch.Staff, seller, 3,
                SkillEffect.Maker, 1f);
            var logistics = Released("Logistics", "logistics", "Logístico", "Repone insumos y llena los estantes", SkillBranch.Staff, maker, 4,
                SkillEffect.Logistics, 1f);

            // They also hold bombs now.
            Reword(carry, "2 fosforitos en la mano", "2 productos en la mano");
            Reword(carryThree, "3 fosforitos en la mano", "3 productos en la mano");
            var nodes = new[] { single, twice, thrice, bombs, bombsTwice, bombsThrice, rockets, rocketsWhistle, rocketsRain, fountains, hands, shelves, moreShelves, carry, carryThree, seller, maker, logistics };
            // Always rewritten: a skill missing from it could not be unlocked nor loaded back.
            var tree = LoadOrCreate<SkillTreeSO>($"{Root}/Data/Config/SkillTree.asset");
            Set(tree, "nodes", list =>
            {
                list.arraySize = nodes.Length;
                for (var i = 0; i < nodes.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = nodes[i];
            });
            return tree;

            static void Reword(SkillNodeSO node, string old, string fresh)
            {
                if (node.Description == old) Set(node, "description", so => so.stringValue = fresh);
            }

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
            var source = LoadOrCreatePrefab("SoundSource", CreateSoundSource);
            AddDistanceIfMissing(source);
            Assign(audioSo, "sourcePrefab", source.GetComponent<AudioSource>());
            Assign(audioSo, "farSourcePrefab", LoadOrCreatePrefab("SoundSourceFar", CreateFarSoundSource).GetComponent<AudioSource>());
            Assign(audioSo, "library", SoundBuilder.BuildLibrary());
            // The house and the garage, walls included.
            var rooms = audioSo.FindProperty("rooms");
            rooms.arraySize = 2;
            rooms.GetArrayElementAtIndex(0).boundsValue = new Bounds(new Vector3(0f, WallHeight / 2f, 0f), new Vector3(6f, WallHeight + 0.4f, 5f));
            rooms.GetArrayElementAtIndex(1).boundsValue = InsideOfGarage;
            audioSo.ApplyModifiedPropertiesWithoutUndo();
            MixerBuilder.Assign(sounds);
            BuildAmbience(Group("Ambience", parent));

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
            var effect = LoadOrCreatePrefab("PyroEffect", CreatePyroEffect, "Glow");
            AddColorLightIfMissing(effect);
            AddFlightIfMissing(effect);
            AddFountainIfMissing(effect);
            Assign(so, "effectPrefab", effect.GetComponent<PyroEffect>());
            so.ApplyModifiedPropertiesWithoutUndo();
            BuildAftermath(Group("Aftermath", parent));
            BuildChainReaction(Group("Chain Reaction", parent), testZone);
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

        // For explosions and rockets: they fade as anything does in the open air, half as loud at twice the distance, and never quite end.
        // Where it starts to fade is up to each sound.
        private static GameObject CreateFarSoundSource()
        {
            var item = new GameObject("SoundSourceFar");
            var source = item.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.spread = 60f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.maxDistance = 250f;
            // Before anything else, if there were ever too many.
            source.priority = 64;
            var filter = item.AddComponent<AudioLowPassFilter>();
            filter.lowpassResonanceQ = 1f;
            // In shares of 22 kHz.
            filter.customCutoffCurve = new AnimationCurve(new Keyframe(0f, 1f, 0f, 0f), new Keyframe(0.04f, 0.95f, -1f, -1f),
                new Keyframe(0.16f, 0.6f, -1.6f, -1.6f), new Keyframe(1f, 0.1f, -0.1f, 0f));
            return item;
        }

        // Loses its edge as it gets further away, and is gone at the end of its reach instead of staying on forever.
        private static void AddDistanceIfMissing(GameObject prefab)
        {
            if (prefab.GetComponent<AudioLowPassFilter>() != null) return;
            using var scope = new PrefabUtility.EditPrefabContentsScope(AssetDatabase.GetAssetPath(prefab));
            var source = scope.prefabContentsRoot.GetComponent<AudioSource>();
            source.spread = 40f;
            source.rolloffMode = AudioRolloffMode.Custom;
            // From 0, in the ears, to 1, at its longest reach.
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(
                new Keyframe(0f, 1f, 0f, 0f), new Keyframe(0.05f, 1f, 0f, -3f), new Keyframe(0.2f, 0.62f, -1.8f, -1.8f),
                new Keyframe(0.45f, 0.3f, -0.8f, -0.8f), new Keyframe(1f, 0f, -0.2f, 0f)));
            var filter = scope.prefabContentsRoot.AddComponent<AudioLowPassFilter>();
            filter.lowpassResonanceQ = 1f;
            // In shares of 22 kHz.
            filter.customCutoffCurve = new AnimationCurve(new Keyframe(0f, 1f, 0f, 0f), new Keyframe(0.1f, 0.95f, -1f, -1f),
                new Keyframe(0.45f, 0.4f, -0.8f, -0.8f), new Keyframe(1f, 0.14f, -0.2f, 0f));
        }

        private static void BuildAmbience(Transform parent)
        {
            var so = new SerializedObject(parent.gameObject.AddComponent<NeighborhoodAmbience>());
            Assign(so, "day", Loop("Day", SoundId.DayAmbience));
            Assign(so, "night", Loop("Night", SoundId.NightAmbience));
            so.ApplyModifiedPropertiesWithoutUndo();

            AudioSource Loop(string name, SoundId sound)
            {
                var source = Group(name, parent).gameObject.AddComponent<AudioSource>();
                source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundBuilder.PathOf(sound, 0));
                source.playOnAwake = false;
                source.loop = true;
                source.volume = 0f;
                // Birds and crickets are also on the other side of the wall.
                source.outputAudioMixerGroup = MixerBuilder.Outdoors;
                // The first to stay if there were ever too many.
                source.priority = 0;
                return source;
            }
        }

        // Haze and scorch marks, shared by every explosion.
        private static void BuildAftermath(Transform parent)
        {
            const int count = 14;
            var haze = Particles("Haze", parent, Mat("Haze"), 90, new Vector2(3.5f, 6f), new Vector2(0.05f, 0.22f), new Vector2(0.5f, 0.95f), -0.012f);
            var main = haze.main;
            main.startColor = new Color(1f, 1f, 1f, 0.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var growth = haze.sizeOverLifetime;
            growth.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1.5f));
            Fade(haze, 0.15f);
            var drift = haze.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            drift.y = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            drift.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);

            var marks = new Renderer[count];
            for (var i = 0; i < count; i++)
            {
                var mark = Quiet(Decoration(GameObject.CreatePrimitive(PrimitiveType.Quad)));
                mark.name = "Scorch Mark";
                mark.transform.SetParent(parent, false);
                marks[i] = mark.GetComponent<MeshRenderer>();
                marks[i].sharedMaterial = Mat("Scorch");
                mark.SetActive(false);
            }

            var so = new SerializedObject(parent.gameObject.AddComponent<YardAftermath>());
            Assign(so, "haze", haze);
            AssignAll(so, "marks", marks);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject CreatePyroEffect()
        {
            var item = new GameObject("PyroEffect");
            var ember = Mat("Ember");
            // White because the powder tints it at runtime.
            var spark = Mat("Spark");

            var fuseSparks = Particles("Fuse Sparks", item.transform, ember, 90, new Vector2(0.15f, 0.35f), new Vector2(0.5f, 1.5f),
                new Vector2(0.008f, 0.016f), 0.6f);
            var main = fuseSparks.main;
            main.loop = true;
            var emission = fuseSparks.emission;
            emission.rateOverTime = 90f;
            Stretch(fuseSparks);

            var burstSparks = Particles("Burst Sparks", item.transform, spark, 120, new Vector2(0.3f, 0.75f), new Vector2(1.6f, 2.8f),
                new Vector2(0.012f, 0.026f), 0.9f);
            Stretch(burstSparks);

            var falling = Particles("Falling Sparks", item.transform, spark, 60, new Vector2(0.8f, 1.5f), new Vector2(1.4f, 3.4f),
                new Vector2(0.014f, 0.024f), 0.75f);
            var upwards = falling.shape;
            upwards.shapeType = ParticleSystemShapeType.Cone;
            upwards.angle = 52f;
            upwards.radius = 0.02f;
            upwards.rotation = new Vector3(-90f, 0f, 0f);
            var trails = falling.trails;
            trails.enabled = true;
            trails.lifetime = 0.16f;
            trails.minVertexDistance = 0.03f;
            trails.dieWithParticles = false;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.8f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            falling.GetComponent<ParticleSystemRenderer>().trailMaterial = ember;

            var glow = Particles("Glow", item.transform, Mat("Glow"), 4, new Vector2(0.22f, 0.22f), Vector2.zero, Vector2.one, 0f);
            var halo = glow.main;
            halo.startColor = new Color(1f, 1f, 1f, 0.22f);
            Fade(glow, 0f);

            var fireball = Particles("Fireball", item.transform, spark, 4, new Vector2(0.12f, 0.12f), Vector2.zero, new Vector2(0.24f, 0.24f), 0f);
            Spheres(fireball);

            // Slightly negative gravity makes the puffs rise.
            var smoke = Particles("Smoke", item.transform, Mat("Smoke"), 40, new Vector2(0.9f, 1.6f), new Vector2(0.12f, 0.4f),
                new Vector2(0.2f, 0.4f), -0.04f);
            var growth = smoke.sizeOverLifetime;
            growth.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1.3f));
            var puff = smoke.main;
            puff.startColor = new Color(1f, 1f, 1f, 0.55f);
            Fade(smoke, 0.1f);

            var flash = Group("Flash", item.transform).gameObject.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.82f, 0.5f);
            flash.range = 8.5f;
            // Up in the air: right on the ground it would burn a white spot and leave the yard dark.
            flash.transform.localPosition = Vector3.up * 0.55f;
            flash.enabled = false;

            var so = new SerializedObject(item.AddComponent<PyroEffect>());
            Assign(so, "fuseSparks", fuseSparks);
            Assign(so, "burstSparks", burstSparks);
            Assign(so, "fallingSparks", falling);
            Assign(so, "glow", glow);
            Assign(so, "fireball", fireball);
            Assign(so, "smoke", smoke);
            Assign(so, "flash", flash);
            so.ApplyModifiedPropertiesWithoutUndo();
            return item;

            // A solid core inside the soft halo.
            static void Spheres(ParticleSystem system)
            {
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
                renderer.enableGPUInstancing = false;
            }
        }

        private static void Stretch(ParticleSystem system)
        {
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.03f;
            renderer.lengthScale = 1f;
        }

        // Nothing plays by itself: whoever owns the system decides when and how much to emit.
        private static ParticleSystem Particles(string name, Transform parent, Material material, int max, Vector2 lifetime, Vector2 speed,
            Vector2 size, float gravity)
        {
            var system = Group(name, parent).gameObject.AddComponent<ParticleSystem>();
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

        /// <param name="fullAt">Share of its life after which it starts to go. Until then it fades in.</param>
        private static void Fade(ParticleSystem system, float fullAt)
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, fullAt > 0f
                ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fullAt), new GradientAlphaKey(0f, 1f) }
                : new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            var color = system.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
        }

        private static DayNightCycleManager BuildDayNightCycle(Transform parent, params GameObject[] otherNightLights)
        {
            var config = LoadOrCreate<DayNightConfigSO>($"{Root}/Data/Config/DayNightConfig.asset");
            UseNewSkyIfOld(config);

            var light = Group("Sun and Moon", parent).gameObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            RenderSettings.sun = light;
            // A gradient lights the interior evenly without baking.
            RenderSettings.skybox = ArtMaterials.Sky();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // On from the start, or a build would leave its shaders out. The hour decides how much there is.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;

            var cycle = parent.gameObject.AddComponent<DayNightCycleManager>();
            var so = new SerializedObject(cycle);
            Assign(so, "config", config);
            Assign(so, "sunAndMoon", light);
            Assign(so, "dayVolume", GlobalVolume("Day Volume", parent, threshold: 1.1f, intensity: 0.2f, scatter: 0.5f));
            Assign(so, "nightVolume", GlobalVolume("Night Volume", parent, threshold: 0.8f, intensity: 1.5f, scatter: 0.6f));
            var lamps = new List<GameObject>
            {
                // Behind a corner of the test pad: it lights the pad without standing in the way.
                NightLamp("YardLantern", CreateYardLantern, parent, new Vector3(2.9f, 0f, -13.9f)),
                NightLamp("RoomLamp", CreateRoomLamp, parent, new Vector3(0f, 0f, 0.4f)),
                NightLamp("DeskLamp", CreateDeskLamp, parent, new Vector3(-2.2f, DeskTop, 2.27f)),
                // At the edge of the sidewalk, out of the way of whoever walks to the stand.
                NightLamp("StreetLamp", CreateStreetLamp, parent, new Vector3(-4.1f, SidewalkTop, 8.35f))
            };
            lamps.AddRange(otherNightLights);
            AssignAll(so, "nightLamps", lamps);
            so.ApplyModifiedPropertiesWithoutUndo();

            // So the scene looks in the Editor like it does when the game starts.
            cycle.ShowHour(config.StartHour);
            return cycle;
        }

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

            GradeIfMissing(profile, name.StartsWith("Day"));

            var volume = Group(name, parent).gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            return volume;
        }

        // Returns the part that is switched on at night.
        private static GameObject NightLamp(string prefab, System.Func<GameObject> create, Transform parent, Vector3 position)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(LoadOrCreatePrefab(prefab, create, "Shade"), parent);
            instance.transform.localPosition = position;
            return instance.transform.Find("Lamp").gameObject;
        }

        // +Z is the street, -Z the backyard. Ground level is y = 0.
        private static void BuildTerrain(Transform parent, GameTextSO texts)
        {
            Underneath(Box("Grass", parent, new Vector3(0f, -0.1f, 0f), new Vector3(30f, 0.2f, 44f), Mat("Grass")), 2);
            Box("Front Path", parent, new Vector3(1.55f, 0.01f, 5.3f), new Vector3(1.3f, 0.04f, 5.5f), Mat("Path"));
            Box("Sidewalk", parent, new Vector3(0f, 0.03f, 9.5f), new Vector3(30f, 0.1f, 3f), Mat("Sidewalk"));
            Box("Street", parent, new Vector3(0f, 0.005f, 14f), new Vector3(30f, 0.03f, 6f), Mat("Street"));
            Box("Test Pad", parent, new Vector3(0f, 0.01f, -11f), new Vector3(5f, 0.04f, 5f), Mat("Concrete"));

            // Solid for the player and for whatever is thrown; what is seen are the boards.
            Limit("Fence Left", parent, new Vector3(-10f, 0.8f, -10f), new Vector3(0.12f, 1.6f, 20f));
            Limit("Fence Right", parent, new Vector3(10f, 0.8f, -10f), new Vector3(0.12f, 1.6f, 20f));
            Limit("Fence Back", parent, new Vector3(0f, 0.8f, -20f), new Vector3(20f, 1.6f, 0.12f));
            DressStreet(Group("Street Details", parent));
            DressYard(Group("Yard Details", parent), texts);

            Limit("Limit Left", parent, new Vector3(-15f, 3f, 0f), new Vector3(0.5f, 6f, 44f));
            Limit("Limit Right", parent, new Vector3(15f, 3f, 0f), new Vector3(0.5f, 6f, 44f));
            Limit("Limit Back", parent, new Vector3(0f, 3f, -20.3f), new Vector3(30f, 6f, 0.5f));
            Limit("Limit Street", parent, new Vector3(0f, 3f, 17f), new Vector3(30f, 6f, 0.5f));
        }

        private static void BuildRoom(Transform parent, GameTextSO texts, DayNightCycleManager cycle)
        {
            var walls = Mat("Wall");
            var wood = Mat("Wood");

            Box("Floor", parent, new Vector3(0f, 0f, 0f), new Vector3(6f, 0.1f, 5f), Mat("Floor"));
            Box("Roof", parent, new Vector3(0f, WallHeight + 0.1f, 0f), new Vector3(6.6f, 0.2f, 5.6f), Mat("Trim"));
            // The left one belongs to the garage, which has its door in it.
            Box("Wall Right", parent, new Vector3(3f, WallHeight / 2f, 0f), new Vector3(WallThickness, WallHeight, 5f), walls);
            // The window sits over the desk so the future stand is visible while crafting.
            WallAlong("Wall Front", parent, alongX: true, 2.5f, -3f, 3f, WallHeight, walls,
                new Opening(-2.2f, -0.6f, 1.05f, 2.1f), new Opening(1f, 2.1f, 0f, 2.15f));
            WallAlong("Wall Back", parent, alongX: true, -2.5f, -3f, 3f, WallHeight, walls, new Opening(-2.1f, -1f, 0f, 2.15f));

            Box("Desk Top", parent, new Vector3(-1.4f, DeskTop - 0.03f, 2.02f), new Vector3(1.8f, 0.06f, 0.75f), wood);
            foreach (var x in new[] { -2.22f, -0.58f })
                Box("Desk Side", parent, new Vector3(x, (DeskTop - 0.01f) / 2f, 2.02f), new Vector3(0.06f, DeskTop - 0.07f, 0.7f), wood);

            BuildBed(Group("Bed", parent), texts, cycle);
            BuildResignation(parent, texts);
            DressRoom(Group("Room Details", parent));
            DressHouse(Group("House Details", parent));
        }

        private static void BuildBed(Transform bed, GameTextSO texts, DayNightCycleManager cycle)
        {
            Box("Frame", bed, new Vector3(2.15f, 0.2f, -1.35f), new Vector3(1.3f, 0.3f, 2.1f), Mat("Wood"));
            Box("Mattress", bed, new Vector3(2.15f, 0.44f, -1.35f), new Vector3(1.2f, 0.2f, 2f), Mat("Fabric"));
            Box("Pillow", bed, new Vector3(2.15f, 0.6f, -2.05f), new Vector3(0.8f, 0.14f, 0.4f), Mat("Paper"));
            Decoration(Box("Headboard", bed, new Vector3(2.15f, 0.55f, -2.4f), new Vector3(1.34f, 0.85f, 0.05f), Mat("DarkWood")));
            Decoration(Box("Blanket", bed, new Vector3(2.15f, 0.49f, -0.98f), new Vector3(1.25f, 0.15f, 1.33f), Mat("Blanket")));
            Decoration(Box("Fold", bed, new Vector3(2.15f, 0.555f, -1.6f), new Vector3(1.25f, 0.045f, 0.2f), Mat("Paper")));
            foreach (Transform piece in bed) piece.gameObject.layer = GameLayers.Interactable;

            var so = new SerializedObject(bed.gameObject.AddComponent<TimeSkipPoint>());
            Assign(so, "cycle", cycle);
            Assign(so, "texts", texts);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildResignation(Transform parent, GameTextSO texts)
        {
            var cardboard = Mat("Cardboard");
            var box = Group("Office Box", parent);
            box.localPosition = new Vector3(-0.15f, 0.05f, 2.1f);
            Box("Bottom", box, new Vector3(0f, 0.01f, 0f), new Vector3(0.5f, 0.02f, 0.35f), cardboard);
            Box("Front", box, new Vector3(0f, 0.15f, -0.17f), new Vector3(0.5f, 0.3f, 0.02f), cardboard);
            Box("Back", box, new Vector3(0f, 0.15f, 0.17f), new Vector3(0.5f, 0.3f, 0.02f), cardboard);
            Box("Left", box, new Vector3(-0.24f, 0.15f, 0f), new Vector3(0.02f, 0.3f, 0.35f), cardboard);
            Box("Right", box, new Vector3(0.24f, 0.15f, 0f), new Vector3(0.02f, 0.3f, 0.35f), cardboard);
            Box("Folder", box, new Vector3(-0.08f, 0.2f, 0.02f), new Vector3(0.04f, 0.32f, 0.26f), Mat("Fabric"));
            Box("Notebook", box, new Vector3(0.05f, 0.17f, 0f), new Vector3(0.05f, 0.28f, 0.22f), Mat("Roof"));

            var letter = Box("Resignation Letter", parent, new Vector3(-2f, DeskTop + 0.002f, 1.98f),
                new Vector3(0.21f, 0.004f, 0.29f), Mat("Paper"));
            letter.transform.localRotation = Quaternion.Euler(0f, -8f, 0f);

            WorldText("Letter Text", parent, new Vector3(-2f, DeskTop + 0.006f, 1.98f), -8f, new Vector2(0.19f, 0.26f),
                texts.ResignationLetter, 0.18f, new Color(0.17f, 0.19f, 0.28f));
        }

        private static List<RecipeGuideSO> BuildWorkshop(Transform parent, GameTextSO texts, GameSession session, TestZone testZone,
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
            });
            UseFirework(shell, "PennyCracker", () => CreatePennyCracker(texts));
            var separator = LoadOrCreate<SeparatorSO>($"{Root}/Data/Separators/PaperDisc.asset", so =>
            {
                so.FindProperty("id").stringValue = "separator";
                so.FindProperty("displayName").stringValue = "separador";
                so.FindProperty("value").intValue = 2;
                Assign(so, "requiredSkill", AssetDatabase.LoadAssetAtPath<SkillNodeSO>($"{Root}/Data/Skills/PennyCracker2.asset"));
            });
            if (shell.Separator == null) Set(shell, "separator", so => so.objectReferenceValue = separator);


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
            Decoration(Box("Visual", sheet.transform, Vector3.zero, sheetSize, Mat("CrackerPaper")));
            // A small pile, with the sheet to take on top.
            Seen("Cardboard Pile", parent, new Vector3(-1.62f, DeskTop + 0.0015f, supplyZ), new Vector3(0.125f, 0.004f, 0.105f), Mat("Cardboard"));
            Part(sheet, shell, texts, session, sounds, new Vector3(-1.62f, DeskTop, supplyZ), sheetSize.y);

            var jarSize = new Vector3(0.08f, 0.1f, 0.08f);
            var jar = CarryableBody("Powder Jar", parent, jarSize);
            Cylinder("Visual", jar.transform, Vector3.zero, jarSize, Quaternion.identity, Mat("Powder"));
            DressJar(jar.transform.Find("Visual"), jarSize, GameTextSO.Capitalize(powder.DisplayName));
            Part(jar, powder, texts, session, sounds, new Vector3(-1.4f, DeskTop, supplyZ), jarSize.y);

            var fuseSize = new Vector3(0.12f, 0.014f, 0.014f);
            var cord = CarryableBody("Fuse", parent, fuseSize);
            Cylinder("Visual", cord.transform, Vector3.zero, new Vector3(fuseSize.y, fuseSize.x, fuseSize.z),
                Quaternion.Euler(0f, 0f, 90f), Mat("Fuse"));
            Part(cord, fuse, texts, session, sounds, new Vector3(-1.18f, DeskTop, supplyZ), fuseSize.y);

            var stackSize = new Vector3(0.05f, 0.03f, 0.05f);
            var stack = CarryableBody("Separator", parent, stackSize);
            Cylinder("Visual", stack.transform, Vector3.zero, stackSize, Quaternion.identity, Mat("Paper"));
            Part(stack, separator, texts, session, sounds, new Vector3(-0.97f, DeskTop, supplyZ), stackSize.y);

            // What each pile is, right in front of it.
            foreach (var (component, x) in new (CraftComponentSO, float)[] { (shell, -1.62f), (powder, -1.4f), (fuse, -1.18f), (separator, -0.97f) })
                SupplyTag(parent, x, component, 0.19f);

            var station = BuildStation(parent, new Vector3(-1.4f, DeskTop, 1.84f), texts, session, testZone, shell, ShapeTube);
            BuildDiscardTray(parent, new Vector3(-1.71f, DeskTop, 1.84f), station, texts);
            BuildNotebook(parent, texts);
            return new List<RecipeGuideSO> { guide, doubleGuide };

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

        private static void SupplyTag(Transform parent, float x, CraftComponentSO component, float width)
        {
            var tag = Group("Supply Tag", parent);
            tag.localPosition = new Vector3(x, DeskTop + 0.014f, 2.15f);
            tag.localRotation = Quaternion.Euler(50f, 0f, 0f);
            Seen("Card", tag, Vector3.zero, new Vector3(width, 0.042f, 0.004f), Mat("Paper"));
            WorldText("Name", tag, new Vector3(0f, 0f, -0.0026f), Quaternion.identity, new Vector2(width - 0.002f, 0.04f),
                GameTextSO.Capitalize(component.DisplayName), 0.24f, Ink).fontStyle = FontStyles.Bold;
        }

        // Inside the visual, so it tips over with the jar. That one is stretched, which has to be undone for its children.
        private static void DressJar(Transform visual, Vector3 size, string label)
        {
            var details = Group("Details", visual);
            var stretch = visual.localScale;
            details.localScale = new Vector3(1f / stretch.x, 1f / stretch.y, 1f / stretch.z);
            Cylinder("Lid", details, new Vector3(0f, size.y / 2f + 0.005f, 0f), new Vector3(0.084f, 0.016f, 0.084f), Quaternion.identity, Mat("Brass"));
            Cylinder("Label", details, new Vector3(0f, -0.004f, 0f), new Vector3(0.0815f, 0.052f, 0.0815f), Quaternion.identity, Mat("Paper"));
            WorldText("Name", details, new Vector3(0f, -0.004f, -0.0415f), Quaternion.identity, new Vector2(0.064f, 0.05f), label, 0.13f, Ink);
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

        // For what stopped being true. Anything written by hand since then stays.
        private static void ReplaceStep(RecipeGuideSO guide, string old, string fresh)
        {
            var so = new SerializedObject(guide);
            var list = so.FindProperty("steps");
            for (var i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).stringValue == old) list.GetArrayElementAtIndex(i).stringValue = fresh;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>What a casing looks like on its station, step by step. Only one of the first four is seen at a time, and only what flies has the last.</summary>
        private sealed class StationShape
        {
            public Transform Flat, Open, Closed, Guided, Separator;
            public Renderer Powder;
            public GameObject[] Rings;
            public float MoundPerDose;
            // Those that grow with what goes in, the open one first.
            public FireworkShape[] Shapes = { };
            public float OutputSpacing = 0.07f;
            public int MaxOutputs = 6;
        }

        /// <param name="shape">Makes the pieces of its casing, standing on the point it is given.</param>
        private static AssemblyStation BuildStation(Transform parent, Vector3 position, GameTextSO texts, GameSession session, TestZone testZone,
            ShellSO casing, System.Func<Transform, StationShape> shape)
        {
            const float matTop = 0.012f;

            var root = Group("Assembly Station", parent);
            root.localPosition = position;
            Box("Mat", root, new Vector3(0f, matTop / 2f, 0f), new Vector3(0.3f, matTop, 0.26f), Mat("Mat"))
                .layer = GameLayers.Interactable;
            foreach (var side in new[] { -1f, 1f })
            {
                Quiet(Seen("Line", root, new Vector3(0f, matTop, side * 0.118f), new Vector3(0.276f, 0.001f, 0.003f), Mat("MatLine")));
                Quiet(Seen("Line", root, new Vector3(side * 0.138f, matTop, 0f), new Vector3(0.003f, 0.001f, 0.236f), Mat("MatLine")));
            }

            // Pivots sit on the mat, so punching the scale never lifts the work off it.
            var work = Group("Work", root);
            work.localPosition = new Vector3(0f, matTop, 0f);
            var pieces = shape(work);

            var pour = Group("Pour Point", root);
            pour.localPosition = new Vector3(0.07f, 0.19f, 0f);
            var output = Group("Output", root);
            output.localPosition = new Vector3(0.24f, 0f, 0f);

            var station = root.gameObject.AddComponent<AssemblyStation>();
            var so = new SerializedObject(station);
            Assign(so, "texts", texts);
            Assign(so, "session", session);
            Assign(so, "casing", casing);
            Assign(so, "testZone", testZone);
            Assign(so, "pourPoint", pour);
            Assign(so, "output", output);
            so.FindProperty("outputSpacing").floatValue = pieces.OutputSpacing;
            so.FindProperty("maxOutputs").intValue = pieces.MaxOutputs;
            so.ApplyModifiedPropertiesWithoutUndo();

            var view = new SerializedObject(root.gameObject.AddComponent<AssemblyStationView>());
            Assign(view, "station", station);
            Assign(view, "flat", pieces.Flat);
            Assign(view, "open", pieces.Open);
            Assign(view, "closed", pieces.Closed);
            Assign(view, "guided", pieces.Guided);
            Assign(view, "powder", pieces.Powder);
            Assign(view, "separator", pieces.Separator);
            AssignAll(view, "chamberRings", pieces.Rings);
            view.FindProperty("moundPerDose").floatValue = pieces.MoundPerDose;
            AssignAll(view, "shapes", pieces.Shapes);
            Assign(view, "pourPoint", pour);
            view.ApplyModifiedPropertiesWithoutUndo();
            return station;
        }

        // Lets the player aim at the piece itself, not only at the mat under it.
        private static void MakeAimable(Transform piece, Vector3 size)
        {
            piece.gameObject.layer = GameLayers.Interactable;
            var box = piece.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, size.y / 2f, 0f);
            box.size = size;
        }

        private static void BuildDiscardTray(Transform parent, Vector3 position, AssemblyStation station, GameTextSO texts)
        {
            var tray = Group("Discard Tray", parent);
            tray.localPosition = position;
            var metal = Mat("Tray");
            Box("Base", tray, new Vector3(0f, 0.005f, 0f), new Vector3(0.16f, 0.01f, 0.2f), metal).layer = GameLayers.Interactable;
            foreach (var side in new[] { -1f, 1f })
            {
                Decoration(Box("Rim", tray, new Vector3(side * 0.077f, 0.014f, 0f), new Vector3(0.006f, 0.028f, 0.2f), metal));
                Decoration(Box("Rim", tray, new Vector3(0f, 0.014f, side * 0.097f), new Vector3(0.16f, 0.028f, 0.006f), metal));
            }

            WorldText("Label", tray, tray.position + Vector3.up * 0.012f, tray.eulerAngles.y, new Vector2(0.15f, 0.05f),
                texts.DiscardTrayLabel, 0.24f, new Color(0.13f, 0.12f, 0.12f));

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
            Decoration(Box("Pages", notebook, new Vector3(0.003f, 0.01f, 0f), new Vector3(0.164f, 0.014f, 0.214f), Mat("Paper")));
            Box("Cover", notebook, new Vector3(0f, 0.01f, 0f), new Vector3(0.16f, 0.02f, 0.22f), Mat("Fabric"))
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
            var mat = Decoration(Box("Doormat", point, new Vector3(0.2f, -0.09f, 0.5f), new Vector3(0.9f, 0.02f, 1.5f), Mat("Mat")));
            mat.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var delivery = point.gameObject.AddComponent<DeliveryPoint>();
            var so = new SerializedObject(delivery);
            Assign(so, "boxPrefab", LoadOrCreatePrefab("SupplyBox", () => CreateSupplyBox(texts), "Visual/Flap").GetComponent<SupplyBox>());
            so.ApplyModifiedPropertiesWithoutUndo();
            return delivery;
        }

        private static GameObject CreateSupplyBox(GameTextSO texts)
        {
            var size = new Vector3(0.26f, 0.18f, 0.2f);
            var ink = new Color(0.17f, 0.19f, 0.28f);
            var item = CarryableBody("SupplyBox", null, size);
            var visual = Group("Visual", item.transform);
            Decoration(Box("Cardboard", visual, Vector3.zero, size, Mat("Cardboard")));
            Seen("Tape", visual, Vector3.zero, new Vector3(size.x + 0.002f, size.y + 0.002f, 0.04f), Mat("Tape"));
            // Where the two halves of the lid meet, and the holes to carry it by.
            Seen("Flap", visual, new Vector3(0f, size.y / 2f, 0f), new Vector3(size.x - 0.006f, 0.0035f, 0.003f), Mat("DarkWood"));
            foreach (var side in new[] { -1f, 1f })
                Seen("Handle", visual, new Vector3(side * size.x / 2f, 0.045f, 0.055f), new Vector3(0.003f, 0.02f, 0.05f), Mat("DarkWood"));
            Seen("Front Stripe", visual, new Vector3(0f, 0.052f, -size.z / 2f - 0.001f), new Vector3(0.22f, 0.016f, 0.004f), Mat("ShirtRed"));

            // One on the side facing whoever carries it, one on top for when it is on the floor.
            Decoration(Box("Front Sticker", visual, new Vector3(0f, 0f, -size.z / 2f), new Vector3(0.22f, 0.12f, 0.004f), Mat("Paper")));
            Decoration(Box("Top Sticker", visual, new Vector3(0f, size.y / 2f, 0f), new Vector3(0.22f, 0.006f, 0.14f), Mat("Paper")));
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
            // Not in the emergency pack: nobody gets stuck for the lack of any of these.
            var otherPacks = new[]
            {
                Pack("SeparatorPack", "Bolsa de separadores", Load<SeparatorSO>("Separators/PaperDisc"), 10, 5),
                Pack("CapsulePack", "Cápsulas plásticas", Load<ShellSO>("Shells/PlasticCapsule"), 10, 40),
                Pack("RedPigmentPack", "Pigmento rojo", Load<ChemicalSO>("Chemicals/PigmentRed"), 10, 15),
                Pack("GreenPigmentPack", "Pigmento verde", Load<ChemicalSO>("Chemicals/PigmentGreen"), 10, 15),
                Pack("BluePigmentPack", "Pigmento azul", Load<ChemicalSO>("Chemicals/PigmentBlue"), 10, 15),
                Pack("RocketTubePack", "Tubos de vuelo", Load<ShellSO>("Shells/RocketTube"), 10, 120),
                Pack("GuideStickPack", "Varillas guía", Load<GuideStickSO>("Sticks/GuideStick"), 10, 15),
                Pack("WhistleMixPack", "Aditivo de silbido", Load<ChemicalSO>("Chemicals/WhistleMix"), 10, 60),
                Pack("FountainConePack", "Conos de volcán", Load<ShellSO>("Shells/FountainCone"), 10, 80)
            };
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
            foreach (var pack in otherPacks.Except(config.Packs).ToArray())
                Set(config, "packs", list =>
                {
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = pack;
                });

            const float deskTop = 0.74f;
            var wood = Mat("Wood");
            var dark = Mat("Powder");
            desk.localPosition = new Vector3(-2.65f, 0.05f, -0.35f);
            Box("Top", desk, new Vector3(0f, deskTop - 0.02f, 0f), new Vector3(0.5f, 0.04f, 0.9f), wood);
            foreach (var z in new[] { -0.42f, 0.42f })
                Box("Side", desk, new Vector3(0f, (deskTop - 0.04f) / 2f, z), new Vector3(0.46f, deskTop - 0.04f, 0.05f), wood);

            var computer = Group("Computer", desk);
            computer.localPosition = new Vector3(0f, deskTop, 0f);
            Box("Base", computer, new Vector3(-0.1f, 0.01f, 0f), new Vector3(0.16f, 0.02f, 0.24f), dark);
            Box("Neck", computer, new Vector3(-0.13f, 0.08f, 0f), new Vector3(0.03f, 0.14f, 0.05f), dark);
            Box("Monitor", computer, new Vector3(-0.1f, 0.3f, 0f), new Vector3(0.04f, 0.34f, 0.56f), dark);
            Quiet(Seen("Screen", computer, new Vector3(-0.078f, 0.3f, 0f), new Vector3(0.004f, 0.3f, 0.52f), Mat("ScreenGlow")));
            // A page of the shop: its bar on top and a few products.
            Quiet(Seen("Bar", computer, new Vector3(-0.0755f, 0.435f, 0f), new Vector3(0.002f, 0.02f, 0.5f), Mat("ScreenLine")));
            for (var i = 0; i < 4; i++)
                Quiet(Seen("Product", computer, new Vector3(-0.0755f, 0.205f, (i - 1.5f) * 0.12f), new Vector3(0.002f, 0.065f, 0.09f), Mat(i % 2 == 0 ? "ScreenLine" : "Petals")));
            Seen("Tower", computer, new Vector3(-0.08f, 0.17f, 0.36f), new Vector3(0.3f, 0.34f, 0.13f), dark);
            Quiet(Seen("Power Light", computer, new Vector3(0.071f, 0.29f, 0.36f), new Vector3(0.004f, 0.01f, 0.03f), Mat("ScreenLine")));
            Seen("Mouse Pad", computer, new Vector3(0.1f, 0.001f, 0.26f), new Vector3(0.18f, 0.003f, 0.15f), Mat("Mat"));
            for (var i = 0; i < 4; i++)
                Quiet(Seen("Key Row", computer, new Vector3(0.056f + i * 0.029f, 0.021f, 0f), new Vector3(0.022f, 0.004f, 0.33f), Mat("Powder")));
            Box("Keyboard", computer, new Vector3(0.1f, 0.01f, 0f), new Vector3(0.13f, 0.02f, 0.36f), Mat("Tray"));
            Box("Mouse", computer, new Vector3(0.1f, 0.012f, 0.26f), new Vector3(0.09f, 0.024f, 0.055f), Mat("Tray"));
            foreach (Transform piece in computer) piece.gameObject.layer = GameLayers.Interactable;
            WorldText("Screen Text", computer, new Vector3(-0.074f, 0.3f, 0f), Quaternion.Euler(0f, -90f, 0f),
                new Vector2(0.5f, 0.12f), texts.ShopTitle, 0.6f, Color.white);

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

            static T Load<T>(string file) where T : CraftComponentSO => AssetDatabase.LoadAssetAtPath<T>($"{Root}/Data/{file}.asset");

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
            DeliveryPoint delivery, LaunchStand launchStand, Transform root, MakerAgent maker, LogisticsAgent logistics, GarageDoor garageDoor)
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
            AssignAll(so, "stations", new[] { "Workshop", "Garage" }.SelectMany(group => root.Find(group).GetComponentsInChildren<AssemblyStation>(true)).ToArray());
            Assign(so, "launchStand", launchStand);
            Assign(so, "shelves", root.GetComponentInChildren<StandShelves>());
            Assign(so, "player", root.GetComponentInChildren<PlayerInteractor>());
            Assign(so, "maker", maker);
            Assign(so, "logistics", logistics);
            Assign(so, "garageDoor", garageDoor);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // In front of the desk window, with the seller on the house side and the customer on the street side.
        private static void BuildStand(Transform stand, Transform root, Transform nightLights, GameTextSO texts, GameSession session, AudioService sounds)
        {
            var config = LoadOrCreate<StandConfigSO>($"{Root}/Data/Config/StandConfig.asset");
            var wood = Mat("Wood");

            stand.localPosition = new Vector3(-1.4f, SidewalkTop, 8.5f);
            Box("Counter", stand, new Vector3(0f, 0.43f, 0f), new Vector3(1.8f, 0.86f, 0.55f), Mat("Roof"))
                .layer = GameLayers.Interactable;
            Box("Counter Top", stand, new Vector3(0f, 0.885f, 0f), new Vector3(1.95f, 0.05f, 0.65f), wood)
                .layer = GameLayers.Interactable;
            foreach (var x in new[] { -0.9f, 0.9f })
                Box("Post", stand, new Vector3(x, 1.55f, 0f), new Vector3(0.06f, 1.3f, 0.06f), wood);
            // Striped like a market stall, and sloping towards the street.
            var awning = Group("Awning", stand);
            awning.localPosition = new Vector3(0f, 2.24f, 0f);
            awning.localRotation = Quaternion.Euler(9f, 0f, 0f);
            for (var i = 0; i < 7; i++)
            {
                var stripe = Mat(i % 2 == 0 ? "ShirtRed" : "Paper");
                Box("Stripe", awning, new Vector3((i - 3) * 0.31f, 0f, 0f), new Vector3(0.31f, 0.05f, 1.24f), stripe);
                foreach (var side in new[] { -1f, 1f })
                {
                    Seen("Valance", awning, new Vector3((i - 3) * 0.31f, -0.07f, side * 0.61f), new Vector3(0.31f, 0.14f, 0.025f), stripe);
                    Cylinder("Scallop", awning, new Vector3((i - 3) * 0.31f, -0.14f, side * 0.61f), new Vector3(0.305f, 0.024f, 0.16f), Quaternion.Euler(90f, 0f, 0f), stripe);
                }
            }

            DressStand(Group("Stand Details", stand), stand, nightLights, texts);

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
            const float width = 0.9f, depth = 0.34f, board = 0.03f, crown = 1.555f;
            // Room for the tallest rocket that can be sold, and for the marker over it.
            var heights = new[] { 0.4f, 0.98f };
            var wood = Mat("Wood");

            var shelves = new StandShelf[2];
            for (var s = 0; s < shelves.Length; s++)
            {
                var shelf = Group($"Shelf {s + 1}", parent);
                shelf.localPosition = new Vector3(s == 0 ? -1.6f : 1.6f, 0f, 0f);
                foreach (var x in new[] { -0.5f, 0.5f })
                foreach (var z in new[] { -0.5f, 0.5f })
                    Box("Post", shelf, new Vector3(x * width, crown / 2f, z * depth), new Vector3(0.045f, crown, 0.045f), wood).layer = GameLayers.Interactable;

                var spots = new List<Transform>();
                foreach (var height in heights)
                {
                    Box("Board", shelf, new Vector3(0f, height - board / 2f, 0f), new Vector3(width, board, depth), wood).layer = GameLayers.Interactable;
                    foreach (var side in new[] { -1f, 1f })
                        Seen("Price Strip", shelf, new Vector3(0f, height - board / 2f, side * (depth / 2f + 0.003f)), new Vector3(width - 0.06f, 0.034f, 0.008f), Mat("Paper"));
                    for (var column = 0; column < columns; column++)
                    {
                        var spot = Group($"Spot {spots.Count + 1}", shelf);
                        spot.localPosition = new Vector3((column - 1) * 0.28f, height, 0f);
                        spots.Add(spot);
                    }
                }

                // A crown in the colours of the awning, so it reads as part of the stand.
                for (var i = 0; i < 5; i++)
                    Seen("Crown", shelf, new Vector3((i - 2) * 0.19f, crown, 0f), new Vector3(0.19f, 0.05f, depth + 0.08f), Mat(i % 2 == 0 ? "ShirtRed" : "Paper"));

                shelves[s] = shelf.gameObject.AddComponent<StandShelf>();
                var shelfSo = new SerializedObject(shelves[s]);
                Assign(shelfSo, "texts", texts);
                Assign(shelfSo, "session", session);
                AssignAll(shelfSo, "spots", spots);
                shelfSo.ApplyModifiedPropertiesWithoutUndo();
                shelf.gameObject.SetActive(false);
            }

            var marker = Group("Reserved Marker", parent);
            var gem = Decoration(Box("Gem", marker, Vector3.zero, Vector3.one * 0.03f, Mat("Flame")));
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
            var seller3d = BuildFigure(body, figure, "ShirtCream", "Denim", "HairBrown", "Skin");
            // The apron and the cap say who works here.
            Apron(figure, "Apron", "Trim");
            Cap(seller3d.Head, "Apron");
            Turned("Bow Tie", figure, new Vector3(0f, 1.385f, 0.092f), ArtMeshes.Frustum(new Vector3(0.09f, 0.045f, 0.02f), new Vector2(0.09f, 0.02f)), "StandRed");
            var arm = seller3d.Arms[1];

            var bar = Group("Service Bar", seller);
            bar.localPosition = new Vector3(0.5f, 1.3f, 0.72f);
            var back = Decoration(Box("Back", bar, Vector3.zero, new Vector3(0.5f, 0.05f, 0.01f), Mat("Powder")));
            var fill = Group("Fill", bar);
            fill.localPosition = new Vector3(-0.24f, 0f, 0f);
            // Thicker than the back, so it is seen from both sides.
            var level = Decoration(Box("Level", fill, new Vector3(0.24f, 0f, 0f), new Vector3(0.48f, 0.034f, 0.016f),
                Mat("Flame")));
            foreach (var piece in new[] { back, level }) piece.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var so = new SerializedObject(seller.gameObject.AddComponent<SellerAgent>());
            Assign(so, "session", session);
            Assign(so, "stand", stand);
            Assign(so, "config", config);
            Assign(so, "texts", texts);
            Assign(so, "body", body.gameObject);
            Assign(so, "figure", figure);
            Assign(so, "arm", arm);
            Assign(so, "head", seller3d.Head);
            Assign(so, "progressBar", bar.gameObject);
            Assign(so, "progressFill", fill);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Renderer Ball(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var ball = Decoration(GameObject.CreatePrimitive(PrimitiveType.Sphere)).transform;
            ball.name = name;
            ball.SetParent(parent, false);
            ball.localPosition = position;
            ball.localScale = size;
            var renderer = ball.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        private static void BuildPedestrian(Transform pedestrian, Transform root, StandController stand, StandConfigSO config)
        {
            pedestrian.gameObject.layer = GameLayers.Npc;
            var body = Group("Body", pedestrian);
            var visual = Group("Figure", body);
            var figure = BuildFigure(body, visual, "Fabric", "Denim", "HairBrown", "Skin", style: null);
            var styles = new List<GameObject>();
            foreach (var style in new[] { HairStyle.Short, HairStyle.Long, HairStyle.Bun, HairStyle.Curly })
            {
                styles.Add(Hair(figure.Head, style, "HairBrown"));
                figure.Hair.AddRange(styles[^1].GetComponentsInChildren<Renderer>());
            }

            var cap = Cap(figure.Head, "ShirtNavy");
            // Only the sides show under a cap.
            styles.Add(cap);
            figure.Hair.Add(HairBack(cap.transform, false, "HairBrown"));
            var jacket = Vest(visual, "ShirtNavy", isReflective: false);
            var scarf = Scarf(visual, "ShirtRed");
            var backpack = Backpack(visual, "ShirtTeal");
            var bag = ShoulderBag(visual, "ShirtMustard");
            var accents = new List<Renderer> { cap.transform.Find("Crown").GetComponent<Renderer>(), cap.transform.Find("Visor").GetComponent<Renderer>() };
            foreach (var piece in new[] { jacket, scarf }) accents.AddRange(piece.GetComponentsInChildren<Renderer>());
            foreach (var name in new[] { "Bag", "Pocket" }) accents.Add(backpack.transform.Find(name).GetComponent<Renderer>());
            accents.Add(bag.transform.Find("Bag").GetComponent<Renderer>());

            var walk = new SerializedObject(body.gameObject.AddComponent<FigureWalk>());
            Assign(walk, "figure", visual);
            AssignAll(walk, "legs", figure.Legs);
            AssignAll(walk, "arms", figure.Arms);
            walk.ApplyModifiedPropertiesWithoutUndo();

            var look = body.gameObject.AddComponent<FigureLook>();
            var clothes = new SerializedObject(look);
            var outfits = new (List<Renderer> Renderers, string[] Options)[]
            {
                (figure.Shirt, new[] { "Fabric", "ShirtRed", "ShirtMint", "ShirtPlum", "ShirtMustard", "ShirtPink", "ShirtCream", "ShirtTeal" }),
                (figure.Trousers, new[] { "Denim", "Khaki", "Powder", "Olive" }),
                (figure.Hair, new[] { "HairBrown", "HairBlack", "HairBlond", "HairRed", "HairGrey" }),
                (figure.Skin, new[] { "Skin", "SkinTan", "SkinDark", "SkinLight" }),
                (figure.Shoes, new[] { "Shoes", "Trim", "Leather", "ShirtRed" }),
                (accents, new[] { "ShirtNavy", "ShirtTeal", "StandRed", "ShirtMustard", "Olive" })
            };
            clothes.FindProperty("parts").arraySize = outfits.Length;
            for (var i = 0; i < outfits.Length; i++)
            {
                AssignAll(clothes, $"parts.Array.data[{i}].renderers", outfits[i].Renderers);
                AssignAll(clothes, $"parts.Array.data[{i}].options", outfits[i].Options.Select(Mat).ToArray());
            }

            // One of each group, or none.
            var extras = new (float Chance, GameObject[] Options)[]
            {
                (1f, styles.ToArray()), (0.55f, new[] { backpack, bag }), (0.45f, new[] { jacket, scarf }), (0.3f, new[] { Glasses(figure.Head) })
            };
            clothes.FindProperty("extras").arraySize = extras.Length;
            for (var i = 0; i < extras.Length; i++)
            {
                clothes.FindProperty($"extras.Array.data[{i}].chance").floatValue = extras[i].Chance;
                AssignAll(clothes, $"extras.Array.data[{i}].options", extras[i].Options);
            }

            clothes.ApplyModifiedPropertiesWithoutUndo();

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
            Assign(so, "look", look);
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

        private static CharacterController BuildPlayer(Transform root, GameTextSO texts, GameSession session, AudioService sounds)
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
            cameraObject.AddComponent<MasterLimiter>();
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
            Assign(interactor, "sounds", sounds);
            Assign(interactor, "viewOrigin", cameraObject.transform);
            AssignAll(interactor, "holdAnchors", anchors);
            Assign(interactor, "texts", texts);
            interactor.ApplyModifiedPropertiesWithoutUndo();
            return controller;
        }

        // Beside the item in hand, with the flame reaching its fuse.
        private static Lighter BuildLighter(Transform view, AudioService sounds)
        {
            var root = Group("Lighter", view);
            root.localPosition = new Vector3(0.178f, -0.112f, 0.435f);
            root.localRotation = Quaternion.Euler(0f, 0f, -30f);
            var visual = Group("Visual", root);
            var metal = Mat("Tray");
            Decoration(Box("Body", visual, new Vector3(0f, -0.02f, 0f), new Vector3(0.026f, 0.04f, 0.013f), Mat("Roof")));
            Decoration(Box("Chimney", visual, new Vector3(-0.003f, 0.005f, 0f), new Vector3(0.014f, 0.01f, 0.01f), metal));
            var wheel = Group("Wheel", visual);
            wheel.localPosition = new Vector3(0.008f, 0.004f, 0f);
            Cylinder("Rim", wheel, Vector3.zero, new Vector3(0.009f, 0.007f, 0.009f), Quaternion.Euler(0f, 0f, 90f), Mat("Powder"));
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
            flame.GetComponent<MeshRenderer>().sharedMaterial = Mat("Flame");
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

        // Drawn together, in far fewer calls. Shelves, people and texts are left out because they change during the game.
        private static void MarkFixed(Transform group)
        {
            foreach (var piece in group.GetComponentsInChildren<MeshRenderer>(true))
                if (!piece.GetComponent<TMP_Text>() && !piece.GetComponentInParent<StandShelves>(true) && !piece.GetComponentInParent<SellerAgent>(true))
                    GameObjectUtility.SetStaticEditorFlags(piece.gameObject, StaticEditorFlags.BatchingStatic);
        }

        // Large grounds are drawn after what covers them, from top to bottom. By distance they would go first,
        // and most of what they paint would be painted over.
        private static GameObject Underneath(GameObject ground, int depth)
        {
            ground.GetComponent<MeshRenderer>().sortingOrder = depth;
            return ground;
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

        /// <param name="alongX">Whether it runs along X, at a given Z, or the other way around.</param>
        /// <param name="at">Where it is on the other axis.</param>
        private static void WallAlong(string name, Transform parent, bool alongX, float at, float from, float to, float height, Material material,
            params Opening[] openings)
        {
            var wall = Group(name, parent);
            var start = from;
            foreach (var opening in openings.OrderBy(o => o.From))
            {
                Piece(start, opening.From, 0f, height);
                Piece(opening.From, opening.To, 0f, opening.Bottom);
                Piece(opening.From, opening.To, opening.Top, height);
                start = opening.To;
            }

            Piece(start, to, 0f, height);

            void Piece(float begin, float end, float bottom, float top)
            {
                if (end - begin < 0.01f || top - bottom < 0.01f) return;
                var (middle, length) = ((begin + end) / 2f, end - begin);
                var size = new Vector3(alongX ? length : WallThickness, top - bottom, alongX ? WallThickness : length);
                Box("Piece", wall, new Vector3(alongX ? middle : at, (bottom + top) / 2f, alongX ? at : middle), size, material)
                    .GetComponent<MeshFilter>().sharedMesh = ArtMeshes.Box(size, isSharp: true);
            }
        }

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            // At its real size, so its edges and its texture do not stretch. Nobody can tell on the smallest pieces.
            if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > SmallPiece)
            {
                box.GetComponent<MeshFilter>().sharedMesh = ArtMeshes.Box(size);
                box.GetComponent<BoxCollider>().size = size;
            }
            else box.transform.localScale = size;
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

        private static Material Mat(string name) => ArtMaterials.Get(name);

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
        /// <param name="newestPart">A child that only the current version has. Without it, the prefab is made again.</param>
        private static GameObject LoadOrCreatePrefab(string name, System.Func<GameObject> create, string newestPart = null)
        {
            var path = $"{Root}/Prefabs/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && (newestPart == null || existing.transform.Find(newestPart) != null)) return existing;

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
