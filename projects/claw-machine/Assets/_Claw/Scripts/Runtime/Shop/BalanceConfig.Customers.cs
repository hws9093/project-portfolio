using System;
using System.Collections.Generic;

namespace Claw
{
    public static partial class BalanceConfig
    {
        public const double VisitsPerHour = 3.0, ReputationTrafficFloor = 0.5, RumorTrafficDivisor = 200;
        public const double WindowTrafficFloor = 0.8, WindowTrafficRange = 0.4;
        public const double LastArrivalHour = CloseHour - 10d / MinutesPerHour;
        public const int ShopCapacity = 12, CustomerChoices = 3, StudentFavoritePrice = 500, ExpensivePrizeCost = 5000;
        public const int TapAfterFailures = 3, GrudgeLossMin = 5000, GrudgeWonPerPoint = 1000, HopperCapacity = 100;
        public const float MinDisplayFill = 0.30f, FavoriteAppeal = 1.5f, MediumPriceAppeal = 0.8f,
            HighPriceAppeal = 0.5f, EntranceAppeal = 1.2f, AngryAppeal = 0.85f, SwitchAppeal = 1.5f;
        public const float SuccessReputation = 0.5f, SatisfiedReputation = 0.3f, AngryReputation = -1.5f, TapGlassWear = 0.05f;
        public const float CustomerWaitSeconds = 60f, NoDisplaySeconds = 5f, ClosingExitLimit = 30f;
        public const float LookMin = 2f, LookMax = 4f, ReactMin = 2f, ReactMax = 3f;
        public const float CustomerWalkSpeed = 1.8f, QueueSpacing = 0.48f;
        public const float AimPauseMin = 0.5f, AimPauseMax = 2f, AimSeconds = 12f, AimTolerance = 0.008f;
        public const float AimCoveredScore = 0.3f, AimStandingScore = 0.7f;
        public const float SmallPopularity = 1f, MediumPopularity = 1.05f, KeyringPopularity = 1.1f;
        public const double SuccessContinueChance = 0.5, ExpertFarEdgeChance = 0.2;

        public static IReadOnlyList<CustomerDef> Customers { get; } = Array.AsReadOnly(new[]
        {
            new CustomerDef(CustomerKind.Student, 30, 0.04f, 3000, 6000, 4, 2, 3, CustomerPreference.SmallAndCheap, (14, CloseHour)),
            new CustomerDef(CustomerKind.Worker, 25, 0.03f, 3000, 10000, 3, 1, 1, CustomerPreference.PushOrBoxed, (12, 13), (19, CloseHour)),
            new CustomerDef(CustomerKind.Expert, 5, 0.01f, 20000, 50000, 15, 1, 1, CustomerPreference.Expensive, (OpenHour, CloseHour))
        });

        public static CustomerDef Customer(CustomerKind kind) => Customers[(int)kind];
        public static double WeekdayMultiplier(int weekday) => weekday switch { 4 => 1.2, 5 or 6 => 1.4, _ => 1.0 };
        public static float Between(Random random, float min, float max) => min + (max - min) * (float)random.NextDouble();

        // Stage 2 fixed popularity until the display and trend systems provide their own values.
        public static float Popularity(PrizeLine line) => line switch
        {
            PrizeLine.Keyring => KeyringPopularity,
            PrizeLine.Medium => MediumPopularity,
            _ => SmallPopularity
        };
    }
}
