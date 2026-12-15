using UnityEngine;
using UnityEngine.SceneManagement;

public class Real_SpinLauncher : MonoBehaviour
{
    public enum LauncherState { Idle, SpinningUp, LaunchReady, Released }

    [Header("--- 필수 연결 오브젝트 ---")]
    public Transform chamberBody;
    public Transform launchChimney;
    public Transform internalRotator;
    public Transform rocket;

    [Header("--- 현실 고증 및 연출 세팅 ---")]
    public float targetRPM = 450f;
    public float spinUpDuration = 10.0f;
    public float radius = 12f;
    [Range(5f, 80f)]
    public float launchAngleDegrees = 35f;

    [Header("--- 대기권 고도 설정 ---")]
    [Tooltip("기존 Inspector 참조 유지를 위한 값입니다. 실제 전환 판정은 Karman Line Altitude Meters를 사용합니다.")]
    public float atmosphereHeight = 100000f;

    [Tooltip("카르만 라인 기준 실제 판정 고도입니다. 100km = 100000m.")]
    public float karmanLineAltitudeMeters = 100000f;

    [Tooltip("실제 고도 몇 m를 화면상 1 Unity Unit로 표현할지 정합니다. 10이면 100000m가 10000 Unit로 보입니다.")]
    public float metersPerVisualUnit = 10f;

    [Tooltip("기존 변수명 유지. 현재 기본값에서는 화면상 약 300 Unit/s 이동으로 보입니다.")]
    public float rocketFlySpeed = 300f;

    [Tooltip("실제 고도 누적 속도입니다. 화면 이동 속도는 이 값을 Meters Per Visual Unit으로 나눈 값입니다.")]
    public float rocketSimulatedSpeedMetersPerSecond = 3000f;

    [Tooltip("현재 화면상 이동 속도입니다. 런타임에 Simulated Speed / Meters Per Visual Unit으로 갱신됩니다.")]
    public float rocketVisualSpeedUnitsPerSecond = 300f;

    [Tooltip("압축 고도 시뮬레이션에 Physics.gravity를 투영해서 지구 중력에 의한 감속을 반영합니다.")]
    public bool applyEarthGravityToSimulatedAscent = true;

    [Header("--- 발사 안전 검사 ---")]
    public float launchPathCheckDistance = 300f;
    public LayerMask launchPathObstacleMask = ~0;
    public float launchDebugRayDuration = 8f;

    [Header("--- 상태 모니터링 ---")]
    public LauncherState currentState = LauncherState.Idle;
    public float currentRPM = 0f;
    public float simulatedAltitudeMeters = 0f;
    public float visualDistanceUnits = 0f;

    private Rigidbody rocketRb;
    private Collider rocketCollider;
    private Collider[] rocketColliders = System.Array.Empty<Collider>();
    private float accumulatedAngle = 0f;
    private Quaternion initialRotatorLocalRotation = Quaternion.identity;

    private Vector3 launchDirection;
    private Vector3 releaseStartPosition;
    private float currentSimulatedSpeedMetersPerSecond = 0f;
    private bool hasTransitionedToSpace = false;

    void Start()
    {
        ValidateAltitudeSettings();
        AlignLauncherGeometry();

        if (rocket != null)
        {
            rocketRb = rocket.GetComponent<Rigidbody>();
            rocketColliders = rocket.GetComponentsInChildren<Collider>(true);
            rocketCollider = rocket.GetComponent<Collider>();

            if (rocketCollider == null && rocketColliders.Length > 0)
            {
                rocketCollider = rocketColliders[0];
            }

            if (rocketRb != null)
            {
                rocketRb.isKinematic = true;
                rocketRb.useGravity = false;
                rocketRb.interpolation = RigidbodyInterpolation.Interpolate;
                rocketRb.linearVelocity = Vector3.zero;
                rocketRb.angularVelocity = Vector3.zero;
            }

            rocket.SetParent(internalRotator);
        }

        if (internalRotator != null)
        {
            initialRotatorLocalRotation = internalRotator.localRotation;
            accumulatedAngle = internalRotator.localEulerAngles.z;
        }
    }

    void OnValidate()
    {
        ValidateAltitudeSettings();
    }

    public void TriggerLaunchReady()
    {
        if (currentState == LauncherState.Idle)
        {
            currentState = LauncherState.SpinningUp;
            Debug.Log("<color=orange>스핀런치 원심력 가속 엔진 가동!</color>");
        }
    }

