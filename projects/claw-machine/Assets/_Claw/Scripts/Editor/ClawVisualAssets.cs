using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.Rendering.Universal;
using UnityEngine;
using UnityEngine.Rendering;

[assembly: InternalsVisibleTo("Claw.Tests.EditMode")]

namespace Claw.EditorTools
{
    /// <summary>Loads the project prefabs selected for the generated scene and prepares their materials.</summary>
    sealed class ClawVisualAssets
    {
        const string PrefabDirectory = ClawSceneBuilder.Root + "/Visuals";
        const string Park = "Assets/ThirdParty/Cute Park Pack/";
        const string Restaurant = "Assets/ThirdParty/Kitchen Restaurant Megapack/";
        const string City = "Assets/ThirdParty/Cartoon City Massive Pack/";
        const string ClawPack = "Assets/ithappy/Claw_Machine_Free/";
        public const string Characters = "Assets/ThirdParty/Cartoon City Characters/";
        public const string PlayerModelPath = Characters + "Unity FBX/Characters/Character_11_4_1.fbx"; // 빨간 재킷·청바지
        static readonly ShaderTagId RenderPipelineTag = new("RenderPipeline");
        static readonly ShaderTagId UniversalPipeline = new("UniversalPipeline");
        readonly Dictionary<string, ClawVisualModel> models = new();
        readonly HashSet<string> wallAndFloorModules = new();
        readonly Dictionary<(Material source, Texture2D atlas), Material> materials = new();
        readonly Dictionary<string, List<Transform>> packMounts = new();
        readonly bool fittedCabinet;

        public ClawVisualAssets(bool fittedCabinet = true) => this.fittedCabinet = fittedCabinet;

        public bool IsRoomModule(string slot) => wallAndFloorModules.Contains(slot);

        public ClawVisualModel Get(string slot)
        {
            if (models.TryGetValue(slot, out var model)) return model;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDirectory}/{slot}.prefab");
            model = prefab != null ? new ClawVisualModel(prefab, material => ResolveMaterial(material, null)) : LoadPackModel(slot);
            if (prefab == null && model != null)
            {
                var roots = new List<Transform>();
                model.Mounted += roots.Add;
                packMounts.Add(slot, roots);
            }
            models.Add(slot, model);
            return model;
        }

        public void LogPackMounts()
        {
            int mounted = 0;
            foreach (var roots in packMounts.Values)
                if (roots.Exists(root => root != null)) mounted++;

            string summary = $"[ClawSceneBuilder] visuals mounted: {mounted} / {packMounts.Count} (pack slots)";
            if (mounted == 0 && packMounts.Count > 0) Debug.LogWarning(summary);
            else Debug.Log(summary);
        }

