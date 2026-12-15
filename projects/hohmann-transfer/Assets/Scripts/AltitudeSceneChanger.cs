using UnityEngine;
using UnityEngine.SceneManagement;
using System;

public class AltitudeSceneChanger : MonoBehaviour
{
    [Header("--- 목표 고도 (미터) ---")]
    public float targetAltitude = 6000f;

    [Header("--- 전환할 우주 씬 이름 ---")]
    public string spaceSceneName = "SpaceScene"; // 실제 유니티 우주 씬 이름과 일치해야 합니다.

    private bool isTransitioning = false;

    void Update()
    {
        // 우주선이 발사되어 Y축 고도가 3000m 이상이 되면 씬 전환 시작
        if (!isTransitioning && transform.position.y >= targetAltitude)
        {
            isTransitioning = true;
            LaunchToSpaceTransition();
        }
    }

    void LaunchToSpaceTransition()
    {
        Debug.Log($"[SYSTEM] 우주선이 고도 {targetAltitude}m에 도달했습니다! 데이터를 저장하고 씬을 전환합니다.");

        // 1. 현재 지구 씬에 배치된 지구와 화성의 공전 스크립트를 찾아옵니다.
        //성능이 훨씬 빠른 최신형 코드로 변경 (정렬 안 함 옵션 추가)
        DeterministicOrbit[] orbits = FindObjectsByType<DeterministicOrbit>(FindObjectsSortMode.None);
        float currentEarthAngle = 0f;
        float currentMarsAngle = 117.7f;

        foreach (var orbit in orbits)
        {
            if (orbit.planetType == DeterministicOrbit.PlanetType.Earth)
            {
                currentEarthAngle = orbit.GetCurrentAngle();
            }
            else if (orbit.planetType == DeterministicOrbit.PlanetType.Mars)
            {
                currentMarsAngle = orbit.GetCurrentAngle();
            }
        }

        // 2. [가장 중요] 3000m를 찍은 바로 '그 순간'의 행성 각도와 발사 날짜를 브릿지에 저장합니다.
        // 기존에 버튼을 눌러서 저장하던 로직을 고도 판정 순간으로 옮겨온 것입니다.
        DateTime calculatedLaunchDate = DateTime.Now;
        OrbitalDataBridge.InitializeData(calculatedLaunchDate, currentEarthAngle, currentMarsAngle);

        // 3. 우주 씬 가동
        SceneManager.LoadScene(spaceSceneName);
    }
}