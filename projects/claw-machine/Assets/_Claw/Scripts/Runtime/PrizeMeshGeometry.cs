#if UNITY_EDITOR
using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Claw
{
    /// <summary>Reads the visible prize mesh in root-local space without changing model import settings.</summary>
    public static class PrizeMeshGeometry
    {
        public const float AllowedProtrusion = 0.003f;

        public static Pose FrontRailPose(Transform cabinet, Prize prize)
        {
            var onSide = Quaternion.Euler(0f, 0f, -90f);
            var scaleInCabinet = prize.transform.lossyScale / cabinet.lossyScale.x;
            var bounds = new Bounds();
            var vertices = ReadVisibleVertices(prize);
            if (vertices.Length == 0) throw new System.InvalidOperationException($"{prize.name} has no visible vertices.");
            bounds.center = onSide * Vector3.Scale(vertices[0], scaleInCabinet);
            foreach (var vertex in vertices) bounds.Encapsulate(onSide * Vector3.Scale(vertex, scaleInCabinet));

            const float gap = 0.001f;
            var position = new Vector3(ClawMachineBuilder.InnerX - bounds.max.x - gap,
                ClawMachineBuilder.FloorY - bounds.min.y + gap, -ClawMachineBuilder.InnerZ - bounds.min.z + gap);
            return new Pose(cabinet.TransformPoint(position), cabinet.rotation * onSide);
        }

        public static Vector3[] ReadVisibleVertices(Prize prize)
        {
            var points = new HashSet<Vector3>();
            var rootToLocal = prize.transform.worldToLocalMatrix;
            foreach (var renderer in prize.transform.Find("Visual").GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                if (renderer is SkinnedMeshRenderer skin)
                {
                    var baked = new Mesh();
                    try
                    {
                        skin.BakeMesh(baked);
                        Collect(baked, rootToLocal * skin.localToWorldMatrix, points);
                    }
                    finally
                    {
                        if (Application.isPlaying) Object.Destroy(baked);
                        else Object.DestroyImmediate(baked);
                    }
                }
                else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter))
                    Collect(filter.sharedMesh, rootToLocal * renderer.localToWorldMatrix, points);
            }
            var result = new Vector3[points.Count];
            points.CopyTo(result);
            return result;
        }

        static void Collect(Mesh mesh, Matrix4x4 toRoot, HashSet<Vector3> points)
        {
            if (mesh == null) return;
            using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var vertices = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp);
            data[0].GetVertices(vertices);
            foreach (var vertex in vertices) points.Add(toRoot.MultiplyPoint3x4(vertex));
        }
    }
}
#endif
