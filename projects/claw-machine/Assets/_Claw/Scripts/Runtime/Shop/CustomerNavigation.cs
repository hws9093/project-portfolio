using System.Collections.Generic;
using UnityEngine;

namespace Claw
{
    // A small visibility graph over the shop's floor. Collider footprints include body clearance.
    public sealed class CustomerNavigation
    {
        const float Clearance = 0.22f;
        const float CornerGap = 0.035f;
        readonly List<Rect> _walls = new();
        readonly List<Vector2> _corners = new();
        readonly List<int>[] _edges;
        readonly float[] _distance;
        readonly int[] _previous;
        readonly bool[] _closed;
        readonly List<Vector3> _reverse = new();

        public CustomerNavigation(Transform room, ShopPrizes[] cabinets)
        {
            foreach (var collider in room.GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled || collider.isTrigger || collider.attachedRigidbody != null) continue;
                var bounds = collider.bounds;
                if (bounds.max.y < 0.10f || bounds.min.y > 1.74f) continue;
                if (collider.name == "FrontBlocker")
                {
                    // The player's invisible front wall also spans the open customer doorway.
                    float door = collider.transform.position.x;
                    Add(bounds.min.x, bounds.min.z, door - 0.75f, bounds.max.z);
                    Add(door + 0.75f, bounds.min.z, bounds.max.x, bounds.max.z);
                }
                else Add(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z);
            }
            foreach (var cabinet in cabinets)
            {
                var machine = cabinet.machine.transform;
                var bounds = new Bounds(machine.position, Vector3.zero);
                foreach (float x in new[] { -ClawMachineBuilder.HalfX - 0.04f, ClawMachineBuilder.HalfX + 0.04f })
                foreach (float z in new[] { -ClawMachineBuilder.HalfZ - 0.18f, ClawMachineBuilder.HalfZ + 0.04f })
                    bounds.Encapsulate(machine.TransformPoint(new Vector3(x, 0f, z)));
                Add(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z);
            }
            foreach (var wall in _walls)
            {
                Corner(wall.xMin - CornerGap, wall.yMin - CornerGap);
                Corner(wall.xMin - CornerGap, wall.yMax + CornerGap);
                Corner(wall.xMax + CornerGap, wall.yMin - CornerGap);
                Corner(wall.xMax + CornerGap, wall.yMax + CornerGap);
            }
            _edges = new List<int>[_corners.Count];
            for (int i = 0; i < _edges.Length; i++) _edges[i] = new List<int>();
            for (int i = 0; i < _edges.Length; i++)
            for (int j = i + 1; j < _edges.Length; j++)
                if (Clear(_corners[i], _corners[j]))
                {
                    _edges[i].Add(j);
                    _edges[j].Add(i);
                }
            _distance = new float[_corners.Count];
            _previous = new int[_corners.Count];
            _closed = new bool[_corners.Count];
        }

        void Add(float x0, float z0, float x1, float z1) =>
            _walls.Add(Rect.MinMaxRect(x0 - Clearance, z0 - Clearance, x1 + Clearance, z1 + Clearance));

        void Corner(float x, float z)
        {
            var p = new Vector2(x, z);
            if (Clear(p, p)) _corners.Add(p);
        }

        static Vector2 Flat(Vector3 point) => new(point.x, point.z);
        static Vector3 Ground(Vector2 point) => new(point.x, 0f, point.y);

        public bool CanWalk(Vector3 from, Vector3 to) => Clear(Flat(from), Flat(to));

        bool Clear(Vector2 from, Vector2 to)
        {
            foreach (var wall in _walls)
            {
                float enter = 0f, exit = 1f;
                if (Clip(from.x, to.x, wall.xMin, wall.xMax, ref enter, ref exit) &&
                    Clip(from.y, to.y, wall.yMin, wall.yMax, ref enter, ref exit)) return false;
            }
            return true;
        }

        static bool Clip(float from, float to, float min, float max, ref float enter, ref float exit)
        {
            float delta = to - from;
            if (Mathf.Abs(delta) < 0.00001f) return from >= min && from <= max;
            float first = (min - from) / delta, last = (max - from) / delta;
            enter = Mathf.Max(enter, Mathf.Min(first, last));
            exit = Mathf.Min(exit, Mathf.Max(first, last));
            return enter <= exit;
        }

        public Vector3 NearestClear(Vector3 point)
        {
            if (CanWalk(point, point)) return point;
            for (int step = 1; step <= 5; step++)
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                var candidate = point + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (0.12f * step);
                if (CanWalk(candidate, candidate)) return candidate;
            }
            return point;
        }

        public bool FindPath(Vector3 start, Vector3 goal, List<Vector3> path)
        {
            path.Clear();
            var a = Flat(start);
            var b = Flat(NearestClear(goal));
            if (Clear(a, b))
            {
                path.Add(Ground(b));
                return true;
            }
            for (int i = 0; i < _corners.Count; i++)
            {
                _distance[i] = Clear(a, _corners[i]) ? Vector2.Distance(a, _corners[i]) : float.PositiveInfinity;
                _previous[i] = -1;
                _closed[i] = false;
            }
            int last = -1;
            while (true)
            {
                float best = float.PositiveInfinity;
                int current = -1;
                for (int i = 0; i < _corners.Count; i++)
                {
                    float cost = _distance[i] + Vector2.Distance(_corners[i], b);
                    if (_closed[i] || cost >= best) continue;
                    current = i;
                    best = cost;
                }
                if (current < 0) break;
                if (Clear(_corners[current], b)) { last = current; break; }
                _closed[current] = true;
                foreach (int next in _edges[current])
                {
                    float cost = _distance[current] + Vector2.Distance(_corners[current], _corners[next]);
                    if (cost >= _distance[next]) continue;
                    _distance[next] = cost;
                    _previous[next] = current;
                }
            }
            if (last < 0) return false;
            _reverse.Clear();
            _reverse.Add(Ground(b));
            for (int i = last; i >= 0; i = _previous[i]) _reverse.Add(Ground(_corners[i]));
            Vector3 previous = start;
            for (int i = _reverse.Count - 1; i > 0; i--)
            {
                var corner = _reverse[i];
                var next = _reverse[i - 1];
                var before = Vector3.MoveTowards(corner, previous, 0.28f);
                var after = Vector3.MoveTowards(corner, next, 0.28f);
                if (CanWalk(previous, before) && CanWalk(before, after) && CanWalk(after, next))
                {
                    path.Add(before);
                    path.Add(after);
                    previous = after;
                }
                else { path.Add(corner); previous = corner; }
            }
            path.Add(_reverse[0]);
            return true;
        }
    }
}
