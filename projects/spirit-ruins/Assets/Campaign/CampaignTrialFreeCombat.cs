#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed partial class CampaignTrial
    {
        private readonly bool freeCombatAudit = Array.IndexOf(Environment.GetCommandLineArgs(), "-freeCombatAudit") >= 0;
        private static readonly int[] ArrivalMasks = {0, 8, 9, 11, 15, 47, 63, 63};
        private int auditChapter = -1, woundedBosses;
        private CampaignBoss auditBoss;
        private bool recordedHealth;
        private bool battleTimed, attackObserved;
        private float battleStartedAt;
        private int bossAttacks;
        private int climaxCount, recoveryHp, counterattacks;
        private bool inClimax, waitingForCounter;
        private static readonly bool setpieceShots = Array.IndexOf(Environment.GetCommandLineArgs(), "-setpieceShots") >= 0;
        private static readonly bool lureCrownRay = Array.IndexOf(Environment.GetCommandLineArgs(), "-lureCrownRay") >= 0;
        private static int pendingClimaxBeat = -1;
        private static float captureClimaxAt;
        private bool sawFieldGate, sawFieldGuard, sawRayLock;
        private bool trackedCrownRay;

        internal static void ObserveClimaxBeat(int beat)
        {
            if (!setpieceShots) return;
            pendingClimaxBeat = beat;
            captureClimaxAt = Time.time + .16f;
        }

        private void MeasureBattle()
        {
            if (!auditBoss) return;
            if (auditBoss.Fighting)
            {
                if (!battleTimed)
                {
                    battleTimed = true;
                    battleStartedAt = Time.time;
                    bossAttacks = climaxCount = counterattacks = 0;
                    inClimax = waitingForCounter = false;
                    Debug.Log($"BATTLE ENTRY chapter={auditChapter} health={auditBoss.CurrentHealth}/{auditBoss.MaxHealth} time={Time.time:F2}");
                }
                if (auditBoss.ClimaxActive && !inClimax)
                {
                    climaxCount++;
                    inClimax = true;
                }
                if (inClimax && auditBoss.Window)
                {
                    inClimax = false;
                    waitingForCounter = true;
                    recoveryHp = auditBoss.CurrentHealth;
                }
                if (waitingForCounter && auditBoss.Window && auditBoss.CurrentHealth < recoveryHp)
                {
                    counterattacks++;
                    waitingForCounter = false;
                    Debug.Log($"CLIMAX COUNTER chapter={auditChapter} time={Time.time:F2} health={recoveryHp}->{auditBoss.CurrentHealth} elapsed={Time.time-battleStartedAt:F2}");
                }
                if (waitingForCounter && !auditBoss.Window) waitingForCounter = false;
                if (auditBoss.Attacking && !attackObserved) bossAttacks++;
                attackObserved = auditBoss.Attacking;
            }
            else if (battleTimed)
            {
                Debug.Log($"CLIMAX RESULT chapter={auditChapter} casts={climaxCount} counters={counterattacks} health={auditBoss.CurrentHealth} time={Time.time:F2}");
                Debug.Log($"BATTLE SAMPLE chapter={auditChapter} seconds={Time.time-battleStartedAt:F2} attacks={bossAttacks} remaining={auditBoss.CurrentHealth}");
                battleTimed = attackObserved = false;
            }
        }

        private bool AuditFreeCombat(CampaignStage stage)
        {
            if (stage.Record == null) return true;
            if (stage.chapter != auditChapter)
            {
                auditChapter = stage.chapter;
                if (stage.Record.spiritMask != ArrivalMasks[auditChapter])
                {
                    Debug.LogError($"FREE COMBAT chapter={auditChapter} unexpected arrival mask={stage.Record.spiritMask}");
                    return false;
                }
                Debug.Log($"FREE COMBAT arrival chapter={auditChapter} mask={stage.Record.spiritMask}");
                auditBoss = stage.GetComponentInChildren<CampaignBoss>();
                recordedHealth = false;
            }
            MeasureBattle();
            if (setpieceShots && stage.Body)
            {
                if (auditBoss && stage.chapter == 7)
                {
                    if (auditBoss.IsAimingRay) trackedCrownRay = true;
                    if (trackedCrownRay && !sawRayLock && !auditBoss.IsAimingRay)
                    {
                        Capture(stage, "GuardianSetpiece/Climax/chapter-7-ray-lock", observation: true);
                        sawRayLock = true;
                    }
                }
                float x = stage.Body.position.x;
                if (!sawFieldGuard && stage.chapter == 1 && x >= 86 && x < 87)
                {
                    Capture(stage, "GuardianSetpiece/Field/chapter-1-guard", observation: true);
                    sawFieldGuard = true;
                }
                if (!sawFieldGate && stage.chapter == 3 && x >= 84 && x < 85)
                {
                    Capture(stage, "GuardianSetpiece/Field/chapter-3-forge", observation: true);
                    sawFieldGate = true;
                }
            }
            if (pendingClimaxBeat >= 0 && Time.time >= captureClimaxAt)
            {
                Capture(stage, $"GuardianSetpiece/Climax/chapter-{stage.chapter}-beat-{pendingClimaxBeat}", observation: true);
                pendingClimaxBeat = -1;
            }
            if (!recordedHealth && auditBoss && auditBoss.Fighting &&
                auditBoss.CurrentHealth > 0 && auditBoss.CurrentHealth < auditBoss.MaxHealth)
            {
                // Capture the first visible hit on this guardian, excluding field enemies.
                var hit = Array.Find(stage.GetComponentsInChildren<CampaignHitFeedback>(),
                    feedback => feedback.Target == auditBoss && feedback.Amount > 0);
                if (!hit) return true;
                recordedHealth = true;
                woundedBosses++;
                Capture(stage, "FreeCombat/health-" + auditChapter, observation: true);
                Debug.Log($"FREE COMBAT visible damage chapter={auditChapter} hp={auditBoss.CurrentHealth}/{auditBoss.MaxHealth}");
            }
            int expectedBosses = diagnosticChapter > 0 ? 1 : 7;
            if (!stage.Record.complete || woundedBosses == expectedBosses) return true;
            Debug.LogError("FREE COMBAT missing damaged bosses: " + woundedBosses);
            return false;
        }
    }
}
#endif
