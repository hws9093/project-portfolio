using System.Collections;
using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed partial class CampaignBoss
    {
        private const float AftershockLead = .90f;
        private float followupWindupStart, followupWindupEnd;
        private float? followupRefuge;
        private bool previousAlternate;
        private int consecutiveResponses;

        private bool ReadApproach(Vector2 origin)
        {
            // A hero on the outer bank draws a sweep; a hero attacking from above
            // draws a ground follow-up. Never let one position loop the same attack.
            Vector2 foot=stage.Body.position-origin;
            bool alternate=AttackElement==3 || AttackElement==6
                ? foot.y>1.25f || Mathf.Abs(foot.x)<2.1f
                : Mathf.Abs(foot.x)>2.65f;
            if(consecutiveResponses>=2 && alternate==previousAlternate)alternate=!alternate;
            consecutiveResponses=alternate==previousAlternate?consecutiveResponses+1:1;
            previousAlternate=alternate;
            return alternate;
        }

        private void ScheduleAftershock(Vector2 origin, float side)
        {
            followupWindupStart = 0;
            followupWindupEnd = 0;
            followupRefuge = null;
            if(patternSequence==1)consecutiveResponses=0;
            if (patternSequence == 1 && patternRound == 0) return;
            float delay = windup + attackTime;
            bool alternate = ReadApproach(origin);
            float duration = alternate ? 1.0f : .63f;
            if(stage.chapter==3 || stage.chapter==4)duration=1.24f;
            float recovery = closesAt - opensAt;
            followupWindupStart = started + delay;
            followupWindupEnd = followupWindupStart + AftershockLead;
            opensAt = started + delay + AftershockLead + duration + .10f;
            closesAt = opensAt + recovery;
            StartCoroutine(Aftershock(origin, side, delay, duration, alternate));
        }

        private IEnumerator Aftershock(Vector2 origin, float side, float delay, float duration, bool alternate)
        {
            yield return new WaitForSeconds(delay);
            if (!Fighting || releasing || !stage.Body) yield break;
            int element = AttackElement;
            float aim = Mathf.Clamp(stage.Body.position.x - origin.x, -3.6f, 3.6f);
            bool late = patternRound >= 2;
            stage.WarnOfGuardianAttack(AftershockLead);
            void Strike(int type, Vector2 offset, Vector2 size, Vector2 velocity)
            {
                CampaignHazard.Spawn(this, origin + offset, size, velocity,
                    AftershockLead, duration, Colors[type], type, true);
            }

            if (alternate) AlternatingAftershock(origin, side);
            else switch (element)
            {
                case 1: // Loose stones fall where the hero stood after the ground split.
                    Strike(1, new Vector2(aim, 4.0f), Vector2.one * .82f, Vector2.down * 5.6f);
                    if (late) Strike(1, new Vector2(aim - Mathf.Sign(aim) * 1.8f, 4.0f),
                        Vector2.one * .72f, Vector2.down * 5.6f);
                    break;
                case 2: // Returning water boils up through the channel between the ledges.
                    Strike(2, new Vector2(Mathf.Clamp(aim, -1.5f, 1.5f), .45f),
                        new Vector2(1.35f, .82f), Vector2.up * 4.4f);
                    if (late) Strike(2, new Vector2(-side * 2.15f, .48f), new Vector2(1.2f, .65f),
                        Vector2.right * (side * 3.5f));
                    break;
                case 3:
                case 4:
                    CastLimbVolley(origin,false,AftershockLead,late,0);
                    break;
                case 5: // The shadows close in on the empty lane without crossing its center.
                    Strike(5, new Vector2(shadowRefuge - 3.7f, 1.2f), new Vector2(.70f, 2.4f),
                        Vector2.right * 4.2f);
                    Strike(5, new Vector2(shadowRefuge + 3.7f, 1.2f), new Vector2(.70f, 2.4f),
                        Vector2.left * 4.2f);
                    break;
                case 6: // Split rays fall on either side of the dark strip on the floor.
                    Strike(6, new Vector2(-2.5f, 3.8f), new Vector2(.86f, 1.1f),
                        new Vector2(1.65f, -5.2f));
                    Strike(6, new Vector2(2.5f, 3.8f), new Vector2(.86f, 1.1f),
                        new Vector2(-1.65f, -5.2f));
                    break;
            }
            if (stage.chapter == 7 && late)
            {
                // The crown borrows a second spirit to sweep the roof above the ground attack.
                int echo = CrownOrder[(patternRound + 1) % CrownOrder.Length];
                Strike(echo, new Vector2(-side * 4.8f, 4.65f), new Vector2(1.45f, .58f),
                    Vector2.right * (side * 9.4f));
            }
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            Debug.Log($"GUARDIAN AFTERSHOCK chapter={stage.chapter} phase={patternRound} element={element} variant={(alternate ? 2 : 1)} lead={AftershockLead:F2}");
#endif
            yield return new WaitForSeconds(AftershockLead);
            if(Fighting && !releasing)stage.PlayGuardianStrike(element,.60f);
        }

        private void AlternatingAftershock(Vector2 origin, float side)
        {
            int element = AttackElement;
            bool late = patternRound >= 2;
            float playerSide = stage.Body.position.x < origin.x ? -1 : 1;
            void Strike(float x, float y, float width, float height, float vx, float vy,
                float beat, float duration)
            {
                CampaignHazard.Spawn(this, origin + new Vector2(x,y), new Vector2(width,height),
                    new Vector2(vx,vy), AftershockLead + beat, duration, Colors[element],
                    element, true, beat);
            }
            switch (element)
            {
                case 1: // Delay the middle slab until both side slabs have landed.
                    Strike(-3, 3.9f, 2.0f, .64f, 0, -7, 0, .47f);
                    Strike(3, 3.9f, 2.0f, .64f, 0, -7, 0, .47f);
                    Strike(0, 3.9f, late ? 2.65f : 1.75f, .64f, 0, -7, .48f, .47f);
                    break;
                case 2: // A tide comes back from the bank immediately behind the first crest.
                    Strike(-4.1f * side, .55f, 1.7f, .82f, 11 * side, 0, 0, .62f);
                    Strike(3.1f * side, .55f, 1.7f, .82f, -11 * side, 0, .47f, .52f);
                    break;
                case 3:
                case 4:
                    CastLimbVolley(origin,true,AftershockLead,late,0);
                    followupRefuge = origin.x;
                    break;
                case 5: // The open lane shifts by one column. The old refuge now has a warning.
                    float nextLane = shadowRefuge == 0 ? 3 * side : 0;
                    for (int lane = -2; lane <= 2; lane++)
                        if (lane * 3 != nextLane) Strike(lane * 3, 1.3f, 2.4f, 2.6f, 0, 0, 0, .56f);
                    followupRefuge = origin.x + nextLane;
                    break;
                case 6: // Ground-level reflections cross the center. The exposed ends stay dark.
                    Strike(-3.2f, .59f, 1.05f, .8f, 6.1f, 0, 0, .96f);
                    Strike(3.2f, .59f, 1.05f, .8f, -6.1f, 0, 0, .96f);
                    followupRefuge = origin.x + 4.8f * playerSide;
                    break;
            }
        }
    }
}
