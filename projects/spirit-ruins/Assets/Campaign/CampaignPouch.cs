using UnityEngine;
using UnityEngine.UI;

namespace SpiritRuins.Campaign
{
    public partial class CampaignStage
    {
        private readonly Image[] pouchIcons = new Image[2];
        private readonly Text[] pouchKeys = new Text[2];
        private readonly KeyCode[] lastPouchKeys = new KeyCode[2];

        private void BuildPouchHud(Transform canvas)
        {
            for (int i = 0; i < pouchIcons.Length; i++)
            {
                int right = 106 + i * 78;
                var item = Surface(canvas, i == 0 ? "Pocket vessel" : "Pocket seed", Color.white);
                pouchIcons[i] = item;
                item.sprite = Resources.Load<Sprite>(i == 0 ? "ShopLifeVessel" : "ShopSpringSeed");
                item.preserveAspect = true;
                Place(item.rectTransform, 1, 0, 1, 0, -right - 44, 34, right, -78);
                var key = Label(item.transform, "Item key", 16, Parchment, TextAnchor.MiddleCenter);
                pouchKeys[i] = key;
                Place(key.rectTransform, .5f, 0, .5f, 0, -34, -22, -34, 0);
                key.fontStyle = FontStyle.Bold;
                key.resizeTextForBestFit = true;
                key.resizeTextMinSize = 10;
                key.resizeTextMaxSize = 16;
                var outline = key.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color32(29, 23, 30, 255);
                outline.effectDistance = new Vector2(1, -1);
                item.gameObject.SetActive(false);
            }
        }

        private void RefreshPouchHud()
        {
            for (int i = 0; i < pouchIcons.Length; i++)
            {
                var icon = pouchIcons[i];
                if (!icon) continue;
                bool visible = !Record.ending && panel == "" && (i == 0 ? packedVessel : packedSeed);
                if (icon.gameObject.activeSelf != visible) icon.gameObject.SetActive(visible);
                if (!visible) continue;
                var action = i == 0 ? CampaignAction.UseVessel : CampaignAction.UseSeed;
                var key = CampaignBindings.Get(action);
                if (lastPouchKeys[i] != key)
                {
                    lastPouchKeys[i] = key;
                    pouchKeys[i].text = CampaignBindings.Label(action);
                }
                var tint = (i == 0 ? !vessel : motor.IsGrounded) ? Color.white : new Color(.65f,.65f,.65f,1);
                if (icon.color != tint) icon.color = tint;
            }
        }

        private void UsePouchItems()
        {
            if (packedVessel && !vessel && CampaignInput.Down(CampaignAction.UseVessel))
            {
                packedVessel = false;
                vessel = true;
                SyncArmor();
                Signal(FieldSound.Relic);
            }
            if (packedSeed && motor.IsGrounded && CampaignInput.Down(CampaignAction.UseSeed))
            {
                packedSeed = false;
                PlayImpactEffects(false);
                motor.Rebound(true);
                Signal(FieldSound.Rebound);
            }
        }
    }
}
