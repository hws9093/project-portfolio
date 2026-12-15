#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed partial class CampaignTrial
    {
        private static readonly bool climaxStillProbe =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-climaxStillProbe") >= 0;
        private static bool inputsReleased;
        private static Vector2 releasePosition;
        private CampaignBoss stillBoss;
        private float? firstSafeColumn;

        private bool ProbeClimaxStillness(CampaignStage stage)
        {
            if (!climaxStillProbe || stage.chapter != 5 || !stage.Body) return false;
            if (!stillBoss) stillBoss = stage.GetComponentInChildren<CampaignBoss>();
            if (!stillBoss || !stillBoss.ClimaxActive)
            {
                if (inputsReleased) { Debug.LogError("CLIMAX STILL FAIL survived the columns"); Finish(4); }
                firstSafeColumn = null;
                return false;
            }
            float safe = stillBoss.ClimaxRefugeX(stage.Body.position.x);
            if (!firstSafeColumn.HasValue) firstSafeColumn = safe;
            if (Mathf.Abs(safe - firstSafeColumn.Value) < 1 && !inputsReleased) return false;
            if (!inputsReleased)
            {
                releasePosition = stage.Body.position;
                inputsReleased = true;
                Debug.Log($"CLIMAX STILL released chapter=5 position={releasePosition} formerSafe={firstSafeColumn:F2} nextSafe={safe:F2}");
            }
            // Update already released every replay key and axis. Physics and real hazards continue.
            return true;
        }

        internal static void RecordClimaxDeath(CampaignStage stage, int beat)
        {
            if (!climaxStillProbe) return;
            float drift = Vector2.Distance(stage.Body.position, releasePosition);
            bool valid = stage.chapter == 5 && inputsReleased && beat == 2 && drift < .60f;
            Debug.Log($"CLIMAX STILL {(valid ? "PASS" : "FAIL")} chapter={stage.chapter} beat={beat} drift={drift:F3} death={stage.DyingForAudit}");
            Finish(valid ? 0 : 4);
        }
    }
}
#endif
