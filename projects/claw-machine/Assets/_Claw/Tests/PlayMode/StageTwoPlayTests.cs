using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Claw.Tests
{
    public sealed class StageTwoPlayTests
    {
        float _timeScale;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            Time.timeScale = 8f;
        }

        [TearDown]
        public void TearDown() => Time.timeScale = _timeScale;

        [UnityTest]
        public IEnumerator VisitorGoesFromDoorToExchangeToClawToDeparture()
        {
            yield return LoadMorning();
            var run = Current;
            ConfigureMachines(run, 4);
            Open(run, WalkIn(0, budget: 1000));
            var observed = new HashSet<CustomerState>();
            CustomerAgent visitor = null;
            yield return WaitFor(() =>
            {
                visitor ??= run.Customers.Visits.FirstOrDefault();
                if (visitor == null) return false;
                observed.Add(visitor.State);
                return visitor.Finished;
            }, "손님 한 명의 방문");

            Assert.That(observed, Is.EquivalentTo(Enum.GetValues(typeof(CustomerState))));
            Assert.That(run.Cycle.Ledger.customerPlays, Is.EqualTo(1));
            Assert.That(visitor.Wallet.PaidIn, Is.EqualTo(1000));
            Assert.That(run.Customers.AdmittedVisits(CustomerKind.Expert), Is.EqualTo(1));
            Assert.That(run.Customers.RoundsPlayed(CustomerKind.Expert), Is.EqualTo(1));
            Assert.That(run.Cycle.Ledger.billIncome, Is.EqualTo(1000));
            Assert.That(run.Customers.Reservation(4), Is.Null);
            Assert.That(run.Cycle.Ledger.admittedVisits, Is.EqualTo(1));
            Assert.That(run.Cycle.Ledger.playedVisits, Is.EqualTo(1));
            Assert.That(run.Cycle.Ledger.AverageRoundSeconds, Is.GreaterThan(10f));
        }

        [UnityTest]
        public IEnumerator SameMachineIsReservedAndSecondVisitorWaitsThenPlays()
        {
            yield return LoadMorning();
            var run = Current;
            ConfigureMachines(run, 4);
            Open(run, WalkIn(0, budget: 1000), WalkIn(1, budget: 1000));
            CustomerAgent reserving = null, waiting = null;
            yield return WaitFor(() =>
            {
                reserving = run.Customers.Reservation(4);
                waiting = run.Customers.Visits.FirstOrDefault(visit => visit.WaitingForMachine == 4);
                return reserving != null && waiting != null;
            }, "두 손님 중 한 명은 예약, 다른 한 명은 대기");
            Assert.That(waiting, Is.Not.SameAs(reserving));
            Assert.That(waiting.State, Is.EqualTo(CustomerState.ChooseMachine));
            Assert.That(waiting.RoundActive, Is.False);
            yield return WaitFor(() => waiting.RoundActive, "대기 손님 판 시작");
            Assert.That(reserving.RoundActive, Is.False);
            Assert.That(run.Customers.Reservation(4), Is.SameAs(waiting));
        }

        [UnityTest]
        public IEnumerator AvoidsBrokenMachineAndPicksAnotherIfItBreaksDuringWalk()
        {
            yield return LoadMorning();
            var run = Current;
            ConfigureMachines(run, 4);
            Open(run, WalkIn(0));
            yield return WaitFor(() => run.Customers.Visits.FirstOrDefault()?.State == CustomerState.Walk, "기계까지 걷기");
            var visitor = run.Customers.Visits[0];
            Assert.That(visitor.MachineIndex, Is.EqualTo(4));
            Assert.That(run.Customers.Reservation(0), Is.Null);
            run.Cycle.State.machines[4].broken = true;
            run.Cycle.State.machines[5].broken = false;
            yield return WaitFor(() => visitor.RoundActive, "다른 기계에서 시작");
            Assert.That(visitor.MachineIndex, Is.EqualTo(5));
            Assert.That(run.Customers.Reservation(4), Is.Null);
            Assert.That(run.Cycle.Ledger.ForMachine(4).plays, Is.Zero);
            Assert.That(run.Cycle.Ledger.billIncome, Is.EqualTo(1000));
        }

        [UnityTest]
        public IEnumerator BlockedExchangeRetriesAndReleasesTheReservation()
        {
            yield return LoadMorning();
            var run = Current;
            const int machine = 4;
            ConfigureMachines(run, machine);
            run.Customers.MeasureRoutes = true;
            Open(run, WalkIn(0));
            yield return WaitFor(() => run.Customers.Reservation(machine)?.State == CustomerState.Exchange, "교환 전에 기계 예약");
            var visitor = run.Customers.Reservation(machine);
            run.player.Teleport(run.Customers.Counter, Quaternion.identity);
            yield return WaitFor(() => run.Customers.Reservation(machine) == null, "막힌 교환 경로의 기계 예약 해제");
            var route = run.Customers.Routes(CustomerRouteTarget.Counter);
            Assert.That(route.Retries, Is.Positive);
            Assert.That(route.Abandons, Is.EqualTo(1));
            Assert.That(visitor.RoundActive, Is.False);
            yield return WaitFor(() => visitor.Finished, "다른 기계가 없어 퇴장");
            Assert.That(run.Cycle.Ledger.IsBalanced, Is.True);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator BusyShopTurnsReservationsIntoPaidRounds()
        {
            yield return LoadMorning();
            var run = Current;
            var guests = new CustomerPlan[BalanceConfig.ShopCapacity];
            for (int i = 0; i < guests.Length; i++)
            {
                guests[i] = WalkIn(i, kind: i % 3 == 0 ? CustomerKind.Student : CustomerKind.Expert, budget: 6000);
                guests[i].arrivalHour += i * 0.055d;
            }
            Open(run, guests);
            float deadline = Time.time + 135f;
            while (run.Cycle.Ledger.playedVisits < 6 && Time.time < deadline)
                yield return null;
            Assert.That(run.Cycle.Ledger.playedVisits, Is.GreaterThanOrEqualTo(6));
            Assert.That(run.Cycle.Ledger.perMachine.Count(machine => machine.plays > 0), Is.GreaterThanOrEqualTo(3));
        }

        [UnityTest]
        public IEnumerator GroupsUseOneOfTwelveSlotsAndTurnAwayAfterDoorWait()
        {
            yield return LoadMorning();
            var run = Current;
            const int capacity = 12;
            run.player.Teleport(new Vector3(4.7f, 0f, 4.7f), Quaternion.identity);
            var plans = Enumerable.Range(0, capacity + 1).Select(i =>
                WalkIn(i, group: i < 2 || i >= capacity - 1 ? 3 : 1, kind: CustomerKind.Student)).ToArray();
            // Keep the first twelve parties inside while the last party waits at the door.
            for (int i = 0; i < plans.Length; i++)
            {
                plans[i].lookSeconds = 160f;
                plans[i].arrivalHour += i < capacity ? i * 0.11d : 1.42d;
            }
            Open(run, plans);
            yield return WaitFor(() => run.Customers.OccupancyCount == capacity, "뽑는 손님 12명 입장");
            Assert.That(run.Customers.PeopleInside, Is.EqualTo(18));
            Assert.That(run.Customers.Visits[capacity - 1].Admitted, Is.True);
            yield return WaitFor(() => run.Customers.OutsideQueue.Count == 1, "마지막 손님이 밖 줄에 도착");
            var waiting = run.Customers.OutsideQueue[0];
            Assert.That(waiting.State, Is.EqualTo(CustomerState.Enter));
            Assert.That(waiting.Admitted, Is.False);

            float started = Time.time;
            yield return WaitFor(() => run.Customers.TurnedAway == 1, "문 앞 대기 종료");
            Assert.That(Time.time - started, Is.EqualTo(BalanceConfig.CustomerWaitSeconds).Within(Time.maximumDeltaTime + 0.05f));
            yield return WaitFor(() => waiting.Finished, "문 밖 퇴장");
            Assert.That(waiting.Admitted, Is.False);
            Assert.That(run.Cycle.Ledger.admittedVisits, Is.EqualTo(capacity));
            Assert.That(run.Customers.AdmittedVisits(CustomerKind.Student), Is.EqualTo(capacity));
            Assert.That(run.Customers.TurnedAway, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ClosingFinishesExchangeButDoesNotStartItsFirstRound()
        {
            yield return LoadMorning();
            var run = Current;
            ConfigureMachines(run, 4);
            Open(run, WalkIn(0, budget: 1000), WalkIn(1, budget: 1000));
            yield return WaitFor(() => run.Customers.Exchanging, "지폐 교환 시작");
            run.Cycle.Tick(BalanceConfig.OpenSeconds);
            yield return WaitFor(() => run.Cycle.ClosingReady, "교환 뒤 정산");
            var ledger = run.Cycle.Ledger;
            Assert.That(ledger.billIncome, Is.EqualTo(1000));
            Assert.That(ledger.unusedPocket, Is.EqualTo(1000));
            Assert.That(ledger.customerPlays, Is.Zero);
            Assert.That(ledger.IsBalanced, Is.True);
        }

        [UnityTest]
        public IEnumerator ClosingStalledRoundAndDepartureHaveSeparateLimitsAndSettle()
        {
            yield return LoadMorning();
            var run = Current;
            ConfigureMachines(run, 0);
            Open(run, WalkIn(0, budget: 1000));
            yield return WaitFor(() => run.Customers.HasRounds, "마감 직전 손님 판");
            var machine = run.cabinets[0].machine;
            machine.enabled = false;
            var root = GameObject.Find("뽑기 고수 1");
            root.transform.position = Vector3.right * 1000f;
            run.Cycle.Tick(BalanceConfig.OpenSeconds);
            yield return null;
            float closingStarted = Time.time;
            Assert.That(run.Cycle.ClosingReady, Is.False);
            Assert.That(run.Interact(), Is.False);
            yield return WaitFor(() => run.Cycle.ClosingReady, "40초 제한 뒤 30초 강제 퇴장");
            Assert.That(Time.time - closingStarted, Is.InRange(69f, 72f));
            Assert.That(run.Customers.Visits, Is.Empty);
            Assert.That(machine.State, Is.EqualTo(ClawState.Idle));
            Assert.That(run.Cycle.Ledger.Revenue, Is.EqualTo(500));
            Assert.That(run.Cycle.Ledger.unusedPocket, Is.EqualTo(500));
            Assert.That(run.Cycle.Ledger.IsBalanced, Is.True);
        }

        [UnityTest]
        public IEnumerator EmptyHopperRejectsBillAndAllZeroDisplaysWaitThenLeave()
        {
            yield return LoadMorning();
            var run = Current;
            ConfigureMachines(run, 4);
            run.Cycle.State.coins.hopper = 1;
            Open(run, WalkIn(0));
            yield return WaitFor(() => run.Cycle.Ledger.noChangeDepartures == 1, "교환 거부");
            Assert.That(run.Cycle.Ledger.billIncome, Is.Zero);
            run.Cycle.Tick(BalanceConfig.OpenSeconds);
            yield return WaitFor(() => run.Cycle.ClosingReady, "동전 고갈 마감");
            Assert.That(run.Cycle.Ledger.IsBalanced, Is.True);

            yield return LoadMorning();
            run = Current;
            ConfigureMachines(run, -1);
            Open(run, WalkIn(0));
            yield return WaitFor(() => run.Customers.Visits.FirstOrDefault()?.State == CustomerState.ChooseMachine,
                "볼 게 없어요");
            var visit = run.Customers.Visits[0];
            float chooseAt = Time.time;
            yield return WaitFor(() => visit.State == CustomerState.Leave, "5초 뒤 퇴장");
            Assert.That(Time.time - chooseAt, Is.GreaterThanOrEqualTo(4.9f));
            Assert.That(run.Cycle.Ledger.customerPlays, Is.Zero);
        }

        [UnityTest]
        public IEnumerator PhoneConsumesInteractAndDropAndEscClosesItBeforeCabinet()
        {
            yield return LoadMorning();
            var run = Current;
            var machine = run.cabinets[4].machine;
            run.player.Teleport(machine.standPoint.position, machine.standPoint.rotation);
            run.cameraRig.AimAt(machine.transform.position + Vector3.up);
            bool previousRunInBackground = Application.runInBackground;
            var settings = InputSystem.settings;
            var previousRouting = settings.editorInputBehaviorInPlayMode;
            var previousBackground = settings.backgroundBehavior;
            Keyboard keyboard = null;
            try
            {
                // Batch PlayMode does not have to focus a Game view to receive the fixture keyboard.
                Application.runInBackground = true;
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                keyboard = InputSystem.AddDevice<Keyboard>();

                yield return KeyPress(Key.Tab, () => run.Phone.IsOpen && run.input.PhoneOpen);
                yield return KeyPress(Key.E, () => !run.Phone.IsOpen && !run.input.PhoneOpen); // Submit the selected phone Close button.
                Assert.That(run.CurrentCabinet, Is.EqualTo(-1));

                Assert.That(run.Interact(), Is.True);
                yield return KeyPress(Key.Tab, () => run.Phone.IsOpen);
                yield return KeyPress(Key.Space, () => !run.Phone.IsOpen && !run.input.PhoneOpen);
                Assert.That(machine.State, Is.EqualTo(ClawState.Idle));
                Assert.That(run.Cycle.Ledger.ownerPlays, Is.Zero);

                yield return KeyPress(Key.Tab, () => run.Phone.IsOpen);
                yield return KeyPress(Key.Escape, () => !run.Phone.IsOpen && !run.input.PhoneOpen);
                Assert.That(run.CurrentCabinet, Is.EqualTo(4));
                Assert.That(run.IsPaused, Is.False);
            }
            finally
            {
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = previousBackground;
                settings.editorInputBehaviorInPlayMode = previousRouting;
                Application.runInBackground = previousRunInBackground;
            }

            IEnumerator KeyPress(Key key, Func<bool> received)
            {
                keyboard.MakeCurrent();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                yield return WaitFor(() => keyboard[key].isPressed && received(), $"휴대폰 {key} 처리");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return WaitFor(() => !keyboard[key].isPressed, $"{key} 키 떼기");
            }
        }

        internal static ShopRun Current => Object.FindAnyObjectByType<ShopRun>();

        internal static IEnumerator LoadMorning()
        {
            yield return SceneManager.LoadSceneAsync(ShopLaunch.ShopScene);
            yield return WaitFor(() => Current?.Cycle?.Phase == DayPhase.Morning, "매장 아침");
            Assert.That(Current.ConfirmMorningReport(), Is.True);
        }

        internal static IEnumerator WaitFor(Func<bool> condition, string label)
        {
            float limit = Time.realtimeSinceStartup + 40f;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(limit), label);
                yield return null;
            }
        }

        static void Open(ShopRun run, params CustomerPlan[] plans)
        {
            run.Cycle.State.today.schedule = plans;
            Assert.That(run.Cycle.Open(), Is.True);
        }

        static void ConfigureMachines(ShopRun run, int only)
        {
            foreach (var state in run.Cycle.State.machines) state.broken = state.id != only;
        }

        static CustomerPlan WalkIn(int id, int budget = 30000, int group = 1, CustomerKind kind = CustomerKind.Expert) => new()
        {
            kind = kind, arrivalHour = BalanceConfig.OpenHour, arrivalOrder = id,
            groupSize = group, budget = budget, behaviorSeed = id, lookSeconds = 2f, waitSeconds = BalanceConfig.CustomerWaitSeconds
        };
    }
}
