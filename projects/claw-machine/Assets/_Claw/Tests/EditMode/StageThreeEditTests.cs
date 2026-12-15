using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Claw.Tests
{
    public sealed class StageThreeEditTests
    {
        [Test]
        public void AwarenessWinsTheFrameAndKeepsTheFirstFailure()
        {
            var (rules, night, tools) = Night(0);
            SpendFirstTwoAttempts(rules);
            Assert.That(rules.TryStartRound(0), Is.True);
            Assert.That(rules.EvaluateFrame(1f, new[] { "coin_child" }, new[] { Finished(0) }, true), Is.EqualTo(NightAction.Failed));
            Assert.That(night.nightFailed, Is.EqualTo(NightFailure.AwarenessFull));
            Assert.That(night.roster[0].status, Is.EqualTo(GhostStatus.Escaped));
            Assert.That(rules.ConfirmSeal(), Is.EqualTo(NightAction.Failed));
            Assert.That(rules.EvaluateFrame(giveUp: true), Is.EqualTo(NightAction.Failed));
            Assert.That(night.nightFailed, Is.EqualTo(NightFailure.AwarenessFull));
            Assert.That(tools.talisman, Is.Zero);
        }

        [TestCase(0, NightAction.Failed)]
        [TestCase(1, NightAction.SealPrompt)]
        public void ExitTakesPriorityOnLastRound(int talismans, NightAction expected)
        {
            var (rules, night, tools) = Night(talismans);
            SpendFirstTwoAttempts(rules);
            rules.TryStartRound(0);
            Assert.That(rules.EvaluateFrame(exits: new[] { "coin_child" }, rounds: new[] { Finished(0) }, giveUp: true),
                Is.EqualTo(expected));
            if (talismans == 0)
            {
                Assert.That(night.nightFailed, Is.EqualTo(NightFailure.NoTalisman));
                Assert.That(night.roster[0].status, Is.EqualTo(GhostStatus.Escaped));
                Assert.That(rules.EvaluateFrame(), Is.EqualTo(NightAction.Failed));
            }
            else
            {
                Assert.That(rules.ConfirmSeal(), Is.EqualTo(NightAction.ExitReady));
                Assert.That(night.nightFailed, Is.Null);
                Assert.That(night.roster[0].status, Is.EqualTo(GhostStatus.Sealed));
                Assert.That(rules.EvaluateFrame(giveUp: true), Is.EqualTo(NightAction.ExitReady));
            }
            Assert.That(tools.talisman, Is.Zero);
        }

        [Test]
        public void AnExhaustedRoundEndsOnlyAfterIdleAndSleepOrTimeout()
        {
            var (rules, night, _) = Night(1);
            SpendFirstTwoAttempts(rules);
            Assert.That(rules.TryStartRound(0), Is.True);
            Assert.That(rules.TryStartRound(0), Is.False);
            Assert.That(rules.EvaluateFrame(rounds: new[] { new NightRoundProgress { machineId = 0, allPrizesSleeping = true } }),
                Is.EqualTo(NightAction.Continue));
            Assert.That(rules.EvaluateFrame(rounds: new[] { new NightRoundProgress { machineId = 0, idle = true, idleSeconds = 7.99f } }),
                Is.EqualTo(NightAction.Continue));
            Assert.That(rules.EvaluateFrame(rounds: new[] { new NightRoundProgress { machineId = 0, idle = true, idleSeconds = 8f } },
                giveUp: true), Is.EqualTo(NightAction.Failed));
            Assert.That(night.nightFailed, Is.EqualTo(NightFailure.NoAttempts));
        }

        [Test]
        public void MultipleExitsQueueAndOnlyUnsealedGhostsEscape()
        {
            var (rules, night, tools) = Night(1, true);
            Assert.That(rules.EvaluateFrame(exits: new[] { "coin_child", "coin_child", "maiden" }), Is.EqualTo(NightAction.SealPrompt));
            Assert.That(rules.GhostToSeal, Is.EqualTo("coin_child"));
            Assert.That(rules.ConfirmSeal(), Is.EqualTo(NightAction.Failed));
            Assert.That(night.nightFailed, Is.EqualTo(NightFailure.NoTalisman));
            Assert.That(night.roster.Select(ghost => ghost.status), Is.EqualTo(new[] { GhostStatus.Sealed, GhostStatus.Escaped }));
            Assert.That(tools.talisman, Is.Zero);
        }

        [Test]
        public void EachMachineTracksItsOwnNightAttempts()
        {
            var (rules, night, _) = Night(1, true);
            Assert.That(rules.TryStartRound(1), Is.True);
            SpendFirstTwoAttempts(rules);
            Assert.That(rules.TryStartRound(0), Is.True);
            Assert.That(rules.EvaluateFrame(rounds: new[] { Finished(1) }), Is.EqualTo(NightAction.Continue));
            Assert.That(night.roster.Select(ghost => ghost.remainingAttempts), Is.EqualTo(new[] { 0, 2 }));
            Assert.That(rules.EvaluateFrame(rounds: new[] { Finished(0) }), Is.EqualTo(NightAction.Failed));
            Assert.That(night.nightFailed, Is.EqualTo(NightFailure.NoAttempts));
        }

        [TestCase(9000, 2000, 0)]
        [TestCase(12000, 0, 1000)]
        public void FailureAppliesOnceAndNextClosingChargesNetRevenue(int wallet, int unpaid, int remaining)
        {
            var cycle = Morning(3);
            Settle(cycle);
            Assert.That(cycle.ConfirmClosing(), Is.True);
            Assert.That(cycle.FinishQuietNight(), Is.False);
            Assert.That(cycle.EvaluateNightFrame(giveUp: true), Is.EqualTo(NightAction.Failed));
            Assert.That(cycle.Result.failReason, Is.EqualTo("포기했어요"));
            Assert.That(cycle.State.ghosts.Single().strength, Is.Zero);
            Assert.That(cycle.State.machines.SelectMany(machine => machine.prizes).All(prize => prize.possessedBy == null), Is.True);
            Assert.That(cycle.NextMorning(), Is.True);
            Assert.That(cycle.PrepareMorning(), Is.True);
            Assert.That(cycle.State.ghosts.Single().strength, Is.EqualTo(1));
            Assert.That(cycle.State.rumor, Is.EqualTo(8f - BalanceConfig.RumorRecovery));
            Assert.That(cycle.State.pendingPenaltyRate, Is.EqualTo(0.3f));
            Assert.That(cycle.PrepareMorning(), Is.False);
            Assert.That(new DayCycle(cycle.State).PrepareMorning(), Is.False);
            Assert.That(cycle.State.ghosts.Single().strength, Is.EqualTo(1));
            cycle.MakeMorningPlan();
            Assert.That(cycle.State.today.ghostIncident.ghostId, Is.EqualTo("coin_child"));
            Assert.That(cycle.EnterMorning(), Is.True);

            cycle.Ledger.ForMachine(0).revenue = 11001;
            cycle.Ledger.refunds = 1000;
            cycle.State.money = wallet;
            Settle(cycle);
            Assert.That(cycle.Ledger.electricity, Is.EqualTo(8000));
            Assert.That(cycle.Ledger.nightPenalty, Is.EqualTo(3000));
            Assert.That(cycle.ConfirmClosing(), Is.True);
            Assert.That(cycle.State.money, Is.EqualTo(remaining));
            Assert.That(cycle.State.unpaid, Is.EqualTo(unpaid));
            Assert.That(cycle.Ledger.unpaidNightPenalty, Is.EqualTo(unpaid));
            Assert.That(cycle.State.pendingPenaltyRate, Is.Zero);
            Assert.That(Ledger.Read(cycle, 0, 1).nightPenalty, Is.EqualTo(3000));
            cycle.EvaluateNightFrame(giveUp: true);
            Assert.That(cycle.Result.nightPenalty, Is.EqualTo(3000));
            Assert.That(cycle.Result.unpaidNightPenalty, Is.EqualTo(unpaid));
            Assert.That(cycle.Result.profit, Is.EqualTo(-999));
        }

        [TestCase(2, 5000, false)]
        [TestCase(3, 4999, false)]
        [TestCase(3, 5000, true)]
        public void MorningTalismanPurchaseChecksDayAndWallet(int day, int wallet, bool allowed)
        {
            var cycle = Morning(day);
            cycle.State.money = wallet;
            Assert.That(cycle.TryBuyTalisman(), Is.EqualTo(allowed));
            Assert.That(cycle.State.money, Is.EqualTo(allowed ? 0 : wallet));
            Assert.That(cycle.State.tools.talisman, Is.EqualTo(allowed ? 6 : 5));
            Assert.That(cycle.Ledger.talismanCost, Is.EqualTo(allowed ? 5000 : 0));
        }

        [Test]
        public void ClosingWarningTracksPurchasesAndStopsAtConfirmation()
        {
            var cycle = Morning(3);
            cycle.State.tools.talisman = 0;
            Assert.That(cycle.Open(), Is.True);
            Assert.That(cycle.TryBuyTalisman(), Is.True);
            cycle.Tick(BalanceConfig.OpenSeconds);
            Assert.That(cycle.TryBuyTalisman(), Is.False);
            Assert.That(cycle.SettleClosing(true), Is.True);
            cycle.State.tools.talisman = 0;
            Assert.That(cycle.ClosingTalismanWarning, Is.EqualTo(TalismanWarning.Red));
            Assert.That(cycle.TryBuyTalisman(), Is.True);
            Assert.That(cycle.ClosingTalismanWarning, Is.EqualTo(TalismanWarning.Yellow));
            Assert.That(cycle.TryBuyTalisman(), Is.True);
            Assert.That(cycle.ClosingTalismanWarning, Is.EqualTo(TalismanWarning.None));
            Assert.That(cycle.Ledger.talismanCost, Is.EqualTo(15000));
            Assert.That(cycle.ConfirmClosing(), Is.True);
            Assert.That(cycle.TryBuyTalisman(), Is.False);
            Assert.That(cycle.State.machines.SelectMany(machine => machine.prizes).Count(prize => prize.possessedBy == "coin_child"), Is.EqualTo(1));
            Assert.That(cycle.EvaluateNightFrame(exits: new[] { "coin_child" }), Is.EqualTo(NightAction.SealPrompt));
            Assert.That(cycle.SealNightPrize(), Is.EqualTo(NightAction.ExitReady));
            Assert.That(cycle.FinishNightAtDoor(), Is.True);
            Assert.That(cycle.Result.nightResult, Is.EqualTo("성공"));
        }

        [TestCase(1, 2)]
        [TestCase(2, 3)]
        [TestCase(3, 4)]
        public void RosterDeduplicatesAndQueuesAboveActLimit(int act, int limit)
        {
            var state = Shop(3);
            state.act = act;
            var story = BuiltInGhosts.CoinChild();
            var oldest = new GhostData { id = "oldest" };
            var another = new GhostData { id = "another" };
            var later = new GhostData { id = "later" };
            var last = new GhostData { id = "last" };
            var script = new DayScript(new[] { new StoryNight { day = 3, ghost = story, preferredMachineId = 3 } },
                oldest, another, later, last);
            state.today.storyGhosts = new[] { story.id, story.id };
            state.ghosts.AddRange(new[] { Missed(later.id, 2, 4), Missed(story.id, 1, 2),
                Missed(oldest.id, 1, 0), Missed(another.id, 2, 1), Missed(last.id, 3, 5) });
            var roster = GhostDirector.Plan(state, script).roster;
            Assert.That(roster.Select(ghost => ghost.ghostId), Is.EqualTo(new[] { story.id, oldest.id, later.id, another.id, last.id }));
            Assert.That(roster.Take(limit).Select(ghost => ghost.machineId), Is.All.Not.Null);
            Assert.That(roster.Take(limit).Select(ghost => ghost.machineId).Distinct().Count(), Is.EqualTo(limit));
            Assert.That(roster.Skip(limit).Select(ghost => ghost.status), Is.All.EqualTo(GhostStatus.Waiting));
            Assert.That(roster[0].machineId, Is.EqualTo(3));
            Assert.That(roster[1].machineId, Is.EqualTo(0));
        }

        [Test]
        public void UnavailableMachinesCauseWanderingAndZeroActiveIsQuiet()
        {
            var state = Shop(3);
            state.machines[0].powerOff = true;
            state.machines[1].broken = true;
            state.machines[2].prizes.Clear();
            state.machines[3].defId = "stacker";
            state.machines[4].defId = "yut";
            state.machines[5].defId = "push";
            state.machines[5].broken = true;
            Assert.That(state.machines.Count(GhostDirector.CanPossess), Is.Zero);
            var cycle = new DayCycle(state);
            cycle.MakeMorningPlan();
            cycle.EnterMorning();
            Settle(cycle);
            Assert.That(cycle.State.night.roster.Single().status, Is.EqualTo(GhostStatus.Wandering));
            Assert.That(cycle.ClosingTalismanWarning, Is.EqualTo(TalismanWarning.None));
            Assert.That(cycle.ConfirmClosing(), Is.True);
            Assert.That(cycle.EvaluateNightFrame(1f, giveUp: true), Is.EqualTo(NightAction.ExitReady));
            Assert.That(cycle.FinishQuietNight(), Is.True);
            Assert.That(cycle.State.ghosts.Single().status, Is.EqualTo(GhostStatus.Wandering));

            state.machines[5].broken = false;
            Assert.That(cycle.NextMorning(), Is.True);
            Assert.That(cycle.PrepareMorning(), Is.True);
            cycle.MakeMorningPlan();
            cycle.EnterMorning();
            Settle(cycle);
            Assert.That(state.night.roster.Single().machineId, Is.EqualTo(5));
        }

        [Test]
        public void LatePrizeExitLeavesTheGhostWanderingAndClosingStillCommitsOnce()
        {
            var cycle = Morning(3);
            Settle(cycle);
            var ghost = cycle.State.night.roster.Single();
            cycle.State.machines.Single(machine => machine.id == ghost.machineId).prizes.Clear();
            Assert.That(cycle.ConfirmClosing(), Is.True);
            Assert.That(ghost.status, Is.EqualTo(GhostStatus.Wandering));
            Assert.That(cycle.ConfirmClosing(), Is.False);
            Assert.That(cycle.State.ledger, Has.Count.EqualTo(1));
            Assert.That(cycle.FinishQuietNight(), Is.True);
        }

        [Test]
        public void DefinitionsDriveRosterAndAwarenessWithoutAssets()
        {
            var definition = BuiltInGhosts.Maiden();
            var cycle = Morning(3, DayScript.MainStory(definition));
            Settle(cycle);
            Assert.That(cycle.State.night.roster.Single().ghostId, Is.EqualTo("maiden"));
            Assert.That(definition.resistances.Single(r => r.kind == ResistanceKind.Pull).durationMultiplier, Is.EqualTo(1.6f));
            var child = BuiltInGhosts.CoinChild();
            Assert.That(child.resistances.Single(r => r.kind == ResistanceKind.Dodge).usesPerRound, Is.EqualTo(2));
            Assert.That(child.resistances.Any(r => r.kind == ResistanceKind.Pull), Is.False);
            Assert.That(VoiceLines.TryGetSubtitle(child.dialogueIds.Single(), out var subtitle), Is.True);
            Assert.That(subtitle, Is.EqualTo("하나, 둘… 하나가 모자라."));

            var (_, night, _) = Night(1, true);
            child.awarenessMultiplier = 0.5f;
            definition.awarenessMultiplier = 1.1f;
            var script = new DayScript(Array.Empty<StoryNight>(), child, definition);
            var states = new[] { new GhostState { ghostId = "coin_child", strength = 3 },
                new GhostState { ghostId = "maiden", strength = 2 } };
            Assert.That(NightRules.AwarenessRise(night, script, states, Array.Empty<string>()), Is.EqualTo(0.11f));
            Assert.That(NightRules.AwarenessRise(night, script, states, new[] { "maiden", "coin_child" }),
                Is.EqualTo(0.11f * 1.6f * 1.1f * 1.1f * 1.1f).Within(0.000001f));
            night.roster[1].status = GhostStatus.Wandering;
            Assert.That(NightRules.AwarenessRise(night, script, states, new[] { "maiden", "coin_child" }),
                Is.EqualTo(0.11f * 1.6f * 0.5f * 1.1f * 1.1f * 1.1f).Within(0.000001f));
            Assert.That(NightRules.ResistanceMultiplier(9), Is.EqualTo(1.728f).Within(0.000001f));
        }

        [Test]
        public void OnlyUnsealedStoryGhostGetsMorningAndClosingOmens()
        {
            var cycle = Morning(3);
            Assert.That(cycle.State.today.storyGhosts, Is.EqualTo(new[] { "coin_child" }));
            Assert.That(cycle.State.today.morningReviewOmen.text, Is.EqualTo("아이 혼자 있던데 부모님은?"));
            Assert.That(cycle.State.today.closingOmen.text, Is.EqualTo("동전이 하나 남았어요"));

            var sealedState = Shop(3);
            sealedState.ghosts.Add(new GhostState { ghostId = "coin_child", status = GhostStatus.Sealed });
            new DayCycle(sealedState).MakeMorningPlan();
            Assert.That(sealedState.today.storyGhosts, Is.Empty);
            Assert.That(sealedState.today.omens, Is.Empty);

            var ghost = BuiltInGhosts.CoinChild();
            var forced = new GhostOmen { id = "forced", channel = OmenChannel.MorningReview, text = "강제 리뷰" };
            ghost.omens = ghost.omens.Append(forced).ToArray();
            var entry = new StoryNight { day = 3, ghost = ghost, forcedOmenIds = new[] { forced.id } };
            Assert.That(Morning(3, new DayScript(new[] { entry })).State.today.morningReviewOmen.id, Is.EqualTo(forced.id));

            var omenOnly = new StoryNight { day = 2, forcedOmenIds = new[] { forced.id } };
            var earlier = Morning(2, new DayScript(new[] { omenOnly, entry }));
            Assert.That(earlier.State.today.storyGhosts, Is.Empty);
            Assert.That(earlier.State.today.morningReviewOmen.id, Is.EqualTo(forced.id));
        }

        [Test]
        public void MorningNodeRoundTripsPlansAndOmitsPossession()
        {
            WithTree((tree, root) =>
            {
                var first = tree.SaveMorning(Shop(1), null);
                var second = tree.SaveMorning(Shop(2), first.nodeId);
                var state = Shop(3);
                state.ghosts.Add(Missed("coin_child", 2, 0));
                state.ghosts[0].strength = 2;
                state.night.roster = new[] { new NightGhost { ghostId = "coin_child", status = GhostStatus.Escaped, machineId = 0 } };
                state.night.nightFailed = NightFailure.GaveUp;
                state.pendingPenaltyRate = 0.3f;
                state.tools.talisman = 0;
                state.machines[0].prizes[0].possessedBy = "coin_child";
                new DayCycle(state).MakeMorningPlan();
                string id = tree.SaveMorning(state, second.nodeId).nodeId;

                Assert.That(tree.TryRead(id, out var left, out _), Is.True);
                Assert.That(tree.TryRead(id, out var right, out _), Is.True);
                Assert.That(new DayCycle(left).PrepareMorning(), Is.False);
                Assert.That(left.today.omens, Is.EqualTo(right.today.omens));
                Assert.That(left.today.morningReviewOmen.text, Is.EqualTo(right.today.morningReviewOmen.text));
                Assert.That(left.today.closingOmen.text, Is.EqualTo(right.today.closingOmen.text));
                Assert.That(left.today.ghostIncident.ghostId, Is.EqualTo("coin_child"));
                Assert.That(left.today.ghostIncident.machineId, Is.EqualTo(right.today.ghostIncident.machineId));
                Assert.That(left.today.ghostIncident.customerOrder, Is.EqualTo(right.today.ghostIncident.customerOrder));
                Assert.That(left.today.ghostIncident.earliestHour, Is.EqualTo(right.today.ghostIncident.earliestHour));
                Assert.That(left.today.ghostIncident.machineId, Is.Not.Null);
                Assert.That(left.today.ghostIncident.customerOrder, Is.Not.Null);
                Assert.That(left.tools.talisman, Is.Zero);
                Assert.That(left.ghosts.Single().strength, Is.EqualTo(2));
                Assert.That(left.pendingPenaltyRate, Is.EqualTo(0.3f));
                Assert.That(left.night.nightFailed, Is.EqualTo(NightFailure.GaveUp));
                Assert.That(left.night.roster.Single().machineId, Is.EqualTo(0));
                Assert.That(left.machines[0].prizes[0].possessedBy, Is.Null);
                Assert.That(File.ReadAllText(NodePath(root, id)), Does.Not.Contain("possessedBy"));
            });
        }

        [TestCase(1)]
        [TestCase(2)]
        public void LegacyNodesWithoutNewFieldsGetStartingToolsAndEmptyRoster(int version)
        {
            WithTree((tree, root) =>
            {
                var state = Shop(1);
                new DayCycle(state).MakeMorningPlan();
                var originalSchedule = state.today.schedule;
                string id = tree.SaveMorning(state, null).nodeId;
                string path = NodePath(root, id);
                string json = File.ReadAllText(path)
                    .Replace($"\"version\":{BalanceConfig.SaveVersion}", $"\"version\":{version}");
                json = Regex.Replace(json, "\"(tools|ghosts|night|pendingPenaltyRate|closingOmen|morningReviewOmen|ghostIncident)\":"
                    + "(\\{[^{}]*\\}|\\[\\]|null|0),?", "");
                json = Regex.Replace(json, ",(?=})", "");
                if (version == 1)
                    json = Regex.Replace(json, "\"schedule\":\\[.*?\\]", "\"schedule\":[\"12:00\"]");
                File.WriteAllText(path, json);

                Assert.That(new SaveTree(root, 1).TryRead(id, out var restored, out _), Is.True);
                Assert.That(restored.version, Is.EqualTo(BalanceConfig.SaveVersion));
                Assert.That(restored.tools.talisman, Is.EqualTo(5));
                Assert.That(restored.ghosts, Is.Empty);
                Assert.That(restored.night.roster, Is.Empty);
                Assert.That(restored.today.omens, Is.Empty);
                Assert.That(restored.today.ghostIncident, Is.Null);
                Assert.That(restored.today.schedule, Is.EqualTo(originalSchedule));
            });
        }

        static (NightRules, NightState, ToolStock) Night(int talismans, bool two = false)
        {
            var first = new NightGhost { ghostId = "coin_child", status = GhostStatus.Active, machineId = 0, remainingAttempts = 3 };
            var second = new NightGhost { ghostId = "maiden", status = GhostStatus.Active, machineId = 1, remainingAttempts = 3 };
            var night = new NightState { roster = two ? new[] { first, second } : new[] { first } };
            var tools = new ToolStock { talisman = talismans };
            return (new NightRules(night, tools), night, tools);
        }

        static NightRoundProgress Finished(int machineId) =>
            new() { machineId = machineId, idle = true, allPrizesSleeping = true };

        static void SpendFirstTwoAttempts(NightRules rules)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                Assert.That(rules.TryStartRound(0), Is.True);
                Assert.That(rules.EvaluateFrame(rounds: new[] { Finished(0) }), Is.EqualTo(NightAction.Continue));
            }
        }

        static GhostState Missed(string id, int day, int machineId) =>
            new() { ghostId = id, firstMissedDay = day, status = GhostStatus.Escaped, machineId = machineId };

        static GameState Shop(int day)
        {
            var state = GameState.NewGame(42);
            state.day = state.morningProcessedDay = day;
            foreach (var machine in state.machines)
                machine.prizes.Add(new PrizeState { uid = machine.id, line = PrizeLine.Small });
            return state;
        }

        static DayCycle Morning(int day, DayScript script = null)
        {
            var cycle = new DayCycle(Shop(day), script);
            cycle.MakeMorningPlan();
            Assert.That(cycle.EnterMorning(), Is.True);
            return cycle;
        }

        static void Settle(DayCycle cycle)
        {
            Assert.That(cycle.Open(), Is.True);
            cycle.Tick(BalanceConfig.OpenSeconds);
            Assert.That(cycle.SettleClosing(true), Is.True);
        }

        static string NodePath(string root, string id) => Path.Combine(root, "slot1", $"node_{id}.json");

        static void WithTree(Action<SaveTree, string> test)
        {
            string root = Path.Combine(Path.GetTempPath(), "claw-stage3-" + Guid.NewGuid().ToString("N"));
            try { test(new SaveTree(root, 1), root); }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
    }
}
