#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace SpiritRuins.Campaign
{
    // The runner chooses repeatable starting positions. The driver sees only the
    // current camera rectangle and never receives a route, checkpoint, or fixture index.
    [DefaultExecutionOrder(-905)]
    internal sealed class CampaignFirstSight : MonoBehaviour
    {
        private readonly HashSet<string> seen = new HashSet<string>();
        private readonly Collider2D[] visible = new Collider2D[256];
        private StreamWriter report;
        private CampaignStage stage;
        private int chapter, trial = -1, frame, direction, presses, deaths, watchdog;
        private int hold, cool, lookingFrames;
        private bool pendingBank;
        private int bankInputAt;
        private float bankRange;
        private bool loading, stopping;
        private float spawnX, previousX, maxProgress, runLeadSum;
        private int runFrames;
        private int terrainMask;
        private string root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-firstSight") < 0) return;
            CampaignInput.Replay = true;
            Time.captureDeltaTime = .02f;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            var runner = new GameObject("Viewport only field trial");
            DontDestroyOnLoad(runner);
            runner.AddComponent<CampaignFirstSight>();
        }

        private void Start()
        {
            string pass = Array.IndexOf(Environment.GetCommandLineArgs(), "-legacyFieldCamera") >= 0 ? "before" : "after";
            root = Path.GetFullPath(Path.Combine("Builds/Playtest/FirstSight", pass));
            Directory.CreateDirectory(root);
            report = new StreamWriter(Path.Combine(root, "field-observations.csv"));
            report.WriteLine("chapter,trial,start,direction,frame,event,id,range,initial,playerX,playerY");
            terrainMask = LayerMask.GetMask("Platform");
            LoadChapter();
        }

        private void LoadChapter()
        {
            var record = new CampaignRecord { chapter = chapter, unlocked = Mathf.Clamp(chapter - 1, 0, 6),
                spiritMask = CampaignRecord.EntrySpirits(chapter) };
            record.equipped = record.NextSpirit(0, 1);
            record.Flag("intro" + chapter);
            record.Write();
            loading = true;
            trial = -1;
            Time.timeScale = 1;
            SceneManager.LoadScene(CampaignStage.Scenes[chapter]);
        }

        private void Update()
        {
            var keys = CampaignInput.Previous;
            CampaignInput.Previous = CampaignInput.Held;
            CampaignInput.Held = keys;
            keys.Clear();
            CampaignInput.AxisValue = 0;
            try { Tick(); }
            catch (Exception e) { Debug.LogError("FIRST SIGHT FAIL " + e); Finish(4); }
        }

        private void Tick()
        {
            if (++watchdog > 140000) throw new TimeoutException("chapter " + chapter + " trial " + trial);
            if (loading)
            {
                stage = FindObjectOfType<CampaignStage>();
                if (!stage || stage.chapter != chapter || !stage.Body) return;
                stage.follow.aspect = 16f / 9f;
                loading = false;
                NextTrial();
                return;
            }
            if (stage.DyingForAudit && !stopping) { deaths++; StopTrial("death"); }
            if (Time.timeScale <= 0)
            {
                if (!CampaignInput.Previous.Contains(KeyCode.Return)) CampaignInput.Held.Add(KeyCode.Return);
                return;
            }
            if (stopping)
            {
                if (!stage.SavePending && !CampaignSceneTransition.Busy) NextTrial();
                return;
            }
            if (frame >= (trial == 0 ? 260 : 110) || stage.Body.position.y < -4)
            {
                StopTrial(stage.Body.position.y < -4 ? "fall" : "end");
                return;
            }
            if (frame == 0) stage.FramePlayerAndGuardian(true);
            ReadScreen();
            frame++;
        }

        private void StopTrial(string reason)
        {
            if (trial >= 0)
            {
                Row(reason, "travel", maxProgress, false);
                if (runFrames > 0) Row("runway", "running-mean", runLeadSum / runFrames, false);
                Row("jump-inputs", "count", presses, false);
                report.Flush();
            }
            stopping = true;
        }

        private void NextTrial()
        {
            stopping = false;
            while (true)
            {
                trial++;
                direction = trial == 0 || trial % 2 == 1 ? 1 : -1;
                if (trial == 0) break; // Untouched chapter spawn; all movement is ordinary input.
                float x = 9.5f + ((trial - 1) / 2) * 8f;
                if (x > stage.length - 12)
                {
                    if (++chapter == 8)
                    {
                        Debug.Log("FIRST SIGHT PASS eight chapters sampled; deaths=" + deaths + " report=" + root);
                        Finish(0);
                    }
                    else LoadChapter();
                    return;
                }
                // Fixture placement only. No floor sample or position from this block
                // is passed to the driver, which may encounter the same edge both ways.
                var ground = Physics2D.Raycast(new Vector2(x, 16), Vector2.down, 24, terrainMask);
                if (!ground.collider || ground.collider.isTrigger || ground.normal.y < .7f) continue;
                stage.Body.position = ground.point + Vector2.up * .022f;
                stage.Body.velocity = Vector2.zero;
                stage.Motor.ResetAtCheckpoint();
                Physics2D.SyncTransforms();
                break;
            }
            spawnX = previousX = stage.Body.position.x;
            frame = presses = hold = cool = runFrames = 0;
            lookingFrames = 0;
            pendingBank = false;
            maxProgress = runLeadSum = 0;
            seen.Clear();
            stage.FramePlayerAndGuardian(true);
            Row("start", trial == 0 ? "native" : "grid", 0, true);
        }

        private void ReadScreen()
        {
            var camera = stage.follow;
            Vector2 low = camera.ViewportToWorldPoint(new Vector3(.015f,.025f,-camera.transform.position.z));
            Vector2 high = camera.ViewportToWorldPoint(new Vector3(.985f,.84f,-camera.transform.position.z));
            Vector2 foot = stage.Body.position;
            if (pendingBank && !stage.Motor.IsGrounded && stage.Body.velocity.y > 1f)
            {
                Row("gap-airborne", "landing-visible-on-input", bankRange, false);
                pendingBank = false;
            }
            if (frame - bankInputAt > 6) pendingBank = false;
            float lead = direction > 0 ? high.x - foot.x : foot.x - low.x;
            bool running = direction * stage.Body.velocity.x > 3f;
            if (running)
            {
                runLeadSum += lead;
                runFrames++;
            }
            maxProgress = Mathf.Max(maxProgress, direction * (foot.x - spawnX));
            CampaignInput.AxisValue = direction;
            bool jump = false, attack = false;
            int count = Physics2D.OverlapAreaNonAlloc(low, high, visible);
            if (count == visible.Length) throw new InvalidOperationException("Visible collider buffer saturated");
            for (int i = 0; i < count; i++)
            {
                var c = visible[i];
                bool enemy = c.GetComponent<CampaignEnemy>();
                if (!enemy && !c.GetComponent<CampaignSpikes>()) continue;
                var bounds = c.bounds;
                Vector2 center = bounds.center;
                if (center.x < low.x || center.x > high.x || center.y < low.y || center.y > high.y) continue;
                bool drawn = false;
                foreach (var r in c.GetComponentsInChildren<SpriteRenderer>())
                    if (r.enabled && r.sprite && r.color.a >= .25f && r.bounds.Intersects(bounds)) { drawn = true; break; }
                if (!drawn) continue;
                float ahead = direction * (center.x - foot.x);
                if (ahead < -.15f) continue;
                string kind = enemy ? "enemy" : "spike";
                if (seen.Add(kind + c.GetInstanceID()))
                    Row(kind, Mathf.RoundToInt(center.x).ToString(), ahead, frame == 0);
                if (Mathf.Abs(center.y - foot.y) > 2.1f) continue;
                if (ahead > .2f && ahead < (enemy ? 2f : 1.75f)) jump = true;
                if (enemy && ahead < 3.1f) attack = true;
            }
            // Probe only HUD-safe visible columns ahead, starting at the hero's
            // visible feet. An empty column following supported ground is a gap lip.
            float rayY = Mathf.Clamp(foot.y + 1.05f, low.y, high.y);
            bool prevGround = false, committedLip = false, nearBankSeen = false;
            float bankDistance = 0;
            float prevY = 0;
            for (float d = 0; d <= lead; d += .25f)
            {
                float x = foot.x + direction * d;
                if (x < low.x || x > high.x || rayY <= low.y) continue;
                var hit = Physics2D.Raycast(new Vector2(x, rayY), Vector2.down, rayY - low.y, terrainMask);
                bool supported = hit.collider && !hit.collider.isTrigger && hit.normal.y >= .6f;
                if (prevGround && !supported)
                {
                    string id = Mathf.Round(x * 2f).ToString(CultureInfo.InvariantCulture);
                    if (seen.Add("gap" + id)) Row("visible-edge", id, d, frame == 0);
                    if (d < 1.55f && !committedLip) { jump = true; committedLip = true; }
                }
                if (committedLip && !nearBankSeen && supported && !prevGround)
                {
                    nearBankSeen = true;
                    bankDistance = d;
                }
                if (supported && prevGround && hit.point.y > prevY + .24f && d < 1.2f) jump = true;
                prevGround = supported;
                if (supported) prevY = hit.point.y;
            }
            if (frame > 5 && Mathf.Abs(foot.x - previousX) < .01f) jump = true;
            previousX = foot.x;
            if (cool > 0) cool--;
            if (jump && stage.Motor.IsGrounded && cool == 0)
            {
                if (committedLip && !nearBankSeen)
                {
                    if (lookingFrames++ == 0) Row("wait-at-lip", "landing-unseen", lead, false);
                    CampaignInput.AxisValue = 0;
                    if (lookingFrames >= 45) StopTrial("no-visible-landing");
                    return;
                }
                if (committedLip)
                {
                    Row("gap-takeoff", "landing-visible", bankDistance, frame == 0);
                    if (lookingFrames > 0) Row("landing-revealed", "frames-waited", lookingFrames, false);
                    pendingBank = true;
                    bankInputAt = frame;
                    bankRange = bankDistance;
                }
                lookingFrames = 0;
                hold = 8;
                cool = 18;
                presses++;
            }
            if (hold > 0) { CampaignInput.Held.Add(KeyCode.Space); hold--; }
            if (attack && !CampaignInput.Previous.Contains(KeyCode.X)) CampaignInput.Held.Add(KeyCode.X);
        }

        private void Row(string kind, string id, float value, bool initial)
        {
            var p = stage.Body.position;
            report.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2:F2},{3},{4},{5},{6},{7:F3},{8},{9:F2},{10:F2}",
                chapter, trial, spawnX, direction, frame, kind, id, value, initial ? 1 : 0, p.x, p.y));
        }

        private void Finish(int code)
        {
            enabled = false;
            report?.Dispose();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(code);
#else
            Application.Quit(code);
#endif
        }
    }
}
#endif
