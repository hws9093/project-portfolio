using UnityEngine;

namespace SpiritRuins.Campaign
{
    [DefaultExecutionOrder(-20)]
    public sealed class CampaignPickup : MonoBehaviour
    {
        public CampaignStage stage;
        public string id;
        public int kind; // bronze, silver, gold, vessel, seed, feather, magnet
        private Vector3 home;
        private bool savedHome;
        private int platformMask;
        private void Start(){Restore();}
        public void Restore()
        {
            if(!savedHome){home=transform.position;savedHome=true;platformMask=LayerMask.GetMask("Platform");}
            transform.position=home;
            gameObject.SetActive(!(kind<3?stage.Record.collected:stage.Items).Contains(id));
        }
        private void Update()
        {
            if(Time.timeScale==0 || CampaignSceneTransition.Busy || stage.Record.ending ||
                stage.JustRespawned || stage.Body.position.y< -5)return;
            Vector3 target=stage.Body.position+Vector2.up*.45f;
            Vector2 position = transform.position;
            float distanceSquared = ((Vector2)target - position).sqrMagnitude;
            const float reachSquared = .85f * .85f;
            bool attracted = kind <= 1 && stage.Magnet > 0 && distanceSquared < 2.5f * 2.5f;
            if (distanceSquared > reachSquared && !attracted) return;
            if (Physics2D.Linecast(position, target, platformMask).collider) return;
            if (attracted)
            {
                transform.position = Vector3.MoveTowards(transform.position, target, 8 * Time.deltaTime);
                if (((Vector2)(target - transform.position)).sqrMagnitude > reachSquared) return;
            }
            if(stage.Pickup(this)) gameObject.SetActive(false);
        }
    }
}
