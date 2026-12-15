#if CLAW_STAGE2_PERF
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Frame = Claw.ShopPerformanceCounters.FrameSample;
using Invalid = Claw.ShopPerformanceCounters.InvalidScenario;
using Scenario = Claw.ShopPerformanceCounters.ScenarioSample;

namespace Claw
{
    internal static class ShopPerformance
    {
        static readonly string[] Arguments = Environment.GetCommandLineArgs();
        static readonly bool NoCustomers = Arguments.Contains("-perfNoCustomers");
        static readonly bool NoPhone = Arguments.Contains("-perfNoPhone");
        static readonly bool NoVSync = Arguments.Contains("-perfNoVSync");
        static readonly bool HasVariant = NoCustomers || NoPhone || NoVSync;
        internal static bool Requested => HasVariant || Arguments.Contains("-perfTest");

        static readonly (string name, Func<Frame, double> value)[] Metrics =
        {
            ("frameMs", frame => frame.Wall), ("mainMs", frame => frame.Main), ("renderMs", frame => frame.Render),
            ("gpuMs", frame => frame.Gpu), ("presentWaitMs", frame => frame.PresentWait),
            ("fixedSteps", frame => frame.FixedSteps), ("fixedScriptsMs", frame => frame.FixedScripts),
            ("physicsMs", frame => frame.Physics), ("scriptUpdateMs", frame => frame.Scripts),
            ("physicsPerStepMs", frame => frame.FixedSteps > 0 ? frame.Physics / frame.FixedSteps : double.NaN),
            ("earlyMs", frame => frame.Early), ("preLateMs", frame => frame.PreLate), ("postLateMs", frame => frame.PostLate),
            ("presentLoopMs", frame => frame.PresentLoop), ("framePacingMs", frame => frame.FramePacing),
            ("gcAllocBytes", frame => frame.Allocated), ("gcMainThreadAllocBytes", frame => frame.MainThreadAllocated),
            ("gcCollections", frame => frame.Collections), ("batches", frame => frame.Batches),
            ("drawCalls", frame => frame.DrawCalls), ("setPass", frame => frame.SetPass),
            ("activeDynamic", frame => frame.ActiveDynamic), ("contactPairs", frame => frame.ContactPairs),
            ("syncedBodies", frame => frame.SyncedBodies),
            ("awakeShopRigidbodies", frame => frame.Scenario.AwakePlayingPrizes +
                frame.Scenario.AwakeIdlePrizes + frame.Scenario.AwakeMechanisms),
            ("awakePlayingPrizes", frame => frame.Scenario.AwakePlayingPrizes),
            ("awakeIdlePrizes", frame => frame.Scenario.AwakeIdlePrizes),
            ("awakeUnreservedPrizes", frame => frame.Scenario.AwakeUnreservedPrizes),
            ("awakeMechanisms", frame => frame.Scenario.AwakeMechanisms)
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void LoadShop()
        {
            if (!Requested) return;
            ShopLaunch.SaveRoot = Path.Combine(Application.temporaryCachePath, "stage2-performance-saves");
            Application.runInBackground = true;
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            if (SceneManager.GetActiveScene().name != ShopLaunch.ShopScene)
                SceneManager.LoadSceneAsync(ShopLaunch.ShopScene);
        }

        internal static IEnumerator Measure(ShopRun shop)
        {
            const float warmupSeconds = 30f, sampleSeconds = 60f;
            const int runs = 3;
            yield return null;

            shop.ConfirmMorningReport();
            shop.Cycle.State.today.schedule = Array.Empty<CustomerPlan>();
            shop.Cycle.Open();
            if (!NoCustomers) shop.Customers.StartPerformanceFixture();
            if (!NoPhone) shop.OpenPhone(PhoneApp.Ledger);
            shop.input.enabled = false;
            shop.player.MoveInput = Vector2.zero;
            var uiInput = UnityEngine.EventSystems.EventSystem.current?.currentInputModule;
            if (uiInput != null) uiInput.enabled = false;
            shop.player.Teleport(new Vector3(0.35f, 0f, -5.9f), Quaternion.identity);
            shop.cameraRig.AimAt(new Vector3(0f, 1.4f, 2.5f));

            int originalVSync = QualitySettings.vSyncCount;
            int originalTargetRate = Application.targetFrameRate;
            if (NoVSync)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }

            string variant = HasVariant
                ? string.Join("+", new[] { NoCustomers ? "noCustomers" : null, NoPhone ? "noPhone" : null, NoVSync ? "noVSync" : null }
                    .Where(name => name != null))
                : "baseline";
            string path = Path.Combine(Application.persistentDataPath, "stage2-performance.txt");
            bool diagnosticOnly = NoCustomers || NoPhone || UnityEngine.Debug.isDebugBuild;
            bool passed = true, valid = true;
            try
            {
                using var counters = new ShopPerformanceCounters();
                using var log = new StreamWriter(path, append: true);
                log.WriteLine();
                log.WriteLine(FormattableString.Invariant(
                    $"sessionUtc={DateTime.UtcNow:O} variant={variant} development={UnityEngine.Debug.isDebugBuild} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} vSync={QualitySettings.vSyncCount} targetFrameRate={Application.targetFrameRate} graphics={SystemInfo.graphicsDeviceType} refreshHz={Screen.currentResolution.refreshRateRatio.value:F3} fixedDeltaTime={Time.fixedDeltaTime:F3} maximumDeltaTime={Time.maximumDeltaTime:F3} jobWorkers={Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount}"));
                log.WriteLine(counters.Sources);
                var bodies = new BodySamples(shop, log);
                log.Flush();

                var framesByRun = new List<Frame>[runs];
                var invalidByRun = new int[runs];
                var simulatedByRun = new double[runs];
                for (int i = 0; i < framesByRun.Length; i++) framesByRun[i] = new List<Frame>(32768);

                double warmUntil = Time.realtimeSinceStartupAsDouble + warmupSeconds;
                while (Time.realtimeSinceStartupAsDouble < warmUntil)
                {
                    counters.CaptureTimings();
                    yield return null;
                }

                for (int run = 0; run < runs; run++)
                {
                    var frames = framesByRun[run];
                    int invalidFrames = 0;
                    var scenario = new Scenario();
                    SampleScenario(shop, bodies, ref scenario);
                    double simulationStart = Time.timeAsDouble;
                    double end = Time.realtimeSinceStartupAsDouble + sampleSeconds;
                    do
                    {
                        yield return null;
                        var frame = counters.PreviousFrame();
                        frame.Scenario = scenario;
                        frames.Add(frame);
                        counters.CaptureTimings(frames);
                        if (scenario.Invalid != Invalid.None) invalidFrames++;
                        SampleScenario(shop, bodies, ref scenario);
                    }
                    while (Time.realtimeSinceStartupAsDouble < end);
                    simulatedByRun[run] = Time.timeAsDouble - simulationStart;

                    // FrameTimingManager publishes completed timings a few frames after the CPU sample.
                    if (counters.FrameTimingEnabled)
                    {
                        for (int i = 0; i < 8; i++)
                        {
                            yield return null;
                            counters.CaptureTimings(frames);
                        }
                    }

                    invalidByRun[run] = invalidFrames;
                }

                log.WriteLine($"{Screen.width} x {Screen.height} variant={variant}");
                for (int run = 0; run < runs; run++)
                {
                    var frames = framesByRun[run];
                    int invalidFrames = invalidByRun[run];
                    double p95 = Percentile(frames.Select(frame => frame.Wall).OrderBy(ms => ms).ToArray());
                    int stalls = frames.Count(frame => frame.Wall > 50d);
                    valid &= invalidFrames == 0;
                    passed &= stalls == 0 && invalidFrames == 0 && (!NoVSync || p95 <= 16.7d);
                    WriteRun(log, variant, run + 1, frames, p95, stalls, invalidFrames, simulatedByRun[run]);
                }

                if (diagnosticOnly) log.WriteLine($"variant={variant} comparisonOnly=True valid={valid}");
                else log.WriteLine($"variant={variant} passed={passed}");
            }
            finally
            {
                if (NoVSync)
                {
                    QualitySettings.vSyncCount = originalVSync;
                    Application.targetFrameRate = originalTargetRate;
                }
            }

            UnityEngine.Debug.Log($"[Stage2] 성능 측정 결과 {path}");
            Application.Quit((diagnosticOnly ? valid : passed) ? 0 : 1);
        }

