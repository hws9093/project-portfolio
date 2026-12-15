using System.Collections.Generic;
using UnityEngine;

namespace Claw
{
    public static class VoiceLines
    {
        public const string CoinChildCount = "coin_child_count";
        public const string NightStart = "night_start", GhostFound = "night_found", Seal = "night_seal";
        public const string AwarenessFail = "night_awareness_fail", Miss = "night_miss";
        public const string Exhausted = "night_exhausted", GiveUp = "night_give_up", Incident = "day_ghost_incident";

        static readonly IReadOnlyDictionary<string, string> Subtitles = new Dictionary<string, string>
        {
            [CoinChildCount] = "하나, 둘… 하나가 모자라.",
            [NightStart] = "잠깐. 아까 분명히 다 껐는데.",
            [GhostFound] = "…저기 있다.",
            [Seal] = "이제 움직이지 않아.",
            [AwarenessFail] = "나를 봤어.",
            [Miss] = "빠져나갔어.",
            [Exhausted] = "더는 할 수 없다.",
            [GiveUp] = "오늘은 여기까지야.",
            [Incident] = "저기… 방금 인형이 피했어요."
        };

        public static bool TryGetSubtitle(string id, out string subtitle) => Subtitles.TryGetValue(id, out subtitle);

        public static AudioClip LoadClip(string id) =>
            Subtitles.ContainsKey(id) ? Resources.Load<AudioClip>("Voice/" + id) : null;
    }
}
