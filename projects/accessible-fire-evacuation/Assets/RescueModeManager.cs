using System.Collections.Generic;
using UnityEngine;
using TMPro;

/// <summary>
/// 게임 모드 관리 (솔로 / 구조)
/// 구조 모드: 맵에 배치된 NPC를 구조해서 함께 탈출
/// 솔로 모드: 플레이어 혼자 탈출
/// </summary>
public class RescueModeManager : MonoBehaviour
{
    public static RescueModeManager Instance { get; private set; }

    public enum GameMode { Solo, Rescue }

    [Header("게임 모드")]
    [SerializeField] private GameMode currentMode = GameMode.Solo;
    public GameMode CurrentMode => currentMode;

    [Header("구조 모드 NPC 목록")]
    [SerializeField] private List<NPCController> allNPCs = new List<NPCController>();

    [Header("구조 모드 UI")]
    [SerializeField] private GameObject rescueHUDPanel;       // 구조 현황 패널
    [SerializeField] private TMP_Text   rescueCountText;      // "구조: 2/4"
    [SerializeField] private TMP_Text   rescueModeLabel;      // 모드 표시

    // ─── 통계 ────────────────────────────────────────────────
    private int rescuedCount = 0;
    private int deadCount    = 0;
    public  int RescuedCount => rescuedCount;
    public  int DeadCount    => deadCount;
    public  int TotalNPCs    => allNPCs.Count;

    // ════════════════════════════════════════════════════════
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Start()
    {
        ApplyMode(currentMode);
    }

    // ════════════════════════════════════════════════════════
    // 모드 설정
    // ════════════════════════════════════════════════════════

    /// <summary>TypeSelect 화면에서 모드 선택 시 호출</summary>
    public void SetMode(GameMode mode)
    {
        currentMode = mode;
        ApplyMode(mode);
    }

    private void ApplyMode(GameMode mode)
    {
        bool isRescue = (mode == GameMode.Rescue);

        // NPC 활성/비활성
        foreach (var npc in allNPCs)
            if (npc != null) npc.gameObject.SetActive(isRescue);

        // 구조 HUD 표시
        if (rescueHUDPanel != null) rescueHUDPanel.SetActive(isRescue);

        if (rescueModeLabel != null)
            rescueModeLabel.text = isRescue ? "구조 모드" : "솔로 모드";

        UpdateRescueUI();
        Debug.Log("[RescueModeManager] 모드 설정: " + mode);
    }

    // ════════════════════════════════════════════════════════
    // NPC 이벤트
    // ════════════════════════════════════════════════════════

    public void OnNPCRescued(NPCController npc)
    {
        UpdateRescueUI();
        UIManager.Instance?.ShowWarningMessage(
            npc.gameObject.name + " 구조! 함께 탈출하세요.", 2f);
    }

    public void OnNPCEscaped(NPCController npc)
    {
        rescuedCount++;
        UpdateRescueUI();

        // 전원 탈출 확인
        if (rescuedCount + deadCount >= allNPCs.Count)
            CheckAllNPCsDone();
    }

    public void OnNPCDead(NPCController npc)
    {
        deadCount++;
        UpdateRescueUI();
        UIManager.Instance?.ShowWarningMessage(
            npc.gameObject.name + " 사망...", 3f);

        if (rescuedCount + deadCount >= allNPCs.Count)
            CheckAllNPCsDone();
    }

    private void CheckAllNPCsDone()
    {
        Debug.Log("[RescueModeManager] 전원 처리 완료 → 구조:" + rescuedCount + " 사망:" + deadCount);
    }

    // ════════════════════════════════════════════════════════
    // UI 갱신
    // ════════════════════════════════════════════════════════

    private void UpdateRescueUI()
    {
        if (rescueCountText == null) return;
        if (currentMode == GameMode.Rescue)
            rescueCountText.text = "구조: " + rescuedCount + " / " + allNPCs.Count;
    }

    // ════════════════════════════════════════════════════════
    // 재시작 시 초기화
    // ════════════════════════════════════════════════════════

    public void ResetNPCs()
    {
        rescuedCount = 0;
        deadCount    = 0;
        ApplyMode(currentMode);
    }
}
