using System;
using UnityEngine;

namespace Claw.EditorTools
{
    /// <summary>Cover mesh lobes missed by the original grab shapes, retaining their contact surfaces and CCD.</summary>
    internal static class ClawPrizeColliders
    {
        const int HeightBands = 4;
        const float FitClearance = 0.0005f;

        public static bool Fit(Prize prize)
        {
            if (prize.transform.Find("Visual/Model") == null) return false;
            var group = prize.transform.Find("Colliders");
            if (group.Find("ModelCoverage") != null) return false;
            int shellLayer = ClawPhysicsLayers.Require(ClawPhysicsLayers.PrizeShell);

            var vertices = PrizeMeshGeometry.ReadVisibleVertices(prize);
            if (vertices.Length == 0) throw new InvalidOperationException($"{prize.name} has no visible model vertices.");

            var original = group.GetComponentsInChildren<Collider>();
            var pointsBounds = new Bounds(vertices[0], Vector3.zero);
            foreach (var point in vertices) pointsBounds.Encapsulate(point);

            var bands = new Bounds?[HeightBands];
            foreach (var point in vertices)
            {
                bool covered = false;
                foreach (var collider in original)
                {
                    if (Distance(point, collider) > FitClearance) continue;
                    covered = true;
                    break;
                }
                if (covered) continue;

                float height = Mathf.InverseLerp(pointsBounds.min.y, pointsBounds.max.y, point.y);
                int index = Mathf.Min(HeightBands - 1, (int)(height * HeightBands));
                var bounds = bands[index] ?? new Bounds(point, Vector3.zero);
                bounds.Encapsulate(point);
                bands[index] = bounds;
            }

            if (Array.Exists(bands, band => band.HasValue)) prize.CaptureCoreInertia();
            var coverage = Shapes.Empty(group, "ModelCoverage", Vector3.zero).transform;
            for (int index = 0; index < bands.Length; index++)
            {
                if (!bands[index].HasValue) continue;
                var bounds = bands[index].Value;
                var band = Shapes.Empty(coverage, $"Band {index + 1}", Vector3.zero);
                band.layer = shellLayer;
                var box = band.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = Vector3.Max(bounds.size, Vector3.one * FitClearance);
                box.sharedMaterial = original[0].sharedMaterial;
            }
            // Adding colliders may recalculate inertia. Reapply the original mass properties.
            prize.ApplyPhysics();
            return true;
        }

        // The original prize collider children have unit scale, no rotation and prize-local positions.
        static float Distance(Vector3 point, Collider collider)
        {
            var local = point - collider.transform.localPosition;
            switch (collider)
            {
                case SphereCollider sphere:
                    return Mathf.Max(0, (local - sphere.center).magnitude - sphere.radius);
                case CapsuleCollider capsule:
                    local -= capsule.center;
                    int axis = capsule.direction;
                    float half = Mathf.Max(0, capsule.height * 0.5f - capsule.radius);
                    local[axis] -= Mathf.Clamp(local[axis], -half, half);
                    return Mathf.Max(0, local.magnitude - capsule.radius);
                case BoxCollider box:
                    local -= box.center;
                    var outside = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z)) - box.size * 0.5f;
                    return Vector3.Max(outside, Vector3.zero).magnitude;
                default:
                    throw new InvalidOperationException($"Unsupported original prize collider: {collider.GetType().Name}");
            }
        }
    }
}
