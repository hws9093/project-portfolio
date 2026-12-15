using System;
using System.Collections;
using UnityEngine;

namespace Claw
{
    public enum HapticKind { Light, Touch, Grab, Drop, Success }

    /// <summary>
    /// 모바일 진동 훅. 지금은 Android에서 기본 진동만 호출한다.
    /// 세기·패턴별 진동은 이 함수 안만 바꾸면 된다(예: Android VibrationEffect 플러그인).
    /// </summary>
    public static class Haptics
    {
        public static bool Enabled = true;
        public static event Action<HapticKind> Fired;
        public static HapticKind? LastKind { get; private set; }

        public static void Play(HapticKind kind)
        {
            LastKind = kind;
            Fired?.Invoke(kind);
            if (!Enabled) return;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (kind == HapticKind.Grab || kind == HapticKind.Drop || kind == HapticKind.Success)
                Handheld.Vibrate();
#endif
        }
    }

}
