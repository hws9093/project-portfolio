using UnityEngine;

public class PlayerManager : MonoBehaviour
{
    [Header("컴포넌트 참조")]
    [SerializeField] private PlayerController playerController;

    [Header("스폰 설정")]
    [SerializeField] private Transform spawnPoint;

    // ─── 공개 스탯 ───────────────────────────────────────────
    public bool HasEscaped { get; private set; }
    public bool IsDead { get; private set; }
    public float TotalDistance { get; private set; }
    public float SmokeExposure { get; private set; }
    public float CurrentHP { get; private set; }
    public string UsedExitName { get; private set; } = "None";

    // ─── 내부 스탯 ───────────────────────────────────────────
    private float maxHP = 100f;
    private float moveSpeed, turnSpeed, doorOpenTime, fieldOfView;
    private bool canHearAlerts;
    private DisabilityType currentDisability;

    private Vector3 savedSpawnPosition;
    private Quaternion savedSpawnRotation;

    private CharacterController cc;

    // ─── 프리셋 ──────────────────────────────────────────────
    private struct DisabilityPreset
    {
        public float moveSpeed, turnSpeed, doorOpenTime, fieldOfView;
        public bool canHearAlerts;
    }

    private static DisabilityPreset GetPreset(DisabilityType type)
    {
        if (type == DisabilityType.Visual)
            return new DisabilityPreset { moveSpeed = 3.5f, turnSpeed = 90f, doorOpenTime = 1.5f, fieldOfView = 0.30f, canHearAlerts = true };
        if (type == DisabilityType.Hearing)
            return new DisabilityPreset { moveSpeed = 3.5f, turnSpeed = 90f, doorOpenTime = 1.5f, fieldOfView = 1.00f, canHearAlerts = false };
        if (type == DisabilityType.Physical)
            return new DisabilityPreset { moveSpeed = 1.8f, turnSpeed = 50f, doorOpenTime = 3.5f, fieldOfView = 1.00f, canHearAlerts = true };
        return new DisabilityPreset { moveSpeed = 4.0f, turnSpeed = 90f, doorOpenTime = 1.0f, fieldOfView = 1.00f, canHearAlerts = true };
    }

    // ════════════════════════════════════════════════════════
    private void Awake()
    {
        cc = GetComponent<CharacterController>();
        CurrentHP = maxHP;

        if (playerController == null)
            playerController = GetComponent<PlayerController>();

        // 스폰 위치 저장 (Awake 시점 = 씬 배치 위치)
        SaveSpawnPoint();
    }

    private void SaveSpawnPoint()
    {
        if (spawnPoint != null)
        {
            savedSpawnPosition = spawnPoint.position;
            savedSpawnRotation = spawnPoint.rotation;
        }
        else
        {
            savedSpawnPosition = transform.position;
            savedSpawnRotation = transform.rotation;
        }
        Debug.Log("[PlayerManager] 스폰 위치 저장: " + savedSpawnPosition);
    }

    // ════════════════════════════════════════════════════════
    // 스폰 복귀
    // ════════════════════════════════════════════════════════

    public void ResetToSpawn()
    {
        // 1. 이동 비활성화
        SetMovementEnabled(false);

        // 2. CharacterController 완전 비활성화
        if (cc != null) cc.enabled = false;

        // 3. 위치 강제 이동
        transform.position = savedSpawnPosition;
        transform.rotation = savedSpawnRotation;

        // 4. CharacterController 다시 활성화
        if (cc != null) cc.enabled = true;

        // 5. 스탯 초기화
        CurrentHP = maxHP;
        SmokeExposure = 0f;
        TotalDistance = 0f;
        HasEscaped = false;
        IsDead = false;
        UsedExitName = "None";

        Debug.Log("[PlayerManager] 스폰 복귀 완료: " + savedSpawnPosition);
    }

    // ════════════════════════════════════════════════════════
    // 프리셋 적용
    // ════════════════════════════════════════════════════════

    public void ApplyDisabilityPreset(DisabilityType type)
    {
        currentDisability = type;
        DisabilityPreset p = GetPreset(type);

        moveSpeed = p.moveSpeed;
        turnSpeed = p.turnSpeed;
        doorOpenTime = p.doorOpenTime;
        fieldOfView = p.fieldOfView;
        canHearAlerts = p.canHearAlerts;

        playerController?.SetStats(moveSpeed, turnSpeed);
        playerController?.SetFOVMultiplier(fieldOfView);
        AudioManager.Instance?.ApplyHearingSettings(canHearAlerts, canHearAlerts);
        VisionEffectManager.Instance?.ApplyVisionSettings(fieldOfView, fieldOfView < 1f ? 0.7f : 0f);

        Debug.Log("[PlayerManager] 프리셋 적용: " + type);
    }

    // ════════════════════════════════════════════════════════
    // 이동 / 스탯
    // ════════════════════════════════════════════════════════

    public void SetMovementEnabled(bool enabled)
        => playerController?.SetMovementEnabled(enabled);

    public void AddDistance(float delta)
    {
        TotalDistance += delta;
        if (GameManager.Instance != null)
            GameManager.Instance.Session.TotalDistance = TotalDistance;
    }

    public void AddSmokeExposure(float delta)
    {
        SmokeExposure = Mathf.Clamp(SmokeExposure + delta, 0f, 100f);
        TakeDamage(delta * 0.5f);
        if (GameManager.Instance != null)
        {
            GameManager.Instance.Session.SmokeExposureAvg = SmokeExposure;
            GameManager.Instance.Session.SmokeExposureMax =
                Mathf.Max(GameManager.Instance.Session.SmokeExposureMax, SmokeExposure);
        }
    }

    public void TakeDamage(float amount)
    {
        if (IsDead) return;
        CurrentHP = Mathf.Clamp(CurrentHP - amount, 0f, maxHP);
        if (GameManager.Instance != null)
            GameManager.Instance.Session.FinalHP = CurrentHP;
        if (CurrentHP <= 0f) Die();
    }

    public void OnEnterZone(string zoneName, bool isDangerous)
    {
        var s = GameManager.Instance?.Session;
        if (s == null) return;
        if (!s.VisitedZoneNames.Contains(zoneName)) { s.VisitedZoneNames.Add(zoneName); s.ZonesVisited++; }
        if (isDangerous) s.DangerZoneEntries++;
    }

    public void SetOnStair(bool v) => playerController?.SetOnStair(v);
    public void SetOnNarrowPath(bool v) => playerController?.SetOnNarrowPath(v);

    // ════════════════════════════════════════════════════════
    // 탈출 / 사망
    // ════════════════════════════════════════════════════════

    public void OnReachExit(string exitName)
    {
        if (IsDead || HasEscaped) return;
        HasEscaped = true;
        UsedExitName = exitName;
        GameManager.Instance?.OnPlayerEscaped(exitName);
    }

    private void Die()
    {
        IsDead = true;
        SetMovementEnabled(false);
        GameManager.Instance?.OnPlayerDead();
    }

    // ─── Getter ───────────────────────────────────────────────
    public float DoorOpenTime => doorOpenTime;
    public float FieldOfView => fieldOfView;
    public bool CanHearAlerts => canHearAlerts;
    public DisabilityType Disability => currentDisability;
    public float GetDoorOpenMultiplier() => doorOpenTime;
    public float GetCurrentHP() => CurrentHP;
    public float GetSmokeExposure() => SmokeExposure;
}
