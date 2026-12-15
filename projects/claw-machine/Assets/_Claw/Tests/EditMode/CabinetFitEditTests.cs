using Claw.EditorTools;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Claw.Tests
{
    public sealed class CabinetFitEditTests
    {
        [TestCase("")]
        [TestCase("_1")]
        [TestCase("_2")]
        [TestCase("_3")]
        [TestCase("_4")]
        public void MountedCabinetAndFrame_ClearPlayingSpace(string suffix)
        {
            var before = Measure(suffix, false);
            var after = Measure(suffix, true);
            foreach (var (part, original, fitted) in new[]
            {
                ("panel", before.x, after.x), ("lower rail", before.y, after.y),
                ("posts", before.z, after.z), ("upper rail", before.w, after.w)
            })
            {
                Debug.Log($"[CabinetFit] Cabinet{suffix}/GlassFrame{suffix} {part}: " +
                    $"before={original * 1000f:F3}mm after={fitted * 1000f:F3}mm; " +
                    $"mini before={original * BalanceConfig.MiniScale * 1000f:F3}mm after={fitted * BalanceConfig.MiniScale * 1000f:F3}mm");
                Assert.That(fitted, Is.LessThan(0.001f), part);
            }
            Assert.That(before.y, Is.GreaterThan(0.003f), "원본 아래 레일의 침범 재현");
        }

        [Test]
        public void FallbackPosts_ClearPlayingSpace_AndExitLipsKeepTheirColliders()
        {
            var tuning = ScriptableObject.CreateInstance<ClawTuning>();
            var cabinet = ClawMachineBuilder.Build(null, tuning, Vector3.zero, Quaternion.identity, spawnPrizes: false, fullLights: false);
            try
            {
                float postDepth = 0f;
                foreach (Transform part in cabinet.root.Find("Glass"))
                {
                    if (part.name != "Pillar") continue;
                    var oldCenter = new Vector3(Mathf.Sign(part.localPosition.x) * ClawMachineBuilder.HalfX, part.localPosition.y,
                        Mathf.Sign(part.localPosition.z) * ClawMachineBuilder.HalfZ);
                    var before = Matrix4x4.TRS(oldCenter, Quaternion.identity, part.localScale);
                    // A cube has vertices only at the floor and ceiling. Measure the post's inward side at mid-height.
                    Scan(part.GetComponent<MeshFilter>(), before, p => postDepth = Mathf.Max(postDepth, SideIntrusion(p)));
                    Scan(part.GetComponent<MeshFilter>(), part.localToWorldMatrix,
                        p => Assert.That(SideIntrusion(p), Is.LessThan(0.001f), part.name));
                }
                Debug.Log($"[CabinetFit] fallback Pillar before={postDepth * 1000f:F3}mm after=0mm");
                Assert.That(postDepth, Is.EqualTo(0.005f).Within(0.0001f));

                foreach (string name in new[] { "ExitLipSide", "ExitLipBack" })
                {
                    var lip = cabinet.root.Find("PlayFloor/" + name);
                    var collider = lip.GetComponent<BoxCollider>();
                    float depth = 0f;
                    Scan(lip.GetComponent<MeshFilter>(), lip.localToWorldMatrix, p => depth = Mathf.Max(depth, Intrusion(p)));
                    Debug.Log($"[CabinetFit] {name} before=after={depth * 1000f:F3}mm; matching solid collider");
                    Assert.That(lip.GetComponent<MeshFilter>().sharedMesh.bounds.size, Is.EqualTo(collider.size));
                    Assert.That(lip.GetComponent<MeshFilter>().sharedMesh.bounds.center, Is.EqualTo(collider.center));
                    Assert.That(collider.isTrigger, Is.False);
                }

                foreach (string path in new[] { "ControlPanel/PanelDesk", "Roof" })
                {
                    var surface = cabinet.root.Find(path);
                    float depth = 0f;
                    Scan(surface.GetComponent<MeshFilter>(), surface.localToWorldMatrix, p => depth = Mathf.Max(depth, Intrusion(p)));
                    Debug.Log($"[CabinetFit] {path} before=after={depth * 1000f:F3}mm");
                    Assert.That(depth, Is.LessThan(0.001f), path);
                }
                var exit = cabinet.root.Find("PlayFloor/ExitTrigger").GetComponent<BoxCollider>();
                Assert.That(exit.isTrigger, Is.True);
                Assert.That(exit.size.x, Is.EqualTo(ClawMachineBuilder.HoleSize - 0.01f));
                Assert.That(exit.size.z, Is.EqualTo(exit.size.x));
            }
            finally
            {
                Object.DestroyImmediate(cabinet.root.gameObject);
                Object.DestroyImmediate(tuning);
            }
        }

        [TestCase(1f)]
        [TestCase(BalanceConfig.MiniScale)]
        public void ShopGuard_SitsOutsideHoleAndBelowCarriedPrizeClearance(float scale)
        {
            var tuning = ScriptableObject.CreateInstance<ClawTuning>();
            var shop = ClawMachineBuilder.Build(null, tuning, Vector3.zero, Quaternion.identity, spawnPrizes: false,
                fullLights: false, shopExitGuardHeight: BalanceConfig.ExitGuardHeight / scale);
            try
            {
                shop.root.localScale = Vector3.one * scale;
                var floor = shop.root.Find("PlayFloor");
                var side = floor.Find("ExitLipSide").GetComponent<BoxCollider>();
                var back = floor.Find("ExitLipBack").GetComponent<BoxCollider>();
                Physics.SyncTransforms();
                var chute = floor.Find("ChuteBottom").GetComponent<BoxCollider>().bounds;
                Assert.That(chute.size.x, Is.EqualTo(ClawMachineBuilder.HoleSize * scale).Within(0.0001f));
                Assert.That(chute.size.z, Is.EqualTo(ClawMachineBuilder.HoleSize * scale).Within(0.0001f));
                foreach (var (wall, axis) in new[] { (side, 0), (back, 2) })
                {
                    Assert.That(wall.bounds.min[axis], Is.EqualTo(chute.max[axis]).Within(0.001f), "출구 쪽 바닥 턱");
                    Assert.That(wall.bounds.size[axis], Is.EqualTo(BalanceConfig.ExitGuardThickness).Within(0.0001f));
                    Assert.That(wall.bounds.size.y, Is.EqualTo(BalanceConfig.ExitGuardHeight).Within(0.0001f));
                    Assert.That(wall.gameObject.layer, Is.Zero);
                    var panel = wall.transform.Find("AcrylicPanel").GetComponent<MeshRenderer>();
                    Assert.That(panel.bounds.min[axis], Is.EqualTo(chute.max[axis]).Within(0.001f), "아크릴판의 출구 쪽 면");
                    Assert.That(panel.bounds.size[axis], Is.EqualTo(BalanceConfig.ExitGuardPanelThickness).Within(0.0001f));
                    Assert.That(panel.sharedMaterial.GetTag("RenderType", false), Is.EqualTo("Transparent"));
                    Assert.That(panel.sharedMaterial.GetColor("_BaseColor").a, Is.InRange(0.08f, 0.12f));
                    Assert.That(panel.sharedMaterial.GetFloat("_Smoothness"), Is.EqualTo(0.95f).Within(0.0001f));
                    var cap = wall.transform.Find("TopCap").GetComponent<MeshRenderer>();
                    Assert.That(cap.bounds.min[axis], Is.EqualTo(chute.max[axis]).Within(0.001f));
                    Assert.That(cap.bounds.size[axis], Is.EqualTo(BalanceConfig.ExitGuardTrimWidth).Within(0.0001f));
                    Assert.That(cap.bounds.max.y, Is.EqualTo(wall.bounds.max.y).Within(0.0001f));
                    Assert.That(cap.sharedMaterial.GetTag("RenderType", false), Is.Not.EqualTo("Transparent"));
                    var shell = wall.transform.Find("PrizeShellGuard").GetComponent<BoxCollider>();
                    Assert.That(shell.size, Is.EqualTo(wall.size));
                    Assert.That(shell.center, Is.EqualTo(wall.center));
                    int prizeLayer = 1 << ClawPhysicsLayers.Require(ClawPhysicsLayers.PrizeShell);
                    Assert.That(shell.gameObject.layer, Is.EqualTo(ClawPhysicsLayers.Require(ClawPhysicsLayers.CabinetGlass)));
                    Assert.That(shell.includeLayers.value, Is.EqualTo(prizeLayer));
                    Assert.That(shell.excludeLayers.value, Is.EqualTo(~prizeLayer));
                }
                Assert.That(back.transform.Find("CornerTrim"), Is.Not.Null);

                const float fingerPivotDrop = 0.025f, tipBoxMargin = 0.015f, prizeReach = 0.30f;
                float lowTip = shop.machine.gantryHeight - tuning.restRopeLength - shop.machine.clawRopeAnchor.y -
                    fingerPivotDrop - ClawMachineBuilder.UpperLength - ClawMachineBuilder.TipLength - tipBoxMargin;
                float pileTop = ClawMachineBuilder.FloorY + BalanceConfig.PrizePileMaxHeight;
                float carryClearance = (lowTip - prizeReach) * scale - side.bounds.max.y;
                Assert.That(lowTip, Is.GreaterThan(pileTop));
                Assert.That(carryClearance, Is.GreaterThan(0f));
                Debug.Log($"[ShopPile] scale={scale:F2}; allowed glass clearance={(ClawMachineBuilder.GlassTopY - pileTop) * scale:F3}m; " +
                    $"resting claw clearance={(lowTip - pileTop) * scale:F3}m; conservative carry clearance={carryClearance:F3}m");
            }
            finally
            {
                Object.DestroyImmediate(shop.root.gameObject);
                Object.DestroyImmediate(tuning);
            }
        }

        static Vector4 Measure(string suffix, bool fitted)
        {
            var visuals = new ClawVisualAssets(fitted);
            var tuning = ScriptableObject.CreateInstance<ClawTuning>();
            var cabinet = ClawMachineBuilder.Build(null, tuning, Vector3.zero, Quaternion.identity, spawnPrizes: false,
                cabinetModel: visuals.Get("Cabinet" + suffix), frameModel: visuals.Get("GlassFrame" + suffix), fullLights: false);
            try
            {
                var result = Vector4.zero;
                foreach (var (path, frame) in new[] { ("Cabinet/Visual", false), ("Glass/Visual", true) })
                {
                    var visual = cabinet.root.Find(path);
                    Assert.That(visual, Is.Not.Null, path + suffix);
                    var filters = visual.GetComponentsInChildren<MeshFilter>();
                    Assert.That(filters.Length, Is.GreaterThan(0), path + suffix);
                    foreach (var filter in filters)
                        Scan(filter, filter.transform.localToWorldMatrix, point =>
                        {
                            int part = !frame ? 0 : point.y < 1.0f ? 1 : point.y > 1.7f ? 3 : 2;
                            result[part] = Mathf.Max(result[part], Intrusion(point));
                        });
                }
                return result;
            }
            finally
            {
                Object.DestroyImmediate(cabinet.root.gameObject);
                Object.DestroyImmediate(tuning);
            }
        }

        static float Intrusion(Vector3 p) => Mathf.Max(0f,
            Mathf.Min(SideIntrusion(p), Mathf.Min(p.y - ClawMachineBuilder.FloorY, ClawMachineBuilder.GlassTopY - p.y)));

        static float SideIntrusion(Vector3 p) => Mathf.Max(0f,
            Mathf.Min(ClawMachineBuilder.InnerX - Mathf.Abs(p.x), ClawMachineBuilder.InnerZ - Mathf.Abs(p.z)));

        static void Scan(MeshFilter filter, Matrix4x4 matrix, System.Action<Vector3> visit)
        {
            using var data = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
            using var vertices = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp);
            data[0].GetVertices(vertices);
            foreach (var vertex in vertices) visit(matrix.MultiplyPoint3x4(vertex));
        }
    }
}
