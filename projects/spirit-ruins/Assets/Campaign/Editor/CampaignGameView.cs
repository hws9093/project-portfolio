using UnityEditor;
using UnityEngine;

namespace SpiritRuins.Campaign.Editor
{
    internal static class CampaignGameView
    {
        [InitializeOnLoadMethod]
        private static void ConfigurePlayPreview()
        {
            if (Application.isBatchMode && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-titleEntryProof") < 0) return;
            // Entering Play from an open chapter should follow the same entry point as the player build.
            UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene =
                AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/TitleScreen.unity");
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += HideGameViewGizmos;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode)
                    EditorApplication.delayCall += HideGameViewGizmos;
            };
        }

        private static void HideGameViewGizmos()
        {
            foreach (var window in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                if (window.GetType().FullName != "UnityEditor.GameView") continue;
                using var settings = new SerializedObject(window);
                // Unity 2022 stores the toolbar toggle and the drawing flag separately.
                var toolbar = settings.FindProperty("m_Gizmos");
                var drawing = settings.FindProperty("m_ShowGizmos");
                if (toolbar != null) toolbar.boolValue = false;
                if (drawing != null) drawing.boolValue = false;
                if (settings.ApplyModifiedPropertiesWithoutUndo()) window.Repaint();
            }
        }
    }
}
