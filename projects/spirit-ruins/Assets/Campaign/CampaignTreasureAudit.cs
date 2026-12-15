#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace SpiritRuins.Campaign
{
    [DefaultExecutionOrder(-800)]
    public sealed class CampaignTreasureAudit : MonoBehaviour
    {
        private readonly struct Route
        {
            internal readonly int goldColumn;
            internal readonly float entry, exit;
            internal readonly float[] steps;
            internal Route(int goldColumn,float entry,float exit,params float[] steps)
            {this.goldColumn=goldColumn;this.entry=entry;this.exit=exit;this.steps=steps;}
        }

        // Coordinates are walking targets. Heights and ledges come from the live scene.
        // The spike on the right of 5.2.29 requires a return through the left opening.
        private static readonly Route[][] Routes={
            null,
            new[]{new Route(35,23.5f,39.3f,26.5f,31f),new Route(77,72.5f,81.2f),new Route(120,110.5f,123f,113.5f,116f)},
            new[]{new Route(27,18.4f,31.5f,20.4f,23f),new Route(103,99.4f,107.1f),new Route(117,109.2f,120.4f,112.6f)},
            new[]{new Route(30,17.2f,34.5f,23f),new Route(108,97.2f,111.3f,102.4f),new Route(123,114.2f,126.5f,117.5f)},
            new[]{new Route(37,32.5f,42.3f),new Route(112,101.3f,116.6f,106.8f),new Route(132,120.4f,137.3f,125.5f)},
            new[]{new Route(29,20.5f,21.5f,23.4f),new Route(108,96.7f,111.5f,102.5f),new Route(124,114.4f,128.8f,118.5f)},
            new[]{new Route(28,20.5f,36.5f,23.5f),new Route(108,103.4f,112.6f),new Route(129,117.2f,133.1f,121f)}};
        private static readonly int Platform=LayerMask.GetMask("Platform");
        private static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(),"-treasureAudit")>=0;
        private CampaignStage stage;
        private CampaignPickup[] coins;
        private CampaignEncounter[] rooms;
        private CampaignPickup reward;
        private Route route;
        private Vector2 destination;
        private Collider2D support;
        private int chapter,index,leg,completed,jumps;
        private float deadline,jumpAt,visibleLead;
        private bool traveling,sawAir,starting;
        private string State => chapter+"."+index+" leg "+leg+" target "+destination+" at "+stage.Body.position;

        public static void Run()
        {
            if(!Requested)throw new InvalidOperationException("Use -treasureAudit for the isolated save.");
            EditorSceneManager.OpenScene("Assets/Scenes/Campaign/"+CampaignStage.Scenes[1]+".unity");
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            if(!Requested)return;
            CampaignInput.Replay=true;
            Time.captureDeltaTime=.02f;
            var save=new CampaignRecord{chapter=1,unlocked=1,equipped=1};
            for(int i=1;i<=6;i++){save.Flag("rescued"+i);save.Flag("clue"+i);}
            save.Write();
            var runner=new GameObject("Gold routes audit");
            DontDestroyOnLoad(runner);
            runner.AddComponent<CampaignTreasureAudit>();
        }

        private void Update()
        {
            CampaignInput.Previous.Clear();
            CampaignInput.Previous.UnionWith(CampaignInput.Held);
            CampaignInput.Held.Clear();
            CampaignInput.AxisValue=0;
            try
            {
                if(!stage)stage=FindObjectOfType<CampaignStage>();
                if(!stage || !stage.Body)return;
                if(chapter!=stage.chapter)
                {
                    chapter=stage.chapter;index=0;coins=null;traveling=false;
                    rooms=stage.GetComponentsInChildren<CampaignEncounter>();
                    deadline=Time.unscaledTime+6;
                    return;
                }
                if(coins==null){PrepareClearedRoom();return;}
                if(!traveling){EnterRoute();return;}
                if(Time.unscaledTime>deadline || stage.JustRespawned || stage.Body.position.y< -4f)
                    throw new InvalidOperationException("Could not traverse "+State);
                Drive();
            }
            catch(Exception ex)
            {
                Debug.LogError("TREASURE AUDIT FAIL "+ex);
                enabled=false;EditorApplication.Exit(4);
            }
        }

        private void PrepareClearedRoom()
        {
            if(Time.unscaledTime>deadline)throw new InvalidOperationException("Could not restore post-combat layout "+chapter);
            if(stage.SavePending)return;
            // Exercises the retry route once foes and possible rebound targets are gone.
            // Open one real guard post at a time so its return steps and drop are installed.
            foreach(var room in rooms)
                if(!room.Cleared){room.GuardDefeated(room.guard);return;}
            var gold=stage.GetComponentsInChildren<CampaignPickup>().Where(p=>p.kind==2).ToArray();
            if(gold.Length!=3)return;
            if(gold.Select(p=>p.id).Distinct().Count()!=3)throw new InvalidOperationException("Duplicate gold IDs");
            foreach(var enemy in stage.GetComponentsInChildren<CampaignEnemy>())enemy.gameObject.SetActive(false);
            if(chapter==6)CheckHiddenPaths(stage);
            coins=gold;
        }

        private static RaycastHit2D Landing(float x,bool main)
        {
            var hits=Physics2D.RaycastAll(new Vector2(x,12),Vector2.down,18,Platform);
            foreach(var hit in hits)
                if(!hit.collider.isTrigger && hit.normal.y>.65f && (main?hit.collider is TilemapCollider2D:hit.collider.usedByEffector))
                    return hit;
            throw new InvalidOperationException("Missing "+(main?"main floor":"branch ledge")+" at column "+x);
        }

        private void EnterRoute()
        {
            route=Routes[chapter][index];
            reward=coins.Single(p=>p.id==chapter+".2."+route.goldColumn);
            if(!reward.gameObject.activeSelf)throw new InvalidOperationException("Route started with collected gold "+reward.id);
            var entry=Landing(route.entry,true);
            // This is the sole placement. Every subsequent position comes from CampaignMotor.
            stage.Body.position=entry.point+Vector2.up*.024f;
            stage.Body.velocity=Vector2.zero;
            stage.Motor.ResetAtCheckpoint();
            Physics2D.SyncTransforms();
            leg=-1;jumps=0;jumpAt=-10;visibleLead=0;sawAir=false;starting=true;traveling=true;
            destination=entry.point;support=entry.collider;deadline=Time.unscaledTime+5;
        }

        private void NextLanding()
        {
            leg++;
            bool returning=leg>route.steps.Length;
            float x=returning?route.exit:leg==route.steps.Length?reward.transform.position.x:route.steps[leg];
            var hit=Landing(x,returning);
            destination=hit.point;support=hit.collider;
            if(!returning && leg==route.steps.Length && Mathf.Abs(hit.point.y+.8f-reward.transform.position.y)>.12f)
                throw new InvalidOperationException("Gold separated from branch "+reward.id);
            deadline=Time.unscaledTime+8;
        }

        private void Drive()
        {
            Vector2 p=stage.Body.position, v=stage.Body.velocity;
            // Retractable stones continue rising while the player approaches.
            if(support.usedByEffector)destination.y=support.bounds.max.y;
            bool grounded=stage.Motor.IsGrounded;
            sawAir|=!starting && !grounded;
            if(!starting && reward.gameObject.activeSelf)
            {
                Vector3 view=stage.follow.WorldToViewportPoint(reward.transform.position);
                if(view.z>0 && view.x>.03f && view.x<.97f && view.y>.06f && view.y<.86f)
                    visibleLead=Mathf.Max(visibleLead,Mathf.Abs(reward.transform.position.x-p.x));
            }
            bool landed=grounded && Mathf.Abs(p.y-destination.y)<.10f && Mathf.Abs(p.x-destination.x)<.31f;
            if(landed)
            {
                if(starting){starting=false;NextLanding();return;}
                if(leg==route.steps.Length && reward.gameObject.activeSelf)return;
                if(leg>route.steps.Length){if(!stage.SavePending)FinishRoute();return;}
                NextLanding();
                return;
            }
            if(starting)return;

            int direction=destination.x>p.x?1:-1;
            // Align with a narrow landing before it is necessary to brake. Air coasting decelerates slowly.
            float stopping=v.x*Mathf.Abs(v.x)/(grounded?110f:54f);
            float aim=destination.x-p.x-stopping;
            CampaignInput.AxisValue=Mathf.Abs(aim)<.055f?0:aim>0?1:-1;
            if(grounded && Time.time-jumpAt>.28f)
            {
                bool climbing=destination.y>p.y+.18f;
                bool nearLedge=direction>0?p.x>=support.bounds.min.x-1.3f:p.x<=support.bounds.max.x+1.3f;
                var next=Physics2D.Raycast(p+new Vector2(direction*.68f,.12f),Vector2.down,.8f,Platform);
                bool lip=!next.collider || next.normal.y<.65f;
                var riser=Physics2D.Raycast(p+Vector2.up*.33f,Vector2.right*direction,.70f,Platform);
                bool step=riser.collider && !riser.collider.usedByEffector && Mathf.Abs(riser.normal.x)>.65f;
                bool gapOnReturn=leg>route.steps.Length && Mathf.Abs(destination.x-p.x)>2 &&
                    !Physics2D.Raycast(p+new Vector2(direction*1.8f,.18f),Vector2.down,14f,Platform).collider;
                if(step || gapOnReturn || (climbing && nearLedge) || (lip && destination.y>=p.y-.18f))
                {
                    jumpAt=Time.time;jumps++;
                }
            }
            if(Time.time-jumpAt<.095f || (!grounded && v.y>.6f && Time.time-jumpAt<.46f))
                CampaignInput.Held.Add(KeyCode.Space);
        }

        private void FinishRoute()
        {
            if(!sawAir || jumps==0 || reward.gameObject.activeSelf || CampaignRecord.Read().collected.Count(id=>id==reward.id)!=1)
                throw new InvalidOperationException("Incomplete return or gold save "+State);
            if(visibleLead<1.5f)throw new InvalidOperationException("Reward never in HUD-safe viewport before approach "+State);
            completed++;
            Debug.Log("TREASURE ROUTE PASS "+reward.id+" entry="+route.entry+" shelf="+reward.transform.position+
                " mainReturn="+destination+" landings="+(route.steps.Length+2)+" jumps="+jumps+" visibleLead="+visibleLead.ToString("F1"));
            traveling=false;
            if(++index<Routes[chapter].Length)return;
            if(chapter==6)
            {
                int total=stage.Record.collected.Count(key=>key.Contains(".2."));
                if(total!=18 || completed!=18)throw new InvalidOperationException("Wrong route or gold count");
                Debug.Log("TREASURE AUDIT PASS 18 physical entry, shelf, saved pickup and main-floor returns; hidden light paths verified");
                enabled=false;EditorApplication.Exit(0);return;
            }
            stage.Record.chapter=chapter+1;stage.Record.checkpoint=2;
            stage.Record.GrantSpirit(chapter+1);
            stage.Record.equipped=stage.Record.unlocked=chapter+1;stage.Record.Write();
            SceneManager.LoadScene(CampaignStage.Scenes[chapter+1]);
        }

        private static void CheckHiddenPaths(CampaignStage stage)
        {
            foreach(var device in stage.GetComponentsInChildren<CampaignDevice>().Where(d=>d.element==6))
            {
                foreach(var surface in new[]{device.surface}.Concat(device.extraSurfaces))
                {
                    Vector2 pos=surface.transform.position;
                    if(surface.activeSelf || Physics2D.Raycast(pos+Vector2.up*.2f,Vector2.down,8,Platform).collider)
                        throw new InvalidOperationException("Permanently walkable hidden path "+surface.name+" at "+pos);
                }
            }
        }
    }
}
#endif
