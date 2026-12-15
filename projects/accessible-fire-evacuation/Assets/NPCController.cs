using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 장애 유형별 NPC 대피 AI.
/// NavMeshAgent 기반으로 이동.
/// 구조 모드에서 플레이어가 E키로 상호작용하면 플레이어를 따라옴.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class NPCController : MonoBehaviour, IInteractable
{
    public enum NPCState
    {
        Idle,           // 대기
        Panicking,      // 혼란 (화재 감지)
        Following,      // 플레이어 따라가기 (구조됨)
        Escaping,       // 스스로 탈출 시도
        Escaped,        // 탈출 완료
        Dead            // 사망
    }

    [Header("NPC 설정")]
    [SerializeField] private DisabilityType npcDisability = DisabilityType.Visual;
    [SerializeField] private NPCState       currentState  = NPCState.Idle;

    [Header("이동 속도 (장애별 자동 적용)")]
    [SerializeField] private float visualSpeed   = 2.5f;
    [SerializeField] private float hearingSpeed  = 3.0f;
    [SerializeField] private float physicalSpeed = 1.2f;

    [Header("탈출 목표")]
    [SerializeField] private Transform exitTarget;   // 비상구 위치

    [Header("구조 모드 설정")]
    [SerializeField] private float followDistance    = 2.5f;  // 플레이어와 유지 거리
    [SerializeField] private float rescueRange       = 3.0f;  // 구조 상호작용 가능 거리

    [Header("HP")]
    [SerializeField] private float maxHP             = 100f;
    [SerializeField] private float currentHP;

    [Header("시각 장애 설정")]
    [SerializeField] private float visualDetectRange = 5f;    // 시각장애: 좁은 감지 범위

    [Header("청각 장애 설정")]
    [SerializeField] private float hearingReactionDelay = 4f; // 청각장애: 화재 반응 지연

    // ─── 내부 ────────────────────────────────────────────────
    private NavMeshAgent agent;
    private Transform    playerTransform;
    private bool         isRescued    = false;
    private bool         fireDetected = false;

    // ════════════════════════════════════════════════════════
    private void Awake()
    {
        agent     = GetComponent<NavMeshAgent>();
        currentHP = maxHP;
        ApplyDisabilityToAgent();
    }

    private void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) playerTransform = p.transform;

        // 화재 감지 이벤트 구독 (FireManager 코루틴이 시작되면 알림)
        StartCoroutine(FireDetectionRoutine());
    }

    private void Update()
    {
        if (currentState == NPCState.Dead || currentState == NPCState.Escaped) return;

        switch (currentState)
        {
            case NPCState.Following: UpdateFollowing(); break;
            case NPCState.Escaping:  UpdateEscaping();  break;
            case NPCState.Panicking: UpdatePanicking(); break;
        }

        // 출구 도달 판정
        if (exitTarget != null &&
            Vector3.Distance(transform.position, exitTarget.position) < 1.5f)
            OnReachExit();
    }

    // ════════════════════════════════════════════════════════
    // 장애 유형 적용
    // ════════════════════════════════════════════════════════

    private void ApplyDisabilityToAgent()
    {
        float speed = hearingSpeed;

        if      (npcDisability == DisabilityType.Visual)   speed = visualSpeed;
        else if (npcDisability == DisabilityType.Hearing)  speed = hearingSpeed;
        else if (npcDisability == DisabilityType.Physical) speed = physicalSpeed;

        agent.speed           = speed;
        agent.angularSpeed    = npcDisability == DisabilityType.Physical ? 80f : 200f;
        agent.acceleration    = npcDisability == DisabilityType.Physical ? 4f  : 10f;
        agent.stoppingDistance = 0.5f;
    }

    // ════════════════════════════════════════════════════════
    // 화재 감지 루틴 (장애별 반응 차이)
    // ════════════════════════════════════════════════════════

    private IEnumerator FireDetectionRoutine()
    {
        // 화재 시작까지 대기
        while (FireManager.Instance == null || string.IsNullOrEmpty(FireManager.Instance.ActiveFireZone))
            yield return new WaitForSeconds(0.5f);

        // 장애 유형별 반응 지연
        if (npcDisability == DisabilityType.Hearing)
        {
            // 청각장애: 경보 못 들음 → 늦게 반응
            yield return new WaitForSeconds(hearingReactionDelay);
        }
        else if (npcDisability == DisabilityType.Visual)
        {
            // 시각장애: 연기 보이면 반응 (즉각)
            yield return new WaitForSeconds(1f);
        }
        else
        {
            yield return new WaitForSeconds(0.5f);
        }

        fireDetected = true;
        OnFireDetected();
    }

    private void OnFireDetected()
    {
        if (isRescued) return; // 이미 구조됨 → 플레이어 따라가기 유지
        currentState = NPCState.Panicking;
        StartCoroutine(PanicThenEscape());
    }

    private IEnumerator PanicThenEscape()
    {
        // 패닉 상태 2~4초 후 탈출 시작
        yield return new WaitForSeconds(Random.Range(2f, 4f));
        if (currentState != NPCState.Following)
        {
            currentState = NPCState.Escaping;
            MoveToExit();
        }
    }

    // ════════════════════════════════════════════════════════
    // 상태별 Update
    // ════════════════════════════════════════════════════════

    private void UpdateFollowing()
    {
        if (playerTransform == null) return;
        float dist = Vector3.Distance(transform.position, playerTransform.position);
        if (dist > followDistance)
            agent.SetDestination(playerTransform.position);
        else
            agent.ResetPath();
    }

    private void UpdateEscaping()
    {
        // 시각장애 NPC: 주변 탐색 반경 좁음 → 가끔 길을 못 찾고 멈춤
        if (npcDisability == DisabilityType.Visual &&
            Random.value < 0.001f) // 낮은 확률로 잠깐 멈춤
        {
            agent.ResetPath();
            StartCoroutine(VisualNPCHesitate());
        }
    }

    private void UpdatePanicking()
    {
        // 패닉 중: 제자리에서 작은 원 이동 (혼란 표현)
        if (!agent.hasPath || agent.remainingDistance < 0.5f)
        {
            Vector3 randomPos = transform.position +
                new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f));
            NavMeshHit hit;
            if (NavMesh.SamplePosition(randomPos, out hit, 2f, NavMesh.AllAreas))
                agent.SetDestination(hit.position);
        }
    }

    private IEnumerator VisualNPCHesitate()
    {
        agent.isStopped = true;
        yield return new WaitForSeconds(Random.Range(1f, 2.5f));
        agent.isStopped = false;
        MoveToExit();
    }

    // ════════════════════════════════════════════════════════
    // 이동 목표
    // ════════════════════════════════════════════════════════

    private void MoveToExit()
    {
        if (exitTarget == null) return;
        agent.SetDestination(exitTarget.position);
    }

    private void OnReachExit()
    {
        currentState = NPCState.Escaped;
        agent.isStopped = true;
        gameObject.SetActive(false);
        Debug.Log("[NPCController] " + gameObject.name + " 탈출 완료");

        // 구조 모드: 구조한 NPC 수 증가
        RescueModeManager.Instance?.OnNPCEscaped(this);
    }

    // ════════════════════════════════════════════════════════
    // 피해
    // ════════════════════════════════════════════════════════

    public void TakeDamage(float amount)
    {
        if (currentState == NPCState.Dead) return;
        currentHP -= amount;
        if (currentHP <= 0f)
        {
            currentState  = NPCState.Dead;
            agent.isStopped = true;
            Debug.Log("[NPCController] " + gameObject.name + " 사망");
            RescueModeManager.Instance?.OnNPCDead(this);
        }
    }

    // ════════════════════════════════════════════════════════
    // IInteractable 구현 (플레이어가 E키로 구조)
    // ════════════════════════════════════════════════════════

    public bool  RequiresHold => false;   // 단발 E키로 구조
    public float HoldDuration => 0f;

    public void Interact()
    {
        if (isRescued || currentState == NPCState.Dead || currentState == NPCState.Escaped) return;

        isRescued    = true;
        currentState = NPCState.Following;
        Debug.Log("[NPCController] " + gameObject.name + " 구조됨 → 플레이어 추종 시작");
        RescueModeManager.Instance?.OnNPCRescued(this);
    }

    public void InteractHold(float progress) { }
    public void InteractCancel()             { }

    // ─── Getter ───────────────────────────────────────────────
    public DisabilityType NPCDisabilityType => npcDisability;
    public bool           IsRescued         => isRescued;
    public NPCState       State             => currentState;
}
