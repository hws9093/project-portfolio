using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Claw.Tests
{
    public sealed class ShopCabinetContainmentTests
    {
        [UnityTest]
        public IEnumerator SixCabinets_ContainPrizes_AtStartupDuring48RoundsAndAfterReload()
        {
            float previousScale = Time.timeScale;
            bool previousBackground = Application.runInBackground;
            string root = Path.Combine(Application.dataPath, "..", "Logs", "shop-containment-fixtures", Guid.NewGuid().ToString("N"));
            Time.timeScale = 10f;
            Application.runInBackground = true;
            ShopContainmentProbe probe = null;
            string phase = "startup";
            int overlappingPairs = 0;
            void OnLoad(Scene scene, LoadSceneMode mode)
            {
                if (scene.name != "Shop") return;
                var loaded = Object.FindAnyObjectByType<ShopRun>();
                probe = loaded.gameObject.AddComponent<ShopContainmentProbe>();
                probe.Watch(loaded, phase);
                if (phase == "startup") overlappingPairs = ReportInitialOverlaps(loaded);
            }
            SceneManager.sceneLoaded += OnLoad;
            try
            {
                yield return SceneManager.LoadSceneAsync("Shop");
                var run = Object.FindAnyObjectByType<ShopRun>();
                Assert.That(run.cabinets.Length, Is.EqualTo(6));
                yield return WaitFor(() => run.Cycle?.Phase == DayPhase.Morning, "첫 아침");
                yield return WaitTicks(probe, 10f);
                int startupRepairs = run.RecoveredPrizes;
                string startup = probe.Report();
                Assert.That(run.Cycle.State.machines.Select(cabinet => cabinet.prizes.Count),
                    Is.EqualTo(run.Cycle.State.machines.Select(cabinet => cabinet.IsMini ? BalanceConfig.MiniPrizes : BalanceConfig.CranePrizes)));
                Assert.That(run.cabinets.All(cabinet => cabinet.hasBakedPile && cabinet.AllPrizesSleeping), Is.True);
                Assert.That(probe.MaxCabinetSpeeds, Has.All.LessThan(0.05f), "시작 10초 동안 상품의 최대 속도(m/s)");
                Assert.That(probe.PeakAwake, Is.Zero, "시작 10초 동안 잠든 더미가 깨어나면 배치 겹침을 다시 확인해야 함");
                Assert.That(ReportInitialOverlaps(run), Is.Zero, "10초 뒤 인형끼리 또는 유리·가림벽과 겹침");
                Assert.That(probe.Awards, Is.Zero, "시작 10초 동안 출구로 들어간 상품");

                probe.Begin("rounds");
                var machines = run.cabinets.Select(cabinet => cabinet.machine).ToArray();
                for (int direction = 0; direction < 4; direction++)
                for (int round = 0; round < 2; round++)
                {
                    yield return DriveAndDrop(machines, direction);
                    // Match the Shop's normal payout window before measuring an idle gap between rounds.
                    int payoutDeadline = probe.Ticks + Mathf.CeilToInt(BalanceConfig.RoundPrizeWait / Time.fixedDeltaTime);
                    yield return WaitFor(() => probe.Ticks >= payoutDeadline || run.cabinets.All(cabinet => cabinet.AllPrizesSleeping),
                        "판의 정상 출구 정산");
                    int awards = probe.Awards;
                    yield return WaitTicks(probe, 1f);
                    Assert.That(probe.Awards, Is.EqualTo(awards), $"방향 {direction}, {round + 1}번째 판이 끝나고 1초 동안 출구로 들어간 상품");
                }
                string rounds = probe.Report();

                // Save the real cabinet poses after all 48 rounds and restore into a fresh Shop instance.
                foreach (var cabinet in run.cabinets) cabinet.Capture();
                var inertia = run.cabinets.Select(cabinet => cabinet.startingPrizes
                    .Select(prize => (prize.Body.inertiaTensor, prize.Body.inertiaTensorRotation)).ToArray()).ToArray();
                var tree = new SaveTree(root, 1);
                var saved = tree.SaveMorning(run.Cycle.State, null);
                phase = "restore";
                Assert.That(ShopLaunch.Continue(tree, saved.nodeId, out _), Is.True);
                yield return WaitFor(() => run == null && probe != null && probe.Phase == "restore", "Shop 다시 열기");
                var restored = Object.FindAnyObjectByType<ShopRun>();
                yield return WaitFor(() => restored.Cycle?.Phase == DayPhase.Morning, "저장 복원");
                yield return WaitTicks(probe, 10f);
                string restore = probe.Report();
                AssertRestoredShellInertia(restored, inertia);
                Debug.Log($"[ShopContainment] startup repairs={startupRepairs}; restore repairs={restored.RecoveredPrizes}; " +
                    $"restore max drift={restored.MaxPrizeDrift:F4}m");
                Assert.That(startup, Is.Empty, "초기 배치에서 경계 이탈");
                Assert.That(rounds, Is.Empty, "집게 조작 중 경계 이탈");
                Assert.That(restore, Is.Empty, "저장 복원 뒤 경계 이탈");
                Assert.That(overlappingPairs, Is.Zero, "첫 물리 틱 이전 상품끼리 또는 상품과 유리가 겹침");
                Assert.That(startupRepairs, Is.Zero, "생성 직후 안전 복구");
                Assert.That(restored.RecoveredPrizes, Is.Zero, "복원 직후 안전 복구");
            }
            finally
            {
                SceneManager.sceneLoaded -= OnLoad;
                Time.timeScale = previousScale;
                Application.runInBackground = previousBackground;
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

#if UNITY_EDITOR
        [Test]
        public void GuardCapPenetration_UsesThicknessAndRejectsActualFourMillimeterOverlap()
        {
            var cap = new Bounds(Vector3.zero, new Vector3(0.007f, 0.001f, 0.208f));
            Assert.That(CabinetExteriorProbe.GuardPenetration(cap, 0, new Vector3(0.003f, 0f, 0.063f)),
                Is.EqualTo(0.0005f).Within(0.00001f));
            Assert.That(CabinetExteriorProbe.GuardPenetration(cap, 0, new Vector3(-0.0005f, 0f, 0.063f)),
                Is.GreaterThan(PrizeMeshGeometry.AllowedProtrusion));
            Assert.That(CabinetExteriorProbe.GuardPenetration(cap, 0, new Vector3(0f, 0.002f, 0.063f)), Is.Zero);
        }

        [UnityTest]
        public IEnumerator StandardAndMini_PrizeLyingOnFloorByFrontRailClearsExteriorMesh()
        {
            yield return SceneManager.LoadSceneAsync("Shop");
            var run = Object.FindAnyObjectByType<ShopRun>();
            yield return WaitFor(() => run.Cycle?.Phase == DayPhase.Morning, "첫 아침");
            var cabinets = new[] { run.cabinets[0], run.cabinets[2] };
            var fixtures = new GameObject("Front rail regression fixtures");
            var restore = new List<Action>();
            try
            {
                foreach (var cabinet in cabinets)
                {
                    var prize = cabinet.startingPrizes.First(piece => piece.Definition.shape == PrizeShape.Bunny);
                    var body = prize.Body;
                    var oldPose = new Pose(body.position, body.rotation);
                    var oldMode = body.collisionDetectionMode;
                    bool wasKinematic = body.isKinematic;
                    restore.Add(() =>
                    {
                        body.position = oldPose.position;
                        body.rotation = oldPose.rotation;
                        prize.transform.SetPositionAndRotation(oldPose.position, oldPose.rotation);
                        body.isKinematic = wasKinematic;
                        body.collisionDetectionMode = oldMode;
                    });
                    body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                    body.isKinematic = true;
                    var pose = PrizeMeshGeometry.FrontRailPose(cabinet.machine.transform, prize);
                    body.position = pose.position;
                    body.rotation = pose.rotation;
                    prize.transform.SetPositionAndRotation(pose.position, pose.rotation);
                    foreach (var other in cabinet.startingPrizes)
                    {
                        if (other == prize || !other.gameObject.activeSelf) continue;
                        other.gameObject.SetActive(false);
                        restore.Add(() => other.gameObject.SetActive(true));
                    }
                }
                var probe = new PrizeGlassProbe(cabinets, fixtures.transform);
                probe.Reset();
                probe.Sample(false, 0);
                probe.Sample(true, 0);
                Assert.That(probe.Report("front rail / lying on floor"), Is.Empty);
            }
            finally
            {
                foreach (var reset in restore) reset();
                Object.Destroy(fixtures);
            }
        }
#endif

        static void AssertRestoredShellInertia(ShopRun restored, (Vector3 tensor, Quaternion rotation)[][] expected)
        {
            int checkedCount = 0;
            int shellLayer = ClawPhysicsLayers.Require(ClawPhysicsLayers.PrizeShell);
            for (int cabinet = 0; cabinet < restored.cabinets.Length; cabinet++)
            {
                var prizes = restored.cabinets[cabinet].startingPrizes;
                for (int slot = 0; slot < prizes.Length; slot++)
                {
                    var prize = prizes[slot];
                    var coverage = prize.transform.Find("Colliders/ModelCoverage");
                    if (!prize.gameObject.activeSelf || coverage == null || coverage.childCount == 0) continue;
                    foreach (Transform band in coverage)
                        Assert.That(band.gameObject.layer, Is.EqualTo(shellLayer), prize.name);
                    Assert.That(prize.Body.automaticInertiaTensor, Is.False, prize.name);
                    Assert.That(Vector3.Distance(prize.Body.inertiaTensor, expected[cabinet][slot].tensor),
                        Is.LessThan(0.000001f), prize.name);
                    Assert.That(Quaternion.Angle(prize.Body.inertiaTensorRotation, expected[cabinet][slot].rotation),
                        Is.LessThan(0.01f), prize.name);
                    checkedCount++;
                }
            }
            Assert.That(checkedCount, Is.GreaterThan(0), "보완 박스를 가진 복원 상품이 필요함");
            Debug.Log($"[PrizeShell] restored inertia checked={checkedCount}");
        }

        [UnityTest, Timeout(900_000)]
        public IEnumerator ShopClaw_ReleasesEveryArrivingPrize_WithTenArrivalsAcrossAtLeastTwoShapes() => MeasureActualPickup(false);

        [UnityTest, Timeout(900_000)]
        public IEnumerator ShopClaw_WellAimedPickup_MeetsMinimumArrivalRateForEveryShape() => MeasureActualPickup(true);

        [UnityTest, Timeout(900_000)]
        public IEnumerator MiniClaw_ActuallyGrabsPrizeAndCarriesItOverGuard() => MeasureActualPickup(false, miniGuard: true);

        static IEnumerator MeasureActualPickup(bool measureRates, bool miniGuard = false)
        {
            float previousScale = Time.timeScale;
            bool previousBackground = Application.runInBackground;
            Time.timeScale = 8f;
            Application.runInBackground = true;
            Prize specimen = null;
            ClawMachine machine = null;
            ClawTuning shopTuning = null, baselineTuning = null;
            Action<int, string> report = null;
            try
            {
                yield return SceneManager.LoadSceneAsync("Shop");
                var run = Object.FindAnyObjectByType<ShopRun>();
                yield return WaitFor(() => run.Cycle?.Phase == DayPhase.Morning, "첫 아침");
                var shapes = miniGuard ? new[] { PrizeShape.Bear } : (PrizeShape[])Enum.GetValues(typeof(PrizeShape));
                var failures = new List<string>();
                var shapesWithArrivals = new HashSet<PrizeShape>();
                var totals = new Dictionary<PrizeShape, (int Attempts, int Missed, int Dropped, int Arrived)>();
                int totalArrivals = 0;
                bool miniAwarded = false;
                if (measureRates)
                {
                    baselineTuning = Object.Instantiate(run.cabinets[2].machine.tuning);
                    baselineTuning.fingerOpenAngle = -32f;
                    baselineTuning.fingerClosedAngle = 24f;
                    baselineTuning.grip.holdStrength = 0.35f;
                    baselineTuning.grip.exitStrength = 0.25f;
                    baselineTuning.grip.weakenDuration = 0.5f;
                }
                var indexes = measureRates ? new[] { 2, 0 } : new[] { miniGuard ? 0 : 2 };
                foreach (int index in indexes)
                    yield return MeasureCabinet(run.cabinets[index], index == 0 ? "mini" : "crane");
                if (miniGuard)
                {
                    Assert.That(miniAwarded, Is.True, "미니의 실제 집기로 가림벽을 넘어 경품을 획득해야 함");
                    yield break;
                }
                if (measureRates)
                {
                    foreach (var shape in shapes)
                    {
                        var total = totals[shape];
                        float rate = (float)total.Arrived / total.Attempts;
                        Debug.Log($"[PickupRate] | shop | all | {shape} | {total.Attempts} | {total.Missed} | {total.Dropped} | {total.Arrived} | {rate:P1} |");
                        float minRate = shape == PrizeShape.Ball ? 0.05f : 0.15f;
                        if (rate < minRate) failures.Add($"{shape}: 전체 출구 도착률 {rate:P1} (하한 {minRate:P0})");
                    }
                }
                Debug.Log($"[ReleaseTrace] total arrivals={totalArrivals}; shapesWithArrivals={shapesWithArrivals.Count}");
                if (shapesWithArrivals.Count < 2) failures.Add($"출구에 도착한 모양: {shapesWithArrivals.Count}종, 최소 2종");
                if (totalArrivals < 10) failures.Add($"출구에 실제 운반된 표본: {totalArrivals}회, 최소 10회");
                Assert.That(failures, Is.Empty, string.Join("\n", failures));

                IEnumerator MeasureCabinet(ShopPrizes cabinet, string kind)
                {
                    machine = cabinet.machine;
                    shopTuning = machine.tuning;
                    if (miniGuard) Assert.That(machine.transform.lossyScale.y, Is.EqualTo(BalanceConfig.MiniScale).Within(0.001f));
                    float guardTop = GuardTop(cabinet);
                    Assert.That(machine.waitForEmptyRelease, Is.True, "Shop 씬을 다시 생성하세요");
                    foreach (var prize in cabinet.startingPrizes) prize.gameObject.SetActive(false);
                    foreach (var shape in shapes)
                    {
                        var template = cabinet.startingPrizes.Where(prize => prize.Definition.shape == shape)
                            .OrderByDescending(prize => prize.transform.localScale.x).First();
                        int arrivals = 0, retained = 0;
                        bool compareBaseline = measureRates && (shape is PrizeShape.Bunny or PrizeShape.Cushion);
                        for (int mode = measureRates && !compareBaseline ? 1 : 0;
                            mode < 2 && !miniAwarded && (measureRates || arrivals < 5); mode++)
                        {
                            bool baseline = measureRates && mode == 0;
                            machine.tuning = baseline ? baselineTuning : shopTuning;
                            bool aimAtSettledBody = measureRates || mode == 1;
                            string aimMode = aimAtSettledBody ? "settled-body" : "home";
                            string profile = baseline ? "baseline-tuning" : "shop";
                            int attempts = 0, missed = 0, dropped = 0, arrived = 0;
                            int sampleLimit = baseline || miniGuard ? 5 : 25;
                            for (int attempt = 0; attempt < sampleLimit && !miniAwarded && (measureRates || arrivals < 5); attempt++)
                            {
                                attempts++;
                                machine.ReturnHomeImmediately();
                                specimen = Object.Instantiate(template, template.transform.parent);
                                var local = machine.homeLocal + new Vector2((attempt % 5 - 2) * 0.009f, 0f);
                                var rotation = machine.transform.rotation * Quaternion.Euler(0f, attempt / 5 * 24f, 0f);
                                var spot = machine.transform.TransformPoint(new Vector3(local.x, ClawMachineBuilder.FloorY + 0.20f, local.y));
                                specimen.transform.SetPositionAndRotation(spot, rotation);
                                specimen.gameObject.SetActive(true);
                                Physics.SyncTransforms();
                                var body = specimen.Body;
                                var core = specimen.GetComponentsInChildren<Collider>()
                                    .Where(c => c.gameObject.layer != ClawPhysicsLayers.Require(ClawPhysicsLayers.PrizeShell))
                                    .OrderByDescending(c => c.bounds.size.sqrMagnitude).First();
                                float floor = machine.transform.TransformPoint(Vector3.up * ClawMachineBuilder.FloorY).y;
                                spot.y += floor + 0.001f - specimen.GetComponentsInChildren<Collider>().Min(c => c.bounds.min.y);
                                specimen.transform.position = spot;
                                body.position = spot;
                                body.isKinematic = false;
                                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                                Physics.SyncTransforms();
                                yield return new WaitForSeconds(0.55f);

                                int sample = attempt + 1;
                                report = (remaining, details) => Debug.Log($"[ReleaseTrace] shape={shape}; aim={aimMode}; attempt={sample}; " +
                                    $"state={machine.State}; atExit={machine.PrizesAtReleaseStart}; stillOnClaw={remaining}; {details}");
                                machine.ReleaseContactReport += report;
                                Assert.That(machine.StartRound(), Is.True);
                                var target = machine.transform.InverseTransformPoint(core.bounds.center);
                                if (aimAtSettledBody)
                                {
                                    var goal = new Vector2(Mathf.Clamp(target.x, machine.playMin.x, machine.playMax.x),
                                        Mathf.Clamp(target.z, machine.playMin.y, machine.playMax.y));
                                    if (measureRates)
                                    {
                                        // Five repeatable, well-aimed positions over five headings of the toy.
                                        var offset = (attempt % 5) switch
                                        {
                                            1 => Vector2.right, 2 => Vector2.left, 3 => Vector2.up, 4 => Vector2.down, _ => Vector2.zero
                                        };
                                        goal += offset * 0.035f;
                                        goal = new Vector2(Mathf.Clamp(goal.x, machine.playMin.x, machine.playMax.x),
                                            Mathf.Clamp(goal.y, machine.playMin.y, machine.playMax.y));
                                    }
                                    yield return WaitFor(() =>
                                    {
                                        var delta = goal - machine.GantryLocalXZ;
                                        machine.SetMoveInput(Vector2.ClampMagnitude(delta * 12f, 1f));
                                        return delta.sqrMagnitude <= 0.008f * 0.008f;
                                    }, $"{shape} 안정화된 몸통 위로 조준");
                                    machine.SetMoveInput(Vector2.zero);
                                }
                                var aimError = machine.GantryLocalXZ - new Vector2(target.x, target.z);
                                float startY = body.worldCenterOfMass.y;
                                float peakLift = 0f;
                                float highestHub = float.NegativeInfinity, tipClearance = float.NegativeInfinity;
                                float lowestTipToEquator = float.NaN;
                                Vector3 liftAngles = Vector3.zero;
                                bool lifted = false;
                                string grabContacts = null, liftContacts = null;
                                float openLimit = machine.tuning.fingerOpenAngle;
                                float tipSpan = TipSpan(machine);
                                var tips = miniGuard || shape == PrizeShape.Ball ? TipColliders(machine) : null;
                                if (measureRates && shape == PrizeShape.Ball && attempt == 0)
                                    LogClosedBallGeometry(machine, core);
                                Assert.That(machine.RequestDrop(), Is.True);
                                float deadline = Time.realtimeSinceStartup + 30f;
                                var tick = new WaitForFixedUpdate();
                                while (machine.State != ClawState.Releasing)
                                {
                                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), $"{shape} 실제 집기와 출구 이동");
                                    if (measureRates && grabContacts == null && machine.State == ClawState.Grabbing && machine.HasPrizeContact(specimen))
                                        grabContacts = machine.DescribePrizeContacts(specimen);
                                    if (miniGuard && (machine.State is ClawState.Ascending or ClawState.MovingToExit) &&
                                        machine.clawBody.position.y > highestHub)
                                    {
                                        highestHub = machine.clawBody.position.y;
                                        tipClearance = LowestTip(tips) - guardTop;
                                    }
                                    if ((machine.State is ClawState.Ascending or ClawState.MovingToExit) && machine.HasPrizeContact(specimen))
                                    {
                                        float height = (body.worldCenterOfMass.y - startY) / machine.transform.lossyScale.y;
                                        if (height > peakLift && shape == PrizeShape.Ball)
                                        {
                                            lowestTipToEquator = LowestTip(tips) - core.bounds.center.y;
                                            liftAngles = new Vector3(machine.fingers[0].angle, machine.fingers[1].angle, machine.fingers[2].angle);
                                        }
                                        if (height > peakLift && measureRates && (liftContacts == null || height - peakLift > 0.002f))
                                            liftContacts = machine.DescribePrizeContacts(specimen);
                                        peakLift = Mathf.Max(peakLift, height);
                                        lifted |= peakLift >= 0.04f;
                                    }
                                    yield return tick;
                                }
                                bool carried = machine.PrizesAtReleaseStart > 0;
                                yield return WaitFor(() => machine.State != ClawState.Releasing, $"{shape} 놓기 완료");
                                if (miniGuard)
                                {
                                    yield return WaitFor(() => specimen.Won || machine.State == ClawState.Idle, "미니 출구 통과 확인");
                                    miniAwarded = carried && specimen.Won;
                                    Debug.Log($"[MiniGuard] attempt={sample}; atExit={carried}; awarded={specimen.Won}; highestHub={highestHub:F4}m; " +
                                        $"guardTop={guardTop:F4}m; lowestTipClearance={tipClearance * 1000f:F1}mm");
                                    Assert.That(tipClearance, Is.GreaterThan(0f), "미니 최고 상승 위치에서 손가락이 가림벽을 넘어야 함");
                                }
                                if (carried)
                                {
                                    arrived++;
                                    if (!baseline)
                                    {
                                        arrivals++;
                                        if (machine.ReleasePrizeCount > 0) retained++;
                                    }
                                }
                                else if (lifted) dropped++;
                                else missed++;
                                Debug.Log($"[ReleaseTrace] shape={shape}; aim={aimMode}; attempt={sample}; " +
                                    $"aimErrorXZ={aimError:F3}; liftWithContact={peakLift:F3}m; outcome={(carried ? "arrived" : lifted ? "dropped" : "missed")}");
                                if (measureRates)
                                    Debug.Log($"[PickupRate] {profile} {kind} {shape} attempt={sample}; tip span={tipSpan:F3}m; open limit={openLimit:F1}°; " +
                                        $"grabbing={grabContacts ?? "none"}; lifting={liftContacts ?? "none"}");
                                if (measureRates && shape == PrizeShape.Ball)
                                    Debug.Log($"[PickupRate] Ball attempt={sample}; closed limit={machine.tuning.fingerClosedAngle:F1}°; " +
                                        $"hinges at peak lift={liftAngles:F1}; lowest tip minus equator={lowestTipToEquator * 1000f:F1}mm");
                                machine.ReleaseContactReport -= report;
                                report = null;
                                Object.Destroy(specimen.gameObject);
                                specimen = null;
                                yield return null;
                            }
                            Debug.Log($"[ReleaseTrace] shape={shape}; aim={aimMode}; attempts={attempts}; missed={missed}; dropped={dropped}; arrivals={arrived}");
                            if (measureRates)
                            {
                                float rate = (float)arrived / attempts;
                                Debug.Log($"[PickupRate] | {profile} | {kind} | {shape} | {attempts} | {missed} | {dropped} | {arrived} | {rate:P1} |");
                                if (!baseline)
                                {
                                    totals.TryGetValue(shape, out var total);
                                    totals[shape] = (total.Attempts + attempts, total.Missed + missed,
                                        total.Dropped + dropped, total.Arrived + arrived);
                                }
                            }
                        }
                        Debug.Log($"[ReleaseTrace] shape={shape}; total arrivals={arrivals}; retained={retained}");
                        if (arrivals > 0) shapesWithArrivals.Add(shape);
                        totalArrivals += arrivals;
                        if (retained != 0) failures.Add($"{kind} {shape}: 놓기 종료 후 남은 상품 {retained}개");
                    }
                }
            }
            finally
            {
                if (machine != null && report != null) machine.ReleaseContactReport -= report;
                if (machine != null && shopTuning != null) machine.tuning = shopTuning;
                if (baselineTuning != null) Object.Destroy(baselineTuning);
                if (specimen != null) Object.Destroy(specimen.gameObject);
                Time.timeScale = previousScale;
                Application.runInBackground = previousBackground;
            }
        }

        static float TipSpan(ClawMachine machine)
        {
            var tips = machine.fingers.Select(finger =>
                (finger.transform.Find("TipHook") ?? finger.transform.Find("Tip")).position).ToArray();
            float span = 0f;
            for (int i = 0; i < tips.Length; i++)
            for (int j = i + 1; j < tips.Length; j++)
                span = Mathf.Max(span, Vector3.ProjectOnPlane(tips[i] - tips[j], machine.transform.up).magnitude);
            return span;
        }

        static Collider[] TipColliders(ClawMachine machine) =>
            machine.fingers.SelectMany(finger => finger.GetComponentsInChildren<BoxCollider>())
                .Where(part => part.name is "Tip" or "TipHook").ToArray();

        static float LowestTip(Collider[] tips) => tips.Min(tip => tip.bounds.min.y);

        static float GuardTop(ShopPrizes cabinet) => cabinet.GetComponentsInChildren<BoxCollider>()
            .Where(part => part.name is "ExitLipSide" or "ExitLipBack").Max(part => part.bounds.max.y);

        static void LogClosedBallGeometry(ClawMachine machine, Collider ball)
        {
            float close = machine.tuning.fingerClosedAngle * Mathf.Deg2Rad;
            var finger = machine.fingers[0].transform;
            float upperLength = finger.Find("Upper").GetComponent<BoxCollider>().size.y;
            var straight = finger.Find("Tip");
            var hook = finger.Find("TipHook");
            float tip = straight.localEulerAngles.x * Mathf.Deg2Rad + close;
            float tipLength = straight.GetComponent<BoxCollider>().size.y;
            float hookAngle = hook != null ? hook.localEulerAngles.x * Mathf.Deg2Rad + close : 0f;
            float hookLength = hook != null ? hook.GetComponent<BoxCollider>().size.y : 0f;
            float jointRadius = 0.042f;
            float tipStart = jointRadius - upperLength * Mathf.Sin(close);
            float tipEnd = tipStart - tipLength * Mathf.Sin(tip) - hookLength * Mathf.Sin(hookAngle);
            // Tips are 120 degrees apart. Their centerlines intersect if the segment crosses the axis.
            float nearestRadius = tipStart * tipEnd <= 0f ? 0f : Mathf.Min(Mathf.Abs(tipStart), Mathf.Abs(tipEnd));
            float scale = machine.transform.lossyScale.y;
            float closedGap = nearestRadius * Mathf.Sqrt(3f) * scale;
            float tipDrop = (upperLength * Mathf.Cos(close) + tipLength * Mathf.Cos(tip) +
                hookLength * Mathf.Cos(hookAngle)) * scale;
            var sphere = (SphereCollider)ball;
            float diameter = 2f * sphere.radius * sphere.transform.lossyScale.x;
            Debug.Log($"[PickupRate] Ball geometry; diameter={diameter * 1000f:F1}mm; " +
                $"closed tip minimum centreline gap={closedGap * 1000f:F1}mm; tip end below hinge={tipDrop * 1000f:F1}mm");
        }

        [UnityTest]
        public IEnumerator AllSixCabinets_AtFullRise_ClearGuardByMoreThanPrizeHeight()
        {
            yield return SceneManager.LoadSceneAsync("Shop");
            var run = Object.FindAnyObjectByType<ShopRun>();
            yield return WaitFor(() => run.Cycle?.Phase == DayPhase.Morning, "첫 아침");
            Assert.That(run.cabinets.Length, Is.EqualTo(6));
            var failures = new List<string>();
            foreach (var cabinet in run.cabinets)
            {
                var machine = cabinet.machine;
                Assert.That(Vector2.Distance(machine.exitLocal, ClawMachineBuilder.ExitCenter),
                    Is.LessThanOrEqualTo(ClawMachineBuilder.HoleSize * 0.5f - 0.03f + 0.00001f), machine.name);
                float tallestPrize = cabinet.startingPrizes.Max(prize => PrizeBounds(prize.GetComponentsInChildren<Collider>()).size.y);
                foreach (var prize in cabinet.startingPrizes) prize.gameObject.SetActive(false);
                Assert.That(machine.StartRound(), Is.True);
                Assert.That(machine.RequestDrop(), Is.True);
                yield return WaitFor(() => machine.State == ClawState.MovingToExit, $"{machine.name} 최고 상승");
                float scale = machine.transform.lossyScale.y;
                float floor = cabinet.transform.TransformPoint(Vector3.up * ClawMachineBuilder.FloorY).y;
                float guard = GuardTop(cabinet);
                float tip = LowestTip(TipColliders(machine));
                float clearance = tip - guard;
                Debug.Log($"[GuardClearance] {machine.name}; kind={(scale < 1f ? "mini" : "crane")}; scale={scale:F2}; " +
                    $"floor={floor:F4}m; guardTop={guard:F4}m; lowestTip={tip:F4}m; " +
                    $"clearance={clearance * 1000f:F1}mm; tallestPrize={tallestPrize * 1000f:F1}mm");
                if (clearance <= tallestPrize) failures.Add($"{machine.name}: {clearance:F4}m <= {tallestPrize:F4}m");
            }
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        static Bounds PrizeBounds(Collider[] colliders) => colliders.Select(part => part.bounds)
            .Aggregate((combined, bounds) => { combined.Encapsulate(bounds); return combined; });

        [UnityTest, Timeout(1_800_000)]
        public IEnumerator ShopRelease_WideOpeningClearsDiagonallyWedgedCushion()
        {
            yield return SceneManager.LoadSceneAsync("Shop");
            var run = Object.FindAnyObjectByType<ShopRun>();
            yield return WaitFor(() => run.Cycle?.Phase == DayPhase.Morning, "첫 아침");
            var tick = new WaitForFixedUpdate();
            foreach (int index in new[] { 2, 0 })
            {
                var cabinet = run.cabinets[index];
                var machine = cabinet.machine;
                var cushionTemplate = cabinet.startingPrizes.Where(prize => prize.Definition.shape == PrizeShape.Cushion)
                    .OrderByDescending(prize => prize.transform.localScale.x).First();
                foreach (var prize in cabinet.startingPrizes) prize.gameObject.SetActive(false);
                var original = machine.tuning;
                var fixture = Object.Instantiate(original);
                fixture.shopReleaseOpenAngle = fixture.fingerOpenAngle;
                fixture.shopReleaseOpenTorque = 0f;
                machine.tuning = fixture;
                Prize cushion = null;
                bool exitWasEnabled = cabinet.exitTrigger.enabled;
                try
                {
                    Assert.That(machine.StartRound(), Is.True);
                    Assert.That(machine.RequestDrop(), Is.True);
                    yield return WaitFor(() => machine.State == ClawState.Releasing &&
                        machine.fingers.All(finger => finger.angle <= fixture.fingerOpenAngle + 3f), $"{machine.name} 기본 벌림");

                    var fingers = machine.fingers.Select(finger => finger.GetComponentsInChildren<BoxCollider>()).ToArray();
                    var glass = cabinet.transform.Find("Glass").GetComponentsInChildren<BoxCollider>();
                    var guard = cabinet.transform.Find("PlayFloor").GetComponentsInChildren<BoxCollider>()
                        .Where(part => part.name is "ExitLipSide" or "ExitLipBack").ToArray();
                    var obstacles = glass.Concat(guard).ToArray();
                    bool mini = index == 0;
                    if (mini)
                    {
                        if (MiniCushionCannotSpanFingers(cushionTemplate, machine)) continue;
                        // Keep the hinge motors running in PhysX while pausing the round clock.
                        machine.enabled = false;
                        cabinet.exitTrigger.enabled = false;
                        yield return SeatMiniCushionByFalling(cushionTemplate, machine, result => cushion = result);
                        if (cushion == null) continue;
                    }
                    else
                    {
                        cushion = cushionTemplate;
                        SeatCushion(cushion, machine, fingers);
                        float stagedAt = Time.fixedTime;
                        while (Time.fixedTime - stagedAt < 0.12f) yield return tick;
                    }
                    Assert.That(machine.State, Is.EqualTo(ClawState.Releasing), machine.name);
                    Assert.That(machine.HasPrizeContact(cushion), Is.True, $"{machine.name}: 기본 벌림에서 쿠션이 끼어 있어야 함");
                    Assert.That(cushion.Won, Is.False, machine.name);

                    float wedgedY = cushion.Body.worldCenterOfMass.y;
                    fixture.shopReleaseOpenAngle = original.shopReleaseOpenAngle;
                    fixture.shopReleaseOpenTorque = original.shopReleaseOpenTorque;
                    cabinet.exitTrigger.enabled = exitWasEnabled;
                    machine.enabled = true;
                    float deadline = Time.fixedTime + 3f;
                    bool widened = false;
                    var widest = machine.fingers.Select(finger => finger.angle).ToArray();
                    var tipBoxes = TipColliders(machine);
                    float guardTop = GuardTop(cabinet);
                    float closestToGuard = float.PositiveInfinity;
                    float bestAllOpen = float.PositiveInfinity;
                    while (machine.State == ClawState.Releasing)
                    {
                        Assert.That(Time.fixedTime, Is.LessThan(deadline), $"{machine.name}: 놓기 시간 제한");
                        widened |= machine.fingers.Any(finger => finger.limits.min < original.fingerOpenAngle - 1f);
                        for (int finger = 0; finger < widest.Length; finger++)
                            widest[finger] = Mathf.Min(widest[finger], machine.fingers[finger].angle);
                        bestAllOpen = Mathf.Min(bestAllOpen, machine.fingers.Max(finger => finger.angle));
                        if (widened) closestToGuard = Mathf.Min(closestToGuard, LowestTip(tipBoxes) - guardTop);
                        foreach (var part in fingers.SelectMany(group => group))
                        foreach (var obstacle in obstacles)
                            if (Physics.ComputePenetration(part, part.transform.position, part.transform.rotation,
                                obstacle, obstacle.transform.position, obstacle.transform.rotation, out _, out float depth))
                                Assert.That(depth, Is.LessThan(0.001f), $"{machine.name}: {part.name} ↔ {obstacle.name}");
                        yield return tick;
                    }
                    Debug.Log($"[ShopReleaseFit] {machine.name}; measuredWidest={string.Join(",", widest.Select(angle => angle.ToString("F1")))}deg; " +
                        $"bestSimultaneousOpening={bestAllOpen:F1}deg; measuredGuardClearance={closestToGuard * 1000f:F1}mm");
                    Assert.That(widened, Is.True, $"{machine.name}: 놓기 중 전용 벌림 적용");
                    Assert.That(machine.HasPrizeContact(cushion), Is.False, $"{machine.name}: 놓기 종료 전 쿠션 분리");
                    Assert.That(cushion.Won || cushion.Body.worldCenterOfMass.y < wedgedY - 0.015f,
                        Is.True, $"{machine.name}: 끼였던 쿠션이 아래로 떨어져야 함");
                    yield return tick;
                    Assert.That(machine.fingers.All(finger => Mathf.Approximately(finger.limits.min, original.fingerOpenAngle)),
                        Is.True, $"{machine.name}: 집기 벌림 복원");
                }
                finally
                {
                    cabinet.exitTrigger.enabled = exitWasEnabled;
                    machine.enabled = true;
                    machine.tuning = original;
                    if (cushion != null && cushion != cushionTemplate) Object.Destroy(cushion.gameObject);
                    Object.Destroy(fixture);
                }
            }
        }

        static BoxCollider CushionCore(Prize prize) => prize.GetComponentsInChildren<BoxCollider>(true)
            .First(part => part.gameObject.layer != ClawPhysicsLayers.Require(ClawPhysicsLayers.PrizeShell));

        static bool MiniCushionCannotSpanFingers(Prize prize, ClawMachine machine)
        {
            var core = CushionCore(prize);
            var size = Vector3.Scale(core.size, core.transform.lossyScale);
            float faceDiagonal = Mathf.Max(new Vector2(size.x, size.y).magnitude,
                new Vector2(size.x, size.z).magnitude, new Vector2(size.y, size.z).magnitude);
            var tips = machine.fingers.Select(finger =>
                (finger.transform.Find("TipHook") ?? finger.transform.Find("Tip")).GetComponent<BoxCollider>()).ToArray();
            float tipSurfaceGap = float.PositiveInfinity;
            for (int i = 0; i < tips.Length; i++)
            for (int j = i + 1; j < tips.Length; j++)
                tipSurfaceGap = Mathf.Min(tipSurfaceGap, SurfaceGap(tips[i], tips[j]));
            bool cannotSpan = tipSurfaceGap > faceDiagonal;
            Debug.Log($"[ReleaseWedge] {machine.name}; cushionMaxFaceDiagonal={faceDiagonal * 1000f:F1}mm; " +
                $"tipCenterSpan={TipSpan(machine) * 1000f:F1}mm; tipSurfaceGap={tipSurfaceGap * 1000f:F1}mm; " +
                $"{(cannotSpan ? "쿠션이 끝 사이로 빠짐 → 끼임 불가" : "미니 배치 탐색")}");
            return cannotSpan;
        }

        static float SurfaceGap(BoxCollider a, BoxCollider b)
        {
            if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation,
                b, b.transform.position, b.transform.rotation, out _, out _)) return 0f;
            return Mathf.Min(Project(a, b), Project(b, a));

            static float Project(BoxCollider first, BoxCollider second)
            {
                var point = first.bounds.center;
                float distance = float.PositiveInfinity;
                for (int i = 0; i < 128; i++)
                {
                    var other = Physics.ClosestPoint(point, second, second.transform.position, second.transform.rotation);
                    point = Physics.ClosestPoint(other, first, first.transform.position, first.transform.rotation);
                    float next = (other - point).magnitude;
                    if (Mathf.Abs(next - distance) < 0.000001f) return next;
                    distance = next;
                }
                return distance;
            }
        }

        static void SeatCushion(Prize prize, ClawMachine machine, BoxCollider[][] fingers)
        {
            prize.gameObject.SetActive(true);
            prize.Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            prize.Body.isKinematic = true;
            Physics.SyncTransforms();
            var core = CushionCore(prize);
            float scale = machine.transform.lossyScale.y;
            var center = machine.clawBody.position;
            center.y = LowestTip(TipColliders(machine));
            int bestSupports = 0;
            Pose best = default;
            for (int yaw = 15; yaw < 180; yaw += 15)
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            for (int height = 0; height <= 12; height++)
            {
                var rotation = machine.transform.rotation * Quaternion.Euler(20f, yaw, 0f);
                var position = center + machine.transform.rotation * new Vector3(x * 0.012f, height * 0.006f, z * 0.012f) * scale;
                int supports = 0;
                bool deepOverlap = false;
                foreach (var finger in fingers)
                {
                    bool supportsFinger = false;
                    foreach (var part in finger)
                    {
                        if (Overlaps(part, position, out float depth) && depth > 0.002f * scale) deepOverlap = true;
                        if (Overlaps(part, position + Vector3.down * (0.004f * scale), out _)) supportsFinger = true;
                    }
                    if (supportsFinger) supports++;
                }
                if (deepOverlap || supports <= bestSupports) continue;
                best = new Pose(position, rotation);
                bestSupports = supports;

                bool Overlaps(BoxCollider other, Vector3 probe, out float depth) => Physics.ComputePenetration(
                    core, probe, rotation, other, other.transform.position, other.transform.rotation, out _, out depth);
            }
            Assert.That(bestSupports, Is.GreaterThanOrEqualTo(2), $"{machine.name}: 대각선 쿠션 끼임 위치");
            prize.transform.SetPositionAndRotation(best.position, best.rotation);
            prize.Body.position = best.position;
            prize.Body.rotation = best.rotation;
            prize.Body.isKinematic = false;
            prize.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Physics.SyncTransforms();
        }

        static IEnumerator SeatMiniCushionByFalling(Prize template, ClawMachine machine, Action<Prize> accept)
        {
            const float settleWindow = 0.6f, requiredStableTime = 0.3f;
            const float maxUnsupportedTime = 0.15f;
            const float maxLinearSpeed = 0.025f, maxAngularSpeed = 0.5f;
            float scale = machine.transform.lossyScale.y;
            var uppers = machine.fingers.Select(finger => finger.transform.Find("Upper").GetComponent<BoxCollider>()).ToArray();
            var tips = TipColliders(machine);
            var core = CushionCore(template);
            float cushionSize = Vector3.Scale(core.size, core.transform.lossyScale).magnitude;
            var probes = machine.fingers.Select(finger => finger.gameObject.AddComponent<BallSweepContacts>()).ToArray();
            var hub = machine.clawBody.GetComponent<Collider>();
            var tick = new WaitForFixedUpdate();
            string lastContact = "none";
            double startedAt = Time.realtimeSinceStartupAsDouble;
            var offsets = new[] { 0f, -0.008f, 0.008f, -0.016f, 0.016f };
            int attempts = 0;
            Prize trial = null;
            try
            {
                trial = Object.Instantiate(template, template.transform.parent);
                foreach (float x in offsets)
                foreach (float z in offsets)
                foreach (float height in new[] { 0.008f, 0.024f })
                foreach (float tilt in new[] { 0f, 25f, -25f, 45f, -45f })
                for (int yaw = 0; yaw < 180; yaw += 15)
                {
                    attempts++;
                    foreach (var probe in probes) probe.Clear();
                    var position = machine.clawBody.position + machine.transform.rotation * new Vector3(x, 0f, z);
                    var rotation = machine.transform.rotation * Quaternion.Euler(tilt, yaw, 0f);
                    trial.transform.SetPositionAndRotation(position, rotation);
                    trial.gameObject.SetActive(true);
                    var body = trial.Body;
                    body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                    body.isKinematic = true;
                    Physics.SyncTransforms();
                    float dropAbove = Mathf.Max(hub.bounds.max.y, uppers.Max(upper => upper.bounds.max.y));
                    position.y += dropAbove + height * scale - PrizeBounds(trial.GetComponentsInChildren<Collider>()).min.y;
                    body.position = position;
                    body.rotation = rotation;
                    trial.transform.SetPositionAndRotation(position, rotation);
                    body.isKinematic = false;
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                    body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    Physics.SyncTransforms();
                    body.WakeUp();

                    float stableFor = 0f, unsupportedFor = 0f;
                    float deadline = Time.fixedTime + settleWindow + requiredStableTime;
                    while (Time.fixedTime < deadline)
                    {
                        yield return tick;
                        var target = trial;
                        int supports = probes.Count(probe => probe.Touches(target));
                        unsupportedFor = supports == 0 ? unsupportedFor + Time.fixedDeltaTime : 0f;
                        if (unsupportedFor >= maxUnsupportedTime ||
                            body.worldCenterOfMass.y < LowestTip(tips) - cushionSize) break;
                        if (supports > 0)
                            lastContact = $"attempt={attempts} offset=({x * 1000f:F0},{z * 1000f:F0})mm " +
                                $"height={height * scale * 1000f:F1}mm tilt={tilt:F0}° yaw={yaw}° supports={supports}; " +
                                string.Join(" / ", probes.Select(probe => probe.Describe(target)));
                        bool stationary = body.linearVelocity.sqrMagnitude <= maxLinearSpeed * maxLinearSpeed &&
                            body.angularVelocity.sqrMagnitude <= maxAngularSpeed * maxAngularSpeed;
                        stableFor = supports >= 2 && stationary ? stableFor + Time.fixedDeltaTime : 0f;
                        if (stableFor < requiredStableTime) continue;
                        Debug.Log($"[ReleaseWedge] {machine.name}; stable={stableFor:F2}s; {lastContact}");
                        accept(trial);
                        trial = null;
                        yield break;
                    }
                    trial.gameObject.SetActive(false);
                    yield return tick;
                }
                Debug.Log($"[ReleaseWedge] 미니: 물리 낙하 {attempts}후보 모두 끼임 없음(쿠션이 빠짐) → 재현 불가. lastContact={lastContact}");
            }
            finally
            {
                if (trial != null) Object.Destroy(trial.gameObject);
                foreach (var probe in probes) Object.Destroy(probe);
                Debug.Log($"[ReleaseWedge] {machine.name}; attempts={attempts}; " +
                    $"searchElapsed={Time.realtimeSinceStartupAsDouble - startedAt:F2}s");
            }
        }

        [UnityTest]
        public IEnumerator StandardAndMini_CarryPrizeOverGuardAndAwardThroughRealChute()
        {
            yield return SceneManager.LoadSceneAsync("Shop");
            var run = Object.FindAnyObjectByType<ShopRun>();
            yield return WaitFor(() => run.Cycle?.Phase == DayPhase.Morning, "첫 아침");
            var traces = new List<ShopCarryTrace>();
            foreach (int index in new[] { 0, 2 })
            {
                var cabinet = run.cabinets[index];
                var machine = cabinet.machine;
                var prize = cabinet.startingPrizes.Where(piece => piece.Definition.shape == PrizeShape.Ball)
                    .OrderBy(piece => piece.transform.localScale.x).First();
                foreach (var other in cabinet.startingPrizes)
                    if (other != prize) other.gameObject.SetActive(false);

                var trace = prize.gameObject.AddComponent<ShopCarryTrace>();
                trace.Watch(cabinet, prize, index);
                traces.Add(trace);
                Assert.That(machine.StartRound(), Is.True);
                Assert.That(machine.RequestDrop(), Is.True);
                var prizeColliders = prize.GetComponentsInChildren<Collider>();
                var tips = TipColliders(machine);
                float top = GuardTop(cabinet);
                yield return WaitFor(() => machine.State == ClawState.MovingToExit, "가림벽 옆 진열 공간에서 최고 상승");

                // The gantry has no vertical travel, so attach at full rise.
                var prizeBounds = PrizeBounds(prizeColliders);
                float attachmentCenterY = LowestTip(tips);
                Assert.That(attachmentCenterY - prizeBounds.extents.y, Is.GreaterThan(top), $"기계 {index + 1}의 부착 여유");
                var clawColliders = machine.fingers.SelectMany(finger => finger.GetComponentsInChildren<Collider>())
                    .Concat(machine.clawBody.GetComponents<Collider>()).ToArray();
                SetClawCollisionIgnored(true);
                var attachment = machine.gantryBody.position;
                attachment.y = attachmentCenterY - (prizeBounds.center.y - prize.transform.position.y);
                prize.Body.position = attachment;
                prize.transform.position = attachment;
                prize.Body.linearVelocity = Vector3.zero;
                prize.Body.angularVelocity = Vector3.zero;
                Physics.SyncTransforms();
                var hold = prize.gameObject.AddComponent<FixedJoint>();
                hold.connectedBody = machine.gantryBody;
                hold.enableCollision = true;
                prize.Body.WakeUp();
                try
                {
                    yield return WaitFor(() => machine.State == ClawState.Releasing, "상승하여 가림벽 위로 운반");

                    var hole = ClawMachineBuilder.ExitCenter;
                    float deadline = Time.fixedTime + 3f;
                    Vector3 point;
                    float bottom;
                    while (true)
                    {
                        point = cabinet.transform.InverseTransformPoint(prize.Body.position);
                        bottom = prizeColliders.Min(collider => collider.bounds.min.y);
                        if (Time.fixedTime > deadline)
                            Assert.Fail($"기계 {index + 1}: 3초 안에 출구 중앙에 도달하지 못함. local={point:F4}, bottom={bottom:F4}, guardTop={top:F4}");
                        if (Mathf.Abs(point.x - hole.x) < ClawMachineBuilder.HoleSize * 0.25f &&
                            Mathf.Abs(point.z - hole.y) < ClawMachineBuilder.HoleSize * 0.25f && bottom > top) break;
                        yield return new WaitForFixedUpdate();
                    }
                    Assert.That(Mathf.Abs(point.x - hole.x), Is.LessThan(ClawMachineBuilder.HoleSize * 0.5f));
                    Assert.That(Mathf.Abs(point.z - hole.y), Is.LessThan(ClawMachineBuilder.HoleSize * 0.5f));
                    Assert.That(bottom, Is.GreaterThan(top));
                    trace.BeforeRelease();
                }
                finally
                {
                    Object.Destroy(hold);
                    SetClawCollisionIgnored(false);
                }
                trace.BeginRelease();
                yield return WaitFor(() => prize.Won, $"기계 {index + 1} 출구 트리거", () => trace.LastSample);
                Assert.That(prize.gameObject.activeSelf, Is.False, "획득한 상품이 진열에서 빠져야 함");

                void SetClawCollisionIgnored(bool ignored)
                {
                    foreach (var part in prizeColliders)
                    foreach (var claw in clawColliders)
                        Physics.IgnoreCollision(part, claw, ignored);
                }
            }
            yield return WaitFor(() => traces.All(trace => trace.Finished), "출구 진단 기록 완료");
        }

        [UnityTest]
        public IEnumerator ShopGuard_StopsSidewaysPrizeAndChuteAwardsAnyPrizeThatEnters()
        {
            yield return SceneManager.LoadSceneAsync("Shop");
            var run = Object.FindAnyObjectByType<ShopRun>();
            yield return WaitFor(() => run.Cycle?.Phase == DayPhase.Morning, "첫 아침");
            foreach (int index in new[] { 0, 2 })
            {
                var cabinet = run.cabinets[index];
                var prize = cabinet.startingPrizes.First(piece => piece.Definition.shape == PrizeShape.Ball);
                foreach (var other in cabinet.startingPrizes)
                    if (other != prize) other.gameObject.SetActive(false);

                var hole = ClawMachineBuilder.ExitCenter;
                prize.Body.position = cabinet.transform.TransformPoint(new Vector3(hole.x + 0.23f,
                    ClawMachineBuilder.FloorY + 0.045f, hole.y));
                prize.Body.linearVelocity = -cabinet.transform.right * 2f;
                prize.Body.angularVelocity = Vector3.zero;
                prize.Body.WakeUp();
                yield return new WaitForSeconds(0.55f);
                Assert.That(cabinet.transform.InverseTransformPoint(prize.Body.position).x,
                    Is.GreaterThan(hole.x + ClawMachineBuilder.HoleSize * 0.5f), "가림벽 옆면을 통과하면 안 됨");
                Assert.That(prize.Won, Is.False);

                prize.Body.position = cabinet.transform.TransformPoint(new Vector3(hole.x,
                    ClawMachineBuilder.FloorY + 0.07f, hole.y)) + Vector3.up * BalanceConfig.ExitGuardHeight;
                prize.Body.linearVelocity = Vector3.zero;
                prize.Body.angularVelocity = Vector3.zero;
                prize.Body.WakeUp();
                yield return WaitFor(() => prize.Won, "집게에 닿지 않아도 출구에 들어가면 정상 획득");
                Assert.That(prize.gameObject.activeSelf, Is.False);
            }
        }

        static IEnumerator DriveAndDrop(ClawMachine[] machines, int direction)
        {
            var targets = machines.Select(machine => direction switch
            {
                0 => new Vector2(machine.playMin.x, 0),
                1 => new Vector2(machine.playMax.x, 0),
                2 => new Vector2(0, machine.playMin.y),
                _ => new Vector2(0, machine.playMax.y)
            }).ToArray();
            var dropped = new bool[machines.Length];
            int remaining = machines.Length;
            foreach (var machine in machines) Assert.That(machine.StartRound(), Is.True, machine.name);
            float until = Time.realtimeSinceStartup + 20f;
            while (remaining > 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(until), $"방향 {direction} 이동·하강");
                for (int i = 0; i < machines.Length; i++)
                {
                    if (dropped[i]) continue;
                    var machine = machines[i];
                    Assert.That(machine.State, Is.EqualTo(ClawState.Moving), $"{machine.name} 벽까지 도달");
                    var delta = targets[i] - machine.GantryLocalXZ;
                    if (delta.sqrMagnitude > 0.003f * 0.003f)
                    {
                        machine.SetMoveInput(Vector2.ClampMagnitude(delta * 12f, 1f));
                        continue;
                    }
                    machine.SetMoveInput(Vector2.zero);
                    Assert.That(machine.RequestDrop(), Is.True, machine.name);
                    dropped[i] = true;
                    remaining--;
                }
                yield return new WaitForFixedUpdate();
            }
            yield return WaitFor(() => machines.All(machine => machine.State == ClawState.Idle), $"방향 {direction} 잡기와 복귀");
        }

        static int ReportInitialOverlaps(ShopRun run)
        {
            Physics.SyncTransforms();
            int total = 0;
            for (int index = 0; index < run.cabinets.Length; index++)
            {
                var cabinet = run.cabinets[index];
                var pieces = cabinet.startingPrizes.Select(piece => piece.GetComponentsInChildren<Collider>()).ToArray();
                var root = cabinet.machine.transform;
                var walls = root.Find("Glass").GetComponentsInChildren<BoxCollider>()
                    .Concat(root.Find("PlayFloor/ExitLipSide").GetComponentsInChildren<BoxCollider>())
                    .Concat(root.Find("PlayFloor/ExitLipBack").GetComponentsInChildren<BoxCollider>()).ToArray();
                int pairs = 0;
                int wallPairs = 0;
                float depth = 0;
                for (int i = 0; i < pieces.Length; i++)
                {
                    for (int j = i + 1; j < pieces.Length; j++)
                    {
                        float pairDepth = MaxPenetration(pieces[i], pieces[j]);
                        if (pairDepth <= 0.0001f) continue;
                        pairs++;
                        depth = Mathf.Max(depth, pairDepth);
                    }

                    float wallDepth = MaxPenetration(pieces[i], walls);
                    if (wallDepth <= 0.0001f) continue;
                    wallPairs++;
                    depth = Mathf.Max(depth, wallDepth);
                }
                total += pairs + wallPairs;
                Debug.Log($"[ShopContainment] initial cabinet={index + 1}; overlapping pairs={pairs}; " +
                    $"prizes overlapping walls={wallPairs}; max={depth * 1000f:F2}mm");
            }
            return total;
        }

        static float MaxPenetration(Collider[] first, Collider[] second)
        {
            float depth = 0;
            foreach (var a in first)
            foreach (var b in second)
            {
                if (!a.bounds.Intersects(b.bounds)) continue;
                if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation,
                    b, b.transform.position, b.transform.rotation, out _, out float penetration))
                    depth = Mathf.Max(depth, penetration);
            }
            return depth;
        }

        static IEnumerator WaitTicks(ShopContainmentProbe probe, float seconds)
        {
            int target = probe.Ticks + Mathf.CeilToInt(seconds / Time.fixedDeltaTime);
            yield return WaitFor(() => probe.Ticks >= target, $"{seconds}초 물리 안정화");
        }

        static IEnumerator WaitFor(Func<bool> condition, string label, Func<string> timeoutDetails = null)
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            while (!condition())
            {
                if (Time.realtimeSinceStartup >= deadline)
                    Assert.Fail(timeoutDetails == null ? label : $"{label}\n{timeoutDetails()}");
                yield return null;
            }
        }
    }

    public sealed class ShopCarryTrace : MonoBehaviour
    {
        const float Duration = 4f, Interval = 0.1f;
        const int SampleCount = 41;
        readonly HashSet<Collider> _contacts = new();
        readonly HashSet<Collider> _guards = new();
        ShopPrizes _cabinet;
        Prize _prize;
        Collider[] _prizeColliders;
        int _index, _nextSample;
        float _carryStart;
        double _releaseTime;
        bool _carrying = true, _sawGuard;
        public string LastSample { get; private set; }
        public bool Finished => _nextSample >= SampleCount;

        public void Watch(ShopPrizes cabinet, Prize prize, int index)
        {
            _cabinet = cabinet;
            _prize = prize;
            _index = index;
            _carryStart = Time.fixedTime;
            _prizeColliders = prize.GetComponentsInChildren<Collider>();
            foreach (string name in new[] { "ExitLipSide", "ExitLipBack" })
            foreach (var collider in cabinet.transform.Find("PlayFloor/" + name).GetComponentsInChildren<Collider>())
                _guards.Add(collider);
        }

        public void BeforeRelease()
        {
            Capture("before release");
            foreach (var finger in _cabinet.machine.fingers)
            foreach (var collider in finger.GetComponentsInChildren<Collider>())
                LogBounds(ColliderName(collider), collider.bounds);
            foreach (var guard in _guards)
            {
                LogBounds(ColliderName(guard), guard.bounds);
                if (guard.transform.Find("TopCap") is Transform cap)
                    LogBounds($"{guard.name}/TopCap (visual only)", cap.GetComponent<Renderer>().bounds);
            }
            LogBounds(ColliderName(_cabinet.exitTrigger), _cabinet.exitTrigger.bounds);
            if (!_sawGuard) Debug.Log($"[CarryTrace] cabinet={_index} no guard contact callback before release");
        }

        public void BeginRelease()
        {
            _carrying = false;
            _releaseTime = Time.realtimeSinceStartupAsDouble;
            // The cabinet survives prize collection, so logging can finish without delaying the next test case.
            _cabinet.StartCoroutine(SampleRelease());
        }

        IEnumerator SampleRelease()
        {
            while (!Finished)
            {
                double elapsed = Time.realtimeSinceStartupAsDouble - _releaseTime;
                if (elapsed >= _nextSample * (double)Interval)
                {
                    Capture($"release +{elapsed:F3}s");
                    // Do not print duplicate poses for intervals crossed inside a long frame.
                    _nextSample = elapsed >= Duration ? SampleCount : (int)(elapsed / Interval) + 1;
                }
                yield return null;
            }
        }

        void Capture(string phase)
        {
            var body = _prize.Body;
            var local = _cabinet.transform.InverseTransformPoint(body.position);
            float distance = Vector2.Distance(new Vector2(local.x, local.z), ClawMachineBuilder.ExitCenter);
            var overlaps = new HashSet<Collider>();
            bool active = _prize.gameObject.activeInHierarchy;
            if (active)
            {
                foreach (var own in _prizeColliders)
                {
                    if (!own.enabled) continue;
                    var bounds = own.bounds;
                    foreach (var other in Physics.OverlapBox(bounds.center, bounds.extents, Quaternion.identity,
                                 Physics.AllLayers, QueryTriggerInteraction.Collide))
                    {
                        if (other.attachedRigidbody == body) continue;
                        if (Physics.ComputePenetration(own, own.transform.position, own.transform.rotation,
                                other, other.transform.position, other.transform.rotation, out _, out _))
                            overlaps.Add(other);
                    }
                }
            }
            string contacts = active ? Describe(_contacts) : "-";
            LastSample = $"[CarryTrace] cabinet={_index} {phase}; local={local:F4}; velocityWorld={body.linearVelocity:F4}; " +
                $"sleeping={body.IsSleeping()}; horizontal={distance:F4}m (cabinet local); won={_prize.Won}; active={active}; " +
                $"contacts={contacts}; geometric overlaps={Describe(overlaps)}";
            Debug.Log(LastSample);
        }

        void OnCollisionEnter(Collision collision) => RecordContact(collision);
        void OnCollisionStay(Collision collision) => RecordContact(collision);
        void OnCollisionExit(Collision collision) => _contacts.Remove(collision.collider);

        void RecordContact(Collision collision)
        {
            for (int i = 0; i < collision.contactCount; i++)
            {
                var other = collision.GetContact(i).otherCollider;
                if (other == null) continue;
                _contacts.Add(other);
                if (!_carrying || _sawGuard || !_guards.Contains(other) ||
                    _cabinet.machine.State is not (ClawState.Ascending or ClawState.MovingToExit or ClawState.Releasing)) continue;
                _sawGuard = true;
                Debug.Log($"[CarryTrace] cabinet={_index} first guard contact fixedTime={Time.fixedTime:F3}s " +
                    $"(+{Time.fixedTime - _carryStart:F3}s) state={_cabinet.machine.State} other={ColliderName(other)}");
            }
        }

        void LogBounds(string name, Bounds bounds) =>
            Debug.Log($"[CarryTrace] cabinet={_index} before release world bounds {name} min={bounds.min:F4} max={bounds.max:F4}");

        static string Describe(IEnumerable<Collider> colliders) => string.Join(", ", colliders.Where(c => c != null).Select(ColliderName));

        static string ColliderName(Collider collider)
        {
            var owner = collider.transform.parent;
            int layer = collider.gameObject.layer;
            return $"{owner?.name}/{collider.name}[{LayerMask.LayerToName(layer)}:{layer}]";
        }
    }

    public sealed class ShopContainmentProbe : MonoBehaviour
    {
        // Ignore submillimeter contact/transform rounding, with both machine sizes in local coordinates.
        const float Tolerance = 0.001f;
        readonly Dictionary<Prize, string> _escapes = new();
        ShopRun _run;
#if UNITY_EDITOR
        PrizeGlassProbe _glass;
#endif
        public int Ticks { get; private set; }
        public string Phase { get; private set; }
        public float[] MaxCabinetSpeeds { get; private set; }
        public int PeakAwake { get; private set; }
        public int Awards { get; private set; }

        public void Watch(ShopRun run, string phase)
        {
            _run = run;
#if UNITY_EDITOR
            _glass = new PrizeGlassProbe(run.cabinets, transform);
#endif
            Begin(phase);
            foreach (var cabinet in run.cabinets)
                cabinet.machine.PrizeWon += _ => Awards++;
        }

        public void Begin(string phase)
        {
            Phase = phase;
            Ticks = 0;
            PeakAwake = 0;
            Awards = 0;
            _escapes.Clear();
            MaxCabinetSpeeds = new float[_run.cabinets.Length];
#if UNITY_EDITOR
            _glass.Reset();
#endif
        }

        void FixedUpdate()
        {
            Ticks++;
            int awake = 0;
            for (int i = 0; i < _run.cabinets.Length; i++)
            {
                var cabinet = _run.cabinets[i];
                foreach (var prize in cabinet.startingPrizes)
                {
                    if (!prize.gameObject.activeSelf) continue;
                    if (!prize.Body.isKinematic && !prize.Body.IsSleeping()) awake++;
                    float speedSquared = prize.Body.linearVelocity.sqrMagnitude;
                    if (speedSquared > MaxCabinetSpeeds[i] * MaxCabinetSpeeds[i]) MaxCabinetSpeeds[i] = Mathf.Sqrt(speedSquared);
                    Sample(cabinet, prize);
                }
            }
            PeakAwake = Mathf.Max(PeakAwake, awake);
#if UNITY_EDITOR
            _glass.Sample(false, Ticks);
#endif
        }

#if UNITY_EDITOR
        void LateUpdate() => _glass.Sample(true, Ticks);
#endif

        void Sample(ShopPrizes cabinet, Prize prize)
        {
            var p = cabinet.transform.InverseTransformPoint(prize.Body.position);
            const float x = ClawMachineBuilder.InnerX, z = ClawMachineBuilder.InnerZ, floor = ClawMachineBuilder.FloorY;
            bool inside = Mathf.Abs(p.x) <= x + Tolerance && Mathf.Abs(p.z) <= z + Tolerance &&
                p.y >= floor - Tolerance && p.y <= ClawMachineBuilder.GlassTopY + Tolerance;
            bool chute = p.x >= -x - Tolerance && p.x <= -x + ClawMachineBuilder.HoleSize + Tolerance &&
                p.z >= -z - Tolerance && p.z <= -z + ClawMachineBuilder.HoleSize + Tolerance &&
                p.y >= ClawMachineBuilder.SlabBottomY - Tolerance && p.y < floor;
            if (!inside && !chute && !_escapes.ContainsKey(prize))
                _escapes.Add(prize, $"{cabinet.name} {prize.name} {p:F4} tick={Ticks}");
        }

        public string Report()
        {
            var failures = string.Join(" | ", _escapes.Values);
            Debug.Log($"[ShopContainment] {Phase}; ticks={Ticks}; peak awake={PeakAwake}; awards={Awards}; escaped={_escapes.Count}; {failures}");
            for (int i = 0; i < _run.cabinets.Length; i++)
                Debug.Log($"[ShopPile] phase={Phase}; cabinet={i + 1}; max speed={MaxCabinetSpeeds[i]:F4}m/s");
#if UNITY_EDITOR
            var visual = _glass.Report(Phase);
            if (visual.Length != 0) failures = failures.Length == 0 ? visual : failures + " | " + visual;
#endif
            return failures;
        }
    }
}