    void FixedUpdate()
    {
        if (internalRotator == null || rocket == null)
            return;

        if (currentState == LauncherState.Idle)
            return;

        if (currentState == LauncherState.SpinningUp)
        {
            currentRPM +=
                (targetRPM / Mathf.Max(0.1f, spinUpDuration))
                * Time.fixedDeltaTime;

            if (currentRPM >= targetRPM)
            {
                currentRPM = targetRPM;
                currentState = LauncherState.LaunchReady;
            }
        }

        if (currentState == LauncherState.SpinningUp)
        {
            float angularSpeed =
                (currentRPM * 360f) / 60f;

            accumulatedAngle +=
                angularSpeed * Time.fixedDeltaTime;

            internalRotator.localRotation =
                initialRotatorLocalRotation *
                Quaternion.AngleAxis(accumulatedAngle, Vector3.forward);
        }
        else if (currentState == LauncherState.LaunchReady)
        {
            ExecuteRelease();
        }
        else if (currentState == LauncherState.Released)
        {
            MoveReleasedRocket();
        }
    }

    void ExecuteRelease()
    {
        ValidateAltitudeSettings();
        AlignLauncherGeometry();
        AlignRotatorToReleaseAngle();

        launchDirection = GetLaunchDirection();
        WarnIfLaunchPathBlocked();
        IgnoreRocketTerrainCollisions();
        DrawLaunchDebugRay(rocket.position, Color.cyan, launchDebugRayDuration);

        currentState = LauncherState.Released;
        hasTransitionedToSpace = false;
        simulatedAltitudeMeters = 0f;
        visualDistanceUnits = 0f;
        currentSimulatedSpeedMetersPerSecond = Mathf.Max(0f, rocketSimulatedSpeedMetersPerSecond);
        releaseStartPosition = rocket.position;

        rocket.SetParent(null);
        SetRocketCollidersEnabled(false);

        if (rocketRb != null)
        {
            rocketRb.isKinematic = true;
            rocketRb.useGravity = false;
            rocketRb.position = rocket.position;
            rocketRb.rotation = Quaternion.LookRotation(launchDirection, Vector3.up);
            rocketRb.linearVelocity = Vector3.zero;
            rocketRb.angularVelocity = Vector3.zero;
        }

        rocket.rotation = Quaternion.LookRotation(launchDirection, Vector3.up);

        Debug.Log($"발사 방향 : {launchDirection}");
        Debug.Log($"[사출 성공] {launchAngleDegrees:F0}도 상승각으로 사출!");
    }

