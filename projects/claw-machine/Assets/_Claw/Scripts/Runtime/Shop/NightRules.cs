using System;
using System.Collections.Generic;
using System.Linq;

namespace Claw
{
    public enum NightFailure { AwarenessFull, NoTalisman, NoAttempts, GaveUp }
    public enum NightAction { Continue, SealPrompt, ExitReady, Failed }
    public enum TalismanWarning { None, Yellow, Red }

    public sealed class NightState
    {
        public NightGhost[] roster = Array.Empty<NightGhost>();
        public NightFailure? nightFailed;
    }

    public struct NightRoundProgress
    {
        public int machineId;
        public bool idle, allPrizesSleeping;
        public float idleSeconds;
    }

    public sealed class NightRules
    {
        readonly NightState _night;
        readonly ToolStock _tools;
        readonly HashSet<int> _runningRounds = new();
        readonly Dictionary<int, int> _attempts = new();
        readonly Dictionary<int, NightGhost> _possessedMachines = new();
        readonly Queue<string> _exits = new();
        readonly HashSet<string> _queued = new(StringComparer.Ordinal);

        public NightRules(NightState night, ToolStock tools, IEnumerable<int> machineIds = null)
        {
            _night = night;
            _tools = tools;
            IsQuiet = !_night.roster.Any(IsActive);
            if (machineIds != null)
                foreach (int machineId in machineIds) _attempts[machineId] = BalanceConfig.NightAttemptsPerMachine;
            foreach (var ghost in night.roster)
            {
                if (!IsActive(ghost) || !ghost.machineId.HasValue) continue;
                int machineId = ghost.machineId.Value;
                _possessedMachines[machineId] = ghost;
                _attempts[machineId] = ghost.remainingAttempts;
            }
        }

        public bool IsQuiet { get; }
        public string GhostToSeal => _exits.Count > 0 ? _exits.Peek() : null;
        public string MissedAtExit { get; private set; }
        public bool CanLeave => !_night.nightFailed.HasValue && !HasActiveGhosts(_night);

        static bool HasActiveGhosts(NightState night)
        {
            foreach (var ghost in night.roster)
                if (IsActive(ghost)) return true;
            return false;
        }

        static bool IsActive(NightGhost ghost) => ghost.status == GhostStatus.Active;

        public static TalismanWarning Warning(NightState night, int talismans)
        {
            int required = night.roster.Count(IsActive);
            if (required == 0 || required < talismans) return TalismanWarning.None;
            return required == talismans ? TalismanWarning.Yellow : TalismanWarning.Red;
        }

        static int ClampedStrength(int strength) => Math.Clamp(strength, 0, BalanceConfig.MaxGhostStrength);

        public static float ResistanceMultiplier(int strength) =>
            (float)Math.Pow(BalanceConfig.ResistancePerStrength, ClampedStrength(strength));

        public static float AwarenessRise(NightState night, DayScript script, IReadOnlyList<GhostState> ghosts,
            IReadOnlyCollection<string> inView)
        {
            if (!HasActiveGhosts(night)) return 0f;
            float? highest = null;
            foreach (var entry in night.roster)
            {
                if (!IsActive(entry) || !inView.Contains(entry.ghostId)) continue;
                var definition = script.FindGhost(entry.ghostId);
                int strength = 0;
                for (int i = 0; i < ghosts.Count; i++)
                    if (ghosts[i].ghostId == entry.ghostId) { strength = ghosts[i].strength; break; }
                float multiplier = (definition?.awarenessMultiplier ?? BalanceConfig.DefaultGhostAwareness) *
                    (float)Math.Pow(BalanceConfig.AwarenessPerStrength, ClampedStrength(strength));
                highest = highest.HasValue ? Math.Max(highest.Value, multiplier) : multiplier;
            }
            return BalanceConfig.AwarenessRiseRate *
                (highest.HasValue ? BalanceConfig.AwarenessInViewMultiplier * highest.Value : BalanceConfig.DefaultGhostAwareness) *
                BalanceConfig.StageThreeAwarenessToolMultiplier;
        }

        public int RemainingAttempts(int machineId) => _attempts.TryGetValue(machineId, out int value) ? value : 0;

        public bool TryStartRound(int machineId)
        {
            int left = RemainingAttempts(machineId);
            if (_night.nightFailed.HasValue || GhostToSeal != null || left == 0 || !_runningRounds.Add(machineId)) return false;
            SetAttempts(machineId, left - 1);
            return true;
        }

        public void CancelRoundStart(int machineId)
        {
            if (_runningRounds.Remove(machineId)) SetAttempts(machineId, RemainingAttempts(machineId) + 1);
        }

        void SetAttempts(int machineId, int count)
        {
            _attempts[machineId] = count;
            if (_possessedMachines.TryGetValue(machineId, out var ghost)) ghost.remainingAttempts = count;
        }

        public NightAction EvaluateFrame(float awareness = 0f, IEnumerable<string> exits = null,
            IEnumerable<NightRoundProgress> rounds = null, bool giveUp = false)
        {
            if (_night.nightFailed.HasValue) return NightAction.Failed;
            if (awareness >= BalanceConfig.AwarenessFull && HasActiveGhosts(_night))
                return Fail(NightFailure.AwarenessFull);

            if (exits != null)
                foreach (string id in exits)
                    if (Array.Exists(_night.roster, ghost => ghost.ghostId == id && IsActive(ghost)) && _queued.Add(id))
                        _exits.Enqueue(id);

            if (rounds != null)
                foreach (var round in rounds)
                    if (round.idle && (round.allPrizesSleeping || round.idleSeconds >= BalanceConfig.RoundPrizeWait))
                        _runningRounds.Remove(round.machineId);

            if (GhostToSeal != null)
                return _tools.talisman > 0 ? NightAction.SealPrompt : Fail(NightFailure.NoTalisman);

            foreach (var ghost in _night.roster)
                if (IsActive(ghost) && ghost.remainingAttempts == 0 &&
                    ghost.machineId.HasValue && !_runningRounds.Contains(ghost.machineId.Value))
                    return Fail(NightFailure.NoAttempts);

            if (CanLeave) return NightAction.ExitReady;
            return giveUp ? Fail(NightFailure.GaveUp) : NightAction.Continue;
        }

        public NightAction ConfirmSeal()
        {
            if (GhostToSeal != null && !_night.nightFailed.HasValue)
            {
                if (_tools.talisman <= 0) return Fail(NightFailure.NoTalisman);
                string id = _exits.Dequeue();
                var ghost = Array.Find(_night.roster, entry => entry.ghostId == id);
                ghost.status = GhostStatus.Sealed;
                _tools.talisman--;
            }
            return EvaluateFrame();
        }

        NightAction Fail(NightFailure reason)
        {
            _night.nightFailed ??= reason;
            if (reason == NightFailure.NoTalisman) MissedAtExit = GhostToSeal;
            foreach (var ghost in _night.roster)
                if (IsActive(ghost)) ghost.status = GhostStatus.Escaped;
            _exits.Clear();
            _runningRounds.Clear();
            return NightAction.Failed;
        }

        public static string FailureText(NightFailure? reason) => reason switch
        {
            NightFailure.AwarenessFull => "알아챔이 가득 찼어요",
            NightFailure.NoTalisman => "봉인할 도구가 없었어요",
            NightFailure.NoAttempts => "시도를 다 썼어요",
            NightFailure.GaveUp => "포기했어요",
            _ => null
        };
    }
}
