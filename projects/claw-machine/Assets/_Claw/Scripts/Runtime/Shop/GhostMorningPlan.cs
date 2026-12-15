using System;
using System.Linq;

namespace Claw
{
    public sealed class DayGhostIncident
    {
        public string ghostId;
        public int? machineId, customerOrder;
        public double earliestHour;
    }

    internal static class GhostMorningPlan
    {
        public static void Fill(GameState state, DayScript script)
        {
            var today = state.today;
            var entries = script.ForDay(state.day).ToArray();
            today.storyGhosts = entries.Where(story => story.ghost != null && story.ghost.act <= state.act &&
                !state.ghosts.Exists(ghost => ghost.ghostId == story.ghost.id && ghost.status == GhostStatus.Sealed))
                .Select(story => story.ghost.id).Distinct(StringComparer.Ordinal).ToArray();

            var candidates = GhostDirector.Candidates(state, script, today.storyGhosts);
            var omens = candidates.SelectMany(ghost => script.FindGhost(ghost.ghostId).omens).ToArray();
            var forced = script.ForcedOmens(state, entries.SelectMany(story => story.forcedOmenIds)).ToArray();
            today.morningReviewOmen = PickOmen(state, omens, forced, OmenChannel.MorningReview);
            today.closingOmen = PickOmen(state, omens, forced, OmenChannel.Closing);
            today.omens = new[] { today.morningReviewOmen, today.closingOmen }
                .Where(omen => omen != null).Select(omen => omen.id).ToArray();

            var missed = candidates.Where(ghost => ghost.firstMissedDay.HasValue)
                .OrderBy(ghost => ghost.ghostId, StringComparer.Ordinal).ToArray();
            if (missed.Length == 0) return;

            var random = DaySeed.Random(state.slotSeed, state.day, "day-ghost-incident", 0);
            var ghostId = missed[random.Next(missed.Length)].ghostId;
            var machines = state.machines.Where(GhostDirector.CanPossess).OrderBy(machine => machine.id).ToArray();
            var customers = today.schedule;
            CustomerPlan? customer = customers.Length == 0 ? null : customers[random.Next(customers.Length)];
            today.ghostIncident = new DayGhostIncident
            {
                ghostId = ghostId,
                machineId = machines.Length > 0 ? machines[random.Next(machines.Length)].id : null,
                customerOrder = customer?.arrivalOrder,
                earliestHour = customer?.arrivalHour ??
                    BalanceConfig.OpenHour + random.NextDouble() * (BalanceConfig.LastArrivalHour - BalanceConfig.OpenHour)
            };
        }

        static GhostOmen PickOmen(GameState state, GhostOmen[] omens, GhostOmen[] forced, OmenChannel channel)
        {
            var options = omens.Where(omen => omen.channel == channel).ToArray();
            var picked = Array.Find(forced, omen => omen.channel == channel);
            if (picked == null && options.Length > 0)
            {
                var random = DaySeed.Random(state.slotSeed, state.day, "ghost-omen", (int)channel);
                picked = options[random.Next(options.Length)];
            }

            return picked == null ? null : new GhostOmen { id = picked.id, channel = picked.channel, text = picked.text };
        }
    }
}
