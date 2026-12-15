using System;
using System.Collections.Generic;

namespace Claw
{
    public static class CustomerRules
    {
        public const float AlternativeRatio = 0.60f;

        public static float SelectionScore(float score, bool occupied) => occupied ? score * 0.30f : score;

        public static bool CanAdmitParty(int occupancyCount) => occupancyCount < BalanceConfig.ShopCapacity;

        public static float DisplayScore(MachineState machine)
        {
            // Stage 2 stand-in for the display system: filled fraction times glass cleanliness.
            float fill = (float)machine.prizes.Count / (machine.IsMini ? BalanceConfig.MiniPrizes : BalanceConfig.CranePrizes);
            return fill < BalanceConfig.MinDisplayFill ? 0f : Math.Min(1f, fill) * machine.glass;
        }

        public static float PriceMultiplier(CustomerKind kind, int price, int budget)
        {
            if (kind == CustomerKind.Expert || price * 10L <= budget) return 1f;
            return price * 5L <= budget ? BalanceConfig.MediumPriceAppeal : BalanceConfig.HighPriceAppeal;
        }

        public static float MachineScore(CustomerPlan plan, MachineState machine, ShopSlotKind slot, int angry)
        {
            if (machine.broken) return 0f;
            bool favorite = BalanceConfig.Customer(plan.kind).Preference switch
            {
                CustomerPreference.SmallAndCheap => machine.price == BalanceConfig.StudentFavoritePrice &&
                    machine.prizes.Exists(prize => prize.line is PrizeLine.Small or PrizeLine.Keyring),
                CustomerPreference.PushOrBoxed => machine.defId == "smartPush" || machine.prizes.Exists(prize => prize.boxed),
                CustomerPreference.Expensive => machine.prizes.Exists(prize => prize.cost >= BalanceConfig.ExpensivePrizeCost),
                _ => false
            };
            return DisplayScore(machine) * (favorite ? BalanceConfig.FavoriteAppeal : 1f) *
                PriceMultiplier(plan.kind, machine.price, plan.budget) *
                (slot == ShopSlotKind.Entrance ? BalanceConfig.EntranceAppeal : 1f) *
                (float)Math.Pow(BalanceConfig.AngryAppeal, angry);
        }

        public static bool CanContinue(int remaining, int price, int failures, int patience, bool won, double roll) =>
            remaining >= price && failures < patience && (!won || roll < BalanceConfig.SuccessContinueChance);

        public static void RecordDeparture(GameState state, DayLedger ledger, int prizesWon, bool exhausted,
            int lastMachine, IReadOnlyDictionary<int, int> paidPerMachine)
        {
            if (prizesWon > 0)
            {
                ChangeReputation(state, BalanceConfig.SatisfiedReputation);
                return;
            }
            if (!exhausted) return;
            ChangeReputation(state, BalanceConfig.AngryReputation);
            if (lastMachine >= 0) ledger.ForMachine(lastMachine).angry++;

            int loss = 0;
            foreach (var paid in paidPerMachine.Values) loss += paid;
            if (loss < BalanceConfig.GrudgeLossMin) return;
            foreach (var machine in state.machines)
                if (paidPerMachine.TryGetValue(machine.id, out int paid))
                    machine.grudge += (float)paid / BalanceConfig.GrudgeWonPerPoint;
        }

        public static void ChangeReputation(GameState state, float delta) =>
            state.reputation = Math.Max(0f, Math.Min(100f, state.reputation + delta));
    }
}
