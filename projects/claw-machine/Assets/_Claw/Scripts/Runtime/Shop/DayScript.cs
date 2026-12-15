using System;
using System.Collections.Generic;
using System.Linq;

namespace Claw
{
    public sealed class StoryNight
    {
        public int day;
        public GhostData ghost;
        public int? preferredMachineId;
        public string[] forcedOmenIds = Array.Empty<string>();
    }

    public sealed class DayScript
    {
        readonly StoryNight[] _nights;
        readonly Dictionary<string, GhostData> _ghosts;

        public DayScript(IEnumerable<StoryNight> nights, params GhostData[] otherGhosts)
        {
            _nights = nights.ToArray();
            _ghosts = otherGhosts.Concat(_nights.Where(night => night.ghost != null).Select(night => night.ghost))
                .GroupBy(ghost => ghost.id, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Last(), StringComparer.Ordinal);
        }

        public static DayScript Empty { get; } = new(Array.Empty<StoryNight>());

        public static DayScript MainStory(GhostData firstGhost = null, GhostData maiden = null) => new(
            new[] { new StoryNight { day = BalanceConfig.FirstStoryGhostDay, ghost = firstGhost ?? BuiltInGhosts.CoinChild() } },
            maiden ?? BuiltInGhosts.Maiden());

        public GhostData FindGhost(string id) => _ghosts.TryGetValue(id, out var definition) ? definition : null;

        internal IEnumerable<StoryNight> ForDay(int day) => _nights.Where(night => night.day == day);

        internal int? PreferredMachine(string ghostId, int day) =>
            _nights.Where(night => night.day <= day && night.ghost?.id == ghostId)
                .OrderByDescending(night => night.day).FirstOrDefault()?.preferredMachineId;

        internal IEnumerable<GhostOmen> ForcedOmens(GameState state, IEnumerable<string> ids)
        {
            var eligible = _ghosts.Values.Where(ghost => ghost.act <= state.act &&
                !state.ghosts.Exists(record => record.ghostId == ghost.id && record.status == GhostStatus.Sealed))
                .SelectMany(ghost => ghost.omens);
            return ids.Join(eligible, id => id, omen => omen.id, (_, omen) => omen, StringComparer.Ordinal);
        }
    }
}
