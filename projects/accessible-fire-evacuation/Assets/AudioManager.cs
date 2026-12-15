using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 사운드 카테고리별 재생/뮤트를 관리한다.
///
/// 카테고리
///   BGM        : 배경음 (항상 재생)
///   Alert      : 화재 경보, 사이렌 → 청각장애 시 차단
///   SFX        : 발소리, 문 소리, 폭발 → 청각장애 시 차단
///   Voice      : 안내 방송, NPC 외침 → 청각장애 시 차단
///
/// 청각장애 체험 핵심:
///   이동 속도가 느린 게 아니라 "상황 변화를 늦게 인지" 하도록
///   Alert/Voice 차단 + 시각 경고 UI 보정값(visualWarningMultiplier) 제공
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    // ─── AudioSource 슬롯 (Inspector 연결) ───────────────────
    [Header("BGM")]
    [SerializeField] private AudioSource bgmSource;

    [Header("Alert (경보/사이렌)")]
    [SerializeField] private AudioSource alertSource;

    [Header("SFX Pool")]
    [SerializeField] private AudioSource[] sfxSources;     // 동시 재생용 풀
    private int sfxPoolIndex = 0;

    [Header("Voice (안내 방송 / NPC 외침)")]
    [SerializeField] private AudioSource voiceSource;

    // ─── 핵심 변수 ───────────────────────────────────────────
    [Header("청각 설정")]
    [SerializeField] private bool  canReceiveAudioWarning  = true;  // Alert/Voice 수신 여부
    [SerializeField] private float visualWarningMultiplier = 1.0f;  // 시각 UI 강조 배율

    // ─── 볼륨 기본값 ─────────────────────────────────────────
    [Header("볼륨")]
    [Range(0f, 1f)] [SerializeField] private float bgmVolume   = 0.4f;
    [Range(0f, 1f)] [SerializeField] private float alertVolume = 0.9f;
    [Range(0f, 1f)] [SerializeField] private float sfxVolume   = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float voiceVolume = 0.9f;

    // ─── 이벤트 ──────────────────────────────────────────────
    /// <summary>청각장애 유형이 놓친 경고 이벤트 발생 시 UIManager가 구독</summary>
    public event System.Action<WarningType> OnMissedAudioWarning;

    // ════════════════════════════════════════════════════════
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        InitializeVolumes();
    }

    private void InitializeVolumes()
    {
        if (bgmSource   != null) bgmSource.volume   = bgmVolume;
        if (alertSource != null) alertSource.volume = alertVolume;
        if (voiceSource != null) voiceSource.volume = voiceVolume;
        foreach (var s in sfxSources)
            if (s != null) s.volume = sfxVolume;
    }

    // ════════════════════════════════════════════════════════
    // 외부 공개 API
    // ════════════════════════════════════════════════════════

    /// <summary>PlayerManager.ApplyDisabilityPreset() 에서 호출</summary>
    public void ApplyHearingSettings(bool canHearSFX, bool canHearAnnouncement)
    {
        canReceiveAudioWarning = canHearSFX;   // Alert/SFX 통합

        // 청각장애이면 시각 경고 UI를 더 강하게 표시
        visualWarningMultiplier = canHearSFX ? 1.0f : 2.0f;

        ApplyMuteState(canHearSFX, canHearAnnouncement);

        Debug.Log($"[AudioManager] 청각 설정 → SFX:{canHearSFX}, 방송:{canHearAnnouncement}, " +
                  $"시각경고배율:{visualWarningMultiplier}");
    }

    private void ApplyMuteState(bool canHearSFX, bool canHearAnnouncement)
    {
        // Alert 뮤트
        if (alertSource != null)
            alertSource.volume = canHearSFX ? alertVolume : 0f;

        // SFX 풀 뮤트
        foreach (var s in sfxSources)
            if (s != null) s.volume = canHearSFX ? sfxVolume : 0f;

        // Voice 뮤트
        if (voiceSource != null)
            voiceSource.volume = canHearAnnouncement ? voiceVolume : 0f;
    }

    // ─── BGM ─────────────────────────────────────────────────

    public void PlayBGM(AudioClip clip)
    {
        if (bgmSource == null || clip == null) return;
        bgmSource.clip = clip;
        bgmSource.loop = true;
        bgmSource.Play();
    }

    public void StopBGM() => bgmSource?.Stop();

    // ─── Alert (화재 경보) ────────────────────────────────────

    /// <summary>
    /// 경보를 재생한다.
    /// 청각장애 유형이면 소리 없이 OnMissedAudioWarning 이벤트만 발행
    /// → UIManager가 받아서 점멸/경고 아이콘 표시
    /// </summary>
    public void PlayAlert(AudioClip clip)
    {
        if (alertSource == null || clip == null) return;

        if (!canReceiveAudioWarning)
        {
            // 청각장애: 소리 차단, 시각 경고 이벤트 발행
            OnMissedAudioWarning?.Invoke(WarningType.FireAlarm);
            return;
        }

        alertSource.clip  = clip;
        alertSource.loop  = true;
        alertSource.Play();
    }

    public void StopAlert() => alertSource?.Stop();

    // ─── SFX (일회성 효과음) ─────────────────────────────────

    public void PlaySFX(AudioClip clip)
    {
        if (clip == null) return;
        if (!canReceiveAudioWarning) return;    // 청각장애 시 SFX도 차단

        AudioSource src = GetNextSFXSource();
        src.PlayOneShot(clip);
    }

    private AudioSource GetNextSFXSource()
    {
        if (sfxSources == null || sfxSources.Length == 0) return null;
        AudioSource src = sfxSources[sfxPoolIndex % sfxSources.Length];
        sfxPoolIndex++;
        return src;
    }

    // ─── Voice (안내 방송 / NPC) ──────────────────────────────

    /// <summary>
    /// 안내 방송이나 NPC 대사를 재생한다.
    /// 청각장애이면 차단 + 경고 이벤트 발행 (예: "좌측 비상구 폐쇄" 방송 놓침)
    /// </summary>
    public void PlayVoice(AudioClip clip, WarningType missedType = WarningType.General)
    {
        if (voiceSource == null || clip == null) return;

        if (voiceSource.volume <= 0f)
        {
            // 청각장애: 방송 못 들음 → 시각 힌트 이벤트
            OnMissedAudioWarning?.Invoke(missedType);
            return;
        }

        voiceSource.clip = clip;
        voiceSource.Play();
    }

    // ─── 시각 경고 배율 Getter ────────────────────────────────

    /// <summary>UIManager가 점멸 강도 계산에 사용</summary>
    public float GetVisualWarningMultiplier() => visualWarningMultiplier;
}

// ════════════════════════════════════════════════════════════
// 경고 유형 열거형
// ════════════════════════════════════════════════════════════

/// <summary>청각장애 시 놓치는 경고 종류 → UIManager에서 아이콘/점멸로 분기</summary>
public enum WarningType
{
    General,        // 일반 경고
    FireAlarm,      // 화재 경보
    ExitBlocked,    // 비상구 폐쇄 방송
    FireSpread,     // 화재 번짐 소리
    NPCWarning      // NPC 외침
}
