#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpiritRuins.Campaign
{
    // Feeds button transitions ahead of the normal Update. Unity performs every
    // FixedUpdate, contact callback, Rigidbody2D integration and render frame.
    [DefaultExecutionOrder(-950)]
    public sealed class CampaignMotorAudit : MonoBehaviour
    {
        private const float Floor = 6f;
        private const float Center = -40f;
        private readonly Stack<IEnumerator> tests = new Stack<IEnumerator>();
        private CampaignStage stage;
        private GameObject floor;
        private float began;
        private bool space, watching, samplingBrake, sawSkid;
        private bool samplingStomp, sawTuck, sawDrop;
        private int axis, launches, presses, missedSkids;
        private float peakY, peakSpeed, lowestSpeed, lastSpeed;

        private static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(), "-motorAudit") >= 0;
        public static void Run()
        {
            if (!Requested) throw new InvalidOperationException("Supply -motorAudit.");
            EditorSceneManager.OpenScene("Assets/Scenes/Campaign/" + CampaignStage.Scenes[0] + ".unity");
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (!Requested) return;
            CampaignInput.Replay = true;
            var record = new CampaignRecord();
            record.Flag("intro0");
            record.Write();
            var runner = new GameObject("Motor and contact audit");
            DontDestroyOnLoad(runner);
            runner.AddComponent<CampaignMotorAudit>();
        }

        private static void Require(bool result, string detail)
        {
            if (!result) throw new InvalidOperationException(detail);
        }

        private void Start()
        {
            stage = FindObjectOfType<CampaignStage>();
            began = Time.unscaledTime;
            CreateFloor();
            tests.Push(RunCases());
        }

        private void CreateFloor()
        {
            floor = new GameObject("Motor audit platform");
            floor.layer = LayerMask.NameToLayer("Platform");
            floor.transform.position = new Vector2(Center, Floor - .5f);
            floor.AddComponent<BoxCollider2D>().size = new Vector2(36, 1);
        }

        private void Update()
        {
            try
            {
                Require(Time.unscaledTime - began < 65f, "scenario exceeded 65 simulation seconds");
                while (tests.Count > 0)
                {
                    var next = tests.Peek();
                    if (!next.MoveNext()) { tests.Pop(); continue; }
                    if (next.Current is IEnumerator child) { tests.Push(child); continue; }
                    break;
                }
                CampaignInput.Previous.Clear();
                CampaignInput.Previous.UnionWith(CampaignInput.Held);
                CampaignInput.Held.Clear();
                if (space) CampaignInput.Held.Add(KeyCode.Space);
                CampaignInput.AxisValue = axis;
                if (watching && CampaignInput.Down(KeyCode.Space)) presses++;
                if (tests.Count == 0)
                {
                    enabled = false;
                    Debug.Log("MOTOR AUDIT PASS");
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception error)
            {
                enabled = false;
                Debug.LogError("MOTOR AUDIT FAIL " + error);
                EditorApplication.Exit(4);
            }
        }

        private void FixedUpdate()
        {
            if (!watching || !stage) return;
            float speed = stage.Body.velocity.y;
            if (speed > 2 && lastSpeed <= 1) launches++;
            lastSpeed = speed;
            peakY = Mathf.Max(peakY, stage.Body.position.y);
            peakSpeed = Mathf.Max(peakSpeed, speed);
            lowestSpeed = Mathf.Min(lowestSpeed, speed);
        }

        private void LateUpdate()
        {
            if ((!samplingBrake && !samplingStomp) || !stage) return;
            var animator = stage.hero.GetComponentInChildren<Animator>();
            if (!animator) return;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (samplingBrake) sawSkid |= state.IsName("Base Layer.Skid");
            if (!samplingStomp) return;
            var sprite = animator.GetComponent<SpriteRenderer>().sprite;
            sawTuck |= stage.Motor.IsPreparingStomp && state.IsName("Base Layer.StompPrep") && sprite && sprite.name == "StompTuck";
            sawDrop |= stage.Motor.IsStomping && state.IsName("Base Layer.Stomp") && sprite && sprite.name == "StompDrop";
        }

        private static IEnumerator Wait(float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds - Time.deltaTime * .48f) yield return null;
        }

        private void Place(float x, float y, float verticalSpeed = 0)
        {
            watching = false;
            axis = 0;
            space = false;
            stage.Body.position = new Vector2(x, y);
            stage.Body.velocity = Vector2.up * verticalSpeed;
            stage.Motor.ResetAtCheckpoint();
            Physics2D.SyncTransforms();
        }

        private void Observe()
        {
            watching = true;
            peakY = stage.Body.position.y;
            lastSpeed = peakSpeed = lowestSpeed = stage.Body.velocity.y;
            launches = presses = 0;
        }

        private IEnumerator Rest()
        {
            floor.SetActive(true);
            Place(Center, Floor + .018f);
            yield return Wait(.18f);
            Require(stage.Motor.IsGrounded, "player never grounded on test platform");
        }

        private IEnumerator RunCases()
        {
            yield return null;
            foreach (int fps in new[] { 30, 60, 144 })
            {
                Time.captureDeltaTime = 1f / fps;
                yield return Rest();
                yield return Jump(fps, false);
                yield return Jump(fps, true);
                yield return Edge(fps, .08f, true);
                yield return Edge(fps, .12f, false);
                yield return Buffer(fps);
                yield return Brake(fps);
            }
            Time.captureDeltaTime = .02f;
            yield return Contacts();
            yield return Shell();
            Require(missedSkids == 0, "running brake had no Skid animation at " + missedSkids + " frame rates");
        }

        private IEnumerator Jump(int fps, bool held)
        {
            yield return Rest();
            float ground = stage.Body.position.y;
            Observe();
            samplingStomp = held;
            sawTuck = sawDrop = false;
            space = true;
            yield return Wait(held ? 1.15f : .08f);
            space = false;
            yield return Wait(held ? .08f : 1.05f);
            float height = peakY - ground;
            samplingStomp = false;
            if (held)
            {
                Require(sawTuck && sawDrop, fps + "fps did not render the tuck before the active drop");
                Debug.Log("MOTOR AUDIT rendered StompTuck before StompDrop at " + fps + "fps");
            }
            Debug.Log($"MOTOR AUDIT {fps}fps {(held ? "held" : "tap")} height={height:F3} jumps={launches} presses={presses}");
            // The release edge is rounded to the nearest rendered input frame.
            Require(height >= (held ? 2f : .92f) && height <= (held ? 2.2f : 1.35f) &&
                    launches == 1 && presses == 1, "jump height or edge count");
        }

        private IEnumerator Edge(int fps, float delay, bool accept)
        {
            yield return Rest();
            Observe();
            // Removing support after the last confirmed ground tick gives a
            // repeatable ledge departure independent of horizontal overshoot.
            float lastGround = Time.fixedTime;
            floor.SetActive(false);
            Physics2D.SyncTransforms();
            while (Time.time + Time.deltaTime * .48f < lastGround + delay) yield return null;
            float age = Time.time - lastGround;
            space = true;
            yield return Wait(.12f);
            space = false;
            yield return Wait(.08f);
            Debug.Log($"MOTOR AUDIT {fps}fps edge {delay:F2} frameAge={age:F3} jumps={launches}");
            Require(presses == 1 && launches == (accept ? 1 : 0), "edge grace at " + delay);
        }

        private IEnumerator Buffer(int fps)
        {
            yield return Rest();
            Place(Center, Floor + 1.4f, -3);
            Observe();
            float limit = Time.time + .5f;
            while (stage.Body.position.y > Floor + .57f && Time.time < limit) yield return null;
            Require(!stage.Motor.IsGrounded && stage.Body.velocity.y < -3, "buffer fixture missed the approach");
            space = true;
            yield return null;
            space = false;
            yield return Wait(.85f);
            Debug.Log($"MOTOR AUDIT {fps}fps landing buffer jumps={launches} presses={presses}");
            Require(presses == 1 && launches == 1, "buffered press was lost or duplicated");
        }

        private IEnumerator Brake(int fps)
        {
            yield return Rest();
            axis = 1;
            yield return Wait(.50f);
            Require(Mathf.Abs(stage.Body.velocity.x - 7.2f) < .05f, "ground running speed");
            axis = 0;
            samplingBrake = true;
            sawSkid = false;
            float x = stage.Body.position.x, start = Time.fixedTime;
            while (Mathf.Abs(stage.Body.velocity.x) > .02f && Time.fixedTime - start < .3f) yield return null;
            float time = Time.fixedTime - start, distance = stage.Body.position.x - x;
            samplingBrake = false;
            if (!sawSkid) missedSkids++;
            Debug.Log($"MOTOR AUDIT {fps}fps brake time={time:F3} distance={distance:F3} skid={sawSkid}");
            Require(time >= .095f && time <= .155f && distance > .33f && distance <= .46f, "ground braking");
        }

        private void Collect(int kind)
        {
            var item = new GameObject("Contact audit pickup").AddComponent<CampaignPickup>();
            item.id = "motor.audit." + kind;
            item.stage = stage;
            item.kind = kind;
            Require(stage.Pickup(item), "fixture item rejected " + kind);
            Destroy(item.gameObject);
        }

        private IEnumerator Contacts()
        {
            yield return Rest();
            var guard = stage.GetComponentsInChildren<CampaignEncounter>().Single(room => room.Mandatory).guard;
            guard.health = 1000;
            guard.ResetEnemy();
            var box = guard.GetComponent<BoxCollider2D>();
            guard.transform.position = new Vector2(Center, Floor - box.offset.y + box.size.y * .5f);
            Physics2D.SyncTransforms();
            float top = box.bounds.max.y;
            for (int pass = 0; pass < 3; pass++)
            {
                bool stomp = pass > 0;
                if (pass == 2) Collect(4);
                Place(Center, top + (stomp ? 6f : 1.75f), stomp ? -9f : -15f);
                Observe();
                space = stomp;
                float deadline = Time.time + 1;
                while (peakSpeed < 5.5f && Time.time < deadline) yield return null;
                float expected = pass == 0 ? 7.6f : pass == 1 ? 12.8f : 14.5f;
                Debug.Log($"MOTOR AUDIT contact upper pass={pass} incoming={lowestSpeed:F2} rebound={peakSpeed:F2}");
                Require(Mathf.Abs(peakSpeed - expected) < .12f && Mathf.Abs(lowestSpeed - (stomp ? -18f : -15f)) < .12f,
                    "high-speed top contact or wrong rebound");
                Place(Center - 5, Floor + .02f);
                yield return Wait(.35f);
            }

            // Walk into a body and jump into its underside. Each must consume
            // exactly one vessel and knock the player away without a rebound.
            Collect(3);
            Place(Center - 1.15f, Floor + .018f);
            axis = 1;
            yield return Wait(.27f);
            Debug.Log($"MOTOR AUDIT left body vx={stage.Body.velocity.x:F2} vy={stage.Body.velocity.y:F2}");
            Require(stage.Body.velocity.x < -3 && stage.Body.velocity.y < 5.1f, "side contact did not knock away");
            Place(Center - 5, Floor + .02f);
            yield return Wait(1.05f);
            Collect(3);
            guard.transform.position += Vector3.up * 1.85f;
            Place(Center + .14f, Floor + .018f);
            yield return Wait(.14f);
            space = true;
            float timeout = Time.time + .5f;
            while (!stage.Motor.ControlsLocked && Time.time < timeout) yield return null;
            Debug.Log($"MOTOR AUDIT underside vx={stage.Body.velocity.x:F2} vy={stage.Body.velocity.y:F2}");
            Require(stage.Motor.ControlsLocked && stage.Body.velocity.x > 3 && stage.Body.velocity.y <= 5.1f,
                "rising through underside counted as a stomp");
            Place(Center - 5, Floor + .018f);
            yield return Wait(1.05f);
            yield return SimultaneousHazards(guard, box);
            // Indexed by attacker. Each value is the opponent this attack beats.
            int[] beats = { 0, 2, 3, 4, 1, 6, 5 };
            for (int atk = 0; atk <= 6; atk++)
                for (int def = 0; def <= 6; def++)
                    Require(CampaignEnemy.Damage(atk, def) == (atk == 0 || def == 0 ? 100 :
                            beats[atk] == def ? 150 : atk == def || beats[def] == atk ? 75 : 100), "element damage " + atk + "/" + def);
            Debug.Log("MOTOR AUDIT all 49 elemental and neutral damage pairs");
        }

        private IEnumerator SimultaneousHazards(CampaignEnemy guard, Collider2D enemyBody)
        {
            Collect(3);
            guard.health = 50;
            guard.ResetEnemy();
            guard.transform.position = new Vector2(Center, Floor + .4f);
            Physics2D.SyncTransforms();
            float top = enemyBody.bounds.max.y;
            Place(Center, top + 1.75f, -15f);
            // Both spike tips and the guard top occupy the same impact plane.
            for (int i = 0; i < 2; i++)
            {
                var spike = new GameObject("Overlapping spike " + i);
                spike.transform.position = new Vector2(Center + .08f * (i + 1), top - .05f);
                var shape = spike.AddComponent<BoxCollider2D>();
                shape.isTrigger = true;
                shape.size = new Vector2(.7f, .10f);
                spike.AddComponent<CampaignSpikes>().stage = stage;
            }
            Physics2D.SyncTransforms();
            float deadline = Time.unscaledTime + .40f;
            while (Time.unscaledTime < deadline && !stage.Motor.ControlsLocked) yield return null;
            Require(!enemyBody.enabled && stage.Motor.ControlsLocked && Time.timeScale > 0,
                "simultaneous guard and two spikes must defeat the guard and consume just one vessel");
            Place(Center - 5, -5.6f);
            yield return null;
            Require(Time.timeScale == 0, "fall during vessel invulnerability did not start death");
            deadline = Time.unscaledTime + 1f;
            while (Time.timeScale == 0 && Time.unscaledTime < deadline) yield return null;
            Require(Time.timeScale > 0 && Mathf.Abs(stage.Body.position.x - stage.Record.checkpoint - .5f) < .15f,
                "fall during invulnerability did not return to checkpoint");
            Debug.Log("MOTOR AUDIT same-plane guard plus two spikes, single vessel and checkpoint fall");
        }

        private IEnumerator Shell()
        {
            watching = space = false;
            new CampaignRecord { chapter = 1, unlocked = 1, equipped = 1 }.Write();
            UnityEngine.SceneManagement.SceneManager.LoadScene(CampaignStage.Scenes[1]);
            yield return null;
            stage = FindObjectOfType<CampaignStage>();
            yield return Wait(.12f);
            CreateFloor();
            var shell = stage.GetComponentsInChildren<CampaignEnemy>().First(enemy =>
                enemy.element == 1 && enemy.name == "Earth" && !enemy.encounter);
            var box = shell.GetComponent<BoxCollider2D>();
            shell.transform.position = new Vector2(Center, Floor + box.size.y * .5f - box.offset.y);
            Physics2D.SyncTransforms();
            Vector2 origin = shell.transform.position;
            for (int pass = 0; pass < 2; pass++)
            {
                Place(shell.transform.position.x, box.bounds.max.y + (pass == 0 ? 1.2f : 6f), pass == 0 ? -12f : -9f);
                Observe();
                space = pass > 0;
                float deadline = Time.time + 1f;
                while (peakSpeed < 5.5f && Time.time < deadline) yield return null;
                Debug.Log($"MOTOR AUDIT shell pass={pass} rebound={peakSpeed:F2} body={box.enabled}");
                Require(Mathf.Abs(peakSpeed - (pass == 0 ? 6 : 12.8f)) < .12f && box.enabled == (pass == 0),
                    "stone shell must repel normal contact and break on same-element stomp");
                if (pass == 0)
                {
                    Place(origin.x - 3, origin.y + 1);
                    yield return Wait(.28f);
                }
            }
        }
    }
}
#endif
