#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpiritRuins.Campaign
{
    // Observe the ordinary command-line input replay before it makes its next move.
    // Only damage at the chosen sample is injected. Character movement, checkpoint
    // saving, the death sequence and the return trip all use normal game systems.
    [DefaultExecutionOrder(-1000)]
    public sealed class CampaignRetryPacingAudit : MonoBehaviour
    {
        private CampaignStage stage;
        private CampaignBoss boss;
        private int chapter,segment,checkpoint,extraDeaths;
        private int requestedSegment=-1;
        private bool seededSegment;
        private float clock,deathTime,respawnTime,lastRespawnTime,deathX,nextSample;
        private bool returning,wasDead;
        internal bool Returning => returning;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            string[] args=Environment.GetCommandLineArgs();
            if(Array.IndexOf(args,"-retryPacing")<0)return;
            var option=Array.Find(args,arg=>arg.StartsWith("-specChapter="));
            if(option==null || !int.TryParse(option.Substring(13),out var chapter) || chapter<0 || chapter>7)
                throw new ArgumentException("Use -retryPacing with -campaignTrial -specAudit -specChapter=0..7");
            var go=new GameObject("Retry travel observer");
            DontDestroyOnLoad(go);
            var observer=go.AddComponent<CampaignRetryPacingAudit>();
            observer.chapter=chapter;
            var one=Array.Find(args,arg=>arg.StartsWith("-retrySegment="));
            if(one!=null && (!int.TryParse(one.Substring("-retrySegment=".Length),out observer.requestedSegment) ||
                observer.requestedSegment<0 || observer.requestedSegment>CampaignRecord.Checkpoints[chapter].Length))
                throw new ArgumentException("Select an existing checkpoint segment");
        }

        private void Complete(bool success,string message)
        {
            enabled=false;
            if(success)Debug.Log(message);else Debug.LogError(message);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(success?0:4);
#else
            Application.Quit(success?0:4);
#endif
        }

        private void Update()
        {
            // Fast headless players can advance hundreds of simulated physics ticks
            // per wall-clock second. During a paused fade the game itself uses unscaled dt.
            clock+=Time.timeScale>0?Time.deltaTime:Time.unscaledDeltaTime;
            // The title fade restores the destination's time scale when it finishes.
            // A chapter's intro can legitimately leave that old scene paused.
            if(CampaignSceneTransition.Busy)return;
            if(!stage)
            {
                var candidate=FindObjectOfType<CampaignStage>();
                if(!candidate)return;
                if(candidate.chapter!=chapter){Complete(false,"RETRY PACING FAIL advanced without completing samples");return;}
                if(requestedSegment>=0 && !seededSegment)
                {
                    segment=requestedSegment;
                    seededSegment=true;
                    if(segment>0)
                    {
                        // Start just this independent sample in a checkpoint save with the
                        // completed objectives behind it. The measured return is still driven.
                        var save=candidate.Record.Copy();
                        int cp=candidate.checkpoints[segment-1];
                        save.checkpoint=cp;
                        save.Flag("intro"+chapter);
                        if(chapter>0 && chapter<7 && cp>CampaignStage.RescueColumns[chapter])
                        {
                            save.unlocked=chapter;
                            if(save.HasSpirit(chapter))save.equipped=chapter;
                            save.Flag("rescued"+chapter);
                            save.Flag("firstSkillHint"+chapter);
                            if(cp>=CampaignStage.MemoryColumns[chapter])save.Flag("clue"+chapter);
                        }
                        foreach(var g in candidate.GetComponentsInChildren<CampaignGate>())
                            if(g.transform.position.x<cp+.5f)save.Flag(g.id);
                        foreach(var d in candidate.GetComponentsInChildren<CampaignDevice>())
                            if(d.transform.position.x<cp+.5f){save.Flag(d.id+".used");if(d.element==3)save.Flag(d.id);}
                        foreach(var r in candidate.GetComponentsInChildren<CampaignEncounter>())
                            if(r.Mandatory && r.GateX<cp+.5f)save.Flag(r.recordKey);
                        save.Write();
                        Time.timeScale=1;
                        SceneManager.LoadScene(CampaignStage.Scenes[chapter]);
                        return;
                    }
                }
                stage=candidate;
                boss=stage.GetComponentInChildren<CampaignBoss>();
            }
            if(!stage.Body || stage.Record==null || CampaignSceneTransition.Busy)return;
            bool dead=stage.DyingForAudit;
            float x=stage.Body.position.x;
            bool arena=segment==stage.checkpoints.Length && boss;
            if((!returning || respawnTime>=0 && extraDeaths==0) && !dead && clock>=nextSample && Time.timeScale>0)
            {
                nextSample=clock+.12f;
                Debug.Log($"RETRY TRACE C{chapter} leg={segment} ret={returning} t={Time.time:F2} p={stage.Body.position} v={stage.Body.velocity} ground={stage.Motor.IsGrounded} element={stage.ActiveElement} axis={CampaignInput.AxisValue} space={CampaignInput.Held.Contains(KeyCode.Space)}");
            }
            float sampleX=segment<stage.checkpoints.Length?stage.checkpoints[segment]-2.25f:stage.length-5f;
            // Sample the approach before a story pickup can suspend damage or advance
            // the save past the checkpoint. The second leg still covers the full corridor.
            if(segment==0 && chapter>=1 && chapter<=6)sampleX=Mathf.Min(sampleX,CampaignStage.RescueColumns[chapter]-3f);
            if(returning)
            {
                if(!wasDead && dead)
                {
                    extraDeaths++;
                    Debug.Log($"RETRY PACING FALL C{chapter} segment={segment} at={stage.Body.position} elapsed={clock-deathTime:F2}");
                }
                if(wasDead && !dead)
                {
                    lastRespawnTime=clock;
                    if(respawnTime<0)respawnTime=clock;
                    if(Mathf.Abs(x-checkpoint-.5f)>.35f)
                    {
                        Complete(false,$"RETRY PACING FAIL C{chapter} expected cp={checkpoint} reappeared={x:F2}");
                        return;
                    }
                }
                if(!dead && respawnTime>=0 && (arena?boss.Fighting:x>=deathX-.07f))
                {
                    float now=clock;
                    Debug.Log($"RETRY PACING CASE C{chapter} segment={segment} cp={checkpoint} target={(arena?"boss":"field")} x={deathX:F2} fade={respawnTime-deathTime:F2} travel={now-respawnTime:F2} total={now-deathTime:F2} lastRun={now-lastRespawnTime:F2} repeatDeaths={extraDeaths}");
                    returning=false;
                    segment++;
                    if(requestedSegment>=0 || segment>stage.checkpoints.Length)
                        Complete(true,$"RETRY PACING PASS C{chapter} samples={(requestedSegment>=0?1:segment)}");
                }
                else if(clock-deathTime>115)
                    Complete(false,$"RETRY PACING FAIL C{chapter} segment={segment} cp={checkpoint} target={deathX:F2} current={x:F2} repeatDeaths={extraDeaths}");
            }
            else if(!dead && Time.timeScale>0 && !stage.InConversation && !stage.SavePending &&
                    (arena?boss.Fighting:x>=sampleX))
            {
                checkpoint=stage.Record.checkpoint;
                if(!arena && segment<stage.checkpoints.Length && checkpoint>=stage.checkpoints[segment])
                {
                    Complete(false,$"RETRY PACING FAIL sample crossed its next checkpoint at {x:F2}");
                    return;
                }
                stage.Hurt();
                if(stage.DyingForAudit)
                {
                    returning=true;
                    deathX=x;
                    deathTime=clock;
                    respawnTime=-1;
                    extraDeaths=0;
                    dead=true;
                    Debug.Log($"RETRY PACING DOWN C{chapter} segment={segment} cp={checkpoint} x={deathX:F2}");
                }
            }
            wasDead=dead;
        }
    }
}
#endif
