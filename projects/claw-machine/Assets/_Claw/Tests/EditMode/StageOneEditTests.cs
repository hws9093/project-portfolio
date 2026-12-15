using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Claw.Tests
{
    public sealed class StageOneEditTests
    {
        string _root;

        [SetUp]
        public void SetUp() => _root = Path.Combine("Logs", "stage1-edit-fixtures", Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        static GameState Morning(int day = 1, int seed = 525)
        {
            var state = GameState.NewGame(seed);
            state.day = day - 1;
            var cycle = new DayCycle(state);
            Assert.That(cycle.PrepareMorning(), Is.True);
            cycle.MakeMorningPlan();
            return state;
        }

        [TestCase(2)]
        [TestCase(5)]
        public void AtomicCommit_RetriesTransientErrorsAndPropagatesTheLastError(int failures)
        {
            int attempts = 0;
            var delays = new List<int>();
            var lastError = new IOException("locked");
            void Commit()
            {
                ++attempts;
                if (attempts <= failures)
                    throw attempts % 2 == 0 ? new UnauthorizedAccessException("locked") : lastError;
            }

            if (failures == 5)
                Assert.That(Assert.Throws<IOException>(() => SaveTree.RetryAtomicCommit(Commit, delays.Add)), Is.SameAs(lastError));
            else SaveTree.RetryAtomicCommit(Commit, delays.Add);
            Assert.That(attempts, Is.EqualTo(Math.Min(5, failures + 1)));
            Assert.That(delays, Is.EqualTo(Enumerable.Range(1, Math.Min(4, failures)).Select(i => i * 50)));
        }

        [Test]
        public void AtomicCommit_DoesNotRetryUnrelatedErrors()
        {
            var error = new InvalidOperationException();
            Assert.That(Assert.Throws<InvalidOperationException>(() =>
                SaveTree.RetryAtomicCommit(() => throw error, _ => Assert.Fail("unexpected retry"))), Is.SameAs(error));
        }

        [Test]
        public void DayCycle_StateTable_And_MorningProcessesOnlyOnce()
        {
            var state = GameState.NewGame(41);
            var cycle = new DayCycle(state);
            Assert.That(cycle.Phase, Is.EqualTo(DayPhase.MorningProcess));
            Assert.That(cycle.EnterMorning(), Is.False);
            Assert.That(cycle.Open(), Is.False);
            Assert.That(cycle.PrepareMorning(), Is.True);
            Assert.That(cycle.PrepareMorning(), Is.False);
            Assert.That(state.day, Is.EqualTo(1));
            Assert.That(state.morningProcessedDay, Is.EqualTo(1));
            cycle.MakeMorningPlan();
            Assert.That(cycle.EnterMorning(), Is.True);
            Assert.That(cycle.EnterMorning(), Is.False);
            cycle.Tick(1200);
            Assert.That(cycle.ClockMinutes, Is.EqualTo(540));
            Assert.That(cycle.Open(), Is.True);
            Assert.That(cycle.ClockMinutes, Is.EqualTo(600));
            cycle.Tick(599.9);
            Assert.That(cycle.Phase, Is.EqualTo(DayPhase.Open));
            cycle.Tick(1);
            Assert.That(cycle.Phase, Is.EqualTo(DayPhase.Closing));
            Assert.That(cycle.ClockMinutes, Is.EqualTo(1320));
            Assert.That(cycle.ConfirmClosing(), Is.False);
            Assert.That(cycle.SettleClosing(true), Is.True);
            Assert.That(cycle.SettleClosing(true), Is.False);
            Assert.That(cycle.Ledger.electricity, Is.EqualTo(8000));
            Assert.That(state.money, Is.EqualTo(300000));
            Assert.That(cycle.ConfirmClosing(), Is.True);
            Assert.That(cycle.ConfirmClosing(), Is.False);
            Assert.That(state.money, Is.EqualTo(292000));
            Assert.That(cycle.Phase, Is.EqualTo(DayPhase.Night));
            Assert.That(cycle.NextMorning(), Is.False);
            Assert.That(cycle.FinishQuietNight(), Is.True);
            Assert.That(cycle.Phase, Is.EqualTo(DayPhase.Result));
            Assert.That(cycle.NextMorning(), Is.True);
            Assert.That(cycle.PrepareMorning(), Is.True);
            Assert.That(state.day, Is.EqualTo(2));
        }

        [Test]
        public void SaveRoundTrip_ReopensMorningWithoutReprocessing_ReproCaseOne()
        {
            var state = Morning(7);
            state.today.schedule = new[] { CustomerSpawner.Sample(BalanceConfig.Customer(CustomerKind.Worker), new Random(7), 0, 12d) };
            state.today.omens = new[] { "fixture-omen" };
            state.today.breakdownPlan = new[] { "fixture-breakdown" };
            var prize = new PrizeState { uid = 101, defId = 2, line = PrizeLine.Keyring, slotId = 1,
                localPos = new SavedPosition { x = 0.1456f, y = 0.93f, z = -0.2041f },
                localRot = new SavedRotation { w = 1f } };
            state.machines[0].prizes.Add(prize);
            var tree = new SaveTree(_root, 1);
            string id = tree.SaveMorning(Morning(), null).nodeId;
            for (int day = 2; day <= 6; day++) id = tree.SaveMorning(Morning(day), id).nodeId;
            var entry = tree.SaveMorning(state, id);

            var reopened = new SaveTree(_root, 1);
            Assert.That(reopened.TryRead(entry.nodeId, out var first, out _), Is.True);
            Assert.That(reopened.TryRead(entry.nodeId, out var second, out _), Is.True);
            Assert.That(new DayCycle(first).PrepareMorning(), Is.False);
            Assert.That(first.money, Is.EqualTo(state.money));
            Assert.That(first.debtPrincipal, Is.EqualTo(state.debtPrincipal));
            Assert.That(first.machines[0].prizes[0].localPos, Is.EqualTo(prize.localPos));
            Assert.That(first.machines[0].prizes[0].localRot, Is.EqualTo(prize.localRot));
            Assert.That(first.today.weather, Is.EqualTo(second.today.weather).And.EqualTo(state.today.weather));
            Assert.That(first.today.events, Is.EqualTo(second.today.events).And.EqualTo(state.today.events));
            Assert.That(first.today.schedule, Is.EqualTo(second.today.schedule).And.EqualTo(state.today.schedule));
            Assert.That(first.today.omens, Is.EqualTo(second.today.omens).And.EqualTo(state.today.omens));
            Assert.That(first.today.breakdownPlan, Is.EqualTo(second.today.breakdownPlan).And.EqualTo(state.today.breakdownPlan));
            Assert.That(reopened.Nodes.Count, Is.EqualTo(7));
        }

        [Test]
        public void ForkOnNewChild_LeavesOriginalBranchAndOpeningAlone()
        {
            var tree = new SaveTree(_root, 1);
            var first = tree.SaveMorning(Morning(), null);
            var original = tree.SaveMorning(Morning(2), first.nodeId);
            Assert.That(tree.TryRead(first.nodeId, out _, out _), Is.True);
            tree.MarkPlayed(first.nodeId);
            Assert.That(tree.Nodes.Count, Is.EqualTo(2));
            var fork = tree.SaveMorning(Morning(2), first.nodeId);
            Assert.That(fork.parentId, Is.EqualTo(first.nodeId));
            Assert.That(fork.branchId, Is.Not.EqualTo(original.branchId));
            var reopened = new SaveTree(_root, 1);
            Assert.That(reopened.Nodes.Select(entry => entry.nodeId),
                Is.EquivalentTo(new[] { first.nodeId, original.nodeId, fork.nodeId }));
            Assert.That(reopened.LastPlayedNodeId, Is.EqualTo(fork.nodeId));
        }

        [Test]
        public void DaySeed_AdditionalMachineCannotShiftWeatherEventsOrOtherKeys_ReproCaseFour()
        {
            var left = GameState.NewGame(62);
            var right = GameState.NewGame(62);
            right.machines = right.machines.Append(new MachineState { id = 100, price = 500 }).ToArray();
            var a = new DayCycle(left);
            var b = new DayCycle(right);
            a.PrepareMorning();
            b.PrepareMorning();
            uint key = DaySeed.Key(62, 1, "breakdown", 0);
            DaySeed.Key(62, 1, "breakdown", 100);
            Assert.That(DaySeed.Key(62, 1, "breakdown", 0), Is.EqualTo(key));
            Assert.That(DaySeed.Key(62, 1, "breakdown", 100), Is.Not.EqualTo(key));
            Assert.That(DaySeed.Key(62, 1, "weather"), Is.Not.EqualTo(key));
            a.MakeMorningPlan();
            b.MakeMorningPlan();
            Assert.That(left.today.weather, Is.EqualTo(right.today.weather));
            Assert.That(left.today.events, Is.EqualTo(right.today.events));
        }

        [TestCase("temporary")]
        [TestCase("orphan")]
        [TestCase("missing")]
        [TestCase("bad-index")]
        [TestCase("bad-node")]
        public void SaveRecovery_Section8_5(string scenario)
        {
            var tree = new SaveTree(_root, 1);
            var one = tree.SaveMorning(Morning(), null);
            var two = tree.SaveMorning(Morning(2), one.nodeId);
            var three = tree.SaveMorning(Morning(3), two.nodeId);
            string directory = Path.Combine(_root, "slot1");
            string nodeTwo = Path.Combine(directory, $"node_{two.nodeId}.json");
            string index = Path.Combine(directory, "tree.json");
            string temp = Path.Combine(directory, "tree.json.tmp");
            string tempNode = Path.Combine(directory, $"node_{Guid.NewGuid():N}.tmp");
            string orphan = Path.Combine(directory, $"node_{Guid.NewGuid():N}.json");
            switch (scenario)
            {
                case "temporary":
                    File.WriteAllText(temp, "interrupted");
                    File.WriteAllText(tempNode, "interrupted");
                    break;
                case "orphan":
                    File.Copy(nodeTwo, orphan);
                    break;
                case "missing":
                    tree.MarkPlayed(two.nodeId);
                    File.Delete(nodeTwo);
                    break;
                case "bad-index":
                    File.WriteAllText(index, "broken");
                    break;
                case "bad-node":
                    File.WriteAllText(nodeTwo, "broken");
                    break;
            }

            var recovered = new SaveTree(_root, 1);
            if (scenario == "missing")
            {
                Assert.That(recovered.Nodes.Count, Is.EqualTo(2));
                Assert.That(recovered.Find(three.nodeId).parentId, Is.EqualTo(one.nodeId));
                Assert.That(recovered.LastPlayedNodeId, Is.EqualTo(one.nodeId));
            }
            else
            {
                Assert.That(recovered.Nodes.Count, Is.EqualTo(3));
                Assert.That(recovered.LastPlayedNodeId, Is.EqualTo(three.nodeId));
                Assert.That(recovered.Find(three.nodeId).parentId, Is.EqualTo(two.nodeId));
            }
            Assert.That(File.Exists(temp), Is.False);
            Assert.That(File.Exists(tempNode), Is.False);
            Assert.That(File.Exists(orphan), Is.False);
            if (scenario == "bad-node")
            {
                Assert.That(recovered.TryRead(two.nodeId, out _, out var fallback), Is.False);
                Assert.That(fallback.nodeId, Is.EqualTo(one.nodeId));
                Assert.That(recovered.LastPlayedNodeId, Is.EqualTo(three.nodeId));
            }
        }

        [Test]
        public void SaveRecovery_NoCommittedIndex_DiscardsInterruptedFirstSave()
        {
            var tree = new SaveTree(_root, 1);
            var first = tree.SaveMorning(Morning(), null);
            string directory = Path.Combine(_root, "slot1");
            File.Delete(Path.Combine(directory, "tree.json"));
            var recovered = new SaveTree(_root, 1);
            Assert.That(recovered.Nodes, Is.Empty);
            Assert.That(File.Exists(Path.Combine(directory, $"node_{first.nodeId}.json")), Is.False);
        }

        [Test]
        public void Prune_RemovesLeavesAndPreservesSharedAncestors()
        {
            var tree = new SaveTree(_root, 1);
            var first = tree.SaveMorning(Morning(), null);
            var original = tree.SaveMorning(Morning(2), first.nodeId);
            var fork = tree.SaveMorning(Morning(2), first.nodeId);
            Assert.That(tree.PruneOldestBranch(fork.nodeId), Is.True);
            Assert.That(tree.Find(original.nodeId), Is.Null);
            Assert.That(tree.Find(first.nodeId), Is.Not.Null);
            Assert.That(tree.Find(fork.nodeId), Is.Not.Null);
            Assert.That(new SaveTree(_root, 1).Nodes.Count, Is.EqualTo(2));
        }

        [Test]
        public void Overwrite_ReplacesSlotOnlyAtFirstMorningCommit()
        {
            var tree = new SaveTree(_root, 1);
            var first = tree.SaveMorning(Morning(), null);
            var originalSecond = tree.SaveMorning(Morning(2), first.nodeId);
            Assert.That(new SaveTree(_root, 1).LastPlayedNodeId, Is.EqualTo(originalSecond.nodeId));
            var replacement = tree.SaveMorning(Morning(seed: 23), null, replaceSlot: true);
            var reopened = new SaveTree(_root, 1);
            Assert.That(reopened.Nodes.Count, Is.EqualTo(1));
            Assert.That(reopened.LastPlayedNodeId, Is.EqualTo(replacement.nodeId));
            Assert.That(reopened.TryRead(replacement.nodeId, out var state, out _), Is.True);
            Assert.That(state.slotSeed, Is.EqualTo(23));
        }

        [TestCase(205000, 0, 0, 1900000)]
        [TestCase(204999, 1, 1, 1900001)]
        [TestCase(0, 205000, 1, 2000000)]
        public void Payment_7thMorning_Boundaries(int money, int overdue, int count, int debt)
        {
            var cycle = BeforeNextMorning(6);
            var state = cycle.State;
            state.money = money;
            Assert.That(cycle.PrepareMorning(), Is.True);
            Assert.That(cycle.PrepareMorning(), Is.False);
            Assert.That(state.money, Is.Zero);
            Assert.That(state.overdue, Is.EqualTo(overdue));
            Assert.That(state.overdueCount, Is.EqualTo(count));
            Assert.That(state.debtPrincipal, Is.EqualTo(debt));
        }

        [Test]
        public void Payment_ArrearsRecovery_PrepaidPriority_And_SecondMissEnds()
        {
            var state = GameState.NewGame(1);
            state.money = 204999;
            DayCycle.PayDue(state);
            state.money = 205001;
            DayCycle.PayDue(state);
            Assert.That(state.overdueCount, Is.Zero);
            Assert.That(state.overdue, Is.Zero);
            Assert.That(state.money, Is.Zero);
            state.money = 155000;
            state.prepaid = 50000;
            DayCycle.PayDue(state);
            Assert.That(state.money + state.prepaid + state.overdueCount, Is.Zero);
            state.prepaid = 205010;
            DayCycle.PayDue(state);
            Assert.That(state.prepaid, Is.EqualTo(10));

            var cycle = BeforeNextMorning(13);
            cycle.State.money = 0;
            cycle.State.overdueCount = 1;
            Assert.That(cycle.PrepareMorning(), Is.False);
            Assert.That(cycle.Phase, Is.EqualTo(DayPhase.Ending));
            Assert.That(cycle.State.shutdownDay, Is.EqualTo(14));
            Assert.That(cycle.State.morningProcessedDay, Is.EqualTo(13));
        }

        static DayCycle BeforeNextMorning(int day)
        {
            var cycle = new DayCycle(Morning(day));
            cycle.EnterMorning();
            cycle.Open();
            cycle.Tick(BalanceConfig.OpenSeconds);
            cycle.SettleClosing(true);
            cycle.ConfirmClosing();
            cycle.FinishQuietNight();
            cycle.NextMorning();
            return cycle;
        }

        [TestCase(1, 500, 500, 0)]
        [TestCase(2, 500, 0, 500)]
        [TestCase(2, 1000, 0, 0)]
        public void CoinSettlement_OneBill_PricePocketAndMachineCredit(int coins, int price, int pocket, int credit)
        {
            var state = Morning();
            var cycle = new DayCycle(state);
            cycle.EnterMorning();
            cycle.Open();
            var machine = state.machines[0];
            machine.price = price;
            Assert.That(cycle.Economy.TryExchange(), Is.True);
            Assert.That(cycle.Economy.PocketCoins, Is.EqualTo(2));
            for (int i = 0; i < coins; i++) Assert.That(cycle.Economy.TryInsertCoin(machine), Is.True);
            Assert.That(cycle.Economy.TryStartPaidRound(machine), Is.True);
            Assert.That(cycle.Economy.TryStartPaidRound(new MachineState { price = price }), Is.False);
            cycle.Tick(600);
            cycle.SettleClosing(true);
            AssertLedger(cycle, 1000, price, pocket, credit);
            Assert.That(state.money, Is.EqualTo(301000));
            Assert.That(state.coins.sack, Is.EqualTo(200 + coins));
            Assert.That(machine.creditWon + machine.coinBox, Is.Zero);
        }

        [Test]
        public void CoinSettlement_2000Won_SecondVisitorUsesPreviousCredit()
        {
            var state = Morning();
            var cycle = new DayCycle(state);
            cycle.EnterMorning();
            cycle.Open();
            var machine = state.machines[0];
            machine.price = 2000;
            Assert.That(cycle.Economy.TryExchange() && cycle.Economy.TryExchange(), Is.True);
            for (int i = 0; i < 3; i++) Assert.That(cycle.Economy.TryInsertCoin(machine), Is.True);
            Assert.That(cycle.Economy.TryStartPaidRound(machine), Is.False);
            cycle.Economy.Leave();
            Assert.That(cycle.Economy.TryExchange(), Is.True);
            Assert.That(cycle.Economy.TryInsertCoin(machine), Is.True);
            Assert.That(cycle.Economy.TryStartPaidRound(machine), Is.True);
            cycle.Tick(600);
            cycle.SettleClosing(true);
            AssertLedger(cycle, 3000, 2000, 1000, 0);
            Assert.That(state.money, Is.EqualTo(303000));
        }

        [Test]
        public void CoinSettlement_RefusesOneCoin_ManualCollectionBeforeElectricity()
        {
            var state = Morning();
            var cycle = new DayCycle(state);
            cycle.EnterMorning();
            state.money = 0;
            state.coins.hopper = 1;
            Assert.That(cycle.Economy.TryExchange(), Is.False);
            Assert.That(state.changerCash + cycle.Economy.PocketCoins, Is.Zero);
            Assert.That(state.coins.hopper, Is.EqualTo(1));
            state.coins.hopper = 2;
            Assert.That(cycle.Economy.TryExchange(), Is.True);
            cycle.Open();
            cycle.Tick(600);
            cycle.SettleClosing(false);
            Assert.That(state.money, Is.Zero);
            Assert.That(state.changerCash, Is.EqualTo(1000));
            cycle.Economy.CollectCash();
            Assert.That(state.money, Is.EqualTo(1000));
            cycle.ConfirmClosing();
            Assert.That(state.money, Is.Zero);
            Assert.That(state.unpaid, Is.EqualTo(7000));
        }

        static void AssertLedger(DayCycle cycle, int bills, int revenue, int pocket, int credit)
        {
            Assert.That(cycle.Ledger.billIncome, Is.EqualTo(bills));
            Assert.That(cycle.Ledger.Revenue, Is.EqualTo(revenue));
            Assert.That(cycle.Ledger.unusedPocket, Is.EqualTo(pocket));
            Assert.That(cycle.Ledger.unusedMachine, Is.EqualTo(credit));
            Assert.That(cycle.Ledger.IsBalanced, Is.True);
        }
    }
}
