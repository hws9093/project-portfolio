using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Claw.EditorTools
{
    /// <summary>
    /// Play를 누르면 Game 뷰의 VSync를 켠다. 에디터는 기본적으로 프레임 제한 없이 돌아
    /// 화면 주사율과 어긋난 프레임이 섞이면서 카메라 회전이 끊겨 보인다.
    /// (Game 뷰 상단 메뉴의 VSync 토글과 같은 설정. 공개 API가 없어 내부 속성을 쓴다.)
    /// </summary>
    [InitializeOnLoad]
    static class GameViewVSync
    {
        static GameViewVSync()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && !Application.isBatchMode) Enable();
            };
        }

        static void Enable()
        {
            var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            var property = type?.GetProperty("vSyncEnabled", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property == null || !property.CanWrite)
            {
                Debug.Log("[Claw] Game 뷰 VSync를 자동으로 켜지 못했습니다. Game 뷰 상단 메뉴에서 VSync를 직접 켜 주세요.");
                return;
            }
            foreach (var view in Resources.FindObjectsOfTypeAll(type))
                property.SetValue(view, true);
        }
    }
}
