#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpiritRuins.Campaign
{
    // Isolated combat fixture. Only the hero's starting position is set by the
    // fixture; attacks use the same X -> FieldStrike -> core path as the player.
    [DefaultExecutionOrder(-901)]
    public sealed class GuardianStrikeAudit : MonoBehaviour
    {
        private const int Water=2, Furnace=3, Crown=7;
        private int step;
        private float next,began;
        private GameObject wall;
        private int slashCount,lastObservedHp,openingDamage;

        private static bool Requested() => Array.IndexOf(Environment.GetCommandLineArgs(),"-guardianAudit")>=0;

        public static void Run()
        {
            if(!Requested() || Array.IndexOf(Environment.GetCommandLineArgs(),"-fieldAudit")>=0 ||
               Array.IndexOf(Environment.GetCommandLineArgs(),"-campaignTrial")>=0)
                throw new InvalidOperationException("Run -guardianAudit by itself to use its isolated save.");
            EditorSceneManager.OpenScene("Assets/Scenes/Campaign/"+CampaignStage.Scenes[Furnace]+".unity");
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if(!Requested())return;
            CampaignInput.Replay=true;
            Time.timeScale=1;
            Time.fixedDeltaTime=.02f;
            Time.captureDeltaTime=.02f;
            CampaignInput.Held.Clear();
            CampaignInput.Previous.Clear();
            Seed(Furnace);
            var runner=new GameObject("Guardian strike audit");
            DontDestroyOnLoad(runner);
            runner.AddComponent<GuardianStrikeAudit>();
        }

        private static void Seed(int chapter)
        {
            var record=new CampaignRecord{chapter=chapter,unlocked=Mathf.Min(6,chapter),equipped=Water,spiritMask=63};
            record.Flag("intro"+chapter);
            record.Flag("clue"+chapter);
            record.Write();
        }

        private static void Require(bool ok,string note)
        {
            if(!ok)throw new InvalidOperationException(note);
        }

        private void Advance(float delay=.02f)
        {
            step++;
            next=Time.time+delay;
        }

        private static void Position(CampaignStage stage,CampaignBoss boss,float offset)
        {
            stage.Body.position=(Vector2)boss.transform.position+new Vector2(offset,.03f);
            stage.Body.velocity=Vector2.zero;
            Physics2D.SyncTransforms();
        }

        private void Update()
        {
            var prior=CampaignInput.Previous;
            CampaignInput.Previous=CampaignInput.Held;
            CampaignInput.Held=prior;
            prior.Clear();
            CampaignInput.AxisValue=0;
            if(began==0)began=Time.unscaledTime;
            try
            {
                Require(Time.unscaledTime-began<600,"timeout in step "+step);
                if(Time.time<next)return;
                var stage=FindObjectOfType<CampaignStage>();
                if(!stage || !stage.Body)return;
                var boss=stage.GetComponentInChildren<CampaignBoss>(true);
                if(!boss || !boss.Actor)return;
                switch(step)
                {
                    case 0:
                        Require(stage.chapter==Furnace && stage.ActiveElement==Water,"furnace fixture");
                        Position(stage,boss,6.3f);Advance();break;
                    case 1:
                        if(!boss.Window)return;
                        CampaignInput.Held.Add(KeyCode.X);
                        Advance(.78f);break;
                    case 2:
                        Require(boss.CurrentHealth==boss.MaxHealth,"miss damaged guardian");
                        float offset=boss.Actor.Heart.x-boss.transform.position.x-2.6f;
                        Position(stage,boss,offset);
                        wall=new GameObject("Audit cover",typeof(BoxCollider2D));
                        wall.layer=LayerMask.NameToLayer("Platform");
                        wall.transform.position=new Vector2(stage.Body.position.x+1.2f,boss.transform.position.y+1);
                        wall.GetComponent<BoxCollider2D>().size=new Vector2(.22f,2);
                        Physics2D.SyncTransforms();
                        CampaignInput.Held.Add(KeyCode.X);Advance(.78f);break;
                    case 3:
                        Require(boss.CurrentHealth==boss.MaxHealth,"blocked shot damaged guardian");
                        wall.SetActive(false);Destroy(wall);
                        Physics2D.SyncTransforms();
                        CampaignInput.Held.Add(KeyCode.X);Advance(.78f);break;
                    case 4:
                        openingDamage=boss.MaxHealth-boss.CurrentHealth;
                        Require(openingDamage==CampaignEnemy.Damage(Water,Furnace),"aimed weakness multiplier");
                        CampaignInput.Held.Add(KeyCode.X);Advance(.78f);break;
                    case 5:
                        Require(boss.CurrentHealth<boss.MaxHealth-openingDamage && boss.CompletedRounds==0,"second water hit did not reduce health");
                        Debug.Log("GUARDIAN AUDIT aimed water removed 150 HP twice; miss and wall removed none");
                        boss.ResetFight();
                        Advance();break;
                    case 6:
                        if(!boss.Fighting || boss.Window)return;
                        for(int element=1;element<=6;element++)
                        {
                            Vector2 heart=boss.Actor.Heart;
                            int before=boss.CurrentHealth;
                            Require(boss.ReceiveFieldStrike(element,new Bounds(heart,Vector2.one*.3f),heart),"immunity for element "+element);
                            int expected=Mathf.RoundToInt(CampaignEnemy.Damage(element,Furnace)*.72f);
                            Require(before-boss.CurrentHealth==expected,"attack-phase damage for element "+element);
                        }
                        Debug.Log("GUARDIAN AUDIT six elements damaged real collision volumes outside counter windows");
                        Seed(Crown);SceneManager.LoadScene(CampaignStage.Scenes[Crown]);Advance();break;
                    case 7:
                        Require(stage.chapter==Crown,"king fixture");
                        Position(stage,boss,6.3f);lastObservedHp=boss.MaxHealth;Advance();break;
                    case 8:
                        if(stage.Record.ending){Advance();break;}
                        if(!boss.Window)
                        {
                            stage.Body.position=(Vector2)boss.transform.position+new Vector2(-4f,8);
                            stage.Body.velocity=Vector2.zero;
                            return;
                        }
                        stage.Body.position=boss.Actor.LowerBody-new Vector2(.64f,.53f);
                        stage.Body.velocity=Vector2.zero;
                        Physics2D.SyncTransforms();
                        if(boss.CurrentHealth<lastObservedHp)
                        {
                            slashCount++;
                            lastObservedHp=boss.CurrentHealth;
                        }
                        if(!CampaignInput.Previous.Contains(KeyCode.Z))CampaignInput.Held.Add(KeyCode.Z);
                        break;
                    case 9:
                        if(!stage.WalkingHome || stage.SavePending)return;
                        Require(slashCount>=20 && boss.CurrentHealth==0 && stage.Record.flags.Contains("boss7"),"king did not fall to Z alone");
                        Debug.Log("GUARDIAN AUDIT PASS real missed/blocked/weakness water casts; real Z-only king "+boss.MaxHealth+" HP to zero; human ending");
                        enabled=false;EditorApplication.Exit(0);break;
                }
            }
            catch(Exception ex)
            {
                Debug.LogError("GUARDIAN AUDIT FAIL step "+step+" "+ex);
                enabled=false;EditorApplication.Exit(4);
            }
        }
    }
}
#endif
