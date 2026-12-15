using System;
using UnityEngine;

namespace Claw
{
    /// <summary>
    /// 집게 힘 곡선. 잡을 때 강함 → 상승하며 약해짐 → 출구 위에서 다시 강해짐.
    /// 반환값 0~1은 손가락 모터 최대 토크에 곱해진다.
    /// </summary>
    [Serializable]
    public class GripCurve
    {
        [Tooltip("닫는 순간(잡기 단계) 힘 0~1")]
        [Range(0f, 1f)] public float grabStrength = 1f;

        [Tooltip("상승 후 유지되는 약한 힘 0~1. 낮을수록 올라가다 미끄러진다")]
        [Range(0f, 1f)] public float holdStrength = 0.35f;

        [Tooltip("상승 시작 후 grab → hold로 약해지는 데 걸리는 시간(초)")]
        [Min(0f)] public float weakenDuration = 0.5f;

        [Tooltip("약해지는 모양. 가로 0~1 = 경과 비율, 세로 0~1 = 약해진 비율")]
        public AnimationCurve weakenShape = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Tooltip("출구 바로 앞의 힘 0~1. 유지 힘보다 낮으면 출구 앞에서 더 약해진다(실제 기계 느낌)")]
        [Range(0f, 1f)] public float exitStrength = 0.25f;

        [Tooltip("출구까지 남은 수평 거리(m)가 이 값보다 작아지면 힘이 exitStrength 쪽으로 바뀐다")]
        [Min(0.001f)] public float exitBoostDistance = 0.12f;

        /// <summary>현재 단계에서 닫는 힘(0~1). 0이면 집게를 연다.</summary>
        public float Evaluate(ClawState state, float timeInState, float distanceToExit)
        {
            switch (state)
            {
                case ClawState.Grabbing:
                    return grabStrength;
                case ClawState.Ascending:
                {
                    float t = weakenDuration <= 0f ? 1f : Mathf.Clamp01(timeInState / weakenDuration);
                    float k = weakenShape != null && weakenShape.length > 0 ? Mathf.Clamp01(weakenShape.Evaluate(t)) : t;
                    return Mathf.Lerp(grabStrength, holdStrength, k);
                }
                case ClawState.MovingToExit:
                {
                    if (distanceToExit >= exitBoostDistance) return holdStrength;
                    float k = 1f - Mathf.Clamp01(distanceToExit / exitBoostDistance);
                    return Mathf.Lerp(holdStrength, exitStrength, k);
                }
                default:
                    return 0f;
            }
        }

        /// <summary>집게를 닫아야 하는 단계인지.</summary>
        public static bool IsClosingState(ClawState state) =>
            state == ClawState.Grabbing || state == ClawState.Ascending || state == ClawState.MovingToExit;
    }
}
