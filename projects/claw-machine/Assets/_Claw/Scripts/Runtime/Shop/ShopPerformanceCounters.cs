#if CLAW_STAGE2_PERF
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace Claw
{
    internal sealed class ShopPerformanceCounters : IDisposable
    {
        readonly ProfilerRecorder _main, _render, _fixed, _physics, _scripts, _allocated, _batches, _drawCalls, _setPass;
        readonly ProfilerRecorder _activeDynamic, _contactPairs, _syncedBodies;
        readonly MeasuredPlayerLoop _loop = new();
        readonly FrameTiming[] _timings = new FrameTiming[8];
        readonly ulong _timingFrequency = FrameTimingManager.GetCpuTimerFrequency();
        ulong _lastTiming;
        public bool FrameTimingEnabled => _timingFrequency > 0 && FrameTimingManager.IsFeatureEnabled();

        public ShopPerformanceCounters()
        {
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            _main = Find(handles, "Main Thread");
            _render = Find(handles, "Render Thread");
            _fixed = Find(handles, "FixedUpdate.ScriptRunBehaviourFixedUpdate", "ScriptRunBehaviourFixedUpdate", "BehaviourFixedUpdate");
            _physics = Find(handles, "Physics.Simulate");
            _scripts = Find(handles, "BehaviourUpdate", "Update.ScriptRunBehaviourUpdate");
            _allocated = Find(handles, "GC Allocated In Frame");
            _batches = Find(handles, "Batches Count", "Total Batches Count");
            _drawCalls = Find(handles, "Draw Calls Count");
            _setPass = Find(handles, "SetPass Calls Count");
            _activeDynamic = FindPhysics(handles, "Active Dynamic Bodies", "Active Dynamic");
            _contactPairs = FindPhysics(handles, "Contacts", "Contact Pairs", "Total Contacts");
            _syncedBodies = FindPhysics(handles, "Synced Rigidbodies");
        }

        public FrameSample PreviousFrame()
        {
            var frame = _loop.Completed;
            frame.Main = Read(_main, 1e-6);
            frame.Render = Read(_render, 1e-6);
            frame.Gpu = frame.PresentWait = double.NaN;
            // Fixed markers can leave their previous sample in the ring when no step was run.
            frame.FixedScripts = frame.FixedSteps == 0 && _loop.HasFixed ? 0 : Prefer(Read(_fixed, 1e-6), frame.FixedScripts);
            frame.Physics = frame.FixedSteps == 0 && _loop.HasFixed ? 0 : Prefer(Read(_physics, 1e-6), frame.Physics);
            frame.Scripts = Prefer(Read(_scripts, 1e-6), frame.Scripts);
            frame.Allocated = Read(_allocated);
            frame.Batches = Read(_batches);
            frame.DrawCalls = Read(_drawCalls);
            frame.SetPass = Read(_setPass);
            frame.ActiveDynamic = Read(_activeDynamic);
            frame.ContactPairs = Read(_contactPairs);
            frame.SyncedBodies = Read(_syncedBodies);
            return frame;
        }

        public void CaptureTimings(List<FrameSample> frames = null)
        {
            if (!FrameTimingEnabled) return;
            FrameTimingManager.CaptureFrameTimings();
            if (frames == null || frames.Count == 0) return;

            int count = (int)FrameTimingManager.GetLatestTimings((uint)_timings.Length, _timings);
            // Older entries in the batch can arrive late. Associate by the Windows CPU timestamp.
            for (int i = count - 1; i >= 0; i--)
            {
                var timing = _timings[i];
                if (timing.frameStartTimestamp <= _lastTiming) continue;
                _lastTiming = timing.frameStartTimestamp;
                double timestamp = timing.frameStartTimestamp * ((double)Stopwatch.Frequency / _timingFrequency);
                int index = FindFrame(frames, timestamp);
                if (index < 0) continue;
                var frame = frames[index];
                frame.HasTiming = true;
                if (timing.cpuMainThreadFrameTime > 0) frame.Main = timing.cpuMainThreadFrameTime;
                if (timing.cpuRenderThreadFrameTime > 0) frame.Render = timing.cpuRenderThreadFrameTime;
                if (timing.gpuFrameTime > 0) frame.Gpu = timing.gpuFrameTime;
                frame.PresentWait = timing.cpuMainThreadPresentWaitTime;
                frames[index] = frame;
            }
        }

        static int FindFrame(List<FrameSample> frames, double stamp)
        {
            int lo = 0, hi = frames.Count;
            while (lo < hi)
            {
                int mid = lo + (hi - lo) / 2;
                if (frames[mid].TimingUpper < stamp) lo = mid + 1;
                else hi = mid;
            }
            return lo < frames.Count && stamp > frames[lo].TimingLower ? lo : -1;
        }

        public string Sources =>
            $"frameTimingEnabled={FrameTimingEnabled} mainRecorder={_main.Valid} renderRecorder={_render.Valid} " +
            $"fixedRecorder={_fixed.Valid} physicsRecorder={_physics.Valid} scriptsRecorder={_scripts.Valid} " +
            $"fixedLoop={_loop.HasFixed} physicsLoop={_loop.HasPhysics} scriptsLoop={_loop.HasScripts} " +
            $"gcRecorder={_allocated.Valid} gcMainThreadAlloc={_loop.HasAllocationCounter} " +
            $"batchesRecorder={_batches.Valid} drawCallsRecorder={_drawCalls.Valid} setPassRecorder={_setPass.Valid} " +
            $"activeDynamicRecorder={_activeDynamic.Valid} contactPairsRecorder={_contactPairs.Valid} syncedBodiesRecorder={_syncedBodies.Valid}";

        static double Prefer(double first, double fallback) => double.IsNaN(first) ? fallback : first;

        static double Read(ProfilerRecorder recorder, double factor = 1d) =>
            recorder.Valid && recorder.Count > 0 ? recorder.LastValue * factor : double.NaN;

        static ProfilerRecorder Find(List<ProfilerRecorderHandle> handles, params string[] names) =>
            FindInCategory(handles, null, ProfilerRecorderOptions.SumAllSamplesInFrame, names);

        static ProfilerRecorder FindPhysics(List<ProfilerRecorderHandle> handles, params string[] names) =>
            FindInCategory(handles, "Physics", 0, names);

        static ProfilerRecorder FindInCategory(List<ProfilerRecorderHandle> handles, string category,
            ProfilerRecorderOptions options, string[] names)
        {
            foreach (var name in names)
                foreach (var handle in handles)
                {
                    var stat = ProfilerRecorderHandle.GetDescription(handle);
                    if (!string.Equals(stat.Name, name, StringComparison.OrdinalIgnoreCase) ||
                        (category != null && stat.Category.Name != category)) continue;
                    return ProfilerRecorder.StartNew(stat.Category, stat.Name, 1, ProfilerRecorderOptions.StartImmediately |
                        ProfilerRecorderOptions.WrapAroundWhenCapacityReached | options);
                }
            return default;
        }

        public void Dispose()
        {
            _main.Dispose();
            _render.Dispose();
            _fixed.Dispose();
            _physics.Dispose();
            _scripts.Dispose();
            _allocated.Dispose();
            _batches.Dispose();
            _drawCalls.Dispose();
            _setPass.Dispose();
            _activeDynamic.Dispose();
            _contactPairs.Dispose();
            _syncedBodies.Dispose();
            _loop.Dispose();
        }

        internal struct FrameSample
        {
            public long TimingLower, TimingUpper;
            public int Number;
            public bool HasTiming;
            public double Wall, Main, Render, Gpu, PresentWait, FixedSteps, FixedScripts, Physics, Scripts;
            public double Allocated, MainThreadAllocated, Collections, Batches, DrawCalls, SetPass;
            public double ActiveDynamic, ContactPairs, SyncedBodies, Early, PreLate, PostLate, PresentLoop, FramePacing;
            public ScenarioSample Scenario;
        }

        internal struct ScenarioSample
        {
            public double AwakePlayingPrizes, AwakeIdlePrizes, AwakeUnreservedPrizes, AwakeMechanisms;
            public int Width, Height, People, Rounds;
            public InvalidScenario Invalid;
            public bool Focus, Phone, Paused;
            public float TimeScale;
            public DayPhase Phase;
        }

        [Flags]
        internal enum InvalidScenario
        {
            None = 0, Resolution = 1, Phone = 2, VSync = 4, Phase = 8, People = 16, Rounds = 32, Paused = 64
        }

        // Unity can strip the built-in timing markers from Release Players. Time the same
        // PlayerLoop phases in place so these metrics still exist in the measurement build.
        sealed class MeasuredPlayerLoop : IDisposable
        {
            readonly PlayerLoopSystem _original = PlayerLoop.GetCurrentPlayerLoop();
            long _precedingStart, _start, _fixedStart, _physicsStart, _scriptsStart;
            long _fixedTicks, _physicsTicks, _scriptTicks, _lastAllocated;
            long _earlyStart, _earlyTicks, _preLateStart, _preLateTicks, _postLateStart, _postLateTicks;
            long _presentStart, _presentTicks, _pacingStart, _pacingTicks;
            readonly bool _hasPresent, _hasPacing;
            int _fixedCount, _lastCollections, _number;
            public FrameSample Completed { get; private set; }
            public bool HasFixed { get; }
            public bool HasPhysics { get; }
            public bool HasScripts { get; }
            public bool HasAllocationCounter { get; }

            public MeasuredPlayerLoop()
            {
                // Some Unity Mono players return a constant zero from this API.
                long beforeAllocation = GC.GetAllocatedBytesForCurrentThread();
                GC.KeepAlive(new byte[1024]);
                HasAllocationCounter = GC.GetAllocatedBytesForCurrentThread() > beforeAllocation;
                var loop = _original;
                HasFixed = Surround(ref loop, typeof(FixedUpdate.ScriptRunBehaviourFixedUpdate),
                    () => { _fixedStart = Stopwatch.GetTimestamp(); _fixedCount++; },
                    () => _fixedTicks += Stopwatch.GetTimestamp() - _fixedStart);
                HasPhysics = Surround(ref loop, typeof(FixedUpdate.PhysicsFixedUpdate),
                    () => _physicsStart = Stopwatch.GetTimestamp(),
                    () => _physicsTicks += Stopwatch.GetTimestamp() - _physicsStart);
                HasScripts = Surround(ref loop, typeof(Update.ScriptRunBehaviourUpdate),
                    () => _scriptsStart = Stopwatch.GetTimestamp(),
                    () => _scriptTicks += Stopwatch.GetTimestamp() - _scriptsStart);
                if (!Surround(ref loop, typeof(EarlyUpdate),
                    () => { BeginFrame(); _earlyStart = Stopwatch.GetTimestamp(); },
                    () => _earlyTicks = Stopwatch.GetTimestamp() - _earlyStart))
                    throw new InvalidOperationException("성능 측정용 PlayerLoop 시작 지점을 찾을 수 없어요.");
                Surround(ref loop, typeof(PreLateUpdate),
                    () => _preLateStart = Stopwatch.GetTimestamp(),
                    () => _preLateTicks = Stopwatch.GetTimestamp() - _preLateStart);
                Surround(ref loop, typeof(PostLateUpdate),
                    () => _postLateStart = Stopwatch.GetTimestamp(),
                    () => _postLateTicks = Stopwatch.GetTimestamp() - _postLateStart);
                _hasPresent = Surround(ref loop, typeof(PostLateUpdate.PresentAfterDraw),
                    () => _presentStart = Stopwatch.GetTimestamp(),
                    () => _presentTicks = Stopwatch.GetTimestamp() - _presentStart);
                _hasPacing = Surround(ref loop, typeof(TimeUpdate.WaitForLastPresentationAndUpdateTime),
                    () => _pacingStart = Stopwatch.GetTimestamp(),
                    () => _pacingTicks = Stopwatch.GetTimestamp() - _pacingStart);
                PlayerLoop.SetPlayerLoop(loop);
            }

            void BeginFrame()
            {
                long now = Stopwatch.GetTimestamp();
                const double milliseconds = 1000d;
                double scale = milliseconds / Stopwatch.Frequency;
                long allocated = HasAllocationCounter ? GC.GetAllocatedBytesForCurrentThread() : 0;
                int collections = 0;
                for (int generation = 0; generation <= GC.MaxGeneration; generation++)
                    collections += GC.CollectionCount(generation);
                Completed = new FrameSample
                {
                    Number = _number++,
                    TimingLower = _precedingStart,
                    TimingUpper = _start,
                    Wall = (now - _start) * scale,
                    FixedSteps = HasFixed ? _fixedCount : double.NaN,
                    FixedScripts = HasFixed ? _fixedTicks * scale : double.NaN,
                    Physics = HasPhysics ? _physicsTicks * scale : double.NaN,
                    Scripts = HasScripts ? _scriptTicks * scale : double.NaN,
                    Early = _earlyTicks * scale,
                    PreLate = _preLateTicks * scale,
                    PostLate = _postLateTicks * scale,
                    PresentLoop = _hasPresent ? _presentTicks * scale : double.NaN,
                    FramePacing = _hasPacing ? _pacingTicks * scale : double.NaN,
                    Collections = collections - _lastCollections,
                    MainThreadAllocated = HasAllocationCounter ? allocated - _lastAllocated : double.NaN
                };
                _precedingStart = _start;
                _start = now;
                _lastCollections = collections;
                _lastAllocated = allocated;
                _fixedCount = 0;
                _fixedTicks = _physicsTicks = _scriptTicks = 0;
                _earlyTicks = _preLateTicks = _postLateTicks = 0;
                _presentTicks = _pacingTicks = 0;
            }

            static bool Surround(ref PlayerLoopSystem parent, Type target, PlayerLoopSystem.UpdateFunction before,
                PlayerLoopSystem.UpdateFunction after = null)
            {
                var children = parent.subSystemList;
                if (children == null) return false;
                for (int i = 0; i < children.Length; i++)
                {
                    var child = children[i];
                    if (child.type == target)
                    {
                        var updated = new List<PlayerLoopSystem>(children);
                        updated.Insert(i, new PlayerLoopSystem { type = typeof(MeasuredPlayerLoop), updateDelegate = before });
                        if (after != null)
                            updated.Insert(i + 2, new PlayerLoopSystem { type = typeof(MeasuredPlayerLoop), updateDelegate = after });
                        parent.subSystemList = updated.ToArray();
                        return true;
                    }
                    if (!Surround(ref child, target, before, after)) continue;
                    var copy = (PlayerLoopSystem[])children.Clone();
                    copy[i] = child;
                    parent.subSystemList = copy;
                    return true;
                }
                return false;
            }

            public void Dispose() => PlayerLoop.SetPlayerLoop(_original);
        }
    }
}
#endif
