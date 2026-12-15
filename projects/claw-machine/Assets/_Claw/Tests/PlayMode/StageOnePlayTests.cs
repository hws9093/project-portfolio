using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Claw.Tests
{
    public sealed class StageOnePlayTests
    {
        string _root;
        float _previousScale;
        bool _previousCollection;
        static ShopRun Run => Object.FindAnyObjectByType<ShopRun>();
        static ShopMenu Menu => Object.FindAnyObjectByType<ShopMenu>();

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine("Logs", "stage1-play-fixtures", Guid.NewGuid().ToString("N"));
            ShopLaunch.SaveRoot = _root;
            _previousScale = Time.timeScale;
            _previousCollection = ShopLaunch.CollectCashAutomatically;
            ShopLaunch.CollectCashAutomatically = true;
            PrologueDirector.ResetProgress();
            Time.timeScale = 12f;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _previousScale;
            ShopLaunch.CollectCashAutomatically = _previousCollection;
            ShopLaunch.SaveRoot = null;
            PrologueDirector.ResetProgress();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        [UnityTest]
        public IEnumerator Boot_NewGame_Prologue_FirstMorning_QuietNight_SecondMorning_ContinueAndFork()
        {
            yield return SceneManager.LoadSceneAsync(ShopLaunch.BootScene);
            yield return WaitFor(() => Menu != null && Menu.Selected != null, "Boot 메뉴");
            Menu.SelectSlot(1);
            Menu.NewGame();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == ShopLaunch.PrologueScene, "프롤로그 진입");
            Assert.That(new SaveTree(_root, 1).Nodes, Is.Empty);

            // Existing prologue tests cover the approach, awareness and controls. Complete its real exit sequence here.
            var director = Object.FindAnyObjectByType<PrologueDirector>();
            director.cinematicSpeed = 20f;
            director.SkipToExorcism();
            var doll = director.possessed;
            doll.canDodge = doll.canPull = false;
            var hole = director.haunted.transform.TransformPoint(new Vector3(ClawMachineBuilder.ExitCenter.x,
                ClawMachineBuilder.FloorY + 0.12f, ClawMachineBuilder.ExitCenter.y));
            doll.Prize.Body.linearVelocity = Vector3.zero;
            doll.Prize.Body.angularVelocity = Vector3.zero;
            doll.Prize.Body.position = hole;
            doll.transform.position = hole;
            yield return WaitFor(() => director != null && director.Phase == ProloguePhase.Leaving, "봉인 후 퇴장");
            director.player.Teleport(new Vector3(0, 0, director.exitZ - 0.1f), Quaternion.Euler(0, 180, 0));
            yield return WaitForMorning(1);
            var firstRun = Run;
            string first = firstRun.NodeId;
            var firstTree = new SaveTree(_root, 1);
            Assert.That(firstTree.Nodes.Count, Is.EqualTo(1));
            Assert.That(firstTree.TryRead(first, out var saved, out _), Is.True);
            Assert.That(saved.machines.Select(cabinet => cabinet.prizes.Count), Is.EqualTo(saved.machines.Select(cabinet =>
                cabinet.IsMini ? BalanceConfig.MiniPrizes : BalanceConfig.CranePrizes)));
            Assert.That(saved.slots.Length, Is.EqualTo(8));
            Assert.That(firstRun.ConfirmMorningReport(), Is.True);
            yield return new WaitForSeconds(1f);
            Assert.That(firstRun.Cycle.ClockMinutes, Is.EqualTo(540));

            yield return CompleteDay(firstRun);
            yield return WaitForMorning(2);
            string originalSecond = Run.NodeId;
            Assert.That(new SaveTree(_root, 1).Nodes.Count, Is.EqualTo(2));
            Run.ReturnToMenu();
            yield return WaitFor(() => Menu != null && SceneManager.GetActiveScene().name == ShopLaunch.BootScene, "메인 메뉴");
            yield return null;
            Assert.That(Menu.ContinueGame(), Is.True);
            yield return WaitForMorning(2);
            Assert.That(Run.NodeId, Is.EqualTo(originalSecond));
            Assert.That(Run.MaxPrizeDrift, Is.LessThanOrEqualTo(0.01f));
            Assert.That(Run.RecoveredPrizes, Is.Zero);
            Assert.That(new SaveTree(_root, 1).Nodes.Count, Is.EqualTo(2));

            Run.ReturnToMenu();
            yield return WaitFor(() => Menu != null, "지난 날 고르기");
            yield return null;
            Assert.That(Menu.OpenNode(first), Is.True);
            yield return WaitForMorning(1);
            Assert.That(Run.RecoveredPrizes, Is.Zero);
            Assert.That(Run.MaxPrizeDrift, Is.LessThanOrEqualTo(0.01f));
            Assert.That(new SaveTree(_root, 1).Nodes.Count, Is.EqualTo(2));
            Assert.That(Run.ConfirmMorningReport(), Is.True);
            yield return CompleteDay(Run);
            yield return WaitForMorning(2);
            var fork = new SaveTree(_root, 1);
            Assert.That(fork.Nodes.Count, Is.EqualTo(3));
            Assert.That(fork.Find(originalSecond), Is.Not.Null);
            Assert.That(fork.LastPlayed.parentId, Is.EqualTo(first));
            Assert.That(fork.LastPlayed.branchId, Is.Not.EqualTo(fork.Find(originalSecond).branchId));
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        [UnityTest]
        public IEnumerator PaymentHands_HandoffWithoutExtraArm_AndKeepCameraAimThroughoutInsertion()
        {
            yield return SceneManager.LoadSceneAsync(ShopLaunch.ShopScene);
            yield return WaitForMorning(1);
            var run = Run;
            float previousCapture = Time.captureDeltaTime, previousScale = Time.timeScale;
            Time.captureDeltaTime = 1f / 60f;
            Time.timeScale = 1f;
            try
            {
                Assert.That(run.ConfirmMorningReport(), Is.True);
                Assert.That(run.ToggleStandInCustomer(), Is.True);
                AimAt(run, run.changer.transform.position, -run.changer.transform.forward);
                var billAim = CameraAim(run);
                Assert.That(run.Interact(), Is.True, "지폐 투입");
                Assert.That(run.hand.Busy, Is.True);
                yield return ObserveInsertion("지폐", billAim, keepLeftHand: false);
                yield return WaitFor(() => !run.IsExchanging, "동전 배출");

                EnterCabinet(run, 0);
                yield return WaitFor(() => run.playHands.RightArmVisible && run.playHands.LeftArmVisible, "조종 손");
                yield return new WaitForSeconds(0.50f);
                var wristBefore = run.playHands.RightWristPose.position;
                var coinAim = CameraAim(run);
                Assert.That(run.InsertCoin(), Is.True, "동전 투입");
                Assert.That(Vector3.Distance(wristBefore, run.hand.WristPose.position), Is.LessThanOrEqualTo(0.01f), "동전 손 시작 손목");
                yield return ObserveInsertion("동전", coinAim, keepLeftHand: true);
            }
            finally
            {
                Time.captureDeltaTime = previousCapture;
                Time.timeScale = previousScale;
            }

            IEnumerator ObserveInsertion(string label, Vector2 startingAim, bool keepLeftHand)
            {
                float deadline = Time.realtimeSinceStartup + 10f;
                while (run.hand.Busy)
                {
                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), label + " 손 애니메이션 종료");
                    CheckArms(label);
                    Assert.That(run.hand.RightArmVisible, Is.True, label + " 투입 손");
                    if (keepLeftHand)
                        Assert.That(run.playHands.LeftArmVisible, Is.True, "동전 투입 중 버튼 손 유지");
                    AssertCameraAim(run, startingAim, label + " 투입 중");
                    yield return null;
                }
                if (keepLeftHand)
                {
                    Assert.That(run.playHands.RightArmVisible, Is.True, "동전 손 교대 프레임");
                    Assert.That(Vector3.Distance(run.hand.WristPose.position, run.playHands.RightWristPose.position),
                        Is.LessThanOrEqualTo(0.01f), "교대 직후 손목");
                }
                for (int i = 0; i < 10; i++)
                {
                    CheckArms(label);
                    AssertCameraAim(run, startingAim, $"{label} 투입 종료 후 프레임 {i + 1}");
                    yield return null;
                }
            }

            void CheckArms(string label)
            {
                int right = (run.playHands.RightArmVisible ? 1 : 0) + (run.hand.RightArmVisible ? 1 : 0);
                Assert.That(right, Is.LessThanOrEqualTo(1), label + " 오른팔 수");
                Assert.That(right + (run.playHands.LeftArmVisible ? 1 : 0), Is.LessThanOrEqualTo(2), label + " 전체 팔 수");
            }

        }

        [UnityTest]
        public IEnumerator CabinetSelection_PreservesCameraAimForOneSecondWithoutLookInput()
        {
            yield return SceneManager.LoadSceneAsync(ShopLaunch.ShopScene);
            yield return WaitForMorning(1);
            var run = Run;
            float previousCapture = Time.captureDeltaTime, previousScale = Time.timeScale;
            Time.captureDeltaTime = 1f / 60f;
            Time.timeScale = 1f;
            try
            {
                Assert.That(run.ConfirmMorningReport(), Is.True);
                var machine = run.cabinets[0].machine;
                run.player.Teleport(machine.standPoint.position, machine.standPoint.rotation);
                run.cameraRig.AimAt(machine.transform.position + Vector3.up);
                var startingAim = CameraAim(run);
                Assert.That(run.Interact(), Is.True, "기계 선택");
                Assert.That(run.CurrentCabinet, Is.EqualTo(0));
                for (int i = 0; i < 60; i++)
                {
                    yield return null;
                    AssertCameraAim(run, startingAim, $"기계 선택 후 프레임 {i + 1}");
                }
            }
            finally
            {
                Time.captureDeltaTime = previousCapture;
                Time.timeScale = previousScale;
            }
        }

        static Vector2 CameraAim(ShopRun run)
        {
            var angles = run.cameraRig.eye.transform.eulerAngles;
            return new Vector2(angles.x, angles.y);
        }

        static void AssertCameraAim(ShopRun run, Vector2 expected, string phase)
        {
            var current = CameraAim(run);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(expected.x, current.x)), Is.LessThanOrEqualTo(0.05f), phase + " pitch");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(expected.y, current.y)), Is.LessThanOrEqualTo(0.05f), phase + " yaw");
        }

        [UnityTest]
        public IEnumerator StandInCustomer_500And1000WonRounds_UnusedCoinAndCredit_RejectsLowHopper()
        {
            yield return SceneManager.LoadSceneAsync(ShopLaunch.ShopScene);
            yield return WaitForMorning(1);
            var run = Run;
            Assert.That(run.ConfirmMorningReport(), Is.True);
            Assert.That(run.ToggleStandInCustomer(), Is.True);
            var state = run.Cycle.State;
            var ledger = run.Cycle.Ledger;

            yield return Exchange(run);
            Assert.That(run.Cycle.Economy.PocketCoins, Is.EqualTo(2));
            Assert.That(state.money, Is.EqualTo(300000));
            Assert.That(state.changerCash, Is.EqualTo(1000));
            EnterCabinet(run, 0);
            yield return Insert(run);
            Assert.That(state.machines[0].creditWon, Is.EqualTo(500));
            yield return PlayRound(run, 0);
            Assert.That(ledger.Revenue, Is.EqualTo(500));
            Assert.That(run.ToggleStandInCustomer(), Is.True); // First visitor leaves with one coin.
            Assert.That(ledger.unusedPocket, Is.EqualTo(500));
            Assert.That(run.ToggleStandInCustomer(), Is.True);

            yield return Exchange(run);
            EnterCabinet(run, 2);
            yield return Insert(run);
            yield return Insert(run);
            yield return PlayRound(run, 2);
            Assert.That(state.machines[2].creditWon, Is.EqualTo(500));

            yield return Exchange(run);
            EnterCabinet(run, 4);
            yield return Insert(run);
            Assert.That(run.PressDrop(), Is.False);
            Assert.That(state.machines[4].creditWon, Is.EqualTo(500));
            yield return Insert(run);
            yield return PlayRound(run, 4);
            Assert.That(state.machines[4].creditWon, Is.Zero);

            AimAt(run, run.changer.transform.position, -run.changer.transform.forward);
            state.coins.hopper = 1;
            Assert.That(run.Interact(), Is.False);
            Assert.That(run.IsExchanging, Is.False);
            Assert.That(state.changerCash, Is.EqualTo(3000));

            Assert.That(run.ToggleStandInCustomer(), Is.True);
            EnterCabinet(run, 0);
            yield return PlayRound(run, 0);
            Assert.That(ledger.ownerPlays, Is.EqualTo(1));
            Assert.That(ledger.Revenue, Is.EqualTo(2000));
            yield return GoToClosing(run);
            Assert.That(ledger.billIncome, Is.EqualTo(3000));
            Assert.That(ledger.unusedPocket, Is.EqualTo(500));
            Assert.That(ledger.unusedMachine, Is.EqualTo(500));
            Assert.That(ledger.IsBalanced, Is.True);
            Assert.That(state.money, Is.EqualTo(303000));
        }

        [UnityTest]
        public IEnumerator Closing_AllowsStartedExchangeToFinish_BlocksAdditionalExchange()
        {
            yield return SceneManager.LoadSceneAsync(ShopLaunch.ShopScene);
            yield return WaitForMorning(1);
            var run = Run;
            Assert.That(run.ConfirmMorningReport(), Is.True);
            AimAt(run, run.doorSwitch.position, Vector3.forward);
            Assert.That(run.Interact(), Is.True);
            Assert.That(run.ToggleStandInCustomer(), Is.True);
            AimAt(run, run.changer.transform.position, -run.changer.transform.forward);
            Assert.That(run.Interact(), Is.True);
            run.Cycle.Tick(BalanceConfig.OpenSeconds - 0.001);
            yield return WaitFor(() => run.Cycle.Phase == DayPhase.Closing, "22시");
            Assert.That(run.Interact(), Is.False);
            yield return WaitFor(() => run.Cycle.ClosingReady, "정산");
            Assert.That(run.Cycle.Ledger.billIncome, Is.EqualTo(1000));
            Assert.That(run.Cycle.Ledger.unusedPocket, Is.EqualTo(1000));
            Assert.That(run.Cycle.Ledger.IsBalanced, Is.True);
        }

        [UnityTest]
        public IEnumerator Closing_StopsStalledRoundAt40Seconds_ReturnsClawHome()
        {
            yield return SceneManager.LoadSceneAsync(ShopLaunch.ShopScene);
            yield return WaitForMorning(1);
            var run = Run;
            Assert.That(run.ConfirmMorningReport(), Is.True);
            AimAt(run, run.doorSwitch.position, Vector3.forward);
            Assert.That(run.Interact(), Is.True);
            EnterCabinet(run, 4);
            Assert.That(run.PressDrop(), Is.True);
            var machine = run.cabinets[4].machine;
            machine.enabled = false; // Simulate a mechanism that never finishes the paid or owner round.
            run.Cycle.Tick(BalanceConfig.OpenSeconds - 0.001);
            yield return WaitFor(() => run.Cycle.Phase == DayPhase.Closing, "22시 진입");
            float closingStarted = Time.time;
            Assert.That(run.Cycle.ClosingReady, Is.False);
            Assert.That(run.PressDrop(), Is.False);
            yield return WaitFor(() => run.Cycle.ClosingReady, "40초 제한");
            Assert.That(Time.time - closingStarted, Is.AtLeast(BalanceConfig.ClosingRoundLimit - 0.5f));
            Assert.That(machine.State, Is.EqualTo(ClawState.Idle));
            Assert.That(machine.GantryLocalXZ, Is.EqualTo(machine.homeLocal));
            Assert.That(run.Cycle.Ledger.ownerPlays, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ShopControls_WalkWithCabinetSelected_AndOnlyOperateInReach()
        {
            yield return SceneManager.LoadSceneAsync(ShopLaunch.ShopScene);
            yield return WaitForMorning(1);
            var run = Run;
            Assert.That(run.ConfirmMorningReport(), Is.True);
            AimAt(run, run.doorSwitch.position, Vector3.forward);
            Assert.That(run.Interact(), Is.True);
            const int index = 2;
            var machine = run.cabinets[index].machine;
            EnterCabinet(run, index);
            yield return new WaitForSeconds(0.6f);
            Assert.That(EyeAboveFeet(), Is.LessThanOrEqualTo(CameraRig.EyeHeight - 0.07f));

            var feet = run.player.transform.position;
            run.input.SimulatedMove = Vector2.right * 0.3f;
            yield return WaitFor(() => Vector3.Distance(feet, run.player.transform.position) > 0.025f, "선택 중 걷기");
            run.input.SimulatedMove = Vector2.zero;
            Assert.That(run.CurrentCabinet, Is.EqualTo(index));

            MoveBeyondReach();
            yield return WaitFor(() => run.CurrentCabinet < 0, "대기 중 조작대에서 멀어지면 해제");
            yield return new WaitForSeconds(0.5f);
            Assert.That(EyeAboveFeet(), Is.EqualTo(CameraRig.EyeHeight).Within(0.02f));

            EnterCabinet(run, index);
            Assert.That(run.PressDrop(), Is.True);
            run.input.SimulatedClaw = Vector2.right;
            yield return WaitFor(() => machine.MoveInput.x > 0f, "손이 닿을 때 집게 조작");
            MoveBeyondReach();
            float timeLeft = machine.TimeLeft;
            yield return new WaitForSeconds(0.3f);
            Assert.That(run.CurrentCabinet, Is.EqualTo(index));
            Assert.That(machine.MoveInput, Is.EqualTo(Vector2.zero));
            Assert.That(machine.TimeLeft, Is.LessThan(timeLeft));
            Assert.That(run.PressDrop(), Is.False);

            run.player.Teleport(machine.standPoint.position, machine.standPoint.rotation);
            yield return WaitFor(() => machine.MoveInput.x > 0f, "돌아온 뒤 집게 조작");
            run.input.SimulatedClaw = Vector2.zero;
            Assert.That(run.PressDrop(), Is.True);

            float EyeAboveFeet() => run.cameraRig.eye.transform.position.y - run.player.transform.position.y;

            void MoveBeyondReach() => run.player.Teleport(machine.standPoint.position + machine.transform.right * 1.2f,
                machine.standPoint.rotation);
        }

        static IEnumerator Exchange(ShopRun run)
        {
            AimAt(run, run.changer.transform.position, -run.changer.transform.forward);
            Assert.That(run.Interact(), Is.True, "대역 손님 지폐 투입");
            yield return WaitFor(() => !run.IsExchanging && !run.hand.Busy, "동전 배출");
        }

        static IEnumerator Insert(ShopRun run)
        {
            Assert.That(run.InsertCoin(), Is.True);
            yield return WaitFor(() => !run.Inserting && !run.hand.Busy, "동전 투입");
        }

        static void EnterCabinet(ShopRun run, int i)
        {
            var machine = run.cabinets[i].machine;
            run.player.Teleport(machine.standPoint.position, machine.standPoint.rotation);
            run.cameraRig.AimAt(machine.transform.position + Vector3.up);
            Assert.That(run.Interact(), Is.True, $"기계 {i + 1} 입장");
            Assert.That(run.CurrentCabinet, Is.EqualTo(i));
        }

        static IEnumerator PlayRound(ShopRun run, int i)
        {
            Assert.That(run.PressDrop(), Is.True, "판 시작");
            Assert.That(run.cabinets[i].machine.State, Is.EqualTo(ClawState.Moving));
            Assert.That(run.PressDrop(), Is.True, "집게 하강");
            yield return WaitFor(() => run.ExitCabinet(), "판 완료와 기계에서 나오기");
        }
#endif

        [UnityTest]
        public IEnumerator Payment_7thMorning_ArrearsRecovery_And_ClosureMarksPreviousMorning()
        {
            yield return SceneManager.LoadSceneAsync(ShopLaunch.ShopScene);
            yield return WaitForMorning(1);
            var state = Run.Cycle.State;
            var tree = new SaveTree(_root, 1);
            string parent = null;
            for (int day = 1; day <= 6; day++)
            {
                state.day = state.morningProcessedDay = day;
                state.money = 212999; // 8,000 electricity leaves exactly 204,999 at the next morning.
                parent = tree.SaveMorning(state, parent).nodeId;
            }
            yield return ReloadMorning(tree, parent, 6);
            Assert.That(Run.ConfirmMorningReport(), Is.True);
            yield return CompleteDay(Run);
            yield return WaitForMorning(7);
            Assert.That(Run.Cycle.State.overdueCount, Is.EqualTo(1));
            Assert.That(Run.Cycle.State.overdue, Is.EqualTo(1));
            Assert.That(Run.Cycle.State.money, Is.Zero);

            state = Run.Cycle.State;
            parent = Run.NodeId;
            for (int day = 8; day <= 13; day++)
            {
                state.day = state.morningProcessedDay = day;
                state.money = 213001;
                parent = tree.SaveMorning(state, parent).nodeId;
            }
            yield return ReloadMorning(tree, parent, 13);
            Assert.That(Run.ConfirmMorningReport(), Is.True);
            yield return CompleteDay(Run);
            yield return WaitForMorning(14);
            Assert.That(Run.Cycle.State.overdueCount, Is.Zero);
            Assert.That(Run.Cycle.State.overdue, Is.Zero);

            var branch = new SaveTree(_root, 2);
            state = Run.Cycle.State;
            state.overdueCount = 1;
            state.overdue = 1;
            parent = null;
            for (int day = 1; day <= 13; day++)
            {
                state.day = state.morningProcessedDay = day;
                state.money = 0;
                parent = branch.SaveMorning(state, parent).nodeId;
            }
            yield return ReloadMorning(branch, parent, 13);
            Assert.That(Run.ConfirmMorningReport(), Is.True);
            yield return CompleteDay(Run);
            yield return WaitFor(() => Run.Cycle.Phase == DayPhase.Ending, "폐업 화면");
            Assert.That(GameObject.Find("폐업"), Is.Not.Null);
            var reloaded = new SaveTree(_root, 2);
            Assert.That(reloaded.Nodes.Count, Is.EqualTo(13));
            Assert.That(reloaded.Find(parent).endingDay, Is.EqualTo(14));
        }

        static IEnumerator CompleteDay(ShopRun run)
        {
            yield return GoToClosing(run);
            Assert.That(run.ConfirmClosing(), Is.True);
            Assert.That(run.Cycle.Phase, Is.EqualTo(DayPhase.Night));
            Assert.That(run.lighting.IsNight, Is.True);
            Assert.That(run.lighting.flashlight.enabled, Is.True);
            AimAt(run, run.doorSwitch.position, Vector3.forward);
            Assert.That(run.Interact(), Is.True, "조용한 밤 출입문");
            Assert.That(run.Cycle.Phase, Is.EqualTo(DayPhase.Result));
            Assert.That(run.Cycle.Result.nightResult, Is.EqualTo("조용한 밤"));
            Assert.That(run.ConfirmResult(), Is.True);
        }

        static IEnumerator GoToClosing(ShopRun run)
        {
            AimAt(run, run.doorSwitch.position, Vector3.forward);
            Assert.That(run.Interact(), Is.True, "출입문 스위치로 개장");
            Assert.That(run.Cycle.ClockMinutes, Is.EqualTo(600));
            run.Cycle.Tick(BalanceConfig.OpenSeconds - 0.001);
            yield return WaitFor(() => run.Cycle.ClosingReady, "마감 정산");
            Assert.That(run.Cycle.ClockMinutes, Is.EqualTo(1320));
        }

        static void AimAt(ShopRun run, Vector3 target, Vector3 from)
        {
            var feet = target + from * 0.86f;
            feet.y = 0f;
            run.player.Teleport(feet, Quaternion.identity);
            run.cameraRig.AimAt(target);
        }

        static IEnumerator ReloadMorning(SaveTree tree, string id, int day)
        {
            var previous = Run;
            Assert.That(ShopLaunch.Continue(tree, id, out _), Is.True);
            yield return WaitFor(() => Run != null && Run != previous, "매장 다시 열기");
            yield return WaitForMorning(day);
            Assert.That(Run.Tree, Is.SameAs(tree));
        }

        static IEnumerator WaitForMorning(int day) => WaitFor(() =>
            Run != null && Run.Cycle?.Phase == DayPhase.Morning && Run.Cycle.State.day == day, $"{day}일차 아침");

        static IEnumerator WaitFor(Func<bool> condition, string label)
        {
            float until = Time.realtimeSinceStartup + 20f;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(until), label);
                yield return null;
            }
        }
    }
}
