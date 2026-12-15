using System.Collections;
using UnityEngine;

namespace SpiritRuins.Campaign
{
    public partial class CampaignStage
    {
        // The offered hands meet 37 source pixels apart on the two 48-PPU character sprites.
        private const float JoinedDistance=37f/48f;
        internal bool CrossingWithSibling => panel=="crossing";
        private float BridgeEndX => ReunionX+3.05f;

        internal static Sprite CropEndingSprite(Sprite source,Rect rect,Vector2 pivot)
        {
            rect.position+=source.rect.position;
            return Sprite.Create(source.texture,rect,pivot,source.pixelsPerUnit,0,SpriteMeshType.FullRect);
        }

        private static SpriteRenderer Feet(Transform parent)
        {
            var feet=new GameObject("Footsteps").AddComponent<SpriteRenderer>();
            feet.transform.SetParent(parent,false);
            return feet;
        }

        private IEnumerator CrossWithSibling()
        {
            // Keep physics paused through the short epilogue. Only its two actors move.
            panel="crossing";
            dialogueLayer.SetActive(false);
            dialogRoot.SetActive(false);
            Time.timeScale=0;
            var offer=Resources.Load<Sprite>("Cast/HumanOffer");
            var child=siblingGreeting;
            var bottomPivot=new Vector2(.5f,0);
            const int cut=14;
            Sprite Upper(Sprite sprite) => CropEndingSprite(sprite,new Rect(0,cut,sprite.rect.width,sprite.rect.height-cut),bottomPivot);
            Sprite Lower(Sprite sprite) => CropEndingSprite(sprite,new Rect(0,0,sprite.rect.width,cut),bottomPivot);
            var adultUpper=Upper(offer);
            var childUpper=Upper(child);
            var adultSteps=System.Array.ConvertAll(walkingFrames,Lower);
            var childSteps=System.Array.ConvertAll(new[]{child,Resources.Load<Sprite>("Cast/SiblingPass"),Resources.Load<Sprite>("Cast/SiblingRun")},Lower);
            var adultFeet=Feet(hero.transform);
            var childFeet=Feet(transform);
            adultFeet.sortingOrder=humanRenderer.sortingOrder;
            childFeet.sortingOrder=siblingRenderer.sortingOrder;
            humanRenderer.transform.localScale=Vector3.one;
            humanRenderer.sprite=adultUpper;
            humanRenderer.flipX=true;
            humanRenderer.transform.localPosition=Vector3.up*(cut/offer.pixelsPerUnit);
            siblingRenderer.sprite=childUpper;
            siblingRenderer.flipX=false;
            adultFeet.sprite=adultSteps[0];
            childFeet.sprite=childSteps[0];
            float deck=Floor(ReunionX)+.02f;
            const float duration=2.4f;
            for(float time=0;time<duration;time+=Time.unscaledDeltaTime)
            {
                float t=Mathf.Clamp01((time-.38f)/(duration-.64f));
                float travel=Mathf.SmoothStep(0,1,t)*(BridgeEndX-ReunionX);
                float x=ReunionX+travel;
                body.position=new Vector2(x,deck);
                hero.transform.position=body.position;
                int step=Mathf.FloorToInt(travel*6.0f);
                float bob=(step%3==1?1:0)/offer.pixelsPerUnit;
                humanRenderer.transform.localPosition=Vector3.up*(cut/offer.pixelsPerUnit+bob);
                Vector2 childFoot=body.position+Vector2.right*JoinedDistance;
                siblingRenderer.transform.position=childFoot+Vector2.up*(cut/child.pixelsPerUnit+bob);
                childFeet.transform.position=childFoot;
                adultFeet.sprite=adultSteps[step%adultSteps.Length];
                childFeet.sprite=childSteps[step%childSteps.Length];
                yield return null;
            }
            humanRenderer.flipX=false;
            humanRenderer.transform.localPosition=Vector3.zero;
            StandHuman();
            siblingRenderer.sprite=sibling;
            siblingRenderer.transform.position=body.position+Vector2.right*JoinedDistance;
            Destroy(adultFeet.gameObject);
            Destroy(childFeet.gameObject);
            Destroy(adultUpper);
            Destroy(childUpper);
            foreach(var sprite in adultSteps)Destroy(sprite);
            foreach(var sprite in childSteps)Destroy(sprite);
            CommitProgress(()=>Record.complete=true,()=>Show("complete","돌아온 심장이 뛴다. 동생의 손을 잡고 다리를 건넜다."));
        }
    }
}
