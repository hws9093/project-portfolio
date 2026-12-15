using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Claw.EditorTools;

namespace Claw.Tests
{
    public sealed class PrizeFitEditTests
    {
        [Test]
        public void ImportedMainAndShopVariants_FitInsideColliderUnionWithin3Millimeters()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<ClawTuning>(ClawSceneBuilder.TuningPath);
            Assert.That(tuning, Is.Not.Null);
            var assets = new ClawVisualAssets();
            var failures = new List<string>();
            var root = new GameObject("PrizeFit fixture");
            try
            {
                for (int definition = 0; definition < tuning.prizes.Length; definition++)
                {
                    var shape = tuning.prizes[definition].shape;
                    Measure(tuning, definition, assets, root.transform, "Main", "Prize" + shape, failures, shop: false);
                    for (int theme = 0; theme < ClawSceneBuilder.ToyThemes.Length; theme++)
                        Measure(tuning, definition, assets, root.transform, $"Theme{theme + 1}",
                            "Toy_" + ClawSceneBuilder.ToyThemes[theme][(int)shape], failures, shop: true);
                }
                Assert.That(failures, Is.Empty);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(1f, 1f)]
        [TestCase(BalanceConfig.MiniScale, BalanceConfig.MiniPrizeScale * BalanceConfig.KeyringPrizeScale)]
        public void FittedPrize_PreservesCoreInertiaAtFinalScaleAndOnClone(float cabinetScale, float prizeScale)
        {
            var tuning = AssetDatabase.LoadAssetAtPath<ClawTuning>(ClawSceneBuilder.TuningPath);
            var root = new GameObject("Core inertia fixture");
            try
            {
                root.transform.localScale = Vector3.one * cabinetScale;
                var model = new ClawVisualAssets().Get("PrizeBear");
                var prize = PrizeFactory.Create(tuning, 0, root.transform, Vector3.zero, Quaternion.identity, model);
                prize.transform.localScale = Vector3.one * prizeScale;
                Physics.SyncTransforms();
                prize.Body.ResetInertiaTensor();
                var tensor = prize.Body.inertiaTensor;
                var rotation = prize.Body.inertiaTensorRotation;
                Assert.That(ClawPrizeColliders.Fit(prize), Is.True);
                Assert.That(ReadColliders(prize).Length, Is.GreaterThan(2));
                Assert.That(prize.Body.automaticInertiaTensor, Is.False);
                Assert.That(Vector3.Distance(prize.Body.inertiaTensor, tensor), Is.LessThan(0.000001f));
                Assert.That(Quaternion.Angle(prize.Body.inertiaTensorRotation, rotation), Is.LessThan(0.01f));

                var clone = Object.Instantiate(prize, root.transform, false);
                clone.Body.ResetInertiaTensor();
                clone.ApplyPhysics();
                Assert.That(clone.Body.automaticInertiaTensor, Is.False);
                Assert.That(Vector3.Distance(clone.Body.inertiaTensor, tensor), Is.LessThan(0.000001f));
                Assert.That(Quaternion.Angle(clone.Body.inertiaTensorRotation, rotation), Is.LessThan(0.01f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void Measure(ClawTuning tuning, int definition, ClawVisualAssets assets, Transform parent,
            string theme, string slot, List<string> failures, bool shop)
        {
            var model = assets.Get(slot);
            Assert.That(model, Is.Not.Null, slot);
            var prize = PrizeFactory.Create(tuning, definition, parent, Vector3.zero, Quaternion.identity, model, shop);
            try
            {
                Assert.That(prize.transform.Find("Visual/Model"), Is.Not.Null, slot);
                var vertices = PrizeMeshGeometry.ReadVisibleVertices(prize);
                Assert.That(vertices.Length, Is.GreaterThan(0), slot);
                var original = ReadColliders(prize);
                if (tuning.prizes[definition].shape == PrizeShape.Bunny)
                    Assert.That(prize.transform.Find("Colliders/BunnyHead") != null, Is.EqualTo(shop), slot);
                var material = original[0].sharedMaterial;
                float mass = prize.Body.mass;
                var center = prize.Body.centerOfMass;
                var surface = (material.staticFriction, material.dynamicFriction, material.bounciness);
                float before = MaxDistance(prize, vertices, original);
                Assert.That(ClawPrizeColliders.Fit(prize), Is.True, slot);
                var fitted = ReadColliders(prize);
                int shellLayer = ClawPhysicsLayers.Require(ClawPhysicsLayers.PrizeShell);
                foreach (var collider in fitted)
                    if (Array.IndexOf(original, collider) < 0)
                        Assert.That(collider.gameObject.layer, Is.EqualTo(shellLayer), slot);
                float after = MaxDistance(prize, vertices, fitted);
                var shape = tuning.prizes[definition].shape;
                Debug.Log($"[PrizeFit] shape={shape} theme={theme} model={slot} vertices={vertices.Length} " +
                    $"before={before * 1000f:F3}mm after={after * 1000f:F3}mm addedBoxes={fitted.Length - original.Length}");
                if (after > PrizeMeshGeometry.AllowedProtrusion) failures.Add($"{shape}/{theme}/{slot} {after * 1000f:F3}mm");

                Assert.That(prize.Body.mass, Is.EqualTo(mass), slot);
                Assert.That(prize.Body.centerOfMass, Is.EqualTo(center), slot);
                Assert.That(prize.Body.automaticCenterOfMass, Is.False, slot);
                Assert.That(prize.Body.collisionDetectionMode, Is.EqualTo(CollisionDetectionMode.ContinuousDynamic), slot);
                foreach (var collider in fitted)
                {
                    var current = collider.sharedMaterial;
                    Assert.That((current.staticFriction, current.dynamicFriction, current.bounciness), Is.EqualTo(surface), slot);
                }
            }
            finally { Object.DestroyImmediate(prize.gameObject); }
        }

        static Collider[] ReadColliders(Prize prize) => prize.transform.Find("Colliders").GetComponentsInChildren<Collider>();

        static float MaxDistance(Prize prize, Vector3[] vertices, Collider[] colliders)
        {
            Physics.SyncTransforms();
            float maxSquared = 0;
            foreach (var local in vertices)
            {
                var point = prize.transform.TransformPoint(local);
                float minSquared = float.PositiveInfinity;
                foreach (var collider in colliders)
                {
                    var closest = Physics.ClosestPoint(point, collider, collider.transform.position, collider.transform.rotation);
                    minSquared = Mathf.Min(minSquared, (point - closest).sqrMagnitude);
                }
                maxSquared = Mathf.Max(maxSquared, minSquared);
            }
            return Mathf.Sqrt(maxSquared);
        }
    }
}
