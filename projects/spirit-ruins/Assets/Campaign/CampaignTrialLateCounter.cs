#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed partial class CampaignTrial
    {
        private readonly System.Collections.Generic.HashSet<int> counterFrames=new System.Collections.Generic.HashSet<int>();
        private bool DriveLateCounter(CampaignStage s,CampaignBoss boss,ref int dir,ref bool jump)
        {
            if(!boss.LateCounterOpen)return false;
            int chapter=s.chapter;
            Vector2 foot=s.Body.position;
            if(setpieceShots)
            {
                bool close=Mathf.Abs(foot.x-boss.LateFirstPoint.x)<.87f;
                int moment=boss.LateCounterArmed || chapter==6 && boss.LensSetting==2 ? 2 : close ? 1 : 0;
                if(moment>0 && counterFrames.Add(chapter*10+moment))
                    Capture(s,$"GuardianCounters/chapter-{chapter}-action-{moment}",observation:true);
            }
            float target=boss.LateCounterArmed && chapter!=6?boss.LateSecondPoint.x:boss.LateFirstPoint.x;
            float error=target-foot.x-s.Body.velocity.x*.09f;
            dir=Mathf.Abs(error)<.12f?0:error<0?-1:1;
            jump=chapter==4 && !boss.LateCounterArmed && Mathf.Abs(target-foot.x)<1.1f;
            if(chapter==5 && !boss.LateCounterArmed && Mathf.Abs(foot.x-target)<.85f)
                CampaignInput.Held.Add(KeyCode.DownArrow);
            if(chapter==6 && boss.LensSetting!=2 && Mathf.Abs(foot.x-target)<.92f && s.Motor.IsGrounded)
                Press(KeyCode.F);
            return true;
        }
    }
}
#endif
