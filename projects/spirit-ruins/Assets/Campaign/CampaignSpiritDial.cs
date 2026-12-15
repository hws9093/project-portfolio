using UnityEngine;
using UnityEngine.UI;

namespace SpiritRuins.Campaign
{
    public partial class CampaignStage
    {
        private static readonly Vector2[] SpiritSeats =
        {
            new Vector2(0,26), new Vector2(23,13), new Vector2(23,-13),
            new Vector2(0,-26), new Vector2(-23,-13), new Vector2(-23,13)
        };
        // Keep each sigil legible through shape as well as the six world palettes.
        private static readonly Color32[] SpiritInk =
        {
            new Color32(228,185,117,255), new Color32(114,206,242,255),
            new Color32(255,145,98,255), new Color32(137,221,172,255),
            new Color32(203,151,230,255), new Color32(255,233,147,255)
        };
        private readonly Image[] spiritSeats = new Image[6];
        private Image selectedSpirit, spiritBrackets;
        private RectTransform spiritDial;

        private void BuildSpiritDial(Transform hud)
        {
            var frame = Surface(hud,"Spirit dial",Color.white);
            frame.sprite = Resources.Load<Sprite>("SpiritDial");
            spiritDial = frame.rectTransform;
            spiritDial.anchorMin = spiritDial.anchorMax = new Vector2(1,.5f);
            spiritDial.sizeDelta = new Vector2(72,72);
            spiritDial.anchoredPosition = new Vector2(-49,0);
            for(int i=0;i<spiritSeats.Length;i++)
            {
                spiritSeats[i] = DialIcon(Names[i+1],14);
                spiritSeats[i].sprite = Resources.Load<Sprite>("GuardianMarks/"+(i+1));
                spiritSeats[i].rectTransform.anchoredPosition = SpiritSeats[i];
            }
            selectedSpirit = DialIcon("Equipped spirit",20);
            spiritBrackets = DialIcon("Selected seat",22);
            spiritBrackets.sprite = Resources.Load<Sprite>("SpiritSelection");
        }

        private Image DialIcon(string iconName,float size)
        {
            var image = Surface(spiritDial,iconName,Color.white);
            image.rectTransform.anchorMin=image.rectTransform.anchorMax=Vector2.one*.5f;
            image.rectTransform.sizeDelta=Vector2.one*size;
            image.rectTransform.anchoredPosition=Vector2.zero;
            image.preserveAspect=true;
            return image;
        }

        private void PaintSpiritDial(int element,int mask,bool ready)
        {
            bool visible = !Record.ending;
            spiritDial.gameObject.SetActive(visible);
            if(!visible)return;
            for(int i=0;i<spiritSeats.Length;i++)
            {
                spiritSeats[i].enabled=Record.HasSpirit(i+1);
                spiritSeats[i].color=SpiritInk[i];
            }
            bool equipped = mask>0 && Record.HasSpirit(element);
            selectedSpirit.enabled = spiritBrackets.enabled = equipped;
            if(!equipped)return;
            selectedSpirit.sprite=spiritSeats[element-1].sprite;
            selectedSpirit.color=ready?(Color)SpiritInk[element-1]:Color.Lerp(SpiritInk[element-1],Slate,.40f);
            spiritBrackets.rectTransform.anchoredPosition=SpiritSeats[element-1];
        }

#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
        internal void VerifySpiritDial()
        {
            int lit=0;
            for(int i=0;i<spiritSeats.Length;i++)
            {
                if (!spiritSeats[i].sprite) throw new System.InvalidOperationException("Missing spirit dial glyph");
                if (spiritSeats[i].isActiveAndEnabled) lit |= 1<<i;
            }
            int expected=Record.ending?0:Record.spiritMask;
            bool selected=Record.HasSpirit(equippedSpirit) && !Record.ending;
            if (lit!=expected || selectedSpirit.isActiveAndEnabled!=selected ||
                selected && (selectedSpirit.sprite!=spiritSeats[equippedSpirit-1].sprite ||
                    spiritBrackets.rectTransform.anchoredPosition!=SpiritSeats[equippedSpirit-1]))
                throw new System.InvalidOperationException("Spirit dial differs from saved companions");
            Debug.Log("SPIRIT DIAL PASS chapter="+chapter+" litMask="+lit+" equipped="+equippedSpirit);
        }
#endif
    }
}
