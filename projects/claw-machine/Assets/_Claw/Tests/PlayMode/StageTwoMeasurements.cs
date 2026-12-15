using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Claw.Tests
{
    public sealed class StageTwoMeasurements
    {
        const int TrialsPerSeed = 40;
        const float FixedStep = 0.01f, DayScale = 12f, PhysicsScale = 32f;
        const int OneHourMs = 60 * 60 * 1000;
        static readonly int[] Seeds = { 117, 223, 349, 461, 557 };
        float _previousScale, _previousFixed, _previousMaximum;

        [SetUp]
        public void SetUp()
        {
            _previousScale = Time.timeScale;
            _previousFixed = Time.fixedDeltaTime;
            _previousMaximum = Time.maximumDeltaTime;
            Time.timeScale = DayScale;
            Time.fixedDeltaTime = FixedStep;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _previousScale;
            Time.fixedDeltaTime = _previousFixed;
            Time.maximumDeltaTime = _previousMaximum;
        }

        [UnityTest, Explicit("물리 통계 400판"), Category("PhysicsStats"), Timeout(4 * OneHourMs)]
        public IEnumerator PhysicsSuccessRates()
        {
            bool diagnostics = HasArgument("-stage2TargetDiagnostics");
            bool preview = HasArgument("-stage2PhysicsPreview");
            int trials = diagnostics ? 10 : preview ? 1 : TrialsPerSeed;
            int seeds = diagnostics ? 1 : Seeds.Length;
            string logName = diagnostics ? "stage2-target-diagnostics.txt" :
                preview ? "stage2-physics-stats-preview.txt" : "stage2-physics-stats.txt";
            using var log = OpenLog(logName);
            var timer = Stopwatch.StartNew();
            Line(log, $"preview={preview} diagnostics={diagnostics} targetTimeScale={PhysicsScale:F0} fixedDeltaTime={FixedStep:F2} roundPerSeed={trials}");
            yield return StageTwoPlayTests.LoadMorning();
            var run = StageTwoPlayTests.Current;
            var sources = run.cabinets;
            var machines = run.Cycle.State.machines;
            var activeRoots = run.gameObject.scene.GetRootGameObjects().Where(root => root.activeSelf).ToArray();
            var activeSources = sources.Where(cabinet => cabinet.gameObject.activeSelf).ToArray();

            Time.timeScale = PhysicsScale;
            // Let the isolated machine use more fixed steps per rendered frame without enlarging the step.
            Time.maximumDeltaTime = PhysicsScale * FixedStep;
            Line(log, $"phase=isolating-shop maxDeltaTime={Time.maximumDeltaTime:F2} wallSeconds={timer.Elapsed.TotalSeconds:F2}");
            try
            {
                foreach (var root in activeRoots) root.SetActive(false);
                foreach (var source in activeSources) source.gameObject.SetActive(false);
                int ordinaryTotal = 0, expertTotal = 0, higher = 0;
                double trialWallSeconds = 0;
                for (int seedIndex = 0; seedIndex < seeds; seedIndex++)
                {
                    int seed = Seeds[seedIndex];
                    var seedTimer = Stopwatch.StartNew();
                    var source = sources[seedIndex];
                    var state = machines[seedIndex];
                    int ordinary = 0, expert = 0;
                    for (int trial = 0; trial < trials; trial++)
                    {
                        var kind = trial % 2 == 0 ? CustomerKind.Student : CustomerKind.Worker;
                        if (!diagnostics)
                        {
                            yield return Trial(source, state, seed, trial, kind, log, (won, seconds) =>
                            {
                                if (won) ordinary++;
                                trialWallSeconds += seconds;
                            });
                        }
                        yield return Trial(source, state, seed, trial, CustomerKind.Expert, log, (won, seconds) =>
                        {
                            if (won) expert++;
                            trialWallSeconds += seconds;
                        });
                    }
                    ordinaryTotal += ordinary;
                    expertTotal += expert;
                    if (expert > ordinary) higher++;
                    if (!diagnostics)
                        Line(log, $"seed={seed} machine={state.id + 1} ordinary={ordinary}/{trials} ({(double)ordinary / trials:P1}) expert={expert}/{trials} ({(double)expert / trials:P1}) seedWallSeconds={seedTimer.Elapsed.TotalSeconds:F1} wallSeconds={timer.Elapsed.TotalSeconds:F1}");
                }

                int total = trials * seeds;
                double regularRate = (double)ordinaryTotal / total, expertRate = (double)expertTotal / total;
                if (diagnostics)
                {
                    Line(log, $"diagnosticSeed={Seeds[0]} expert={expertTotal}/{trials} wallSeconds={timer.Elapsed.TotalSeconds:F1}");
                }
                else if (preview)
                {
                    double projectedMinutes = trialWallSeconds / (2 * total) * (2 * TrialsPerSeed * Seeds.Length) / 60d;
                    Line(log, $"previewPairs={total} projectedTrialMinutes400={projectedMinutes:F1} wallSeconds={timer.Elapsed.TotalSeconds:F1}");
                }
                else
                {
                    Line(log, $"ordinary={regularRate:P1} expert={expertRate:P1} gap={(expertRate - regularRate) * 100:F1}pp higher={higher}/{Seeds.Length} wallSeconds={timer.Elapsed.TotalSeconds:F1}");
                    Assert.That(regularRate, Is.InRange(0.05d, 0.60d));
                    Assert.That(expertTotal - ordinaryTotal, Is.GreaterThanOrEqualTo(total / 10));
                    Assert.That(higher, Is.GreaterThanOrEqualTo(4));
                }
            }
            finally
            {
                foreach (var source in activeSources) source.gameObject.SetActive(true);
                foreach (var root in activeRoots) root.SetActive(true);
            }
        }

        static IEnumerator Trial(ShopPrizes source, MachineState state, int seed, int trial, CustomerKind kind,
            StreamWriter log, Action<bool, double> result)
        {
            string label = $"seed={seed} machine={state.id + 1} trial={trial + 1} kind={kind}";
            Line(log, $"{label} status=starting");
            var timer = Stopwatch.StartNew();
            // Clone the actual shop cabinet so each pair uses the same poses, materials and joints.
            var clone = Object.Instantiate(source.gameObject, source.transform.position, source.transform.rotation);
            try
            {
                clone.transform.localScale = source.transform.lossyScale;
                foreach (var renderer in clone.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
                foreach (var light in clone.GetComponentsInChildren<Light>(true)) light.enabled = false;
                var cabinet = clone.GetComponent<ShopPrizes>();
                var driver = clone.AddComponent<StageTwoPhysicsTickDriver>();
                cabinet.machine.clawAudio = null;
                var audio = clone.GetComponentsInChildren<ClawAudio>(true);
                foreach (var sound in audio) sound.enabled = false;
                int prizesWon = 0;
                cabinet.machine.PrizeWon += prize =>
                {
                    prizesWon++;
                    cabinet.Remove(prize);
                };
                clone.SetActive(true);
                cabinet.BeginStabilization();
                cabinet.Bind(state, true);
                cabinet.ReleaseBodies();
                Physics.SyncTransforms();
                cabinet.SleepBakedBodies();

                var random = DaySeed.Random(seed, 1, "physicsStats", trial);
                var plan = CustomerSpawner.Sample(BalanceConfig.Customer(kind), random, trial, BalanceConfig.OpenHour);
                driver.Prepare(cabinet, plan);

                const double stallSeconds = 20d;
                double lastStepAt = timer.Elapsed.TotalSeconds;
                double roundStart = lastStepAt;
                int lastFixedTick = driver.FixedTicks;
                while (!driver.Done && timer.Elapsed.TotalSeconds - lastStepAt < stallSeconds)
                {
                    yield return null;
                    if (driver.FixedTicks == lastFixedTick) continue;
                    lastFixedTick = driver.FixedTicks;
                    lastStepAt = timer.Elapsed.TotalSeconds;
                }

                double wallSeconds = timer.Elapsed.TotalSeconds;
                float simSeconds = driver.RoundTicks * FixedStep;
                double effectiveScale = simSeconds / Math.Max(0.001d, wallSeconds - roundStart);
                string status = !driver.Done ? "fixedTickStalled" : driver.StartRejected ? "startRejected" :
                    driver.TimedOut ? "roundTimeout" : "finished";
                Line(log, $"{label} status={status} state={cabinet.machine.State} success={prizesWon > 0} prizes={prizesWon} fixedTicks={driver.FixedTicks} measuredTicks={driver.RoundTicks} simulatedSeconds={simSeconds:F2} wallSeconds={wallSeconds:F2} effectiveTimeScale={effectiveScale:F2}");
                if (driver.TargetTrace != null) Line(log, $"{label} {driver.TargetTrace.Report()}");
                Assert.That(status, Is.EqualTo("finished"), label);
                result(prizesWon > 0, wallSeconds);
            }
            finally
            {
                clone.SetActive(false);
                Object.Destroy(clone);
            }
            yield return null;
        }

        [UnityTest, Explicit("실제 영업 하루 5회"), Category("DayMetrics"), Timeout(OneHourMs)]
        public IEnumerator OpenDayMetrics()
        {
            bool preview = HasArgument("-stage2DayPreview");
            int count = preview ? 1 : Seeds.Length;
            using var log = OpenLog(preview ? "stage2-day-metrics-preview.txt" : "stage2-day-metrics.txt");
            var timer = Stopwatch.StartNew();
            Line(log, $"preview={preview} days={count} baseVisitsPerHour={BalanceConfig.VisitsPerHour:F2} timeScale={Time.timeScale:F0} fixedDeltaTime={Time.fixedDeltaTime:F2} refillBelow={BalanceConfig.HopperWarning}");
            int totalPlays = 0;
            bool allBalanced = true;
            for (int seedIndex = 0; seedIndex < count; seedIndex++)
            {
                int seed = Seeds[seedIndex];
                var dayTimer = Stopwatch.StartNew();
                Line(log, $"seed={seed} status=starting");
                yield return StageTwoPlayTests.LoadMorning();
                var run = StageTwoPlayTests.Current;
                var cycle = run.Cycle;
                var customers = run.Customers;
                customers.MeasureRoutes = true;
                cycle.State.slotSeed = seed;
                var schedule = CustomerSpawner.Generate(cycle.State);
                cycle.State.today.schedule = schedule;
                Assert.That(cycle.Open(), Is.True);
                var maxPeople = new int[BalanceConfig.CloseHour - BalanceConfig.OpenHour];
                var maxBodies = new int[maxPeople.Length];
                int refills = 0;
                while (cycle.Phase == DayPhase.Open)
                {
                    int hour = (int)cycle.TradingHour;
                    int bin = hour - BalanceConfig.OpenHour;
                    maxPeople[bin] = Math.Max(maxPeople[bin], customers.OccupancyCount);
                    maxBodies[bin] = Math.Max(maxBodies[bin], customers.PeopleInside);
                    // The fixture emulates an attentive owner refilling the hopper when it turns yellow.
                    if (cycle.State.coins.hopper < BalanceConfig.HopperWarning && cycle.Economy.FillHopper() > 0) refills++;
                    yield return null;
                }
                yield return StageTwoPlayTests.WaitFor(() => cycle.ClosingReady, "하루 정산");
                var day = cycle.Ledger;
                totalPlays += day.customerPlays;
                allBalanced &= day.IsBalanced;
                Line(log,
                    $"seed={seed} scheduled={day.scheduledVisits} entered={day.admittedVisits} played={day.playedVisits} turnedAway={customers.TurnedAway} machineWaits={customers.MachineWaits} doorWaits={customers.DoorWaits} switches={customers.MachineSwitches} rounds={day.customerPlays} roundSeconds={day.AverageRoundSeconds:F2} occupiedSecondsPerRound={day.AverageOccupiedSeconds:F2} roundsPerAdmission={day.PlaysPerAdmission:F2} refill={refills} noChange={day.noChangeDepartures} balanced={day.IsBalanced} dayWallSeconds={dayTimer.Elapsed.TotalSeconds:F1} wallSeconds={timer.Elapsed.TotalSeconds:F1}");
                foreach (var definition in BalanceConfig.Customers)
                {
                    var kind = definition.Kind;
                    int scheduled = schedule.Count(plan => plan.kind == kind);
                    Line(log, $"seed={seed} kind={kind} scheduled={scheduled} entered={customers.AdmittedVisits(kind)} rounds={customers.RoundsPlayed(kind)}");
                }
                for (int bin = 0; bin < maxPeople.Length; bin++)
                {
                    int hour = BalanceConfig.OpenHour + bin;
                    Line(log, $"seed={seed} hour={hour:D2}:00-{hour + 1:D2}:00 maxPeople={maxPeople[bin]} maxBodies={maxBodies[bin]}");
                }
                foreach (var state in cycle.State.machines)
                {
                    var machine = day.perMachine.Find(entry => entry.machineId == state.id);
                    float occupied = machine?.occupiedSeconds ?? 0f;
                    Line(log, $"seed={seed} machine={state.id + 1} rounds={machine?.plays ?? 0} occupiedSeconds={occupied:F2} utilization={occupied / BalanceConfig.OpenSeconds:P1}");
                }
                foreach (CustomerFloor.VisitActivity activity in Enum.GetValues(typeof(CustomerFloor.VisitActivity)))
                {
                    var stats = customers.Activity(activity);
                    Line(log, $"seed={seed} activity={activity} count={stats.Count} avgSeconds={stats.TotalSeconds / Math.Max(1, stats.Count):F2} maxSeconds={stats.MaxSeconds:F2}");
                }
                foreach (CustomerRouteTarget target in Enum.GetValues(typeof(CustomerRouteTarget)))
                {
                    var route = customers.Routes(target);
                    Line(log, $"seed={seed} target={target} walkOver20Seconds={route.Over20Seconds} failedPaths={route.FailedPaths} retries={route.Retries} abandons={route.Abandons}");
                }
            }

            double average = (double)totalPlays / count;
            if (preview) Line(log, $"previewDays={count} rounds={totalPlays} wallSeconds={timer.Elapsed.TotalSeconds:F1}");
            else Line(log, $"meanRounds={average:F2} days={count} target=80..120 wallSeconds={timer.Elapsed.TotalSeconds:F1}");
            Assert.That(allBalanced, Is.True, "시드별 정산식");
            if (!preview) Assert.That(average, Is.InRange(80d, 120d));
        }

#if UNITY_EDITOR
        [UnityTest, Explicit("Editor Play 30초 워밍업과 60초 프레임 측정"), Category("FrameStats"), Timeout(240000)]
        public IEnumerator EditorShopFrameStats()
        {
            // Keep the sampling buffer outside the measured interval, even in a high-FPS batch run.
            var samples = new double[262144];
            int[] stepHistogram = new int[12];
            Time.timeScale = 1f;
            yield return StageTwoPlayTests.LoadMorning();
            var run = StageTwoPlayTests.Current;
            run.Cycle.State.today.schedule = Array.Empty<CustomerPlan>();
            Assert.That(run.Cycle.Open(), Is.True);
            run.Customers.StartPerformanceFixture();
            run.input.enabled = false;
            run.player.Teleport(new Vector3(0.35f, 0f, -5.9f), Quaternion.identity);
            run.cameraRig.AimAt(new Vector3(0f, 1.4f, 2.5f));
            yield return new WaitForSecondsRealtime(30f);
            long allocationProbe = GC.GetAllocatedBytesForCurrentThread();
            GC.KeepAlive(new byte[1024]);
            bool hasThreadCounter = GC.GetAllocatedBytesForCurrentThread() > allocationProbe;
            run.MeasureEditorAllocations = hasThreadCounter;
            using var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            var start = Scenario(run);
            var end = start;
            int frames = 0, sampleCount = 0, stalls = 0, allocations = 0, invalid = 0;
            int invalidMachineFrames = 0, noFixedSamples = 0, fixedSamples = 0, previousSteps = -1;
            long bytes = 0, maxBytes = 0;
            long bytesWithoutFixedStep = 0, bytesWithFixedStep = 0;
            double totalMs = 0d;
            double startedAt = Time.realtimeSinceStartupAsDouble;
            double previousWall = startedAt, previousFixed = Time.fixedTimeAsDouble;
            while (previousWall - startedAt < 60d)
            {
                yield return null;
                double wall = Time.realtimeSinceStartupAsDouble;
                double ms = (wall - previousWall) * 1000d;
                frames++;
                totalMs += ms;
                if (sampleCount < samples.Length) samples[sampleCount++] = ms;
                if (ms > 50d) stalls++;
                double fixedTime = Time.fixedTimeAsDouble;
                int steps = Mathf.RoundToInt((float)((fixedTime - previousFixed) / Time.fixedDeltaTime));
                stepHistogram[Mathf.Clamp(steps, 0, stepHistogram.Length - 1)]++;
                if (gc.Valid && gc.Count > 0)
                {
                    long allocated = gc.LastValue;
                    bytes += allocated;
                    maxBytes = Math.Max(maxBytes, allocated);
                    allocations++;
                    // LastValue belongs to the completed frame, so use its fixed-step count.
                    if (previousSteps == 0) { noFixedSamples++; bytesWithoutFixedStep += allocated; }
                    if (previousSteps > 0) { fixedSamples++; bytesWithFixedStep += allocated; }
                }
                end = Scenario(run);
                if (run.Cycle.Phase != DayPhase.Open || end.bodies != 8 || end.rounds != 4 || end.machines != 4) invalid++;
                if (end.machines != 4) invalidMachineFrames++;
                previousWall = wall;
                previousFixed = fixedTime;
                previousSteps = steps;
            }
            run.MeasureEditorAllocations = false;
            Array.Sort(samples, 0, sampleCount);
            using var log = OpenLog("stage2-editor-frames.txt");
            Line(log, $"frames={frames} p95Samples={sampleCount} averageMs={totalMs / frames:F3} p95Ms={samples[(int)Math.Ceiling(sampleCount * 0.95d) - 1]:F3} over50Ms={stalls} invalidScenarioFrames={invalid} maxDeltaTime={Time.maximumDeltaTime:F3} fixedDeltaTime={Time.fixedDeltaTime:F3}");
            Line(log, $"startBodies={start.bodies} startRounds={start.rounds} startRunningMachines={start.machines} endBodies={end.bodies} endRounds={end.rounds} endRunningMachines={end.machines}");
            Line(log, $"invalidMachineFrames={invalidMachineFrames}");
            for (int i = 0; i < stepHistogram.Length; i++)
                if (stepHistogram[i] != 0) Line(log, $"fixedSteps={(i == stepHistogram.Length - 1 ? ">=11" : i.ToString())} frames={stepHistogram[i]}");
            if (allocations > 0) Line(log, $"gcSamples={allocations} gcTotalBytes={bytes} gcMeanBytes={(double)bytes / allocations:F1} gcMaxBytes={maxBytes}");
            else log.WriteLine("gc=unavailable");
            if (noFixedSamples + fixedSamples > 0)
                Line(log, $"gcNoFixedSamples={noFixedSamples} gcNoFixedMeanBytes={(double)bytesWithoutFixedStep / Math.Max(1, noFixedSamples):F1} gcWithFixedSamples={fixedSamples} gcWithFixedMeanBytes={(double)bytesWithFixedStep / Math.Max(1, fixedSamples):F1}");
            if (hasThreadCounter)
                Line(log, $"gcCustomerUpdateBytes={run.EditorCustomerUpdateBytes} gcCustomerFixedBytes={run.EditorCustomerFixedBytes} gcHudUpdateBytes={run.EditorHudUpdateBytes}");
            if (HasArgument("-stage2GcCallstacks")) yield return CaptureEditorAllocations();

            static (int bodies, int rounds, int machines) Scenario(ShopRun run)
            {
                int rounds = 0, machines = 0;
                var visitors = run.Customers.Visits;
                for (int i = 0; i < visitors.Count; i++) if (visitors[i].RoundActive) rounds++;
                foreach (var cabinet in run.cabinets) if (cabinet.machine.State != ClawState.Idle) machines++;
                return (run.Customers.PeopleInside, rounds, machines);
            }
        }

        static IEnumerator CaptureEditorAllocations()
        {
            bool enabled = UnityEngine.Profiling.Profiler.enabled;
            bool callstacks = UnityEngine.Profiling.Profiler.enableAllocationCallstacks;
            bool binaryLog = UnityEngine.Profiling.Profiler.enableBinaryLog;
            string oldLog = UnityEngine.Profiling.Profiler.logFile;
            try
            {
                UnityEngine.Profiling.Profiler.logFile = Path.GetFullPath("Logs/stage2-editor-gc.raw");
                UnityEngine.Profiling.Profiler.enableBinaryLog = true;
                UnityEngine.Profiling.Profiler.enableAllocationCallstacks = true;
                UnityEngine.Profiling.Profiler.enabled = true;
                yield return new WaitForSecondsRealtime(3f);
            }
            finally
            {
                UnityEngine.Profiling.Profiler.enabled = false;
                UnityEngine.Profiling.Profiler.enableAllocationCallstacks = callstacks;
                UnityEngine.Profiling.Profiler.enableBinaryLog = binaryLog;
                UnityEngine.Profiling.Profiler.logFile = oldLog;
                UnityEngine.Profiling.Profiler.enabled = enabled;
            }
        }
#endif

        static bool HasArgument(string argument) => Environment.GetCommandLineArgs().Contains(argument);

        static StreamWriter OpenLog(string name)
        {
            Directory.CreateDirectory("Logs");
            return new StreamWriter(Path.Combine("Logs", name), append: false) { AutoFlush = true };
        }

        static void Line(StreamWriter log, FormattableString line) => log.WriteLine(line.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    public sealed class StageTwoTargetTrace
    {
        readonly ClawMachine _machine;
        readonly CustomerClawPilot _pilot;
        readonly Vector3 _center;
        readonly float _exitDistance, _sideGuardDistance, _backGuardDistance;
        Vector2? _dropGantry, _dropHub;
        float _liftCm;
        string _contacts;

        public StageTwoTargetTrace(ShopPrizes cabinet, CustomerClawPilot pilot)
        {
            _machine = cabinet.machine;
            _pilot = pilot;
            var prize = pilot.TargetPrize;
            if (prize == null) return;
            var world = prize.Body.worldCenterOfMass;
            _center = _machine.transform.InverseTransformPoint(world);
            _exitDistance = Vector2.Distance(new Vector2(_center.x, _center.z), ClawMachineBuilder.ExitCenter) *
                _machine.transform.lossyScale.x;
            _sideGuardDistance = DistanceToInnerFace("PlayFloor/ExitLipSide", world);
            _backGuardDistance = DistanceToInnerFace("PlayFloor/ExitLipBack", world);
        }

        public void Sample()
        {
            if (!_dropGantry.HasValue && _machine.State == ClawState.Descending)
            {
                _dropGantry = _machine.GantryLocalXZ;
                var hub = _machine.transform.InverseTransformPoint(_machine.clawBody.position);
                _dropHub = new Vector2(hub.x, hub.z);
            }
            var prize = _pilot.TargetPrize;
            if (prize == null || !prize.gameObject.activeInHierarchy) return;
            var center = _machine.transform.InverseTransformPoint(prize.Body.worldCenterOfMass);
            float lift = (center.y - _center.y) * _machine.transform.lossyScale.y * 100f;
            _liftCm = Mathf.Max(_liftCm, lift);
            if (_contacts == null && _machine.State == ClawState.Ascending)
                _contacts = _machine.DescribePrizeContacts(prize);
        }

        public string Report()
        {
            float error = _dropGantry.HasValue ? Vector2.Distance(_dropGantry.Value, _pilot.TargetLocalXZ) : float.NaN;
            float hubError = _dropHub.HasValue ? Vector2.Distance(_dropHub.Value, _pilot.TargetLocalXZ) : float.NaN;
            return FormattableString.Invariant(
                $"targetUid={_pilot.TargetUid} targetComLocal=({_center.x:F4},{_center.y:F4},{_center.z:F4}) targetLocal={Point(_pilot.TargetLocalXZ)} farEdge={_pilot.UsedFarEdge} dropGantryLocal={Point(_dropGantry)} dropHubLocal={Point(_dropHub)} gantryErrorMm={error * _machine.transform.lossyScale.x * 1000f:F1} hubErrorMm={hubError * _machine.transform.lossyScale.x * 1000f:F1} exitCenterDistanceCm={_exitDistance * 100f:F1} sideGuardInnerDistanceCm={_sideGuardDistance * 100f:F1} backGuardInnerDistanceCm={_backGuardDistance * 100f:F1} targetPeakLiftCm={_liftCm:F1} targetWon={_pilot.TargetPrize != null && _pilot.TargetPrize.Won} targetContacts={_contacts ?? "unrecorded"}");
        }

        float DistanceToInnerFace(string path, Vector3 world)
        {
            var wall = _machine.transform.Find(path)?.GetComponent<BoxCollider>();
            if (wall == null) return float.NaN;
            var local = wall.transform.InverseTransformPoint(world);
            var min = wall.center - wall.size * 0.5f;
            var max = wall.center + wall.size * 0.5f;
            var face = new Vector3(min.x, Mathf.Clamp(local.y, min.y, max.y), Mathf.Clamp(local.z, min.z, max.z));
            return Vector3.Distance(world, wall.transform.TransformPoint(face));
        }

        static string Point(Vector2? point) => point.HasValue
            ? FormattableString.Invariant($"({point.Value.x:F4},{point.Value.y:F4})") : "NA";
    }
    // Install the same pilot before ClawMachine.FixedUpdate even when a render frame runs many fixed steps.
    [DefaultExecutionOrder(-100)]
    public sealed class StageTwoPhysicsTickDriver : MonoBehaviour
    {
        ShopPrizes _cabinet;
        CustomerClawPilot _pilot;
        CustomerPlan _plan;
        int _idleTick = -1, _roundLimitTicks, _prizeWaitTicks;
        public int FixedTicks { get; private set; }
        public int RoundTicks { get; private set; }
        public bool Done { get; private set; }
        public bool TimedOut { get; private set; }
        public bool StartRejected { get; private set; }
        public StageTwoTargetTrace TargetTrace { get; private set; }

        public void Prepare(ShopPrizes cabinet, CustomerPlan plan)
        {
            _cabinet = cabinet;
            _plan = plan;
            _roundLimitTicks = Mathf.CeilToInt(60f / Time.fixedDeltaTime);
            _prizeWaitTicks = Mathf.CeilToInt(BalanceConfig.RoundPrizeWait / Time.fixedDeltaTime);
        }

        void FixedUpdate()
        {
            if (_cabinet == null || Done) return;
            FixedTicks++;
            // Every trial gets exactly one stabilization tick before starting the round.
            if (FixedTicks == 1) return;
            if (_pilot == null)
            {
                _cabinet.EndStabilization();
                if (!_cabinet.machine.StartRound())
                {
                    StartRejected = true;
                    Finish();
                    return;
                }
                _pilot = new CustomerClawPilot(_cabinet, _plan, new System.Random(_plan.behaviorSeed));
                TargetTrace = new StageTwoTargetTrace(_cabinet, _pilot);
            }
            RoundTicks++;
            if (_cabinet.machine.State != ClawState.Idle)
            {
                if (RoundTicks >= _roundLimitTicks)
                {
                    TimedOut = true;
                    Finish();
                }
                else
                {
                    _pilot.Tick(Time.fixedDeltaTime);
                    TargetTrace.Sample();
                }
                return;
            }

            if (_idleTick < 0) _idleTick = RoundTicks;
            if (_cabinet.AllPrizesSleeping || RoundTicks - _idleTick >= _prizeWaitTicks) Finish();
        }

        void Finish()
        {
            Done = true;
            _cabinet.BeginStabilization(); // Close the chute at the end of the scoring window.
        }
    }
}
