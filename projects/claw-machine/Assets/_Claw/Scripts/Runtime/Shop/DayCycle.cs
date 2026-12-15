using System;
using System.Collections.Generic;
using System.Linq;

namespace Claw
{
    public enum DayPhase { MorningProcess, Morning, Open, Closing, Night, Result, Ending }

    public sealed class DayCycle
    {
        public GameState State { get; }
        public DayPhase Phase { get; private set; } = DayPhase.MorningProcess;
        public DayLedger Ledger { get; private set; }
        public CoinEconomy Economy { get; private set; }
        public bool ClosingReady { get; private set; }
        public bool CanPlay => Phase is DayPhase.Morning or DayPhase.Open;
        public int ClockMinutes { get; private set; }
        public DayResult Result { get; private set; }
        public NightRules Night { get; private set; }
        public DayScript Story => _script;
        public bool ToolsUnlocked => State.day >= BalanceConfig.TalismanUnlockDay
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            || DebugCoinChild
#endif
            ;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        public bool DebugCoinChild { get; private set; }

        public bool ForceCoinChild()
        {
            if (!CanPlay || _script.FindGhost("coin_child") == null) return false;
            DebugCoinChild = true;
            State.ghosts.RemoveAll(ghost => ghost.ghostId == "coin_child" && ghost.status == GhostStatus.Sealed);
            State.today.storyGhosts = State.today.storyGhosts.Append("coin_child").Distinct().ToArray();
            var omens = _script.FindGhost("coin_child").omens;
            State.today.closingOmen ??= Array.Find(omens, omen => omen.channel == OmenChannel.Closing);
            return true;
        }
#endif
        public TalismanWarning ClosingTalismanWarning => Phase == DayPhase.Closing && ClosingReady
            ? NightRules.Warning(State.night, State.tools.talisman) : TalismanWarning.None;
        readonly DayScript _script;
        double _elapsed;
        public double TradingHour => BalanceConfig.OpenHour +
            (BalanceConfig.CloseHour - BalanceConfig.OpenHour) * _elapsed / BalanceConfig.OpenSeconds;
        bool _advanceRequested;
        int _openingMoney;
        float _openingRep, _openingGrudge, _openingRumor;

        public DayCycle(GameState state, DayScript script = null)
        {
            State = state;
            _script = script ?? DayScript.MainStory();
        }

        public bool PrepareMorning()
        {
            if (Phase != DayPhase.MorningProcess || (ReadyMorning && !_advanceRequested)) return false;
            _advanceRequested = false;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            DebugCoinChild = false;
#endif
            State.day++;
            ApplyNightAftermath();
            if (IsPaymentDay(State.day)) PayDue(State);
            if (State.overdueCount >= BalanceConfig.ShutdownOverdueCount)
            {
                State.shutdownDay = State.day;
                Phase = DayPhase.Ending;
                return false;
            }

            State.reputation += (BalanceConfig.ReputationBaseline - State.reputation) * BalanceConfig.ReputationRecovery;
            State.rumor = Math.Max(0f, State.rumor - BalanceConfig.RumorRecovery);
            float grudge = State.Grudge;
            float remaining = grudge > 0 ? Math.Max(0f, grudge - BalanceConfig.GrudgeRecovery) / grudge : 0f;
            State.grudgeShared *= remaining;
            foreach (var machine in State.machines)
            {
                machine.glass = Math.Max(BalanceConfig.MinGlass, machine.glass - BalanceConfig.GlassWear);
                machine.grudge *= remaining;
            }
            State.morningProcessedDay = State.day;
            return true;
        }

        void ApplyNightAftermath()
        {
            if (!State.night.nightFailed.HasValue) return;
            State.pendingPenaltyRate = BalanceConfig.NightFailurePenaltyRate;
            State.rumor = Math.Min(BalanceConfig.MaxRumor, State.rumor + BalanceConfig.NightFailureRumor);
            foreach (var entry in State.night.roster)
            {
                if (entry.status != GhostStatus.Escaped) continue;
                var ghost = State.ghosts.Find(candidate => candidate.ghostId == entry.ghostId);
                if (ghost != null)
                    ghost.strength = Math.Min(BalanceConfig.MaxGhostStrength,
                        ghost.strength + BalanceConfig.GhostStrengthOnMiss);
            }
        }

        bool ReadyMorning => State.day > 0 && State.morningProcessedDay == State.day;

        public void MakeMorningPlan()
        {
            if (Phase != DayPhase.MorningProcess || !ReadyMorning || _advanceRequested) return;
            bool rain = DaySeed.Fraction(State.slotSeed, State.day, "weather") < BalanceConfig.RainChance;
            var events = new List<string>();
            if (Weekday is 5 or 6) events.Add("주말");
            if (rain) events.Add("비");
            State.today = new MorningPlan
            {
                weather = rain ? ShopWeather.Rain : ShopWeather.Clear,
                events = events.ToArray(),
                schedule = CustomerSpawner.Generate(State),
                todos = new[] { "매장을 둘러보고 개장하기", "22시에 마감 정산 확인하기" }
            };
            GhostMorningPlan.Fill(State, _script);
        }

