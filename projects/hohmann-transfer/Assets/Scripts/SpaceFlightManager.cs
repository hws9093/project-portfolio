using UnityEngine;
using System;
using System.Collections;
using TMPro;

public class SpaceFlightManager : MonoBehaviour
{
    private const float DefaultApproachThresholdUnits = 5f;
    private const float KilometersPerUnityUnit = 299200f;
    private const int ClosestApproachSubSamples = 12;

    [Header("--- 배속 설정 (실시간 조절 가능) ---")]
    [Range(1f, 50f)]
    public float flightSpeedScale = 5f;

    [Header("--- 오브젝트 연동 ---")]
    public Rigidbody rocketRigidbody;
    public Transform sun;
    public DeterministicOrbit earthOrbit;
    public DeterministicOrbit marsOrbit;
    public TextMeshProUGUI telemetryText;

    [Header("--- 미션 성공 UI 패널 ---")]
    public GameObject successPanel;
    public TextMeshProUGUI successPanelText;

    [Header("--- 근접 판정 세팅 ---")]
    public float arrivalThreshold = DefaultApproachThresholdUnits; // 시각화용 화성 근접 판정 반경
    public float arrivalContactPadding = 0.25f;

    [Header("--- 타원 궤도 전이 보정 ---")]
    public bool useEllipticalTransferCorrection = true;
    [Range(0f, 1f)] public float marsApoapsisTargetBias = 0.7f;
    public bool enableMarsApproachGuidance = true;
    public float marsApproachGuidanceStartDistance = 120f;
    public float marsApproachGuidanceAcceleration = 0.35f;
    public float marsApproachClosingSpeed = 2.5f;

    private DateTime launchDate;
    private DateTime currentCalendarDate;
    private float elapsedSimulatedDays = 0f;

    private float solarGravityConstant = DeterministicOrbit.GetDefaultSolarGravityConstant();
    private bool isPhysicsInitialized = false;
    private bool isMissionSuccess = false;
    private bool hasPreviousApproachSample = false;
    private Vector3 previousRocketPosition;
    private Vector3 previousMarsPosition;

    private void OnValidate()
    {
        EnsureDefaultApproachThreshold();
        ClampTransferCorrectionSettings();
    }

    private void Start()
    {
        EnsureDefaultApproachThreshold();
        ClampTransferCorrectionSettings();

        if (successPanel != null)
        {
            successPanel.SetActive(false);
        }

        EarthSceneController.CurrentSpeedMultiplier = 1f;

        launchDate = OrbitalDataBridge.IsDataInitialized ? OrbitalDataBridge.LaunchDate : DateTime.Now;
        elapsedSimulatedDays = 0f;
        currentCalendarDate = launchDate;

        RefreshSolarGravityConstant();
        StartCoroutine(LaunchSequenceAfterFrameSync());
    }

    private IEnumerator LaunchSequenceAfterFrameSync()
    {
        yield return new WaitForEndOfFrame();
        LaunchRocketPatchedConics();
    }

