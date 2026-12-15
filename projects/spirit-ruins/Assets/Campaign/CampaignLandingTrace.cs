#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpiritRuins.Campaign
{
    // Observer only. Save the actual field camera before takeoff; score the
    // position that physics eventually reaches, including drops and backtracking.
    [DefaultExecutionOrder(900)]
    internal sealed class CampaignLandingTrace : MonoBehaviour
    {
        private CampaignStage stage;
        private CampaignBoss boss;
        private bool haveGround, airborne;
        private Vector2 start;
        private Rect lastView;
        private float leftAt,previousVerticalSpeed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-landingTrace")<0)return;
            SceneManager.sceneLoaded+=(scene,mode)=>
            {
                var field=FindObjectOfType<CampaignStage>();
                if(!field)return;
                var trace=field.gameObject.AddComponent<CampaignLandingTrace>();
                trace.stage=field;
                trace.boss=field.GetComponentInChildren<CampaignBoss>();
                // A headless player's desktop aspect can differ from the captured
                // 960x540 field even when -screen-width and -screen-height are set.
                field.follow.aspect=16f/9f;
            };
        }

        private void LateUpdate()
        {
            if(!stage.Body || stage.Record==null || stage.Record.ending || (boss && boss.Fighting) ||
                stage.DyingForAudit || Time.timeScale<=0f)
            {
                if(airborne && stage.DyingForAudit)Write("death", stage.Body.position);
                haveGround=airborne=false;
                return;
            }
            Vector2 foot=stage.Body.position;
            float verticalSpeed=stage.Body.velocity.y;
            if(stage.Motor.IsGrounded)
            {
                if(airborne && (foot-start).sqrMagnitude>=1f)Write("land",foot);
                RememberView(foot);
                haveGround=true;
                airborne=false;
            }
            else if(haveGround && !airborne)
            {
                leftAt=Time.time;
                airborne=true;
            }
            else if(airborne && previousVerticalSpeed<0f && verticalSpeed>4f)
            {
                // A stomp or spring launches the next arc before IsGrounded changes.
                // The new destination is chosen from the camera at that bounce.
                Write("bounce",foot);
                RememberView(foot);
                leftAt=Time.time;
            }
            previousVerticalSpeed=verticalSpeed;
        }

        private void RememberView(Vector2 foot)
        {
            var camera=stage.follow;
            Vector2 lower=camera.ViewportToWorldPoint(new Vector3(0,0,10));
            Vector2 upper=camera.ViewportToWorldPoint(new Vector3(1,1,10));
            lastView=Rect.MinMaxRect(lower.x,lower.y,upper.x,upper.y);
            start=foot;
        }

        private void Write(string outcome,Vector2 end)
        {
            // Keep a one-foot-wide surface and a visible strip of ground below it.
            bool inView=end.x-.48f>=lastView.xMin && end.x+.48f<=lastView.xMax &&
                end.y-.18f>=lastView.yMin && end.y+.12f<=lastView.yMax;
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "LANDING TRACE {0} chapter={1} start={2:F2},{3:F2} end={4:F2},{5:F2} view={6:F2},{7:F2},{8:F2},{9:F2} seconds={10:F2} visible={11}",
                outcome,stage.chapter,start.x,start.y,end.x,end.y,lastView.xMin,lastView.yMin,
                lastView.xMax,lastView.yMax,Time.time-leftAt,inView));
        }
    }
}
#endif
