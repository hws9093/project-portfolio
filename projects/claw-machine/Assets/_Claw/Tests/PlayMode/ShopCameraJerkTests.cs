using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Claw.Tests
{
    public sealed class ShopCameraJerkTests
    {
        const float FrameStep = 1f / 60f;
        readonly struct Frame
        {
            public readonly Vector3 Eye, Body, Hand;
            public readonly Quaternion Rotation;
            public readonly bool HandVisible, InStance;
            public readonly double FrameMs, SimulateMs;
            public readonly int FixedSteps;
            public readonly int CameraFrame;
            public readonly Vector3 Anchor, PlacedEye, Bob, Stance, Close, Lean, Clear;
            public readonly Collider Blocker;

            public Frame(CameraRig rig, Vector3 body, Vector3 hand, bool handVisible,
                bool inStance, double frameMs, double simulateMs, int fixedSteps)
            {
                Eye = rig.eye.transform.position; Rotation = rig.eye.transform.rotation;
                Body = body; Hand = hand; HandVisible = handVisible;
                InStance = inStance; FrameMs = frameMs; SimulateMs = simulateMs; FixedSteps = fixedSteps;
                (CameraFrame, Anchor, PlacedEye, Bob, Stance, Close, Lean, Clear, Blocker) = rig.LastPlacement;
            }
        }

        [UnityTest]
        public IEnumerator ShopCamera_ReportsLegacyAndSmoothedFrameChanges()
        {
            float oldCapture = Time.captureDeltaTime, oldScale = Time.timeScale;
            bool oldBackground = Application.runInBackground;
            Time.captureDeltaTime = FrameStep;
            Time.timeScale = 1f;
            Application.runInBackground = true;
            var beforeAngles = new Dictionary<string, float>();
            var failures = new List<string>();
            try
            {
                foreach (bool smooth in new[] { false, true })
                {
                    yield return SceneManager.LoadSceneAsync(ShopLaunch.ShopScene);
                    var shop = Object.FindAnyObjectByType<ShopRun>();
                    float until = Time.realtimeSinceStartup + 30f;
                    while (shop.Cycle?.Phase != DayPhase.Morning)
                    {
                        Assert.That(Time.realtimeSinceStartup, Is.LessThan(until));
                        yield return null;
                    }
                    Assert.That(shop.ConfirmMorningReport(), Is.True);
                    var rig = shop.cameraRig;
                    var machine = shop.cabinets[2].machine;
                    rig.smoothShopMotion = smooth;
                    shop.playHands.smoothTransitions = smooth;
                    var door = shop.doorSwitch.position;
                    shop.player.Teleport(new Vector3(door.x, 0f, door.z + 0.86f), Quaternion.identity);
                    rig.AimAt(door);
                    Assert.That(shop.Interact(), Is.True);
                    var fixedProbe = rig.gameObject.AddComponent<ShopFixedTickProbe>();
                    using var physics = ShopFrameProbeTests.FindRecorder("Physics.Simulate");
                    var aisle = new Vector3(0f, 0f, -4.3f);
                    shop.player.Teleport(aisle, Quaternion.identity);
                    rig.AimAt(aisle + Vector3.forward + Vector3.up * CameraRig.EyeHeight);
                    yield return new WaitForSeconds(0.25f);
                    yield return Capture("walk", 156, i => shop.input.SimulatedMove = i < 44 ? Vector2.up * 0.65f :
                        i >= 66 && i < 110 ? new Vector2(0.45f, 0.45f) : Vector2.zero);
                    yield return Capture("pitch", 110, i => shop.input.SimulatedLook = Vector2.up * (i < 55 ? 5f : -5f));
                    yield return Capture("yaw", 110, i => shop.input.SimulatedLook = Vector2.right * (i < 55 ? 5f : -5f));
                    shop.input.SimulatedLook = Vector2.zero;

                    shop.player.Teleport(machine.standPoint.position, machine.standPoint.rotation);
                    rig.AimAt(machine.transform.TransformPoint(new Vector3(0f, 1.18f, 0f)));
                    Assert.That(shop.Interact(), Is.True);
                    Assert.That(shop.PressDrop(), Is.True);
                    yield return new WaitForSeconds(0.65f);

                    yield return Capture("stance-edge", 294, i =>
                    {
                        int phase = i % 98;
                        shop.input.SimulatedMove = phase < 25 ? Vector2.right : phase >= 48 && phase < 73 ? Vector2.left : Vector2.zero;
                        shop.input.SimulatedClose = phase is >= 14 and < 39;
                        shop.input.SimulatedStrafe = phase is >= 10 and < 28 ? -1f : 0f;
                    }, requireTransitions: true);

                    shop.input.SimulatedMove = Vector2.zero;
                    shop.input.SimulatedStrafe = 0f;
                    shop.input.SimulatedClose = false;
                    shop.player.Teleport(machine.standPoint.position, machine.standPoint.rotation);
                    rig.playLookAssist = true;
                    rig.AimAt(machine.transform.TransformPoint(new Vector3(0f, 0.84f, 0f)));
                    yield return Capture("assist-handoff", 220, i => shop.input.SimulatedLook =
                        i is >= 75 and < 92 || i is >= 168 and < 185 ? Vector2.up * 3f : Vector2.zero);

                    IEnumerator Capture(string label, int frames, Action<int> input, bool requireTransitions = false)
                    {
                        // The first movement can ground a teleported controller before LateUpdate places the eye.
                        const int warmupFrames = 2;
                        var samples = new List<Frame>(frames);
                        int lastTicks = fixedProbe.Count;
                        double lastTime = Time.realtimeSinceStartupAsDouble;
                        for (int i = 0; i < frames; i++)
                        {
                            input(i);
                            yield return null;
                            double now = Time.realtimeSinceStartupAsDouble;
                            bool visible = shop.playHands.Visible;
                            var hand = shop.playHands.RightHand;
                            int steps = fixedProbe.Count - lastTicks;
                            double physicsMs = physics.Valid && physics.Count > 0
                                ? (steps > 0 ? physics.LastValue * 1e-6 : 0) : -1;
                            if (i >= warmupFrames)
                                samples.Add(new Frame(rig, rig.LastPlacement.Anchor - Vector3.up * CameraRig.EyeHeight,
                                    hand != null ? hand.position : Vector3.zero, visible, rig.PlayMachine != null,
                                    (now - lastTime) * 1000d, physicsMs, steps));
                            lastTime = now;
                            lastTicks = fixedProbe.Count;
                        }

                        var peak = FindJump(samples);
                        var ordered = samples.OrderBy(sample => sample.FrameMs).ToArray();
                        var slowest = ordered.Skip((int)(ordered.Length * 0.99)).ToArray();
                        float firstVisibleBelowLever = 0f;
                        int handStarts = 0;
                        if (label == "stance-edge")
                        {
                            for (int i = 1; i < samples.Count; i++)
                                if (!samples[i - 1].HandVisible && samples[i].HandVisible)
                                {
                                    float below = machine.joystickBall.position.y - samples[i].Hand.y;
                                    firstVisibleBelowLever = handStarts++ == 0 ? below : Mathf.Min(firstVisibleBelowLever, below);
                                }
                        }
                        Debug.Log($"[CameraJerk] {(smooth ? "after" : "before")} {label}; " +
                            $"max second difference eye={peak.Eye:F4}m angle={peak.Angle:F3}deg hand={peak.Hand:F4}m body={peak.Body:F4}m; " +
                            $"frame p99={ordered[(int)Math.Ceiling(ordered.Length * 0.99) - 1].FrameMs:F3}ms max={ordered[^1].FrameMs:F3}ms; " +
                            $"slowest 1% Physics.Simulate max={slowest.Max(f => f.SimulateMs):F3}ms fixedSteps max={slowest.Max(f => f.FixedSteps)}; " +
                            $"hand starts={handStarts} minimum initial drop={firstVisibleBelowLever:F3}m");
                        for (int i = peak.EyeFrame - 2; i <= peak.EyeFrame; i++)
                        {
                            var frame = samples[i];
                            Debug.Log($"[CameraJerk] {(smooth ? "after" : "before")} {label} sample={i} cameraFrame={frame.CameraFrame}; " +
                                $"eye={frame.Eye:F4} body={frame.Body:F4} anchor={frame.Anchor:F4} bob={frame.Bob:F4} " +
                                $"stance={frame.Stance:F4} close={frame.Close:F4} lean={frame.Lean:F4} clear={frame.Clear:F4} " +
                                $"blocker={(frame.Blocker != null ? frame.Blocker.name : "-")} externalEyeDelta={(frame.Eye - frame.PlacedEye):F4}");
                        }
                        if (requireTransitions)
                        {
                            Check(samples.Any(frame => frame.InStance) && samples.Any(frame => !frame.InStance), "자세 진입과 이탈 표본");
                            Check(samples.Any(frame => frame.HandVisible) && samples.Any(frame => !frame.HandVisible), "손 표시와 숨김 표본");
                        }
                        if (!smooth) beforeAngles[label] = peak.Angle;
                        else
                        {
                            Check(peak.Eye <= 0.065f, $"눈 위치 2차 차분 {peak.Eye:F4}m > 0.065m");
                            Check(peak.Angle <= 3f, $"눈 각도 2차 차분 {peak.Angle:F3}° > 3°");
                            if (requireTransitions)
                            {
                                Check(peak.Hand <= 0.065f, $"손 위치 2차 차분 {peak.Hand:F4}m > 0.065m");
                                Check(handStarts > 0 && firstVisibleBelowLever > 0.10f, "손이 화면 아래에서 올라오기 시작해야 함");
                            }
                            if (label == "assist-handoff")
                                Check(peak.Angle < beforeAngles[label], "마우스 시작 시 각도 변화 감소");
                        }

                        void Check(bool condition, string message)
                        {
                            if (!condition) failures.Add($"{(smooth ? "after" : "before")} {label} - {message}");
                        }
                    }
                }
                Assert.That(failures, Is.Empty, string.Join("\n", failures));
            }
            finally
            {
                Time.captureDeltaTime = oldCapture;
                Time.timeScale = oldScale;
                Application.runInBackground = oldBackground;
            }
        }

        static (float Eye, float Angle, float Hand, float Body, int EyeFrame) FindJump(List<Frame> samples)
        {
            float eye = 0, angle = 0, hand = 0, body = 0;
            int eyeFrame = 2;
            for (int i = 2; i < samples.Count; i++)
            {
                var a = samples[i - 2]; var b = samples[i - 1]; var c = samples[i];
                float eyeJump = (c.Eye - 2f * b.Eye + a.Eye).magnitude;
                if (eyeJump > eye) (eye, eyeFrame) = (eyeJump, i);
                body = Mathf.Max(body, (c.Body - 2f * b.Body + a.Body).magnitude);
                angle = Mathf.Max(angle, Quaternion.Angle(b.Rotation * Quaternion.Inverse(a.Rotation), c.Rotation * Quaternion.Inverse(b.Rotation)));
                if (a.HandVisible && b.HandVisible && c.HandVisible)
                    hand = Mathf.Max(hand, (c.Hand - 2f * b.Hand + a.Hand).magnitude);
            }
            return (eye, angle, hand, body, eyeFrame);
        }
    }
}