        public bool EnterMorning()
        {
            if (Phase != DayPhase.MorningProcess || !ReadyMorning || _advanceRequested || State.shutdownDay.HasValue) return false;
            Ledger = new DayLedger { day = State.day, scheduledVisits = State.today.schedule.Length };
            Economy = new CoinEconomy(State, Ledger);
            _openingMoney = State.money;
            _openingRep = State.reputation;
            _openingGrudge = State.Grudge;
            _openingRumor = State.rumor;
            ClosingReady = false;
            ClockMinutes = BalanceConfig.MorningHour * BalanceConfig.MinutesPerHour;
            Phase = DayPhase.Morning;
            return true;
        }

        public bool Open()
        {
            if (Phase != DayPhase.Morning) return false;
            ClockMinutes = BalanceConfig.OpenHour * BalanceConfig.MinutesPerHour;
            Ledger.scheduledVisits = State.today.schedule.Length;
            _elapsed = 0;
            Phase = DayPhase.Open;
            return true;
        }

        public void Tick(double seconds)
        {
            if (Phase != DayPhase.Open || seconds <= 0) return;
            _elapsed = Math.Min(BalanceConfig.OpenSeconds, _elapsed + seconds);
            int openMinutes = BalanceConfig.OpenHour * BalanceConfig.MinutesPerHour;
            int closeMinutes = BalanceConfig.CloseHour * BalanceConfig.MinutesPerHour;
            ClockMinutes = openMinutes + (int)((closeMinutes - openMinutes) * _elapsed / BalanceConfig.OpenSeconds);
            if (_elapsed >= BalanceConfig.OpenSeconds) Phase = DayPhase.Closing;
        }

        public bool SettleClosing(bool collectCashAutomatically)
        {
            if (Phase != DayPhase.Closing || ClosingReady) return false;
            Economy.SettleCredits();
            Economy.CollectMachineCoins();
            if (collectCashAutomatically) Economy.CollectCash();
            Ledger.electricity = State.machines.Sum(machine =>
                machine.IsMini ? BalanceConfig.MiniElectricity : BalanceConfig.CraneElectricity);
            Ledger.nightPenalty = (int)(Math.Max(0, Ledger.NetRevenue) * (decimal)State.pendingPenaltyRate);
            State.night = GhostDirector.Plan(State, _script);
            ClosingReady = true;
            return true;
        }

        public string TalismanPurchaseProblem =>
            !ToolsUnlocked ? $"{BalanceConfig.TalismanUnlockDay}일차에 무속 탭이 열려요" :
            Phase is not (DayPhase.Morning or DayPhase.Open) && !(Phase == DayPhase.Closing && ClosingReady)
                ? "지금은 부적을 살 수 없어요" :
            State.money < BalanceConfig.TalismanPrice ? "지갑에 돈이 모자라요" : null;

        public bool TryBuyTalisman()
        {
            if (TalismanPurchaseProblem != null) return false;
            State.money -= BalanceConfig.TalismanPrice;
            Ledger.talismanCost += BalanceConfig.TalismanPrice;
            State.tools.talisman++;
            return true;
        }

        public bool ConfirmClosing()
        {
            if (Phase != DayPhase.Closing || !ClosingReady) return false;
            AttachNightPrizes();
            GhostDirector.ApplyRoster(State, _script);
            Ledger.unpaidElectricity = ChargeForcedCost(Ledger.electricity);
            Ledger.unpaidNightPenalty = ChargeForcedCost(Ledger.nightPenalty);
            State.pendingPenaltyRate = 0f;
            State.ledger.Add(Ledger);
            Night = new NightRules(State.night, State.tools, State.machines.Select(machine => machine.id));
            ClockMinutes = BalanceConfig.NightHour * BalanceConfig.MinutesPerHour;
            Phase = DayPhase.Night;
            return true;
        }

        void AttachNightPrizes()
        {
            foreach (var entry in State.night.roster.Where(ghost => ghost.status == GhostStatus.Active))
            {
                var machine = Array.Find(State.machines, candidate => candidate.id == entry.machineId);
                if (machine == null || !GhostDirector.CanPossess(machine))
                {
                    // A late prize exit can empty the cabinet while the settlement is on screen.
                    entry.status = GhostStatus.Wandering;
                    entry.machineId = null;
                    entry.remainingAttempts = 0;
                    continue;
                }

                var prizes = machine.prizes.OrderBy(prize => prize.uid).ToArray();
                var random = DaySeed.Random(State.slotSeed, State.day, "night-prize", machine.id);
                prizes[random.Next(prizes.Length)].possessedBy = entry.ghostId;
            }
        }

