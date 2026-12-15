using System;
using System.Collections.Generic;

namespace Claw
{
    public enum CustomerKind { Student, Worker, Expert }

    public enum CustomerPreference { SmallAndCheap, PushOrBoxed, Expensive }

    public readonly struct CustomerDef
    {
        public readonly CustomerKind Kind;
        public readonly CustomerPreference Preference;
        public readonly int Weight, MinBudget, MaxBudget, Patience, MinGroup, MaxGroup;
        public readonly float AimError;
        readonly (int from, int to)[] _hours;

        public CustomerDef(CustomerKind kind, int weight, float aimError, int minBudget, int maxBudget, int patience,
            int minGroup, int maxGroup, CustomerPreference preference, params (int from, int to)[] hours)
        {
            Kind = kind;
            Preference = preference;
            Weight = weight;
            AimError = aimError;
            MinBudget = minBudget;
            MaxBudget = maxBudget;
            Patience = patience;
            MinGroup = minGroup;
            MaxGroup = maxGroup;
            _hours = hours;
        }

        public int WeightAt(double hour)
        {
            foreach (var (from, to) in _hours)
                if (hour >= from && hour < to) return Weight;
            return 0;
        }
    }

    public struct CustomerPlan
    {
        public int arrivalOrder, groupSize, budget, behaviorSeed;
        public double arrivalHour;
        public CustomerKind kind;
        public float aimX, aimZ, lookSeconds, waitSeconds;
    }

    public static class CustomerSpawner
    {
        public static double VisitsPerHour(GameState state)
        {
            // Promotion, event and competition multipliers are 1 until those systems open.
            double weekday = BalanceConfig.WeekdayMultiplier((state.day - 1) % BalanceConfig.DaysPerWeek);
            return BalanceConfig.VisitsPerHour * (BalanceConfig.ReputationTrafficFloor + state.reputation / 100d) *
                weekday * WindowAppeal(state) * Math.Max(0d, 1d - state.rumor / BalanceConfig.RumorTrafficDivisor);
        }

        public static double WindowAppeal(GameState state)
        {
            float total = 0f;
            int count = 0;
            foreach (var slot in state.slots)
            {
                if (slot.kind != ShopSlotKind.Window) continue;
                var machine = Array.Find(state.machines, value => value.id == slot.machineId);
                if (machine == null) continue;
                total += CustomerRules.DisplayScore(machine);
                count++;
            }
            return BalanceConfig.WindowTrafficFloor + BalanceConfig.WindowTrafficRange * (count == 0 ? 0f : total / count);
        }

        public static double ProbabilityAt(CustomerKind kind, double hour)
        {
            int total = TotalWeight(hour);
            return total == 0 ? 0d : (double)BalanceConfig.Customer(kind).WeightAt(hour) / total;
        }

        public static CustomerPlan[] Generate(GameState state)
        {
            double rate = VisitsPerHour(state);
            var plans = new List<CustomerPlan>();
            if (!(rate > 0d) || double.IsInfinity(rate)) return Array.Empty<CustomerPlan>();

            double hour = BalanceConfig.OpenHour;
            for (int order = 0; ; order++)
            {
                var random = DaySeed.Random(state.slotSeed, state.day, "customer", order);
                hour += -Math.Log(1d - random.NextDouble()) / rate;
                if (hour > BalanceConfig.LastArrivalHour) break;

                int total = TotalWeight(hour);
                if (total == 0) continue;
                int ticket = random.Next(total);
                foreach (var definition in BalanceConfig.Customers)
                {
                    ticket -= definition.WeightAt(hour);
                    if (ticket >= 0) continue;
                    plans.Add(Sample(definition, random, order, hour));
                    break;
                }
            }
            return plans.ToArray();
        }

        static int TotalWeight(double hour)
        {
            int total = 0;
            foreach (var definition in BalanceConfig.Customers) total += definition.WeightAt(hour);
            return total;
        }

        public static CustomerPlan Sample(CustomerDef definition, Random random, int order, double hour)
        {
            double angle = random.NextDouble() * Math.PI * 2d;
            double radius = Math.Sqrt(random.NextDouble()) * definition.AimError;
            return new CustomerPlan
            {
                arrivalOrder = order, arrivalHour = hour, kind = definition.Kind,
                groupSize = random.Next(definition.MinGroup, definition.MaxGroup + 1),
                budget = random.Next(definition.MinBudget / BalanceConfig.BillWon,
                    definition.MaxBudget / BalanceConfig.BillWon + 1) * BalanceConfig.BillWon,
                aimX = (float)(Math.Cos(angle) * radius), aimZ = (float)(Math.Sin(angle) * radius),
                behaviorSeed = random.Next(),
                lookSeconds = BalanceConfig.Between(random, BalanceConfig.LookMin, BalanceConfig.LookMax),
                waitSeconds = BalanceConfig.CustomerWaitSeconds
            };
        }
    }
}
