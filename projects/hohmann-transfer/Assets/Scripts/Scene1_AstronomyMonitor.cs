using UnityEngine;

public class Scene1_AstronomyMonitor : MonoBehaviour
{
    // 메인 연산이 EarthSceneController로 완전히 이양되었습니다.
    // 기존에 이 스크립트가 붙어있던 오브젝트는 그대로 두시면 됩니다!

    private EarthSceneController earthController;

    void Start()
    {
        earthController = FindFirstObjectByType<EarthSceneController>();
    }

    void Update()
    {
        // 입력 보조 인터페이스 역할만 수행 (혹시 모를 스페이스바 누락 방지용)
        if (earthController == null) return;
    }
}