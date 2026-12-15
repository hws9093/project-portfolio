using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace Claw
{
    public sealed class CustomerClawPilot
    {
        const float ExpertAimTolerance = 0.002f;
        readonly ClawMachine _machine;
        readonly Vector2 _target;
        readonly float _travelUntil, _dropAt, _tolerance;
        float _elapsed;

        public Prize TargetPrize { get; }
        public int? TargetUid { get; }
        public Vector2 TargetLocalXZ => _target;
        public bool UsedFarEdge { get; }
        public Vector2 MoveInput { get; private set; }
        public bool DropPressed { get; private set; }

        public CustomerClawPilot(ShopPrizes cabinet, CustomerPlan plan, System.Random random)
        {
            _machine = cabinet.machine;
            _tolerance = plan.kind == CustomerKind.Expert ? ExpertAimTolerance : BalanceConfig.AimTolerance;
            _target = ChooseTarget(cabinet, plan, random, out var selected, out bool usedFarEdge);
            TargetPrize = selected?.Prize;
            TargetUid = selected?.State.uid;
            UsedFarEdge = usedFarEdge;
            _travelUntil = BalanceConfig.AimSeconds - (BalanceConfig.AimPauseMin + BalanceConfig.AimPauseMax) * 0.5f;
            _dropAt = _travelUntil + BalanceConfig.Between(random, BalanceConfig.AimPauseMin, BalanceConfig.AimPauseMax);
        }

        public void Tick(float seconds)
        {
            if (_machine.State != ClawState.Moving) return;
            _elapsed += seconds;
            var delta = _target - _machine.GantryLocalXZ;
            var input = Vector2.zero;
            if (_elapsed < _dropAt && delta.sqrMagnitude > _tolerance * _tolerance)
            {
                float timeLeft = Mathf.Max(seconds, _travelUntil - _elapsed);
                float magnitude = Mathf.Clamp01((Mathf.Abs(delta.x) + Mathf.Abs(delta.y)) /
                    (timeLeft * _machine.tuning.gantryMaxSpeed));
                if (Mathf.Abs(delta.x) > _tolerance) input.x = Mathf.Sign(delta.x) * magnitude;
                else input.y = Mathf.Sign(delta.y) * magnitude;
            }
            MoveInput = input;
            _machine.SetMoveInput(input);
            if (_elapsed >= _dropAt) DropPressed = _machine.RequestDrop();
        }

        public static Vector2 ChooseTarget(ShopPrizes cabinet, CustomerPlan plan, System.Random random) =>
            ChooseTarget(cabinet, plan, random, out _, out _);

        static Vector2 ChooseTarget(ShopPrizes cabinet, CustomerPlan plan, System.Random random,
            out Target? selected, out bool usedFarEdge)
        {
            selected = null;
            usedFarEdge = false;
            var machine = cabinet.machine;
            var frame = machine.transform;
            using var pooled = ListPool<Target>.Get(out var candidates);
            if (candidates.Capacity < cabinet.Displayed.Count) candidates.Capacity = cabinet.Displayed.Count;
            var display = cabinet.EnumerateDisplayed();
            while (display.MoveNext())
            {
                var pair = display.Current;
                var prize = pair.Key;
                var local = frame.InverseTransformPoint(prize.Body.worldCenterOfMass);
                var flat = new Vector2(local.x, local.z);
                candidates.Add(new Target(prize, pair.Value, flat, Vector2.Distance(flat, machine.exitLocal)));
            }

            var target = machine.homeLocal;
            if (candidates.Count > 0)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    var candidate = candidates[i];
                    float close = Mathf.Max(0f, 1f - candidate.Distance / (ClawMachineBuilder.InnerX * 2f));
                    var up = frame.InverseTransformDirection(candidate.Prize.transform.up);
                    bool standing = Mathf.Abs(up.y) > Mathf.Sqrt(0.5f);
                    bool covered = IsCovered(candidates, candidate, frame.up);
                    candidate.Score = close * (covered ? BalanceConfig.AimCoveredScore : 1f) *
                        (standing ? BalanceConfig.AimStandingScore : 1f);
                    if (plan.kind != CustomerKind.Expert) candidate.Score *= BalanceConfig.Popularity(candidate.State.line);
                    candidates[i] = candidate;
                }

                if (plan.kind == CustomerKind.Expert) ScoreApproach(candidates, machine);
                candidates.Sort(CompareTargets);
                int index = plan.kind == CustomerKind.Expert ? 0 : random.Next(Math.Min(BalanceConfig.CustomerChoices, candidates.Count));
                var chosen = candidates[index];
                selected = chosen;
                target = chosen.Center;
                if (plan.kind == CustomerKind.Expert && random.NextDouble() < BalanceConfig.ExpertFarEdgeChance)
                {
                    target = FarEdge(chosen, machine);
                    usedFarEdge = target != chosen.Center;
                }
            }

            var error = frame.InverseTransformVector(frame.rotation * new Vector3(plan.aimX, 0f, plan.aimZ));
            return ClampToTravel(target + new Vector2(error.x, error.z), machine);
        }

        static void ScoreApproach(List<Target> candidates, ClawMachine machine)
        {
            // The center ray can be clear while the open fingers would hit a higher prize or an exit guard.
            float scale = machine.transform.lossyScale.x;
            var pivot = machine.fingers[0].transform.position - machine.clawBody.position;
            float opening = -machine.tuning.fingerOpenAngle * Mathf.Deg2Rad;
            float fingerReach = new Vector2(pivot.x, pivot.z).magnitude +
                Mathf.Sin(opening) * ClawMachineBuilder.UpperLength * scale;
            var side = machine.transform.Find("PlayFloor/ExitLipSide")?.GetComponent<BoxCollider>();
            var back = machine.transform.Find("PlayFloor/ExitLipBack")?.GetComponent<BoxCollider>();
            float reachSquared = fingerReach * fingerReach;
            for (int i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                var center = candidate.Prize.Body.worldCenterOfMass;
                float wallHeight = Mathf.Max(GuardHeight(side, center, reachSquared), GuardHeight(back, center, reachSquared));
                float above = Mathf.Max(0f, wallHeight - center.y);
                foreach (var other in candidates)
                {
                    if (other.Prize == candidate.Prize || other.Bounds.max.y <= candidate.Bounds.max.y ||
                        HorizontalDistanceSquared(other.Bounds, center) >= reachSquared) continue;
                    above = Mathf.Max(above, other.Bounds.max.y - candidate.Bounds.max.y);
                }
                float obstructed = above / Mathf.Max(0.01f * scale, candidate.Bounds.extents.y);
                float beyondTravel = Vector2.Distance(candidate.Center, ClampToTravel(candidate.Center, machine));
                // Greater friction and less mass make a prize easier to keep in the same grip.
                var definition = candidate.Prize.Definition;
                float gripSuitability = definition == null ? 1f :
                    Mathf.Sqrt(definition.dynamicFriction / candidate.Prize.Body.mass);
                candidate.Score *= gripSuitability / ((1f + obstructed * obstructed) *
                    (1f + beyondTravel / ClawMachineBuilder.UpperLength));
                candidates[i] = candidate;
            }
        }

        static float GuardHeight(BoxCollider guard, Vector3 center, float reachSquared)
        {
            if (guard == null) return 0f;
            var point = center;
            point.y = guard.bounds.center.y;
            var closest = guard.ClosestPoint(point);
            float dx = closest.x - center.x, dz = closest.z - center.z;
            return dx * dx + dz * dz < reachSquared ? guard.bounds.max.y : 0f;
        }

        static float HorizontalDistanceSquared(Bounds bounds, Vector3 center)
        {
            float x = Mathf.Max(0f, Mathf.Abs(bounds.center.x - center.x) - bounds.extents.x);
            float z = Mathf.Max(0f, Mathf.Abs(bounds.center.z - center.z) - bounds.extents.z);
            return x * x + z * z;
        }

        static Vector2 ClampToTravel(Vector2 target, ClawMachine machine) =>
            new(Mathf.Clamp(target.x, machine.playMin.x, machine.playMax.x),
                Mathf.Clamp(target.y, machine.playMin.y, machine.playMax.y));

        static bool IsCovered(List<Target> candidates, Target candidate, Vector3 up)
        {
            var ray = new Ray(candidate.Prize.Body.worldCenterOfMass, up);
            foreach (var other in candidates)
            {
                if (other.Prize == candidate.Prize || !other.Bounds.IntersectRay(ray)) continue;
                foreach (var collider in other.Colliders)
                    if (collider.Raycast(ray, out _, float.PositiveInfinity)) return true;
            }
            return false;
        }

        static Vector2 FarEdge(Target target, ClawMachine machine)
        {
            var away = (target.Center - machine.exitLocal).normalized;
            if (away == Vector2.zero) return target.Center;
            var direction = machine.transform.TransformDirection(new Vector3(away.x, 0f, away.y));
            float span = target.Bounds.size.magnitude;
            var ray = new Ray(target.Prize.Body.worldCenterOfMass + direction * span, -direction);
            float closest = span;
            Vector2 result = target.Center;
            foreach (var collider in target.Colliders)
            {
                if (!collider.Raycast(ray, out var hit, closest)) continue;
                var local = machine.transform.InverseTransformPoint(hit.point);
                result = new Vector2(local.x, local.z);
                closest = hit.distance;
            }
            return result;
        }

        static int CompareTargets(Target a, Target b)
        {
            int score = b.Score.CompareTo(a.Score);
            if (score != 0) return score;
            int distance = a.Distance.CompareTo(b.Distance);
            return distance == 0 ? a.State.uid.CompareTo(b.State.uid) : distance;
        }

        struct Target
        {
            public readonly Prize Prize;
            public readonly PrizeState State;
            public readonly Vector2 Center;
            public readonly float Distance;
            public readonly Collider[] Colliders;
            public readonly Bounds Bounds;
            public float Score;

            public Target(Prize prize, PrizeState state, Vector2 center, float distance)
            {
                Prize = prize;
                State = state;
                Center = center;
                Distance = distance;
                Score = 0f;
                Colliders = prize.AimColliders;
                Bounds = new Bounds(prize.Body.worldCenterOfMass, Vector3.zero);
                foreach (var collider in Colliders) Bounds.Encapsulate(collider.bounds);
            }
        }
    }
}
