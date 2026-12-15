using System.Collections;
using UnityEngine;

/// <summary>
/// 문 열기/닫기/잠금을 담당한다.
/// IInteractable 구현 → PlayerController Raycast 자동 연결.
/// Animator 없이도 코드로 회전하는 방식 지원.
/// </summary>
public class DoorController : MonoBehaviour, IInteractable
{
    public enum DoorState { Closed, Opening, Open, Closing, Locked }

    [Header("문 설정")]
    [SerializeField] private float  baseOpenTime    = 0.8f;   // 지체장애 기준값
    [SerializeField] private float  openAngle       = 90f;    // 열릴 각도
    [SerializeField] private float  animSpeed       = 2.0f;   // 열리는 속도
    [SerializeField] private bool   autoClose       = false;  // 자동 닫힘
    [SerializeField] private float  autoCloseDelay  = 3.0f;   // 자동 닫힘 대기

    [Header("상태")]
    [SerializeField] private DoorState doorState = DoorState.Closed;

    [Header("오디오")]
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip closeSound;
    [SerializeField] private AudioClip lockedSound;

    [Header("프로그레스 바 UI (선택)")]
    [SerializeField] private GameObject           progressBarRoot;
    [SerializeField] private UnityEngine.UI.Image progressFill;

    // ─── 내부 ────────────────────────────────────────────────
    private Quaternion closedRotation;
    private Quaternion openedRotation;
    private PlayerManager playerManager;
    private Coroutine autoCloseCoroutine;

    // ════════════════════════════════════════════════════════
    private void Start()
    {
        closedRotation = transform.localRotation;
        openedRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) playerManager = p.GetComponent<PlayerManager>();

        if (progressBarRoot != null) progressBarRoot.SetActive(false);
    }

    private void Update()
    {
        if (doorState == DoorState.Opening)
        {
            transform.localRotation = Quaternion.Lerp(
                transform.localRotation, openedRotation, animSpeed * Time.deltaTime);

            if (Quaternion.Angle(transform.localRotation, openedRotation) < 0.5f)
            {
                transform.localRotation = openedRotation;
                doorState = DoorState.Open;

                if (autoClose && autoCloseCoroutine == null)
                    autoCloseCoroutine = StartCoroutine(AutoCloseRoutine());
            }
        }
        else if (doorState == DoorState.Closing)
        {
            transform.localRotation = Quaternion.Lerp(
                transform.localRotation, closedRotation, animSpeed * Time.deltaTime);

            if (Quaternion.Angle(transform.localRotation, closedRotation) < 0.5f)
            {
                transform.localRotation = closedRotation;
                doorState = DoorState.Closed;
            }
        }
    }

    // ════════════════════════════════════════════════════════
    // IInteractable 구현
    // ════════════════════════════════════════════════════════

    public bool  RequiresHold => doorState == DoorState.Closed;
    public float HoldDuration
    {
        get
        {
            float t = playerManager != null ? playerManager.DoorOpenTime : baseOpenTime;
            return Mathf.Max(0.1f, t);
        }
    }

    /// <summary>홀드 완료 → 문 열기 / 열린 상태에서 E키 → 닫기</summary>
    public void Interact()
    {
        if (doorState == DoorState.Locked)
        {
            AudioManager.Instance?.PlaySFX(lockedSound);
            UIManager.Instance?.ShowWarningMessage("잠긴 문입니다.", 1.5f);
            return;
        }

        if (doorState == DoorState.Closed || doorState == DoorState.Closing)
            OpenDoor();
        else if (doorState == DoorState.Open || doorState == DoorState.Opening)
            CloseDoor();
    }

    public void InteractHold(float progress)
    {
        if (progressBarRoot != null) progressBarRoot.SetActive(true);
        if (progressFill    != null) progressFill.fillAmount = progress;
    }

    public void InteractCancel()
    {
        if (progressBarRoot != null) progressBarRoot.SetActive(false);
        if (progressFill    != null) progressFill.fillAmount = 0f;
    }

    // ════════════════════════════════════════════════════════
    // 문 동작
    // ════════════════════════════════════════════════════════

    public void OpenDoor()
    {
        if (doorState == DoorState.Locked) return;
        doorState = DoorState.Opening;
        InteractCancel();
        AudioManager.Instance?.PlaySFX(openSound);
    }

    public void CloseDoor()
    {
        if (doorState == DoorState.Locked) return;
        doorState = DoorState.Closing;
        AudioManager.Instance?.PlaySFX(closeSound);
    }

    /// <summary>ZoneManager 봉쇄 또는 화재 확산 시 호출</summary>
    public void LockDoor()
    {
        doorState = DoorState.Locked;
        // 열려있으면 즉시 닫기
        transform.localRotation = closedRotation;
        InteractCancel();
        Debug.Log("[DoorController] " + gameObject.name + " 잠김");
    }

    public void UnlockDoor()
    {
        if (doorState == DoorState.Locked)
            doorState = DoorState.Closed;
    }

    private IEnumerator AutoCloseRoutine()
    {
        yield return new WaitForSeconds(autoCloseDelay);
        if (doorState == DoorState.Open) CloseDoor();
        autoCloseCoroutine = null;
    }

    public DoorState CurrentState => doorState;
    public bool IsLocked          => doorState == DoorState.Locked;
}
