#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SpiritRuins.Campaign
{
    public sealed partial class CampaignTrial
    {
        private int vesselLeg=-2,vesselJumps;
        private float jumpSince=-10,vesselDeadline;
        private CampaignEncounter bounty;
        private bool huntingBat;

        private static RaycastHit2D FloorAt(float x,bool main)
        {
            foreach(var hit in Physics2D.RaycastAll(new Vector2(x,14),Vector2.down,22,LayerMask.GetMask("Platform")))
                if(!hit.collider.isTrigger && hit.normal.y>.65f && (main?hit.collider is TilemapCollider2D:hit.collider.usedByEffector))
                    return hit;
            return default;
        }

        private void StartVesselApproach(CampaignStage stage,float x)
        {
            var ground=FloorAt(x,true);
            if(!ground)throw new InvalidOperationException("Missing route floor at "+x);
            stage.Body.position=ground.point+Vector2.up*.04f;
            stage.Body.velocity=Vector2.zero;
            stage.Motor.ResetAtCheckpoint();
            Physics2D.SyncTransforms();
            jumpSince=-10;
            vesselDeadline=Time.unscaledTime+9;
        }

        private bool FailVessel(string reason)
        {
            Debug.LogError("VESSEL ROUTE FAIL "+reason);
            Finish(4);
            return true;
        }

        private bool ProbeVesselRoute(CampaignStage stage)
        {
            if(stage.InConversation || !stage.Body)return false;
            if(stage.chapter!=1 && stage.chapter!=7)return FailVessel("requires C1 or C7");
            bool earth=stage.chapter==1;
            string id=earth?"1.3.7":"7.bat.vessel";
            if(vesselLeg==-2)
            {
                bounty=Array.Find(stage.GetComponentsInChildren<CampaignEncounter>(),room=>room.guard && room.guard.mapColumn==(earth?30:137));
                if(!bounty || bounty.Cleared)return FailVessel("missing fresh optional guard");
                // The altar branch begins after the star seal, on its far bank.
                StartVesselApproach(stage,earth?34.5f:133.55f);
                vesselLeg=earth?-1:0;
                return true;
            }
            if(stage.DyingForAudit || Time.unscaledTime>vesselDeadline)
                return FailVessel($"chapter={stage.chapter} leg={vesselLeg} at={stage.Body.position} guard={bounty.Cleared} enemy={bounty.guard.transform.position} active={stage.ActiveElement} facing={stage.FacingDirection} jumps={vesselJumps} died={stage.DyingForAudit} items={string.Join(",",stage.Items)}");
            if(earth && vesselLeg>=0 && !bounty.Cleared)
                return true; // The retractable step deploys after the guard defeat is saved.
            if(vesselLeg==-1)
            {
                CampaignInput.AxisValue=1;
                if(stage.Items.Contains(id))return FailVessel("heart collected from lower road");
                if(stage.Body.position.x>=40.43f)
                {
                    Debug.Log("VESSEL ROUTE LOWER PASS walked below heart, no pickup");
                    // Isolate the optional climbing route in its guard-cleared state.
                    // The standard weakness hit deploys the real retractable step.
                    if(!bounty.guard.ReceiveSpell(4))return FailVessel("quarry guard fixture could not open the step");
                    StartVesselApproach(stage,23.5f);
                    vesselLeg=0;
                }
                return true;
            }
            Vector2 foot=stage.Body.position;
            var guard=bounty.guard;
            if(!earth && huntingBat && !bounty.Cleared)
            {
                // Fire from the eastern stair, before crossing the bat's diving path.
                // A horizontal light ray fired under the high shelf hits the masonry.
                Vector2 origin=foot+Vector2.up*.5f;
                Vector2 offset=(Vector2)guard.transform.position-origin;
                int facing=offset.x<0?-1:1;
                if(stage.FacingDirection!=facing)CampaignInput.AxisValue=facing;
                bool clear=!Physics2D.Linecast(origin,guard.transform.position,LayerMask.GetMask("Platform"));
                if(clear && Mathf.Abs(offset.x)<5.4f && Mathf.Abs(offset.y)<.42f)Press(KeyCode.X);
                if(stage.Motor.IsGrounded && Time.time-jumpSince>.55f)
                {
                    jumpSince=Time.time;
                    vesselJumps++;
                }
                if(Time.time-jumpSince<.095f || !stage.Motor.IsGrounded && stage.Body.velocity.y>.6f && Time.time-jumpSince<.46f)
                    CampaignInput.Held.Add(KeyCode.Space);
                return true;
            }
            // The quarry branch begins on the approach shelf, crosses the guard's
            // retractable step and the old gold ledge, then reaches the new heart.
            float[] waypoints=earth?QuarryHeartPath:AltarHeartPath;
            var goal=FloorAt(waypoints[vesselLeg],false);
            if(!goal)return FailVessel($"missing branch shelf {waypoints[vesselLeg]}");
            Vector2 velocity=stage.Body.velocity;
            float dx=goal.point.x-foot.x;
            float stopping=velocity.x*Mathf.Abs(velocity.x)/(stage.Motor.IsGrounded?110f:54f);
            float aim=dx-stopping;
            CampaignInput.AxisValue=Mathf.Abs(aim)<.055f?0:Math.Sign(aim);
            if(stage.Motor.IsGrounded && Mathf.Abs(dx)<.32f && Mathf.Abs(foot.y-goal.point.y)<.14f)
            {
                if(vesselLeg+1<waypoints.Length)
                {
                    vesselLeg++;
                    if(!earth)huntingBat=true;
                    vesselDeadline=Time.unscaledTime+9;
                }
                else if(stage.Items.Contains(id) && vesselJumps>0)
                {
                    Debug.Log($"VESSEL ROUTE PASS chapter={stage.chapter} id={id} shelf={goal.point} jumps={vesselJumps} guardCleared={bounty.Cleared}");
                    Finish(0);
                }
                return true;
            }
            float lead=earth && vesselLeg==2?2.62f:1.22f;
            bool near=dx>0?foot.x>=goal.collider.bounds.min.x-lead:foot.x<=goal.collider.bounds.max.x+lead;
            if(near && stage.Motor.IsGrounded && goal.point.y>foot.y+.16f && Time.time-jumpSince>.32f)
            {
                jumpSince=Time.time;
                vesselJumps++;
            }
            if(Time.time-jumpSince<.095f || !stage.Motor.IsGrounded && velocity.y>.6f && Time.time-jumpSince<.46f)
                CampaignInput.Held.Add(KeyCode.Space);
            return true;
        }

        private static readonly float[] QuarryHeartPath={26.5f,31f,35.5f,39.5f};
        private static readonly float[] AltarHeartPath={140.5f,137.5f};
    }
}
#endif