        int ChargeForcedCost(int cost)
        {
            int paid = Math.Min(State.money, cost);
            State.money -= paid;
            int unpaid = cost - paid;
            State.unpaid += unpaid;
            return unpaid;
        }

        public NightAction EvaluateNightFrame(float awareness = 0f, IEnumerable<string> exits = null,
            IEnumerable<NightRoundProgress> rounds = null, bool giveUp = false)
        {
            if (Phase != DayPhase.Night) return NightAction.Continue;
            return ApplyNightAction(Night.EvaluateFrame(awareness, exits, rounds, giveUp));
        }

        public NightAction SealNightPrize()
        {
            if (Phase != DayPhase.Night || Night.GhostToSeal == null) return NightAction.Continue;
            string ghostId = Night.GhostToSeal;
            var action = Night.ConfirmSeal();
            ClearPossession(ghostId);
            GhostDirector.ApplyRoster(State, _script);
            return ApplyNightAction(action);
        }

        NightAction ApplyNightAction(NightAction action)
        {
            if (action == NightAction.Failed)
            {
                GhostDirector.ApplyRoster(State, _script);
                foreach (var entry in State.night.roster)
                    if (entry.status == GhostStatus.Escaped) ClearPossession(entry.ghostId);
                FinishNight("실패");
            }
            return action;
        }

        void ClearPossession(string ghostId)
        {
            foreach (var machine in State.machines)
                foreach (var prize in machine.prizes)
                    if (prize.possessedBy == ghostId) prize.possessedBy = null;
        }

        public bool FinishQuietNight()
        {
            return Phase == DayPhase.Night && Night.IsQuiet && FinishNightAtDoor();
        }

        public bool FinishNightAtDoor()
        {
            if (EvaluateNightFrame() != NightAction.ExitReady) return false;
            FinishNight(Night.IsQuiet ? "조용한 밤" : "성공");
            return true;
        }

        void FinishNight(string outcome)
        {
            Result = new DayResult
            {
                day = State.day, revenue = Ledger.Revenue, prizeCost = Ledger.PrizeCost,
                electricity = Ledger.electricity, walletChange = State.money - _openingMoney,
                refunds = Ledger.refunds, talismanCost = Ledger.talismanCost, nightPenalty = Ledger.nightPenalty,
                unpaidNightPenalty = Ledger.unpaidNightPenalty,
                profit = Ledger.NetRevenue - Ledger.PrizeCost - Ledger.electricity - Ledger.nightPenalty - Ledger.talismanCost,
                payout = Ledger.Revenue > 0 ? (float)Ledger.PrizeCost / Ledger.Revenue : 0f,
                repDelta = State.reputation - _openingRep, grudgeDelta = State.Grudge - _openingGrudge,
                rumorDelta = State.rumor - _openingRumor, nightResult = outcome,
                failReason = NightRules.FailureText(State.night.nightFailed)
            };
            State.history.Add(Result);
            Phase = DayPhase.Result;
        }

        public bool NextMorning()
        {
            if (Phase != DayPhase.Result) return false;
            _advanceRequested = true;
            Phase = DayPhase.MorningProcess;
            return true;
        }

        public int Weekday => (State.day - 1) % BalanceConfig.DaysPerWeek;
        public static bool IsPaymentDay(int day) =>
            day > 0 && day <= BalanceConfig.LastPaymentDay && day % BalanceConfig.PaymentInterval == 0;

        public int NextPaymentDay =>
            State.day >= BalanceConfig.LastPaymentDay ? 0 :
                (State.day / BalanceConfig.PaymentInterval + 1) * BalanceConfig.PaymentInterval;
        public int NextPaymentAmount => NextPaymentDay == 0 ? 0 :
            Math.Max(0, BalanceConfig.Payment + State.overdue + State.unpaid - State.prepaid);

        public static void PayDue(GameState state)
        {
            int beforePrincipal = state.unpaid + state.overdue + BalanceConfig.Rent;
            int bill = beforePrincipal + BalanceConfig.Repayment;
            state.unpaid = 0;
            int prepaid = Math.Min(state.prepaid, bill);
            state.prepaid -= prepaid;
            int fromWallet = Math.Min(state.money, bill - prepaid);
            state.money -= fromWallet;
            int paid = prepaid + fromWallet;
            state.debtPrincipal = Math.Max(0, state.debtPrincipal - Math.Max(0, paid - beforePrincipal));
            state.overdue = bill - paid;
            state.overdueCount = state.overdue > 0 ? state.overdueCount + 1 : 0;
        }
    }
}
