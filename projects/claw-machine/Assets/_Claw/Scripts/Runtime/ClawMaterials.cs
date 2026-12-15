using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Claw
{
    /// <summary>임시 모델용 URP 머티리얼 생성기. 같은 색은 재사용한다.</summary>
    public static class ClawMaterials
    {
        static readonly Dictionary<string, Material> Cache = new();

        static Shader LitShader()
        {
            var s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            return s;
        }

        public static Material Lit(Color color, float smoothness = 0.35f, float metallic = 0f)
        {
            string key = $"lit_{ColorUtility.ToHtmlStringRGBA(color)}_{smoothness:F2}_{metallic:F2}";
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitShader()) { name = key };
            m.SetColor("_BaseColor", color);
            m.color = color;
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            Cache[key] = m;
            return m;
        }

        public static Material Emissive(Color color, float intensity = 2f)
        {
            string key = $"emit_{ColorUtility.ToHtmlStringRGBA(color)}_{intensity:F1}";
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitShader()) { name = key };
            m.SetColor("_BaseColor", color);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            Cache[key] = m;
            return m;
        }

        /// <summary>반투명 유리. 높은 반사(smoothness)로 정면 시점에서 유리 느낌을 낸다.</summary>
        public static Material Glass()
        {
            const string key = "glass";
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitShader()) { name = key };
            var c = new Color(0.82f, 0.93f, 1f, 0.12f);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.97f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            Cache[key] = m;
            return m;
        }

        public static Material Acrylic()
        {
            const string key = "exit_guard_acrylic";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var material = new Material(Glass()) { name = key };
            material.SetColor("_BaseColor", new Color(0.96f, 0.98f, 1f, 0.10f));
            material.SetFloat("_Smoothness", 0.95f);
            Cache[key] = material;
            return material;
        }

        public static void ClearCache() => Cache.Clear();
    }

    /// <summary>임시 모델 생성 도우미. 외형 프리미티브는 콜라이더를 지운다.</summary>
    public static class Shapes
    {
        public static GameObject Visual(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale,
            Material mat, string name = null, Quaternion? localRot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            if (name != null) go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = localScale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return go;
        }

        /// <summary>보이는 박스 + 박스 콜라이더(벽·바닥용).</summary>
        public static GameObject SolidBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat,
            PhysicsMaterial physMat = null, bool visible = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            if (visible) r.sharedMaterial = mat;
            else Object.DestroyImmediate(r);
            if (physMat != null) go.GetComponent<Collider>().sharedMaterial = physMat;
            return go;
        }

        public static GameObject Empty(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go;
        }
    }
}
