using System.Collections;
using UnityEngine;

/// <summary>
/// 화재 이벤트 시작 타이밍과 위치를 결정하고 ZoneManager에 위임한다.
/// ZoneTrigger → ZoneTrigger.cs
/// DoorInteractable → DoorInteractable.cs
/// 로 각각 분리되었음.
/// </summary>
public class FireManager : MonoBehaviour
{
    public static FireManager Instance { get; private set; }

    [Header("화재 발생 설정")]
    [SerializeField] private string defaultFireZone = "Zone_B_MainCorridor";
    [SerializeField] private bool randomizeFireZone = false;
    [SerializeField]
    private string[] possibleFireZones =
    {
        "Zone_A_StartRoom",
        "Zone_B_MainCorridor",
        "Zone_C_SideCorridor"
    };

    [Header("타이밍 (초)")]
    [SerializeField] private float fireStartDelay = 3f;
    [SerializeField] private float timeLimitSeconds = 120f;
    [SerializeField] private float timeWarnBefore = 30f;

    [Header("오디오")]
    [SerializeField] private AudioClip fireAlarmClip;
    [SerializeField] private AudioClip timeLimitWarnClip;

    private string activeFireZone;

    // ════════════════════════════════════════════════════════
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    // ════════════════════════════════════════════════════════

    /// <summary>GameManager.EnterPlaying() 에서 호출</summary>
    public void BeginFireSequence()
    {
        activeFireZone = (randomizeFireZone && possibleFireZones.Length > 0)
            ? possibleFireZones[Random.Range(0, possibleFireZones.Length)]
            : defaultFireZone;

        if (GameManager.Instance != null)
            GameManager.Instance.Session.FireStartZone = activeFireZone;

        StartCoroutine(FireSequenceRoutine());
    }

    public string ActiveFireZone => activeFireZone;

    // ════════════════════════════════════════════════════════
    // 시퀀스 Coroutine
    // ════════════════════════════════════════════════════════

    private IEnumerator FireSequenceRoutine()
    {
        // 1. 화재 발생
        yield return new WaitForSeconds(Mathf.Max(0f, fireStartDelay));

        ZoneManager.Instance?.StartFireSpread(activeFireZone);
        VisionEffectManager.Instance?.StartFireEffect();  // 비네트 + 라이팅 시작
        Debug.Log("[FireManager] 화재 발생 → " + activeFireZone);

        // 2. 경보 재생
        yield return new WaitForSeconds(2f);
        AudioManager.Instance?.PlayAlert(fireAlarmClip);

        // 3. 제한 시간 경고 (음수 방지)
        float elapsed = fireStartDelay + 2f;
        float warnDelay = timeLimitSeconds - elapsed - timeWarnBefore;

        if (warnDelay > 0f)
        {
            yield return new WaitForSeconds(warnDelay);
            AudioManager.Instance?.PlayVoice(timeLimitWarnClip, WarningType.General);
            UIManager.Instance?.ShowWarningMessage(
                "탈출까지 " + (int)timeWarnBefore + "초 남았습니다!", 3f);
        }

        // 4. 제한 시간 초과
        yield return new WaitForSeconds(Mathf.Max(0f, timeWarnBefore));
        GameManager.Instance?.OnTimeOver();
    }
}