        static void SampleScenario(ShopRun shop, BodySamples bodies, ref Scenario frame)
        {
            frame.Width = Screen.width;
            frame.Height = Screen.height;
            frame.Focus = Application.isFocused;
            frame.Phase = shop.Cycle.Phase;
            frame.Phone = shop.Phone.IsOpen;
            frame.TimeScale = Time.timeScale;
            frame.Paused = shop.IsPaused;
            frame.People = shop.Customers.PeopleInside;
            frame.Rounds = 0;
            var visits = shop.Customers.Visits;
            for (int i = 0; i < visits.Count; i++)
                if (visits[i].RoundActive) frame.Rounds++;
            frame.Invalid = Invalid.None;
            if (frame.Width != 1920 || frame.Height != 1080) frame.Invalid |= Invalid.Resolution;
            if (frame.Phone == NoPhone) frame.Invalid |= Invalid.Phone;
            if (QualitySettings.vSyncCount != (NoVSync ? 0 : 1)) frame.Invalid |= Invalid.VSync;
            if (frame.Phase != DayPhase.Open) frame.Invalid |= Invalid.Phase;
            if (frame.People != (NoCustomers ? 0 : 8)) frame.Invalid |= Invalid.People;
            if (frame.Rounds != (NoCustomers ? 0 : 4)) frame.Invalid |= Invalid.Rounds;
            if (frame.Paused || frame.TimeScale != 1f) frame.Invalid |= Invalid.Paused;
            bodies.Sample(ref frame);
        }

        sealed class BodySamples
        {
            readonly (ShopPrizes cabinet, Rigidbody[] prizes, Rigidbody[] mechanisms)[] _cabinets;
            readonly CustomerFloor _floor;
            double _nextSample;
            int _playing, _idle, _unreserved, _mechanisms;

