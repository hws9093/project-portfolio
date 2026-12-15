namespace Claw
{
    public static class Ledger
    {
        public static DayLedger Read(DayCycle cycle, int daysAgo, int dayCount)
        {
            int end = cycle.State.day - daysAgo;
            int start = end - dayCount + 1;
            var total = new DayLedger();
            foreach (var day in cycle.State.ledger)
                if (day.day >= start && day.day <= end && day.day != cycle.State.day)
                    Add(total, day);
            if (cycle.State.day >= start && cycle.State.day <= end) Add(total, cycle.Ledger);
            return total;
        }

        static void Add(DayLedger total, DayLedger day)
        {
            total.billIncome += day.billIncome;
            total.cashCollected += day.cashCollected;
            total.unusedPocket += day.unusedPocket;
            total.unusedMachine += day.unusedMachine;
            total.ownerPlays += day.ownerPlays;
            total.ownerCost += day.ownerCost;
            total.electricity += day.electricity;
            total.unpaidElectricity += day.unpaidElectricity;
            total.refunds += day.refunds;
            total.talismanCost += day.talismanCost;
            total.nightPenalty += day.nightPenalty;
            total.unpaidNightPenalty += day.unpaidNightPenalty;
            total.scheduledVisits += day.scheduledVisits;
            total.admittedVisits += day.admittedVisits;
            total.playedVisits += day.playedVisits;
            total.noChangeDepartures += day.noChangeDepartures;
            total.customerPlays += day.customerPlays;
            total.customerRoundSeconds += day.customerRoundSeconds;
            total.customerOccupiedSeconds += day.customerOccupiedSeconds;
            foreach (var machine in day.perMachine)
            {
                var sum = total.ForMachine(machine.machineId);
                sum.plays += machine.plays;
                sum.revenue += machine.revenue;
                sum.prizesOut += machine.prizesOut;
                sum.prizeCost += machine.prizeCost;
                sum.angry += machine.angry;
                sum.unusedPocket += machine.unusedPocket;
                sum.unusedMachine += machine.unusedMachine;
                sum.brokenSeconds += machine.brokenSeconds;
                sum.occupiedSeconds += machine.occupiedSeconds;
                sum.roundSeconds += machine.roundSeconds;
            }
        }
    }
}
