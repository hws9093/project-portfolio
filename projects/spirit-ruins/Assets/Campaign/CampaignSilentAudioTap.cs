#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using UnityEngine;

namespace SpiritRuins.Campaign
{
    // Installed on scene listeners by the opt-in QA recorder before their first Start.
    public sealed class CampaignSilentAudioTap : MonoBehaviour
    {
        internal CampaignMixCapture owner;
        private void OnAudioFilterRead(float[] data,int channels)
        {
            try { owner?.ReadMix(data,channels); }
            finally { Array.Clear(data,0,data.Length); }
        }
    }
}
#endif
