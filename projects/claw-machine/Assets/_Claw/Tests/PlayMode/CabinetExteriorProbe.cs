#if UNITY_EDITOR
using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Claw.Tests
{
    /// <summary>Raycasts the actual rendered shell from the playing-space side in cabinet-local meters.</summary>
    internal sealed class CabinetExteriorProbe
    {
        readonly GameObject _fixtures;
        readonly List<(MeshCollider Mesh, Bounds[] Bounds, bool Lower)> _surfaces = new();
        readonly List<(string Name, Bounds Bounds, int Axis)> _guardPanels = new();
        readonly float _scale;

        public CabinetExteriorProbe(Transform cabinet, Transform owner, int index)
        {
            _scale = cabinet.lossyScale.x; // Shop cabinet scales are uniform.
            _fixtures = new GameObject("Cabinet exterior mesh query");
            _fixtures.transform.position = Vector3.up * (200f + 5f * index);
            _fixtures.transform.SetParent(owner, true);
            Add(cabinet.Find("Glass"), false, filter => !filter.name.StartsWith("Glass"));
            Add(cabinet.Find("Cabinet"), true, _ => true);
            Add(cabinet.Find("ControlPanel/PanelDesk"), true, _ => true);
            AddGuard("ExitLipSide", 0);
            AddGuard("ExitLipBack", 2);

            void AddGuard(string name, int axis)
            {
                // The builder uses axis-aligned boxes in cabinet space for the panel, cap and trim.
                foreach (var filter in cabinet.Find("PlayFloor/" + name).GetComponentsInChildren<MeshFilter>())
                {
                    if (!filter.GetComponent<MeshRenderer>().enabled) continue;
                    var matrix = cabinet.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    _guardPanels.Add(($"{name}/{filter.name}", PrizeGlassProbe.Project(filter.sharedMesh.bounds, matrix), axis));
                }
            }

            void Add(Transform group, bool lower, System.Predicate<MeshFilter> include)
            {
                foreach (var filter in group.GetComponentsInChildren<MeshFilter>())
                {
                    if (!include(filter) || filter.sharedMesh == null || !filter.GetComponent<MeshRenderer>().enabled) continue;
                    var matrix = cabinet.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    var query = new GameObject(filter.name);
                    query.transform.SetParent(_fixtures.transform, false);
                    query.transform.SetLocalPositionAndRotation(matrix.MultiplyPoint3x4(Vector3.zero), matrix.rotation);
                    query.transform.localScale = matrix.lossyScale;
                    var mesh = query.AddComponent<MeshCollider>();
                    mesh.sharedMesh = filter.sharedMesh;
                    _surfaces.Add((mesh, SurfaceBounds(filter.sharedMesh, matrix), lower));
                }
            }
        }

        public bool Overlaps(Bounds prize)
        {
            if (prize.max.y < ClawMachineBuilder.SlabBottomY) return false;
            foreach (var guard in _guardPanels)
                if (guard.Bounds.Intersects(prize)) return true;
            foreach (var surface in _surfaces)
            foreach (var bounds in surface.Bounds)
                if (bounds.Intersects(prize)) return true;
            return false;
        }

        public float Penetration(Vector3 point, float measuredMeters, out string part)
        {
            part = null;
            if (point.y < ClawMachineBuilder.SlabBottomY) return measuredMeters;
            float depth = measuredMeters / _scale;
            foreach (var guard in _guardPanels)
            {
                float candidate = GuardPenetration(guard.Bounds, guard.Axis, point);
                if (candidate <= depth) continue;
                depth = candidate;
                part = guard.Name;
            }
            foreach (var surface in _surfaces)
            {
                bool nearMesh = false;
                foreach (var bounds in surface.Bounds)
                    nearMesh |= bounds.Contains(point);
                if (!nearMesh) continue;

                // The imported meshes have open edges. Test crossings from the cabinet center and from above
                // the lower cabinet, where the faces towards a prize can actually be entered.
                float candidate = Mathf.Max(Crossing(surface.Mesh, point, 0, 0f), Crossing(surface.Mesh, point, 2, 0f));
                if (surface.Lower)
                    candidate = Mathf.Max(candidate, Crossing(surface.Mesh, point, 1, ClawMachineBuilder.FloorY + 0.04f));
                if (candidate <= depth) continue;
                depth = candidate;
                part = surface.Mesh.name;
            }
            return depth * _scale;
        }

        internal static float GuardPenetration(Bounds bounds, int thicknessAxis, Vector3 point) =>
            bounds.Contains(point) ? bounds.max[thicknessAxis] - point[thicknessAxis] : 0f;

        static Bounds[] SurfaceBounds(Mesh mesh, Matrix4x4 toCabinet)
        {
            // Group complete triangles by their side. The frame's overall AABB encloses the entire bin.
            var groups = new Bounds?[5];
            using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
            var readable = data[0];
            using var vertices = new NativeArray<Vector3>(readable.vertexCount, Allocator.Temp);
            readable.GetVertices(vertices);
            for (int sub = 0; sub < readable.subMeshCount; sub++)
            {
                using var indices = new NativeArray<int>(readable.GetSubMesh(sub).indexCount, Allocator.Temp);
                readable.GetIndices(indices, sub);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var bounds = new Bounds(toCabinet.MultiplyPoint3x4(vertices[indices[i]]), Vector3.zero);
                    bounds.Encapsulate(toCabinet.MultiplyPoint3x4(vertices[indices[i + 1]]));
                    bounds.Encapsulate(toCabinet.MultiplyPoint3x4(vertices[indices[i + 2]]));
                    if (bounds.max.y < ClawMachineBuilder.SlabBottomY) continue;
                    float x = Mathf.Max(bounds.min.x, -bounds.max.x) / ClawMachineBuilder.HalfX;
                    float z = Mathf.Max(bounds.min.z, -bounds.max.z) / ClawMachineBuilder.HalfZ;
                    int group = x <= 0f && z <= 0f ? 4
                        : x >= z ? (bounds.center.x > 0f ? 0 : 1)
                        : (bounds.center.z > 0f ? 2 : 3);
                    if (groups[group] is Bounds combined) { combined.Encapsulate(bounds); bounds = combined; }
                    groups[group] = bounds;
                }
            }
            var result = new List<Bounds>(groups.Length);
            foreach (var group in groups)
                if (group is Bounds bounds) result.Add(bounds);
            return result.ToArray();
        }

        float Crossing(MeshCollider mesh, Vector3 point, int axis, float from)
        {
            float delta = point[axis] - from;
            float distance = Mathf.Abs(delta);
            if (distance == 0f) return 0f;
            point[axis] = from;
            var direction = Vector3.zero;
            direction[axis] = Mathf.Sign(delta);
            return mesh.Raycast(new Ray(_fixtures.transform.position + point, direction), out var hit, distance)
                ? distance - hit.distance : 0f;
        }
    }
}
#endif
