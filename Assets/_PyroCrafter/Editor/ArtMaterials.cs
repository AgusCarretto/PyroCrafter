using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// What every material looks like, in one table. A look is written once per version and marked on the material,
    /// so whatever is tuned by hand afterwards survives a rebuild.
    /// </summary>
    [NoAutoStaticsCleanup] // Only a table that never changes.
    internal static class ArtMaterials
    {
        private const string Folder = "Assets/_PyroCrafter/Art/Materials";
        private const string VersionTag = "PyroLook";
        private const string Version = "1";

        private const string Lit = "Universal Render Pipeline/Lit";
        private const string Unlit = "Universal Render Pipeline/Unlit";
        private const string Particle = "Universal Render Pipeline/Particles/Unlit";

        private enum Blend { Opaque, Alpha, Additive }

        private sealed class Look
        {
            public readonly string Hex;
            public string Shader = Lit;
            /// <summary>Above 1 it shines enough for the bloom to notice.</summary>
            public float Glow = 1f;
            public float Smoothness = 0.12f;
            public float Metallic;
            public string Surface;
            /// <summary>Metres that one repetition of the texture covers.</summary>
            public float Tile = 1f;
            public float Relief = 1f;
            public Blend Blend = Blend.Opaque;
            public float Alpha = 1f;
            /// <summary>Shines a little by itself, and more when a script asks for it.</summary>
            public bool IsLamp;
            public bool IsSoft;
            public bool IsRagged;

            public Look(string hex) => Hex = hex;
        }

        private static readonly Dictionary<string, Look> Looks = new()
        {
            // The house
            ["Wall"] = new Look("#F6DDB8") { Surface = "Plaster", Tile = 2f, Relief = 0.5f, Smoothness = 0.08f },
            ["Ceiling"] = new Look("#FBF6EC") { Surface = "Plaster", Tile = 2f, Relief = 0.4f, Smoothness = 0.05f },
            ["Trim"] = new Look("#FFF9EE") { Smoothness = 0.38f },
            ["Floor"] = new Look("#D79A66") { Surface = "Planks", Tile = 1f, Relief = 0.8f, Smoothness = 0.36f },
            ["Roof"] = new Look("#D8614A") { Surface = "Shingles", Tile = 1.1f, Relief = 1.2f, Smoothness = 0.15f },
            ["Door"] = new Look("#3E8E86") { Surface = "WoodGrain", Tile = 0.8f, Relief = 0.4f, Smoothness = 0.32f },
            ["Glass"] = new Look("#CFE8F2") { Smoothness = 0.92f, Blend = Blend.Alpha, Alpha = 0.16f },
            ["Wood"] = new Look("#B97C4E") { Surface = "WoodGrain", Tile = 0.7f, Relief = 0.6f, Smoothness = 0.3f },
            ["DarkWood"] = new Look("#7A4B30") { Surface = "WoodGrain", Tile = 0.7f, Relief = 0.6f, Smoothness = 0.34f },
            ["Fabric"] = new Look("#5C8FDB") { Surface = "Fabric", Tile = 0.35f, Relief = 0.7f, Smoothness = 0.04f },
            ["Blanket"] = new Look("#E08A4B") { Surface = "Fabric", Tile = 0.45f, Relief = 0.8f, Smoothness = 0.04f },
            ["Rug"] = new Look("#B9504A") { Surface = "Fabric", Tile = 0.6f, Relief = 1.2f, Smoothness = 0.03f },

            // The garage
            ["Siding"] = new Look("#EFE6D2") { Surface = "Siding", Tile = 1.2f, Relief = 1f, Smoothness = 0.12f },
            ["GarageFloor"] = new Look("#A9A8A6") { Surface = "Concrete", Tile = 1.8f, Relief = 0.7f, Smoothness = 0.34f },
            ["RollDoor"] = new Look("#8FB2BE") { Metallic = 0.15f, Smoothness = 0.36f },
            ["Pegboard"] = new Look("#C9A678") { Surface = "Pegboard", Tile = 0.3f, Relief = 0.8f, Smoothness = 0.12f },
            ["Canvas"] = new Look("#6E93A8") { Surface = "Fabric", Tile = 0.5f, Relief = 0.6f, Smoothness = 0.08f },
            ["LightRed"] = new Look("#FF4A3A") { Shader = Unlit, Glow = 2.2f },
            ["LightGreen"] = new Look("#4BFF7A") { Shader = Unlit, Glow = 1.8f },

            // The street and the garden
            ["Grass"] = new Look("#8ABF6A") { Surface = "Grass", Tile = 1.6f, Relief = 0.8f, Smoothness = 0.05f },
            ["Path"] = new Look("#DCCBA8") { Surface = "Tiles", Tile = 0.9f, Smoothness = 0.12f },
            ["Sidewalk"] = new Look("#D3D3D0") { Surface = "Tiles", Tile = 1.5f, Smoothness = 0.14f },
            ["Curb"] = new Look("#B9BAB9") { Surface = "Concrete", Tile = 1f, Smoothness = 0.12f },
            ["Street"] = new Look("#6A6D78") { Surface = "Asphalt", Tile = 1.4f, Relief = 1.1f, Smoothness = 0.2f },
            ["RoadPaint"] = new Look("#F4F0E2") { Smoothness = 0.2f },
            ["Dirt"] = new Look("#C2996A") { Surface = "Dirt", Tile = 1.6f, Relief = 0.35f, Smoothness = 0.05f },
            ["Concrete"] = new Look("#C9C6BF") { Surface = "Concrete", Tile = 1.4f, Smoothness = 0.12f },
            ["Fence"] = new Look("#EFE7D6") { Surface = "WoodGrain", Tile = 0.8f, Relief = 0.6f, Smoothness = 0.16f },
            ["Leaves"] = new Look("#5FA24A") { Surface = "Grass", Tile = 0.5f, Relief = 1.4f, Smoothness = 0.06f },
            ["LeavesLight"] = new Look("#8DBB55") { Surface = "Grass", Tile = 0.5f, Relief = 1.4f, Smoothness = 0.06f },
            ["Terracotta"] = new Look("#C9704A") { Surface = "Concrete", Tile = 0.6f, Smoothness = 0.1f },
            ["Petals"] = new Look("#F2B33D") { Smoothness = 0.1f },
            ["WarningPaint"] = new Look("#F2A93B") { Smoothness = 0.25f },
            ["NeighborBlue"] = new Look("#9FC3D6") { Surface = "Plaster", Tile = 2f, Relief = 0.5f },
            ["NeighborPink"] = new Look("#E7B2A0") { Surface = "Plaster", Tile = 2f, Relief = 0.5f },
            ["NeighborGreen"] = new Look("#B9CFA0") { Surface = "Plaster", Tile = 2f, Relief = 0.5f },
            ["NeighborCream"] = new Look("#EBD9B4") { Surface = "Plaster", Tile = 2f, Relief = 0.5f },
            ["NeighborWhite"] = new Look("#EDE9E0") { Surface = "Siding", Tile = 1.4f, Relief = 0.8f },
            ["NeighborBrick"] = new Look("#C98263") { Surface = "Bricks", Tile = 1f, Relief = 0.9f, Smoothness = 0.1f },
            ["RoofBrown"] = new Look("#9A6A52") { Surface = "Shingles", Tile = 1.1f, Relief = 1.2f, Smoothness = 0.15f },
            ["Hills"] = new Look("#7F9F86") { Smoothness = 0f },
            ["CarRed"] = new Look("#C9483E") { Smoothness = 0.72f },
            ["CarBlue"] = new Look("#5B86A8") { Smoothness = 0.72f },
            ["LampPool"] = new Look("#FFB060") { Shader = Particle, Blend = Blend.Additive, IsSoft = true, Alpha = 0.42f },
            ["RoofDark"] = new Look("#6B5B63") { Surface = "Shingles", Tile = 1.1f, Relief = 1.2f, Smoothness = 0.15f },
            ["WindowDark"] = new Look("#4E6474") { Smoothness = 0.85f },
            ["WindowLit"] = new Look("#FFC46B") { Shader = Unlit, Glow = 1.6f },

            // Metals and things
            ["Tray"] = new Look("#7C8594") { Metallic = 0.35f, Smoothness = 0.35f },
            ["DarkMetal"] = new Look("#4A505C") { Metallic = 0.6f, Smoothness = 0.45f },
            ["Brass"] = new Look("#D9A548") { Metallic = 0.85f, Smoothness = 0.6f },
            ["Powder"] = new Look("#3B3E4A") { Smoothness = 0.28f },
            ["Plastic"] = new Look("#E3E1DA") { Smoothness = 0.45f },
            ["Mat"] = new Look("#2F7C78") { Surface = "Fabric", Tile = 0.25f, Relief = 0.4f, Smoothness = 0.12f },
            ["MatLine"] = new Look("#8FD0C4") { Smoothness = 0.12f },
            ["Paper"] = new Look("#FBF7EC") { Smoothness = 0.1f },
            ["Cardboard"] = new Look("#CFA06A") { Surface = "Cardboard", Tile = 0.4f, Relief = 0.6f, Smoothness = 0.08f },
            ["Tape"] = new Look("#E9D7A8") { Smoothness = 0.5f },
            ["Tube"] = new Look("#E6483E") { Smoothness = 0.3f },
            ["Fuse"] = new Look("#62C46E") { Smoothness = 0.12f },
            ["ScreenGlow"] = new Look("#3FA7A0") { Shader = Unlit, Glow = 1.25f },
            ["ScreenLine"] = new Look("#D8FFF4") { Shader = Unlit, Glow = 1.2f },
            ["JarRed"] = new Look("#D8574C") { Smoothness = 0.7f },
            ["JarBlue"] = new Look("#4F86C9") { Smoothness = 0.7f },
            ["JarGreen"] = new Look("#55B567") { Smoothness = 0.7f },
            ["Capsule"] = new Look("#5A66B4") { Smoothness = 0.75f },
            ["JarGold"] = new Look("#E3B04A") { Smoothness = 0.7f },

            // The fireworks. Those with a print go around once.
            ["CrackerPaper"] = new Look("#E2463B") { Surface = "PaperWrap", Relief = 0.7f, Smoothness = 0.24f },
            ["KraftFold"] = new Look("#D3A772") { Surface = "Crimp", Relief = 1.2f, Smoothness = 0.08f },
            ["PrintCream"] = new Look("#FBF1DC") { Surface = "BandPrint", Relief = 0.2f, Smoothness = 0.3f },
            ["PrintGold"] = new Look("#F4BE45") { Surface = "BandPrint", Relief = 0.2f, Smoothness = 0.42f },
            ["PrintTeal"] = new Look("#6CC8BE") { Surface = "BandPrint", Relief = 0.2f, Smoothness = 0.36f },
            ["Cord"] = new Look("#6CC46A") { Surface = "Cord", Relief = 1.5f, Smoothness = 0.1f },
            ["EmberCore"] = new Look("#FF8A3A") { Shader = Unlit, Glow = 5f },
            ["BombPlastic"] = new Look("#5561B0") { Smoothness = 0.6f },
            ["BombRim"] = new Look("#353C6B") { Smoothness = 0.5f },
            ["ColorRing"] = new Look("#FAF6EC") { Smoothness = 0.55f },
            ["Lens"] = new Look("#E4EEF6") { Smoothness = 0.92f, IsLamp = true },
            ["ConePaper"] = new Look("#5B4FA8") { Surface = "PaperWrap", Relief = 0.6f, Smoothness = 0.26f },
            ["RocketPaper"] = new Look("#FFFFFF") { Surface = "SpiralPrint", Relief = 0.3f, Smoothness = 0.38f },
            ["NosePaint"] = new Look("#DE4338") { Smoothness = 0.52f },
            ["PaleWood"] = new Look("#E5C595") { Smoothness = 0.14f },

            // People
            ["Skin"] = new Look("#E9B48C") { Smoothness = 0.18f },
            ["SkinTan"] = new Look("#C98F66") { Smoothness = 0.18f },
            ["SkinDark"] = new Look("#8D5B40") { Smoothness = 0.18f },
            ["HairBrown"] = new Look("#5A3B2A") { Smoothness = 0.25f },
            ["HairBlack"] = new Look("#2B2628") { Smoothness = 0.3f },
            ["HairBlond"] = new Look("#D9B064") { Smoothness = 0.25f },
            ["Eyes"] = new Look("#2A2530") { Smoothness = 0.6f },
            ["Denim"] = new Look("#4A5F8A") { Surface = "Fabric", Tile = 0.3f, Relief = 0.5f, Smoothness = 0.05f },
            ["Khaki"] = new Look("#A89670") { Surface = "Fabric", Tile = 0.3f, Relief = 0.5f, Smoothness = 0.05f },
            ["ShirtRed"] = new Look("#D2604E") { Surface = "Fabric", Tile = 0.3f, Relief = 0.5f, Smoothness = 0.05f },
            ["ShirtMint"] = new Look("#6FBF9C") { Surface = "Fabric", Tile = 0.3f, Relief = 0.5f, Smoothness = 0.05f },
            ["ShirtPlum"] = new Look("#8F6BB0") { Surface = "Fabric", Tile = 0.3f, Relief = 0.5f, Smoothness = 0.05f },
            ["ShirtMustard"] = new Look("#E0A93E") { Surface = "Fabric", Tile = 0.3f, Relief = 0.5f, Smoothness = 0.05f },
            ["ShirtTeal"] = new Look("#3F8F94") { Surface = "Fabric", Tile = 0.3f, Relief = 0.5f, Smoothness = 0.05f },
            ["ShirtNavy"] = new Look("#3D4A75") { Surface = "Fabric", Tile = 0.3f, Relief = 0.5f, Smoothness = 0.05f },
            ["ShirtPink"] = new Look("#E08FA0") { Surface = "Fabric", Tile = 0.3f, Relief = 0.5f, Smoothness = 0.05f },
            ["ShirtCream"] = new Look("#F1E6CF") { Surface = "Fabric", Tile = 0.3f, Relief = 0.5f, Smoothness = 0.05f },
            ["Olive"] = new Look("#6E7448") { Surface = "Fabric", Tile = 0.3f, Relief = 0.5f, Smoothness = 0.05f },
            ["Leather"] = new Look("#8A5736") { Smoothness = 0.35f },
            ["HiVis"] = new Look("#FF7A2E") { Smoothness = 0.25f },
            ["Reflective"] = new Look("#F3F5E6") { Smoothness = 0.7f },
            ["SkinLight"] = new Look("#F3C9A8") { Smoothness = 0.18f },
            ["HairRed"] = new Look("#A9502C") { Smoothness = 0.25f },
            ["HairGrey"] = new Look("#A7A4A2") { Smoothness = 0.25f },
            ["Mouth"] = new Look("#8A3F38") { Smoothness = 0.2f },
            ["Shoes"] = new Look("#43383A") { Smoothness = 0.35f },
            ["StandRed"] = new Look("#D2574A") { Surface = "WoodGrain", Tile = 0.7f, Relief = 0.6f, Smoothness = 0.22f },
            ["Apron"] = new Look("#3E9A70") { Surface = "Fabric", Tile = 0.3f, Relief = 0.5f, Smoothness = 0.05f },

            // Light and fire
            ["LampGlow"] = new Look("#FFC27A") { Shader = Unlit, Glow = 2.4f },
            ["Flame"] = new Look("#FFB347") { Shader = Unlit, Glow = 3f },
            ["Ember"] = new Look("#FFC45A") { Shader = Particle, Glow = 4f },
            // White because the powder tints them at runtime.
            ["Spark"] = new Look("#FFFFFF") { Shader = Particle },
            ["Glow"] = new Look("#FFFFFF") { Shader = Particle, Blend = Blend.Additive, IsSoft = true },
            ["Smoke"] = new Look("#B9B5B0") { Shader = Particle, Blend = Blend.Alpha, IsSoft = true },
            ["Haze"] = new Look("#A9A7A8") { Shader = Particle, Blend = Blend.Alpha, IsSoft = true },
            ["Scorch"] = new Look("#1E1A19") { Shader = Unlit, Blend = Blend.Alpha, IsSoft = true, IsRagged = true }
        };

        public static Material Get(string name)
        {
            var look = Looks[name];
            var path = $"{Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(look.Shader));
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.GetTag(VersionTag, false) == Version) return material;

            Apply(material, look);
            material.SetOverrideTag(VersionTag, Version);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Its colours are set by the hour, so they live in the day and night config.</summary>
        public static Material Sky()
        {
            const string path = Folder + "/Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky != null) return sky;

            sky = new Material(Shader.Find("PyroCrafter/Gradient Sky"));
            AssetDatabase.CreateAsset(sky, path);
            return sky;
        }

        private static void Apply(Material material, Look look)
        {
            material.shader = Shader.Find(look.Shader);
            ColorUtility.TryParseHtmlString(look.Hex, out var color);
            color *= look.Glow;
            color.a = look.Alpha;
            material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", look.Smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", look.Metallic);

            if (look.Surface != null)
            {
                var (surface, relief) = ArtTextures.LoadSurface(look.Surface);
                var scale = Vector2.one / look.Tile;
                material.SetTexture("_BaseMap", surface);
                material.SetTextureScale("_BaseMap", scale);
                material.SetTexture("_BumpMap", relief);
                material.SetTextureScale("_BumpMap", scale);
                material.SetFloat("_BumpScale", look.Relief);
                material.EnableKeyword("_NORMALMAP");
            }

            if (look.IsLamp)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 0.08f);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }

            if (look.IsSoft) material.SetTexture("_BaseMap", ArtTextures.SoftSpot(look.IsRagged ? "Scorch" : "Glow", look.IsRagged));
            if (look.Blend != Blend.Opaque) MakeTransparent(material, look.Blend);
        }

        // What the material inspector does when it is switched to transparent.
        private static void MakeTransparent(Material material, Blend blend)
        {
            var isAdditive = blend == Blend.Additive;
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", isAdditive ? 2f : 0f);
            material.SetFloat("_BlendModePreserveSpecular", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(isAdditive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)(isAdditive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetShaderPassEnabled("DepthOnly", false);
            material.SetShaderPassEnabled("ShadowCaster", false);
        }
    }
}
