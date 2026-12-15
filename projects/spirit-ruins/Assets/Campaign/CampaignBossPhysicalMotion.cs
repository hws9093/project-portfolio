using System.Collections.Generic;
using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed partial class CampaignBoss
    {
        // Tips measured on the seven 96 x 80, left-facing frames.
        private static readonly Vector2[] SlabTip = {
            new Vector2(22,74),new Vector2(20,73),new Vector2(16,58),
            new Vector2(18,74),new Vector2(4,66),new Vector2(7,68),new Vector2(20,61)
        };
        private static readonly Vector2[] FurnaceFist = {
            new Vector2(17,66),new Vector2(19,66),new Vector2(23,70),
            new Vector2(20,70),new Vector2(5,51),new Vector2(7,69),new Vector2(24,62)
        };
        private static readonly Vector2[] GaleBeak = {
            new Vector2(28,74),new Vector2(28,72),new Vector2(27,74),
            new Vector2(25,68),new Vector2(4,75),new Vector2(12,73),new Vector2(28,72)
        };
        private struct LimbCast
        {
            public CampaignHazard shot;
            public float releaseAt;
            public Vector2? target;
        }
        private readonly List<LimbCast> limbCasts=new List<LimbCast>(3);
        private bool slabRaised;
        private int furnacePrint;

        private Vector2 LimbPoint()
        {
            var sockets=stage.chapter==1?SlabTip:stage.chapter==3?FurnaceFist:GaleBeak;
            return actor.WorldSocket(sockets[(int)actor.CurrentPose]);
        }

        private void ResetPhysicalAttack()
        {
            foreach(var cast in limbCasts) if(cast.shot)Destroy(cast.shot.gameObject);
            limbCasts.Clear();
            slabRaised=false;
            furnacePrint=0;
        }

        private void BeginPhysicalAttack()
        {
            switch(stage.chapter)
            {
                case 1:
                    // Haul the slab sideways overhead before knocking the floor with its rim.
                    path[0].x+=patternSequence%2==1?1.35f:-1.35f;
                    slabRaised=true;
                    break;
                case 3:
                    furnacePrint=0;
                    break;
                case 4:
                    float heading=Mathf.Sign(path[1].x-path[0].x);
                    QueueLimbShot(new Vector2(1.45f,.60f),new Vector2(heading*8.4f,-.40f),
                        windup,.94f);
                    if(patternRound>0)
                        QueueLimbShot(new Vector2(1.15f,.54f),new Vector2(heading*8.0f,1.65f),
                            windup+attackTime*.58f,.74f);
                    break;
            }
        }

        private CampaignHazard QueueLimbShot(Vector2 size,Vector2 velocity,float lead,float duration,int beat=0,Vector2? target=null)
        {
            var socket=LimbPoint();
            var shot=CampaignHazard.Spawn(this,socket,size,velocity,lead,duration,Colors[stage.chapter],stage.chapter,true);
            shot.PositionAtSocket(socket,false);
            limbCasts.Add(new LimbCast{shot=shot,releaseAt=Time.time+lead,target=target});
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            shot.ArenaElement=stage.chapter;
            shot.ClimaxBeat=beat;
#endif
            return shot;
        }

        private CampaignHazard QueuePerchShot(Vector2 target,float lead)
        {
            float speed=stage.chapter==3?7.4f:9f;
            Vector2 delta=target-LimbPoint();
            Vector2 direction=delta.sqrMagnitude>.001f?delta.normalized:Vector2.down;
            return QueueLimbShot(stage.chapter==3?Vector2.one*.92f:new Vector2(1.28f,.62f),
                direction*speed,lead,2.1f,0,target);
        }

        private void CastLimbVolley(Vector2 origin,bool high,float lead,bool doubleShot,int beat)
        {
            bool gale=stage.chapter==4;
            // Both missiles fan out from the same limb. Their heights leave the other level open.
            float side=stage.Body.position.x<Center?-1f:1f;
            Vector2 aim=origin+new Vector2(side*6.4f,high?3.4f:.60f);
            Vector2 size=gale?new Vector2(1.38f,.52f):Vector2.one*.80f;
            float speed=gale?8.6f:7.4f;
            float flight=beat>0?.58f:1.24f;
            QueueLimbShot(size,Vector2.right*(side*speed),lead,flight,beat,aim);
            if(doubleShot)
            {
                aim.y+=high?.85f:.65f;
                QueueLimbShot(size*.85f,Vector2.right*(side*speed),lead+.15f,flight-.15f,beat,aim);
            }
        }

        private void PosePhysicalAttack(ref GuardianActor.Pose pose,ref bool right)
        {
            if(ClimaxActive)return;
            if(stage.chapter==1 && Attacking)
            {
                float t=(Time.time-started-windup)/attackTime;
                if(t>=.23f && t<.40f)pose=GuardianActor.Pose.Coil;
            }
            foreach(var cast in limbCasts)
            {
                if(!cast.target.HasValue)continue;
                right=cast.target.Value.x>actor.Foot.x;
                pose=Time.time<cast.releaseAt?GuardianActor.Pose.Coil:GuardianActor.Pose.Strike;
            }
        }

        private void UpdatePhysicalAttack()
        {
            int chapter=stage.chapter;
            if(chapter!=1 && chapter!=3 && chapter!=4)return;
            for(int i=limbCasts.Count-1;i>=0;i--)
            {
                var cast=limbCasts[i];
                bool release=Time.time>=cast.releaseAt;
                if(cast.shot)
                {
                    Vector2 point=LimbPoint();
                    if(cast.target.HasValue)cast.shot.AimFromSocket(cast.target.Value-point);
                    cast.shot.PositionAtSocket(point,release);
                }
                if(release || !cast.shot)limbCasts.RemoveAt(i);
            }
            if(ClimaxActive || !Attacking)return;
            float t=(Time.time-started-windup)/attackTime;
            if(chapter==1 && slabRaised && t>=.23f)
            {
                slabRaised=false;
                Vector2 point=LimbPoint();
                int width=patternRound>0?3:2;
                // The visible fracture spreads from the actual impact to both outer lanes.
                for(int i=-width;i<=width;i++)
                {
                    float lead=.105f*Mathf.Abs(i);
                    var shot=CampaignHazard.Spawn(this,new Vector2(point.x+i*1.26f,transform.position.y+.53f),
                        new Vector2(1.16f,1.06f),Vector2.zero,lead,.38f,Colors[1],1,true,lead);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                    shot.ArenaElement=1;
#endif
                }
            }
            if(chapter==3 && furnacePrint<5 && t>=.15f+.135f*furnacePrint)
            {
                furnacePrint++;
                // The molten fist scrapes the floor as the body charges. Each ember falls from it.
                Vector2 point=LimbPoint();
                float fall=Mathf.Max(0,point.y-transform.position.y-.50f);
                var spark=CampaignHazard.Spawn(this,point,new Vector2(1.0f,.78f),Vector2.down*4.4f,0,
                    Mathf.Max(.10f,fall/4.4f),Colors[3],3,true);
                var vent=CampaignHazard.Spawn(this,new Vector2(point.x,transform.position.y+.48f),
                    new Vector2(1.14f,.96f),Vector2.zero,fall/4.4f,patternRound>0?.62f:.43f,Colors[3],3,true,fall/4.4f);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                spark.ArenaElement=vent.ArenaElement=3;
#endif
            }
        }
    }
}
