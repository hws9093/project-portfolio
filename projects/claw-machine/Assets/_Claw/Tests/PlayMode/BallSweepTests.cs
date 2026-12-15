using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Claw.Tests
{
    public sealed class BallSweepTests
    {
        const int Seed = 90146, Attempts = 10;

        [UnityTest, Explicit("Shop 모양별 집기 실험"), Category("ShapeSweep"), Timeout(1_800_000)]
        public IEnumerator CompareShopFingerGeometryAcrossShapes() => RunTrials(checkClosure: false);

        [UnityTest]
        public IEnumerator ShopSlackTakeUp_ClosesEveryFingerByTenDegreesBeforeLifting() => RunTrials(checkClosure: true);

        static IEnumerator RunTrials(bool checkClosure)
        {
            float previousScale = Time.timeScale, previousStep = Time.fixedDeltaTime;
            int previousIterations = Physics.defaultSolverIterations, previousVelocityIterations = Physics.defaultSolverVelocityIterations;
            bool previousBackground = Application.runInBackground;
            Time.timeScale = 8f;
            Application.runInBackground = true;
            GameObject fixture = null;
            ClawTuning tuning = null;
            var comparisons = new[] { ("A", ShopFingerGeometry.Original, false), ("F", ShopFingerGeometry.Original, true),
                ("F+B", ShopFingerGeometry.InwardHook, true) };
            int attempts = checkClosure ? 1 : Attempts;
            var shapes = checkClosure ? new[] { PrizeShape.Ball } : (PrizeShape[])Enum.GetValues(typeof(PrizeShape));
            int shellLayer = ClawPhysicsLayers.Require(ClawPhysicsLayers.PrizeShell);
            var rows = new List<string>();
            var fixedStep = new WaitForFixedUpdate();
            try
            {
                yield return SceneManager.LoadSceneAsync(ShopLaunch.ShopScene);
                var run = Object.FindAnyObjectByType<ShopRun>();
                yield return Until(() => run.Cycle?.Phase == DayPhase.Morning, "Shop 준비");

                foreach (int index in new[] { 0, 2 })
                {
                    var source = run.cabinets[index];
                    float scale = source.transform.lossyScale.y;
                    bool mini = index == 0;
                    string kind = mini ? "mini" : "crane";
                    var expected = mini ? comparisons[2] : comparisons[1];
                    if (checkClosure)
                    {
                        Assert.That(source.machine.tuning.shopTakeUpSlackBeforeGrip, Is.True, "Shop 줄 걷기 기본값");
                        Assert.That(source.machine.fingers.All(finger => (finger.transform.Find("TipHook") != null) == mini),
                            Is.True, $"{kind}: Shop 갈고리 기본값");
                    }
                    var cases = checkClosure ? new[] { expected } : comparisons;
                    foreach (var shape in shapes)
                    foreach (var (label, geometry, takeUp) in cases)
                    {
                        tuning = Object.Instantiate(source.machine.tuning);
                        tuning.shopFingerGeometry = geometry;
                        tuning.shopMiniFingerGeometry = geometry;
                        tuning.shopTakeUpSlackBeforeGrip = takeUp;
                        fixture = new GameObject("Shape sweep fixture");
                        fixture.SetActive(false);
                        var built = ClawMachineBuilder.Build(fixture.transform, tuning, new Vector3(40f, 0f, 0f),
                            Quaternion.identity, spawnPrizes: false, fullLights: false,
                            shopExitGuardHeight: BalanceConfig.ExitGuardHeight / scale, shopMini: mini);
                        built.root.localScale = Vector3.one * scale;
                        fixture.SetActive(true);
                        Physics.SyncTransforms();
                        var machine = built.machine;
                        machine.RememberHomePose();
                        var hub = machine.clawBody.GetComponent<Collider>();
                        var hubProbe = hub.gameObject.AddComponent<BallSweepContacts>();
                        var fingerProbes = machine.fingers.Select(finger => finger.gameObject.AddComponent<BallSweepContacts>()).ToArray();
                        var tips = machine.fingers.Select(finger =>
                            (finger.transform.Find("TipHook") ?? finger.transform.Find("Tip")).GetComponent<BoxCollider>()).ToArray();
                        var random = new System.Random(Seed);
                        var template = Largest(shape);
                        int misses = 0, liftedDrops = 0, arrivals = 0, awards = 0;
                        for (int attempt = 0; attempt < attempts; attempt++)
                        {
                            machine.ReturnHomeImmediately();
                            hubProbe.Clear();
                            foreach (var probe in fingerProbes) probe.Clear();
                            float x = (float)(random.NextDouble() - 0.5) * 0.04f;
                            float yaw = random.Next(360);
                            Vector2 spot = machine.homeLocal + new Vector2(x, 0f);
                            Vector2 offset = (attempt % 5) switch
                            {
                                1 => Vector2.right, 2 => Vector2.left, 3 => Vector2.up, 4 => Vector2.down, _ => Vector2.zero
                            };
                            var prize = Place(template, spot, yaw);
                            var core = prize.GetComponentsInChildren<Collider>()
                                .Where(part => part.gameObject.layer != shellLayer)
                                .OrderByDescending(part => part.bounds.size.sqrMagnitude).First();
                            yield return new WaitForSeconds(0.6f);
                            var center = machine.transform.InverseTransformPoint(core.bounds.center);
                            Vector2 goal = new Vector2(center.x, center.z) + offset * 0.035f;
                            var aim = new Vector2(Mathf.Clamp(goal.x, machine.playMin.x, machine.playMax.x),
                                Mathf.Clamp(goal.y, machine.playMin.y, machine.playMax.y));
                            float restingY = prize.Body.worldCenterOfMass.y;
                            Assert.That(machine.StartRound(), Is.True);
                            yield return Until(() =>
                            {
                                var delta = aim - machine.GantryLocalXZ;
                                machine.SetMoveInput(Vector2.ClampMagnitude(delta * 12f, 1f));
                                return delta.sqrMagnitude <= 0.008f * 0.008f;
                            }, $"{shape} 조준");
                            machine.SetMoveInput(Vector2.zero);

                            bool slack = false;
                            float slackRope = 0f, slackTime = 0f;
                            void MarkSlack()
                            {
                                slack = true;
                                slackRope = machine.RopeLength;
                                slackTime = Time.fixedTime;
                            }
                            machine.Touched += MarkSlack;
                            try
                            {
                                Assert.That(machine.RequestDrop(), Is.True);
                                yield return Until(() => machine.State == ClawState.Grabbing, $"{shape} 하강 완료");
                            }
                            finally { machine.Touched -= MarkSlack; }

                            string startGeometry = Geometry();
                            var openAngles = machine.fingers.Select(finger => finger.angle).ToArray();
                            float ropeAtStop = machine.RopeLength;
                            float takeUpSeconds = slack ? Time.fixedTime - slackTime : 0f;
                            string stopContacts = Contacts();
                            yield return Until(() => machine.State == ClawState.Ascending, $"{shape} 닫힘 완료");
                            string endGeometry = Geometry();
                            string endContacts = Contacts();
                            var angleChanges = machine.fingers.Select((finger, fingerIndex) => finger.angle - openAngles[fingerIndex]).ToArray();
                            if (checkClosure)
                            {
                                Debug.Log($"[BallSweep] closure regression {kind}; slack={slack}; " +
                                    $"reel={(slackRope - ropeAtStop) * scale * 1000f:F1}mm over {takeUpSeconds:F3}s; closed={Triple(angleChanges)}deg");
                                Assert.That(slack, Is.True, $"{kind}: 바닥 위 공에서 줄 처짐 감지");
                                Assert.That(angleChanges, Is.All.GreaterThanOrEqualTo(10f), $"{kind}: 상승 전 손가락별 닫힘");
                            }
                            var blockers = string.Join(" / ", fingerProbes.Select((probe, finger) =>
                                Mathf.Abs(machine.fingers[finger].angle - tuning.fingerClosedAngle) <= 1.5f
                                    ? "limit" : probe.Describe(prize)));

                            float peakLift = 0f;
                            string lastContact = null;
                            float lastContactAt = 0f, fallingAt = float.NaN;
                            float liftedAt = Time.fixedTime;
                            float deadline = Time.realtimeSinceStartup + 30f;
                            while (machine.State != ClawState.Releasing)
                            {
                                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), $"{shape} 상승과 운반");
                                if (machine.HasPrizeContact(prize))
                                {
                                    peakLift = Mathf.Max(peakLift, (prize.Body.worldCenterOfMass.y - restingY) / scale);
                                    if (shape == PrizeShape.Penguin)
                                    {
                                        lastContactAt = Time.fixedTime - liftedAt;
                                        lastContact = ContactPoints();
                                        fallingAt = float.NaN;
                                    }
                                }
                                else if (shape == PrizeShape.Penguin && lastContact != null &&
                                    float.IsNaN(fallingAt) && prize.Body.linearVelocity.y < 0f)
                                    fallingAt = Time.fixedTime - liftedAt;
                                yield return fixedStep;
                            }
                            bool arrived = machine.HasPrizeContact(prize);
                            yield return Until(() => machine.State == ClawState.Idle, $"{shape} 판 종료");
                            if (prize.Won) awards++;
                            if (arrived || prize.Won) arrivals++;
                            else if (peakLift >= 0.04f) liftedDrops++;
                            else misses++;

                            Debug.Log($"[ShapeSweep] {shape}/{label}/{kind} trial={attempt + 1:D2} seed={Seed} " +
                                $"aim={aim:F3} stop={(slack ? "rope slack" : "rope limit")} rope={ropeAtStop:F4}m " +
                                $"takeUp={takeUpSeconds:F3}s closed={Triple(angleChanges)}deg " +
                                $"stopContacts={stopContacts}; grabStart {startGeometry}; grabEnd {endGeometry}; " +
                                $"endContacts={endContacts}; fingerStops={blockers}; lift={peakLift:F3}m arrived={arrived || prize.Won} awarded={prize.Won}");
                            if (shape == PrizeShape.Penguin)
                                Debug.Log($"[ShapeSweep] Penguin/{label}/{kind} trial={attempt + 1:D2} " +
                                    $"lastLiftContactAt={lastContactAt:F3}s firstContactlessFallAt={fallingAt:F3}s " +
                                    $"contactsInPrizeLocalMm={lastContact ?? "none"}");
                            Object.Destroy(prize.gameObject);
                            yield return null;

                            string Geometry()
                            {
                                var bounds = core.bounds;
                                var ends = tips.Select(tip => tip.transform.TransformPoint(tip.center + Vector3.down * (tip.size.y * 0.5f))).ToArray();
                                float minGap = Mathf.Min(HorizontalGap(0, 1), HorizontalGap(0, 2), HorizontalGap(1, 2));
                                float floor = built.root.TransformPoint(Vector3.up * ClawMachineBuilder.FloorY).y;
                                return $"hubMinusCoreTop={(hub.bounds.min.y - bounds.max.y) * 1000f:F1}mm " +
                                    $"tipEndsAboveFloor={Triple(ends.Select(end => (end.y - floor) * 1000f))}mm " +
                                    $"tipEndsMinusCoreCenter={Triple(ends.Select(end => (end.y - bounds.center.y) * 1000f))}mm " +
                                    $"minTipEndGap={minGap * 1000f:F1}mm hingeAngles={Triple(machine.fingers.Select(finger => finger.angle))}deg";
                                float HorizontalGap(int a, int b) => Vector3.ProjectOnPlane(ends[a] - ends[b], Vector3.up).magnitude;
                            }

                            string Contacts() => $"hub[{hubProbe.Describe(prize)}] " +
                                string.Join(" ", fingerProbes.Select((probe, finger) => $"finger{finger}[{probe.Describe(prize)}]"));
                            string ContactPoints() => $"hub[{hubProbe.Describe(prize, includePoints: true)}] " +
                                string.Join(" ", fingerProbes.Select((probe, finger) =>
                                    $"finger{finger}[{probe.Describe(prize, includePoints: true)}]"));
                        }
                        rows.Add($"[ShapeSweep] | {shape} | {label} | {kind} | {attempts} | {misses} | {liftedDrops} | {arrivals} | {awards} |");
                        Object.Destroy(fixture);
                        Object.Destroy(tuning);
                        yield return null;
                        fixture = null;
                        tuning = null;

                        Prize Place(Prize template, Vector2 spot, float yaw)
                        {
                            var position = built.root.TransformPoint(new Vector3(spot.x, ClawMachineBuilder.FloorY + 0.2f, spot.y));
                            var prize = Object.Instantiate(template, position, Quaternion.Euler(0f, yaw, 0f), built.root);
                            prize.transform.localScale = template.transform.localScale;
                            prize.gameObject.SetActive(true);
                            Physics.SyncTransforms();
                            float floor = built.root.TransformPoint(Vector3.up * ClawMachineBuilder.FloorY).y;
                            position.y += floor + 0.001f - prize.GetComponentsInChildren<Collider>().Min(part => part.bounds.min.y);
                            prize.transform.position = prize.Body.position = position;
                            prize.Body.isKinematic = false;
                            prize.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                            Physics.SyncTransforms();
                            return prize;
                        }
                    }

                    Prize Largest(PrizeShape shape) => source.startingPrizes.Where(prize => prize.Definition.shape == shape)
                        .OrderByDescending(prize => prize.transform.localScale.x).First();
                }
                Debug.Log("[ShapeSweep] | shape | candidate | cabinet | trials | missed | lifted and dropped | arrived at release or chute | awarded |");
                foreach (string row in rows) Debug.Log(row);
            }
            finally
            {
                if (fixture != null) Object.Destroy(fixture);
                if (tuning != null) Object.Destroy(tuning);
                Time.timeScale = previousScale;
                Time.fixedDeltaTime = previousStep;
                Physics.defaultSolverIterations = previousIterations;
                Physics.defaultSolverVelocityIterations = previousVelocityIterations;
                Application.runInBackground = previousBackground;
            }
        }

        static string Triple(IEnumerable<float> values) => "[" + string.Join(",", values.Select(value => value.ToString("F1"))) + "]";

        static IEnumerator Until(Func<bool> condition, string phase)
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            var tick = new WaitForFixedUpdate();
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), phase);
                yield return tick;
            }
        }
    }

    public sealed class BallSweepContacts : MonoBehaviour
    {
        readonly Dictionary<Collider, List<ContactPoint>> _parts = new();
        public void Clear() => _parts.Clear();
        public bool Touches(Prize target) => _parts.Keys.Any(part =>
            part != null && part.enabled && part.gameObject.activeInHierarchy && part.attachedRigidbody == target.Body);
        void OnCollisionEnter(Collision hit) => Record(hit);
        void OnCollisionStay(Collision hit) => Record(hit);
        void OnCollisionExit(Collision hit) => _parts.Remove(hit.collider);

        void Record(Collision hit)
        {
            if (hit.contactCount == 0) return;
            if (!_parts.TryGetValue(hit.collider, out var points))
            {
                points = new List<ContactPoint>(hit.contactCount);
                _parts.Add(hit.collider, points);
            }
            points.Clear();
            for (int i = 0; i < hit.contactCount; i++) points.Add(hit.GetContact(i));
        }

        public string Describe(Prize target, bool includePoints = false)
        {
            var contacts = _parts.Where(pair => pair.Key != null && pair.Key.enabled && pair.Key.gameObject.activeInHierarchy)
                .SelectMany(pair => pair.Value.Select(point => DescribePoint(pair.Key, point)))
                .Distinct().OrderBy(label => label).ToArray();
            return contacts.Length == 0 ? "none" : string.Join("+", contacts);

            string DescribePoint(Collider other, ContactPoint point)
            {
                var prize = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<Prize>() : null;
                string otherLabel = other.name.StartsWith("Slab", StringComparison.Ordinal) ? $"floor:{other.name}" : other.name;
                if (prize != null) otherLabel = $"{prize.Definition.shape}/{other.name}";
                if (includePoints && prize == target)
                    otherLabel += $"@{target.transform.InverseTransformPoint(point.point) * 1000f:F1}";
                return $"{point.thisCollider.name}:{otherLabel}";
            }
        }
    }
}
