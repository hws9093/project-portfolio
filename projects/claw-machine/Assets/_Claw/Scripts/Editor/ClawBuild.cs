using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Claw.EditorTools
{
    public static class ClawBuild
    {
        public static void BuildWindowsPlayerBatch() => BuildWindows("Builds/Windows", BuildOptions.None);

        public static void BuildWindowsDevPlayerBatch() => BuildWindows("Builds/WindowsDev", BuildOptions.Development);

        [MenuItem("Claw/10. 성능 측정용 Windows 빌드")]
        public static void BuildWindowsPerfPlayerBatch() => BuildPerformancePlayer("Builds/WindowsPerf", BuildOptions.None);

        public static void BuildWindowsPerfDevPlayerBatch() =>
            BuildPerformancePlayer("Builds/WindowsPerfDev", BuildOptions.Development);

        static void BuildPerformancePlayer(string directory, BuildOptions options)
        {
            bool originalTiming = PlayerSettings.enableFrameTimingStats;
            try
            {
                PlayerSettings.enableFrameTimingStats = true;
                BuildWindows(directory, options, new[] { "CLAW_STAGE2_PERF" });
            }
            finally
            {
                PlayerSettings.enableFrameTimingStats = originalTiming;
            }
        }

        static void BuildWindows(string directory, BuildOptions options, string[] buildDefines = null)
        {
            var gameScenes = new[] { ClawSceneBuilder.BootPath, ClawSceneBuilder.ProloguePath, ClawSceneBuilder.ShopPath };
            var scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled && gameScenes.Contains(scene.path))
                .Select(scene => scene.path).ToArray();
            if (!scenes.SequenceEqual(gameScenes) || scenes.Any(scene => !File.Exists(scene)))
                throw new InvalidOperationException("빌드 설정에서 Boot, Prologue, Shop 씬을 이 순서로 켜고 생성하세요.");

            Directory.CreateDirectory(directory);
            var output = Path.Combine(directory, "뽑기.exe");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = options,
                extraScriptingDefines = buildDefines ?? Array.Empty<string>()
            });
            if (report.summary.result != BuildResult.Succeeded || !File.Exists(output))
                throw new InvalidOperationException($"Windows Player 빌드 실패 ({report.summary.result}, 오류 {report.summary.totalErrors}개).");

            Debug.Log($"[ClawBuild] {options}: {Path.GetFullPath(output)}");
        }
    }
}
