using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// ════════════════════════════════════════════════════════════
// 구역 데이터 구조체
// ════════════════════════════════════════════════════════════

/// <summary>맵 내 구역 하나의 위험 상태를 담는다.</summary>
[System.Serializable]
public class ZoneData
{
    public string ZoneID;           // 예: "ZoneA", "ZoneB"

    [Header("위험도 (0~100)")]
    [Range(0f, 100f)] public float FireLevel        = 0f;
    [Range(0f, 100f)] public float SmokeLevel       = 0f;
    [Range(0f, 100f)] public float TemperatureLevel = 0f;

    [Header("상태")]
    public bool IsBlocked    = false;   // 통로 봉쇄 여부
    public bool IsFireOrigin = false;   // 화재 발생 원점

    [Header("확산 연결")]
    public List<string> AdjacentZoneIDs = new List<string>();  // 인접 구역 ID

    [Header("인게임 오브젝트")]
    public GameObject FireVFXObject;    // 화염 파티클 프리팹 인스턴스
    public GameObject SmokeVFXObject;   // 연기 파티클 프리팹 인스턴스
    public List<GameObject> BlockedDoors = new List<GameObject>(); // 봉쇄 시 닫힐 문

    // ─── 판정 헬퍼 ───────────────────────────────────────────
    public bool IsDangerous  => FireLevel > 30f || TemperatureLevel > 50f;
    public bool IsLethal     => FireLevel > 70f || TemperatureLevel > 80f;
    public float SmokeFraction => SmokeLevel / 100f;
}

// ════════════════════════════════════════════════════════════
// ZoneManager
// ════════════════════════════════════════════════════════════

/// <summary>
/// 구역(Zone) 위험도 관리 및 플레이어 Zone 감지를 담당한다.
///
/// - FireManager가 BeginFireSequence()를 호출하면 Tick 시작
/// - 각 Zone의 FireLevel / SmokeLevel / TemperatureLevel이 시간 경과로 상승
/// - 인접 Zone으로 연기가 확산
/// - 위험도가 임계값 초과 시 통로 봉쇄
/// - 플레이어가 Zone에 진입하면 PlayerManager / VisionEffectManager에 통보
/// </summary>
public class ZoneManager : MonoBehaviour
{
    public static ZoneManager Instance { get; private set; }

    // ─── Inspector 연결 ──────────────────────────────────────
    [Header("구역 목록")]
    [SerializeField] private List<ZoneData> zones = new List<ZoneData>();

    [Header("확산 설정")]
    [SerializeField] private float tickInterval        = 5f;    // 위험도 갱신 주기(초)
    [SerializeField] private float fireRisePerTick     = 12f;   // 화재 구역 FireLevel 증가량
    [SerializeField] private float smokeRisePerTick    = 10f;   // 연기 증가량
    [SerializeField] private float tempRisePerTick     = 8f;    // 온도 증가량
    [SerializeField] private float spreadSmokePerTick  = 8f;    // 인접 구역 연기 확산량

    [Header("봉쇄 임계값")]
    [SerializeField] private float blockFireThreshold  = 75f;
    [SerializeField] private float blockSmokeThreshold = 90f;

    [Header("플레이어 피해")]
    [SerializeField] private float dangerDamagePerSec  = 5f;    // 위험 구역 초당 피해
    [SerializeField] private float lethalDamagePerSec  = 20f;   // 치명 구역 초당 피해
    [SerializeField] private float smokeExposurePerSec = 4f;    // 연기 초당 노출량

    // ─── 내부 상태 ───────────────────────────────────────────
    private Dictionary<string, ZoneData> zoneMap = new Dictionary<string, ZoneData>();
    private string playerCurrentZoneID = "";
    private bool   isRunning = false;

    // ─── 참조 ────────────────────────────────────────────────
    private PlayerManager playerManager;

