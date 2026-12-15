using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Claw.Tests
{
    public sealed class CustomerPosePlayTests
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator ArmsStayInFrontOfTheGlassAcrossAllModelsAndCabinets()
        {
            float oldScale = Time.timeScale;
            Time.timeScale = 1f;
            GameObject fixture = null;
            try
            {
                yield return StageTwoPlayTests.LoadMorning();
                var shop = StageTwoPlayTests.Current;
                fixture = new GameObject("유리 앞 손 검사");
                foreach (var cabinet in shop.cabinets)
                foreach (var kind in new[] { CustomerKind.Student, CustomerKind.Worker, CustomerKind.Expert })
                {
                    var machine = cabinet.machine;
                    var glass = machine.transform.Find("Glass/GlassFront");
                    var plane = new Plane(-machine.transform.forward, glass.TransformPoint(Vector3.back * 0.5f));
                    var party = new CustomerPartyView(fixture.transform, shop.CustomerModel(kind), shop.hud.font,
                        machine.standPoint.position, new CustomerPlan { groupSize = 1, kind = kind });
                    party.Face(machine.transform.position);
                    var character = fixture.transform.GetChild(fixture.transform.childCount - 1);
                    var animator = character.GetComponentInChildren<Animator>();
                    var armJoints = animator.GetComponentsInChildren<Transform>()
                        .Where(joint => joint.name is "Hand.L" or "Hand.R" or "ForeArm.L" or "ForeArm.R").ToArray();
                    Assert.That(armJoints.Length, Is.EqualTo(4));
                    party.Play(machine, null);
                    foreach (var (gesture, sampleAt) in new[]
                    {
                        (CustomerGesture.Play, 0.29f), (CustomerGesture.Celebrate, 0.38f),
                        (CustomerGesture.Celebrate, 0.87f), (CustomerGesture.Hit, 0.30f)
                    })
                    {
                        if (gesture != CustomerGesture.Play) party.React("", gesture);
                        yield return new WaitForSeconds(sampleAt);
                        yield return CustomerPoseFrameProbe.AfterSkinning(() =>
                        {
                            foreach (var joint in armJoints)
                                Assert.That(plane.GetDistanceToPoint(joint.position), Is.GreaterThanOrEqualTo(0.02f),
                                    $"{machine.name}/{kind}/{gesture}/{joint.name}");
                        });
                    }
                    party.Remove();
                    yield return null;
                }
            }
            finally
            {
                if (fixture != null) Object.Destroy(fixture);
                Time.timeScale = oldScale;
            }
        }

        [UnityTest]
        public IEnumerator SpectatorsKeepTheirDistanceStandingAndWalking()
        {
            yield return StageTwoPlayTests.LoadMorning();
            var shop = StageTwoPlayTests.Current;
            var fixture = new GameObject("일행 간격 검사");
            var wall = new GameObject("일행 왼쪽 장애물");
            try
            {
                var start = new Vector3(0f, 0f, -2.5f);
                var party = new CustomerPartyView(fixture.transform, shop.CustomerModel(CustomerKind.Student), shop.hud.font,
                    start, new CustomerPlan { kind = CustomerKind.Student, groupSize = 3 });
                var root = fixture.transform.GetChild(0);
                var leader = root.GetChild(0);
                void CheckSpacing()
                {
                    for (int i = 1; i <= 2; i++)
                    {
                        var offset = root.GetChild(i).position - leader.position;
                        Assert.That(offset.magnitude, Is.GreaterThanOrEqualTo(0.5f));
                        Assert.That(offset.y, Is.EqualTo(0f).Within(0.001f));
                    }
                    Assert.That(Vector3.Distance(root.GetChild(1).position, root.GetChild(2).position),
                        Is.GreaterThanOrEqualTo(0.5f));
                }
                party.Face(start + Vector3.forward);
                CheckSpacing();
                Assert.That(root.GetChild(1).localPosition.x * root.GetChild(2).localPosition.x, Is.LessThan(0f));
                wall.transform.position = root.GetChild(1).position + Vector3.up;
                wall.AddComponent<BoxCollider>().size = new Vector3(0.35f, 2f, 0.35f);
                Physics.SyncTransforms();
                float blockedSide = root.GetChild(1).localPosition.x;
                party.Face(start + Vector3.forward);
                Assert.That(root.GetChild(1).localPosition.x * blockedSide, Is.LessThan(0f));
                CheckSpacing();
                for (int step = 0; step < 6; step++)
                {
                    party.WalkTo(start + Vector3.forward * 2f, 0.05f);
                    CheckSpacing();
                }
            }
            finally
            {
                Object.Destroy(fixture);
                Object.Destroy(wall);
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator PosesMoveRealBonesAndBlendBackWithFeetOnTheFloor()
        {
            float previousScale = Time.timeScale;
            Time.timeScale = 1f;
            GameObject parent = null;
            var mesh = new Mesh();
            try
            {
                yield return StageTwoPlayTests.LoadMorning();
                parent = new GameObject("손님 자세 검사");
                var shop = StageTwoPlayTests.Current;
                var machine = shop.cabinets[4].machine;
                var position = machine.standPoint.position;
                position.y = 0f;
                foreach (CustomerKind kind in new[] { CustomerKind.Student, CustomerKind.Worker, CustomerKind.Expert })
                {
                    var party = new CustomerPartyView(parent.transform, shop.CustomerModel(kind), shop.hud.font,
                        position, new CustomerPlan { kind = kind, groupSize = kind == CustomerKind.Student ? 2 : 1, behaviorSeed = 1 });
                    var root = parent.transform.GetChild(parent.transform.childCount - 1);
                    party.Face(machine.transform.position);
                    foreach (var animator in root.GetComponentsInChildren<Animator>()) animator.speed = 0f;
                    yield return null;
                    var rig = root.GetChild(0);
                    var bones = rig.GetComponentInChildren<Animator>().GetComponentsInChildren<Transform>()
                        .Where(t => t.name is "Torso" or "Head" or "Arm.R" or "Hand.R").ToDictionary(t => t.name);
                    var torso = bones["Torso"];
                    var head = bones["Head"];
                    var arm = bones["Arm.R"];
                    var idleTorso = torso.localRotation;
                    var idleHead = head.localRotation;
                    var idleArm = arm.localRotation;
                    var hand = bones["Hand.R"];
                    float idleReach = rig.InverseTransformPoint(hand.position).z;
                    var spectatorArm = kind == CustomerKind.Student ? root.GetChild(1).GetComponentInChildren<Animator>()
                        .GetComponentsInChildren<Transform>().Single(t => t.name == "Arm.R") : null;
                    var idleSpectator = spectatorArm != null ? spectatorArm.localRotation : Quaternion.identity;
                    AssertFeet(rig, mesh);

                    foreach (var (gesture, motion, seconds) in new[]
                    {
                        (CustomerGesture.Play, arm, 0.31f),
                        (CustomerGesture.Clap, arm, 0.55f),
                        (CustomerGesture.Celebrate, arm, 0.33f),
                        (CustomerGesture.Sigh, head, 0.34f),
                        (CustomerGesture.Hit, arm, 0.30f),
                        (CustomerGesture.Angry, torso, 0.35f),
                        (CustomerGesture.Exchange, arm, 0.32f)
                    })
                    {
                        var idle = motion.localRotation;
                        if (gesture == CustomerGesture.Play) party.Play(machine, null);
                        else if (gesture == CustomerGesture.Exchange) party.BeginExchange();
                        else party.React("", gesture);
                        yield return new WaitForSeconds(seconds);
                        yield return CustomerPoseFrameProbe.AfterSkinning(() =>
                        {
                            Assert.That(Quaternion.Angle(idle, motion.localRotation), Is.GreaterThan(8f), $"{kind}/{gesture}");
                            AssertFeet(rig, mesh);
                            if (gesture is CustomerGesture.Play or CustomerGesture.Hit)
                                Assert.That(rig.InverseTransformPoint(hand.position).z - idleReach, Is.GreaterThan(0.15f), $"{kind}/{gesture}");
                            if (gesture == CustomerGesture.Clap && spectatorArm != null)
                                Assert.That(Quaternion.Angle(idleSpectator, spectatorArm.localRotation), Is.GreaterThan(8f));
                        });
                        if (float.IsPositiveInfinity(CustomerPose.Duration(gesture))) party.Stand();
                        else yield return new WaitForSeconds(CustomerPose.Duration(gesture));
                        yield return new WaitForSeconds(0.29f);
                        yield return CustomerPoseFrameProbe.AfterSkinning(() =>
                        {
                            Assert.That(Quaternion.Angle(idleTorso, torso.localRotation), Is.LessThan(1f), gesture.ToString());
                            Assert.That(Quaternion.Angle(idleHead, head.localRotation), Is.LessThan(1f), gesture.ToString());
                            Assert.That(Quaternion.Angle(idleArm, arm.localRotation), Is.LessThan(1f), gesture.ToString());
                        });
                    }
                    party.Remove();
                    yield return null;
                }
            }
            finally
            {
                if (parent != null) Object.Destroy(parent);
                Object.Destroy(mesh);
                Time.timeScale = previousScale;
            }
        }

        static void AssertFeet(Transform character, Mesh baked)
        {
            float lowest = float.PositiveInfinity;
            foreach (var skin in character.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.BakeMesh(baked, useScale: true);
                foreach (var vertex in baked.vertices)
                    lowest = Mathf.Min(lowest, skin.transform.TransformPoint(vertex).y);
            }
            Assert.That(lowest, Is.EqualTo(0f).Within(0.02f), character.name);
        }
    }

    // WaitForEndOfFrame is unavailable in Editor batch mode.
    internal static class CustomerPoseFrameProbe
    {
        public static IEnumerator AfterSkinning(Action sample)
        {
            var original = PlayerLoop.GetCurrentPlayerLoop();
            var loop = original;
            loop.subSystemList = (PlayerLoopSystem[])original.subSystemList.Clone();
            int postLate = Array.FindIndex(loop.subSystemList, phase => phase.type == typeof(PostLateUpdate));
            Assert.That(postLate, Is.GreaterThanOrEqualTo(0), "PostLateUpdate");
            var phases = new System.Collections.Generic.List<PlayerLoopSystem>(loop.subSystemList[postLate].subSystemList);
            int skinning = phases.FindIndex(phase => phase.type == typeof(PostLateUpdate.UpdateAllSkinnedMeshes));
            Assert.That(skinning, Is.GreaterThanOrEqualTo(0), "UpdateAllSkinnedMeshes");

            bool captured = false;
            Exception failure = null;
            phases.Insert(skinning + 1, new PlayerLoopSystem
            {
                type = typeof(CustomerPoseFrameProbe),
                updateDelegate = () =>
                {
                    if (captured) return;
                    try { sample(); }
                    catch (Exception error) { failure = error; }
                    finally { captured = true; }
                }
            });
            loop.subSystemList[postLate].subSystemList = phases.ToArray();
            PlayerLoop.SetPlayerLoop(loop);
            try
            {
                while (!captured) yield return null;
                if (failure != null) throw failure;
            }
            finally { PlayerLoop.SetPlayerLoop(original); }
        }
    }
}
