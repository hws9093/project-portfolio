using System;

public static class OrbitalDataBridge
{
    // 데이터가 한 번이라도 저장되었는지 확인하는 변수
    public static bool IsDataInitialized = false;

    // 저장할 발사 날짜와 행성들의 각도 데이터
    public static DateTime LaunchDate;
    public static float LaunchEarthAngle;
    public static float LaunchMarsAngle;

    // ★ [오류 해결] EarthSceneController에서 찾고 있던 경과 일수 변수를 추가합니다.
    public static float LaunchElapsedDays = 0f;

    // 인자값 끝에 '= 0f'를 붙여서, AltitudeSceneChanger처럼 이 값을 안 보내도 에러가 안 나게 만듭니다.
    public static void InitializeData(DateTime date, float earthAngle, float marsAngle, float elapsedDays = 0f)
    {
        LaunchDate = date;
        LaunchEarthAngle = earthAngle;
        LaunchMarsAngle = marsAngle;
        LaunchElapsedDays = elapsedDays;
        IsDataInitialized = true;
    }
}