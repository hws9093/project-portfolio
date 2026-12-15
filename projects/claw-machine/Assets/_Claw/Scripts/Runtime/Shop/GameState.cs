using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace Claw
{
    public enum ShopSlotKind { Window, Entrance, Inner }
    public enum ShopWeather { Clear, Rain }
    public enum PrizeLine { Small, Medium, Keyring }

    public sealed class GameState
    {
        public int version = BalanceConfig.SaveVersion;
        public int slotSeed, day, act = 1, morningProcessedDay;
        public int money = BalanceConfig.StartMoney, debtPrincipal = BalanceConfig.StartDebt;
        public int overdue, unpaid, overdueCount, prepaid, changerCash;
        public float reputation = BalanceConfig.ReputationBaseline, rumor, grudgeShared;
        public int? shutdownDay;
        public CoinStock coins = new();
        public ShopSlotState[] slots = Array.Empty<ShopSlotState>();
        public MachineState[] machines = Array.Empty<MachineState>();
        public List<PrizeState> stock = new(), parcels = new();
        public MorningPlan today = new();
        public ToolStock tools = new();
        public List<GhostState> ghosts = new();
        public NightState night = new();
        public float pendingPenaltyRate;
        public List<DayLedger> ledger = new();
        public List<DayResult> history = new();

        public float Grudge => grudgeShared + machines.Sum(machine => machine.grudge);

        public static GameState NewGame(int slotSeed)
        {
            var state = new GameState { slotSeed = slotSeed };
            var kinds = new[] { ShopSlotKind.Window, ShopSlotKind.Window, ShopSlotKind.Entrance, ShopSlotKind.Entrance,
                ShopSlotKind.Inner, ShopSlotKind.Inner, ShopSlotKind.Inner, ShopSlotKind.Inner };
            state.slots = kinds.Select((kind, id) => new ShopSlotState { slotId = id, kind = kind }).ToArray();
            state.machines = state.slots.Take(6).Select(slot =>
            {
                var mini = slot.kind == ShopSlotKind.Window;
                slot.machineId = slot.slotId;
                return new MachineState
                {
                    id = slot.slotId,
                    slotId = slot.slotId,
                    defId = mini ? "mini" : "crane",
                    price = mini ? BalanceConfig.MiniPrice :
                        slot.kind == ShopSlotKind.Entrance ? BalanceConfig.CraneLowPrice : BalanceConfig.CraneHighPrice
                };
            }).ToArray();
            return state;
        }
    }

    public sealed class ShopSlotState
    {
        public int slotId;
        public ShopSlotKind kind;
        public int? machineId;
    }

    public sealed class MachineState
    {
        public int id, slotId, price, creditWon, coinBox;
        public string defId;
        public bool broken, powerOff;
        public float glass = 1f, grudge;
        public List<PrizeState> prizes = new();
        public bool IsMini => defId == "mini";
    }

    public sealed class PrizeState
    {
        public int uid, defId, slotId, cost;
        public PrizeLine line;
        public bool boxed;
        public SavedPosition localPos;
        public SavedRotation localRot;
        [IgnoreDataMember] public string possessedBy;
    }

    public struct SavedPosition { public float x, y, z; }
    public struct SavedRotation { public float x, y, z, w; }

    public sealed class CoinStock
    {
        public int hopper = BalanceConfig.StartHopper, sack = BalanceConfig.StartSack;
    }

    public sealed class ToolStock
    {
        public int talisman = BalanceConfig.StartTalismans;
    }

    public sealed class MorningPlan
    {
        public ShopWeather weather;
        public string[] events = Array.Empty<string>(), storyGhosts = Array.Empty<string>();
        public string[] omens = Array.Empty<string>(), breakdownPlan = Array.Empty<string>();
        public CustomerPlan[] schedule = Array.Empty<CustomerPlan>();
        public string[] todos = Array.Empty<string>();
        public GhostOmen morningReviewOmen, closingOmen;
        public DayGhostIncident ghostIncident;
    }

    public sealed class MachineLedger
    {
        public int machineId, plays, revenue, prizesOut, prizeCost, angry, unusedPocket, unusedMachine;
        public float occupiedSeconds, roundSeconds, brokenSeconds;
        public float? Payout => revenue == 0 ? null : (float)prizeCost / revenue;
    }

    public sealed class DayLedger
    {
        public int day, billIncome, cashCollected, unusedPocket, unusedMachine, ownerPlays, ownerCost, electricity, unpaidElectricity;
        public int scheduledVisits, admittedVisits, playedVisits, noChangeDepartures, customerPlays;
        public int refunds, talismanCost, nightPenalty, unpaidNightPenalty;
        public float customerRoundSeconds, customerOccupiedSeconds;
        public float AverageOccupiedSeconds => customerPlays == 0 ? 0f : customerOccupiedSeconds / customerPlays;
        public float AverageRoundSeconds => customerPlays == 0 ? 0f : customerRoundSeconds / customerPlays;
        public float PlaysPerAdmission => admittedVisits == 0 ? 0f : (float)customerPlays / admittedVisits;
        public List<MachineLedger> perMachine = new();

        public int Revenue
        {
            get
            {
                int total = 0;
                foreach (var machine in perMachine) total = checked(total + machine.revenue);
                return total;
            }
        }
        public int PrizeCost => perMachine.Sum(machine => machine.prizeCost);
        public int NetRevenue => Revenue - refunds;
        public bool IsBalanced => billIncome == Revenue + unusedPocket + unusedMachine;

        public MachineLedger ForMachine(int id)
        {
            foreach (var machine in perMachine)
                if (machine.machineId == id) return machine;
            var entry = new MachineLedger { machineId = id };
            perMachine.Add(entry);
            return entry;
        }
    }

    public sealed class DayResult
    {
        public int day, revenue, prizeCost, electricity, profit, walletChange;
        public int refunds, talismanCost, nightPenalty, unpaidNightPenalty;
        public float payout, repDelta, grudgeDelta, rumorDelta;
        public string nightResult, failReason;
    }
}
