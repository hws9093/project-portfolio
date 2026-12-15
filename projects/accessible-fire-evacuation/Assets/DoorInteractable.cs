using UnityEngine;

/// <summary>
/// 문 열기 상호작용.
/// IInteractable 구현 → PlayerController Raycast 시스템과 연결.
/// E키 홀드 방식. 지체장애는 DoorOpenTime이 길어 더 오래 눌러야 한다.
/// </summary>
public class DoorInteractable : MonoBehaviour, IInteractable
{
    [Header("문 설정")]
    [SerializeField] private float     baseOpenTime = 0.8f;
    [SerializeField] private Animator  doorAnimator;
    [SerializeField] private string    openTrigger  = "Open";
    [SerializeField] private AudioClip openSound;

    [Header("상태")]
    [SerializeField] private bool isOpen   = false;
    [SerializeField] private bool isLocked = false;

    [Header("프로그레스 바 UI (선택)")]
    [SerializeField] private GameObject           progressBarRoot;
    [SerializeField] private UnityEngine.UI.Image progressFill;

    private PlayerManager playerManager;

    private void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) playerManager = p.GetComponent<PlayerManager>();
        if (progressBarRoot != null) progressBarRoot.SetActive(false);
    }

    // ════════════════════════════════════════════════════════
    // IInteractable 구현
    // ════════════════════════════════════════════════════════

    public bool  RequiresHold => !isOpen && !isLocked;

    public float HoldDuration
    {
        get
        {
            float t = (playerManager != null) ? playerManager.DoorOpenTime : baseOpenTime;
            return Mathf.Max(0.1f, t);
        }
    }

    /// <summary>홀드 완료 시 PlayerController 가 호출</summary>
    public void Interact()
    {
        if (isOpen || isLocked) return;

        isOpen = true;
        if (progressBarRoot != null) progressBarRoot.SetActive(false);
        if (progressFill    != null) progressFill.fillAmount = 0f;

        doorAnimator?.SetTrigger(openTrigger);
        if (openSound != null) AudioManager.Instance?.PlaySFX(openSound);

        Debug.Log("[DoorInteractable] " + gameObject.name + " 열림");
    }

    /// <summary>홀드 진행 중 매 프레임 → 프로그레스 바 갱신</summary>
    public void InteractHold(float progress)
    {
        if (progressBarRoot != null) progressBarRoot.SetActive(true);
        if (progressFill    != null) progressFill.fillAmount = progress;
    }

    /// <summary>홀드 취소 → 프로그레스 바 초기화</summary>
    public void InteractCancel()
    {
        if (progressBarRoot != null) progressBarRoot.SetActive(false);
        if (progressFill    != null) progressFill.fillAmount = 0f;
    }

    /// <summary>ZoneManager 봉쇄 시 호출</summary>
    public void Lock()
    {
        isLocked = true;
        InteractCancel();
    }
}