    private void LaunchRocketPatchedConics()
    {
        if (rocketRigidbody == null || earthOrbit == null || marsOrbit == null || sun == null)
        {
            Debug.LogWarning("[SpaceFlightManager] Rocket, Sun, Earth Orbit, or Mars Orbit reference is missing.");
            return;
        }

        RefreshSolarGravityConstant();

        rocketRigidbody.transform.parent = null;

        Collider rocketCollider = rocketRigidbody.GetComponent<Collider>();
        Collider earthCollider = earthOrbit.GetComponent<Collider>();
        if (rocketCollider != null && earthCollider != null)
        {
            Physics.IgnoreCollision(rocketCollider, earthCollider);
        }

        rocketRigidbody.isKinematic = false;
        rocketRigidbody.useGravity = false;
        rocketRigidbody.linearDamping = 0f;
        rocketRigidbody.angularDamping = 0f;

        float r1 = GetCurrentOrbitDistance(earthOrbit, earthOrbit.orbitalRadius);
        float r2 = GetMarsTransferTargetRadius(r1);
        float hohmannSpeed = DeterministicOrbit.CalculateHohmannPeriapsisSpeed(r1, r2, solarGravityConstant);

        Vector3 earthVelocity = earthOrbit.GetOrbitalVelocityVector();
        Vector3 progradeDirection = new Vector3(earthVelocity.x, 0f, earthVelocity.z).normalized;

        if (progradeDirection.sqrMagnitude < 0.001f)
        {
            Vector3 radialDirection = earthOrbit.transform.position - sun.position;
            radialDirection.y = 0f;
            radialDirection.Normalize();
            progradeDirection = new Vector3(-radialDirection.z, 0f, radialDirection.x);
        }

        Vector3 flatEarthPosition = new Vector3(earthOrbit.transform.position.x, 0f, earthOrbit.transform.position.z);
        float launchClearance = GetBodyClearanceDistance(earthOrbit.transform, 2f);

        rocketRigidbody.transform.position = flatEarthPosition + progradeDirection * launchClearance;
        rocketRigidbody.linearVelocity = progradeDirection * hohmannSpeed;
        rocketRigidbody.transform.rotation = Quaternion.LookRotation(progradeDirection);

        hasPreviousApproachSample = false;
        isPhysicsInitialized = true;

        Debug.Log(
            $"[SpaceFlightManager] Hohmann transfer initialized. " +
            $"r1={r1:F2}, r2={r2:F2}, speed={hohmannSpeed:F3}, ellipticalCorrection={useEllipticalTransferCorrection}"
        );
    }

    private void Update()
    {
        if (!isPhysicsInitialized || isMissionSuccess)
            return;

        if (marsOrbit == null || rocketRigidbody == null)
            return;

        if (marsOrbit.transform.position == Vector3.zero || rocketRigidbody.transform.position == Vector3.zero)
            return;

        Time.timeScale = flightSpeedScale;

        float daysPassed = Time.deltaTime;
        elapsedSimulatedDays += daysPassed;
        currentCalendarDate = launchDate.AddDays(elapsedSimulatedDays);

        Vector3 rocketPosition = rocketRigidbody.transform.position;
        Vector3 marsPosition = marsOrbit.transform.position;
        float distanceToMars = Vector3.Distance(rocketPosition, marsPosition);
        float closestApproachDistance = GetClosestApproachDistanceSinceLastFrame(rocketPosition, marsPosition);
        float approachCheckDistance = Mathf.Min(distanceToMars, closestApproachDistance);
        float effectiveArrivalThreshold = GetEffectiveArrivalThreshold();

        if (elapsedSimulatedDays > 5f && HasEnteredMarsApproachZone(approachCheckDistance, effectiveArrivalThreshold))
        {
            CompleteMarsApproachSuccess(approachCheckDistance, effectiveArrivalThreshold);
            return;
        }

        RememberApproachSample(rocketPosition, marsPosition);

        if (telemetryText == null)
            return;

        telemetryText.text = $"<b>[DEEP SPACE TELEMETRY SYSTEM]</b>\n" +
                             $"--------------------------------------------------\n" +
                             $"• 발사 기준일: <color=white>{launchDate:yyyy-MM-dd}</color>\n" +
                             $"• 현재 우주 날짜: <color=#4DA3FF>{currentCalendarDate:yyyy-MM-dd}</color>\n" +
                             $"• 우주 체류 시간: <color=yellow>T+ {elapsedSimulatedDays:F1} 일</color>\n" +
                             $"• 화성과의 남은 거리: {FormatUnitAndKilometerDistance(distanceToMars)}\n" +
                             $"• 근접 판정 반경: {FormatUnitAndKilometerDistance(effectiveArrivalThreshold)}\n" +
                             $"• 로켓 속력: {rocketRigidbody.linearVelocity.magnitude:F3} u/s\n" +
                             $"--------------------------------------------------\n" +
                             $"<color=gray>인스펙터창에서 Flight Speed Scale을 조절하세요. (현재: {flightSpeedScale}배속)</color>";
    }

