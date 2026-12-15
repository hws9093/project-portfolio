using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class EnemyFSM : MonoBehaviour
{
    private enum EnemyState
    {
        Idle,
        Wander,
        Chase,
        Attack
    }

    [Header("Detection")]
    [SerializeField]
    private Transform playerTransform;          // 직접 참조가 있으면 가장 안정적이다.
    [SerializeField]
    private LayerMask playerLayerMask = 1 << 6; // 기본 Player 레이어
    [SerializeField]
    private float detectRange = 8;
    [SerializeField]
    private float chaseRange = 12;

    [Header("Damage Alert")]
    [SerializeField]
    private bool alertOnDamage = true;
    [SerializeField]
    private float damagedChaseRange = 30;
    [SerializeField]
    private float damageAlertDuration = 8;

    [Header("Attack")]
    [SerializeField]
    private float attackRange = 10;
    [SerializeField]
    private float attackInterval = 1;
    [SerializeField]
    private int attackDamage = 10;
    [SerializeField]
    private Transform firePoint;
    [SerializeField]
    private string firePointName = "EnemyGun";
    [SerializeField]
    private LayerMask attackHitMask = ~0;
    [SerializeField]
    private float targetHeightOffset = 0.8f;
    [SerializeField]
    private bool requireLineOfSightToAttack = true;
    [SerializeField]
    private bool drawAttackRay = true;

    [Header("Movement")]
    [SerializeField]
    private float wanderRadius = 6;
    [SerializeField]
    private float idleTime = 2;
    [SerializeField]
    private float wanderSpeed = 2;
    [SerializeField]
    private float chaseSpeed = 4;
    [SerializeField]
    private float rotationSpeed = 8;
    [SerializeField]
    private float arriveDistance = 0.3f;
    [SerializeField]
    private float navMeshSampleDistance = 2;

    [Header("Performance")]
    [SerializeField]
    private float detectionInterval = 0.2f;
    [SerializeField]
    private float repathInterval = 0.15f;

    [Header("Debug")]
    [SerializeField]
    private bool logStateChanges = false;

    [SerializeField]
    private EnemyState currentState = EnemyState.Idle;

    private const int PlayerBufferSize = 8;

    private static bool hasLoggedNavMeshWarning;

    private readonly Collider[] playerBuffer = new Collider[PlayerBufferSize];

    private NavMeshAgent agent;
    private Vector3 startPosition;
    private float idleTimer;
    private float attackTimer;
    private float detectionTimer;
    private float repathTimer;
    private float damageAlertTimer;
    private Collider[] selfColliders;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        ResolveFirePoint();
        selfColliders = GetComponentsInChildren<Collider>();
        SetupAgent();
    }

    private void OnEnable()
    {
        ResetStateAtCurrentPosition();
    }

    private void OnDisable()
    {
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.ResetPath();
        }
    }

    private void Update()
    {
        if (agent == null || agent.enabled == false || agent.isOnNavMesh == false) return;

        detectionTimer -= Time.deltaTime;
        if(damageAlertTimer > 0)
        {
            damageAlertTimer -= Time.deltaTime;
        }

        // Idle/Wander 상태에서는 매 프레임 감지하지 않고 detectionInterval마다 플레이어를 탐색한다.
        if (currentState != EnemyState.Chase && currentState != EnemyState.Attack && detectionTimer <= 0)
        {
            detectionTimer = detectionInterval;
            if (IsPlayerInRange(detectRange))
            {
                ChangeState(EnemyState.Chase);
                return;
            }
        }

        switch (currentState)
        {
            case EnemyState.Idle:
                UpdateIdle();
                break;

            case EnemyState.Wander:
                UpdateWander();
                break;

            case EnemyState.Chase:
                UpdateChase();
                break;

            case EnemyState.Attack:
                UpdateAttack();
                break;
        }
    }

    public void ResetStateAtCurrentPosition()
    {
        if (agent == null)
        {
            agent = GetComponent<NavMeshAgent>();
        }

        SetupAgent();
        bool isOnNavMesh = TryWarpToNearestNavMesh(transform.position);
        if(isOnNavMesh == false && hasLoggedNavMeshWarning == false)
        {
            hasLoggedNavMeshWarning = true;
            Debug.LogWarning("EnemyFSM: Enemy 주변에서 NavMesh를 찾지 못했습니다. Scene의 NavMesh Bake 상태와 스폰 위치를 확인하세요.", this);
        }

        startPosition = transform.position;
        idleTimer = 0;
        detectionTimer = 0;
        repathTimer = 0;
        damageAlertTimer = 0;

        ChangeState(EnemyState.Idle, true);
    }

    public void SetStateChangeLogEnabled(bool isEnabled)
    {
        logStateChanges = isEnabled;
    }

    public void AlertByDamage(Transform attacker = null)
    {
        if(alertOnDamage == false) return;

        if(attacker != null)
        {
            playerTransform = attacker;
        }

        if(playerTransform == null)
        {
            playerTransform = FindPlayerControllerTransform();
        }

        if(playerTransform == null)
        {
            playerTransform = FindPlayerTransform(Mathf.Max(damagedChaseRange, detectRange));
        }

        if(playerTransform == null) return;

        damageAlertTimer = damageAlertDuration;
        detectionTimer = detectionInterval;
        repathTimer = 0;

        if(agent == null)
        {
            agent = GetComponent<NavMeshAgent>();
            SetupAgent();
        }

        if(agent != null && agent.enabled && agent.isOnNavMesh)
        {
            ChangeState(EnemyState.Chase, true);
        }
    }

    private void SetupAgent()
    {
        if (agent == null) return;

        agent.updateRotation = false;
        agent.stoppingDistance = arriveDistance;
    }

    private void UpdateIdle()
    {
        idleTimer += Time.deltaTime;

        // idleTime만큼 대기한 뒤 순찰 지점을 찾고 Wander로 전환한다.
        if (idleTimer >= idleTime)
        {
            ChangeState(EnemyState.Wander);
        }
    }

    private void UpdateWander()
    {
        RotateToMoveDirection();

        // Wander 목적지에 도착하면 다시 Idle로 전환한다.
        if (IsArrived())
        {
            ChangeState(EnemyState.Idle);
        }
    }

    private void UpdateChase()
    {
        if (playerTransform == null)
        {
            ChangeState(EnemyState.Idle);
            return;
        }

        // 플레이어가 chaseRange 밖으로 벗어나면 추적을 중단하고 Idle로 돌아간다.
        if (IsTargetInRange(GetActiveChaseRange()) == false)
        {
            ChangeState(EnemyState.Idle);
            return;
        }

        // 플레이어가 attackRange 안에 있고 시야가 확보되면 멈춰서 원거리 공격을 한다.
        if (CanStartAttack())
        {
            ChangeState(EnemyState.Attack);
            return;
        }

        repathTimer -= Time.deltaTime;
        if (repathTimer <= 0)
        {
            repathTimer = repathInterval;
            agent.SetDestination(playerTransform.position);
        }

        RotateToTarget(playerTransform.position);
    }

    private void UpdateAttack()
    {
        if (playerTransform == null)
        {
            ChangeState(EnemyState.Idle);
            return;
        }

        // 플레이어가 attackRange 밖으로 나가면 다시 Chase 상태로 전환한다.
        if (IsTargetInRange(attackRange) == false)
        {
            ChangeState(EnemyState.Chase);
            return;
        }

        if(requireLineOfSightToAttack && HasLineOfSightToPlayer() == false)
        {
            ChangeState(EnemyState.Chase);
            return;
        }

        RotateToTarget(playerTransform.position);

        attackTimer += Time.deltaTime;
        if (attackTimer >= attackInterval)
        {
            attackTimer = 0;
            AttackPlayer();
        }
    }

    private void ChangeState(EnemyState nextState, bool forceEnter = false)
    {
        bool isStateChanged = currentState != nextState;
        if (isStateChanged == false && forceEnter == false) return;

        currentState = nextState;

        if (isStateChanged && logStateChanges)
        {
            Debug.Log($"{name} Enemy State: {currentState}", this);
        }

        switch (currentState)
        {
            case EnemyState.Idle:
                EnterIdle();
                break;

            case EnemyState.Wander:
                EnterWander();
                break;

            case EnemyState.Chase:
                EnterChase();
                break;

            case EnemyState.Attack:
                EnterAttack();
                break;
        }
    }

    private void EnterIdle()
    {
        idleTimer = 0;

        if (agent == null || agent.enabled == false || agent.isOnNavMesh == false) return;

        agent.isStopped = true;
        agent.ResetPath();
    }

    private void EnterWander()
    {
        if (agent == null || agent.enabled == false || agent.isOnNavMesh == false) return;

        agent.speed = wanderSpeed;
        agent.isStopped = false;

        if (TrySetRandomWanderDestination() == false)
        {
            ChangeState(EnemyState.Idle);
        }
    }

    private void EnterChase()
    {
        if (agent == null || agent.enabled == false || agent.isOnNavMesh == false) return;

        agent.speed = chaseSpeed;
        agent.isStopped = false;

        if (playerTransform != null)
        {
            repathTimer = 0;
            agent.SetDestination(playerTransform.position);
        }
    }

    private void EnterAttack()
    {
        attackTimer = attackInterval;

        if (agent == null || agent.enabled == false || agent.isOnNavMesh == false) return;

        agent.isStopped = true;
        agent.ResetPath();
    }

    private void AttackPlayer()
    {
        if (TryGetPlayerRaycastHit(out RaycastHit hit) == false) return;

        IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
        if (target == null) return;

        target.TakeDamage(attackDamage);
    }

    private bool CanStartAttack()
    {
        if(IsTargetInRange(attackRange) == false) return false;
        if(requireLineOfSightToAttack == false) return true;

        return HasLineOfSightToPlayer();
    }

    private bool HasLineOfSightToPlayer()
    {
        return TryGetPlayerRaycastHit(out _);
    }

    private bool TrySetRandomWanderDestination()
    {
        for (int i = 0; i < 10; i++)
        {
            Vector2 randomCircle = Random.insideUnitCircle * wanderRadius;
            Vector3 randomPosition = startPosition + new Vector3(randomCircle.x, 0, randomCircle.y);

            if (NavMesh.SamplePosition(randomPosition, out NavMeshHit hit, navMeshSampleDistance, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return true;
            }
        }

        return false;
    }

    private bool IsArrived()
    {
        if (agent.pathPending) return false;
        if (agent.remainingDistance > arriveDistance) return false;

        return agent.hasPath == false || agent.velocity.sqrMagnitude < 0.01f;
    }

    private bool IsPlayerInRange(float range)
    {
        Transform target = FindPlayerTransform(range);
        if (target == null) return false;

        return IsTargetInRange(range);
    }

    private bool IsTargetInRange(float range)
    {
        if (playerTransform == null) return false;

        Vector3 offset = playerTransform.position - transform.position;
        return offset.sqrMagnitude <= range * range;
    }

    private bool TryGetPlayerRaycastHit(out RaycastHit playerHit)
    {
        playerHit = default;

        Transform shotPoint = GetFirePoint();
        if(shotPoint == null || playerTransform == null) return false;

        Vector3 origin = shotPoint.position;
        Vector3 targetPoint = GetPlayerTargetPoint();
        Vector3 direction = targetPoint - origin;
        float distance = direction.magnitude;
        if(distance <= 0.001f || distance > attackRange) return false;

        direction /= distance;

        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            direction,
            distance,
            attackHitMask,
            QueryTriggerInteraction.Ignore);

        RaycastHit closestValidHit = default;
        float closestDistance = float.MaxValue;
        bool hasHit = false;

        for(int i = 0; i < hits.Length; i++)
        {
            RaycastHit hit = hits[i];
            if(hit.collider == null) continue;
            if(IsSelfCollider(hit.collider)) continue;

            if(hit.distance < closestDistance)
            {
                closestDistance = hit.distance;
                closestValidHit = hit;
                hasHit = true;
            }
        }

        if(drawAttackRay)
        {
            Debug.DrawRay(
                origin,
                direction * distance,
                hasHit ? Color.red : Color.yellow,
                attackInterval * 0.8f);
        }

        if(hasHit == false) return false;

        IDamageable damageable = closestValidHit.collider.GetComponentInParent<IDamageable>();
        if(damageable == null) return false;

        if(IsPlayerDamageable(damageable) == false) return false;

        playerHit = closestValidHit;
        return true;
    }

    private Transform GetFirePoint()
    {
        if(firePoint == null)
        {
            ResolveFirePoint();
        }

        return firePoint != null ? firePoint : transform;
    }

    private void ResolveFirePoint()
    {
        if(firePoint != null) return;

        Transform[] children = GetComponentsInChildren<Transform>(true);
        for(int i = 0; i < children.Length; i++)
        {
            if(children[i].name == firePointName)
            {
                firePoint = children[i];
                return;
            }
        }
    }

    private Vector3 GetPlayerTargetPoint()
    {
        Collider playerCollider = FindPlayerCollider();
        if(playerCollider != null)
        {
            return playerCollider.bounds.center;
        }

        return playerTransform.position + Vector3.up * targetHeightOffset;
    }

    private Collider FindPlayerCollider()
    {
        if(playerTransform == null) return null;

        Collider playerCollider = playerTransform.GetComponent<Collider>();
        if(playerCollider != null) return playerCollider;

        return playerTransform.GetComponentInChildren<Collider>();
    }

    private bool IsSelfCollider(Collider targetCollider)
    {
        if(targetCollider == null) return false;

        if(selfColliders == null || selfColliders.Length == 0)
        {
            selfColliders = GetComponentsInChildren<Collider>();
        }

        for(int i = 0; i < selfColliders.Length; i++)
        {
            if(selfColliders[i] == targetCollider)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsPlayerDamageable(IDamageable damageable)
    {
        if(damageable == null || playerTransform == null) return false;

        MonoBehaviour behaviour = damageable as MonoBehaviour;
        if(behaviour == null) return false;

        return behaviour.transform == playerTransform
            || behaviour.transform.IsChildOf(playerTransform)
            || playerTransform.IsChildOf(behaviour.transform);
    }

    private float GetActiveChaseRange()
    {
        if(damageAlertTimer > 0)
        {
            return Mathf.Max(chaseRange, damagedChaseRange);
        }

        return chaseRange;
    }

    private Transform FindPlayerControllerTransform()
    {
        PlayerController playerController = FindObjectOfType<PlayerController>();
        return playerController != null ? playerController.transform : null;
    }

    private Transform FindPlayerTransform(float searchRange)
    {
        if (playerTransform != null)
        {
            return playerTransform;
        }

        int count = Physics.OverlapSphereNonAlloc(transform.position, searchRange, playerBuffer, playerLayerMask);
        float closestDistance = float.MaxValue;
        Transform closestTarget = null;

        for (int i = 0; i < count; i++)
        {
            Collider playerCollider = playerBuffer[i];
            if (playerCollider == null) continue;

            Transform target = playerCollider.attachedRigidbody != null
                ? playerCollider.attachedRigidbody.transform
                : playerCollider.transform;

            float distance = (target.position - transform.position).sqrMagnitude;
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestTarget = target;
            }
        }

        playerTransform = closestTarget;
        return playerTransform;
    }

    private IDamageable FindPlayerDamageable()
    {
        if (playerTransform == null) return null;

        MonoBehaviour[] behaviours = playerTransform.GetComponentsInParent<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IDamageable damageable)
            {
                return damageable;
            }
        }

        behaviours = playerTransform.GetComponentsInChildren<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IDamageable damageable)
            {
                return damageable;
            }
        }

        return null;
    }

    private void RotateToMoveDirection()
    {
        Vector3 direction = agent.desiredVelocity;
        direction.y = 0;

        if (direction.sqrMagnitude <= 0.001f) return;

        Quaternion targetRotation = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
    }

    private void RotateToTarget(Vector3 targetPosition)
    {
        Vector3 direction = targetPosition - transform.position;
        direction.y = 0;

        if (direction.sqrMagnitude <= 0.001f) return;

        Quaternion targetRotation = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
    }

    private bool TryWarpToNearestNavMesh(Vector3 position)
    {
        if (agent == null || agent.enabled == false) return false;

        if (NavMesh.SamplePosition(position, out NavMeshHit hit, navMeshSampleDistance, NavMesh.AllAreas))
        {
            return agent.Warp(hit.position);
        }

        return agent.isOnNavMesh;
    }

    private void OnValidate()
    {
        attackRange = Mathf.Max(0.1f, attackRange);
        detectRange = Mathf.Max(0.1f, detectRange);
        chaseRange = Mathf.Max(detectRange, chaseRange);
        chaseRange = Mathf.Max(attackRange, chaseRange);
        damagedChaseRange = Mathf.Max(chaseRange, damagedChaseRange);
        damageAlertDuration = Mathf.Max(0.1f, damageAlertDuration);
        attackInterval = Mathf.Max(0.1f, attackInterval);
        attackDamage = Mathf.Max(0, attackDamage);
        wanderRadius = Mathf.Max(0.1f, wanderRadius);
        idleTime = Mathf.Max(0, idleTime);
        wanderSpeed = Mathf.Max(0, wanderSpeed);
        chaseSpeed = Mathf.Max(0, chaseSpeed);
        rotationSpeed = Mathf.Max(0, rotationSpeed);
        arriveDistance = Mathf.Max(0.05f, arriveDistance);
        navMeshSampleDistance = Mathf.Max(0.1f, navMeshSampleDistance);
        detectionInterval = Mathf.Max(0.05f, detectionInterval);
        repathInterval = Mathf.Max(0.05f, repathInterval);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 wanderCenter = Application.isPlaying ? startPosition : transform.position;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, chaseRange);

        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, Mathf.Max(chaseRange, damagedChaseRange));

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(wanderCenter, wanderRadius);
    }
}
