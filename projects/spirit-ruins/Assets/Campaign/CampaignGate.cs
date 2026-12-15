using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed class CampaignGate : MonoBehaviour
    {
        public CampaignStage stage;
        public string[] required;
        public string id;
        public SpriteRenderer mark, firstRune, secondRune;
        public CampaignDevice firstDevice, secondDevice;
        public Vector2 firstLanding, finalLanding;
        public bool needsGust;
        public int requiredSpirits;
        public string missingHint;
        private BoxCollider2D barrier;
        private Vector2 leafSize;
        private Vector3 restingLeaf;
        private float raised;
        private bool stoodOnFirst, stoodOnLast, registeredSecond;
        private bool passing;
        public bool HasFirstLanding => stoodOnFirst;
        public bool HasSecond => registeredSecond;
        public bool HasFinalLanding => stoodOnLast;
        public bool PassageOpen => barrier && !barrier.enabled;

        internal bool LocalSluice => stage.chapter==2 && secondDevice && secondDevice.element==2;
        public bool AllowsSecondDevice => LocalSluice || !firstDevice || stage.Record.flags.Contains(id) ||
            FirstUsed && (!HasZone(firstLanding) || stoodOnFirst);
        private bool FirstUsed => firstDevice &&
            (firstDevice.LastActivated>float.NegativeInfinity || firstDevice.element==3 && firstDevice.Active);
        private static bool HasZone(Vector2 zone) => zone.y>zone.x;
        private bool OnLanding(Vector2 zone)
        {
            float x=stage.Body.position.x;
            return stage.Motor.IsGrounded && x>=zone.x-.05f && x<=zone.y+.05f;
        }

        private bool OnRaisedWindBridge()
        {
            if(stage.chapter!=4 || !needsGust)return true;
            Bounds platform=firstDevice.surface.GetComponent<Collider2D>().bounds;
            Vector2 feet=stage.Body.position;
            return Time.time-firstDevice.LastActivated>=.23f && Mathf.Abs(feet.y-platform.max.y)<.16f &&
                   feet.x>=platform.min.x-.2f && feet.x<=platform.max.x+.2f;
        }

        private void Start()
        {
            barrier=GetComponent<BoxCollider2D>();
            leafSize=barrier.size;
            restingLeaf=mark.transform.localPosition;
            var mask=new GameObject("Door travel").AddComponent<SpriteMask>();
            mask.transform.SetParent(transform,false);
            mask.transform.localPosition=restingLeaf;
            mask.transform.localScale=new Vector3(leafSize.x+.15f,leafSize.y,1);
            mask.sprite=CampaignHazard.Pixel;
            mark.maskInteraction=SpriteMaskInteraction.VisibleInsideMask;
        }

        public void ResetAttempt()
        {
            stoodOnFirst=stoodOnLast=registeredSecond=passing=false;
        }

        public void RegisterGust()
        {
            if(needsGust && AllowsSecondDevice)registeredSecond=true;
        }

        private void Update()
        {
            if(!barrier || !stage.Body || stage.Record==null || Time.timeScale<=0)return;
            if(stage.Record.flags.Contains(id))
            {
                SetOpen(true);
                return;
            }
            bool ready=stage.Record.SpiritCount>=requiredSpirits;
            if(firstDevice)
            {
                if(!FirstUsed)ResetAttempt();
                if(FirstUsed && HasZone(firstLanding) && (OnLanding(firstLanding) && OnRaisedWindBridge() ||
                   stage.chapter==4 && needsGust && firstDevice.LaunchedRider))
                    stoodOnFirst=true;
                bool firstReady=AllowsSecondDevice;
                if(firstReady && secondDevice && (secondDevice.LastActivated>float.NegativeInfinity || secondDevice.element==3 && secondDevice.Active))
                    registeredSecond=true;
                if(registeredSecond && HasZone(finalLanding) && OnLanding(finalLanding))stoodOnLast=true;
                bool steamReady=(!secondDevice || secondDevice.element!=2 || secondDevice.Active) &&
                                (firstDevice.element!=2 || firstDevice.Active);
                ready=firstReady && registeredSecond && steamReady && (!HasZone(finalLanding) || stoodOnLast);
                if(LocalSluice)ready=secondDevice.Active;
                if(firstRune) firstRune.color=(LocalSluice?FirstUsed:firstReady)?Color.white:Color.gray;
                if(secondRune) secondRune.color=ready?Color.white:Color.gray;
            }
            else foreach(string key in required)ready &= stage.Record.flags.Contains(key);

            float offset=stage.Body.position.x-transform.position.x;
            // The gate stays open until the capsule is clear even if coolant expires mid-crossing.
            if(ready && Mathf.Abs(offset)<.85f)passing=true;
            if(passing && offset<-.85f)passing=false;
            if((ready || passing) && offset>=0)
            {
                stage.CommitProgress(()=>stage.Record.Flag(id),()=>SetOpen(true),"gate:"+id);
                return;
            }
            SetOpen(ready || passing);
            if(!ready && offset>=-3 && offset<.68f && !string.IsNullOrEmpty(missingHint))
                stage.ShowFieldHint(LocalSluice ? CampaignBindings.Label(CampaignAction.Skill)+"  노즐에 물탄 발사" : missingHint);
        }

        private void SetOpen(bool open)
        {
            bool saved=stage.Record.flags.Contains(id);
            raised=saved?1:Mathf.MoveTowards(raised,open?1:0,Time.deltaTime*2.8f);
            float bottom=leafSize.y*raised;
            mark.transform.localPosition=restingLeaf+Vector3.up*bottom;
            mark.enabled=raised<1;
            barrier.enabled=raised<1;
            if(barrier.enabled)
            {
                float remaining=leafSize.y-bottom;
                barrier.size=new Vector2(leafSize.x,remaining);
                barrier.offset=Vector2.up*(bottom+remaining*.5f);
            }
            bool showRunes=!saved;
            if(firstRune)firstRune.enabled=showRunes;
            if(secondRune)secondRune.enabled=showRunes;
        }
    }
}
