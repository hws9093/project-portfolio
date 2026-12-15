#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using System.Collections;
using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed partial class CampaignTrial
    {
        private bool deviceMatrix, devicesStarted;

        private bool ProbeTrapDevices(CampaignStage stage)
        {
            if(devicesStarted)return true;
            if(!stage.Body || stage.SavePending || stage.InConversation || Time.timeScale<=0)return false;
            devicesStarted=true;
            StartCoroutine(CheckTrapDevices(stage));
            return true;
        }

        private static void CheckTrap(bool passed,string detail)
        {
            if(passed)return;
            Debug.LogError("DEVICE MATRIX FAIL "+detail);
            Finish(4);
            throw new InvalidOperationException(detail);
        }

        private static IEnumerator WaitForDeathAndRetry(CampaignStage stage,string label,float timeout)
        {
            float deadline=Time.unscaledTime+timeout;
            while(!stage.DyingForAudit && Time.unscaledTime<deadline)yield return null;
            CheckTrap(stage.DyingForAudit,label+" exposure caused no death");
            deadline=Time.unscaledTime+2;
            while(stage.DyingForAudit && Time.unscaledTime<deadline)yield return null;
            CheckTrap(!stage.DyingForAudit,label+" failed to return to checkpoint");
            yield return new WaitForSeconds(.55f);
        }

        private static Vector2 BodyAtCenter(CampaignStage stage,Vector2 target) =>
            target-((Vector2)stage.HeroCollider.bounds.center-stage.Body.position);

        private static IEnumerator CheckTrapDevices(CampaignStage stage)
        {
            yield return new WaitForSeconds(.55f);
            var constraints=stage.Body.constraints;
            // Keep unrelated attacks out of an isolated contact measurement.
            foreach(var enemy in stage.GetComponentsInChildren<CampaignEnemy>())enemy.enabled=false;
            var vents=stage.GetComponentsInChildren<SteamDamage>();
            var sentries=stage.GetComponentsInChildren<CampaignFieldTrap>();
            CheckTrap(vents.Length+sentries.Length>0,"chapter has no authored devices");
            foreach(var vent in vents)
            {
                var device=Array.Find(stage.GetComponentsInChildren<CampaignDevice>(),d=>d.surface==vent.gameObject);
                CheckTrap(device,"missing steam source");
                // The second vent is normally reached after clearing its paired mechanism.
                if(device.routeGate)stage.Record.Flag(device.routeGate.id);
                var area=vent.GetComponent<PolygonCollider2D>();
                CheckTrap(area && area.enabled,device.id+" has no painted steam trigger");
                Vector2 exposed=BodyAtCenter(stage,area.bounds.center);
                HoldFoot(stage,exposed);
                yield return WaitForDeathAndRetry(stage,device.id+" hot steam",.22f);
                Vector2 castFrom=(Vector2)device.transform.position+new Vector2(-1.5f,-.45f);
                HoldFoot(stage,castFrom);
                CheckTrap(device.InRange(1),device.id+" water cast out of reach");
                FieldStrike.Launch(stage,Array.Empty<CampaignEnemy>(),null,stage.spellEffects[1],2,1,device);
                yield return new WaitForSeconds(.32f);
                CheckTrap(device.Active && !vent.gameObject.activeSelf,device.id+" bolt did not cool steam");
                HoldFoot(stage,exposed);
                yield return new WaitForSeconds(.6f);
                CheckTrap(!stage.DyingForAudit && device.Active,device.id+" cooled steam still harmful");
                yield return WaitForDeathAndRetry(stage,device.id+" reheated steam",3.3f);
                Debug.Log("DEVICE MATRIX STEAM PASS "+device.id+" hot/cool/rearm");
            }
            foreach(var trap in sentries)
            {
                var room=Array.Find(stage.GetComponentsInChildren<CampaignEncounter>(),r=>r.trap==trap);
                CheckTrap(room && trap.danger && !room.Cleared,trap.name+" missing guard or painted zone");
                Vector2 exposed=BodyAtCenter(stage,trap.discharge.bounds.center);
                HoldFoot(stage,exposed);
                trap.Telegraph();
                yield return new WaitForSeconds(.65f);
                CheckTrap(trap.discharge.enabled && !trap.danger.enabled && !stage.DyingForAudit,trap.name+" warning damaged hero");
                yield return WaitForDeathAndRetry(stage,trap.name+" live discharge",.6f);
                Vector2 outside=exposed+Vector2.up*(trap.discharge.bounds.size.y+1.2f);
                HoldFoot(stage,outside);
                trap.Telegraph();
                yield return new WaitForSeconds(1.08f);
                CheckTrap(trap.danger.enabled && !stage.DyingForAudit,trap.name+" overhead near miss");
                room.guard.enabled=true;
                CheckTrap(room.guard.ReceiveSpell(CampaignEnemy.WeaknessOf(room.guard.element)),trap.name+" ordinary guard hit rejected");
                float deadline=Time.unscaledTime+.22f;
                while(!room.Cleared && Time.unscaledTime<deadline)yield return null;
                CheckTrap(room.Cleared && !trap.discharge.enabled && !trap.danger.enabled,trap.name+" guard kill did not interrupt active attack");
                HoldFoot(stage,exposed);
                yield return new WaitForSeconds(.6f);
                CheckTrap(!stage.DyingForAudit,trap.name+" interrupted zone caused damage");
                Debug.Log("DEVICE MATRIX DISCHARGE PASS "+trap.name+" warn/hit/near-miss/kill");
            }
            stage.Body.constraints=constraints;
            Debug.Log($"DEVICE MATRIX PASS chapter={stage.chapter} vents={vents.Length} sentries={sentries.Length}");
            Finish(0);
        }
    }
}
#endif