        ClawVisualModel LoadPackModel(string slot)
        {
            string clawPrefab = slot switch
            {
                "PrizeBear" => "Toys/Bear_01",
                "PrizeBunny" => "Toys/Rabbit_01",
                "PrizePenguin" => "Toys/Penguin_01",
                "PrizeCushion" => "Toys/Shark_01",
                "PrizeBall" => "Toys/Chick_01",
                _ when slot.StartsWith("ClawCabinetProp_", System.StringComparison.Ordinal) => "Toy_Claw/Toy_Claw_01",
                _ when slot.StartsWith("Toy_", System.StringComparison.Ordinal) => "Toys/" + slot.Substring(4),
                _ => null
            };
            if (clawPrefab != null)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ClawPack + "Prefabs/" + clawPrefab + ".prefab");
                float rotation = slot == "PrizeCushion" ? 90f : 0f;
                // 배경 기계 색 변형: ClawCabinetProp_N은 Colorset_01 대신 Colorset_0(N%4+1)을 쓴다.
                Material colorSet = null;
                if (slot.StartsWith("ClawCabinetProp_", System.StringComparison.Ordinal) &&
                    int.TryParse(slot.Substring("ClawCabinetProp_".Length), out int variant))
                    colorSet = AssetDatabase.LoadAssetAtPath<Material>($"{ClawPack}Materials/Colorset_0{variant % 4 + 1}.mat");
                return model != null
                    ? new ClawVisualModel(model, material => ResolveMaterial(
                        colorSet != null && material != null && material.name == "Colorset_01" ? colorSet : material, null), rotation)
                    : null;
            }

            // 작동하는 기계 외형: "Cabinet"/"GlassFrame"은 기본 색, "Cabinet_N"/"GlassFrame_N"은 색 세트 N(1~4)
            string baseSlot = slot, colorName = "Colorset_01";
            int us = slot.IndexOf('_');
            if (us > 0 && int.TryParse(slot.Substring(us + 1), out int colorIndex))
            {
                baseSlot = slot.Substring(0, us);
                colorName = $"Colorset_0{(colorIndex - 1) % 4 + 1}";
            }
            if (baseSlot == "Cabinet" || baseSlot == "GlassFrame")
            {
                string shell = baseSlot == "Cabinet" ? "ClawCabinetLower" : "ClawCabinetFrame";
                if (fittedCabinet) shell += "Fitted";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDirectory}/{shell}.obj");
                var colorSet = AssetDatabase.LoadAssetAtPath<Material>($"{ClawPack}Materials/{colorName}.mat");
                if (model == null || colorSet == null) return null;
                return new ClawVisualModel(model, source =>
                {
                    if (source == null) return null;
                    var material = source.name == "Colorset_01"
                        ? colorSet
                        : AssetDatabase.LoadAssetAtPath<Material>($"{ClawPack}Materials/{source.name}.mat");
                    return ResolveMaterial(material, null);
                });
            }

            (string path, string texture, float yaw) = slot switch
            {
                "Bench" => (Park + "Unity FBX/Bench_1_1.fbx", Park + "Textures/Park Atlas.png", 90f),
                "Player" => (PlayerModelPath, Characters + "Texture/City Atlas Map.png", 0f),
                "Student" => (Characters + "Unity FBX/Characters/Character_6_4_1.fbx", Characters + "Texture/City Atlas Map.png", 0f),
                "Worker" => (Characters + "Unity FBX/Characters/Character_10_3_1.fbx", Characters + "Texture/City Atlas Map.png", 0f),
                "PlantPot" => (City + "Unity FBX/Nature and Park/PlantPot_1_A.fbx", City + "Textures/City Atlas Map.png", 0f),
                "PlantLeaves" => (City + "Unity FBX/Nature and Park/Bush_2_A_1.fbx", City + "Textures/City Atlas Map.png", 0f),
                "Floor" => (Restaurant + "Unity FBX/Other/Floor_1_2.fbx", Restaurant + "Textures/Kithcen.png", 0f),
                "WallLeft" or "WallRight" => (Restaurant + "Unity FBX/Walls/Wall_A_1.fbx", Restaurant + "Textures/Kithcen.png", 0f),
                "WallBack" or "WallFrontL" or "WallFrontR" or "DoorTop" =>
                    (Restaurant + "Unity FBX/Walls/Wall_A_1.fbx", Restaurant + "Textures/Kithcen.png", 90f),
                _ => (null, null, 0f)
            };
            if (path == null) return null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(texture);
            if (prefab == null || atlas == null) return null;
            if (path.StartsWith(Restaurant, System.StringComparison.Ordinal))
                wallAndFloorModules.Add(slot);
            return new ClawVisualModel(prefab, material => ResolveMaterial(material, atlas), yaw);
        }

        internal Material ResolveMaterial(Material original, Texture2D atlas)
        {
            if (original == null || original.shader == null) return null;
            var missingAtlas = original.mainTexture == null ? atlas : null;
            bool supportsUrp = DeclaresUrp(original.shader);
            if (supportsUrp && missingAtlas == null) return original;
            var key = (original, missingAtlas);
            if (materials.TryGetValue(key, out var converted)) return converted;

            string shaderName = original.shader.name;
            if (supportsUrp)
                converted = new Material(original) { name = original.name + "_Atlas" };
            else if (shaderName == "Standard" || shaderName == "Standard (Specular setup)")
            {
                converted = new Material(original) { name = original.name + "_URP" };
                new StandardUpgrader(shaderName).Upgrade(converted, MaterialUpgrader.UpgradeFlags.None);
            }
            else if (shaderName == "Legacy Shaders/Diffuse")
            {
                converted = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    name = original.name + "_URP",
                    color = original.color,
                    mainTexture = original.mainTexture,
                    mainTextureScale = original.mainTextureScale,
                    mainTextureOffset = original.mainTextureOffset
                };
                converted.SetFloat("_Smoothness", 0);
            }
            else
            {
                Debug.LogWarning($"[ClawVisualAssets] URP material required for {original.name} ({shaderName}); using the default visual.");
            }

            if (converted != null && missingAtlas != null)
                converted.mainTexture = missingAtlas;
            materials.Add(key, converted);
            return converted;
        }

        static bool DeclaresUrp(Shader shader)
        {
            // Scene generation can run before Unity has selected an active subshader.
            for (int i = 0; i < shader.subshaderCount; i++)
                if (shader.FindSubshaderTagValue(i, RenderPipelineTag) == UniversalPipeline)
                    return true;
            return false;
        }
    }
}