    // ════════════════════════════════════════════════════════
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        foreach (var z in zones)
            zoneMap[z.ZoneID] = z;
    }

    private void Start()
    {
        playerManager = FindObjectOfType<PlayerManager>();
    }

    private void Update()
    {
        if (!isRunning) return;
        ApplyZoneDamageToPlayer();
    }

    // ════════════════════════════════════════════════════════
    // 외부 공개 API
    // ════════════════════════════════════════════════════════

    /// <summary>FireManager에서 호출 → 화재 Tick 시작</summary>
    public void StartFireSpread(string originZoneID)
    {
        // #region agent log
        DebugAgentLog.Write("Assets/ZoneManager.cs:StartFireSpread", "StartFireSpread called", "pre-fix", "H2",
            $"originZoneID='{originZoneID}', found={zoneMap.ContainsKey(originZoneID)}, keys={zoneMap.Count}");
        // #endregion

        if (!zoneMap.TryGetValue(originZoneID, out ZoneData origin)) return;

        origin.IsFireOrigin = true;
        origin.FireLevel    = 20f;
        origin.SmokeLevel   = 20f;

        // #region agent log
        DebugAgentLog.Write("Assets/ZoneManager.cs:StartFireSpread", "Fire origin set", "pre-fix", "H2",
            $"originZoneID='{originZoneID}', fire={origin.FireLevel}, smoke={origin.SmokeLevel}");
        // #endregion

        ShowFireVFX(origin, true);

        isRunning = true;
        StartCoroutine(FireSpreadTick());
    }

    /// <summary>ZoneTrigger 콜라이더에서 플레이어 진입 시 호출</summary>
    public void OnPlayerEnterZone(string zoneID)
    {
        playerCurrentZoneID = zoneID;

        if (!zoneMap.TryGetValue(zoneID, out ZoneData zone)) return;

        bool isDangerous = zone.IsDangerous;
        playerManager?.OnEnterZone(zoneID, isDangerous);

        // 시각장애: 연기 농도를 VisionEffectManager에 전달
        VisionEffectManager.Instance?.SetSmokeLevel(zone.SmokeFraction);

        Debug.Log($"[ZoneManager] 플레이어 진입 → {zoneID} " +
                  $"| 화재:{zone.FireLevel:F0} 연기:{zone.SmokeLevel:F0} 봉쇄:{zone.IsBlocked}");
    }

    public void OnPlayerExitZone(string zoneID)
    {
        if (playerCurrentZoneID == zoneID)
        {
            playerCurrentZoneID = "";
            VisionEffectManager.Instance?.SetSmokeLevel(0f);
        }
    }

    /// <summary>ZoneData 직접 접근 (UI / DataManager용)</summary>
    public ZoneData GetZone(string id)
    {
        zoneMap.TryGetValue(id, out ZoneData z);
        return z;
    }

    public string PlayerCurrentZoneID => playerCurrentZoneID;

    // ════════════════════════════════════════════════════════
    // 화재 확산 Tick (Coroutine)
    // ════════════════════════════════════════════════════════

    private IEnumerator FireSpreadTick()
    {
        while (isRunning)
        {
            yield return new WaitForSeconds(tickInterval);

            foreach (var zone in zones)
            {
                if (zone.FireLevel <= 0f && !zone.IsFireOrigin) continue;

                // 화재 구역 수치 상승
                if (zone.IsFireOrigin || zone.FireLevel > 0f)
                {
                    zone.FireLevel        = Mathf.Min(100f, zone.FireLevel        + fireRisePerTick);
                    zone.SmokeLevel       = Mathf.Min(100f, zone.SmokeLevel       + smokeRisePerTick);
                    zone.TemperatureLevel = Mathf.Min(100f, zone.TemperatureLevel + tempRisePerTick);

                    ShowFireVFX(zone, zone.FireLevel > 10f);
                    ShowSmokeVFX(zone, zone.SmokeLevel > 20f);
                }

                // 봉쇄 판정
                CheckBlockade(zone);

                // 인접 구역으로 연기 확산
                SpreadSmokeToAdjacent(zone);
            }

            // 플레이어가 있는 구역 VFX 갱신
            if (playerCurrentZoneID != "" && zoneMap.TryGetValue(playerCurrentZoneID, out ZoneData pZone))
                VisionEffectManager.Instance?.SetSmokeLevel(pZone.SmokeFraction);
        }
    }

    // ─── 봉쇄 처리 ───────────────────────────────────────────

    private void CheckBlockade(ZoneData zone)
    {
        if (zone.IsBlocked) return;

        bool shouldBlock = zone.FireLevel   >= blockFireThreshold
                        || zone.SmokeLevel  >= blockSmokeThreshold;
        if (!shouldBlock) return;

        zone.IsBlocked = true;

        // 해당 구역 문 닫기
        foreach (var door in zone.BlockedDoors)
            door?.SetActive(false);   // 또는 Animator trigger

        // 청각장애 유형은 소리로 봉쇄 알림을 못 들을 수 있음
        AudioManager.Instance?.PlayVoice(null, WarningType.ExitBlocked);

        Debug.Log($"[ZoneManager] {zone.ZoneID} 봉쇄됨 (화재:{zone.FireLevel:F0})");
    }

    // ─── 인접 연기 확산 ──────────────────────────────────────

    private void SpreadSmokeToAdjacent(ZoneData zone)
    {
        foreach (string adjID in zone.AdjacentZoneIDs)
        {
            if (!zoneMap.TryGetValue(adjID, out ZoneData adj)) continue;

            float spread = spreadSmokePerTick * (zone.SmokeLevel / 100f);
            adj.SmokeLevel       = Mathf.Min(100f, adj.SmokeLevel       + spread);
            adj.TemperatureLevel = Mathf.Min(100f, adj.TemperatureLevel + spread * 0.5f);

            ShowSmokeVFX(adj, adj.SmokeLevel > 20f);
        }
    }

    // ─── 플레이어 피해 (Update) ───────────────────────────────

    private void ApplyZoneDamageToPlayer()
    {
        if (playerCurrentZoneID == "" || playerManager == null) return;
        if (!zoneMap.TryGetValue(playerCurrentZoneID, out ZoneData zone)) return;

        // 연기 노출
        if (zone.SmokeLevel > 10f)
           
            playerManager.AddSmokeExposure(smokeExposurePerSec * zone.SmokeFraction * Time.deltaTime);

        // 화염 직접 피해
        if (zone.IsLethal)
            playerManager.TakeDamage(lethalDamagePerSec * Time.deltaTime);
        else if (zone.IsDangerous)
            playerManager.TakeDamage(dangerDamagePerSec * Time.deltaTime);
    }

    // ─── VFX 표시 헬퍼 ───────────────────────────────────────

    private void ShowFireVFX(ZoneData zone, bool show)
    {
        if (zone.FireVFXObject != null)
            zone.FireVFXObject.SetActive(show);
    }

    private void ShowSmokeVFX(ZoneData zone, bool show)
    {
        if (zone.SmokeVFXObject != null)
            zone.SmokeVFXObject.SetActive(show);
    }

    public void StopAllFire() => isRunning = false;
}
