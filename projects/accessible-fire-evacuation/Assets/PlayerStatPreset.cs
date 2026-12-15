using UnityEngine;

// ????????????????????????????????????????????????????????????
// 플레이어 스탯 구조체
// ????????????????????????????????????????????????????????????

/// <summary>
/// 장애 유형별로 적용할 플레이어 능력치 묶음.
/// Inspector에서 직접 수치 조정이 가능하도록 [System.Serializable] 처리.
/// </summary>
[System.Serializable]
public struct PlayerStatPreset
{
    [Header("이동")]
    [Tooltip("초당 이동 속도 (m/s)")]
    public float MoveSpeed;

    [Tooltip("초당 회전 감도 배율 (1 = 기본)")]
    public float RotateSpeedMultiplier;

    [Header("시야")]
    [Tooltip("시야 반경 배율 (1 = 100%, 0.3 = 30%)")]
    public float VisualRangeMultiplier;

    [Tooltip("포스트프로세싱 블러 강도 (0 = 없음)")]
    public float VisionBlurIntensity;

    [Header("청각")]
    [Tooltip("효과음 수신 여부 (false = 청각장애)")]
    public bool CanHearSFX;

    [Tooltip("안내 방송 수신 여부")]
    public bool CanHearAnnouncement;

    [Header("상호작용")]
    [Tooltip("문 열기 소요 시간 배율 (1 = 기본, 2 = 2배 느림)")]
    public float DoorOpenTimeMultiplier;

    [Tooltip("계단 진입 시 속도 배율 (1 = 변화 없음)")]
    public float StairSpeedMultiplier;

    [Tooltip("좁은 통로 진입 시 속도 배율")]
    public float NarrowPathSpeedMultiplier;
}

// ????????????????????????????????????????????????????????????
// 프리셋 ScriptableObject
// ????????????????????????????????????????????????????????????

/// <summary>
/// 장애 유형 3종의 스탯 프리셋을 한 곳에서 관리하는 ScriptableObject.
/// Assets 우클릭 → Create → FireEscape → DisabilityPresets 로 생성.
/// </summary>
[CreateAssetMenu(menuName = "FireEscape/DisabilityPresets", fileName = "DisabilityPresets")]
public class DisabilityPresets : ScriptableObject
{
    [Header("기준 (장애 없음)")]
    public PlayerStatPreset Normal = new PlayerStatPreset
    {
        MoveSpeed = 4.0f,
        RotateSpeedMultiplier = 1.0f,
        VisualRangeMultiplier = 1.0f,
        VisionBlurIntensity = 0f,
        CanHearSFX = true,
        CanHearAnnouncement = true,
        DoorOpenTimeMultiplier = 1.0f,
        StairSpeedMultiplier = 1.0f,
        NarrowPathSpeedMultiplier = 1.0f
    };

    [Header("시각장애 (Visual)")]
    [Tooltip("좁은 시야, 연기 시 더 심해짐, 표지판 식별 어려움")]
    public PlayerStatPreset Visual = new PlayerStatPreset
    {
        MoveSpeed = 3.5f,
        RotateSpeedMultiplier = 0.8f,
        VisualRangeMultiplier = 0.3f,   // 시야 30%
        VisionBlurIntensity = 0.7f,   // 강한 블러
        CanHearSFX = true,   // 소리는 들림 (대체 정보)
        CanHearAnnouncement = true,
        DoorOpenTimeMultiplier = 1.2f,
        StairSpeedMultiplier = 0.85f,
        NarrowPathSpeedMultiplier = 0.9f
    };

    [Header("청각장애 (Hearing)")]
    [Tooltip("경보/방송/폭발음 차단, 시각 경고 UI로만 정보 수신")]
    public PlayerStatPreset Hearing = new PlayerStatPreset
    {
        MoveSpeed = 4.0f,   // 이동 능력은 정상
        RotateSpeedMultiplier = 1.0f,
        VisualRangeMultiplier = 1.0f,   // 시야 정상
        VisionBlurIntensity = 0f,
        CanHearSFX = false,  // 효과음 차단
        CanHearAnnouncement = false,  // 안내 방송 차단
        DoorOpenTimeMultiplier = 1.0f,
        StairSpeedMultiplier = 1.0f,
        NarrowPathSpeedMultiplier = 1.0f
    };

    [Header("지체장애 (Physical)")]
    [Tooltip("이동 느림, 계단/좁은 통로 매우 불리, 문 열기 지연")]
    public PlayerStatPreset Physical = new PlayerStatPreset
    {
        MoveSpeed = 2.0f,   // 절반 속도
        RotateSpeedMultiplier = 0.7f,
        VisualRangeMultiplier = 1.0f,   // 시야 정상
        VisionBlurIntensity = 0f,
        CanHearSFX = true,
        CanHearAnnouncement = true,
        DoorOpenTimeMultiplier = 2.5f,   // 문 2.5배 느림
        StairSpeedMultiplier = 0.35f,  // 계단 매우 느림
        NarrowPathSpeedMultiplier = 0.5f
    };

    /// <summary>유형 enum으로 프리셋 반환</summary>
    public PlayerStatPreset GetPreset(DisabilityType type)
    {
        return type switch
        {
            DisabilityType.Visual => Visual,
            DisabilityType.Hearing => Hearing,
            DisabilityType.Physical => Physical,
            _ => Normal
        };
    }
}