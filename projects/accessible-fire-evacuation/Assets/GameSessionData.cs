using System;
using System.Collections.Generic;
using UnityEngine;

// ════════════════════════════════════════════════════════════
// 열거형 정의
// ════════════════════════════════════════════════════════════

/// <summary>게임 전체 상태 머신 상태값</summary>
public enum GameState
{
    Title,
    TypeSelect,
    Briefing,
    Playing,
    Result,
    Paused
}

/// <summary>
/// 장애 유형 – 나중에 Brain (뇌병변), Respiratory (호흡기) 등 추가 가능
/// </summary>
public enum DisabilityType
{
    Visual,     // 시각장애
    Hearing,    // 청각장애
    Physical    // 지체장애
}

// ════════════════════════════════════════════════════════════
// 1회 플레이 세션 데이터
// ════════════════════════════════════════════════════════════

/// <summary>
/// 플레이 한 회차의 모든 측정값을 담는다.
/// DataManager가 이 클래스를 CSV 한 행으로 직렬화한다.
/// </summary>
[Serializable]
public class GameSessionData : MonoBehaviour
{
    // ─── 식별 정보 ───────────────────────────────────────────
    public int      PlayID;                     // DataManager가 채워 줌
    public DateTime StartTime;
    public string   MapName      = "Floor1";
    public string   FireStartZone = "ZoneB";   // FireManager가 채워 줌

    // ─── 장애 유형 ───────────────────────────────────────────
    public DisabilityType SelectedType = DisabilityType.Visual;

    // ─── 결과 ────────────────────────────────────────────────
    public bool   EscapeSuccess = false;
    public bool   IsDead        = false;
    public float  PlayTime      = 0f;       // 총 플레이 시간(초)
    public float  DeathTime     = 0f;       // 사망 시점(초), 0이면 생존
    public string ExitUsed      = "None";   // 탈출에 사용한 비상구 이름

    // ─── 이동 통계 ───────────────────────────────────────────
    public float TotalDistance      = 0f;   // 누적 이동 거리(m)
    public int   ZonesVisited       = 0;    // 방문 구역 수
    public int   DangerZoneEntries  = 0;    // 위험 구역 잘못 진입 횟수

    // ─── 노출 통계 ───────────────────────────────────────────
    public float SmokeExposureAvg   = 0f;
    public float SmokeExposureMax   = 0f;
    public float FinalHP            = 100f;

    // ─── 세션 내 방문 존 목록 ────────────────────────────────
    public List<string> VisitedZoneNames = new List<string>();

    // ─── 재시도 횟수 (같은 유형 연속 플레이) ─────────────────
    public int RetryCount = 0;
}
