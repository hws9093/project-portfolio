using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Claw.Tests
{
    public sealed class StageTwoEditTests
    {
        [Test]
        public void OccupiedCabinetKeepsThirtyPercentOfItsSelectionScore()
        {
            Assert.That(CustomerRules.SelectionScore(2.0f, false), Is.EqualTo(2.0f));
            Assert.That(CustomerRules.SelectionScore(2.0f, true), Is.EqualTo(0.60f).Within(0.0001f));
            Assert.That(CustomerRules.AlternativeRatio, Is.EqualTo(0.60f));
        }

        [TestCase(11, true)]
        [TestCase(12, false)]
        public void NextPartyCanEnterOnlyWhenAPlayerSlotIsFree(int occupancyCount, bool canEnter)
        {
            Assert.That(CustomerRules.CanAdmitParty(occupancyCount), Is.EqualTo(canEnter));
        }

        [TestCase(1, 50, 0, 3.6)]
        [TestCase(5, 50, 0, 4.32)]
        [TestCase(6, 50, 0, 5.04)]
        [TestCase(7, 100, 40, 6.048)]
        [TestCase(8, 0, 100, 0.9)]
        public void LambdaIncludesWindowReputationWeekdayAndRumor(int day, float reputation, float rumor, double expected)
        {
            var state = Shop(day);
            state.reputation = reputation;
            state.rumor = rumor;
            Assert.That(CustomerSpawner.VisitsPerHour(state), Is.EqualTo(expected).Within(0.00001d));
            foreach (var machine in state.machines) machine.prizes.Clear();
            Assert.That(CustomerSpawner.WindowAppeal(state), Is.EqualTo(0.8d).Within(0.00001d));
        }

        [TestCase(9, 0, 0, 0)]
        [TestCase(10, 0, 0, 1)]
        [TestCase(12, 0, 25d / 30d, 5d / 30d)]
        [TestCase(13, 0, 0, 1)]
        [TestCase(14, 30d / 35d, 0, 5d / 35d)]
        [TestCase(19, 0.5, 25d / 60d, 5d / 60d)]
        [TestCase(22, 0, 0, 0)]
        public void WeightsIncludeOnlyEligibleVisitors(double hour, double student, double worker, double expert)
        {
            foreach (var (kind, probability) in new[]
            {
                (CustomerKind.Student, student), (CustomerKind.Worker, worker), (CustomerKind.Expert, expert)
            })
                Assert.That(CustomerSpawner.ProbabilityAt(kind, hour), Is.EqualTo(probability).Within(0.00001d));
        }

        [Test]
        public void ArrivalCutoffAndSamplesFollowTheSavedArchetype()
        {
            var state = Shop(6);
            state.reputation = 100;
            var visits = Enumerable.Range(0, 12).SelectMany(seed =>
            {
                state.slotSeed = seed;
                return CustomerSpawner.Generate(state);
            }).ToArray();
            Assert.That(visits.Length, Is.GreaterThan(100));
            Assert.That(visits.Any(plan => plan.arrivalHour > 21.5), Is.True);
            foreach (var plan in visits)
            {
                var def = BalanceConfig.Customer(plan.kind);
                Assert.That(plan.arrivalHour, Is.InRange(10d, 21d + 50d / 60d));
                Assert.That(def.WeightAt(plan.arrivalHour), Is.GreaterThan(0));
                Assert.That(plan.budget, Is.InRange(def.MinBudget, def.MaxBudget));
                Assert.That(plan.groupSize, Is.InRange(def.MinGroup, def.MaxGroup));
                Assert.That(Math.Sqrt(plan.aimX * plan.aimX + plan.aimZ * plan.aimZ), Is.LessThanOrEqualTo(def.AimError + 0.00001d));
            }
            state.rumor = 200;
            Assert.That(CustomerSpawner.Generate(state), Is.Empty);
        }

        [Test]
        public void BranchAndOpenUseStoredScheduleWithoutReroll()
        {
            var state = Shop(1);
            var low = Shop(1);
            var extra = Shop(1);
            low.reputation = 0;
            extra.machines = extra.machines.Append(new MachineState { id = 100 }).ToArray();
            var cycle = new DayCycle(state);
            cycle.MakeMorningPlan();
            new DayCycle(low).MakeMorningPlan();
            new DayCycle(extra).MakeMorningPlan();
            Assert.That(low.today.weather, Is.EqualTo(state.today.weather));
            Assert.That(low.today.events, Is.EqualTo(state.today.events));
            Assert.That(low.today.schedule, Is.Not.EqualTo(state.today.schedule));
            Assert.That(extra.today.weather, Is.EqualTo(state.today.weather));
            Assert.That(extra.today.events, Is.EqualTo(state.today.events));

            WithTree((tree, fixtureRoot) =>
            {
                string node = tree.SaveMorning(state, null).nodeId;
                Assert.That(tree.TryRead(node, out var replay, out _), Is.True);
                cycle = new DayCycle(replay);
                Assert.That(cycle.EnterMorning(), Is.True);
                var plan = replay.today.schedule.First();
                var machine = replay.machines[0];
                float initialScore = CustomerRules.MachineScore(plan, machine, ShopSlotKind.Window, 0);
                machine.price = 2000;
                machine.prizes.RemoveRange(0, 40);
                Assert.That(cycle.Open(), Is.True);
                Assert.That(replay.today.schedule, Is.EqualTo(state.today.schedule));
                Assert.That(CustomerRules.MachineScore(plan, machine, ShopSlotKind.Window, 0), Is.Not.EqualTo(initialScore));
                Assert.That(tree.TryRead(node, out var second, out _), Is.True);
                Assert.That(second.today.schedule, Is.EqualTo(replay.today.schedule));
            });
        }

        [Test]
        public void MachineScoreUsesBoundaryAndPreferenceMultipliers()
        {
            var machine = Shop(1).machines[0];
            machine.prizes.RemoveRange(15, 35);
            machine.glass = 0.9f;
            var plan = new CustomerPlan { kind = CustomerKind.Student, budget = 5000 };
            float score = CustomerRules.MachineScore(plan, machine, ShopSlotKind.Entrance, 1);
            Assert.That(score, Is.EqualTo(0.3f * 0.9f * 1.5f * 1.2f * 0.85f).Within(0.0001f));
            machine.prizes.RemoveAt(0);
            Assert.That(CustomerRules.DisplayScore(machine), Is.Zero);
            machine.prizes.Add(new PrizeState { line = PrizeLine.Keyring });
            machine.broken = true;
            Assert.That(CustomerRules.MachineScore(plan, machine, ShopSlotKind.Entrance, 0), Is.Zero);

            Assert.That(CustomerRules.PriceMultiplier(CustomerKind.Student, 500, 5000), Is.EqualTo(1f));
            Assert.That(CustomerRules.PriceMultiplier(CustomerKind.Student, 500, 4999), Is.EqualTo(0.8f));
            Assert.That(CustomerRules.PriceMultiplier(CustomerKind.Student, 1000, 5000), Is.EqualTo(0.8f));
            Assert.That(CustomerRules.PriceMultiplier(CustomerKind.Student, 1000, 4999), Is.EqualTo(0.5f));
            Assert.That(CustomerRules.PriceMultiplier(CustomerKind.Expert, 1000, 4999), Is.EqualTo(1f));
        }

        [TestCase(499, 0, false, 0.0, false)]
        [TestCase(500, 2, false, 0.9, true)]
        [TestCase(500, 3, false, 0.0, false)]
        [TestCase(500, 0, true, 0.499, true)]
        [TestCase(500, 0, true, 0.5, false)]
        public void ContinueRequiresBudgetPatienceAndSuccessRoll(int remaining, int failures, bool won, double roll, bool expected) =>
            Assert.That(CustomerRules.CanContinue(remaining, 500, failures, 3, won, roll), Is.EqualTo(expected));

        [Test]
        public void AngryDepartureSplitsLossByMachineAndKeepsAngryCountOnLastMachine()
        {
            var shop = Shop(1);
            var ledger = new DayLedger();
            var paid = new System.Collections.Generic.Dictionary<int, int> { [0] = 2000, [1] = 3000 };
            CustomerRules.RecordDeparture(shop, ledger, 0, true, 1, paid);
            Assert.That(shop.reputation, Is.EqualTo(48.5f));
            Assert.That(shop.Grudge, Is.EqualTo(5));
            Assert.That(shop.machines[0].grudge, Is.EqualTo(2));
            Assert.That(shop.machines[1].grudge, Is.EqualTo(3));
            Assert.That(ledger.ForMachine(1).angry, Is.EqualTo(1));
            CustomerRules.RecordDeparture(shop, ledger, 2, true, 1, paid);
            Assert.That(shop.Grudge, Is.EqualTo(5));
            Assert.That(shop.reputation, Is.EqualTo(48.8f).Within(0.00001f));
            Assert.That(ledger.ForMachine(1).angry, Is.EqualTo(1));
        }

        [Test]
        public void MixedWalletsSharedCreditAndUnusedCoinsBalance()
        {
            var shop = Shop(1);
            var ledger = new DayLedger();
            var economy = new CoinEconomy(shop, ledger);
            var costly = shop.machines[4];
            var cheap = shop.machines[0];
            var first = economy.CreateWallet();
            var second = economy.CreateWallet();
            Assert.That(economy.TryExchange(first) && economy.TryExchange(second), Is.True);
            Assert.That(economy.TryInsertCoin(costly, first), Is.True);
            economy.Leave(first, costly.id);
            Assert.That(economy.TryInsertCoin(costly, second) && economy.TryStartPaidRound(costly), Is.True);
            Assert.That(second.PaidIn, Is.EqualTo(500));
            Assert.That(economy.TryInsertCoin(cheap, second), Is.True);
            economy.Leave(second, cheap.id);
            Assert.That(economy.TryExchange(), Is.True);
            Assert.That(economy.TryInsertCoin(cheap), Is.True);
            Assert.That(economy.TryStartPaidRound(cheap), Is.True);
            economy.SettleCredits();
            Assert.That(ledger.billIncome, Is.EqualTo(3000));
            Assert.That(ledger.Revenue, Is.EqualTo(1500));
            Assert.That(ledger.unusedPocket, Is.EqualTo(1000));
            Assert.That(ledger.unusedMachine, Is.EqualTo(500));
            Assert.That(ledger.IsBalanced, Is.True);
            Assert.That(ledger.ForMachine(cheap.id).unusedMachine, Is.EqualTo(500));
            Assert.That(new MachineLedger().Payout, Is.Null);
        }

        [Test]
        public void RepeatedMorningsKeepGlassAtTheMinimum()
        {
            var cycle = new DayCycle(GameState.NewGame(0), DayScript.Empty);
            for (int day = 1; day <= 5; day++)
            {
                Assert.That(cycle.PrepareMorning(), Is.True);
                float expected = day == 1 ? 0.9f : 0.8f;
                Assert.That(cycle.State.machines.Select(machine => machine.glass), Is.All.EqualTo(expected).Within(0.00001f));
                Assert.That(cycle.EnterMorning(), Is.True);
                Assert.That(cycle.Open(), Is.True);
                cycle.Tick(BalanceConfig.OpenSeconds);
                Assert.That(cycle.SettleClosing(true), Is.True);
                Assert.That(cycle.ConfirmClosing(), Is.True);
                Assert.That(cycle.FinishQuietNight(), Is.True);
                Assert.That(cycle.NextMorning(), Is.True);
            }
        }

        [TestCase("[]")]
        [TestCase("[\"12:00\"]")]
        public void VersionOneMigratesOnceAndPersistsSchedule(string legacySchedule)
        {
            WithTree((tree, root) =>
            {
                var state = Shop(1);
                new DayCycle(state).MakeMorningPlan();
                var original = state.today.schedule;
                state.today.schedule = Array.Empty<CustomerPlan>();
                string id = tree.SaveMorning(state, null).nodeId;
                string path = Path.Combine(root, "slot1", $"node_{id}.json");
                string json = File.ReadAllText(path).Replace($"\"version\":{BalanceConfig.SaveVersion}", "\"version\":1")
                    .Replace("\"schedule\":[]", "\"schedule\":" + legacySchedule);
                File.WriteAllText(path, json);
                var restored = new SaveTree(root, 1);
                Assert.That(restored.TryRead(id, out var migrated, out _), Is.True);
                Assert.That(migrated.version, Is.EqualTo(BalanceConfig.SaveVersion));
                Assert.That(migrated.today.schedule, Is.EqualTo(original));
                var converted = File.ReadAllText(path);
                Assert.That(converted, Does.Contain($"\"version\":{BalanceConfig.SaveVersion}"));
                Assert.That(restored.TryRead(id, out var replay, out _), Is.True);
                Assert.That(replay.today.schedule, Is.EqualTo(original));
                Assert.That(File.ReadAllText(path), Is.EqualTo(converted));
            });
        }

        static GameState Shop(int day)
        {
            var state = GameState.NewGame(73);
            state.day = state.morningProcessedDay = day;
            foreach (var machine in state.machines)
            {
                int count = machine.IsMini ? BalanceConfig.MiniPrizes : BalanceConfig.CranePrizes;
                for (int i = 0; i < count; i++) machine.prizes.Add(new PrizeState { line = ShopPrizes.LineAt(i) });
            }
            return state;
        }

        static void WithTree(Action<SaveTree, string> body)
        {
            var root = Path.Combine("Logs", "stage2-edit-fixtures", Guid.NewGuid().ToString("N"));
            try { body(new SaveTree(root, 1), root); }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
    }
}
