using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Claw.Tests
{
    public sealed class StageThreePlayTests
    {
        const int HauntedCabinet = 4;
        ShopRun _run;
        float _previousScale;
        bool _previousCollection;

        [SetUp]
        public void SetUp()
        {
            _previousScale = Time.timeScale;
            _previousCollection = ShopLaunch.CollectCashAutomatically;
            ShopLaunch.CollectCashAutomatically = true;
            Time.timeScale = 5f;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ShopLaunch.NextShopScript = null;
            Time.timeScale = _previousScale;
            if (SceneManager.GetActiveScene().name == ShopLaunch.ShopScene)
                yield return SceneManager.LoadSceneAsync(ShopLaunch.BootScene);
            Time.timeScale = _previousScale;
            ShopLaunch.CollectCashAutomatically = _previousCollection;
        }

        [UnityTest]
        public IEnumerator FullAwarenessAttacksOnceWithTheSelectedGhost()
        {
            var definition = ScriptableObject.CreateInstance<GhostDef>();
            definition.data = BuiltInGhosts.Maiden();
            var data = definition.data;
            Object.Destroy(definition);
            yield return OpenNight(data);
            Assert.That(_run.night.ShownGhostId, Is.EqualTo("maiden"));
            var actor = Doll();
            Assert.That(actor.pullAcceleration, Is.EqualTo(14f));
            Assert.That(actor.canPull, Is.True);

            _run.night.sight.SetAwareness(1f);
            yield return WaitFor(() => _run.night.Scares == 1, "알아챔으로 덮침");
            Assert.That(_run.night.ghosts[0].face.activeInHierarchy, Is.True);
            Assert.That(_run.night.ghosts[1].face.activeInHierarchy, Is.False);
            Assert.That(_run.Cycle.Result.failReason, Is.EqualTo("알아챔이 가득 찼어요"));
            yield return WaitFor(() => !_run.night.BlocksInput, "실패 결과 화면");
            Assert.That(_run.night.Scares, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator DefaultStoryStaysQuietThenShowsTheChildOnDayThree()
        {
            yield return LoadMorning(null);
            for (int day = 1; day <= 2; day++)
            {
                Assert.That(_run.Cycle.State.day, Is.EqualTo(day));
                yield return Closing();
                Assert.That(_run.ConfirmClosing(), Is.True);
                Assert.That(_run.Cycle.Night.IsQuiet, Is.True);
                LeaveThroughDoor();
                Assert.That(_run.ConfirmResult(), Is.True);
                yield return WaitFor(() => _run.Cycle.Phase == DayPhase.Morning, "다음 아침 보고");
                if (day == 2) Assert.That(HasText("아이 혼자 있던데 부모님은?"), Is.True);
                Assert.That(_run.ConfirmMorningReport(), Is.True);
            }
            yield return Closing();
            Assert.That(HasText("동전이 하나 남았어요"), Is.True);
            Assert.That(_run.ConfirmClosing(), Is.True);
            Assert.That(_run.night.ShownGhostId, Is.EqualTo("coin_child"));
            _run.night.sight.SimulatedHold = true;
            yield return WaitFor(() => _run.night.sight.Active, "보는 눈 켜기");
        }

        [UnityTest]
        public IEnumerator RealExitTriggerWithoutTalismanEscapesWithoutScare()
        {
            yield return OpenNight(BuiltInGhosts.CoinChild(), talismans: 0);
            PushThroughExit(Doll());
            yield return WaitFor(() => _run.Cycle.Phase == DayPhase.Result, "출구에서 놓침");
            Assert.That(_run.Cycle.Result.nightResult, Is.EqualTo("실패"));
            Assert.That(_run.Cycle.State.night.nightFailed, Is.EqualTo(NightFailure.NoTalisman));
            Assert.That(_run.Cycle.State.ghosts.Single().status, Is.EqualTo(GhostStatus.Escaped));
            Assert.That(_run.night.Scares, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RealExitTriggerWithTalismanFreezesAndSeals()
        {
            yield return OpenNight(BuiltInGhosts.CoinChild(), talismans: 1);
            var doll = Doll();
            Assert.That(doll.dodgesPerRound, Is.EqualTo(2));
            Assert.That(doll.canPull, Is.False);
            PushThroughExit(doll);
            yield return WaitFor(() => _run.night.Sealing, "부적 선택 창");
            Assert.That(Time.timeScale, Is.Zero);
            float awareness = _run.night.sight.Awareness;
            Assert.That(_run.OpenPhone(), Is.False);
            Assert.That(_run.PressDrop(), Is.False);
            Assert.That(_run.Interact(), Is.False);
            yield return null;
            Assert.That(_run.night.sight.Awareness, Is.EqualTo(awareness));
            ButtonNamed("부적 1장 사용").onClick.Invoke();
            Assert.That(doll.IsSealed, Is.True);
            Assert.That(doll.talisman.activeInHierarchy, Is.True);
            Assert.That(_run.Cycle.State.tools.talisman, Is.Zero);
            Assert.That(Time.timeScale, Is.Positive);
            LeaveThroughDoor();
            Assert.That(_run.Cycle.Result.nightResult, Is.EqualTo("성공"));
        }

        [UnityTest]
        public IEnumerator EmptyMachineHasThreeAttemptsWithoutAnExhaustionFailure()
        {
            yield return OpenNight(BuiltInGhosts.CoinChild());
            int other = HauntedCabinet - 1;
            SelectCabinet(other);
            // A failed physical start can release its reservation without consuming a try.
            Assert.That(_run.Cycle.Night.TryStartRound(other), Is.True);
            _run.Cycle.Night.CancelRoundStart(other);
            Assert.That(_run.Cycle.Night.RemainingAttempts(other), Is.EqualTo(3));

            for (int i = 0; i < BalanceConfig.NightAttemptsPerMachine; i++)
                yield return CompleteQuickRound(other);
            Assert.That(_run.PressDrop(), Is.False);
            Assert.That(_run.Cycle.Night.RemainingAttempts(other), Is.Zero);
            Assert.That(_run.Cycle.Night.RemainingAttempts(HauntedCabinet), Is.EqualTo(3));
            Assert.That(_run.Cycle.Ledger.ownerPlays, Is.Zero);
            Assert.That(_run.Cycle.Phase, Is.EqualTo(DayPhase.Night));
        }

        [UnityTest]
        public IEnumerator ThirdRoundTimesOutAfterEightIdleSecondsWithAnAwakePrize()
        {
            yield return OpenNight(BuiltInGhosts.CoinChild());
            SelectCabinet(HauntedCabinet);
            yield return CompleteQuickRound(HauntedCabinet);
            yield return CompleteQuickRound(HauntedCabinet);
            var machine = _run.cabinets[HauntedCabinet].machine;
            Assert.That(_run.PressDrop(), Is.True);
            var doll = Doll();
            doll.enabled = false;
            machine.ReturnHomeImmediately();
            var body = doll.Prize.Body;
            body.useGravity = false;
            Vector3 position = machine.transform.TransformPoint(new Vector3(0f, ClawMachineBuilder.FloorY + 0.25f, 0.12f));
            float began = Time.time;
            while (_run.Cycle.Phase == DayPhase.Night)
            {
                body.position = position;
                body.WakeUp();
                body.linearVelocity = Vector3.up * 0.1f;
                Assert.That(_run.cabinets[HauntedCabinet].AllPrizesSleeping, Is.False);
                Assert.That(Time.time - began, Is.LessThan(11f), "판 종료 대기 상한");
                yield return null;
            }
            body.useGravity = true;
            Assert.That(Time.time - began, Is.GreaterThanOrEqualTo(8f));
            Assert.That(_run.Cycle.Result.failReason, Is.EqualTo("시도를 다 썼어요"));
            Assert.That(_run.night.Scares, Is.Zero);
        }

        [UnityTest]
        public IEnumerator LastAttemptExitBeatsExhaustion()
        {
            yield return OpenNight(BuiltInGhosts.CoinChild(), talismans: 1);
            SelectCabinet(HauntedCabinet);
            yield return CompleteQuickRound(HauntedCabinet);
            yield return CompleteQuickRound(HauntedCabinet);
            Assert.That(_run.PressDrop(), Is.True);
            Assert.That(_run.Cycle.Night.RemainingAttempts(HauntedCabinet), Is.Zero);
            var doll = Doll();
            _run.cabinets[HauntedCabinet].machine.ReturnHomeImmediately();
            SleepOtherPrizes(HauntedCabinet);
            PushThroughExit(doll);
            yield return WaitFor(() => _run.night.Sealing, "마지막 판 출구 처리");
            yield return null;
            ButtonNamed("부적 1장 사용").onClick.Invoke();
            _run.cabinets[HauntedCabinet].machine.ReturnHomeImmediately();
            SleepOtherPrizes(HauntedCabinet);
            yield return WaitFor(() => _run.ExitCabinet(), "마지막 판을 마친 뒤 기계에서 나감");
            LeaveThroughDoor();
            Assert.That(_run.Cycle.Result.nightResult, Is.EqualTo("성공"));
            Assert.That(_run.Cycle.State.night.nightFailed, Is.Null);
        }

        [UnityTest]
        public IEnumerator TwoGiveUpConfirmationsThenOneFallbackDayIncidentAndPenalty()
        {
            yield return OpenNight(BuiltInGhosts.CoinChild());
            AimDoor();
            Assert.That(_run.Interact(), Is.True);
            yield return null;
            ButtonNamed("포기 확인").onClick.Invoke();
            Assert.That(_run.Cycle.Phase, Is.EqualTo(DayPhase.Night));
            Assert.That(_run.Cycle.State.night.nightFailed, Is.Null);
            yield return null;
            ButtonNamed("포기하고 나가기").onClick.Invoke();
            Assert.That(_run.Cycle.Result.failReason, Is.EqualTo("포기했어요"));
            Assert.That(_run.night.Scares, Is.Zero);
            yield return WaitFor(() => !_run.night.BlocksInput, "포기 결과");
            Assert.That(_run.ConfirmResult(), Is.True);
            yield return WaitFor(() => _run.Cycle.Phase == DayPhase.Morning, "실패 다음 날 아침");
            Assert.That(_run.Cycle.State.pendingPenaltyRate, Is.EqualTo(0.3f));
            Assert.That(_run.Cycle.State.rumor, Is.EqualTo(8f - BalanceConfig.RumorRecovery));
            Assert.That(_run.Cycle.State.today.ghostIncident, Is.Not.Null);
            Assert.That(_run.ConfirmMorningReport(), Is.True);

            // The chosen customer and machine never play. A real paid round at cabinet 4 is the fallback.
            var plan = _run.Cycle.State.today.ghostIncident;
            plan.customerOrder = 99;
            plan.machineId = 3;
            plan.earliestHour = 10d;
            for (int i = 0; i < _run.cabinets.Length; i++) _run.Cycle.State.machines[i].broken = i != HauntedCabinet;
            _run.player.Teleport(new Vector3(4.7f, 0f, 4.7f), Quaternion.identity);
            _run.Cycle.State.today.schedule = new[]
            {
                Visitor(0, BalanceConfig.OpenHour), Visitor(1, BalanceConfig.OpenHour + 0.03d)
            };
            Assert.That(_run.Cycle.Open(), Is.True);
            CustomerAgent frightened = null;
            yield return WaitFor(() =>
            {
                int? order = _run.Customers.GhostIncidentCustomerOrder;
                if (order.HasValue)
                    frightened ??= _run.Customers.Visits.FirstOrDefault(customer => customer.Plan.arrivalOrder == order);
                return frightened != null && frightened.Finished;
            }, "겁먹은 손님 퇴장");
            Assert.That(_run.Customers.GhostIncidents, Is.EqualTo(1));
            Assert.That(_run.Customers.GhostIncidentCustomerOrder is 0 or 1, Is.True);
            Assert.That(_run.Customers.GhostIncidentMachineId, Is.EqualTo(HauntedCabinet));
            Assert.That(_run.Customers.Reservation(HauntedCabinet), Is.Not.SameAs(frightened));
            yield return WaitFor(() => _run.Cycle.Ledger.playedVisits == 2, "다음 손님 정상 플레이");
            Assert.That(_run.Customers.GhostIncidents, Is.EqualTo(1));
            _run.Cycle.Tick(BalanceConfig.OpenSeconds);
            yield return WaitFor(() => _run.Cycle.ClosingReady, "실패 다음 날 정산");
            var ledger = _run.Cycle.Ledger;
            Assert.That(ledger.IsBalanced, Is.True);
            Assert.That(ledger.Revenue, Is.Positive);
            Assert.That(ledger.nightPenalty, Is.EqualTo((int)(ledger.NetRevenue * 0.3m)));
            int before = _run.Cycle.State.money;
            Assert.That(_run.ConfirmClosing(), Is.True);
            Assert.That(before - _run.Cycle.State.money, Is.EqualTo(ledger.electricity + ledger.nightPenalty));
        }

        [UnityTest]
        public IEnumerator DebugStoryUnlocksPhonePurchaseAndRefreshesClosingWarning()
        {
            yield return LoadMorning(DayScript.MainStory());
            Assert.That(_run.Cycle.ToolsUnlocked, Is.False);
            Assert.That(_run.Cycle.ForceCoinChild(), Is.True);
            _run.Cycle.State.tools.talisman = 0;
            _run.Cycle.State.money = 4999;
            Assert.That(_run.OpenPhone(PhoneApp.Supplier), Is.True);
            ButtonNamed("무속").onClick.Invoke();
            Assert.That(ButtonNamed("부적 1장 구매 · 5,000원").interactable, Is.False);
            Assert.That(HasText("지갑에 돈이 모자라요"), Is.True);
            _run.ClosePhone();
            yield return Closing();
            Assert.That(HasText("오늘 밤 봉인할 부적이 모자라요"), Is.True);
            _run.Cycle.State.money = 5000;
            ButtonNamed("거래처 · 무속").onClick.Invoke();
            var purchase = ButtonNamed("부적 1장 구매 · 5,000원");
            Assert.That(purchase.interactable, Is.True);
            purchase.onClick.Invoke();
            Assert.That(_run.Cycle.State.tools.talisman, Is.EqualTo(1));
            Assert.That(_run.Cycle.Ledger.talismanCost, Is.EqualTo(5000));
            Assert.That(_run.ConfirmClosing(), Is.False);
            _run.ClosePhone();
            Assert.That(HasText("오늘 밤 쓸 부적이 딱 맞아요"), Is.True);
            Assert.That(_run.ConfirmClosing(), Is.True);
            Assert.That(_run.Cycle.TryBuyTalisman(), Is.False);
        }

        static CustomerPlan Visitor(int order, double hour) => new()
        {
            arrivalOrder = order, arrivalHour = hour, behaviorSeed = 75 + order, budget = 1000,
            kind = CustomerKind.Expert, groupSize = 1, lookSeconds = 2f, waitSeconds = 60f
        };

        IEnumerator OpenNight(GhostData ghost, int talismans = 5)
        {
            yield return LoadMorning(new DayScript(new[]
            {
                new StoryNight { day = 1, ghost = ghost, preferredMachineId = HauntedCabinet }
            }));
            _run.Cycle.State.tools.talisman = talismans;
            yield return Closing();
            Assert.That(_run.ConfirmClosing(), Is.True);
            Assert.That(_run.night.ShownGhostId, Is.EqualTo(ghost.id));
        }

        IEnumerator LoadMorning(DayScript script)
        {
            ShopLaunch.NextShopScript = script;
            yield return SceneManager.LoadSceneAsync(ShopLaunch.ShopScene);
            _run = Object.FindAnyObjectByType<ShopRun>();
            Assert.That(_run?.night, Is.Not.Null, "새벽 구성이 포함된 Shop 씬이 필요해요.");
            yield return WaitFor(() => _run.Cycle?.Phase == DayPhase.Morning, "아침 보고");
            Assert.That(_run.ConfirmMorningReport(), Is.True);
        }

        IEnumerator Closing()
        {
            Assert.That(_run.Cycle.Open(), Is.True);
            _run.Cycle.Tick(BalanceConfig.OpenSeconds);
            yield return WaitFor(() => _run.Cycle.ClosingReady, "마감 정산");
        }

        PossessedPrize Doll() => _run.cabinets[HauntedCabinet].Displayed.Keys
            .Select(prize => prize.GetComponent<PossessedPrize>()).Single(possessed => possessed != null);

        void PushThroughExit(PossessedPrize doll)
        {
            doll.enabled = false;
            var trigger = _run.cabinets[HauntedCabinet].exitTrigger;
            Assert.That(trigger, Is.Not.Null);
            Rigidbody body = doll.Prize.Body;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = trigger.bounds.center;
            body.transform.position = body.position;
            body.WakeUp();
            Physics.SyncTransforms();
        }

        void SelectCabinet(int index)
        {
            var machine = _run.cabinets[index].machine;
            _run.player.Teleport(machine.standPoint.position, machine.transform.rotation);
            _run.cameraRig.AimAt(machine.transform.position + Vector3.up);
            Assert.That(_run.Interact(), Is.True, "기계와 상호작용");
            Assert.That(_run.CurrentCabinet, Is.EqualTo(index));
        }

        IEnumerator CompleteQuickRound(int index)
        {
            Assert.That(_run.PressDrop(), Is.True);
            _run.cabinets[index].machine.ReturnHomeImmediately();
            SleepOtherPrizes(index);
            yield return null;
            yield return null;
        }

        void SleepOtherPrizes(int index)
        {
            foreach (var prize in _run.cabinets[index].Displayed.Keys)
                if (prize.Body != null) prize.Body.Sleep();
        }

        void AimDoor()
        {
            Vector3 target = _run.doorSwitch.position;
            Vector3 feet = target + Vector3.forward * 0.86f;
            feet.y = 0f;
            _run.player.Teleport(feet, Quaternion.identity);
            _run.cameraRig.AimAt(target);
        }

        void LeaveThroughDoor()
        {
            AimDoor();
            Assert.That(_run.Interact(), Is.True);
            Assert.That(_run.Cycle.Phase, Is.EqualTo(DayPhase.Result));
        }

        static Button ButtonNamed(string label) => Object.FindObjectsByType<Button>()
            .First(button => button.GetComponentInChildren<Text>().text == label);

        static bool HasText(string value) => Object.FindObjectsByType<Text>()
            .Any(text => text.text.Contains(value));

        static IEnumerator WaitFor(Func<bool> condition, string label)
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), label);
                yield return null;
            }
        }
    }
}
