#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Claw.Tests
{
    /// <summary>Samples model vertices against rendered glass, in physics poses and interpolated render poses.</summary>
    internal sealed class PrizeGlassProbe
    {
        readonly Cabinet[] _cabinets;
        float _maxMeters;
        string _worst;
        float _exteriorMeters;
        string _exteriorWorst;

        public PrizeGlassProbe(ShopPrizes[] cabinets, Transform owner)
        {
            _cabinets = cabinets.Select((cabinet, index) => new Cabinet(cabinet, owner, index)).ToArray();
            Physics.SyncTransforms();
        }

        public void Reset()
        {
            _maxMeters = 0;
            _worst = "";
            _exteriorMeters = 0;
            _exteriorWorst = "";
            foreach (var cabinet in _cabinets)
            foreach (var piece in cabinet.Pieces)
            {
                piece.HasBodySample = false;
                piece.HasRenderSample = false;
            }
        }

        public void Sample(bool renderPose, int tick)
        {
            foreach (var cabinet in _cabinets)
            foreach (var piece in cabinet.Pieces)
            {
                if (!piece.Prize.gameObject.activeInHierarchy) continue;
                Matrix4x4 transform;
                if (renderPose)
                {
                    var pose = piece.Prize.transform.localToWorldMatrix;
                    if (piece.HasRenderSample && piece.RenderPose.Equals(pose)) continue;
                    piece.HasRenderSample = true;
                    piece.RenderPose = pose;
                    transform = pose;
                }
                else
                {
                    var body = piece.Prize.Body;
                    var position = body.position;
                    var rotation = body.rotation;
                    if (piece.HasBodySample && piece.Position.Equals(position) && piece.Rotation.Equals(rotation)) continue;
                    piece.HasBodySample = true;
                    piece.Position = position;
                    piece.Rotation = rotation;
                    transform = Matrix4x4.TRS(position, rotation, piece.WorldScale);
                }
                var local = cabinet.WorldToCabinet * transform;
                var projected = Project(piece.Bounds, local);
                bool glass = cabinet.CrossesGlassHeight(projected.min.y, projected.max.y) &&
                    cabinet.Outward(projected.min.x, projected.max.x, projected.min.z, projected.max.z) > _maxMeters;
                bool exterior = cabinet.Exterior.Overlaps(projected);
                if (!glass && !exterior) continue;

                // The local bounding box is only an upper bound. Measure the actual visible mesh vertices.
                foreach (var vertex in piece.Vertices)
                {
                    var point = local.MultiplyPoint3x4(vertex);
                    if (glass && cabinet.CrossesGlassHeight(point.y, point.y))
                    {
                        float meters = cabinet.Outward(point.x, point.x, point.z, point.z);
                        if (meters > _maxMeters)
                        {
                            _maxMeters = meters;
                            _worst = Describe();
                        }
                    }
                    if (exterior)
                    {
                        _exteriorMeters = cabinet.Exterior.Penetration(point, _exteriorMeters, out var part);
                        if (part != null) _exteriorWorst = $"{Describe()} part={part} cabinetVertex={point:F4} prizeVertex={vertex:F4}";
                    }
                }

                string Describe() => $"{cabinet.Name}/{piece.Prize.name} tick={tick} {(renderPose ? "render" : "physics")}";
            }
        }

        public string Report(string phase)
        {
            Debug.Log($"[PrizeFit] glass phase={phase} max={_maxMeters * 1000f:F3}mm {_worst}");
            Debug.Log($"[CabinetFit] prize meshes phase={phase} max={_exteriorMeters * 1000f:F3}mm {_exteriorWorst}");
            var failures = new List<string>();
            if (_maxMeters > PrizeMeshGeometry.AllowedProtrusion)
                failures.Add($"{phase}: 유리 밖 메시 {_maxMeters * 1000f:F3}mm ({_worst})");
            if (_exteriorMeters > PrizeMeshGeometry.AllowedProtrusion)
                failures.Add($"{phase}: 기계 외형과 겹친 메시 {_exteriorMeters * 1000f:F3}mm ({_exteriorWorst})");
            return string.Join(" | ", failures);
        }

        internal static Bounds Project(Bounds bounds, Matrix4x4 transform)
        {
            var e = bounds.extents;
            var extent = new Vector3(
                Mathf.Abs(transform.m00) * e.x + Mathf.Abs(transform.m01) * e.y + Mathf.Abs(transform.m02) * e.z,
                Mathf.Abs(transform.m10) * e.x + Mathf.Abs(transform.m11) * e.y + Mathf.Abs(transform.m12) * e.z,
                Mathf.Abs(transform.m20) * e.x + Mathf.Abs(transform.m21) * e.y + Mathf.Abs(transform.m22) * e.z);
            return new Bounds(transform.MultiplyPoint3x4(bounds.center), extent * 2);
        }

        sealed class Cabinet
        {
            public readonly string Name;
            public readonly Matrix4x4 WorldToCabinet;
            public readonly Piece[] Pieces;
            public readonly CabinetExteriorProbe Exterior;
            readonly float _left, _right, _front, _back, _bottom, _top, _scaleX, _scaleZ;

            public Cabinet(ShopPrizes cabinet, Transform owner, int index)
            {
                var root = cabinet.machine.transform;
                Name = cabinet.name;
                WorldToCabinet = root.worldToLocalMatrix;
                _scaleX = root.lossyScale.x;
                _scaleZ = root.lossyScale.z;
                Bounds Pane(string name)
                {
                    // The imported frame replaces the posts. These four displayed meshes form the panes inside it.
                    var mesh = root.Find("Glass/" + name).GetComponent<MeshFilter>();
                    if (!mesh.GetComponent<MeshRenderer>().enabled)
                        throw new InvalidOperationException($"{Name}/{name} has no visible glass pane.");
                    return Project(mesh.sharedMesh.bounds, WorldToCabinet * mesh.transform.localToWorldMatrix);
                }
                var left = Pane("GlassLeft");
                _left = left.max.x;
                _right = Pane("GlassRight").min.x;
                _front = Pane("GlassFront").max.z;
                _back = Pane("GlassBack").min.z;
                _bottom = left.min.y;
                _top = left.max.y;
                Pieces = cabinet.startingPrizes.Select(prize => new Piece(prize)).ToArray();
                Exterior = new CabinetExteriorProbe(root, owner, index);
            }

            public float Outward(float minX, float maxX, float minZ, float maxZ) =>
                Mathf.Max(Mathf.Max(_left - minX, maxX - _right) * _scaleX,
                    Mathf.Max(_front - minZ, maxZ - _back) * _scaleZ);

            public bool CrossesGlassHeight(float minY, float maxY) => minY <= _top && maxY >= _bottom;
        }

        sealed class Piece
        {
            public readonly Prize Prize;
            public readonly Vector3[] Vertices;
            public readonly Bounds Bounds;
            public readonly Vector3 WorldScale;
            public bool HasBodySample, HasRenderSample;
            public Vector3 Position;
            public Quaternion Rotation;
            public Matrix4x4 RenderPose;

            public Piece(Prize prize)
            {
                Prize = prize;
                WorldScale = prize.transform.lossyScale;
                Vertices = PrizeMeshGeometry.ReadVisibleVertices(prize);
                if (Vertices.Length == 0) throw new InvalidOperationException($"{prize.name} has no visible vertices.");
                var bounds = new Bounds(Vertices[0], Vector3.zero);
                foreach (var vertex in Vertices) bounds.Encapsulate(vertex);
                Bounds = bounds;
            }
        }
    }
}
#endif
