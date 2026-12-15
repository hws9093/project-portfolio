using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace SpiritRuins.Campaign.Editor
{
    public static class CampaignPlayerBuild
    {
        public static void Build() => BuildPlayer(false);

        public static void BuildVerificationPlayer() => BuildPlayer(true);

        private static void BuildPlayer(bool verification)
        {
            CampaignSceneBuilder.Build();
            string qaFolder=Array.IndexOf(Environment.GetCommandLineArgs(),"-presentationAudit")>=0?"StoryCampaign":"SpecAudit";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = Path.GetFullPath(verification ? $"Builds/Playtest/{qaFolder}/Player/SpiritRuins.exe" : "Builds/Windows/SpiritRuins.exe"),
                target = BuildTarget.StandaloneWindows64,
                extraScriptingDefines = verification ? new[] { "CAMPAIGN_PLAYER_QA" } : Array.Empty<string>(),
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException(report.summary.result.ToString());
        }
    }
}
