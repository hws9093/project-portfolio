using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using TMPro;

public class EarthSceneController : MonoBehaviour
{
    [Header("--- 워프 속도 설정 ---")]
    [Tooltip("발사 창을 기다릴 때의 초고속 워프 배속입니다. (숫자가 높을수록 위상각이 빨리 줄어듦)")]
    public float fastForwardSpeed = 60f;

    public TextMeshProUGUI telemetryText;
    public DeterministicOrbit earthOrbit;
    public DeterministicOrbit marsOrbit;

    // 다른 스크립트(Orbit)에서 현재 배속이 얼마인지 실시간으로 읽어갈 수 있도록 static으로 공유
    public static float CurrentSpeedMultiplier = 1f;

    private DateTime currentCalendarDate;
    private float elapsedSimulatedDays = 0f;
    private bool isLaunchWindowOpen = false;
    private bool isLaunched = false;
    private static readonly Color EarthTelemetryColor = new Color(0.02f, 0.02f, 0.02f, 1f);

    void Awake()
    {
        Time.timeScale = 1f;
        currentCalendarDate = new DateTime(2026, 6, 10); // 6월 10일 (위상각 약 108도 시점)
        CurrentSpeedMultiplier = fastForwardSpeed;

        if (telemetryText != null)
        {
            telemetryText.color = EarthTelemetryColor;
        }
    }

    void Update()
    {
        if (earthOrbit == null || marsOrbit == null) return;

        // 실제 수치 기반 위상각 계산 (Mars - Earth)
        float currentPhaseAngle = marsOrbit.GetCurrentAngle() - earthOrbit.GetCurrentAngle();
        if (currentPhaseAngle < 0) currentPhaseAngle += 360f;

        // [고증] 호만 전이 최적각 44.3도 진입 감지
        if (!isLaunchWindowOpen && currentPhaseAngle <= 44.35f)
        {
            isLaunchWindowOpen = true;
        }

        // 발사 전까지만 날짜와 시간이 흐름
        if (!isLaunched)
        {
            // 발사 창 오픈 전에는 초고속 워프, 오픈 후에는 1배속
            float currentMultiplier = isLaunchWindowOpen ? 1f : fastForwardSpeed;
            CurrentSpeedMultiplier = currentMultiplier; // 정적 변수에 실시간 대입

            float daysPassed = Time.deltaTime * currentMultiplier;
            elapsedSimulatedDays += daysPassed;
            currentCalendarDate = currentCalendarDate.AddDays(daysPassed);
        }
        else
        {
            CurrentSpeedMultiplier = 0f; // 발사되면 행성 정지
        }

        // UI 업데이트
        if (telemetryText != null)
        {
            telemetryText.color = EarthTelemetryColor;

            string status = "";
            if (isLaunched) status = "<color=yellow><b>[LAUNCH] 대기권 돌파 중... 우주 제어권 이양 대기</b></color>";
            else status = isLaunchWindowOpen ? "<color=green><b>[발사 창 오픈] SPACEBAR를 눌러 사출!</b></color>" : "<color=yellow>최적 위상각 계산 중...</color>";

            float displayScale = isLaunched ? 0f : (isLaunchWindowOpen ? 1f : fastForwardSpeed);

            telemetryText.text = $"<color=#111111><b>[MISSION CONTROL: EARTH ORBIT]</b></color>\n" +
                                 $"<color=#111111>• 관측 우주 날짜: {currentCalendarDate:yyyy-MM-dd}</color>\n" +
                                 $"<color=#111111>• 행성 위상각: {currentPhaseAngle:F2}° (목표: 44.3°)</color>\n" +
                                 $"<color=#111111>• 배속 상태: {displayScale:F1}x</color>\n" +
                                 $"<color=#111111>-----------------------------------------</color>\n" +
                                 $"{status}";
        }

        // 발사 명령 입력
        if (isLaunchWindowOpen && !isLaunched && Input.GetKeyDown(KeyCode.Space))
        {
            isLaunched = true;

            Real_SpinLauncher launcher = FindFirstObjectByType<Real_SpinLauncher>();
            if (launcher != null)
            {
                launcher.TriggerLaunchReady();
            }
        }
    }

    public void PackAndSaveOrbitalData()
    {
        if (earthOrbit == null || marsOrbit == null) return;

        OrbitalDataBridge.LaunchDate = currentCalendarDate;
        OrbitalDataBridge.LaunchElapsedDays = elapsedSimulatedDays;
        OrbitalDataBridge.LaunchEarthAngle = earthOrbit.GetCurrentAngle();
        OrbitalDataBridge.LaunchMarsAngle = marsOrbit.GetCurrentAngle();
        OrbitalDataBridge.IsDataInitialized = true;

        Debug.Log($"<color=green>💾 [데이터 연동] 날짜 고정 완료: {currentCalendarDate:yyyy-MM-dd}</color>");
    }
}
