#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using System.Diagnostics;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace SpiritRuins.Campaign
{
    // Explicit rendering keeps this benchmark independent of window focus and Desktop Present.
    [DefaultExecutionOrder(10000)]
    internal sealed class CampaignFrameAudit : MonoBehaviour
    {
        private readonly double[][] samples = { new double[300], new double[300] };
        private readonly List<double>[] fullRun = { new List<double>(4096), new List<double>(4096) };
        private readonly int[] counts = new int[2];
        private CampaignStage stage;
        private CampaignBoss boss;
        private RenderTexture target;
        private long previous;
        private int previousPhase = -1, warmup;

        private bool passed = true;
        internal bool Complete => passed && counts[0] == samples[0].Length && counts[1] == samples[1].Length;

        private void Awake()
        {
            Application.targetFrameRate = -1;
            SceneManager.sceneLoaded += OnScene;
            target = new RenderTexture(1920, 1080, 24);
            target.Create();
            Debug.Log("FRAME AUDIT device=" + SystemInfo.graphicsDeviceName + " cpu=" + SystemInfo.processorType);
        }

        private void OnScene(Scene scene, LoadSceneMode mode)
        {
            stage = FindObjectOfType<CampaignStage>();
            boss = stage ? stage.GetComponentInChildren<CampaignBoss>() : null;
            previousPhase = -1;
        }

        private void LateUpdate()
        {
            if (!stage || stage.chapter != 7 || Time.timeScale == 0 || stage.Record.ending)
            {
                previousPhase = -1;
                return;
            }
            int phase = boss && boss.ShowGuardHud ? 1 : 0;
            var camera = stage.follow;
            var canvas = stage.status.canvas;
            if (camera.targetTexture != target)
            {
                camera.enabled = false;
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1;
                canvas.sortingOrder = 1000;
            }
            if (previousPhase != phase) warmup = 30;
            previousPhase = phase;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var request = AsyncGPUReadback.Request(target, 0, 0, 1, 0, 1, 0, 1);
            request.WaitForCompletion();
            if (request.hasError) throw new InvalidOperationException("1080p GPU readback failed");
            long now = Stopwatch.GetTimestamp();
            if (warmup > 0) warmup--;
            else
            {
                double[] times = samples[phase];
                double ms = (now - previous) * 1000.0 / Stopwatch.Frequency;
                fullRun[phase].Add(ms);
                if (counts[phase] < times.Length && ++counts[phase] == times.Length)
                {
                    fullRun[phase].CopyTo(0, times, 0, times.Length);
                    Report("FRAME AUDIT", phase, times);
                }
            }
            previous = now;
        }

        internal void ReportRun()
        {
            for (int phase = 0; phase < 2; phase++)
                if (fullRun[phase].Count > 0) passed &= Report("FRAME FULL", phase, fullRun[phase].ToArray());
        }

        private static bool Report(string label, int phase, double[] times)
        {
            Array.Sort(times);
            int worst = Mathf.CeilToInt(times.Length * .01f);
            double total = 0, tail = 0;
            for (int i = 0; i < times.Length; i++)
            {
                total += times[i];
                if (i >= times.Length - worst) tail += times[i];
            }
            double mean = 1000 * times.Length / total, low = 1000 * worst / tail;
            Debug.Log($"{label} phase={(phase == 0 ? "field" : "boss")} samples={times.Length} meanFPS={mean:F1} low1FPS={low:F1} p99ms={times[times.Length - worst - 1]:F2}");
            return mean >= 60 && (phase != 1 || low >= 50);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnScene;
            if (target) { target.Release(); Destroy(target); }
        }
    }
}
#endif
