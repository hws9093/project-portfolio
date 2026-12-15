using UnityEngine;

namespace SpiritRuins.Campaign
{
    public partial class CampaignStage
    {
        private Vector2 shrinePerch, practicePerch;
        private string shrinePracticeFlag;
        private SpriteRenderer companionInConversation;

        private void SetUpShrineSpirit()
        {
            if (chapter < 1 || chapter > 6 || !captiveSpirit || !rescueDevice) return;

            SetMeetingPortrait(captiveSpirit, chapter);
            shrinePerch = (Vector2)rescueDevice.transform.position + new Vector2(.95f, 1.45f);

            int column = chapter == 4 ? 65 : FirstDevice[chapter];
            string deviceId = chapter + ".device." + column;
            var device = System.Array.Find(devices, d => d.id == deviceId);
            practicePerch = device ? (Vector2)device.transform.position + Vector2.up * 1.4f
                                   : new Vector2(column + .5f, Floor(column + .5f) + 1.65f);
            shrinePracticeFlag = chapter == 4 ? "4.practiceGust" : deviceId + ".used";
            RefreshShrineSpirit();
        }

        private void RefreshShrineSpirit()
        {
            if (shrinePracticeFlag == null) return;
            bool speaking = panel == "rescue" || (panel == "skip" && storyPanel == "rescue");
            bool rescued = Record.HasRescued(chapter);
            bool localGuide = rescued && !Record.HasSpirit(chapter) && !Record.flags.Contains(shrinePracticeFlag);
            captiveSpirit.enabled = speaking || !rescued || localGuide;

            // An owned spirit uses its larger speaking likeness only for the conversation.
            if (speaking && companion && equippedSpirit == chapter && !companionInConversation)
            {
                companionInConversation = companion.GetComponent<SpriteRenderer>();
                if (companionInConversation) companionInConversation.forceRenderingOff = true;
            }
            else if (!speaking && companionInConversation)
            {
                companionInConversation.forceRenderingOff = false;
                companionInConversation = null;
            }
            if (!captiveSpirit.enabled) return;

            Vector2 perch = shrinePerch;
            if (speaking)
                perch = body.position + new Vector2(1.35f, 1.45f);
            else if (!rescued && Record.flags.Contains(ReleasedShrine))
            {
                perch.x = rescueDevice.transform.position.x + Mathf.Sin(Time.time * 1.6f) * 1.35f;
                perch.y = rescueDevice.transform.position.y + .55f;
            }
            else if (localGuide)
            {
                // A borrowed spirit stays on its stretch of the map and waits at its own device.
                float t = Mathf.InverseLerp(shrinePerch.x, practicePerch.x, body.position.x + 1.8f);
                perch = Vector2.Lerp(shrinePerch, practicePerch, t);
            }
            float time = speaking ? Time.unscaledTime : Time.time;
            perch.y += Mathf.Sin(time * 3.2f) * .14f;
            captiveSpirit.flipX = body.position.x > perch.x;
            captiveSpirit.transform.position = new Vector3(Mathf.Round(perch.x * 16) / 16, Mathf.Round(perch.y * 16) / 16, 0);
        }

        private void ShowShrineAction(bool nearby, bool pressure)
        {
            Vector3 point = rescueDevice.bounds.center + Vector3.up * (rescueDevice.bounds.extents.y + .36f);
            if (chapter == 1)
                OfferWorldPrompt(point, RescuePrompt[chapter], Mathf.Abs(body.position.x - point.x) < 2.4f, CampaignAction.Jump);
            else
                OfferWorldPrompt(point, RescuePrompt[chapter], nearby || pressure, showKey: !pressure);
        }
    }
}
