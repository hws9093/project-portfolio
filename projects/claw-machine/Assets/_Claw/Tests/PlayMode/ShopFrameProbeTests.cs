using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Claw.Tests
{
    public sealed class ShopFrameProbeTests
    {
        const float WarmupSeconds = 3f;
        const float SampleSeconds = 8f;
        const int EstimatedSampleFrames = 16000;

        [UnityTest]
        public IEnumerator WalkingAndTurning_ReportsMainAndOpenShop()
        {
            float previousScale = Time.timeScale;
            bool previousBackground = Application.runInBackground;
            Time.timeScale = 1f;
            Application.runInBackground = true;
            try
            {
                yield return SceneManager.LoadSceneAsync("Main");
                yield return Measure("Main", Object.FindAnyObjectByType<CameraRig>());

                yield return SceneManager.LoadSceneAsync("Shop");
                var shop = Object.FindAnyObjectByType<ShopRun>();
                float until = Time.realtimeSinceStartup + 20f;
                while (shop.Cycle?.Phase != DayPhase.Morning)
                {
                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(until), "Shop 아침 준비");
                    yield return null;
                }
                Assert.That(shop.ConfirmMorningReport(), Is.True);
                // Measure cabinet sleep while the shop is open with only the test controlling a machine.
                shop.Cycle.State.today.schedule = Array.Empty<CustomerPlan>();
                var door = shop.doorSwitch.position;
                shop.player.Teleport(new Vector3(door.x, 0, door.z + 0.86f), Quaternion.identity);
                shop.cameraRig.AimAt(door);
                Assert.That(shop.Interact(), Is.True);
                Assert.That(shop.Cycle.Phase, Is.EqualTo(DayPhase.Open));
                int expected = 4 * BalanceConfig.CranePrizes + 2 * BalanceConfig.MiniPrizes;
                Assert.That(shop.cabinets.Sum(cabinet => cabinet.startingPrizes.Length), Is.EqualTo(expected));
                yield return Measure("Shop.Open.Idle", shop.cameraRig, shop);
                yield return Measure("Shop.Open.Round", shop.cameraRig, shop, shop.cabinets[2]);
                Assert.That(shop.Cycle.Ledger.admittedVisits, Is.Zero);
                Assert.That(shop.Cycle.Ledger.customerPlays, Is.Zero);
            }
            finally
            {
                Time.timeScale = previousScale;
                Application.runInBackground = previousBackground;
            }
        }

        static IEnumerator Measure(string label, CameraRig rig, ShopRun shop = null, ShopPrizes activeCabinet = null)
        {
            // Both scenes share the room dimensions. Use a walking arc in the entrance aisle.
            var start = new Vector3(0, 0, -4.3f);
            rig.player.Teleport(start, Quaternion.identity);
            rig.AimAt(start + Vector3.up * CameraRig.EyeHeight + Vector3.forward);
            var tickProbe = rig.gameObject.AddComponent<ShopFixedTickProbe>();
            var bodies = Object.FindObjectsByType<Prize>().Select(p => p.Body).ToArray();
            var untouched = shop == null ? Array.Empty<Rigidbody>() : shop.cabinets
                .Where(cabinet => cabinet != activeCabinet).SelectMany(cabinet => cabinet.startingPrizes).Select(prize => prize.Body).ToArray();
            var machineInPlay = activeCabinet != null ? activeCabinet.machine : null;
            var mechanismBodies = Object.FindObjectsByType<ClawMachine>()
                .SelectMany(machine => machine.fingers.Select(finger => finger.GetComponent<Rigidbody>()).Append(machine.clawBody))
                .ToArray();
            var frameMs = new List<double>(EstimatedSampleFrames);
            var ticks = new List<int>(EstimatedSampleFrames);
            var gcBytes = new List<long>(EstimatedSampleFrames);
            var physicsNs = new List<long>(EstimatedSampleFrames);
            var mainNs = new List<long>(EstimatedSampleFrames);
            var scriptNs = new List<long>(EstimatedSampleFrames);
            using var gc = FindRecorder("GC Allocated In Frame");
            using var physics = FindRecorder("Physics.Simulate");
            using var main = FindRecorder("Main Thread");
            using var scripts = FindRecorder("BehaviourUpdate");
            int previousTicks = tickProbe.Count, completedFrameTicks = 0;
            float previousYaw = rig.Yaw, yawTravel = 0;
            var previousPosition = rig.player.transform.position;
            int awakePrizes = 0, awakeMechanisms = 0, collections = 0, currentAwake = 0, peakAwake = 0, peakUntouched = 0;
            long sumAwake = 0;
            bool started = false, requested = false, grabbed = false;
            float sampleStart = Time.realtimeSinceStartup + WarmupSeconds;
            float sampleEnd = sampleStart + SampleSeconds;
            float distance = 0;
            try
            {
                while (Time.realtimeSinceStartup < sampleEnd)
                {
                    if (machineInPlay != null && Time.realtimeSinceStartup >= sampleStart)
                    {
                        if (!started)
                        {
                            Assert.That(machineInPlay.StartRound(), Is.True, label);
                            started = true;
                        }
                        else if (requested && machineInPlay.State == ClawState.Idle) break;

                        if (machineInPlay.State == ClawState.Moving && !requested)
                        {
                            var delta = new Vector2(0.08f, 0.10f) - machineInPlay.GantryLocalXZ;
                            if (delta.sqrMagnitude > 0.022f * 0.022f)
                                machineInPlay.SetMoveInput(Vector2.ClampMagnitude(delta * 12f, 1f));
                            else
                            {
                                machineInPlay.SetMoveInput(Vector2.zero);
                                requested = machineInPlay.RequestDrop();
                            }
                        }
                    }

                    rig.input.SimulatedMove = Vector2.up * 0.4f;
                    // Use degrees/second so the input path remains comparable when FPS changes.
                    rig.input.SimulatedLook = Vector2.right * (96f * Time.unscaledDeltaTime / rig.mouseSensitivity);
                    yield return null;
                    int tickCount = tickProbe.Count;
                    float yaw = rig.Yaw;
                    var position = rig.player.transform.position;
                    if (Time.realtimeSinceStartup >= sampleStart && (machineInPlay == null || started))
                    {
                        if (machineInPlay != null && machineInPlay.State == ClawState.Grabbing) grabbed = true;
                        if (frameMs.Count == 0)
                        {
                            awakePrizes = bodies.Count(body => !body.IsSleeping());
                            awakeMechanisms = mechanismBodies.Count(body => !body.IsSleeping());
                            collections = GC.CollectionCount(0);
                        }
                        if (tickCount != previousTicks || frameMs.Count == 0)
                        {
                            currentAwake = CountAwake(bodies);
                            peakAwake = Math.Max(peakAwake, currentAwake);
                            peakUntouched = Math.Max(peakUntouched, CountAwake(untouched));
                        }
                        sumAwake += currentAwake;
                        frameMs.Add(Time.unscaledDeltaTime * 1000d);
                        // Elapsed frame time and recorder samples refer to the preceding finished frame.
                        ticks.Add(completedFrameTicks);
                        gcBytes.Add(ReadFrame(gc));
                        long physicsSample = ReadFrame(physics);
                        physicsNs.Add(physicsSample >= 0 && completedFrameTicks == 0 ? 0 : physicsSample);
                        mainNs.Add(ReadFrame(main));
                        scriptNs.Add(ReadFrame(scripts));
                        yawTravel += Mathf.Abs(Mathf.DeltaAngle(previousYaw, yaw));
                        distance += Vector3.Distance(previousPosition, position);
                    }
                    completedFrameTicks = tickCount - previousTicks;
                    previousTicks = tickCount;
                    previousYaw = yaw;
                    previousPosition = position;
                }
            }
            finally
            {
                rig.input.SimulatedMove = Vector2.zero;
                rig.input.SimulatedLook = Vector2.zero;
                if (machineInPlay != null) machineInPlay.SetMoveInput(Vector2.zero);
                Object.Destroy(tickProbe);
            }

            int collectionCount = GC.CollectionCount(0) - collections;
            Assert.That(frameMs.Count, Is.GreaterThan(0), $"{label} 프레임 샘플");
            Debug.Log($"[ShopFrame] {label}; n={frameMs.Count} over {frameMs.Sum() * 0.001:F2}s; frame ms {Stats(frameMs.ToArray())}; " +
                $"FixedUpdate ave={ticks.Average():F2} max={ticks.Max()}; " +
                $"GC B/frame {Metric(gcBytes, 1d)} collections={collectionCount}; Physics.Simulate ms/frame {Metric(physicsNs, 1e-6)}; " +
                $"Main Thread ms/frame {Metric(mainNs, 1e-6)}; BehaviourUpdate ms/frame {Metric(scriptNs, 1e-6)}; " +
                $"awake at sample start: prizes={awakePrizes}/{bodies.Length}, mechanism={awakeMechanisms}/{mechanismBodies.Length}; " +
                $"awake prizes ave={(double)sumAwake / frameMs.Count:F2} max={peakAwake}; asleep at start={bodies.Length - awakePrizes}; " +
                $"untouched cabinets awake max={peakUntouched}/{untouched.Length}; " +
                $"travel={distance:F2}m, yaw={yawTravel:F1}deg; " +
                $"fixedDeltaTime={Time.fixedDeltaTime:F3}; batch={Application.isBatchMode}; vSync={QualitySettings.vSyncCount}");
            foreach (int peak in Enumerable.Range(0, frameMs.Count).OrderByDescending(i => frameMs[i]).Take(5))
                Debug.Log($"[ShopFrame] {label}; peak frame={peak}; ms={frameMs[peak]:F3}; FixedUpdate={ticks[peak]}; " +
                    $"GC bytes={gcBytes[peak]}; Physics.Simulate ns={physicsNs[peak]}; BehaviourUpdate ns={scriptNs[peak]}");
            Assert.That(yawTravel, Is.GreaterThan(1f), $"{label} 둘러보기");
            Assert.That(distance, Is.GreaterThan(0.05f), $"{label} 걷기");
            Assert.That(ticks.Max(), Is.GreaterThan(0), $"{label} FixedUpdate 샘플");
            if (shop != null) Assert.That(peakUntouched, Is.Zero, $"{label} 조작하지 않은 기계의 인형은 잠들어야 함");
            if (machineInPlay != null)
            {
                Assert.That(grabbed, Is.True, $"{label} 집게가 더미를 잡는 구간이 필요함");
                Assert.That(peakAwake, Is.GreaterThan(0), $"{label} 더미의 물리 접촉이 필요함");
            }
        }

        static int CountAwake(Rigidbody[] bodies)
        {
            int count = 0;
            foreach (var body in bodies)
                if (body.gameObject.activeInHierarchy && !body.IsSleeping()) count++;
            return count;
        }

        internal static ProfilerRecorder FindRecorder(string name)
        {
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            foreach (var handle in handles)
            {
                var description = ProfilerRecorderHandle.GetDescription(handle);
                if (description.Name == name)
                    return ProfilerRecorder.StartNew(description.Category, name, 1,
                        ProfilerRecorderOptions.StartImmediately | ProfilerRecorderOptions.WrapAroundWhenCapacityReached |
                        ProfilerRecorderOptions.SumAllSamplesInFrame);
            }
            return default;
        }

        static long ReadFrame(ProfilerRecorder recorder) => recorder.Valid && recorder.Count > 0 ? recorder.LastValue : -1;

        static string Metric(List<long> samples, double scale)
        {
            var available = samples.Where(value => value >= 0).Select(value => value * scale).ToArray();
            return available.Length == 0 ? "unavailable" : Stats(available);
        }

        static string Stats(double[] samples)
        {
            Array.Sort(samples);
            int p95 = (int)Math.Ceiling(samples.Length * 0.95) - 1;
            return $"ave={samples.Average():F3} p95={samples[p95]:F3} max={samples[^1]:F3}";
        }
    }

    // The coroutine samples once per render frame. This counter increments once per simulation tick.
    public sealed class ShopFixedTickProbe : MonoBehaviour
    {
        public int Count { get; private set; }
        void FixedUpdate() => Count++;
    }
}
