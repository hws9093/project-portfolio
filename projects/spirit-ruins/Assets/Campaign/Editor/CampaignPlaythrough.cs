using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SpiritRuins.Campaign.Editor
{
    public static class CampaignPlaythrough
    {
        public static void Run()
        {
            CampaignSceneBuilder.Build();
            ReplayPreparedScenes();
        }

        public static void ReplayPreparedScenes()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/TitleScreen.unity");
            EditorApplication.EnterPlaymode();
        }
    }
}
