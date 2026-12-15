using System;
using System.Collections.Generic;
using System.Linq;

namespace Claw
{
    public enum GhostStatus { Waiting, Active, Wandering, Sealed, Escaped }

    public sealed class GhostState
    {
        public string ghostId;
        public GhostKind kind;
        public GhostStatus status;
        public int strength;
        public int? machineId, firstMissedDay;
    }

    public sealed class NightGhost
    {
        public string ghostId;
        public GhostStatus status;
        public int? machineId;
        public int remainingAttempts;
    }

    public static class GhostDirector
    {
        public static bool CanPossess(MachineState machine) =>
            !machine.powerOff && !machine.broken && machine.prizes.Count > 0 &&
            (machine.defId is "crane" or "mini" or "push");

        internal static GhostState[] Candidates(GameState state, DayScript script, IEnumerable<string> storyIds)
        {
            var known = state.ghosts.ToDictionary(ghost => ghost.ghostId, StringComparer.Ordinal);
            var scheduled = storyIds.Concat(state.ghosts
                .Where(ghost => ghost.status is GhostStatus.Waiting or GhostStatus.Escaped or GhostStatus.Wandering)
                .OrderBy(ghost => ghost.firstMissedDay ?? int.MinValue)
                .Select(ghost => ghost.ghostId));

            return scheduled.Distinct(StringComparer.Ordinal)
                .Select(id => (id, definition: script.FindGhost(id)))
                .Where(entry => entry.definition != null && entry.definition.act <= state.act)
                .Select(entry => known.TryGetValue(entry.id, out var ghost) ? ghost :
                    new GhostState { ghostId = entry.id, kind = entry.definition.kind })
                .Where(ghost => ghost.status != GhostStatus.Sealed).ToArray();
        }

        public static NightState Plan(GameState state, DayScript script)
        {
            var machines = state.machines.Where(CanPossess)
                .OrderBy(machine => DaySeed.Fraction(state.slotSeed, state.day, "night-machine", machine.id))
                .ThenBy(machine => machine.id).ToList();
            int limit = BalanceConfig.NightActiveLimit(state.act);
            var roster = new List<NightGhost>();

            foreach (var ghost in Candidates(state, script, state.today.storyGhosts))
            {
                var slot = new NightGhost { ghostId = ghost.ghostId, status = GhostStatus.Waiting };
                if (roster.Count < limit)
                {
                    int? preferred = state.today.storyGhosts.Contains(ghost.ghostId) || !ghost.firstMissedDay.HasValue
                        ? script.PreferredMachine(ghost.ghostId, state.day)
                        : ghost.machineId;
                    var machine = machines.Find(candidate => candidate.id == preferred) ?? machines.FirstOrDefault();
                    slot.status = GhostStatus.Wandering;
                    if (machine != null)
                    {
                        slot.machineId = machine.id;
                        slot.remainingAttempts = BalanceConfig.NightAttemptsPerMachine;
                        slot.status = GhostStatus.Active;
                        machines.Remove(machine);
                    }
                }
                roster.Add(slot);
            }

            return new NightState { roster = roster.ToArray() };
        }

        internal static void ApplyRoster(GameState state, DayScript script)
        {
            foreach (var entry in state.night.roster)
            {
                var ghost = state.ghosts.Find(candidate => candidate.ghostId == entry.ghostId);
                if (ghost == null)
                {
                    ghost = new GhostState { ghostId = entry.ghostId, kind = script.FindGhost(entry.ghostId).kind };
                    state.ghosts.Add(ghost);
                }
                ghost.status = entry.status;
                if (entry.machineId.HasValue) ghost.machineId = entry.machineId;
                if (entry.status == GhostStatus.Escaped) ghost.firstMissedDay ??= state.day;
            }
        }
    }
}