    private void FixedUpdate()
    {
        if (isMissionSuccess || !isPhysicsInitialized || rocketRigidbody == null || sun == null)
            return;

        Vector3 rocketPosition = rocketRigidbody.transform.position;
        Vector3 sunPosition = sun.position;

        Vector3 directionToSun = new Vector3(sunPosition.x - rocketPosition.x, 0f, sunPosition.z - rocketPosition.z);
        float distance = directionToSun.magnitude;

        if (distance > 0.1f)
        {
            float gravityForce = solarGravityConstant / (distance * distance);
            rocketRigidbody.AddForce(directionToSun.normalized * gravityForce, ForceMode.Acceleration);
        }

        ApplyMarsApproachGuidance();

        Vector3 flatVelocity = new Vector3(rocketRigidbody.linearVelocity.x, 0f, rocketRigidbody.linearVelocity.z);
        if (flatVelocity.sqrMagnitude > 0.01f)
        {
            rocketRigidbody.transform.rotation = Quaternion.LookRotation(flatVelocity.normalized);
        }
    }

    private void RefreshSolarGravityConstant()
    {
        solarGravityConstant = earthOrbit != null
            ? earthOrbit.GetSolarGravityConstant()
            : DeterministicOrbit.GetDefaultSolarGravityConstant();
    }

    private void EnsureDefaultApproachThreshold()
    {
        if (arrivalThreshold < DefaultApproachThresholdUnits)
        {
            arrivalThreshold = DefaultApproachThresholdUnits;
        }
    }

    private void ClampTransferCorrectionSettings()
    {
        marsApoapsisTargetBias = Mathf.Clamp01(marsApoapsisTargetBias);
        marsApproachGuidanceStartDistance = Mathf.Max(DefaultApproachThresholdUnits, marsApproachGuidanceStartDistance);
        marsApproachGuidanceAcceleration = Mathf.Max(0f, marsApproachGuidanceAcceleration);
        marsApproachClosingSpeed = Mathf.Max(0f, marsApproachClosingSpeed);
    }

    private bool HasEnteredMarsApproachZone(float distanceToMars, float effectiveArrivalThreshold)
    {
        if (distanceToMars <= effectiveArrivalThreshold)
            return true;

        Collider rocketCollider = rocketRigidbody != null ? rocketRigidbody.GetComponent<Collider>() : null;
        Collider marsCollider = GetPrimaryArrivalCollider(marsOrbit != null ? marsOrbit.transform : null);

        if (rocketCollider == null || marsCollider == null)
            return false;

        if (!rocketCollider.bounds.Intersects(marsCollider.bounds))
            return false;

        if (Physics.ComputePenetration(
                rocketCollider,
                rocketCollider.transform.position,
                rocketCollider.transform.rotation,
                marsCollider,
                marsCollider.transform.position,
                marsCollider.transform.rotation,
                out _,
                out _))
        {
            return true;
        }

        return true;
    }

