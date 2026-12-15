using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Claw.EditorTools
{
    /// <summary>
    /// 프롤로그 귀신용 실사 에셋(Assets/ThirdParty/Ghost Woman (Fab)) 임포트 설정.
    /// 이 폴더만 다룬다: 카메라·라이트·애니메이션 끔, 블렌드셰이프 켬, 텍스처 2048 제한.
    /// </summary>
    public class GhostWomanImport : AssetPostprocessor
    {
        public const string Dir = "Assets/ThirdParty/Ghost Woman (Fab)";
        public const string BodyPath = Dir + "/Body/fbx file.fbx";
        public const string HairPath = Dir + "/Hair/fbx file hair 7.fbx";
        public const string DressPath = Dir + "/Dress/source/Dress.fbx";
        public const string DressTextures = Dir + "/Dress/textures";
        public const string BodyTextures = Dir + "/Body/Textures";
        public const string HairTextures = Dir + "/Hair/Textures";

        static bool Mine(string path) => path.Replace('\\', '/').StartsWith(Dir + "/");

        void OnPreprocessModel()
        {
            if (!Mine(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            mi.importBlendShapes = true;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            mi.optimizeGameObjects = false;
            mi.isReadable = true; // 드레스 스킨 바인딩·경계 계산에 정점이 필요하다.
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        void OnPreprocessTexture()
        {
            if (!Mine(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.mipmapEnabled = true;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            if (n.Contains("normal")) ti.textureType = TextureImporterType.NormalMap;
            // 머리카락 투명도 맵은 밝기를 알파로 써서 알파 클립한다.
            if (n.Contains("opacity"))
            {
                ti.alphaSource = TextureImporterAlphaSource.FromGrayScale;
                ti.alphaIsTransparency = false;
                ti.sRGBTexture = false;
            }
        }

        /// <summary>몸·머리카락 FBX 안의 텍스처를 밖으로 꺼내 2048 제한이 걸리게 한다(한 번만).</summary>
        public static void EnsureExtracted()
        {
            Extract(BodyPath, BodyTextures);
            Extract(HairPath, HairTextures);
        }

        static void Extract(string model, string folder)
        {
            if (Directory.Exists(folder) && Directory.GetFiles(folder).Any(f => !f.EndsWith(".meta"))) return;
            var mi = AssetImporter.GetAtPath(model) as ModelImporter;
            if (mi == null) throw new FileNotFoundException("귀신 에셋 FBX가 없습니다: " + model);
            Directory.CreateDirectory(folder);
            mi.ExtractTextures(folder);
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(model, ImportAssetOptions.ForceUpdate);
        }

        /// <summary>batchmode 진단: 세 FBX의 렌더러·재질·뼈 이름을 Logs/ghost_dump.txt에 적는다.</summary>
        public static void DumpBatch()
        {
            EnsureExtracted();
            var sb = new StringBuilder();
            foreach (var path in new[] { BodyPath, HairPath, DressPath })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                sb.AppendLine("==== " + path + (prefab == null ? " (없음)" : ""));
                if (prefab == null) continue;
                var go = Object.Instantiate(prefab);
                sb.AppendLine("root rot " + go.transform.localEulerAngles + " scale " + go.transform.localScale +
                              " transforms " + go.GetComponentsInChildren<Transform>(true).Length);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                    sb.Append($"R {r.GetType().Name} '{PathOf(r.transform, go.transform)}' active={r.gameObject.activeInHierarchy} " +
                              $"bounds c={r.bounds.center:F3} s={r.bounds.size:F3} verts={(mesh ? mesh.vertexCount : 0)} " +
                              $"sub={(mesh ? mesh.subMeshCount : 0)} mats=[{string.Join(", ", r.sharedMaterials.Select(m => m ? m.name + ":" + (m.shader ? m.shader.name : "?") + ":" + TexName(m) : "null"))}]");
                    if (r is SkinnedMeshRenderer sk)
                    {
                        sb.Append($" bones={sk.bones.Length} root={(sk.rootBone ? sk.rootBone.name : "-")}");
                        if (sk.sharedMesh && sk.sharedMesh.blendShapeCount > 0)
                            sb.Append($" blend={sk.sharedMesh.blendShapeCount} [{string.Join(",", Enumerable.Range(0, sk.sharedMesh.blendShapeCount).Select(i => sk.sharedMesh.GetBlendShapeName(i)).Take(12))}...]");
                    }
                    sb.AppendLine();
                }
                var key = new[] { "root", "hip", "pelvis", "spine", "chest", "neck", "head", "shoulder", "clavicle", "elbow", "arm", "wrist", "hand", "knee", "ankle", "eye" };
                var used = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(s => s.bones).Where(b => b).Distinct().ToList();
                sb.AppendLine("skin bones " + used.Count);
                foreach (var b in used.Where(b => key.Any(k => b.name.ToLowerInvariant().Contains(k))).Take(120))
                    sb.AppendLine($"  B '{PathOf(b, go.transform)}' pos={b.position:F3}");
                Object.DestroyImmediate(go);
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/ghost_dump.txt", sb.ToString());
            Debug.Log("[GhostWomanImport] dump written");
        }

        static string TexName(Material m)
        {
            var t = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            return t ? t.name : "-";
        }

        static string PathOf(Transform t, Transform root)
        {
            var s = t.name;
            while (t.parent != null && t != root) { t = t.parent; s = t.name + "/" + s; }
            return s.Length > 140 ? "…" + s.Substring(s.Length - 140) : s;
        }
    }
}
