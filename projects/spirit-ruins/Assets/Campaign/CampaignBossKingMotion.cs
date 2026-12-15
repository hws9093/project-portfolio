using System.Collections;
using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed partial class CampaignBoss
    {
        // Mouth opening in the painted 96 x 80 frames. Follow lowers the head to the floor.
        private static readonly Vector2[] KingJaw = {
            new Vector2(18,32), new Vector2(17,29), new Vector2(25,45),
            new Vector2(27,45), new Vector2(10,35), new Vector2(5,70), new Vector2(20,36)
        };
        private CampaignHazard kingBreath;
        private float kingReleaseAt;
        private bool kingRight;
        private Vector2 kingAfterSeat;

        private void ResetKingMouth()
        {
            if(kingBreath){kingBreath.gameObject.SetActive(false);Destroy(kingBreath.gameObject);}
            kingBreath=null;
        }

        private void UpdateKingMouth()
        {
            if(!kingBreath)return;
            bool release=Time.time>=kingReleaseAt;
            kingBreath.PositionAtSocket(actor.WorldSocket(KingJaw[(int)actor.CurrentPose]),release);
            if(release)kingBreath=null;
        }

        private CampaignHazard AimKingBreath(int element,Vector2 seat,bool right,Vector2 target,
            float lead,float speed,Vector2 size,bool stopAtTarget=false)
        {
            Vector2 start=seat+actor.SocketOffset(KingJaw[(int)GuardianActor.Pose.Strike],right);
            Vector2 delta=target-start;
            Vector2 direction=delta.sqrMagnitude>.001f?delta.normalized:(right?Vector2.right:Vector2.left);
            float reach=stopAtTarget?delta.magnitude:Mathf.Clamp(delta.magnitude+1.35f,2.2f,15);
            kingBreath=CampaignHazard.Spawn(this,start,size,direction*speed,lead,Mathf.Max(.08f,reach/speed),Colors[element],element,true);
            kingReleaseAt=Time.time+lead;
            kingBreath.PositionAtSocket(actor.WorldSocket(KingJaw[(int)actor.CurrentPose]),false);
            return kingBreath;
        }

        private void BeginKingPattern(Vector2 origin,float side)
        {
            followupWindupStart=followupWindupEnd=0;
            followupRefuge=null;
            int element=AttackElement;
            float flank=stage.Body.position.x<Center?1:-1;
            switch(element)
            {
                case 1: // Rear away from the target and drive the lower coil into the slab.
                    path[0]=origin+new Vector2(-2.5f*side,2.2f);
                    path[1]=origin;
                    break;
                case 3: // A low jaw sweep from one bank to the other.
                    path[0]=origin+Vector2.right*4.25f*side;
                    path[1]=origin-Vector2.right*3.9f*side;
                    break;
                case 4: // Lift on the draft before diving across the central lane.
                    path[0]=origin+new Vector2(-4.2f*side,2.35f);
                    path[1]=origin+new Vector2(1.45f*side,.12f);
                    break;
                case 5: // Fold up into the shadow over the marked floor and plummet.
                    path[1]=origin+Vector2.right*Mathf.Clamp(stage.Body.position.x-Center,-4.8f,4.8f);
                    path[0]=path[1]+new Vector2(1.25f*side,2.35f);
                    shadowRefuge=3*Mathf.Clamp(Mathf.RoundToInt((path[1].x-Center)/3f)+(path[1].x<=Center?1:-1),-1,1);
                    CampaignHazard.Spawn(this,path[1]+Vector2.up*.55f,new Vector2(1.25f,1.1f),Vector2.zero,
                        windup+attackTime*.23f,.42f,Colors[5],5,true);
                    break;
                default: // Light fires from above the bank; water exhales from a low coil.
                    path[0]=path[1]=origin+new Vector2(flank*4.2f,element==6?1.65f:.12f);
                    kingRight=flank<0;
                    AimKingBreath(element,path[0],kingRight,stage.Body.position+Vector2.up*.47f,windup,
                        element==2?7.1f:8.6f,element==2?new Vector2(1,.65f):new Vector2(1.2f,.45f));
                    return;
            }
            kingRight=path[1].x>path[0].x;
        }

        private void PoseKingPattern(float t,bool warning,bool attacking,ref Vector2 foot,ref bool right,
            ref GuardianActor.Pose pose,ref float height)
        {
            right=kingRight;
            if(warning)return;
            if(attacking)
            {
                if(AttackElement==2 || AttackElement==6)
                {
                    float glide=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.07f,.9f,t));
                    foot=path[0]+new Vector2((right?-1:1)*glide*.85f,Mathf.Sin(glide*Mathf.PI)*.45f-glide*(path[0].y-transform.position.y));
                }
                else if(AttackElement==4)
                    foot.y+=Mathf.Sin(Mathf.Clamp01(t/.72f)*Mathf.PI)*.8f;
                return;
            }
            if(followupWindupEnd<=0)return;
            float pull=Mathf.InverseLerp(followupWindupStart,followupWindupEnd,Time.time);
            float recoil=Mathf.InverseLerp(followupWindupEnd,followupWindupEnd+.45f,Time.time);
            foot=Vector2.Lerp(kingAfterSeat,kingAfterSeat+Vector2.up*.35f,Mathf.Sin(Mathf.PI*pull));
            foot.x+=(right?-1:1)*Mathf.Sin(recoil*Mathf.PI)*.55f;
            if(Time.time<=followupWindupEnd+.12f)height=1;
        }

        private void ScheduleKingAftermath(Vector2 origin,float side)
        {
            int element=AttackElement;
            // Ground ripples grow outwards from the impact point in order.
            if(element==1 || element==3 || element==5 || element==4)
            {
                float hit=element==3?.82f:element==4?.72f:.23f;
                Vector2 impact=path[1];
                if(element==1 || element==3 || element==4)impact+=actor.ContactOffset(element,kingRight,1);
                impact.y=origin.y+.45f;
                for(int i=-2;i<=2;i++)
                {
                    Vector2 start=impact+Vector2.right*i*1.12f;
                    if(Mathf.Abs(start.x-Center)>7f || element==5 && Mathf.Abs(start.x-Center-shadowRefuge)<1.3f)continue;
                    float beat=Mathf.Abs(i)*.12f;
                    var wave=CampaignHazard.Spawn(this,start,new Vector2(1.08f,element==5?1.6f:.86f),
                        Vector2.zero,windup+attackTime*hit+beat,.36f,Colors[element],element,true,beat);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                    wave.ArenaElement=element;
#endif
                }
            }
            if(patternSequence==1 && patternRound==0)return;
            kingAfterSeat=path[1];
            if(element==2 || element==6)
                kingAfterSeat=new Vector2(path[1].x+(kingRight?-.85f:.85f),origin.y);
            float delay=windup+attackTime;
            float recovery=closesAt-opensAt;
            followupWindupStart=started+delay;
            followupWindupEnd=followupWindupStart+AftershockLead;
            opensAt=followupWindupEnd+1.6f;
            closesAt=opensAt+recovery;
            StartCoroutine(KingSecondBreath(delay));
        }

        private IEnumerator KingSecondBreath(float delay)
        {
            yield return new WaitForSeconds(delay);
            if(!Fighting || releasing || ClimaxActive)yield break;

            kingRight=stage.Body.position.x>=kingAfterSeat.x;
            int echo=CrownOrder[(patternRound+1)%CrownOrder.Length];
            AimKingBreath(echo,kingAfterSeat,kingRight,stage.Body.position+Vector2.up*.47f,AftershockLead,9f,new Vector2(.9f,.65f));
            stage.WarnOfGuardianAttack(AftershockLead);
            yield return new WaitForSeconds(AftershockLead);
            if(Fighting && !releasing)stage.PlayGuardianStrike(echo,.7f);
        }
    }
}
