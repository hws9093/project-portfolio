using UnityEngine;

// ════════════════════════════════════════════════════════════
// 사망 원인 열거형
// ════════════════════════════════════════════════════════════

public enum DeathReason
{
    None,               // 사망 없음 (탈출 성공)
    HPDepleted,         // 체력 0
    TimeOver,           // 제한 시간 초과
    LethalZoneExposure  // 치명 구역 장시간 노출
}

// ════════════════════════════════════════════════════════════
// ExitTrigger — 비상구 판정
// ════════════════════════════════════════════════════════════

/// <summary>
/// 비상구 오브젝트에 부착한다.
/// Collider Is Trigger 체크, Tag = "Exit"
///
/// Inspector:
///   exitName   : "ExitA" / "ExitB" 등 CSV에 기록될 이름
///   isAvailable: 기본 true, ZoneManager 봉쇄 시 false
/// </summary>
public class ExitTrigger : MonoBehaviour
{
    [Header("출구 설정")]
    [SerializeField] private string exitName     = "ExitA";
    [SerializeField] private bool   isAvailable  = true;

    [Header("봉쇄 시 표시할 오브젝트 (선택)")]
    [SerializeField] private GameObject blockedVisual;   // 봉쇄 표시 (연기벽, 장벽 등)
    [SerializeField] private GameObject openVisual;      // 열린 출구 표시

    // ════════════════════════════════════════════════════════
    private void Start()
    {
        RefreshVisual();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        if (isAvailable)
        {
            GameManager.Instance?.OnPlayerEscaped(exitName);
        }
        else
        {
            // 봉쇄된 출구 진입 시 UI 경고
            UIManager.Instance?.ShowWarningMessage("이 출구는 막혀 있습니다!");
        }
    }

    // ─── 봉쇄 처리 (ZoneManager에서 호출 가능) ───────────────

    public void BlockExit()
    {
        isAvailable = false;
        RefreshVisual();
        Debug.Log($"[ExitTrigger] {exitName} 봉쇄됨");
    }

    public void OpenExit()
    {
        isAvailable = true;
        RefreshVisual();
    }

    private void RefreshVisual()
    {
        if (blockedVisual != null) blockedVisual.SetActive(!isAvailable);
        if (openVisual    != null) openVisual.SetActive(isAvailable);
    }

    public string ExitName    => exitName;
    public bool   IsAvailable => isAvailable;
}
