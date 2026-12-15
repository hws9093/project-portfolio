using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Claw.EditorTools
{
    /// <summary>진단용: 귀신 메시를 빈 씬에서 밝게 찍어 Screenshots/ghostdbg_*.png로 저장한다.</summary>
    public static class GhostWomanPreview
    {
        public static void CaptureBatch()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.35f, 0.35f, 0.38f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.transform.rotation = Quaternion.Euler(30f, 160f, 0f);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.22f, 0.25f);
            cam.nearClipPlane = 0.01f;

            var variants = new (string name, GhostWomanBuilder.Pose pose, string only)[]
            {
                //("skin", new GhostWomanBuilder.Pose { armDown = 76f, armForward = 8f }, "GhostSkin"),
                //("dress", new GhostWomanBuilder.Pose { armDown = 76f, armForward = 8f }, "GhostDress"),
                ("jaw", new GhostWomanBuilder.Pose { armDown = 76f, armForward = 14f, headBow = 2f, headRoll = 9f, jawDrop = 24f, tears = true, expression = new Dictionary<string, float> { { "Mouth_Drop_Lower", 0.5f }, { "Brow_Raise_Outer_L", 0.5f }, { "Brow_Raise_Outer_R", 0.5f }, { "Mouth_Stretch_L", 0.45f }, { "Mouth_Stretch_R", 0.45f }, { "Brow_Raise_Inner_L", 0.6f }, { "Brow_Raise_Inner_R", 0.6f } } }, ""),
                ("ghostpose", new GhostWomanBuilder.Pose { armDown = 76f, armForward = 8f, headBow = 26f, headRoll = 11f, headYaw = -6f }, ""),
            };
            Directory.CreateDirectory("Screenshots");
            foreach (var (name, pose, only) in variants)
            {
                GhostWomanBuilder.ClearCache();
                var built = GhostWomanBuilder.Build("dbg_" + name, pose, false);
                var go = new GameObject(name);
                go.AddComponent<MeshFilter>().sharedMesh = built.mesh;
                var mats = built.materials;
                if (only != "")
                    for (int i = 0; i < mats.Length; i++)
                        if (!only.Split('|').Any(k => mats[i].name.StartsWith(k))) built.mesh.SetTriangles(new int[0], i);
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;

                DynamicGI.UpdateEnvironment();
                Shot(cam, built.eyeCenter + new Vector3(0f, 0f, 0.45f), built.eyeCenter, 35f, $"Screenshots/ghostdbg_{name}_face.png"); // 예열
                Shot(cam, built.eyeCenter + new Vector3(0f, 0f, 0.45f), built.eyeCenter, 35f, $"Screenshots/ghostdbg_{name}_face.png");
                Shot(cam, new Vector3(0.6f, 1.0f, 2.6f), new Vector3(0f, 0.85f, 0f), 45f, $"Screenshots/ghostdbg_{name}_body.png");
                Object.DestroyImmediate(go);
            }
            Debug.Log("[GhostWomanPreview] done");
        }

        /// <summary>시안 비교용: 각 시안의 보는 눈 전신(손전등)과 마지막 얼굴(아래에서 찬 빛)을 어둡게 찍는다.</summary>
        public static void CaptureVariantsBatch()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.035f, 0.04f, 0.055f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.04f;
            RenderSettings.fogColor = new Color(0.008f, 0.01f, 0.016f);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.005f, 0.006f, 0.01f);
            cam.nearClipPlane = 0.02f;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 2f;
            floor.GetComponent<Renderer>().sharedMaterial = ClawMaterials.Lit(new Color(0.25f, 0.24f, 0.23f), 0.3f);
            var torch = new GameObject("Torch").AddComponent<Light>();
            torch.type = LightType.Spot;
            torch.spotAngle = 50f; torch.innerSpotAngle = 16f; torch.range = 14f; torch.intensity = 6f;
            torch.color = new Color(1f, 0.93f, 0.82f);
            torch.shadows = LightShadows.Soft;
            torch.transform.SetParent(cam.transform, false);
            torch.transform.localPosition = new Vector3(0.12f, -0.15f, 0f);
            var glow = new GameObject("GhostLight").AddComponent<Light>();
            glow.type = LightType.Point; glow.color = new Color(0.54f, 0.69f, 0.86f); glow.intensity = 0.12f; glow.range = 1.4f;
            var key = new GameObject("FaceKey").AddComponent<Light>();
            key.type = LightType.Spot; key.color = new Color(0.78f, 0.88f, 1f); key.intensity = 0.25f; key.range = 0.8f; key.spotAngle = 75f;
            var rim = new GameObject("FaceRim").AddComponent<Light>();
            rim.type = LightType.Point; rim.color = new Color(0.54f, 0.69f, 0.88f); rim.intensity = 0.5f; rim.range = 0.55f;

            Directory.CreateDirectory("Screenshots/variants");
            bool warmed = false;
            foreach (var v in GhostWomanVariants.All)
            {
                GhostWomanBuilder.ClearCache();
                var ghost = GhostWomanBuilder.Build("var_" + v.id, v.ghost, false);
                var go = Spawn(v.id, ghost);
                torch.enabled = true; glow.enabled = true; key.enabled = false; rim.enabled = false;
                glow.transform.position = new Vector3(0.08f, 0.64f, 0.34f);
                var eye = new Vector3(0.15f, 1.5f, 1.75f);
                go.GetComponent<GhostEyes>().AimNow(eye);
                if (!warmed) { DynamicGI.UpdateEnvironment(); Shot(cam, eye, new Vector3(0f, 1.2f, 0f), 50f, $"Screenshots/variants/{v.id}_ghost.png"); warmed = true; }
                // 눈만 확대해서 한 장 더
                Shot(cam, eye, ghost.eyeCenter, 9f, $"Screenshots/variants/{v.id}_ghosteyes.png");
                Shot(cam, eye, new Vector3(0f, 1.2f, 0f), 50f, $"Screenshots/variants/{v.id}_ghost.png");
                Object.DestroyImmediate(go);

                var face = GhostWomanBuilder.Build("var_" + v.id + "_face", v.face, true);
                go = Spawn(v.id + "_face", face);
                // 게임처럼 얼굴을 -18도 굴리고 눈앞 0.47m에 둔다.
                go.transform.RotateAround(face.eyeCenter, Vector3.forward, -18f + v.faceRoll);
                torch.enabled = true; torch.intensity = 0.3f; glow.enabled = false; key.enabled = true; rim.enabled = true;
                key.transform.position = face.eyeCenter + new Vector3(-0.07f, -0.20f, 0.35f);
                key.transform.LookAt(face.eyeCenter + new Vector3(0f, -0.02f, 0.03f));
                rim.transform.position = face.eyeCenter + new Vector3(0.19f, 0.08f, -0.16f);
                go.GetComponent<GhostEyes>().AimNow(face.eyeCenter + new Vector3(0.04f, 0f, 0.47f));
                Shot(cam, face.eyeCenter + new Vector3(0.04f, 0f, 0.47f), face.eyeCenter, 62f, $"Screenshots/variants/{v.id}_face.png");
                Shot(cam, face.eyeCenter + new Vector3(0.04f, 0f, 0.47f), go.transform.Find("Eye").position, 7f, $"Screenshots/variants/{v.id}_faceeye.png");
                torch.intensity = 6f;
                Object.DestroyImmediate(go);
            }
            Debug.Log("[GhostWomanPreview] variants done");
        }

        static GameObject Spawn(string name, GhostWomanBuilder.Result built)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = built.mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = built.materials;
            var eyes = go.AddComponent<GhostEyes>();
            eyes.restForward = built.eyeForward;
            eyes.left = Eye(go.transform, built.eyeMeshL, built.eyeMatsL, built.eyePosL);
            eyes.right = Eye(go.transform, built.eyeMeshR, built.eyeMatsR, built.eyePosR);
            return go;
        }

        static Transform Eye(Transform parent, Mesh mesh, Material[] mats, Vector3 pos)
        {
            var e = new GameObject("Eye");
            e.transform.SetParent(parent, false);
            e.transform.localPosition = pos;
            e.AddComponent<MeshFilter>().sharedMesh = mesh;
            e.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return e.transform;
        }

        static void Shot(Camera cam, Vector3 pos, Vector3 look, float fov, string path)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(look);
            cam.fieldOfView = fov;
            var rt = new RenderTexture(640, 640, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(640, 640, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 640, 640), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
