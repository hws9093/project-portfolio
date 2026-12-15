using UnityEngine;
using System;
using TMPro;

public class AcademicSpaceTimeManager : MonoBehaviour
{
    public static AcademicSpaceTimeManager Instance;

    [Header("--- 시간 배속 상태 ---")]
    public float fastForwardSpeed = 15f; // 발사 창을 찾을 때의 초고속 워프 (1초 = 15일)
    public float launchSpeed = 5f;        // 발사 후 순항 배속 (사용자 요청: 5배속)

    [Header("--- UI 연동 ---")]
    public TextMeshProUGUI telemetryText;

    private DateTime currentCalendarDate;
    private float elapsedSimulatedDays = 0f;
    private bool isLaunchWindowReached = false;
    private bool isLaunched = false;

    [HideInInspector] public float currentPhaseAngle = 0f;
    public DeterministicOrbit earthOrbit;
    public DeterministicOrbit marsOrbit;

    void Awake()
    {
        if (Instance == null) Instance = this;
        // 현실의 2026년 6월 9일로 기준시 정밀 세팅
        currentCalendarDate = new DateTime(2026, 6, 9);
    }

    void Start()
    {
        // 최적 기하학적 정렬 상태를 찾을 때까지 타임워프 가동
        Time.timeScale = fastForwardSpeed;
    }

    void Update()
    {
        // 실시간 행성 위상각 측정 (Mars 각도 - Earth 각도)
        if (earthOrbit != null && marsOrbit != null)
        {
            currentPhaseAngle = marsOrbit.GetCurrentAngle() - earthOrbit.GetCurrentAngle();
            if (currentPhaseAngle < 0) currentPhaseAngle += 360f;
        }

        // [정밀 자동 제어] 호만 전이 최적 창인 44.3도 이하로 떨어지는 순간 타임워프 즉시 중단 및 대기
        if (!isLaunchWindowReached && !isLaunched)
        {
            if (currentPhaseAngle <= 44.35f)
            {
                isLaunchWindowReached = true;
                Time.timeScale = 1f; // 관측 및 수동 발사를 위해 정상 배속(1배속)으로 즉시 강제 전환
            }
        }

        // 시뮬레이션 달력 일수 누적 계산
        if (Time.timeScale > 0)
        {
            float daysPassedThisFrame = Time.deltaTime;
            elapsedSimulatedDays += daysPassedThisFrame;
            currentCalendarDate = currentCalendarDate.AddDays(daysPassedThisFrame);
        }

        // 대학 실습용 학술 텔레메트리 HUD UI 출력
        if (telemetryText != null)
        {
            string windowStatus = isLaunchWindowReached ? "<color=green><b>★ LAUNCH WINDOW OPEN (READY) ★</b></color>" : "<color=red>ALIGNING ORBITS...</color>";
            telemetryText.text = $"<b>[대학 학술용 천도역학 시뮬레이터]</b>\n" +
                                 $"--------------------------------------------------\n" +
                                 $"• 현재 우주 날짜: <color=#4DA3FF>{currentCalendarDate:yyyy-MM-dd}</color>\n" +
                                 $"• 경과 시뮬레이션 기간: {elapsedSimulatedDays:F1} 일\n" +
                                 $"• <b>지구-화성 위상각 (Phase Angle): {currentPhaseAngle:F2}°</b> (목표: 44.3°)\n" +
                                 $"• 현재 시공간 배속: {Time.timeScale:F1}x 배속\n" +
                                 $"• 윈도우 상태: {windowStatus}\n" +
                                 $"--------------------------------------------------\n" +
                                 $"<color=yellow>[조작] 발사 창이 열렸을 때 스페이스바(Space)를 누르면 정밀 유도 사출됩니다.</color>";
        }

        // 발사 키 입력
        if (isLaunchWindowReached && !isLaunched && Input.GetKeyDown(KeyCode.Space))
        {
            ExecuteScientificLaunch();
        }
    }

    void ExecuteScientificLaunch()
    {
        isLaunched = true;

        AcademicHohmannRocket rocket = FindFirstObjectByType<AcademicHohmannRocket>();
        if (rocket != null)
        {
            // 지구의 공전 속도 벡터와 위치를 넘겨주어 순행 호만 가속 실행
            rocket.InitiateHohmannTransfer(earthOrbit.GetOrbitalVelocityVector(), earthOrbit.transform.position);
        }

        // [요청 사항] 발사 성공 즉시 우주 공간을 5배속으로 순항 가속
        Time.timeScale = launchSpeed;
    }
}