    Vector3 GetLaunchDirection()
    {
        float angle = launchAngleDegrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f).normalized;
    }

    void AlignLauncherGeometry()
    {
        launchDirection = GetLaunchDirection();

        if (launchChimney != null)
        {
            launchChimney.rotation = Quaternion.FromToRotation(Vector3.up, launchDirection);
        }
    }

    void AlignRotatorToReleaseAngle()
    {
        if (internalRotator == null) return;

        accumulatedAngle = 90f + launchAngleDegrees;
        internalRotator.localRotation =
            initialRotatorLocalRotation *
            Quaternion.AngleAxis(accumulatedAngle, Vector3.forward);
    }

    void MoveReleasedRocket()
    {
        float deltaTime = Time.fixedDeltaTime;

        // 실제 고도는 100km 기준, 화면 이동은 시각화 압축 적용.
        UpdateSimulatedAltitude(deltaTime);

        visualDistanceUnits = simulatedAltitudeMeters / Mathf.Max(0.001f, metersPerVisualUnit);
        rocketVisualSpeedUnitsPerSecond = currentSimulatedSpeedMetersPerSecond / Mathf.Max(0.001f, metersPerVisualUnit);

        Vector3 nextPosition = releaseStartPosition + launchDirection * visualDistanceUnits;
        DrawLaunchDebugRay(nextPosition, Color.cyan, deltaTime);

        if (rocketRb != null)
        {
            rocketRb.MovePosition(nextPosition);
            rocketRb.MoveRotation(Quaternion.LookRotation(launchDirection, Vector3.up));
            return;
        }

        rocket.position = nextPosition;
        rocket.rotation = Quaternion.LookRotation(launchDirection, Vector3.up);
    }

    void UpdateSimulatedAltitude(float deltaTime)
    {
        if (applyEarthGravityToSimulatedAscent)
        {
            float gravityAlongLaunchPath = Vector3.Dot(Physics.gravity, launchDirection);
            currentSimulatedSpeedMetersPerSecond += gravityAlongLaunchPath * deltaTime;
        }

        currentSimulatedSpeedMetersPerSecond = Mathf.Max(0f, currentSimulatedSpeedMetersPerSecond);
        simulatedAltitudeMeters += currentSimulatedSpeedMetersPerSecond * deltaTime;
        simulatedAltitudeMeters = Mathf.Min(simulatedAltitudeMeters, karmanLineAltitudeMeters);
    }

    void WarnIfLaunchPathBlocked()
    {
        if (rocket == null)
            return;

        Vector3 rayOrigin = GetLaunchRayOrigin();
        RaycastHit[] hits = Physics.RaycastAll(
            rayOrigin,
            launchDirection,
            Mathf.Max(0f, launchPathCheckDistance),
            launchPathObstacleMask,
            QueryTriggerInteraction.Ignore
        );

        if (hits.Length == 0)
        {
            DrawLaunchDebugRay(rayOrigin, Color.green, launchDebugRayDuration);
            return;
        }

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || IsRocketSelfCollider(hit.collider))
                continue;

            string hitType = hit.collider is TerrainCollider ? "Terrain" : "Obstacle";
            Debug.DrawRay(rayOrigin, launchDirection * hit.distance, Color.red, launchDebugRayDuration);
            Debug.LogWarning(
                $"[발사 경로 경고] {launchPathCheckDistance:F0}m 이내 {hitType} 감지: " +
                $"{hit.collider.name}, 거리 {hit.distance:F1}m, 지점 {hit.point}"
            );
            return;
        }

        DrawLaunchDebugRay(rayOrigin, Color.green, launchDebugRayDuration);
    }

    Vector3 GetLaunchRayOrigin()
    {
        float startOffset = 1f;

        if (rocketCollider != null)
        {
            Vector3 absoluteDirection = new Vector3(
                Mathf.Abs(launchDirection.x),
                Mathf.Abs(launchDirection.y),
                Mathf.Abs(launchDirection.z)
            );

            startOffset = Vector3.Dot(rocketCollider.bounds.extents, absoluteDirection) + 0.5f;
        }

        return rocket.position + launchDirection * startOffset;
    }

    bool IsRocketSelfCollider(Collider targetCollider)
    {
        if (targetCollider == null || rocket == null)
            return false;

        return targetCollider == rocketCollider ||
               targetCollider.transform == rocket ||
               targetCollider.transform.IsChildOf(rocket);
    }

    void IgnoreRocketTerrainCollisions()
    {
        if (rocketColliders == null || rocketColliders.Length == 0)
            return;

        TerrainCollider[] terrainColliders = FindObjectsByType<TerrainCollider>(FindObjectsSortMode.None);

        foreach (Collider currentRocketCollider in rocketColliders)
        {
            if (currentRocketCollider == null)
                continue;

            foreach (TerrainCollider terrainCollider in terrainColliders)
            {
                if (terrainCollider == null || terrainCollider == currentRocketCollider)
                    continue;

                Physics.IgnoreCollision(currentRocketCollider, terrainCollider, true);
            }
        }
    }

    void SetRocketCollidersEnabled(bool isEnabled)
    {
        if (rocketColliders == null || rocketColliders.Length == 0)
            return;

        foreach (Collider currentRocketCollider in rocketColliders)
        {
            if (currentRocketCollider != null)
            {
                currentRocketCollider.enabled = isEnabled;
            }
        }
    }

    void DrawLaunchDebugRay(Vector3 origin, Color rayColor, float duration)
    {
        Debug.DrawRay(origin, launchDirection * Mathf.Max(0f, launchPathCheckDistance), rayColor, duration);
    }

    void Update()
    {
        if (currentState != LauncherState.Released || rocket == null || hasTransitionedToSpace)
            return;

        float altitudeKilometers = simulatedAltitudeMeters / 1000f;

        Debug.Log(
            $"대기권 탈출 진행률 : 실제 고도 {simulatedAltitudeMeters:F0}m ({altitudeKilometers:F1}km) / " +
            $"{karmanLineAltitudeMeters:F0}m, 화면 이동 {visualDistanceUnits:F1} Unit / " +
            $"{GetKarmanLineVisualDistance():F1} Unit"
        );

        if (simulatedAltitudeMeters >= karmanLineAltitudeMeters)
        {
            TransitionToSpaceScene();
        }
    }

    void TransitionToSpaceScene()
    {
        hasTransitionedToSpace = true;
        SetRocketCollidersEnabled(true);

        EarthSceneController earthController =
            FindFirstObjectByType<EarthSceneController>();

        if (earthController != null)
        {
            earthController.PackAndSaveOrbitalData();
        }

        Debug.Log(
            $"<color=yellow>[카르만 라인 돌파] 실제 고도 {simulatedAltitudeMeters:F0}m, " +
            $"화면 이동 {visualDistanceUnits:F1} Unit. 데이터 동기화 완료 후 우주 씬으로 워프!</color>"
        );

        SceneManager.LoadScene("SpaceScene");
    }

    float GetKarmanLineVisualDistance()
    {
        return karmanLineAltitudeMeters / Mathf.Max(0.001f, metersPerVisualUnit);
    }

    void ValidateAltitudeSettings()
    {
        karmanLineAltitudeMeters = Mathf.Max(1f, karmanLineAltitudeMeters);
        metersPerVisualUnit = Mathf.Max(0.001f, metersPerVisualUnit);
        rocketSimulatedSpeedMetersPerSecond = Mathf.Max(0f, rocketSimulatedSpeedMetersPerSecond);

        atmosphereHeight = karmanLineAltitudeMeters;
        rocketVisualSpeedUnitsPerSecond = rocketSimulatedSpeedMetersPerSecond / metersPerVisualUnit;
        rocketFlySpeed = rocketVisualSpeedUnitsPerSecond;
    }
}
