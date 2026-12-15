#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpiritRuins.Campaign
{
    public sealed class CampaignEncounterAudit : MonoBehaviour
    {
        private int step;
        private long revisionBeforeKills;
        private float waitUntil, began;
        private const string GoldId="2.2.27";

        public static void Run()
        {
            if(!Requested())throw new InvalidOperationException("Pass -fieldAudit to use the isolated audit save.");
            EditorSceneManager.OpenScene("Assets/Scenes/Campaign/"+CampaignStage.Scenes[0]+".unity");
            EditorApplication.EnterPlaymode();
        }

        private static bool Requested() => Array.IndexOf(Environment.GetCommandLineArgs(),"-fieldAudit")>=0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void StartAudit()
        {
            if(!Requested())return;
            CampaignInput.Replay=true;
            Time.captureDeltaTime=.02f;
            var fresh=new CampaignRecord();
            fresh.Flag("intro0");
            fresh.Write();
            var runner=new GameObject("Field encounter audit");
            DontDestroyOnLoad(runner);
            runner.AddComponent<CampaignEncounterAudit>();
        }

        private static void Require(bool condition,string detail)
        {
            if(!condition)throw new InvalidOperationException(detail);
        }

        private void MoveTo(int next,float delay=.16f)
        {
            step=next;
            waitUntil=Time.unscaledTime+delay;
        }

        private void Update()
        {
            if(began==0){began=Time.unscaledTime;MoveTo(0);}
            if(Time.unscaledTime<waitUntil)return;
            try
            {
                Require(Time.unscaledTime-began<30,"timeout at step "+step);
                var stage=FindObjectOfType<CampaignStage>();
                if(!stage || !stage.Body || stage.SavePending)return;
                Tick(stage);
            }
            catch(Exception error)
            {
                Debug.LogError("FIELD AUDIT FAIL step "+step+" "+error);
                enabled=false;
                EditorApplication.Exit(4);
            }
        }

        private void Tick(CampaignStage stage)
        {
            var rooms=stage.GetComponentsInChildren<CampaignEncounter>();
            if(step<3)
            {
                var drill=rooms.Single(r=>r.Mandatory);
                switch(step)
                {
                    case 0:
                        stage.Body.position=(Vector2)drill.guard.transform.position+Vector2.up*.94f;
                        stage.Body.velocity=Vector2.down*5;
                        MoveTo(1,.35f);return;
                    case 1:
                        Require(drill.Cleared && !drill.barrier.enabled && !drill.guard.gameObject.activeSelf,"tutorial fall did not defeat guard/open shutter");
                        stage.RestartCheckpoint();
                        MoveTo(2,1.6f);return;
                    case 2:
                        Require(!drill.guard.gameObject.activeSelf && !drill.barrier.enabled,"tutorial target resurrected after clear");
                        Debug.Log("FIELD AUDIT tutorial stomp and retry passed");
                        new CampaignRecord{chapter=2,unlocked=2,equipped=2}.Write();
                        SceneManager.LoadScene(CampaignStage.Scenes[2]);
                        MoveTo(3);return;
                }
            }
            var sentry=rooms.Single(r=>r.Mandatory);
            var bounty=rooms.Single(r=>!r.Mandatory);
            var coins=stage.GetComponentsInChildren<CampaignPickup>(true).Where(p=>p.id==GoldId).ToArray();
            switch(step)
            {
                case 3:
                    Require(!sentry.Cleared && sentry.barrier.enabled && coins.Length==0,"fresh room/reward incorrect");
                    Require(sentry.sluiceSteps && !sentry.sluiceSteps.gameObject.activeInHierarchy,"sluice stepping stones surfaced before guard defeat");
                    sentry.trap.Telegraph();
                    Require(sentry.trap.discharge.enabled,"discharge not visible");
                    revisionBeforeKills=stage.Record.revision;
                    Require(sentry.guard.ReceiveSpell(1),"guard spell kill failed");
                    Require(bounty.guard.ReceiveSpell(1),"bounty spell kill failed");
                    Require(!bounty.guard.ReceiveSpell(1),"defeated target accepted another hit");
                    MoveTo(4);break;
                case 4:
                    Require(sentry.Cleared && bounty.Cleared && CampaignRecord.Read().revision==revisionBeforeKills+1,
                        "same-frame guard and bounty did not commit in one generation");
                    Require(!sentry.trap.discharge.enabled && !sentry.barrier.enabled,"trap or shutter live after kill");
                    Require(sentry.sluiceSteps.GetComponentsInChildren<BoxCollider2D>().Length==2,"two walkable sluice stones must surface");
                    Debug.Log("FIELD AUDIT two encounters merged in one durable generation; sluice stones surfaced after defeat");
                    Require(coins.Length==1 && coins[0].gameObject.activeSelf,"defeat did not spawn exactly one gold");
                    stage.RestartCheckpoint();
                    MoveTo(5);break;
                case 5:
                    Require(!sentry.guard.gameObject.activeSelf && !bounty.guard.gameObject.activeSelf && !sentry.barrier.enabled,"guards or shutter resurrected on retry");
                    Require(coins.Length==1 && coins[0].gameObject.activeSelf,"unclaimed reward lost or duplicated on retry");
                    SceneManager.LoadScene(CampaignStage.Scenes[2]);
                    MoveTo(6);break;
                case 6:
                    Require(sentry.Cleared && bounty.Cleared && !sentry.barrier.enabled && !sentry.guard.gameObject.activeSelf && !bounty.guard.gameObject.activeSelf,"completed rooms lost on reload");
                    Require(coins.Length==1 && coins[0].gameObject.activeSelf,"unclaimed drop not restored on reload");
                    stage.Body.position=bounty.rewardPosition-Vector2.up*.44f;
                    stage.Body.velocity=Vector2.zero;
                    MoveTo(7);break;
                case 7:
                    Require(stage.Record.collected.Count(id=>id==GoldId)==1 && !coins[0].gameObject.activeSelf,"pickup unavailable or duplicate credit");
                    stage.RestartCheckpoint();
                    MoveTo(8);break;
                case 8:
                    Require(coins.Length==1 && !coins[0].gameObject.activeSelf,"claimed gold respawned on retry");
                    SceneManager.LoadScene(CampaignStage.Scenes[2]);
                    MoveTo(9);break;
                case 9:
                    Require(coins.Length==0 && stage.Record.collected.Count(id=>id==GoldId)==1,"duplicate reward on reload");
                    Debug.Log("FIELD AUDIT PASS guard kill, trap shutdown, retry, unclaimed reload, single pickup, claimed reload");
                    enabled=false;
                    EditorApplication.Exit(0);break;
            }
        }
    }
}
#endif
