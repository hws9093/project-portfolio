#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpiritRuins.Campaign
{
    // Runs real device, projectile, motor and prefab AI components on a flat test strip
    // beside the campaign. The separate campaign trial exercises the authored route.
    public sealed class CampaignAbilityAudit : MonoBehaviour
    {
        private CampaignStage stage;
        private const float FloorY=6;
        private const float X=-42;
        private static readonly CampaignEnemy[] NoEnemies=new CampaignEnemy[0];
        private static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(),"-abilityAudit")>=0;
        public static void Run()
        {
            if(!Requested)throw new InvalidOperationException("Supply -abilityAudit.");
            EditorSceneManager.OpenScene("Assets/Scenes/Campaign/"+CampaignStage.Scenes[7]+".unity");
            EditorApplication.EnterPlaymode();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if(!Requested)return;
            CampaignInput.Replay=true;
            Time.captureDeltaTime=.02f;
            var record=new CampaignRecord{chapter=7,equipped=1,unlocked=6};
            record.Flag("intro7");
            record.Write();
            new GameObject("Ability audit").AddComponent<CampaignAbilityAudit>();
        }
        private static void Require(bool test,string message)
        {
            if(!test)throw new InvalidOperationException(message);
        }
        private IEnumerator Start()
        {
            // Drive nested enumerators here so a failing assertion exits batch mode.
            var work=new Stack<IEnumerator>();
            work.Push(Check());
            while(work.Count>0)
            {
                object current=null;
                try
                {
                    var currentWork=work.Peek();
                    if(!currentWork.MoveNext()){work.Pop();continue;}
                    current=currentWork.Current;
                    if(current is IEnumerator child){work.Push(child);continue;}
                }
                catch(Exception error){Debug.LogError("ABILITY AUDIT FAIL "+error);EditorApplication.Exit(4);yield break;}
                yield return current;
            }
            Debug.Log("ABILITY AUDIT PASS six devices, collision and 15 monster behaviours");
            EditorApplication.Exit(0);
        }

        private static GameObject Solid(string name,float x,float y,float w,float h)
        {
            var go=new GameObject(name);
            go.layer=LayerMask.NameToLayer("Platform");
            go.transform.position=new Vector2(x,y);
            go.AddComponent<BoxCollider2D>().size=new Vector2(w,h);
            return go;
        }

        private void Place(float x,float y=FloorY+.015f)
        {
            stage.Body.position=new Vector2(x,y);
            stage.Body.velocity=Vector2.zero;
            stage.Motor.ResetAtCheckpoint();
            Physics2D.SyncTransforms();
        }
        private CampaignDevice Device(int element,GameObject surface,GameObject extra=null)
        {
            var go=new GameObject("Test device");
            go.transform.position=new Vector2(X,FloorY+.45f);
            var device=go.AddComponent<CampaignDevice>();
            device.element=element;device.stage=stage;device.surface=surface;device.id="audit."+element;
            device.sign=go.AddComponent<SpriteRenderer>();
            if(extra)device.extraSurfaces=new[]{extra};
            return device;
        }
        private IEnumerator Check()
        {
            yield return null;
            stage=FindObjectOfType<CampaignStage>();
            Require(stage && stage.Body && Time.timeScale>0,"isolated chapter did not start");
            Solid("Test arena floor",X,FloorY-.5f,30,1);
            Place(X-1.4f);
            var stone=Device(1,Solid("Lift",X,FloorY+.12f,.65f,.24f));
            yield return new WaitForSeconds(.15f);
            float rest=stone.surface.transform.position.y;
            Require(!stone.Cast(1) && stone.StrikeSeed(1),"seed should accept a slash from the side");
            yield return new WaitForSeconds(.12f);
            Require(stone.surface.transform.position.y>rest+.1f && stone.surface.transform.position.y<rest+1.95f,"lift must travel over time");
            yield return new WaitForSeconds(.22f);
            Require(Mathf.Abs(stone.surface.transform.position.y-rest-2)<.01f && !stone.LaunchedRider,"earth height or repeat activation");
            float top=stone.surface.GetComponent<Collider2D>().bounds.max.y;
            Place(X,top+.02f);
            yield return new WaitForSeconds(.14f);
            Require(stone.StrikeSeed(-1) && stone.LaunchedRider && stage.Body.velocity.y>12,"rider did not launch on attack");
            yield return new WaitForSeconds(.18f);
            Require(stage.Body.position.y>top+1.5f && !stage.Motor.IsGrounded,"rider did not leave the platform");
            stone.surface.SetActive(false);
            Debug.Log("ABILITY AUDIT earth side activation and mounted launch");

            Place(X-3);
            var steam=Solid("Vent",X,FloorY+.5f,.5f,1);steam.GetComponent<BoxCollider2D>().isTrigger=true;steam.layer=0;
            var water=Device(2,steam);
            var wall=Solid("Cover",X-1.6f,FloorY+1,.3f,2);
            yield return new WaitForSeconds(.1f);
            Require(!water.InRange(1),"vent targeted through wall");
            FieldStrike.Launch(stage,NoEnemies,null,stage.spellEffects[1],2,1,water);
            yield return new WaitForSeconds(.4f);
            Require(!water.Active,"water penetrated cover");
            wall.SetActive(false);Physics2D.SyncTransforms();
            Require(water.InRange(1),"exposed vent out of range");
            FieldStrike.Launch(stage,NoEnemies,null,stage.spellEffects[1],2,1,water);
            yield return new WaitForSeconds(.12f);
            Require(!water.Active && steam.activeSelf,"vent cooled before projectile arrived");
            yield return new WaitForSeconds(.20f);
            Require(water.Active && !steam.activeSelf,"water did not cool vent on impact");
            yield return new WaitForSeconds(3.08f);
            Require(!water.Active && steam.activeSelf,"vent failed to rearm");
            while(stage.SavePending)yield return null;
            water.id="audit.lockedVent";
            long revision=stage.Record.revision;
            using(var locked=new FileStream(CampaignRecord.FilePath,FileMode.Open,FileAccess.Read,FileShare.None))
            {
                water.Cool();
                Require(water.Active && !steam.activeSelf && !stage.Record.flags.Contains(water.id+".used"),"first impact waited for disk");
                water.Cool();
                float deadline=Time.realtimeSinceStartup+5;
                while(!stage.SaveFailed && Time.realtimeSinceStartup<deadline)yield return null;
                Require(stage.SaveFailed && !water.Active && steam.activeSelf,"failed write did not restore the vent");
            }
            stage.SendMessage("RetryCommit",SendMessageOptions.RequireReceiver);
            while(stage.SavePending)yield return null;
            Require(water.Active && !steam.activeSelf && stage.Record.flags.Contains(water.id+".used") &&
                CampaignRecord.Read().revision==revision+1,"device retry applied more than one use");
            Debug.Log("ABILITY AUDIT immediate vent, rollback on locked save, one durable retry");
            water.ResetDevice();
            steam.SetActive(false);
            Debug.Log("ABILITY AUDIT water obstruction, travel, impact and 3-second expiry");

            var raisedApproach=Solid("Upper approach",X-1.3f,FloorY+.7f,.8f,1.4f);
            Place(X-1.3f,FloorY+1.415f);
            var vines=Device(3,Solid("Vines",X,FloorY+1,.8f,2));
            yield return new WaitForSeconds(.12f);
            Require(vines.Cast(1) && vines.surface.activeSelf,"vine collision vanished before ignition");
            yield return new WaitForSeconds(.32f);
            Require(vines.Active && !vines.surface.activeSelf,"vine remained after ignition");
            while(stage.SavePending)yield return null;
            Require(stage.Record.flags.Contains(vines.id),"burned vine did not persist");
            Debug.Log("ABILITY AUDIT fire burn delay and permanent flag");

            Require(stage.Motor.TryGust(1),"grounded gust failed");
            yield return new WaitForSeconds(.30f);
            Place(X-1.3f,FloorY+1.415f);
            yield return new WaitForSeconds(.08f);
            stage.Body.velocity=Vector2.up*8;
            yield return new WaitForSeconds(.08f);
            Require(stage.Motor.TryGust(1),"airborne gust failed");
            yield return new WaitForSeconds(.06f);
            Require(stage.Body.velocity.x>14 && !stage.Motor.TryGust(-1),"gust speed/second use");
            yield return new WaitForSeconds(.25f);
            Require(Mathf.Abs(stage.Body.velocity.x)<=7.21f,"gust failed to restore horizontal cap");
            raisedApproach.SetActive(false);
            Debug.Log("ABILITY AUDIT wind ground and air, velocity and dash overlap rejection");

            Place(X-1.15f);
            var veil=Device(5,Solid("Veil",X,FloorY+1,.8f,2));
            var obstacle=Solid("Blocked exit",X+1.5f,FloorY+.5f,.7f,1);
            yield return new WaitForSeconds(.12f);
            Require(!veil.Cast(1),"shadow entered blocked exit");
            obstacle.SetActive(false);Physics2D.SyncTransforms();
            Require(veil.Cast(1) && stage.Motor.Phasing,"valid shadow passage rejected");
            yield return new WaitForSeconds(.10f);
            Require(stage.Motor.Phasing && stage.Body.position.x>X-1.0f && stage.Body.position.x<X+1.45f,"shadow did not travel");
            yield return new WaitForSeconds(.14f);
            Require(!stage.Motor.Phasing && Mathf.Abs(stage.Body.position.x-(X+1.5f))<.08f,"shadow missed exit");
            veil.surface.SetActive(false);
            Debug.Log("ABILITY AUDIT dark blocked exit and timed passage");

            Place(X-1.2f);
            var ledge=Solid("Star I",X+1,FloorY+.88f,1.8f,.24f);
            var extra=Solid("Star II",X+3,FloorY+.88f,1.8f,.24f);
            var light=Device(6,ledge,extra);
            yield return new WaitForSeconds(.12f);
            Require(!ledge.activeSelf && !extra.activeSelf && light.Cast(1),"light failed to activate group");
            Place(X+3,FloorY+1.01f);
            yield return new WaitForSeconds(4.24f);
            Require(!ledge.activeSelf && extra.activeSelf && light.Active,"light failed to preserve occupied platform only");
            Place(X-2);
            yield return new WaitForSeconds(.10f);
            Require(extra.activeSelf,"light removed occupied platform without release grace");
            yield return new WaitForSeconds(.16f);
            Require(!light.Active && !extra.activeSelf,"light failed to expire after dismount");
            Debug.Log("ABILITY AUDIT light group, occupancy and dismount grace");
            yield return Monsters();
        }

        private static void RequirePose(GameObject instance,string model,string stateName,string frame)
        {
            var animator=instance.GetComponent<Animator>();
            var visible=instance.transform.Find("Visual");
            var skin=visible?visible.GetComponent<SpriteRenderer>():instance.GetComponent<SpriteRenderer>();
            var expected=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ElementalArt/Sprites/Monsters/"+model+"/"+frame+".png");
            Require(animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer."+stateName) && expected && skin.sprite==expected,
                model+" did not render "+frame+" during "+stateName+" (saw "+(skin.sprite?skin.sprite.name:"none")+")");
        }

        private IEnumerator Monsters()
        {
            string[] names={"Normal","Dragons/EarthDragon","Dragons/WaterDragon","Dragons/FireDragon","Dragons/WindDragon",
                "Dragons/DarkDragon","Dragons/LightDragon","Earth","Water","Fire","Wind","Dark","Light","Flyers/CaveBat","Flyers/WindBird"};
            string[] actions={"Patrol","Charge","Pounce","Charge","Push","Mirror","Ring","Patrol","Spit","Ignite","Pounce","Burrow","Beam","Dive","Glide"};
            for(int i=0;i<names.Length;i++)
            {
                Place(X-2.5f);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ElementalArt/Prefabs/Monsters/"+names[i]+".prefab");
                var instance=Instantiate(prefab,stage.transform);
                var collider=instance.AddComponent<BoxCollider2D>();collider.size=new Vector2(.78f,.68f);collider.isTrigger=true;
                instance.transform.position=new Vector2(X,FloorY+(i>=13?2.4f:.34f));
                var enemy=instance.AddComponent<CampaignEnemy>();enemy.stage=stage;
                enemy.element=i==0?0:i<7?i:i<13?i-6:i==13?5:4;enemy.health=i>0 && i<7?125:50;
                yield return null;
                Require(enemy.BehaviorName==actions[i],names[i]+" selected "+enemy.BehaviorName);
                if(actions[i]=="Patrol")
                {
                    yield return new WaitForSeconds(.52f);
                    Require(enemy.BehaviorPhase=="Patrol" && Mathf.Abs(instance.transform.position.x-X)>.07f,names[i]+" must patrol");
                }
                else
                {
                    float deadline=Time.time+2;
                    while(enemy.BehaviorPhase!="Windup" && Time.time<deadline)yield return null;
                    Require(enemy.BehaviorPhase=="Windup",names[i]+" did not warn");
                    bool dragon=names[i].StartsWith("Dragons/");
                    bool flyer=names[i].StartsWith("Flyers/");
                    if(dragon || flyer)
                    {
                        yield return null;
                        RequirePose(instance,names[i],"Telegraph",dragon?"Brace":actions[i]=="Dive"?"Fold":"Bank");
                    }
                    Place(X-8);
                    while(enemy.BehaviorPhase=="Windup" && Time.time<deadline)yield return null;
                    Require(enemy.BehaviorPhase=="Attack",names[i]+" cancelled locked attack");
                    if(dragon || flyer)
                    {
                        yield return null;
                        RequirePose(instance,names[i],dragon?"Attack":actions[i],dragon?"Strike":actions[i]);
                    }
                    yield return new WaitForSeconds(.16f);
                    if(actions[i]=="Charge"||actions[i]=="Pounce"||actions[i]=="Dive"||actions[i]=="Glide")
                        Require(instance.transform.position.x<X-.10f,names[i]+" attack did not move toward committed target");
                    if(actions[i]=="Mirror")Require(instance.transform.Find("False shadow").GetComponent<SpriteRenderer>().enabled,"false shadow missing");
                    if(actions[i]=="Spit"||actions[i]=="Beam"||actions[i]=="Ring"||actions[i]=="Ignite")
                        Require(stage.GetComponentInChildren<CampaignHazard>(),names[i]+" missing attack");
                    while(enemy.BehaviorPhase=="Attack" && Time.time<deadline)yield return null;
                    Require(enemy.BehaviorPhase=="Recover",names[i]+" missing recovery");
                    if(dragon || flyer)
                    {
                        yield return null;
                        RequirePose(instance,names[i],"Recover",dragon?"Spent":"Brake");
                        if(flyer)
                        {
                            yield return new WaitForSeconds(.26f);
                            RequirePose(instance,names[i],"Recover","Settle");
                        }
                        Debug.Log("ABILITY AUDIT rendered warning, strike and recovery "+names[i]);
                    }
                }
                Debug.Log("ABILITY AUDIT ENEMY "+names[i]+" "+actions[i]);
                Destroy(instance);
                foreach(var shot in stage.GetComponentsInChildren<CampaignHazard>())Destroy(shot.gameObject);
                yield return null;
            }
        }
    }
}
#endif
