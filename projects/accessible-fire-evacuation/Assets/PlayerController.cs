using UnityEngine;

// ════════════════════════════════════════════════════════════
// 상호작용 인터페이스
// ════════════════════════════════════════════════════════════

public interface IInteractable
{
    void  Interact();
    void  InteractHold(float progress);
    void  InteractCancel();
    bool  RequiresHold { get; }
    float HoldDuration { get; }
}

// ════════════════════════════════════════════════════════════
// PlayerController
// ════════════════════════════════════════════════════════════

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    // ─── Inspector 연결 ──────────────────────────────────────
    [Header("카메라 (필수)")]
    [SerializeField] private Transform cameraTransform;   // Main Camera Transform

    [Header("1인칭 카메라 오프셋")]
    [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 1.6f, 0f);  // 눈 높이

    [Header("이동")]
    [SerializeField] private float baseMoveSpeed        = 4.0f;
    [SerializeField] private float baseMouseSensitivity = 100f;
    [SerializeField] private float gravity              = -9.81f;

    [Header("상호작용")]
    [SerializeField] private float     interactRange = 2.5f;
    [SerializeField] private LayerMask interactLayer;

    // ─── 장애 보정값 ─────────────────────────────────────────
    private float currentMoveSpeed      = 4.0f;
    private float currentTurnSpeed      = 90f;
    private float stairSpeedMultiplier  = 0.4f;
    private float narrowSpeedMultiplier = 0.6f;

    // ─── 내부 상태 ───────────────────────────────────────────
    private CharacterController cc;
    private Vector3 velocity          = Vector3.zero;
    private float   xRotation         = 0f;
    private bool    isMovementEnabled = false;

    private bool isOnStair      = false;
    private bool isOnNarrowPath = false;

    // 이동 거리 누적
    private Vector3       lastPosition;
    private PlayerManager playerManager;

    // 상호작용 홀드
    private IInteractable currentHoldTarget = null;
    private float         holdTimer         = 0f;

    // ════════════════════════════════════════════════════════
    private void Awake()
    {
        cc            = GetComponent<CharacterController>();
        lastPosition  = transform.position;
        playerManager = GetComponent<PlayerManager>();

        // 카메라를 Inspector에서 연결 안 했으면 자동 탐색
        if (cameraTransform == null)
        {
            Camera cam = GetComponentInChildren<Camera>();
            if (cam != null) cameraTransform = cam.transform;
        }
    }

    private void Start()
    {
        // GameState 변경 이벤트 구독
        if (GameManager.Instance != null)
            GameManager.Instance.OnStateChanged += OnGameStateChanged;

        // 시작 시 커서 상태 초기화
        SetCursorForState(GameManager.Instance != null
            ? GameManager.Instance.CurrentState
            : GameState.Title);
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.OnStateChanged -= OnGameStateChanged;
    }

    private void Update()
    {
        // 카메라 위치를 매 프레임 플레이어에 고정
        if (cameraTransform != null)
            cameraTransform.position = transform.position + cameraOffset;

        if (!isMovementEnabled) return;

        HandleMouseLook();
        HandleMovement();
        AccumulateDistance();
        HandleInteractInput();
    }

    // ════════════════════════════════════════════════════════
    // GameState 변경 시 커서 처리
    // ════════════════════════════════════════════════════════

    private void OnGameStateChanged(GameState newState)
    {
        SetCursorForState(newState);
    }

    private void SetCursorForState(GameState state)
    {
        bool isPlaying = (state == GameState.Playing);

        Cursor.lockState = isPlaying ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible   = !isPlaying;
    }

    // ════════════════════════════════════════════════════════
    // 마우스 시점 회전
    // ════════════════════════════════════════════════════════

    private void HandleMouseLook()
    {
        if (cameraTransform == null) return;

        float sensitivity = baseMouseSensitivity * (currentTurnSpeed / 90f);
        float mouseX = Input.GetAxis("Mouse X") * sensitivity * Time.deltaTime;
        float mouseY = Input.GetAxis("Mouse Y") * sensitivity * Time.deltaTime;

        // 상하: 카메라만 회전, ±80° 제한
        xRotation -= mouseY;
        xRotation  = Mathf.Clamp(xRotation, -80f, 80f);
        cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);

        // 좌우: 플레이어 본체 + 카메라 함께 회전
        transform.Rotate(Vector3.up * mouseX);
        cameraTransform.rotation = Quaternion.Euler(
            xRotation,
            transform.eulerAngles.y,
            0f
        );
    }

    // ════════════════════════════════════════════════════════
    // WASD 이동 + 중력
    // ════════════════════════════════════════════════════════

    private void HandleMovement()
    {
        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");

        float speed = currentMoveSpeed;
        if (isOnStair)      speed *= stairSpeedMultiplier;
        if (isOnNarrowPath) speed *= narrowSpeedMultiplier;

        Vector3 move = (transform.right * h + transform.forward * v).normalized * speed;

        if (cc.isGrounded && velocity.y < 0f) velocity.y = -2f;
        velocity.y += gravity * Time.deltaTime;

        cc.Move((move + velocity) * Time.deltaTime);
    }

    // ════════════════════════════════════════════════════════
    // 이동 거리 누적
    // ════════════════════════════════════════════════════════

    private void AccumulateDistance()
    {
        float delta  = Vector3.Distance(transform.position, lastPosition);
        lastPosition = transform.position;
        if (delta > 0f) playerManager?.AddDistance(delta);
    }

    // ════════════════════════════════════════════════════════
    // E키 상호작용
    // ════════════════════════════════════════════════════════

    private void HandleInteractInput()
    {
        if (cameraTransform == null) return;

        Ray  ray    = new Ray(cameraTransform.position, cameraTransform.forward);
        bool didHit = Physics.Raycast(ray, out RaycastHit hitInfo, interactRange, interactLayer);
        IInteractable target = didHit ? hitInfo.collider.GetComponent<IInteractable>() : null;

        // 범위 밖이면 홀드 취소
        if (currentHoldTarget != null && target != currentHoldTarget)
        {
            currentHoldTarget.InteractCancel();
            currentHoldTarget = null;
            holdTimer = 0f;
        }

        if (target == null) return;

        if (target.RequiresHold && Input.GetKey(KeyCode.E))
        {
            if (currentHoldTarget != target)
            {
                currentHoldTarget?.InteractCancel();
                currentHoldTarget = target;
                holdTimer = 0f;
            }

            holdTimer += Time.deltaTime;
            float progress = Mathf.Clamp01(holdTimer / Mathf.Max(0.01f, target.HoldDuration));
            target.InteractHold(progress);

            if (progress >= 1f)
            {
                target.Interact();
                currentHoldTarget = null;
                holdTimer = 0f;
            }
        }
        else if (Input.GetKeyUp(KeyCode.E) && currentHoldTarget != null)
        {
            currentHoldTarget.InteractCancel();
            currentHoldTarget = null;
            holdTimer = 0f;
        }
        else if (!target.RequiresHold && Input.GetKeyDown(KeyCode.E))
        {
            target.Interact();
        }
    }

    // ════════════════════════════════════════════════════════
    // 외부 주입 API
    // ════════════════════════════════════════════════════════

    public void SetMovementEnabled(bool enabled)
    {
        isMovementEnabled = enabled;
        if (!enabled) velocity = Vector3.zero;
    }

    public void SetStats(float moveSpeed, float turnSpeed)
    {
        currentMoveSpeed = moveSpeed;
        currentTurnSpeed = turnSpeed;
    }

    public void SetFOVMultiplier(float multiplier)
    {
        VisionEffectManager.Instance?.ApplyVisionSettings(
            multiplier,
            multiplier < 1f ? 0.7f : 0f
        );
    }

    public void SetOnStair(bool value)      => isOnStair      = value;
    public void SetOnNarrowPath(bool value) => isOnNarrowPath = value;

    public bool IsMovementEnabled => isMovementEnabled;
}
