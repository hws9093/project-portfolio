using System;
using UnityEngine;

namespace Claw
{
    public enum GhostKind { Story }
    public enum ResistanceKind { Dodge, Pull, Shake, Heavy, TurnFace }
    public enum OmenChannel { MorningReview, Closing }

    [Serializable]
    public sealed class GhostResistance
    {
        public ResistanceKind kind;
        public float force, maxForce, duration, durationMultiplier, cooldown, radius, upwardSpeed;
        public int usesPerRound;
        public float bonusUseAwareness, chancePerRound;
        public ResistanceKind shakeTrigger;
    }

    [Serializable]
    public sealed class GhostOmen
    {
        public string id, text;
        public OmenChannel channel;
    }

    [Serializable]
    public sealed class GhostData
    {
        public string id;
        public GhostKind kind;
        public int act = 1;
        public float awarenessMultiplier = BalanceConfig.DefaultGhostAwareness;
        public GhostResistance[] resistances = Array.Empty<GhostResistance>();
        public GhostOmen[] omens = Array.Empty<GhostOmen>();
        public string matchingToolId;
        public string[] dialogueIds = Array.Empty<string>();
    }

    [CreateAssetMenu(menuName = "Claw/Ghost Definition")]
    public sealed class GhostDef : ScriptableObject
    {
        public GhostData data = new();
        public GameObject model, presentation;
    }

    public static class BuiltInGhosts
    {
        public static GhostData Maiden() => new()
        {
            id = "maiden",
            resistances = new[]
            {
                new GhostResistance
                {
                    kind = ResistanceKind.Dodge, radius = BalanceConfig.GhostDodgeRadius,
                    force = BalanceConfig.MaidenHopSpeed, upwardSpeed = BalanceConfig.MaidenHopUp,
                    cooldown = BalanceConfig.MaidenDodgeCooldown, usesPerRound = BalanceConfig.MaidenDodges,
                    bonusUseAwareness = BalanceConfig.MaidenBonusDodgeAwareness
                },
                new GhostResistance
                {
                    kind = ResistanceKind.Pull, force = BalanceConfig.MaidenPullAcceleration,
                    duration = BalanceConfig.MaidenPullDuration, durationMultiplier = BalanceConfig.MaidenPullDurationMultiplier,
                    usesPerRound = BalanceConfig.MaidenPulls
                },
                new GhostResistance
                {
                    kind = ResistanceKind.Shake, shakeTrigger = ResistanceKind.Pull,
                    force = BalanceConfig.MaidenShakeStrength, duration = BalanceConfig.MaidenShakeDuration,
                    chancePerRound = BalanceConfig.MaidenShakeChance
                },
                new GhostResistance
                {
                    kind = ResistanceKind.Heavy, force = BalanceConfig.MaidenHeavyMin, maxForce = BalanceConfig.MaidenHeavyMax
                },
                new GhostResistance { kind = ResistanceKind.TurnFace, force = BalanceConfig.GhostFaceTorque }
            }
        };

        public static GhostData CoinChild() => new()
        {
            id = "coin_child",
            resistances = new[]
            {
                new GhostResistance
                {
                    kind = ResistanceKind.Dodge, radius = BalanceConfig.GhostDodgeRadius,
                    force = BalanceConfig.ChildHopSpeed, upwardSpeed = BalanceConfig.ChildHopUp,
                    cooldown = BalanceConfig.ChildDodgeCooldown, usesPerRound = BalanceConfig.ChildDodges,
                    bonusUseAwareness = BalanceConfig.AwarenessFull
                },
                new GhostResistance
                {
                    kind = ResistanceKind.Heavy, force = BalanceConfig.MaidenHeavyMin, maxForce = BalanceConfig.MaidenHeavyMax
                },
                new GhostResistance
                {
                    kind = ResistanceKind.Shake, shakeTrigger = ResistanceKind.Dodge,
                    force = BalanceConfig.ChildShakeStrength, duration = BalanceConfig.ChildShakeDuration,
                    chancePerRound = BalanceConfig.ChildShakeChance
                },
                new GhostResistance { kind = ResistanceKind.TurnFace, force = BalanceConfig.GhostFaceTorque }
            },
            omens = new[]
            {
                new GhostOmen { id = "coin_child_review", channel = OmenChannel.MorningReview, text = "아이 혼자 있던데 부모님은?" },
                new GhostOmen { id = "coin_child_closing", channel = OmenChannel.Closing, text = "동전이 하나 남았어요" }
            },
            dialogueIds = new[] { VoiceLines.CoinChildCount }
        };
    }
}
