#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed partial class CampaignTrial
    {
        private bool sightJumpMovie,sightRetryMovie,quarryStarted,quarryTurned,quarryJumped,quarryAir,quarryLanded,quarryDied,quarryReturned;
        private float quarryStart,quarryJumpAt,quarryReturnAt,quarryRetryJumpAt=float.NegativeInfinity;
        private int returnJump;
        private bool reachedSpikeAgain;

        private void PlayQuarryTake(CampaignStage s)
        {
            if(!s.Body || !s.Motor || s.Record==null)return;
            // Recreate the approach from the saved quarry standard. From this frame on,
            // every movement, collision, kill and respawn uses the normal game systems.
            if(!quarryStarted)
            {
                if(s.SavePending || Time.timeScale<=0)return;
                s.Body.position=new Vector2(50.85f,2.53f);
                s.Body.velocity=Vector2.zero;
                s.Motor.ResetAtCheckpoint();
                Physics2D.SyncTransforms();
                s.FramePlayerAndGuardian(true);
                quarryStarted=true;quarryStart=Time.time;
                return;
            }
            if(s.DyingForAudit)
            {
                if(!quarryDied)
                {
                    CampaignMovieCapture.MarkQuarryTake("death",s);
                    if(observedSpikeContact)Debug.Log("QUARRY SPIKE collider="+observedSpikeContact.transform.position);
                }
                quarryDied=true;return;
            }
            if(quarryDied)
            {
                if(!quarryReturned && s.Motor.IsGrounded && Mathf.Abs(s.Body.position.x-61.5f)<.2f)
                {
                    quarryReturned=true;
                    quarryReturnAt=Time.time;
                    CampaignMovieCapture.MarkQuarryTake("return",s);
                }
                if(quarryReturned)RetraceQuarry(s);
                return;
            }
            if(quarryLanded || Time.time<quarryStart+.90f)return;
            float x=s.Body.position.x;
            if(!quarryTurned && x<52.12f){CampaignInput.AxisValue=1;return;}
            if(!quarryTurned){quarryTurned=true;CampaignMovieCapture.MarkQuarryTake("turn",s);}
            CampaignInput.AxisValue=-1;
            if(!sightJumpMovie)return;
            if(!quarryJumped && x<=49.60f && s.Motor.IsGrounded)
            {
                quarryJumped=true;quarryJumpAt=Time.time;
                CampaignMovieCapture.MarkQuarryTake("jump",s);
            }
            if(!quarryJumped)return;
            if(Time.time<quarryJumpAt+.23f)CampaignInput.Held.Add(KeyCode.Space);
            if(!s.Motor.IsGrounded)quarryAir=true;
            if(quarryAir && s.Motor.IsGrounded)
            {
                CampaignInput.AxisValue=0;
                quarryLanded=true;
                CampaignMovieCapture.MarkQuarryTake("land",s);
            }
        }

        private void RetraceQuarry(CampaignStage s)
        {
            if(Time.time<quarryReturnAt+.24f || quarryLanded)return;
            float x=s.Body.position.x;
            CampaignInput.AxisValue=-1;
            float launchX=returnJump==0 ? 59.40f : returnJump==1 ? 55.05f : 50.00f;
            if(returnJump<3 && x<=launchX && s.Motor.IsGrounded && Time.time>quarryRetryJumpAt+.40f)
            {
                quarryRetryJumpAt=Time.time;
                returnJump++;
            }
            if(Time.time<quarryRetryJumpAt+.26f)CampaignInput.Held.Add(KeyCode.Space);
            if(!reachedSpikeAgain && x<=46.96f)
            {
                reachedSpikeAgain=true;
                CampaignMovieCapture.MarkQuarryTake("revisit",s);
            }
            if(reachedSpikeAgain && x<45f && s.Motor.IsGrounded)
            {
                CampaignInput.AxisValue=0;
                quarryLanded=true;
                CampaignMovieCapture.MarkQuarryTake("safe",s);
            }
        }
    }
}
#endif
