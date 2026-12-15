using UnityEngine;
using UnityEngine.UI;

namespace SpiritRuins.Campaign
{
    public partial class CampaignStage
    {
        private RectTransform skillSlot, cooldownShade;
        private Image skillGlyph;
        private Text skillKey, cooldownText;
        private CampaignDevice nearbySkillDevice;
        private Image[] gustPips;
        private int displayedCharges = -2;
        private int displayedSpell = -1, displayedTenths = -1;
        private KeyCode displayedBinding;

        private void BuildSkillSlot(Transform overlay)
        {
            skillSlot = Surface(overlay, "Equipped skill", new Color32(28,24,32,255)).rectTransform;
            Place(skillSlot,1,0,1,0,-84,22,22,-88);
            var rim = Surface(skillSlot,"Iron edge",new Color32(158,142,117,255));
            Place(rim.rectTransform,0,0,1,1,2,2,2,2);
            var inset = Surface(rim.transform,"Socket",new Color32(40,45,53,255));
            Place(inset.rectTransform,0,0,1,1,2,2,2,2);
            var face = Surface(inset.transform,"Ability",new Color32(49,57,62,255));
            Place(face.rectTransform,0,0,1,1,0,19);
            skillGlyph = Surface(face.transform,"Skill icon",Color.white);
            skillGlyph.preserveAspect=true;
            Place(skillGlyph.rectTransform,0,0,1,1,3,1,3,1);
            cooldownShade=Surface(face.transform,"Recharge",new Color32(18,19,32,194)).rectTransform;
            Place(cooldownShade,0,0,1,0);
            cooldownText=Label(face.transform,"Remaining cooldown",19,Color.white,TextAnchor.MiddleCenter);
            Place(cooldownText.rectTransform,0,0,1,1);
            cooldownText.gameObject.AddComponent<Outline>().effectDistance=new Vector2(1,-1);
            gustPips = new Image[CampaignMotor.MaxGustCharges];
            for (int i=0; i<gustPips.Length; i++)
            {
                var pip = Surface(face.transform, "Wind charge " + (i+1), Sage);
                Place(pip.rectTransform, i/3f, 0, (i+1)/3f, 0, 2, 1, 2, -5);
                gustPips[i] = pip;
            }
            skillKey=Label(inset.transform,"Skill binding",15,Parchment,TextAnchor.MiddleCenter);
            skillKey.resizeTextForBestFit=true;
            skillKey.resizeTextMinSize=9;
            skillKey.resizeTextMaxSize=15;
            Place(skillKey.rectTransform,0,0,1,0,1,0,1,-19);
            skillSlot.gameObject.SetActive(false);
        }

        private void RefreshSkillSlot()
        {
            if (!skillSlot) return;
            bool up=CampaignInput.Hold(CampaignAction.AimUp);
            int spell=nearbySkillDevice && !(equippedSpirit==4 && up) ? nearbySkillDevice.element : equippedSpirit;
            bool visible=spell>0 && !Record.ending && panel=="";
            if(skillSlot.gameObject.activeSelf!=visible)skillSlot.gameObject.SetActive(visible);
            if(!visible)return;
            var key=CampaignBindings.Get(CampaignAction.Skill);
            if(displayedSpell!=spell || displayedBinding!=key)
            {
                displayedBinding=key;
                displayedSpell=spell;
                skillKey.text=CampaignBindings.Label(CampaignAction.Skill);
                int form=spell==2?CombatEffectArt.WaterBolt:spell==5?CombatEffectArt.ShadowCloak:spell;
                skillGlyph.sprite=spell==3?CombatEffectArt.Fireball(1):CombatEffectArt.Frame(form,1);
            }
            bool wind = spell == 4;
            int charges = wind ? motor.GustCharges : -1;
            if (displayedCharges != charges)
            {
                for (int i=0; i<gustPips.Length; i++)
                {
                    gustPips[i].enabled = wind;
                    gustPips[i].color = i < charges ? Sage : Slate;
                }
                displayedCharges = charges;
            }
            float remaining = wind ? motor.NextGustChargeIn : Mathf.Max(0,skillReadyAt[spell]-Time.time);
            float shade = motor.ControlsLocked ? 1f : wind && charges > 0 ? 0f :
                Mathf.Clamp01(remaining / (wind ? CampaignMotor.GustRechargeSeconds : SkillCooldown));
            if(cooldownShade.anchorMax.y!=shade)cooldownShade.anchorMax=new Vector2(1,shade);
            int tenths=Mathf.CeilToInt(remaining*10);
            if(tenths!=displayedTenths)
            {
                displayedTenths=tenths;
                cooldownText.text=tenths>0?(tenths*.1f).ToString("0.0"):"";
            }
        }
    }
}
