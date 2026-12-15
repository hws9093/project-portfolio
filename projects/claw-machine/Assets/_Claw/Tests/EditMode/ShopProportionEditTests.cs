using System;
using System.Linq;
using Claw.EditorTools;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Claw.Tests
{
    public sealed class ShopProportionEditTests
    {
        [Test]
        public void SavedIdleModelsHaveTheTargetHeightAndStandOnTheFloor()
        {
            ReadScene(ClawSceneBuilder.ShopPath, scene =>
            {
                var shop = FindShopRun(scene);
                AssertIdleHeight(shop.player.visual, 1.72f);
                AssertIdleHeight(shop.customerModels[(int)CustomerKind.Worker], 1.72f);
                AssertIdleHeight(shop.customerModels[(int)CustomerKind.Expert], 1.72f);
                var student = shop.customerModels[(int)CustomerKind.Student];
                AssertIdleHeight(student, 1.62f);

                var partyParent = new GameObject("Test Party Parent");
                try
                {
                    var plan = new CustomerPlan { kind = CustomerKind.Student, groupSize = 3 };
                    new CustomerPartyView(partyParent.transform, student, shop.hud.font, Vector3.zero, plan);
                    var party = partyParent.transform.GetChild(0);
                    for (int i = 0; i < plan.groupSize; i++)
                        AssertIdleHeight(party.GetChild(i), 1.62f);
                }
                finally { Object.DestroyImmediate(partyParent); }
            });
        }

        [Test]
        public void ShopCabinetsHaveTheTargetHeightWithTheMountedModels()
        {
            ReadScene(ClawSceneBuilder.ShopPath, scene =>
            {
                var shop = FindShopRun(scene);
                foreach (var cabinet in shop.cabinets)
                {
                    var root = cabinet.machine.transform;
                    float expected = root.localScale.y < 0.9f ? 1.54f : 2f;
                    var renderers = root.GetComponentsInChildren<MeshRenderer>(true)
                        .Where(renderer => renderer.enabled && renderer.GetComponentInParent<Prize>() == null);
                    float highest = renderers.Max(renderer => renderer.bounds.max.y);
                    Assert.That(highest - root.position.y, Is.EqualTo(expected).Within(0.03f), root.name);
                }
            });
        }

        [TestCase(ClawSceneBuilder.ScenePath)]
        [TestCase(ClawSceneBuilder.ProloguePath)]
        [TestCase(ClawSceneBuilder.ShopPath)]
        public void CeilingIsThreeMetersAboveTheFloor(string path)
        {
            ReadScene(path, scene =>
            {
                var world = scene.GetRootGameObjects().Single(root => root.name == "World").transform;
                var room = world.Find("Shop");
                float floor = room.Find("Floor").GetComponent<Renderer>().bounds.max.y;
                float ceiling = room.Find("Ceiling").GetComponent<Renderer>().bounds.min.y;
                Assert.That(ceiling - floor, Is.EqualTo(3f).Within(0.001f), path);
            });
        }

        static void AssertIdleHeight(Transform visual, float expected)
        {
            var skins = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.That(skins, Is.Not.Empty, visual.name);
            var mesh = new Mesh();
            float feet = float.PositiveInfinity;
            float head = float.NegativeInfinity;
            try
            {
                foreach (var skin in skins)
                {
                    skin.BakeMesh(mesh, useScale: true);
                    foreach (var vertex in mesh.vertices)
                    {
                        float y = skin.transform.TransformPoint(vertex).y;
                        feet = Mathf.Min(feet, y);
                        head = Mathf.Max(head, y);
                    }
                }
            }
            finally { Object.DestroyImmediate(mesh); }
            Assert.That(head - feet, Is.EqualTo(expected).Within(0.02f), visual.parent.name);
            Assert.That(feet, Is.EqualTo(0f).Within(0.01f), visual.parent.name);
        }

        static ShopRun FindShopRun(Scene scene) =>
            scene.GetRootGameObjects().Select(root => root.GetComponent<ShopRun>()).Single(run => run != null);

        static void ReadScene(string path, Action<Scene> read)
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool alreadyOpen = scene.IsValid() && scene.isLoaded;
            if (!alreadyOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try { read(scene); }
            finally
            {
                if (!alreadyOpen) EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }
    }
}
