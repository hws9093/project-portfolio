using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// 시각 효과 전담 매니저.
/// 1. 장애 유형별 시야 제한 (시각장애)
/// 2. 화재 진행에 따른 비네트 점진적 증가
/// 3. 맵 전체 라이팅 점진적 어둡게
/// </summary>
public class VisionEffectManager : MonoBehaviour
{
    public static VisionEffectManager Instance { get; private set; }

    // ─── Inspector 연결 ──────────────────────────────────────
    [Header("URP Volume")]
    [SerializeField] private Volume globalVolume;

    [Header("UI 마스크 (시각장애용)")]
    [SerializeField] private Image vignetteMaskImage;

    [Header("화재 비네트 설정")]
    [SerializeField] private float fireVignetteMax = 0.65f;  // 최대 비네트 강도
    [SerializeField] private float fireVignetteSpeed = 0.5f;   // 증가 속도
    [SerializeField] private Color fireVignetteColor = new Color(0.15f, 0.05f, 0f); // 어두운 주황

    [Header("화재 라이팅 설정")]
    [SerializeField] private Light directionalLight;               // 씬 Directional Light
    [SerializeField] private float lightMinIntensity = 0.05f;  // 최소 밝기
    [SerializeField] private float lightDimSpeed = 0.3f;   // 어두워지는 속도
    [SerializeField] private float ambientMinIntensity = 0.0f;   // 최소 환경광

    [Header("근접 강조 (시각장애)")]
    [SerializeField] private float nearHighlightDistance = 3.5f;
    [SerializeField] private LayerMask highlightLayer;
    [SerializeField] private Color highlightColor = Color.yellow;

    // ─── URP 컴포넌트 캐시 ───────────────────────────────────
    private Vignette vignette;
    private DepthOfField dof;

    // ─── 장애 시야 설정 ──────────────────────────────────────
    private bool isVisualImpaired = false;
    private float baseVisionRadius = 1.0f;
    private float smokeVisionPenalty = 0f;
    private float blurIntensity = 0f;

    // ─── 화재 비네트 상태 ─────────────────────────────────────
    private bool isFireActive = false;
    private float currentFireVignette = 0f;
    private float targetFireVignette = 0f;

    // ─── 라이팅 원본값 ───────────────────────────────────────
    private float originalLightIntensity;
    private float originalAmbientIntensity;

    // ─── 근접 강조 캐시 ──────────────────────────────────────
    private Renderer lastHighlighted;
    private Camera playerCam;

    // ════════════════════════════════════════════════════════
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        playerCam = Camera.main;

        if (globalVolume != null)
        {
            globalVolume.profile.TryGet(out vignette);
            globalVolume.profile.TryGet(out dof);
        }

        // 라이팅 원본값 저장
        if (directionalLight != null)
            originalLightIntensity = directionalLight.intensity;
        originalAmbientIntensity = RenderSettings.ambientIntensity;

