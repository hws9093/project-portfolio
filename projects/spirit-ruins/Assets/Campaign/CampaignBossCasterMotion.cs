using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed partial class CampaignBoss
    {
        // Top-left pixels on the forward claw and on the astrolabe's emitted light.
        // Order follows GuardianActor.Pose: Idle, Breathe, Windup, Coil, Strike, Follow, Recover.
        private static readonly Vector2[] WatcherClaw = {
            new Vector2(7,60), new Vector2(8,58), new Vector2(12,59), new Vector2(15,57),
            new Vector2(5,48), new Vector2(5,43), new Vector2(10,56)
        };
        private static readonly Vector2[] AstrolabeLens = {
            new Vector2(43,43), new Vector2(43,42), new Vector2(44,43), new Vector2(46,43),
            new Vector2(36,41), new Vector2(29,46), new Vector2(44,42)
        };
        private CampaignHazard casterShot;
        private bool casterFacesRight;
        private float casterImpactDelay;
        private bool directLensShot;

        private void ResetCasterShot()
        {
            if(casterShot)Destroy(casterShot.gameObject);
            casterShot=null;
        }

        private void BeginCasterPattern(Vector2 origin,float side)
        {
            bool watcher=stage.chapter==5;
            Vector2 target;
            if(watcher)
            {
                float mark=Mathf.Clamp(stage.Body.position.x-Center,-4.7f,4.7f);
                int lane=Mathf.RoundToInt(mark/3f);
                shadowRefuge=3*Mathf.Clamp(lane+(mark<=0?1:-1),-1,1);
                // Approach on the marked side of the refuge so the claw never crosses the safe lane.
                float outward=mark<shadowRefuge?-1:1;
                casterFacesRight=outward>0;
                float clawReach=actor.SocketOffset(WatcherClaw[(int)GuardianActor.Pose.Strike],casterFacesRight,1).x;
                float stalk=mark-outward*.45f-clawReach;
                path[0]=origin+new Vector2(stalk,.90f);
                path[1]=origin+new Vector2(mark,.07f);
                target=origin+new Vector2(mark,.45f);
            }
            else
            {
                // The lens ascends on alternating banks and throws a ray at the far mirror.
                path[0]=origin+new Vector2(-4.6f*side,.98f);
                path[1]=origin+new Vector2(3.7f*side,.12f);
                target=origin+new Vector2(5.55f*side,2.45f);
                casterFacesRight=side>0;
            }
            Vector2[] sockets=watcher?WatcherClaw:AstrolabeLens;
            Vector2 start=path[0]+actor.SocketOffset(sockets[(int)GuardianActor.Pose.Strike],casterFacesRight,1);
            Vector2 ray=target-start;
            float speed=watcher?7.4f:9f;
            casterImpactDelay=ray.magnitude/speed;
            directLensShot=!watcher;
            casterShot=CampaignHazard.Spawn(this,start,watcher?new Vector2(.83f,.62f):new Vector2(.96f,.55f),
                ray.normalized*speed,windup,casterImpactDelay,Colors[stage.chapter],stage.chapter,true);
            directLensShot=false;
            casterShot.PositionAtSocket(actor.WorldSocket(sockets[(int)actor.CurrentPose]),false);
            if(!watcher)
            {
                // The incoming glint reaches the bank at this instant and rebounds across the upper lane.
                float bounceAt=windup+casterImpactDelay;
                CampaignHazard.Spawn(this,target,new Vector2(1.6f,.49f),Vector2.left*(side*9.3f),
                    bounceAt,1.21f,Colors[6],6,true,bounceAt-.28f);
            }
        }

        internal void IlluminateReflection(CampaignHazard hazard,Vector2 target,float warning,float previewDelay)
        {
            if(directLensShot)return;
            // The main lens ray already supplies the incident light for its own ricochet.
            bool auxiliary=casterShot==null;
            StartCoroutine(ReflectAtPrism(hazard,target,warning,previewDelay,auxiliary));
        }

        private System.Collections.IEnumerator ReflectAtPrism(CampaignHazard hazard,Vector2 target,
            float warning,float previewDelay,bool sendIncident)
        {
            float releaseAt=Time.time+warning;
            if(previewDelay>0)yield return new WaitForSeconds(previewDelay);
            if(!hazard)yield break;
            var prism=new GameObject("Receiving prism").AddComponent<SpriteRenderer>();
            prism.transform.SetParent(hazard.transform,false);
            prism.sprite=LateSprite(7);
            prism.sortingOrder=6;
            prism.transform.localScale=Vector3.one*.49f;
            if(sendIncident)
            {
                float takeoff=releaseAt-.36f;
                while(Time.time<takeoff && hazard)yield return null;
                if(!hazard)yield break;
                var spark=new GameObject("Incident ray").AddComponent<SpriteRenderer>();
                spark.transform.SetParent(hazard.transform,false);
                spark.sprite=CombatEffectArt.Frame(6,1);
                spark.sortingOrder=8;
                spark.transform.localScale=Vector3.one*(.42f/spark.sprite.bounds.size.x);
                Vector2 from=actor.WorldSocket(AstrolabeLens[(int)actor.CurrentPose]);
                while(Time.time<releaseAt && hazard)
                {
                    spark.transform.position=Vector2.Lerp(from,target,Mathf.InverseLerp(takeoff,releaseAt,Time.time));
                    yield return null;
                }
                if(spark)Destroy(spark.gameObject);
            }
            else
                while(Time.time<releaseAt && hazard)yield return null;
            if(prism)Destroy(prism.gameObject);
        }

        private void PoseCaster(float elapsed,float attackProgress,bool warning,bool attacking,
            ref Vector2 foot,ref GuardianActor.Pose pose,ref float height,ref bool right)
        {
            if((stage.chapter!=5 && stage.chapter!=6) || ClimaxActive)return;
            bool watcher=stage.chapter==5;
            right=casterFacesRight;
            if(warning)
            {
                float draw=Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/(windup*.9f)));
                foot=Vector2.Lerp(lastFoot,path[0],draw);
                foot.y+=Mathf.Sin(draw*Mathf.PI)*(watcher?.65f:1.15f);
                return;
            }
            if(attacking)
            {
                // Briefly hold the actual firing pose, then follow the claw down or fly along the reflected ray.
                float travel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,watcher?.55f:.97f,attackProgress));
                foot=Vector2.Lerp(path[0],path[1],travel);
                if(!watcher)foot.y+=Mathf.Sin(travel*Mathf.PI)*.92f;
                pose=attackProgress<.13f?GuardianActor.Pose.Strike:
                    travel<.94f?GuardianActor.Pose.Follow:GuardianActor.Pose.Recover;
                height=1;
                return;
            }
            // Stay within reach at the landing point throughout the retaliation window.
            foot=path[1];
        }

        private void UpdateCasterShot(bool warning)
        {
            if(!casterShot)return;
            var sockets=stage.chapter==5?WatcherClaw:AstrolabeLens;
            casterShot.PositionAtSocket(actor.WorldSocket(sockets[(int)actor.CurrentPose]),!warning);
            if(!warning)casterShot=null;
        }
    }
}
