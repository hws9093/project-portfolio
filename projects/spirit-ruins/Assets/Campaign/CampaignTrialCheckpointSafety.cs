#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpiritRuins.Campaign
{
    public sealed partial class CampaignEnemy
    {
        internal bool AimingAtSpawn => currentPhase == EnemyPhase.Windup || currentPhase == EnemyPhase.Attack;
    }

    public sealed partial class CampaignTrial
    {
        private bool checkpointSafety,safetyStarted,vesselRoute;

        private bool ProbeCheckpointSafety(CampaignStage stage)
        {
            if(safetyStarted)return true;
            if(!stage.Body || stage.InConversation || stage.SavePending)return false;
            safetyStarted=true;
            StartCoroutine(CheckCheckpointPlacement(stage));
            return true;
        }

        private static IEnumerator CheckCheckpointPlacement(CampaignStage initial)
        {
            int chapter=initial.chapter;
            var columns=new List<int>{2};
            columns.AddRange(initial.checkpoints);
            int failed=0;
            foreach(int column in columns)
            {
                // Recreate a normally cleared route behind this save; ahead stays live.
                var current=FindObjectOfType<CampaignStage>();
                while(current.SavePending)yield return null;
                var slot=new CampaignRecord{chapter=chapter,checkpoint=column,spiritMask=CampaignRecord.EntrySpirits(chapter),
                    unlocked=Mathf.Max(0,chapter-1),equipped=chapter==0?0:CampaignEnemy.WeaknessOf(Mathf.Min(chapter,6))};
                if(chapter==7)slot.equipped=6;
                slot.Flag("intro"+chapter);
                slot.Flag("firstSkillHint"+chapter);
                if(chapter>0 && chapter<7 && column>CampaignStage.RescueColumns[chapter])
                {
                    slot.unlocked=chapter;
                    slot.Flag("rescued"+chapter);
                    slot.Flag("clue"+chapter);
                }
                foreach(var gate in current.GetComponentsInChildren<CampaignGate>())
                    if(gate.transform.position.x<column+.5f)slot.Flag(gate.id);
                foreach(var room in current.GetComponentsInChildren<CampaignEncounter>())
                    if(room.Mandatory && room.GateX<column+.5f)slot.Flag(room.recordKey);
                slot.Write();
                var disk=CampaignRecord.Read();
                bool saved=disk.runId==slot.runId && disk.checkpoint==column && disk.chapter==chapter;
                Time.timeScale=1;
                SceneManager.LoadScene(CampaignStage.Scenes[chapter]);
                yield return null;
                var stage=FindObjectOfType<CampaignStage>();
                var faults=new HashSet<string>();
                if(!saved || stage.Record.runId!=slot.runId || stage.Record.checkpoint!=column)faults.Add("disk resume");
                var enemies=stage.GetComponentsInChildren<CampaignEnemy>();
                var boss=stage.GetComponentInChildren<CampaignBoss>();
                var danger=new List<Collider2D>();
                foreach(var spike in stage.GetComponentsInChildren<CampaignSpikes>())danger.Add(spike.GetComponent<Collider2D>());
                foreach(var vent in stage.GetComponentsInChildren<SteamDamage>())danger.Add(vent.GetComponent<Collider2D>());
                foreach(var trap in stage.GetComponentsInChildren<CampaignFieldTrap>())danger.Add(trap.danger);
                foreach(var gate in stage.GetComponentsInChildren<CampaignGate>())danger.Add(gate.GetComponent<Collider2D>());
                foreach(var room in stage.GetComponentsInChildren<CampaignEncounter>())if(room.barrier)danger.Add(room.barrier);
                float minEnemy=999f;
                string supportName="";
                for(int attempt=0;attempt<2;attempt++)
                {
                    if(attempt==1)stage.RestartCheckpoint();
                    float start=Time.unscaledTime;
                    while(Time.unscaledTime-start<(attempt==0?6f:2.5f))
                    {
                        yield return null;
                        if(stage.DyingForAudit){faults.Add("idle death");break;}
                        if(stage.InConversation){faults.Add("spawn triggered story");break;}
                        Vector2 foot=stage.Body.position;
                        if(foot.y< -4.8f){faults.Add("fall");break;}
                        if(Mathf.Abs(foot.x-column-.5f)>.26f)faults.Add("horizontal drift");
                        if(boss && (boss.Fighting || boss.entrance && boss.entrance.Sealed))faults.Add("arena active");
                        foreach(var collider in danger)
                            if(collider && collider.isActiveAndEnabled && collider.Distance(stage.HeroCollider).isOverlapped)
                                faults.Add("overlap "+collider.name);
                        foreach(var enemy in enemies)
                        {
                            if(!enemy || !enemy.isActiveAndEnabled)continue;
                            minEnemy=Mathf.Min(minEnemy,Vector2.Distance(enemy.transform.position,foot+Vector2.up*.44f));
                            if(enemy.AimingAtSpawn)faults.Add("aggro "+enemy.mapColumn);
                        }
                        if(Time.unscaledTime-start<.5f)continue;
                        var support=Physics2D.Raycast(foot+Vector2.up*.18f,Vector2.down,.45f,LayerMask.GetMask("Platform"));
                        if(!stage.Motor.IsGrounded || !support || support.normal.y<.65f)faults.Add("no walkable floor");
                        else supportName=support.collider.name;
                    }
                    if(faults.Count>0)break;
                }
                if(chapter>0 && column==columns[columns.Count-1] &&
                    (!boss || !boss.entrance || stage.Body.position.x>=boss.entrance.transform.position.x))
                    faults.Add("resume inside arena");
                if(faults.Count>0)failed++;
                Debug.Log($"CHECKPOINT CASE {(faults.Count==0?"PASS":"FAIL")} chapter={chapter} cp={column} landing={stage.Body.position} floor={supportName} minEnemy={minEnemy:F2} concerns={string.Join(",",faults)}");
            }
            Debug.Log($"CHECKPOINT MATRIX {(failed==0?"PASS":"FAIL")} chapter={chapter} cases={columns.Count} failed={failed}");
            Finish(failed==0?0:4);
        }
    }
}
#endif
