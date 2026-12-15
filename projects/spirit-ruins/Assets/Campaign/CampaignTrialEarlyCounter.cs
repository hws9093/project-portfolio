#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed partial class CampaignTrial
    {
        private float drainPromptAt;
        private bool drainPromptCaptured;
        private bool DriveEarlyCounter(CampaignStage s,CampaignBoss boss,ref int dir,ref bool jump)
        {
            if(!boss.EarlyTrialOpen)return false;
            var target=boss.ApparatusContact;
            float x=s.Body.position.x;
            if(boss.QuarryLocked)target.x=boss.ClimaxRefugeX(x);
            else if(s.chapter==3)target.x-=.65f;
            float distance=target.x-x-s.Body.velocity.x*.12f;
            dir=Mathf.Abs(distance)<.13f?0:distance>0?1:-1;
            jump=false;
            if(s.chapter==1 && !boss.QuarryLocked && Mathf.Abs(x-target.x)<.64f &&
                System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-quarryStomp")>=0)
            {
                jump=true;
                if(!s.Motor.IsGrounded)CampaignInput.Held.Add(KeyCode.Space);
            }
            if(s.chapter==2 && Mathf.Abs(x-target.x)<.88f && s.Motor.IsGrounded)
            {
                if(drainPromptAt<=0)drainPromptAt=Time.time;
                if(!drainPromptCaptured && Time.time-drainPromptAt>=.20f &&
                    System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-drainHintProof")>=0)
                {
                    var prompt=s.status.canvas.transform.Find("Field HUD/Nearby action");
                    var key=prompt?prompt.Find("Key shadow/Key face/Bound key").GetComponent<UnityEngine.UI.Text>():null;
                    var action=prompt?prompt.Find("Action").GetComponent<UnityEngine.UI.Text>():null;
                    if(!prompt || !prompt.gameObject.activeInHierarchy || !key.isActiveAndEnabled || key.text!=CampaignBindings.Label(CampaignAction.Interact) || action.text!="배수 레버 열기"){Debug.LogError("DRAIN HINT missing visible world prompt");Finish(4);}
                    else
                    {
                        Capture(s,"GuardianCounters/drain-hint",observation:true);
                        Debug.Log($"DRAIN HINT PASS position={prompt.transform.position} key={key.text} action={action.text}");
                    }
                    drainPromptCaptured=true;
                }
                if(Time.time-drainPromptAt>.46f)Press(CampaignBindings.Get(CampaignAction.Interact));
            }
            if(s.chapter==3 && Mathf.Abs(x-target.x)<.60f)
            {
                if(s.FacingDirection!=1)dir=1;
                Press(SoloSpirit>0?KeyCode.X:KeyCode.Z);
            }
            return true;
        }
    }
}
#endif
