using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Claw.EditorTools
{
    /// <summary>
    /// 실사 처녀귀신 메시를 빌드 시 굽는다.
    /// 몸 FBX에는 피부 메시가 정상 형태로 없고 표정 타깃 사본(누운 자세)만 있어서,
    /// 사본들의 정점별 중앙값으로 무표정 얼굴을 복원하고 세운 뒤, 드레스·머리카락·눈·치아와 합쳐
    /// 자세(팔 내림, 고개 숙임)와 표정을 정점 변형으로 고정한 정적 메시 하나를 만든다.
    /// </summary>
    public static class GhostWomanBuilder
    {
        public const float TargetHeight = 1.62f;

        public class Result
        {
            public Mesh mesh;
            public Material[] materials;
            /// <summary>로컬 좌표(발 y=0, 정면 +z)의 두 눈 가운데.</summary>
            public Vector3 eyeCenter;
            public Vector3 headCenter;
            /// <summary>따로 굴리는 두 눈알(피벗이 눈알 중심). 위치는 로컬 좌표.</summary>
            public Mesh eyeMeshL, eyeMeshR;
            public Material[] eyeMatsL, eyeMatsR;
            public Vector3 eyePosL, eyePosR;
            /// <summary>눈이 쉬고 있을 때 보는 방향(로컬).</summary>
            public Vector3 eyeForward = Vector3.forward;
        }

        public struct Pose
        {
            public float armDown;    // 어깨에서 팔을 내리는 각도(도)
            public float armForward; // 팔을 앞으로 모으는 각도
            public float headBow;    // 고개 숙임(+ 앞으로)
            public float headRoll;   // 고개 옆으로 기울임
            public float headYaw;
            public float jawDrop;    // 턱을 아래로 빠지게 벌리는 각도(도), 0이면 그대로
            public bool tears;       // 두 눈 아래로 검붉은 눈물 자국
            public float height;     // 0이면 TargetHeight
            public bool child;
            public float neckStretch;// 목을 늘리는 길이(m)
            public int eyes;         // 0 흰 눈(백탁), 1 새까만 눈, 2 흐린 눈동자, 3 실제 홍채·동공(충혈)
            public Dictionary<string, float> expression;
        }

        class Part
        {
            public List<Vector3> v = new List<Vector3>();
            public List<Vector2> uv = new List<Vector2>();
            public List<int[]> subs = new List<int[]>();
            public List<Material> mats = new List<Material>();
            public bool hair, dress, eye, poseArms = true;
            public List<bool> left = new List<bool>(); // 눈알: 왼쪽 눈 정점인지
        }

        public static Result Build(string name, Pose pose, bool upperBodyOnly)
        {
            GhostWomanImport.EnsureExtracted();
            var bodyPrefab = Load(GhostWomanImport.BodyPath);
            var hairPrefab = Load(GhostWomanImport.HairPath);
            var dressPrefab = Load(GhostWomanImport.DressPath);
            var body = Object.Instantiate(bodyPrefab);
            var hairGo = Object.Instantiate(hairPrefab);
            var dressGo = Object.Instantiate(dressPrefab);
            try
            {
                return BuildFrom(name, pose, upperBodyOnly, body, hairGo, dressGo);
            }
            finally
            {
                Object.DestroyImmediate(body);
                Object.DestroyImmediate(hairGo);
                Object.DestroyImmediate(dressGo);
            }
        }

        static GameObject Load(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) throw new FileNotFoundException("귀신 에셋을 찾을 수 없습니다: " + path);
            return go;
        }

        static Result BuildFrom(string name, Pose pose, bool upperBodyOnly, GameObject body, GameObject hairGo, GameObject dressGo)
        {
            // 1) 몸 표정 타깃(같은 정점 수의 정적 메시들)
            var targets = body.GetComponentsInChildren<MeshFilter>(true)
                .Where(f => f.sharedMesh != null && f.GetComponent<MeshRenderer>() != null)
                .GroupBy(f => f.sharedMesh.vertexCount).OrderByDescending(g => g.Count()).First().ToList();
            if (targets.Count < 20) throw new System.Exception("귀신 몸 표정 타깃을 찾지 못했습니다: " + targets.Count);
            int n = targets[0].sharedMesh.vertexCount;
            var world = targets.Select(f => { var m = f.transform.localToWorldMatrix; return f.sharedMesh.vertices.Select(p => m.MultiplyPoint3x4(p)).ToArray(); }).ToList();
            // 정점 순서가 다른 타깃(재정렬된 사본)은 중앙값에서 크게 벗어나므로 걸러 낸 뒤 다시 중앙값을 낸다.
            // 일부 사본은 통째로 옮겨져 있다(0.19~0.26m). 정점별 차이의 중앙값만큼 되돌린 뒤 다시 중앙값을 낸다.
            var neutral = MedianOf(world, n);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int t = 0; t < world.Count; t++)
                {
                    var w = world[t];
                    var dx = new float[n]; var dy = new float[n]; var dz = new float[n];
                    for (int i = 0; i < n; i++) { var d = w[i] - neutral[i]; dx[i] = d.x; dy[i] = d.y; dz[i] = d.z; }
                    var off = new Vector3(Median(dx), Median(dy), Median(dz));
                    if (off.sqrMagnitude > 1e-8f) for (int i = 0; i < n; i++) w[i] -= off;
                }
                neutral = MedianOf(world, n);
            }
            var rms = world.Select(w => Mathf.Sqrt(Enumerable.Range(0, n).Average(i => (w[i] - neutral[i]).sqrMagnitude))).ToList();
            var keep = Enumerable.Range(0, world.Count).Where(t => rms[t] < 0.004f).ToList();
            var dropped = Enumerable.Range(0, world.Count).Where(t => rms[t] >= 0.004f).Select(t => targets[t].name + ":" + rms[t].ToString("F3")).ToList();
            if (dropped.Count > 0) Debug.Log("[GhostWoman] 버린 표정 사본: " + string.Join(",", dropped));
            targets = keep.Select(t => targets[t]).ToList();
            world = keep.Select(t => world[t]).ToList();
            var expr = new Vector3[n];
            System.Array.Copy(neutral, expr, n);
            if (pose.expression != null)
                foreach (var kv in pose.expression)
                {
                    int ti = targets.FindIndex(f => f.name.StartsWith(kv.Key));
                    if (ti < 0) { Debug.LogWarning("[GhostWoman] 표정 타깃 없음: " + kv.Key + " 비슷한 이름: " + string.Join(",", body.GetComponentsInChildren<Transform>(true).Where(x => x.name.Contains(kv.Key.Substring(0, 5))).Select(x => x.name + "/" + (x.GetComponent<MeshFilter>() ? x.GetComponent<MeshFilter>().sharedMesh.vertexCount : -1)).Take(8))); continue; }
                    for (int i = 0; i < n; i++) expr[i] += (world[ti][i] - neutral[i]) * kv.Value;
                }

            // 2) 서 있는 기준(스킨 메시 좌표)으로 세운다: 브라·속옷·눈 가림 정점이 몸 표면에 붙도록 정렬.
            var skinned = body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var anchors = new List<Vector3>();
            foreach (var s in skinned.Where(s => s.name == "Bra" || s.name == "Underwear_Bottoms" || s.name == "EyeOcclusion"))
                anchors.AddRange(Baked(s));
            if (anchors.Count < 50) throw new System.Exception("귀신 몸 정렬 기준(속옷·눈 가림 메시)을 찾지 못했습니다.");
            var braSmr = skinned.FirstOrDefault(s => s.name == "Bra");
            float braZ = braSmr != null ? braSmr.bounds.center.z : 0f;

            Matrix4x4 best = Matrix4x4.identity; float bestErr = float.MaxValue;
            foreach (var rot in new[] { Quaternion.Euler(-90, 0, 0), Quaternion.Euler(90, 0, 0), Quaternion.Euler(-90, 180, 0), Quaternion.Euler(90, 180, 0), Quaternion.identity })
            {
                var r = neutral.Select(p => rot * p).ToArray();
                var b = BoundsOf(r);
                if (b.size.y < 1.2f) continue;
                var band = r.Where(p => p.y - b.min.y > 1.25f && p.y - b.min.y < 1.38f).ToList();
                float bandZ = band.Count > 0 ? band.Average(p => p.z) : b.center.z;
                var t = new Vector3(-b.center.x, -b.min.y, braZ - bandZ);
                var grid = new Grid(r, 0.03f);
                float err = 0f;
                for (int it = 0; it < 12; it++)
                {
                    Vector3 sum = Vector3.zero; int cnt = 0; err = 0f;
                    foreach (var a in anchors)
                    {
                        var q = grid.Nearest(a - t, 0.08f, out float d);
                        if (d > 0.08f) continue;
                        sum += a - (q + t); cnt++; err += d;
                    }
                    if (cnt == 0) { err = float.MaxValue; break; }
                    err /= cnt;
                    if (cnt < anchors.Count * 0.5f) err += 1f;
                    t += sum / cnt * 0.8f;
                }
                if (err < bestErr) { bestErr = err; best = Matrix4x4.TRS(t, rot, Vector3.one); }
            }
            if (bestErr > 0.5f) Debug.LogWarning("[GhostWoman] 몸 정렬 오차가 큽니다: " + bestErr);

            var parts = new List<Part>();
            var bodyPart = new Part();
            bodyPart.v.AddRange(expr.Select(p => best.MultiplyPoint3x4(p)));
            bodyPart.uv.AddRange(targets[0].sharedMesh.uv.Length == n ? targets[0].sharedMesh.uv : new Vector2[n]);
            bodyPart.subs.Add(targets[0].sharedMesh.triangles);
            bodyPart.mats.Add(null); // 눈 위치를 안 뒤 피부 재질로 바꾼다.
            parts.Add(bodyPart);

            // 눈·치아: 스킨 메시를 구워 그대로 쓴다.
            Vector3 eyeL = Vector3.zero, eyeR = Vector3.zero;
            foreach (var s in skinned.Where(s => s.name == "Eye" || s.name == "Teeth"))
            {
                var baked = new Mesh();
                s.BakeMesh(baked, true);
                var m = s.transform.localToWorldMatrix;
                var p = new Part { eye = s.name == "Eye" };
                p.v.AddRange(baked.vertices.Select(x => m.MultiplyPoint3x4(x)));
                p.left.AddRange(p.v.Select(x => x.x < 0f));
                p.uv.AddRange(baked.uv.Length == baked.vertexCount ? baked.uv : new Vector2[baked.vertexCount]);
                for (int i = 0; i < baked.subMeshCount; i++) p.subs.Add(baked.GetTriangles(i));
                p.mats.AddRange(s.sharedMaterials.Select(mat => s.name == "Eye" ? EyeMaterial(mat, pose.eyes) : TeethMaterial(mat)));
                if (pose.child && p.eye)
                    for (int i = 0; i < p.mats.Count; i++)
                        p.mats[i] = ChildMaterial(p.mats[i], new Color(0.008f, 0.009f, 0.011f), 0.34f);
                parts.Add(p);
                if (s.name == "Eye") (eyeL, eyeR) = EyeCenters(p.v);
                Object.DestroyImmediate(baked);
            }
            if (eyeL == eyeR) throw new System.Exception("귀신 눈 메시를 찾지 못했습니다.");
            var eyeMid = (eyeL + eyeR) * 0.5f;
            float mouthY = eyeMid.y - 0.066f;
            // 피부: 원본에 피부 텍스처가 없어 앞에서 투영한 UV에 꺼진 눈두덩이·검푸른 입술·얼룩을 굽는다.
            var skinMap = new SkinMap(eyeMid, BoundsOf(bodyPart.v).min.y);
            bodyPart.uv.Clear();
            bodyPart.uv.AddRange(bodyPart.v.Select(skinMap.UV));
            bodyPart.mats[0] = SkinMaterial(skinMap, eyeL, eyeR, mouthY);
            if (pose.child)
                bodyPart.mats[0] = ChildMaterial(bodyPart.mats[0], new Color(0.56f, 0.61f, 0.65f), 0.14f);
            bool standingChild = pose.child && !upperBodyOnly;
            if (standingChild) ShadeStandingChildScalp(bodyPart, eyeMid);

            // 3) 드레스: 같이 들어 있는 마네킹을 몸에 맞추는 변환으로 옷을 옮긴다.
            var dressRenderers = dressGo.GetComponentsInChildren<MeshRenderer>(true);
            var mannequin = dressRenderers.OrderByDescending(r => r.GetComponent<MeshFilter>().sharedMesh.vertexCount)
                .FirstOrDefault(r => r.sharedMaterials.Any(m => m != null && m.name.StartsWith("lambert")));
            var bodyB = BoundsOf(bodyPart.v);
            Matrix4x4 dressFit = Matrix4x4.identity;
            if (mannequin != null)
            {
                var mb = mannequin.bounds;
                float s = bodyB.size.y / mb.size.y;
                var mannV = WorldVerts(mannequin.GetComponent<MeshFilter>());
                var bandM = mannV.Where(p => (p.y - mb.min.y) / mb.size.y > 0.73f && (p.y - mb.min.y) / mb.size.y < 0.81f).ToList();
                var bandB = bodyPart.v.Where(p => (p.y - bodyB.min.y) / bodyB.size.y > 0.73f && (p.y - bodyB.min.y) / bodyB.size.y < 0.81f).ToList();
                float mz = bandM.Count > 0 ? bandM.Average(p => p.z) : mb.center.z;
                float bz = bandB.Count > 0 ? bandB.Average(p => p.z) : bodyB.center.z;
                dressFit = Matrix4x4.Translate(new Vector3(bodyB.center.x, bodyB.min.y, bz)) * Matrix4x4.Scale(Vector3.one * s) *
                           Matrix4x4.Translate(-new Vector3(mb.center.x, mb.min.y, mz));
            }
            else Debug.LogWarning("[GhostWoman] 드레스 마네킹을 못 찾아 드레스 크기를 맞추지 못했습니다.");
            foreach (var r in dressRenderers.Where(r => r != mannequin))
            {
                var mf = r.GetComponent<MeshFilter>();
                var p = new Part { dress = true };
                var m = dressFit * r.transform.localToWorldMatrix;
                // 옷이 살을 뚫지 않게 법선 방향으로 조금 부풀린다.
                var nrm = mf.sharedMesh.normals;
                var src = mf.sharedMesh.vertices;
                for (int i = 0; i < src.Length; i++)
                    p.v.Add(m.MultiplyPoint3x4(src[i]) + (nrm.Length == src.Length ? m.MultiplyVector(nrm[i]).normalized * 0.009f : Vector3.zero));
                p.uv.AddRange(mf.sharedMesh.uv.Length == mf.sharedMesh.vertexCount ? mf.sharedMesh.uv : new Vector2[mf.sharedMesh.vertexCount]);
                for (int i = 0; i < mf.sharedMesh.subMeshCount; i++)
                {
                    p.subs.Add(mf.sharedMesh.GetTriangles(i));
                    var material = DressMaterial(r.sharedMaterials.Length > i ? r.sharedMaterials[i] : null, r.name, i);
                    p.mats.Add(pose.child
                        ? ChildMaterial(material, new Color(0.48f, 0.45f, 0.38f), 0.08f, cloth: true)
                        : material);
                }
                parts.Add(p);
            }

            // 4) 머리카락: 같이 들어 있는 머리(Body·Eye)를 우리 눈 위치·간격에 맞춘다.
            var hairRs = hairGo.GetComponentsInChildren<MeshRenderer>(true);
            var hairMesh = hairRs.FirstOrDefault(r => r.sharedMaterials.Any(m => m != null && m.name.Contains("Default_Material_Transparency")))
                           ?? hairRs.FirstOrDefault(r => r.name.Contains("PSK"));
            var hairEye = hairRs.FirstOrDefault(r => r.name == "Eye");
            var hairHead = hairRs.FirstOrDefault(r => r.name == "Body");
            if (hairMesh == null) throw new System.Exception("귀신 머리카락 메시를 찾지 못했습니다.");
            Matrix4x4 hairFit = Matrix4x4.identity;
            if (hairEye != null)
            {
                var (hl, hr) = EyeCenters(WorldVerts(hairEye.GetComponent<MeshFilter>()).ToList());
                float k = Vector3.Distance(eyeL, eyeR) / Mathf.Max(0.001f, Vector3.Distance(hl, hr));
                var hmid = (hl + hr) * 0.5f;
                hairFit = Matrix4x4.Translate(eyeMid) * Matrix4x4.Scale(Vector3.one * k) * Matrix4x4.Translate(-hmid);
                if (hairHead != null)
                {
                    // 같은 기준 머리를 우리 머리 표면에 붙게 미세 이동(이동만).
                    var headV = WorldVerts(hairHead.GetComponent<MeshFilter>()).Select(x => hairFit.MultiplyPoint3x4(x)).ToList();
                    var grid = new Grid(bodyPart.v.Where(x => x.y > eyeMid.y - 0.2f).ToArray(), 0.03f);
                    var t = Vector3.zero;
                    for (int it = 0; it < 10; it++)
                    {
                        Vector3 sum = Vector3.zero; int cnt = 0;
                        foreach (var h in headV) { var q = grid.Nearest(h + t, 0.05f, out float d); if (d > 0.05f) continue; sum += q - (h + t); cnt++; }
                        if (cnt == 0) break;
                        t += sum / cnt * 0.8f;
                    }
                    if (t.magnitude < 0.04f) hairFit = Matrix4x4.Translate(t) * hairFit;
                }
                // 두피를 뚫지 않게 머리 중심에서 살짝 키운다.
                var headC = eyeMid + new Vector3(0f, 0.03f, -0.07f);
                hairFit = Matrix4x4.Translate(headC) * Matrix4x4.Scale(Vector3.one * 1.03f) * Matrix4x4.Translate(-headC) * hairFit;
            }
            else Debug.LogWarning("[GhostWoman] 머리카락 기준 눈을 못 찾아 위치를 맞추지 못했습니다.");
            {
                var mf = hairMesh.GetComponent<MeshFilter>();
                var p = new Part { hair = true, poseArms = false };
                var m = hairFit * hairMesh.transform.localToWorldMatrix;
                p.v.AddRange(mf.sharedMesh.vertices.Select(x => m.MultiplyPoint3x4(x)));
                p.uv.AddRange(mf.sharedMesh.uv.Length == mf.sharedMesh.vertexCount ? mf.sharedMesh.uv : new Vector2[mf.sharedMesh.vertexCount]);
                var tris = new List<int>();
                for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) tris.AddRange(mf.sharedMesh.GetTriangles(i));
                p.subs.Add(tris.ToArray());
                p.mats.Add(HairMaterial(name));
                parts.Add(p);
            }

            // 5) 자세: 원래 위치 기준 가중치로 팔과 고개를 돌린다.
            var shoulderL = FindBone(body, "L_Upperarm", new Vector3(-0.157f, 1.391f, -0.026f));
            var shoulderR = FindBone(body, "R_Upperarm", new Vector3(0.156f, 1.391f, -0.026f));
            var neck = new Vector3(0f, eyeMid.y - 0.13f, eyeMid.z - 0.085f);
            var lift = Vector3.up * pose.neckStretch;
            var bb = BoundsOf(parts[0].v);
            Debug.Log($"[GhostWoman] body bounds {bb.min:F3}..{bb.max:F3} shoulderL={shoulderL:F3} shoulderR={shoulderR:F3} eyeMid={eyeMid:F3} armVerts={parts[0].v.Count(o => Mathf.Abs(o.x) > 0.2f && o.y > 1.31f)}");
            var headRot = Quaternion.Euler(pose.headBow, pose.headYaw, pose.headRoll);
            // 몸은 A자 자세다. 손끝 방향을 재서 팔이 수직에서 (90-armDown)도 벌어진 상태가 되게 돌린다.
            Quaternion ArmRotation(float sign, Vector3 sh)
            {
                var tip = parts[0].v.Where(v => v.x * sign > 0.3f).OrderByDescending(v => v.x * sign).FirstOrDefault();
                if (tip == Vector3.zero) return Quaternion.identity;
                float current = Mathf.Atan2(sh.y - tip.y, Mathf.Abs(tip.x - sh.x)) * Mathf.Rad2Deg;
                float extra = Mathf.Max(0f, pose.armDown - current);
                return Quaternion.Euler(-pose.armForward, 0f, -sign * extra);
            }
            var armL = ArmRotation(-1f, shoulderL);
            var armR = ArmRotation(1f, shoulderR);
            Debug.Log($"[GhostWoman] arm rot L={armL.eulerAngles:F1} R={armR.eulerAngles:F1}");
            // 턱: 입선 아래(아랫입술·턱·아랫니)를 귀 앞 축으로 돌려 비정상적으로 벌린다. 입 안은 검은 구멍.
            if (pose.jawDrop > 0f)
            {
                var pivot = new Vector3(0f, eyeMid.y - 0.040f, eyeMid.z - 0.080f);
                var jawRot = Quaternion.Euler(pose.jawDrop, 0f, 0f);
                foreach (var p in parts.Where(p => !p.hair && !p.dress))
                    for (int i = 0; i < p.v.Count; i++)
                    {
                        var o = p.v[i];
                        if (o.z < eyeMid.z - 0.11f) continue;
                        float w = Smooth(mouthY + 0.001f, mouthY - 0.008f, o.y)
                                  * (1f - Smooth(eyeMid.y - 0.135f, eyeMid.y - 0.20f, o.y))
                                  * (1f - Smooth(0.055f, 0.080f, Mathf.Abs(o.x)));
                        if (w > 0f) p.v[i] = pivot + Quaternion.Slerp(Quaternion.identity, jawRot, w) * (o - pivot);
                    }
                // 입 안 구멍: 납작한 검은 타원체(빛을 받지 않음)
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                var sm = sphere.GetComponent<MeshFilter>().sharedMesh;
                var cavity = new Part { poseArms = false };
                float open = Mathf.Sin(pose.jawDrop * Mathf.Deg2Rad) * 0.09f;
                var c = new Vector3(0f, mouthY - open * 0.45f, eyeMid.z + 0.004f);
                var sc = new Vector3(0.050f, 0.012f + open, 0.040f);
                cavity.v.AddRange(sm.vertices.Select(v => c + Vector3.Scale(v, sc)));
                cavity.uv.AddRange(sm.uv);
                cavity.subs.Add(sm.triangles);
                cavity.mats.Add(VoidMaterial());
                parts.Add(cavity);
                Object.DestroyImmediate(sphere);
            }

            foreach (var p in parts)
            {
                for (int i = 0; i < p.v.Count; i++)
                {
                    var o = p.v[i];
                    var x = o;
                    if (p.poseArms)
                    {
                        float side = Mathf.Abs(o.x);
                        float w = Smooth(0.15f, 0.24f, side) * Mathf.Max(Smooth(1.0f, 1.2f, o.y), Smooth(0.30f, 0.36f, side));
                        if (w > 0f)
                        {
                            var sh = o.x < 0f ? shoulderL : shoulderR;
                            var q = Quaternion.Slerp(Quaternion.identity, o.x < 0f ? armL : armR, w);
                            if (pose.child) x = Vector3.Lerp(x, sh + (x - sh) * 0.76f, w);
                            x = sh + q * (x - sh);
                        }
                    }
                    if (pose.neckStretch > 0f)
                    {
                        float sw = p.hair ? 1f : Smooth(neck.y - 0.06f, neck.y + 0.03f, o.y) * (1f - Smooth(0.13f, 0.19f, Mathf.Abs(o.x)));
                        x += lift * sw;
                    }
                    float hw = p.hair ? 1f : Smooth(neck.y - 0.03f, neck.y + 0.05f, o.y) * (1f - Smooth(0.13f, 0.19f, Mathf.Abs(o.x)));
                    if (pose.child && p.eye) hw = 1f;
                    if (hw > 0f) x = neck + Quaternion.Slerp(Quaternion.identity, headRot, hw) * (x - neck);
                    if (pose.child)
                    {
                        if (p.hair)
                        {
                            if (x.y < neck.y) x.y = neck.y + (x.y - neck.y) * (x.x < 0f ? 0.60f : 0.49f);
                            if (!standingChild)
                            {
                                float fringe = Smooth(eyeMid.z - 0.045f, eyeMid.z + 0.04f, x.z)
                                    * Smooth(neck.y, eyeMid.y, x.y);
                                x.x += 0.025f * fringe;
                            }
                        }
                        if (p.dress && x.y < 1.1f) x.y = 1.1f + (x.y - 1.1f) * 0.59f;
                        x = ChildProportions(x, neck, hw);
                    }
                    p.v[i] = x;
                }
            }
            var eyeMidPosed = neck + headRot * (eyeMid + lift - neck);
            var headPosed = neck + headRot * (eyeMid + lift + new Vector3(0f, 0.02f, -0.07f) - neck);
            if (pose.child)
            {
                eyeMidPosed = ChildProportions(eyeMidPosed, neck, 1f);
                headPosed = ChildProportions(headPosed, neck, 1f);
            }
            if (pose.tears)
            {
                var face = parts[0].v.Where(v => v.y > eyeMid.y - 0.25f).ToList();
                var tear = new Part { poseArms = false };
                foreach (var e in new[] { eyeL, eyeR })
                {
                    var start = neck + headRot * (e + lift + new Vector3(e.x * 0.08f, -0.012f, 0f) - neck);
                    var down = headRot * Vector3.down;
                    var side = headRot * Vector3.right;
                    int baseIndex = tear.v.Count;
                    const int steps = 26;
                    for (int k = 0; k <= steps; k++)
                    {
                        float t = k / (float)steps;
                        var q = start + down * (0.075f * t) + side * (0.004f * Mathf.Sin(t * 7f + e.x * 50f));
                        // 피부 표면(카메라 쪽 가장 앞 정점)에 붙인다.
                        var near = face.Where(v => Mathf.Abs(v.x - q.x) < 0.005f && Mathf.Abs(v.y - q.y) < 0.005f);
                        if (near.Any()) q.z = near.Max(v => v.z) + 0.0012f;
                        float half = Mathf.Lerp(0.0026f, 0.0009f, t) * (k == steps ? 0.2f : 1f);
                        tear.v.Add(q - side * half); tear.v.Add(q + side * half);
                        tear.uv.Add(new Vector2(0f, t)); tear.uv.Add(new Vector2(1f, t));
                    }
                    var tris = new List<int>();
                    for (int k = 0; k < steps; k++)
                    {
                        int a = baseIndex + k * 2;
                        tris.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                    }
                    if (tear.subs.Count == 0) { tear.subs.Add(tris.ToArray()); tear.mats.Add(TearMaterial()); }
                    else tear.subs[0] = tear.subs[0].Concat(tris).ToArray();
                }
                parts.Add(tear);
            }

            // 6) 합치고 키·발 위치를 맞춘다(발 y=0, 1~2cm 떠 있음).
            var all = parts.SelectMany(p => p.v).ToList();
            float minY = parts[0].v.Min(v => v.y);
            float scale = (pose.height > 0f ? pose.height : TargetHeight) / Mathf.Max(0.5f, parts[0].v.Max(v => v.y) - minY);
            var final = Matrix4x4.Translate(new Vector3(0f, 0.015f, 0f)) * Matrix4x4.Scale(Vector3.one * scale) * Matrix4x4.Translate(new Vector3(0f, -minY, 0f));
            var standingShoulderL = standingChild ? final.MultiplyPoint3x4(ChildProportions(shoulderL, neck, 0f)) : default;
            var standingShoulderR = standingChild ? final.MultiplyPoint3x4(ChildProportions(shoulderR, neck, 0f)) : default;

            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var subs = new List<List<int>>(); var mats = new List<Material>();
            float cutY = upperBodyOnly ? eyeMidPosed.y - 0.75f : float.MinValue;
            foreach (var p in parts)
            {
                if (p.eye) continue;
                int baseIndex = verts.Count;
                if (standingChild && p == bodyPart)
                {
                    for (int i = 0; i < p.v.Count; i++)
                    {
                        var vertex = final.MultiplyPoint3x4(p.v[i]);
                        var uv = p.uv[i];
                        var shoulder = uv.x < 0.5f ? standingShoulderL : standingShoulderR;
                        verts.Add(PoseStandingChildArm(vertex, uv, shoulder));
                    }
                }
                else verts.AddRange(p.v.Select(v => final.MultiplyPoint3x4(v)));
                uvs.AddRange(p.uv);
                for (int s = 0; s < p.subs.Count; s++)
                {
                    var tri = p.subs[s];
                    var list = new List<int>(tri.Length);
                    for (int i = 0; i + 2 < tri.Length; i += 3)
                    {
                        if (upperBodyOnly && p.v[tri[i]].y < cutY && p.v[tri[i + 1]].y < cutY && p.v[tri[i + 2]].y < cutY) continue;
                        list.Add(tri[i] + baseIndex); list.Add(tri[i + 1] + baseIndex); list.Add(tri[i + 2] + baseIndex);
                    }
                    int existing = mats.IndexOf(p.mats[s]);
                    if (existing >= 0) subs[existing].AddRange(list);
                    else { mats.Add(p.mats[s]); subs.Add(list); }
                }
            }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Debug.Log($"[GhostWoman] {name}: verts={verts.Count} subs={subs.Count} alignErr={bestErr:F4} height={TargetHeight}");
            var result = new Result
            {
                mesh = mesh,
                materials = mats.ToArray(),
                eyeCenter = final.MultiplyPoint3x4(eyeMidPosed),
                headCenter = final.MultiplyPoint3x4(headPosed),
                eyeForward = headRot * Vector3.forward,
            };
            var eyePart = parts.First(p => p.eye);
            foreach (bool isLeft in new[] { true, false })
            {
                var eyeCenter = neck + headRot * ((isLeft ? eyeL : eyeR) + lift - neck);
                var c = final.MultiplyPoint3x4(pose.child ? ChildProportions(eyeCenter, neck, 1f) : eyeCenter);
                var (em, emats) = EyeMesh(name + (isLeft ? "_EyeL" : "_EyeR"), eyePart, isLeft, final, c);
                if (isLeft) { result.eyeMeshL = em; result.eyeMatsL = emats; result.eyePosL = c; }
                else { result.eyeMeshR = em; result.eyeMatsR = emats; result.eyePosR = c; }
            }
            return result;
        }

        static Vector3 PoseStandingChildArm(Vector3 vertex, Vector2 uv, Vector3 shoulder)
        {
            // The planar skin UV identifies the arm in the source pose, before it folds into the skirt.
            float sideU = 0.5f + Mathf.Abs(uv.x - 0.5f);
            float arm = Smooth(0.30f, 0.33f, uv.y);
            if (sideU <= 0.815f || arm <= 0f) return vertex;

            float side = Mathf.Sign(uv.x - 0.5f);
            float turn = side * 30f * arm * Smooth(0.82f, 0.846f, sideU);
            var posed = shoulder + Quaternion.AngleAxis(turn, Vector3.forward) * (vertex - shoulder);
            float clearance = 0.043f * Smooth(0.815f, 0.836f, sideU);
            float elbow = 0.022f * Smooth(0.835f, 0.870f, sideU) * (1f - Smooth(0.873f, 0.896f, sideU));
            // Blend into the attached shoulder and keep one rigid transform across the hand.
            posed.x += side * arm * (clearance - elbow);
            return posed;
        }

        static void ShadeStandingChildScalp(Part body, Vector3 eyes)
        {
            var triangles = body.subs[0];
            var skin = new List<int>(triangles.Length);
            var hair = new List<int>();
            bool AboveHairline(Vector3 point)
            {
                float front = Smooth(eyes.z - 0.10f, eyes.z + 0.02f, point.z);
                float temple = Smooth(0.025f, 0.084f, Mathf.Abs(point.x - eyes.x));
                float hairline = eyes.y + Mathf.Lerp(-0.055f, 0.058f, front) - temple * 0.042f;
                return point.y >= hairline;
            }
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                var destination = AboveHairline(body.v[a]) && AboveHairline(body.v[b]) && AboveHairline(body.v[c]) ? hair : skin;
                destination.Add(a);
                destination.Add(b);
                destination.Add(c);
            }
            // Existing scalp triangles form an opaque base under the original cutout hair cards.
            body.subs[0] = skin.ToArray();
            body.subs.Add(hair.ToArray());
            body.mats.Add(Lit("ChildScalpHair", new Color(0.027f, 0.025f, 0.024f), 0.23f));
        }

        static Vector3 ChildProportions(Vector3 point, Vector3 neck, float headWeight)
        {
            const float hip = 0.88f, legLength = 0.61f, torsoLength = 0.67f;
            float y = point.y;
            float childNeck = hip * legLength + (neck.y - hip) * torsoLength;
            float bodyY = y < hip ? y * legLength : hip * legLength + (y - hip) * torsoLength;
            point.y = Mathf.Lerp(bodyY, childNeck + (y - neck.y) * 1.44f, headWeight);

            float legs = 1f - Smooth(0.62f, hip, y);
            float legCenter = Mathf.Sign(point.x) * 0.082f;
            float legX = legCenter * 0.93f + (point.x - legCenter) * 1.24f;
            float waist = Smooth(0.90f, 1.07f, y) * (1f - Smooth(1.17f, 1.31f, y));
            float bodyX = Mathf.Lerp(point.x * (0.86f + 0.23f * waist), legX, legs);
            point.x = Mathf.Lerp(bodyX, point.x * 1.38f, headWeight);

            float chest = Smooth(1.12f, 1.25f, y) * (1f - Smooth(1.31f, neck.y, y));
            float depth = point.z - neck.z;
            float bodyDepth = depth * (0.88f + 0.26f * legs) - Mathf.Max(0f, depth - 0.04f) * chest * 0.32f;
            point.z = neck.z + Mathf.Lerp(bodyDepth, depth * 1.33f, headWeight);
            return point;
        }

        static Material ChildMaterial(Material source, Color tint, float smoothness, bool cloth = false)
        {
            string key = "Child_" + source.name;
            if (_mats.TryGetValue(key, out var material) && material != null) return material;
            material = new Material(source) { name = key };
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Smoothness", smoothness);
            if (cloth) material.SetTexture("_BaseMap", ChildClothTexture());
            _mats[key] = material;
            return material;
        }

        static Texture2D ChildClothTexture()
        {
            const string name = "ChildClothGrime";
            var cached = _textures.Find(texture => texture.name == name);
            if (cached != null) return cached;
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float stains = Mathf.SmoothStep(0.47f, 0.88f, Mathf.PerlinNoise(x * 0.044f + 13f, y * 0.047f));
                    float grain = Mathf.PerlinNoise(x * 0.81f, y * 0.9f) * 0.11f;
                    pixels[y * size + x] = new Color(stains + grain, stains + grain * 0.75f, stains * 0.94f);
                }
            texture.SetPixels(pixels);
            texture.Apply();
            _textures.Add(texture);
            return texture;
        }

        /// <summary>눈알 한쪽만 떼어 중심을 원점으로 둔 메시로 만든다.</summary>
        static (Mesh, Material[]) EyeMesh(string name, Part p, bool isLeft, Matrix4x4 final, Vector3 center)
        {
            var map = new Dictionary<int, int>();
            var verts = new List<Vector3>(); var uvs = new List<Vector2>();
            var subs = new List<List<int>>(); var mats = new List<Material>();
            for (int s = 0; s < p.subs.Count; s++)
            {
                var list = new List<int>();
                var tri = p.subs[s];
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    if (p.left[tri[i]] != isLeft) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int src = tri[i + k];
                        if (!map.TryGetValue(src, out int dst))
                        {
                            dst = verts.Count; map[src] = dst;
                            verts.Add(final.MultiplyPoint3x4(p.v[src]) - center);
                            uvs.Add(p.uv[src]);
                        }
                        list.Add(dst);
                    }
                }
                if (list.Count == 0) continue;
                subs.Add(list); mats.Add(p.mats[s]);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return (mesh, mats.ToArray());
        }

        static Vector3 FindBone(GameObject root, string part, Vector3 fallback)
        {
            var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == part)
                    ?? root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name.Contains(part));
            if (t == null) Debug.LogWarning("[GhostWoman] 뼈 없음: " + part);
            return t != null ? t.position : fallback;
        }

        static (Vector3 left, Vector3 right) EyeCenters(IList<Vector3> v)
        {
            var l = v.Where(p => p.x < 0f).ToList();
            var r = v.Where(p => p.x >= 0f).ToList();
            if (l.Count == 0 || r.Count == 0) return (Vector3.zero, Vector3.zero);
            var lb = BoundsOf(l); var rb = BoundsOf(r);
            return (lb.center, rb.center);
        }

        static IEnumerable<Vector3> Baked(SkinnedMeshRenderer s)
        {
            var m = new Mesh();
            s.BakeMesh(m, true);
            var mat = s.transform.localToWorldMatrix;
            var r = m.vertices.Select(p => mat.MultiplyPoint3x4(p)).ToList();
            Object.DestroyImmediate(m);
            return r;
        }

        static Vector3[] WorldVerts(MeshFilter f)
        {
            var m = f.transform.localToWorldMatrix;
            return f.sharedMesh.vertices.Select(p => m.MultiplyPoint3x4(p)).ToArray();
        }

        static Bounds BoundsOf(IList<Vector3> v)
        {
            var b = new Bounds(v[0], Vector3.zero);
            foreach (var p in v) b.Encapsulate(p);
            return b;
        }

        static Vector3[] MedianOf(List<Vector3[]> world, int n)
        {
            var neutral = new Vector3[n];
            var bx = new float[world.Count]; var by = new float[world.Count]; var bz = new float[world.Count];
            for (int i = 0; i < n; i++)
            {
                for (int t = 0; t < world.Count; t++) { bx[t] = world[t][i].x; by[t] = world[t][i].y; bz[t] = world[t][i].z; }
                neutral[i] = new Vector3(Median(bx), Median(by), Median(bz));
            }
            return neutral;
        }

        static float Median(float[] a)
        {
            System.Array.Sort(a);
            return a[a.Length / 2];
        }

        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        // ---------- 재질 ----------
        static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        public static void ClearCache() { _mats.Clear(); _textures.Clear(); }

        static Material Lit(string key, Color color, float smooth)
        {
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = key };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            _mats[key] = m;
            return m;
        }

        /// <summary>몸 정점을 앞에서 투영한 UV. 얼굴(눈 주변) 쪽에 해상도를 몰아준다(구간별 선형이라 이음매가 없다).</summary>
        class SkinMap
        {
            readonly float[] _xs, _us, _ys, _vs;

            public SkinMap(Vector3 eyeMid, float minY)
            {
                _xs = new[] { -1.1f, -0.16f, 0.16f, 1.1f }; _us = new[] { 0f, 0.18f, 0.82f, 1f };
                _ys = new[] { minY - 0.05f, eyeMid.y - 0.24f, eyeMid.y + 0.15f, eyeMid.y + 0.4f }; _vs = new[] { 0f, 0.42f, 0.97f, 1f };
            }

            public Vector2 UV(Vector3 p) => new Vector2(Map(_xs, _us, p.x), Map(_ys, _vs, p.y));
            public Vector2 Pos(float u, float v) => new Vector2(Map(_us, _xs, u), Map(_vs, _ys, v));

            static float Map(float[] from, float[] to, float x)
            {
                if (x <= from[0]) return to[0];
                for (int i = 1; i < from.Length; i++)
                    if (x <= from[i]) return Mathf.Lerp(to[i - 1], to[i], Mathf.InverseLerp(from[i - 1], from[i], x));
                return to[to.Length - 1];
            }
        }

        static readonly List<Texture2D> _textures = new List<Texture2D>();
        /// <summary>빌드 중 새로 만든 텍스처(씬 저장 때 에셋으로 남겨야 한다).</summary>
        public static IReadOnlyList<Texture2D> GeneratedTextures => _textures;

        static Material SkinMaterial(SkinMap map, Vector3 eyeL, Vector3 eyeR, float mouthY)
        {
            const string key = "GhostSkin";
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            // 핏기 없는 피부, 축축한 광.
            m = Lit(key, Color.white, 0.24f);
            var (tex, nrm) = BakeSkin(map, eyeL, eyeR, mouthY, 2048);
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_BumpMap", nrm);
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            return m;
        }

        static float Fbm(float x, float y, int oct)
        {
            float sum = 0f, amp = 0.5f, f = 1f;
            for (int i = 0; i < oct; i++) { sum += Mathf.PerlinNoise(x * f + 17.3f * i, y * f + 9.1f * i) * amp; f *= 2.03f; amp *= 0.5f; }
            return sum / (1f - Mathf.Pow(0.5f, oct));
        }

        /// <summary>얼굴 좌표(미터) 기준으로 피부색을 칠한다.</summary>
        static (Texture2D, Texture2D) BakeSkin(SkinMap map, Vector3 eL, Vector3 eR, float mouthY, int size)
        {
            var px = new Color32[size * size];
            var height = new float[size * size];
            float eyeY = (eL.y + eR.y) * 0.5f;
            for (int j = 0; j < size; j++)
            {
                float v = (j + 0.5f) / size;
                for (int i = 0; i < size; i++)
                {
                    var p = map.Pos((i + 0.5f) / size, v);
                    float x = p.x, y = p.y;
                    // 바탕: 잿빛 도는 창백한 피부 + 큰 얼룩 + 잔 얼룩
                    var c = new Color(0.62f, 0.60f, 0.57f);
                    c *= Mathf.Lerp(0.78f, 1.10f, Fbm(x * 14f, y * 14f, 3));
                    c *= Mathf.Lerp(0.90f, 1.05f, Fbm(x * 90f + 40f, y * 90f, 2));
                    // 모공·잔주름 높이(노멀맵용)
                    height[j * size + i] = Fbm(x * 700f, y * 700f, 2);
                    // 시반처럼 번지는 보랏빛 멍
                    float livor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.56f, 0.74f, Fbm(x * 6f + 3f, y * 6f + 7f, 3)));
                    c = Color.Lerp(c, new Color(0.50f, 0.44f, 0.52f), livor * 0.45f);
                    // 턱 아래·목은 그늘지고 푸르스름하다
                    float under = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(mouthY - 0.05f, mouthY - 0.11f, y)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(eyeY - 0.26f, eyeY - 0.34f, y)));
                    c = Color.Lerp(c, new Color(0.47f, 0.47f, 0.53f), under * 0.35f);
                    // 관자놀이·목의 푸른 핏줄
                    float vein = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(Fbm(x * 26f + 11f, y * 26f + 5f, 2) - 0.5f) / 0.022f);
                    float temple = Mathf.Max(Disc(x, y, -0.066f, eyeY + 0.025f, 0.045f), Disc(x, y, 0.066f, eyeY + 0.025f, 0.045f));
                    float neckBand = Mathf.Max(Disc(x, y, -0.035f, eyeY - 0.19f, 0.05f), Disc(x, y, 0.035f, eyeY - 0.19f, 0.05f));
                    c = Color.Lerp(c, new Color(0.33f, 0.38f, 0.52f), vein * Mathf.Max(temple, neckBand) * 0.55f);
                    // 꺼진 눈두덩이: 검붉게 패이고 눈 바로 둘레는 짓무른 붉은 기
                    foreach (var e in new[] { eL, eR })
                    {
                        float dx = (x - e.x) / 0.032f;
                        float dy = (y - e.y) / (y < e.y ? 0.034f : 0.022f);
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float dark = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.3f, d));
                        c = Color.Lerp(c, new Color(0.15f, 0.12f, 0.13f), dark * 0.85f);
                        // 눈꺼풀 가장자리만 얇게 짓무른 붉은 기
                        float raw = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.36f, 0.58f, d));
                        c = Color.Lerp(c, new Color(0.30f, 0.12f, 0.12f), raw * 0.45f);
                    }
                    // 검푸른 입술
                    {
                        float dx = x / 0.026f, dy = (y - mouthY) / (y > mouthY ? 0.009f : 0.012f);
                        float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(dx), 2.4f) + Mathf.Pow(Mathf.Abs(dy), 2f), 1f / 2.2f);
                        float lip = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1.15f, d));
                        c = Color.Lerp(c, new Color(0.30f, 0.27f, 0.30f), lip * 0.85f);
                        // 갈라진 입술선
                        float crease = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(y - mouthY) / 0.0018f);
                        c = Color.Lerp(c, new Color(0.08f, 0.05f, 0.06f), crease * lip * 0.8f);
                    }
                    // 손끝은 피가 몰려 검푸르다
                    float hand = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.75f, Mathf.Abs(x)));
                    c = Color.Lerp(c, new Color(0.36f, 0.33f, 0.42f), hand * 0.5f);
                    px[j * size + i] = (Color32)c;
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "GhostSkinMap", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            tex.SetPixels32(px);
            tex.Apply(true);
            _textures.Add(tex);
            // 높이 차이로 노멀(탄젠트 공간, RG에 XY, A=1)
            var np = new Color32[size * size];
            const float strength = 0.45f;
            for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                float hx = height[j * size + Mathf.Min(size - 1, i + 1)] - height[j * size + Mathf.Max(0, i - 1)];
                float hy = height[Mathf.Min(size - 1, j + 1) * size + i] - height[Mathf.Max(0, j - 1) * size + i];
                var n = new Vector3(-hx * strength, -hy * strength, 1f).normalized;
                np[j * size + i] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255f), (byte)((n.y * 0.5f + 0.5f) * 255f), (byte)(n.z * 255f), 255);
            }
            var nrm = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "GhostSkinNormal", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            nrm.SetPixels32(np);
            nrm.Apply(true);
            _textures.Add(nrm);
            return (tex, nrm);
        }

        static float Disc(float x, float y, float cx, float cy, float r)
        {
            float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1f, d));
        }

        static Material EyeMaterial(Material src, int style)
        {
            string key = "GhostEye" + style + "_" + (src ? src.name : "x");
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            m = src != null ? new Material(src) { name = key } : Lit(key, Color.white, 0.8f);
            m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
            m.SetFloat("_Smoothness", 0.92f);
            bool cornea = src != null && src.name.Contains("Cornea");
            if (style == 1)
            {
                // 흰자까지 새까만 눈: 젖은 광만 남는다.
                m.SetTexture("_BaseMap", null);
                m.SetColor("_BaseColor", new Color(0.012f, 0.010f, 0.010f));
            }
            else if (style == 2)
            {
                // 원래 눈 텍스처를 회색으로 죽이고 어둡게: 흐린 흰자에 작은 검은 눈동자.
                m.SetColor("_BaseColor", cornea ? new Color(0.55f, 0.56f, 0.57f) : new Color(0.62f, 0.62f, 0.63f));
                if (cornea) m.SetTexture("_BaseMap", null);
            }
            else if (style == 3)
            {
                // 실제 홍채·동공을 그대로 두고 흰자만 누렇게 충혈시킨다. 각막은 거의 투명한 젖은 막.
                if (cornea)
                {
                    m = TransparentGloss(key);
                }
                else
                {
                    m.SetColor("_BaseColor", Color.white);
                    m.SetFloat("_Smoothness", 0.6f);
                    var dilated = DilatedEye(m.GetTexture("_BaseMap") as Texture2D);
                    if (dilated != null) m.SetTexture("_BaseMap", dilated);
                }
            }
            else
            {
                // 홍채 없는 흰 눈(백탁)
                m.SetTexture("_BaseMap", null);
                m.SetColor("_BaseColor", new Color(0.80f, 0.82f, 0.83f));
            }
            _mats[key] = m;
            return m;
        }

        /// <summary>원본 눈 텍스처를 읽어 동공을 크게 키우고 흰자를 누렇게 죽인다(홍채는 가운데 반지름 0.125).</summary>
        static Texture2D DilatedEye(Texture2D src)
        {
            if (src == null) return null;
            string key = "GhostEyeDilated_" + src.name;
            var cached = _textures.FirstOrDefault(t => t != null && t.name == key);
            if (cached != null) return cached;
            var path = AssetDatabase.GetAssetPath(src);
            string ext = Path.GetExtension(path ?? "").ToLowerInvariant();
            if (ext != ".jpg" && ext != ".png")
                path = AssetDatabase.FindAssets(src.name + " t:Texture2D", new[] { GhostWomanImport.BodyTextures })
                    .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(x => Path.GetFileNameWithoutExtension(x) == src.name);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) { Debug.LogWarning("[GhostWoman] 눈 텍스처 원본을 못 찾음: " + src.name); return null; }
            var raw = new Texture2D(2, 2);
            if (!raw.LoadImage(File.ReadAllBytes(path))) return null;
            int w = raw.width, h = raw.height;
            var px = raw.GetPixels32();
            const float pupil = 0.098f, iris = 0.126f;
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float du = (i + 0.5f) / w - 0.5f, dv = (j + 0.5f) / h - 0.5f;
                float r = Mathf.Sqrt(du * du + dv * dv);
                Color c = px[j * w + i];
                var sclera = new Color(c.r * 0.68f, c.g * 0.60f, c.b * 0.50f);
                var ring = c * 0.32f;
                var hole = new Color(0.008f, 0.006f, 0.006f);
                var o = Color.Lerp(hole, ring, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(pupil - 0.006f, pupil + 0.004f, r)));
                o = Color.Lerp(o, sclera, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(iris - 0.004f, iris + 0.008f, r)));
                o.a = 1f;
                px[j * w + i] = (Color32)o;
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = key, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            tex.SetPixels32(px);
            tex.Apply(true);
            Object.DestroyImmediate(raw);
            Debug.Log($"[GhostWoman] 동공 키운 눈 텍스처: {path} {w}x{h}");
            _textures.Add(tex);
            return tex;
        }

        static Material TransparentGloss(string key)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = key };
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.06f));
            m.SetFloat("_Smoothness", 0.97f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        static Material VoidMaterial()
        {
            const string key = "GhostMouthVoid";
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = key };
            m.SetColor("_BaseColor", Color.black);
            _mats[key] = m;
            return m;
        }

        static Material TearMaterial()
        {
            var m = Lit("GhostTear", new Color(0.06f, 0.005f, 0.004f), 0.92f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            return m;
        }

        static Material TeethMaterial(Material src)
        {
            string key = "GhostTeeth";
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            m = Lit(key, new Color(0.46f, 0.43f, 0.36f), 0.45f);
            return m;
        }

        static Material DressMaterial(Material src, string rendererName, int sub)
        {
            string tex = rendererName.Contains("Definitive") ? "camistea" : sub == 0 ? "Falda_tubo" : "Falda_violeta";
            string key = "GhostDress_" + tex;
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            m = Lit(key, new Color(0.78f, 0.77f, 0.72f), 0.08f);
            var normal = AssetDatabase.FindAssets("t:Texture2D", new[] { GhostWomanImport.DressTextures })
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => p.Contains(tex) && p.ToLowerInvariant().Contains("normal"));
            if (normal != null)
            {
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
                m.SetFloat("_BumpScale", 1.2f);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.doubleSidedGI = true;
            return m;
        }

        static Material HairMaterial(string name)
        {
            const string key = "GhostHair";
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            m = Lit(key, new Color(0.035f, 0.035f, 0.038f), 0.26f);
            var opacity = AssetDatabase.FindAssets("t:Texture2D", new[] { GhostWomanImport.HairTextures })
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => p.Contains("Default_Material_Transparency") && p.Contains("Opacity"));
            if (opacity != null)
            {
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(opacity));
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.38f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else Debug.LogWarning("[GhostWoman] 머리카락 투명도 텍스처를 못 찾았습니다.");
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.doubleSidedGI = true;
            return m;
        }

        // ---------- 최근접 정점 격자 ----------
        class Grid
        {
            readonly Dictionary<Vector3Int, List<Vector3>> _cells = new Dictionary<Vector3Int, List<Vector3>>();
            readonly float _size;

            public Grid(IEnumerable<Vector3> points, float size)
            {
                _size = size;
                foreach (var p in points)
                {
                    var k = Key(p);
                    if (!_cells.TryGetValue(k, out var l)) _cells[k] = l = new List<Vector3>();
                    l.Add(p);
                }
            }

            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / _size), Mathf.FloorToInt(p.y / _size), Mathf.FloorToInt(p.z / _size));

            public Vector3 Nearest(Vector3 p, float maxDist, out float dist)
            {
                var k = Key(p);
                int r = Mathf.CeilToInt(maxDist / _size);
                Vector3 best = p; float bd = float.MaxValue;
                for (int x = -r; x <= r; x++)
                for (int y = -r; y <= r; y++)
                for (int z = -r; z <= r; z++)
                {
                    if (!_cells.TryGetValue(new Vector3Int(k.x + x, k.y + y, k.z + z), out var l)) continue;
                    foreach (var q in l)
                    {
                        float d = (q - p).sqrMagnitude;
                        if (d < bd) { bd = d; best = q; }
                    }
                }
                dist = bd == float.MaxValue ? float.MaxValue : Mathf.Sqrt(bd);
                return best;
            }
        }
    }
}
