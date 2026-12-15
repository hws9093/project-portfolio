using UnityEngine;

namespace SpiritRuins.Campaign
{
    // The enemy powers this fixture. Killing it cancels even an active discharge.
    public sealed class CampaignFieldTrap : MonoBehaviour
    {
        public CampaignStage stage;
        public SpriteRenderer discharge;
        public PolygonCollider2D danger;
        private float startsAt, endsAt;
        private bool cycling, hit;

        public void Telegraph()
        {
            if(cycling)return;
            cycling=true;
            hit=false;
            startsAt=Time.time+.95f;
            endsAt=startsAt+.48f;
            discharge.enabled=true;
        }

        public void StopDischarge()
        {
            cycling=false;
            if(discharge)discharge.enabled=false;
            if(danger)danger.enabled=false;
        }

        private void Update()
        {
            if(!cycling || Time.timeScale==0)return;
            if(Time.time>=endsAt){StopDischarge();return;}
            bool active=Time.time>=startsAt;
            float alpha=active?1:.2f+.35f*Mathf.Abs(Mathf.Sin(Time.time*9));
            discharge.color=new Color(1,1,1,alpha);
            if(!active || hit || !stage.HeroCollider)return;
            danger.enabled=true;
            if(danger.Distance(stage.HeroCollider).isOverlapped)
                hit=stage.TryHurt(transform.position.x);
        }
    }
}
