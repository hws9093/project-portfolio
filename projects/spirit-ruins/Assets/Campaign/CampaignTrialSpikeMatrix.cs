#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using System.Collections;
using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed partial class CampaignTrial
    {
        private bool spikeMatrix, matrixStarted;

        private bool ProbeSpikeMatrix(CampaignStage s)
        {
            if(matrixStarted)return true;
            if(!s.Body || s.SavePending || s.InConversation || Time.timeScale<=0)return false;
            matrixStarted=true;
            StartCoroutine(CheckAuthoredSpikes(s));
            return true;
        }

        private static void CheckSpike(bool pass,string reason)
        {
            if(pass)return;
            Debug.LogError("SPIKE MATRIX FAIL "+reason);
            Finish(4);
            throw new InvalidOperationException(reason);
        }

        private static void HoldFoot(CampaignStage s,Vector2 foot)
        {
            var body=s.Body;
            s.Motor.ResetAtCheckpoint();
            body.constraints=RigidbodyConstraints2D.FreezeAll;
            body.position=foot;
            body.velocity=Vector2.zero;
            body.WakeUp();
            Physics2D.SyncTransforms();
            observedSpikeContact=null;
        }

        private static IEnumerator CheckAuthoredSpikes(CampaignStage s)
        {
            var traps=s.GetComponentsInChildren<CampaignSpikes>();
            CheckSpike(traps.Length>0,"missing authored spikes in chapter "+s.chapter);
            var constraints=s.Body.constraints;
            foreach(var trap in traps)
            {
                var center=(Vector2)trap.transform.position;
                // On the 16px tile the upper half is transparent. Row eight is the visible tip.
                Vector2 tip=center;
                int freeSide=Array.Exists(traps,other=>other!=trap &&
                    Mathf.Abs(other.transform.position.x-center.x-1)<.05f)?-1:1;
                for(int test=0;test<4;test++)
                {
                    // Let protection from the previous checkpoint return expire.
                    yield return new WaitForSeconds(.55f);
                    foreach(var enemy in s.GetComponentsInChildren<CampaignEnemy>())enemy.gameObject.SetActive(false);
                    Vector2 foot=tip;
                    switch(test)
                    {
                        case 0:foot.y+=.13f;break;             // Two pixels of air above the iron.
                        case 1:foot.y-=.025f;break;            // Tip just inside the sole.
                        case 2:foot+=new Vector2(freeSide*.47f,-.36f);break; // Exposed flank.
                        case 3:foot.y+=1.3f;break;             // Drop through the regular physics pipeline.
                    }
                    Vector2 from=s.Body.position;
                    HoldFoot(s,foot);
                    if(test==3)
                    {
                        s.Body.constraints=constraints;
                        s.Body.velocity=Vector2.down*9;
                    }
                    float deadline=Time.unscaledTime+(test==3?.65f:.16f);
                    while(!s.DyingForAudit && Time.unscaledTime<deadline)yield return null;
                    bool hit=observedSpikeContact==trap;
                    string label=$"chapter={s.chapter} trap={trap.name} case={test} contact={hit} dying={s.DyingForAudit} foot={foot} pos={s.Body.position}";
                    if(test==0)
                    {
                        CheckSpike(!hit && !s.DyingForAudit,label);
                        HoldFoot(s,from);
                        s.Body.constraints=constraints;
                    }
                    else
                    {
                        CheckSpike(hit && s.DyingForAudit,label);
                        s.Body.constraints=constraints;
                        deadline=Time.unscaledTime+2;
                        while(s.DyingForAudit && Time.unscaledTime<deadline)yield return null;
                        CheckSpike(!s.DyingForAudit && Mathf.Abs(s.Body.position.x-s.Record.checkpoint-.5f)<.20f,"checkpoint return "+label);
                    }
                    Debug.Log("SPIKE MATRIX CASE "+label);
                }
            }
            if(s.chapter==1)
            {
                yield return new WaitForSeconds(.55f);
                var fixture=new GameObject("Vessel for spike contact check");
                fixture.SetActive(false);
                var item=fixture.AddComponent<CampaignPickup>();
                item.kind=3;
                item.id="audit-spike-vessel";
                CheckSpike(s.Pickup(item),"vessel pickup rejected");
                UnityEngine.Object.Destroy(fixture);
                HoldFoot(s,(Vector2)traps[0].transform.position-Vector2.up*.18f);
                float timeout=Time.unscaledTime+.35f;
                while(!s.Motor.ControlsLocked && !s.DyingForAudit && Time.unscaledTime<timeout)yield return null;
                CheckSpike(observedSpikeContact==traps[0] && s.Motor.ControlsLocked && !s.DyingForAudit,"vessel failed to absorb first contact");
                float absorbedAt=Time.time;
                timeout=Time.unscaledTime+1.45f;
                while(!s.DyingForAudit && Time.unscaledTime<timeout)yield return null;
                float exposure=Time.time-absorbedAt;
                CheckSpike(s.DyingForAudit && exposure>.80f && exposure<1.2f,"continuous exposure after vessel, t="+exposure);
                s.Body.constraints=constraints;
                Debug.Log($"SPIKE MATRIX VESSEL PASS absorbed=1 sustainedDeathAfter={exposure:F2}");
            }
            Debug.Log($"SPIKE MATRIX PASS chapter={s.chapter} hazards={traps.Length} cases={traps.Length*4}");
            Finish(0);
        }
    }
}
#endif