            public BodySamples(ShopRun shop, StreamWriter log)
            {
                _floor = shop.Customers;
                _cabinets = new (ShopPrizes, Rigidbody[], Rigidbody[])[shop.cabinets.Length];
                int shellLayer = LayerMask.NameToLayer(ClawPhysicsLayers.PrizeShell);
                for (int i = 0; i < _cabinets.Length; i++)
                {
                    var cabinet = shop.cabinets[i];
                    var prizes = cabinet.startingPrizes.Select(prize => prize.Body).ToArray();
                    var mechanisms = cabinet.machine.GetComponentsInChildren<Rigidbody>(true).Except(prizes).ToArray();
                    var colliders = cabinet.startingPrizes.SelectMany(prize => prize.GetComponentsInChildren<Collider>(true)).ToArray();
                    _cabinets[i] = (cabinet, prizes, mechanisms);
                    log.WriteLine($"cabinet={i + 1} prizes={prizes.Length} prizeColliders={colliders.Length} meshColliders={colliders.Count(c => c is MeshCollider)} shellColliders={colliders.Count(c => c.gameObject.layer == shellLayer)}");
                }
            }

            public void Sample(ref Scenario frame)
            {
                double now = Time.realtimeSinceStartupAsDouble;
                if (now >= _nextSample)
                {
                    _nextSample = now + 0.25d;
                    _playing = _idle = _unreserved = _mechanisms = 0;
                    for (int i = 0; i < _cabinets.Length; i++)
                    {
                        var (cabinet, prizes, mechanisms) = _cabinets[i];
                        int awake = CountAwake(prizes);
                        if (cabinet.machine.State == ClawState.Idle) _idle += awake;
                        else _playing += awake;
                        if (!_floor.HasReservation(i)) _unreserved += awake;
                        _mechanisms += CountAwake(mechanisms);
                    }
                }
                frame.AwakePlayingPrizes = _playing;
                frame.AwakeIdlePrizes = _idle;
                frame.AwakeUnreservedPrizes = _unreserved;
                frame.AwakeMechanisms = _mechanisms;
            }

            static int CountAwake(Rigidbody[] bodies)
            {
                int count = 0;
                foreach (var body in bodies)
                    if (body.gameObject.activeInHierarchy && !body.isKinematic && !body.IsSleeping()) count++;
                return count;
            }
        }

        static void WriteRun(StreamWriter log, string variant, int run, List<Frame> frames, double p95, int stalls,
            int invalid, double simulatedSeconds)
        {
            log.WriteLine(FormattableString.Invariant(
                $"variant={variant} run={run} frames={frames.Count} p95Ms={p95:F3} over50Ms={stalls} invalidScenarioFrames={invalid} frameTimingMatches={frames.Count(frame => frame.HasTiming)} gcCollectionsTotal={frames.Sum(frame => frame.Collections):F0} maxFixedSteps={frames.Max(frame => frame.FixedSteps):F0} simulatedSeconds={simulatedSeconds:F3}"));
            foreach (var metric in Metrics)
            {
                var samples = frames.Select(metric.value).Where(value => !double.IsNaN(value)).OrderBy(value => value).ToArray();
                string mean = samples.Length == 0 ? "unavailable" : Format(samples.Average());
                string p95Metric = samples.Length == 0 ? "unavailable" : Format(Percentile(samples));
                log.WriteLine($"  {metric.name} avg={mean} p95={p95Metric} samples={samples.Length}");
            }
            Invalid previousInvalid = Invalid.None;
            bool previousFocus = true;
            foreach (var frame in frames)
            {
                var scenario = frame.Scenario;
                if (scenario.Invalid != previousInvalid || scenario.Focus != previousFocus)
                    log.WriteLine($"  scenario frame={frame.Number} invalid={scenario.Invalid} {DescribeScenario(scenario)}");
                previousInvalid = scenario.Invalid;
                previousFocus = scenario.Focus;
                if (frame.Wall <= 50d) continue;
                var row = new StringBuilder($"  stall frame={frame.Number} timingMatched={frame.HasTiming} invalid={scenario.Invalid} {DescribeScenario(scenario)}");
                foreach (var metric in Metrics)
                {
                    double value = metric.value(frame);
                    row.Append(' ').Append(metric.name).Append('=').Append(double.IsNaN(value) ? "unavailable" : Format(value));
                }
                log.WriteLine(row.ToString());
            }
            log.Flush();
        }

        static string DescribeScenario(Scenario frame) =>
            $"size={frame.Width}x{frame.Height} focused={frame.Focus} phone={frame.Phone} phase={frame.Phase} people={frame.People} rounds={frame.Rounds} paused={frame.Paused} timeScale={frame.TimeScale}";

        static string Format(double value) => value.ToString("F3", CultureInfo.InvariantCulture);

        static double Percentile(double[] sorted) => sorted[(int)Math.Ceiling(sorted.Length * 0.95d) - 1];
    }
}
#endif