    private void CompleteMarsApproachSuccess(float distanceToMars, float effectiveArrivalThreshold)
    {
        isMissionSuccess = true;
        Time.timeScale = 0f;

        if (rocketRigidbody != null)
        {
            rocketRigidbody.linearVelocity = Vector3.zero;
            rocketRigidbody.angularVelocity = Vector3.zero;
            rocketRigidbody.isKinematic = true;
        }

        if (successPanel != null)
        {
            successPanel.SetActive(true);
        }

        string successMessage = $"<b><color=#FFD700>MARS APPROACH SUCCESS</color></b>\n\n" +
                                $"• 발사 날짜: {launchDate:yyyy-MM-dd}\n" +
                                $"• 접근 확인 날짜: {currentCalendarDate:yyyy-MM-dd}\n" +
                                $"• 총 비행 기간: {elapsedSimulatedDays:F1} 일\n" +
                                $"• 화성과의 거리: {FormatUnitAndKilometerDistance(distanceToMars)}\n" +
                                $"• 근접 판정 반경: {FormatUnitAndKilometerDistance(effectiveArrivalThreshold)}\n\n" +
                                $"<color=white>화성 근접 영역 진입을 확인했습니다.</color>";

        if (successPanelText != null)
        {
            successPanelText.text = successMessage;
        }
        else if (telemetryText != null)
        {
            telemetryText.text = successMessage;
        }

        Debug.Log(
            $"[SpaceFlightManager] Mars approach confirmed. " +
            $"Distance: {FormatUnitAndKilometerDistance(distanceToMars)}, " +
            $"Threshold: {FormatUnitAndKilometerDistance(effectiveArrivalThreshold)}"
        );
    }

    private float GetEffectiveArrivalThreshold()
    {
        float marsRadius = GetBodyArrivalRadius(marsOrbit != null ? marsOrbit.transform : null);
        float rocketRadius = GetBodyArrivalRadius(rocketRigidbody != null ? rocketRigidbody.transform : null);
        float contactThreshold = marsRadius + rocketRadius + Mathf.Max(0f, arrivalContactPadding);
        return Mathf.Max(arrivalThreshold, contactThreshold);
    }

    private float GetCurrentOrbitDistance(DeterministicOrbit orbit, float fallbackRadius)
    {
        if (orbit == null || sun == null)
            return Mathf.Max(0.001f, fallbackRadius);

        Vector3 offset = orbit.transform.position - sun.position;
        offset.y = 0f;

        if (offset.sqrMagnitude > 0.001f)
            return offset.magnitude;

        return Mathf.Max(0.001f, fallbackRadius);
    }

    private float GetMarsTransferTargetRadius(float earthRadius)
    {
        float baseRadius = Mathf.Max(earthRadius + 1f, marsOrbit.orbitalRadius);

        if (!useEllipticalTransferCorrection || marsOrbit == null)
            return baseRadius;

        float marsApoapsisRadius = marsOrbit.orbitalRadius * (1f + Mathf.Max(0f, marsOrbit.eccentricity));
        float correctedRadius = Mathf.Lerp(baseRadius, marsApoapsisRadius, marsApoapsisTargetBias);
        return Mathf.Max(earthRadius + 1f, correctedRadius);
    }

    private void ApplyMarsApproachGuidance()
    {
        if (!enableMarsApproachGuidance || marsOrbit == null || rocketRigidbody == null)
            return;

        Vector3 toMars = marsOrbit.transform.position - rocketRigidbody.transform.position;
        toMars.y = 0f;

        float distanceToMars = toMars.magnitude;
        float effectiveArrivalThreshold = GetEffectiveArrivalThreshold();
        float guidanceStartDistance = Mathf.Max(marsApproachGuidanceStartDistance, effectiveArrivalThreshold * 4f);

        if (distanceToMars <= effectiveArrivalThreshold || distanceToMars > guidanceStartDistance)
            return;

        Vector3 directionToMars = toMars.normalized;
        Vector3 marsVelocity = marsOrbit.GetOrbitalVelocityVector();
        marsVelocity.y = 0f;

        Vector3 rocketVelocity = rocketRigidbody.linearVelocity;
        rocketVelocity.y = 0f;

        Vector3 desiredVelocity = marsVelocity + directionToMars * marsApproachClosingSpeed;
        Vector3 velocityCorrection = desiredVelocity - rocketVelocity;

        float guidanceBlend = 1f - Mathf.Clamp01((distanceToMars - effectiveArrivalThreshold) / (guidanceStartDistance - effectiveArrivalThreshold));
        float maxAcceleration = marsApproachGuidanceAcceleration * Mathf.Lerp(0.25f, 1f, guidanceBlend);
        Vector3 acceleration = Vector3.ClampMagnitude(velocityCorrection, maxAcceleration);

        rocketRigidbody.AddForce(acceleration, ForceMode.Acceleration);
    }

