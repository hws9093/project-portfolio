using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed class CampaignArenaEntrance : MonoBehaviour
    {
        public SpriteRenderer upper,lower,releaseHandle;
        public SpriteMask aperture;
        public BoxCollider2D barrier;
        public float lowerFraction;
        public bool openAir;
        public const float Height=5.05f;
        private float closed;
        private bool entering,opening;
        private bool unlatched;
        internal bool Presenting => entering && closed<1;
        internal bool Sealed => barrier && barrier.enabled;
        internal float Progress => closed;

        private void Awake()
        {
            if(aperture)aperture.sprite=CampaignHazard.Pixel;
            ResetEntrance();
        }

        internal void ResetEntrance()
        {
            entering=opening=false;
            unlatched=false;
            if(releaseHandle)releaseHandle.flipX=false;
            if(barrier)barrier.enabled=false;
            closed=0;
            Pose();
        }

        internal bool Admit(CampaignStage stage,float triggerX)
        {
            if(Sealed)return true;
            float x=stage.Body.position.x;
            if(x>=transform.position.x-2.2f && !stage.HasArenaMemory(transform.position))return false;
            if(!entering)
            {
                if(x<triggerX)return false;
                entering=true;
                if(!openAir)stage.Signal(FieldSound.Device);
            }
            // The player may retreat while the grille is still moving.
            if(x<transform.position.x+.78f){Open();return false;}
            closed=Mathf.MoveTowards(closed,1,Time.deltaTime/1.05f);
            Pose();
            if(closed<1)return false;
            if(barrier)barrier.enabled=true;
            return true;
        }

        internal void Open()
        {
            entering=false;
            opening=true;
            if(barrier)barrier.enabled=false;
        }

        internal bool PlayerRetreated(CampaignStage stage)
        {
            float offset=stage.Body.position.x-transform.position.x;
            if(openAir)return offset<-.8f;
            if(unlatched)
            {
                // Keep the boss and its attacks live until the player walks past the jamb.
                if(offset<-.8f)return true;
                if(offset>3.1f)
                {
                    opening=false;
                    closed=Mathf.MoveTowards(closed,1,Time.deltaTime/.65f);
                    Pose();
                    if(closed>=1){barrier.enabled=true;unlatched=false;releaseHandle.flipX=false;}
                }
                else if(!barrier.enabled)opening=true;
                return false;
            }
            if(!Sealed || !releaseHandle || offset<=.60f)return false;
            // The hero's transform is at the soles; check hand reach against the actual housing.
            Vector2 hand=stage.Body.position+Vector2.up*.63f;
            float distanceSquared=releaseHandle.bounds.SqrDistance(hand);
            if(distanceSquared>3.5f*3.5f)return false;
            bool reachable=stage.Motor.IsGrounded && distanceSquared<=.55f*.55f;
            stage.OfferWorldPrompt(releaseHandle.bounds.center+Vector3.up*(releaseHandle.bounds.extents.y+.32f),"빗장 풀기",reachable);
            if(!reachable)return false;
            if(CampaignInput.Down(CampaignAction.Interact))
            {
                stage.Signal(FieldSound.Device);
                releaseHandle.flipX=true;
                unlatched=true;
                Open();
            }
            return false;
        }

        private void Update()
        {
            if(!opening || entering)return;
            closed=Mathf.MoveTowards(closed,0,Time.deltaTime/.65f);
            Pose();
            if(closed<=0)opening=false;
        }

        private void Pose()
        {
            if(openAir)return;
            float t=Mathf.SmoothStep(0,1,closed);
            MoveSection(upper,1-lowerFraction,true,t);
            MoveSection(lower,lowerFraction,false,t);
        }

        private static void MoveSection(SpriteRenderer sprite,float fraction,bool fromAbove,float t)
        {
            sprite.enabled=fraction>0;
            if(!sprite.enabled)return;
            float span=Height*fraction;
            float y=fromAbove?Height+span*(.5f-t):span*(t-.5f);
            sprite.transform.localPosition=new Vector3(0,y,0);
            sprite.transform.localScale=new Vector3(1.02f/sprite.sprite.bounds.size.x,span/sprite.sprite.bounds.size.y,1);
        }
    }
}
