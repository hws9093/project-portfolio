using UnityEngine;
namespace SpiritRuins.Campaign
{
    public sealed class SteamDamage : MonoBehaviour
    {
        public CampaignStage stage;
        private void OnTriggerEnter2D(Collider2D other) => TouchSteam(other);
        private void OnTriggerStay2D(Collider2D other) => TouchSteam(other);
        private void TouchSteam(Collider2D other)
        {
            if(other==stage.HeroCollider)stage.Hurt(transform.position.x);
        }
    }
}