    private float GetClosestApproachDistanceSinceLastFrame(Vector3 rocketPosition, Vector3 marsPosition)
    {
        if (!hasPreviousApproachSample)
            return Vector3.Distance(rocketPosition, marsPosition);

        float closestDistance = float.MaxValue;

        for (int i = 0; i <= ClosestApproachSubSamples; i++)
        {
            float t = i / (float)ClosestApproachSubSamples;
            Vector3 sampledRocketPosition = Vector3.Lerp(previousRocketPosition, rocketPosition, t);
            Vector3 sampledMarsPosition = Vector3.Lerp(previousMarsPosition, marsPosition, t);
            float sampledDistance = Vector3.Distance(sampledRocketPosition, sampledMarsPosition);
            closestDistance = Mathf.Min(closestDistance, sampledDistance);
        }

        return closestDistance;
    }

    private void RememberApproachSample(Vector3 rocketPosition, Vector3 marsPosition)
    {
        previousRocketPosition = rocketPosition;
        previousMarsPosition = marsPosition;
        hasPreviousApproachSample = true;
    }

    private string FormatUnitAndKilometerDistance(float distanceUnits)
    {
        return $"{distanceUnits:F3} Unit (약 {FormatKilometers(distanceUnits)})";
    }

    private string FormatKilometers(float distanceUnits)
    {
        float kilometers = distanceUnits * KilometersPerUnityUnit;
        float roundedKilometers = Mathf.Round(kilometers / 1000f) * 1000f;
        return $"{roundedKilometers:N0} km";
    }

    private float GetBodyArrivalRadius(Transform body)
    {
        if (body == null)
            return 0f;

        float radius = 0f;

        Collider bodyCollider = GetPrimaryArrivalCollider(body);
        if (bodyCollider != null)
        {
            radius = Mathf.Max(radius, GetHorizontalBoundsRadius(body.position, bodyCollider.bounds));
        }

        Renderer bodyRenderer = body.GetComponent<Renderer>();
        if (bodyRenderer != null && bodyRenderer.enabled)
        {
            radius = Mathf.Max(radius, GetHorizontalBoundsRadius(body.position, bodyRenderer.bounds));
        }

        if (radius > 0f)
            return radius;

        Vector3 scale = body.lossyScale;
        return Mathf.Max(scale.x, scale.z) * 0.5f;
    }

    private Collider GetPrimaryArrivalCollider(Transform body)
    {
        if (body == null)
            return null;

        Collider[] colliders = body.GetComponents<Collider>();
        foreach (Collider bodyCollider in colliders)
        {
            if (bodyCollider != null && bodyCollider.enabled && !bodyCollider.isTrigger)
            {
                return bodyCollider;
            }
        }

        return null;
    }

    private float GetHorizontalBoundsRadius(Vector3 center, Bounds bounds)
    {
        Vector3 flatOffset = new Vector3(bounds.center.x - center.x, 0f, bounds.center.z - center.z);
        return flatOffset.magnitude + Mathf.Max(bounds.extents.x, bounds.extents.z);
    }

    private float GetBodyClearanceDistance(Transform body, float padding)
    {
        if (body == null)
            return padding;

        Collider bodyCollider = body.GetComponent<Collider>();
        if (bodyCollider != null)
        {
            Vector3 extents = bodyCollider.bounds.extents;
            return Mathf.Max(extents.x, extents.z) + padding;
        }

        Renderer bodyRenderer = body.GetComponent<Renderer>();
        if (bodyRenderer != null)
        {
            Vector3 extents = bodyRenderer.bounds.extents;
            return Mathf.Max(extents.x, extents.z) + padding;
        }

        Vector3 scale = body.lossyScale;
        return Mathf.Max(scale.x, scale.z) * 0.5f + padding;
    }
}
