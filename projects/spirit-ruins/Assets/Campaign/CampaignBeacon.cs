using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed class CampaignBeacon : MonoBehaviour
    {
        public CampaignStage stage;
        public int checkpoint;
        public SpriteRenderer lamp;
        private const float Pixel = 1f / 16f;
        private static Sprite poleSprite, rolledCloth, raisedCloth;
        private SpriteRenderer pennant;
        private int savedMarker = -1;
        private float height, targetHeight;

        private void Awake()
        {
            if (!poleSprite)
            {
                poleSprite = CampaignHazard.Raster(
                    ".#.", "###", ".#.", ".#+", ".#+", ".#+", ".#+", ".#+", ".#+",
                    ".#+", ".#+", ".#+", ".#+", ".#+", ".#+", ".#+", ".#+");
                rolledCloth = CampaignHazard.Raster(
                    "##+.", "###+", "+##+", ".##+", ".#+.", ".#+.", "..+.");
                raisedCloth = CampaignHazard.Raster(
                    "####+........", "#######+.....", "###########++", "##+########+.",
                    "+##+++####+..", "+#####+++....", ".++#####+....", "...+++++++...");
            }
            var pole = AddLayer("Brass standard", poleSprite);
            pole.transform.localPosition = new Vector3(-2f * Pixel, 12f * Pixel, 0);
            pole.color = new Color32(186, 161, 111, 255);
            pole.sortingOrder = lamp.sortingOrder - 1;
            pennant = AddLayer("Checkpoint pennant", rolledCloth);
            pennant.sortingOrder = lamp.sortingOrder + 1;
            pennant.flipX = true;
        }

        private SpriteRenderer AddLayer(string label, Sprite sprite)
        {
            var layer = new GameObject(label).AddComponent<SpriteRenderer>();
            layer.transform.SetParent(transform, false);
            layer.sortingLayerID = lamp.sortingLayerID;
            SetPixelSprite(layer, sprite);
            return layer;
        }

        // Raster sprites are one unit wide. Match the masonry's native 16 pixels per unit.
        private static void SetPixelSprite(SpriteRenderer layer, Sprite sprite)
        {
            layer.sprite = sprite;
            layer.transform.localScale = Vector3.one * (sprite.rect.width * Pixel);
        }

        private void LateUpdate()
        {
            if (stage.Record == null) return;
            int marker = stage.Record.checkpoint;
            if (savedMarker != marker)
            {
                bool initial = savedMarker < 0;
                bool current = marker == checkpoint;
                bool passed = marker > checkpoint;
                savedMarker = marker;
                SetPixelSprite(pennant, current ? raisedCloth : rolledCloth);
                pennant.color = current ? new Color32(127, 222, 186, 255) :
                    passed ? new Color32(116, 147, 137, 255) : new Color32(132, 157, 164, 255);
                lamp.color = current ? Color.white : new Color(.65f,.71f,.72f);
                targetHeight = current ? 18f : passed ? 11f : 8f;
                if (initial) height = targetHeight;
                if (current && !initial)
                {
                    stage.Signal(FieldSound.Beacon);
                    stage.ShowFieldHint("부활 지점 저장");
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                    if (CampaignInput.Replay)
                        Debug.Log($"CHECKPOINT PENNANT chapter={stage.chapter} saved={marker} player={stage.Body.position}");
#endif
                }
            }
            else if (height == targetHeight) return;
            height = Mathf.MoveTowards(height, targetHeight, 30f * Time.deltaTime);
            Vector2 dimensions = pennant.sprite.rect.size;
            pennant.transform.localPosition = new Vector3(
                (-2.5f - dimensions.x * .5f) * Pixel, (height - dimensions.y * .5f) * Pixel, 0);
        }
    }
}
