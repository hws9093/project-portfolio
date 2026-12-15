namespace Claw
{
    public static partial class BalanceConfig
    {
        public const int SaveVersion = 3, SaveSlots = 3, NodeWarningLimit = 200;
        public const int StartMoney = 300000, StartDebt = 2000000, StartHopper = 100, StartSack = 200;
        public const int Rent = 105000, Repayment = 100000, Payment = Rent + Repayment;
        public const int PaymentInterval = 7, LastPaymentDay = 28, ShutdownOverdueCount = 2;
        public const int BillWon = 1000, CoinWon = 500, CoinsPerBill = BillWon / CoinWon, HopperWarning = 30;
        public const int MiniPrice = 500, CraneLowPrice = 500, CraneHighPrice = 1000;
        public const int MiniElectricity = 1000, CraneElectricity = 1500;
        public const int MiniPrizes = 50, CranePrizes = 40, WarehouseCapacity = 40;
        public const int MorningHour = 9, OpenHour = 10, CloseHour = 22, NightHour = 1;
        public const int MinutesPerHour = 60, DaysPerWeek = 7, DailyOwnerPlays = 10;
        public const float OpenSeconds = 600f, ClosingRoundLimit = 40f, ExchangeSeconds = 1.5f, RoundPrizeWait = 8f;
        public const float PrizeSettleSeconds = 1f, PrizePositionTolerance = 0.01f, PrizeRescueHeight = 0.05f;
        public const float InitialPrizeSettleLimit = 4f, PrizePlacementClearance = 0.003f;
        public const float MiniScale = 0.77f, MiniPrizeScale = 0.75f;
        public const float CabinetGlassCollisionDepth = 0.07f;
        public const float ExitGuardHeight = 0.12f;
        public const float ExitGuardThickness = 0.008f, ExitGuardPanelThickness = 0.005f, ExitGuardTrimWidth = 0.007f;
        public const float PrizeMaxDepenetrationSpeed = 0.3f, PrizeSleepThreshold = 0.012f, PrizeContactOffset = 0.003f;
        public const float PrizePileMaxHeight = 0.45f;
        public const float SmallPrizeScale = 0.88f, KeyringPrizeScale = 0.65f;
        public const float InteractionDistance = 1.3f, InteractionAngle = 70f;
        public const float ReputationBaseline = 50f, ReputationRecovery = 0.02f;
        public const float GrudgeRecovery = 2f, RumorRecovery = 1f, GlassWear = 0.1f, MinGlass = 0.8f, RainChance = 0.15f;

        public const int FirstStoryGhostDay = 3, TalismanUnlockDay = 3, StartTalismans = 5, TalismanPrice = 5000;
        public const int NightAttemptsPerMachine = 3, MaxGhostStrength = 3, GhostStrengthOnMiss = 1;
        public const float NightFailurePenaltyRate = 0.3f, NightFailureRumor = 8f, MaxRumor = 100f;
        public const float AwarenessFull = 1f, DefaultGhostAwareness = 1f, StageThreeAwarenessToolMultiplier = 1f;
        public const float AwarenessRiseRate = 0.11f, AwarenessInViewMultiplier = 1.6f, AwarenessDecayRate = 0.035f;
        public const float AwarenessPerStrength = 1.1f, ResistancePerStrength = 1.2f;
        public const float GhostDodgeRadius = 0.12f, GhostFaceTorque = 0.004f;
        public const int MaidenDodges = 1, MaidenPulls = 1, ChildDodges = 2;
        public const float MaidenHopSpeed = 0.75f, MaidenHopUp = 1f, MaidenDodgeCooldown = 1.1f;
        public const float MaidenBonusDodgeAwareness = 0.5f, MaidenPullAcceleration = 14f;
        public const float MaidenPullDuration = 0.45f, MaidenPullDurationMultiplier = 1.6f;
        public const float MaidenHeavyMin = 0.15f, MaidenHeavyMax = 0.7f;
        public const float MaidenShakeStrength = 0.7f, MaidenShakeDuration = 0.5f, MaidenShakeChance = 1f;
        public const float ChildHopSpeed = 0.55f, ChildHopUp = 0.65f, ChildDodgeCooldown = 0.65f;
        public const float ChildShakeStrength = 0.45f, ChildShakeDuration = 0.35f, ChildShakeChance = 0.25f;
        public const float GhostApproachInterval = 2.3f, GhostApproachStep = 0.72f, GhostStandOff = 1.05f;
        public const float GhostCountInterval = 5.1f, ChangerCoinInterval = 9f, GhostEscapeSpeed = 3.4f;
        public const float NightScareSeconds = 1.1f, NightFailureSeconds = 1.65f, ScareFaceDistance = 0.38f;
        public const float GhostIncidentGraceHours = 0.3f, GhostIncidentReactionSeconds = 0.85f;

        public static int NightActiveLimit(int act) => act switch { 1 => 2, 2 => 3, _ => 4 };
    }
}
