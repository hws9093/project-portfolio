#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Claw.Tests
{
    public sealed class StageTwoScreenshotTests
    {
        [UnityTest, Explicit("그래픽을 켠 배치 모드에서 매장·장부·은행 PNG 저장"),
         Category("Screenshots"), Timeout(180000)]
        public IEnumerator CaptureCustomersLedgerAndBank()
        {
            Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null),
                "스크린샷 테스트는 그래픽을 켠 상태로 실행하세요.");
            float previousScale = Time.timeScale;
            Time.timeScale = 8f;
            try
            {
                yield return StageTwoPlayTests.LoadMorning();
                var shop = StageTwoPlayTests.Current;
                var state = shop.Cycle.State;
                const int fixtureMachine = 2;
                foreach (var machine in state.machines) machine.broken = machine.id != fixtureMachine;
                state.today.schedule = new[]
                {
                    Visit(0, BalanceConfig.OpenHour, CustomerKind.Worker, 1),
                    Visit(1, BalanceConfig.OpenHour + 1d, CustomerKind.Student, 2),
                    Visit(2, BalanceConfig.OpenHour + 1d, CustomerKind.Worker, 1),
                    Visit(3, BalanceConfig.OpenHour + 1d, CustomerKind.Student, 2)
                };
                Assert.That(shop.Cycle.Open(), Is.True);

                var ledger = shop.Cycle.Ledger;
                int patience = BalanceConfig.Customer(CustomerKind.Worker).Patience;
                var claw = shop.cabinets[fixtureMachine].machine;
                // Use real paid rounds and the game's failure reaction. End these fixture rounds
                // while they are still aiming so the single angry departure is repeatable.
                for (int round = 1; round <= patience; round++)
                {
                    int expected = round;
                    yield return StageTwoPlayTests.WaitFor(() => ledger.customerPlays == expected &&
                        claw.State == ClawState.Moving, "불만을 남길 손님의 유료 판");
                    claw.ReturnHomeImmediately();
                    yield return null;
                }
                yield return StageTwoPlayTests.WaitFor(() => ledger.ForMachine(fixtureMachine).angry > 0,
                    "장부에 불만이 기록될 때까지 대기");

                foreach (var machine in state.machines) machine.broken = false;
                yield return StageTwoPlayTests.WaitFor(() => shop.Customers.Visits.Any(visit => visit.RoundActive &&
                    visit.Plan.arrivalOrder > 0) && shop.Customers.PeopleInside >= 2, "손님이 기계 앞에서 뽑기 시작");
                Assert.That(ledger.customerPlays, Is.GreaterThan(patience));
                Assert.That(ledger.Revenue, Is.GreaterThan(0));

                // Both entry points must use the same camera poses and overlay capture.
                // PlayMode tests also target players, so they cannot reference the Editor assembly.
                var editorCapture = Type.GetType("Claw.EditorTools.ClawScreenshots, Claw.Editor", throwOnError: true);
                editorCapture.GetMethod("CaptureStageTwo").Invoke(null, null);
                foreach (string name in new[] { "stage2_customers.png", "stage2_ledger.png", "stage2_bank.png" })
                    VerifyPng(Path.Combine("Screenshots", name));
            }
            finally
            {
                Time.timeScale = previousScale;
            }
        }

        [UnityTest, Explicit("그래픽을 켠 배치 모드에서 손님 자세 PNG 저장"),
         Category("Screenshots"), Timeout(180000)]
        public IEnumerator CaptureCustomerPoses()
        {
            Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null));
            float previousScale = Time.timeScale;
            Time.timeScale = 1f;
            CustomerPartyView party = null;
            GameObject fixture = null;
            CameraRig rig = null;
            try
            {
                yield return StageTwoPlayTests.LoadMorning();
                var shop = StageTwoPlayTests.Current;
                var cabinet = shop.cabinets[4].machine;
                var position = cabinet.standPoint.position;
                position.y = 0f;
                var forward = Vector3.ProjectOnPlane(cabinet.transform.position - position, Vector3.up).normalized;
                var side = Vector3.Cross(Vector3.up, forward);
                var focus = position - forward * 0.19f + Vector3.up * 1.08f;
                var camera = shop.cameraRig.eye;
                rig = shop.cameraRig;
                rig.enabled = false;
                fixture = new GameObject("손님 자세 캡처");
                party = new CustomerPartyView(fixture.transform, shop.CustomerModel(CustomerKind.Student), shop.hud.font,
                    position, Visit(0, 10, CustomerKind.Student, 2), camera.transform);
                party.Face(cabinet.transform.position);
                float spectatorSide = Mathf.Sign(fixture.transform.GetChild(0).GetChild(1).localPosition.x);
                var eye = position + forward * 1.05f + side * (2.34f * spectatorSide) + Vector3.up * 1.47f;
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye));

                var capture = Type.GetType("Claw.EditorTools.ClawScreenshots, Claw.Editor", throwOnError: true)
                    .GetMethod("CaptureCustomerPose");
                foreach (var (gesture, message, name, delay) in new[]
                {
                    (CustomerGesture.Play, "", "play", 0.15f),
                    (CustomerGesture.Celebrate, "뽑았다!", "cheer", 0.43f),
                    (CustomerGesture.Sigh, "아깝다…", "sigh", 0.43f),
                    (CustomerGesture.Hit, "툭!", "hit", 0.31f),
                    (CustomerGesture.Angry, "그만할래요", "angry", 0.41f)
                })
                {
                    if (gesture == CustomerGesture.Play)
                    {
                        Assert.That(cabinet.StartRound(), Is.True);
                        var pilot = new CustomerClawPilot(shop.cabinets[4], Visit(0, 10, CustomerKind.Student, 2),
                            new System.Random(19));
                        party.Play(cabinet, pilot);
                        yield return StageTwoPlayTests.WaitFor(() =>
                        {
                            pilot.Tick(Time.deltaTime);
                            return pilot.DropPressed;
                        }, "손님 하강 버튼");
                    }
                    else party.React(message, gesture);
                    var shotEye = eye;
                    var shotFocus = focus;
                    if (gesture == CustomerGesture.Angry)
                    {
                        float until = Time.time + delay;
                        while (Time.time < until)
                        {
                            party.WalkTo(position - forward * 2f, Time.deltaTime);
                            yield return null;
                        }
                        shotEye = party.Position - forward * 1.12f + side * 2.42f + Vector3.up * 1.47f;
                        shotFocus = party.Position + Vector3.up * 1.08f;
                    }
                    else yield return new WaitForSeconds(delay);
                    string path = Path.Combine("Screenshots", $"stage2_pose_{name}.png");
                    yield return CustomerPoseFrameProbe.AfterSkinning(() =>
                        capture.Invoke(null, new object[] { camera, party, fixture.transform, shotEye, shotFocus, path }));
                    VerifyPng(path);
                }
            }
            finally
            {
                party?.Remove();
                if (fixture != null) Object.Destroy(fixture);
                if (rig != null) rig.enabled = true;
                Time.timeScale = previousScale;
            }
        }

        [UnityTest, Explicit("기계 옆 대기와 외벽 입장 줄 PNG 저장"),
         Category("Screenshots"), Timeout(180000)]
        public IEnumerator CaptureCustomerQueues()
        {
            Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null));
            float oldScale = Time.timeScale;
            Time.timeScale = 8f;
            try
            {
                var capture = Type.GetType("Claw.EditorTools.ClawScreenshots, Claw.Editor", throwOnError: true)
                    .GetMethod("CaptureCustomerQueue");
                yield return StageTwoPlayTests.LoadMorning();
                var shop = StageTwoPlayTests.Current;
                const int index = 4;
                foreach (var machine in shop.Cycle.State.machines) machine.broken = machine.id != index;
                shop.Cycle.State.today.schedule = new[] { CustomerFlowPlayTests.Guest(0, 0.2f), CustomerFlowPlayTests.Guest(1, 1.1f) };
                Assert.That(shop.Cycle.Open(), Is.True);
                var machineView = shop.cabinets[index].machine;
                var stand = machineView.standPoint.position;
                var forward = machineView.transform.forward;
                var side = machineView.transform.right;
                CustomerAgent waiting = null;
                yield return StageTwoPlayTests.WaitFor(() =>
                {
                    waiting = shop.Customers.Visits.FirstOrDefault(visit => visit.WaitingForMachine == index);
                    if (waiting == null || !shop.Customers.HasRounds) return false;
                    var offset = waiting.Position - stand;
                    float lateral = Mathf.Abs(Vector3.Dot(offset, side));
                    float behind = -Vector3.Dot(offset, forward);
                    return lateral >= 0.80f && lateral <= 1f && behind >= 0.16f && behind <= 1.0f;
                }, "기계 옆에서 실제 판 구경");
                string path = Path.Combine("Screenshots", "stage2_waiting.png");
                var focus = Vector3.Lerp(stand, waiting.Position, 0.4f) + Vector3.up * 1.10f;
                var eye = focus - forward * 2.95f + Vector3.up * 0.65f;
                yield return CustomerPoseFrameProbe.AfterSkinning(() =>
                    capture.Invoke(null, new object[] { shop.cameraRig.eye, eye, focus, path }));
                VerifyPng(path);

                yield return StageTwoPlayTests.LoadMorning();
                shop = StageTwoPlayTests.Current;
                shop.Cycle.State.today.schedule = Enumerable.Range(0, BalanceConfig.ShopCapacity + 5)
                    .Select(i =>
                    {
                        var visitor = CustomerFlowPlayTests.Guest(i, i < BalanceConfig.ShopCapacity ? 0.2f : 120f);
                        visitor.budget = 100000;
                        visitor.aimX = visitor.aimZ = 5f;
                        // Fill the shop before the second group joins the exterior line.
                        visitor.arrivalHour += i < BalanceConfig.ShopCapacity ? i * 0.044d : 0.64d;
                        return visitor;
                    }).ToArray();
                Assert.That(shop.Cycle.Open(), Is.True);
                var line = (shop.Customers.DoorSpot(1) - shop.Customers.DoorSpot(0)).normalized;
                yield return StageTwoPlayTests.WaitFor(() =>
                {
                    var queue = shop.Customers.OutsideQueue;
                    if (queue.Count != 5 || shop.Customers.OccupancyCount != BalanceConfig.ShopCapacity) return false;
                    for (int i = 0; i < queue.Count; i++)
                        if (Vector3.Distance(queue[i].Position, shop.Customers.DoorSpot(i)) > 0.005f ||
                            Vector3.Dot(queue[i].Facing, -line) < 0.995f) return false;
                    return true;
                }, "외벽 줄 정렬");
                focus = shop.Customers.DoorSpot(1) + Vector3.up * 1.07f;
                eye = focus - line * 1.8f + Vector3.back * 3.65f + Vector3.up * 0.52f;
                path = Path.Combine("Screenshots", "stage2_outside_queue.png");
                yield return CustomerPoseFrameProbe.AfterSkinning(() =>
                    capture.Invoke(null, new object[] { shop.cameraRig.eye, eye, focus, path }));
                VerifyPng(path);
            }
            finally { Time.timeScale = oldScale; }
        }

        static CustomerPlan Visit(int order, double hour, CustomerKind kind, int group) => new()
        {
            arrivalOrder = order, arrivalHour = hour, kind = kind, groupSize = group,
            budget = 6000, lookSeconds = 2f, waitSeconds = BalanceConfig.CustomerWaitSeconds, behaviorSeed = order
        };

        static void VerifyPng(string path)
        {
            var image = new Texture2D(2, 2);
            try
            {
                Assert.That(image.LoadImage(File.ReadAllBytes(path)), Is.True, path);
                Assert.That((image.width, image.height), Is.EqualTo((1280, 720)), path);
            }
            finally { Object.Destroy(image); }
        }
    }
}
#endif