        ResetAllEffects();
    }

    private void Update()
    {
        if (isVisualImpaired) UpdateNearHighlight();
        if (isFireActive) UpdateFireEffects();
    }

    // ════════════════════════════════════════════════════════
    // 외부 공개 API
    // ════════════════════════════════════════════════════════

    /// <summary>PlayerManager.ApplyDisabilityPreset() 에서 호출</summary>
    public void ApplyVisionSettings(float visionRangeMultiplier, float blur)
    {
        isVisualImpaired = visionRangeMultiplier < 1f || blur > 0f;
        baseVisionRadius = visionRangeMultiplier;
        blurIntensity = blur;
        smokeVisionPenalty = 0f;

        ApplyDisabilityVignette(baseVisionRadius);
        ApplyBlur(blurIntensity);
    }

    /// <summary>ZoneManager가 연기 농도(0~1) 전달</summary>
    public void SetSmokeLevel(float smokeFraction)
    {
        if (!isVisualImpaired) return;
        smokeVisionPenalty = smokeFraction * 0.15f;
        float effective = Mathf.Max(0.1f, baseVisionRadius - smokeVisionPenalty);
        ApplyDisabilityVignette(effective);
    }

    /// <summary>FireManager에서 화재 시작 시 호출</summary>
    public void StartFireEffect()
    {
        isFireActive = true;
        targetFireVignette = fireVignetteMax;
    }

    /// <summary>게임 종료/재시작 시 모든 효과 초기화</summary>
    public void ResetAllEffects()
    {
        isFireActive = false;
        currentFireVignette = 0f;
        targetFireVignette = 0f;
        isVisualImpaired = false;

        // 비네트 끄기
        if (vignette != null)
        {
            vignette.active = false;
            vignette.intensity.value = 0f;
        }

        // 블러 끄기
        if (dof != null) dof.active = false;

        // UI 마스크 끄기
        if (vignetteMaskImage != null)
        {
            Color c = vignetteMaskImage.color;
            c.a = 0f;
            vignetteMaskImage.color = c;
        }

        // 라이팅 복원
        if (directionalLight != null)
            directionalLight.intensity = originalLightIntensity;
        RenderSettings.ambientIntensity = originalAmbientIntensity;

        // 근접 강조 초기화
        if (lastHighlighted != null)
        {
            lastHighlighted.material.DisableKeyword("_EMISSION");
            lastHighlighted = null;
        }
    }

    // ════════════════════════════════════════════════════════
    // 화재 비네트 + 라이팅 Update
    // ════════════════════════════════════════════════════════

    private void UpdateFireEffects()
    {
        // 비네트 서서히 증가
        currentFireVignette = Mathf.MoveTowards(
            currentFireVignette,
            targetFireVignette,
            fireVignetteSpeed * Time.deltaTime
        );

        // 장애 비네트와 화재 비네트 중 큰 값 사용
        float disabilityVignette = isVisualImpaired
            ? Mathf.Lerp(0.65f, 0.2f, baseVisionRadius - smokeVisionPenalty)
            : 0f;

        float finalVignette = Mathf.Max(currentFireVignette, disabilityVignette);

        if (vignette != null)
        {
            vignette.active = finalVignette > 0.01f;
            vignette.intensity.value = finalVignette;
            vignette.color.value = fireVignetteColor;
            vignette.smoothness.value = 0.5f;
        }

        // 라이팅 서서히 어둡게
        float lightProgress = currentFireVignette / Mathf.Max(0.01f, fireVignetteMax);

        if (directionalLight != null)
        {
            directionalLight.intensity = Mathf.Lerp(
                originalLightIntensity,
                lightMinIntensity,
                lightProgress * lightDimSpeed
            );
        }

        RenderSettings.ambientIntensity = Mathf.Lerp(
            originalAmbientIntensity,
            ambientMinIntensity,
            lightProgress * lightDimSpeed
        );
    }

    // ════════════════════════════════════════════════════════
    // 장애 전용 효과
    // ════════════════════════════════════════════════════════

    private void ApplyDisabilityVignette(float radius)
    {
        if (vignetteMaskImage != null)
        {
            Color c = vignetteMaskImage.color;
            c.a = Mathf.Clamp01(1f - radius);
            vignetteMaskImage.color = c;
        }
    }

    private void ApplyBlur(float intensity)
    {
        if (dof == null) return;
        dof.active = intensity > 0f;
        if (!dof.active) return;

        dof.mode.value = DepthOfFieldMode.Bokeh;
        dof.focusDistance.value = Mathf.Lerp(10f, 1.5f, intensity);
        dof.focalLength.value = Mathf.Lerp(20f, 70f, intensity);
        dof.aperture.value = Mathf.Lerp(0.1f, 16f, intensity);
    }

    private void UpdateNearHighlight()
    {
        if (lastHighlighted != null)
        {
            lastHighlighted.material.DisableKeyword("_EMISSION");
            lastHighlighted = null;
        }

        if (playerCam == null) return;
        Ray ray = new Ray(playerCam.transform.position, playerCam.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, nearHighlightDistance, highlightLayer))
        {
            Renderer r = hit.collider.GetComponent<Renderer>();
            if (r != null)
            {
                r.material.EnableKeyword("_EMISSION");
                r.material.SetColor("_EmissionColor", highlightColor * 1.5f);
                lastHighlighted = r;
            }
        }
    }
}
