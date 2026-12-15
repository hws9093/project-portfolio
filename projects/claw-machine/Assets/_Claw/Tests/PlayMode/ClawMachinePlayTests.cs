using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Claw.Tests
{
    /// <summary>실제 물리로 기계 1대를 돌려 보는 PlayMode 테스트(씬 불필요).</summary>
    public class ClawMachinePlayTests
    {
        GameObject _root;
        ClawTuning _tuning;
        float _prevScale;

        [SetUp]
        public void SetUp()
        {
            _prevScale = Time.timeScale;
            Time.timeScale = 3f;
            _tuning = ScriptableObject.CreateInstance<ClawTuning>();
            _root = new GameObject("TestRoot");
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _prevScale;
            if (_root != null) UnityEngine.Object.Destroy(_root);
            if (_tuning != null) UnityEngine.Object.Destroy(_tuning);
        }

        ClawMachineBuilder.Result Build(bool prizes = false, Vector3 origin = default)
        {
            var r = ClawMachineBuilder.Build(_root.transform, _tuning, origin, Quaternion.identity, prizes);
            return r;
        }

        static IEnumerator WaitUntilOrTimeout(Func<bool> cond, float gameSeconds)
        {
            float end = Time.time + gameSeconds;
            while (!cond() && Time.time < end) yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator FullCycle_VisitsAllStates_WithRealPhysics()
        {
            var r = Build();
            var m = r.machine;
            var visited = new List<ClawState>();
            m.StateChanged += (_, n) => visited.Add(n);
            int finished = 0;
            m.RoundFinished += () => finished++;
            yield return null;

            Assert.IsTrue(m.StartRound());
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(m.RequestDrop());
            yield return WaitUntilOrTimeout(() => finished > 0, 40f);

            Debug.Log("[Test] 상태 순서: " + string.Join(" → ", visited));
            CollectionAssert.AreEqual(new[]
            {
                ClawState.Moving, ClawState.Descending, ClawState.Grabbing, ClawState.Ascending,
                ClawState.MovingToExit, ClawState.Releasing, ClawState.Returning, ClawState.Idle,
            }, visited);
            Assert.AreEqual(1, finished);
            Assert.That(Vector2.Distance(m.GantryLocalXZ, m.homeLocal), Is.LessThan(0.01f));
        }

        [UnityTest]
        public IEnumerator Timer_Expires_AutoDrops_WithRealPhysics()
        {
            _tuning.roundTime = 0.5f;
            var r = Build();
            var m = r.machine;
            yield return null;
            Assert.IsTrue(m.StartRound());
            yield return WaitUntilOrTimeout(() => m.State != ClawState.Moving, 3f);
            Assert.AreNotEqual(ClawState.Moving, m.State);
            Assert.IsTrue(m.Machine.AutoDropped);
            Assert.AreEqual(0f, m.TimeLeft);
        }

        [UnityTest]
        public IEnumerator Claw_KeepsSwinging_AfterGantryStops()
        {
            var r = Build();
            var m = r.machine;
            yield return null;
            m.StartRound();
            m.SetMoveInput(new Vector2(1f, 0.6f));
            yield return new WaitForSeconds(1.2f);
            m.SetMoveInput(Vector2.zero);
            yield return WaitUntilOrTimeout(() => m.GantrySpeed < 1e-4f, 2f);
            Assert.That(m.GantrySpeed, Is.LessThan(1e-4f), "갠트리가 멈추지 않음");

            float maxAbs = 0f;
            int signChanges = 0;
            float prev = 0f;
            float end = Time.time + 1.5f;
            while (Time.time < end)
            {
                float x = m.SwingOffset.x;
                maxAbs = Mathf.Max(maxAbs, Mathf.Abs(x));
                if (Mathf.Abs(x) > 0.001f)
                {
                    if (prev != 0f && Mathf.Sign(x) != Mathf.Sign(prev)) signChanges++;
                    prev = x;
                }
                yield return new WaitForFixedUpdate();
            }
            Debug.Log($"[Test] 정지 후 흔들림 최대 {maxAbs * 100f:F1}cm, 방향 바뀜 {signChanges}회");
            Assert.That(maxAbs, Is.GreaterThan(0.005f), "정지 후 흔들림이 없음");
            Assert.That(signChanges, Is.GreaterThanOrEqualTo(2), "진자처럼 왕복하지 않음");
        }

        [UnityTest]
        public IEnumerator PrizeDroppedIntoExit_CountsAsWin()
        {
            var r = Build();
            var m = r.machine;
            int won = 0;
            m.PrizeWon += _ => won++;
            yield return null;
            var exit = ClawMachineBuilder.ExitCenter;
            var p = PrizeFactory.Create(_tuning, 4, r.root,
                r.root.TransformPoint(new Vector3(exit.x, ClawMachineBuilder.FloorY + 0.15f, exit.y)), Quaternion.identity);
            yield return WaitUntilOrTimeout(() => won > 0, 3f);
            Assert.AreEqual(1, won);
            Assert.IsTrue(p.Won);
        }

        static readonly float[] Offsets = { 0f, 0.02f, 0.035f, 0.05f, 0.065f };

        /// <summary>
        /// 곰 인형을 집게 중심에서 0~6.5cm 벗어난 곳에 두고, 유지 힘(holdStrength)만 바꿔 5번씩 들어 올린다.
        /// 힘이 약할수록 상승 중 미끄러지는 횟수가 늘어야 한다(= 힘 곡선이 미끄러짐 빈도를 바꾼다).
        /// </summary>
        [UnityTest]
        public IEnumerator HoldStrength_ChangesSlipFrequency()
        {
            var holds = new[] { 1f, 0.35f, 0.1f, 0f };
            var held = new int[holds.Length];
            for (int h = 0; h < holds.Length; h++)
            {
                foreach (var offset in Offsets)
                {
                    bool ok = false;
                    yield return LiftOnce(holds[h], offset, x => ok = x);
                    if (ok) held[h]++;
                }
                Debug.Log($"[Test] 유지 힘 {holds[h]:F2}: {Offsets.Length}회 중 {held[h]}회 들고 옴");
            }
            Assert.That(held[0], Is.GreaterThanOrEqualTo(3), "최대 힘인데도 자주 놓침");
            Assert.That(held[0], Is.GreaterThan(held[2]), "힘 1.0과 0.1의 차이가 없음");
            Assert.That(held[1], Is.GreaterThanOrEqualTo(held[2]));
            Assert.AreEqual(0, held[3], "힘 0인데도 들고 옴");
        }

        [UnityTest]
        public IEnumerator ImportedMainBear_ReportsHoldBeforeAndAfterColliderFit()
        {
            var fixtureScene = SceneManager.GetActiveScene();
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Additive);
            var main = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
            var rig = main.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ClawMachine>())
                .First(machine => machine.name == "ClawMachine_Main");
            var original = rig.GetComponentsInChildren<Prize>().First(prize => prize.Definition.shape == PrizeShape.Bear);
            var template = UnityEngine.Object.Instantiate(original, Vector3.up * 80f, Quaternion.identity);
            template.gameObject.SetActive(false);
            SceneManager.MoveGameObjectToScene(template.gameObject, fixtureScene);
            try
            {
                yield return SceneManager.UnloadSceneAsync(main);
                var coverage = template.transform.Find("Colliders/ModelCoverage");
                Assert.That(coverage, Is.Not.Null, "Main 씬을 수정된 빌더로 다시 생성하세요.");
                var differences = new List<int>();
                foreach (float hold in new[] { 1f, 0.1f })
                {
                    var held = new int[2];
                    for (int fit = 0; fit < held.Length; fit++)
                    {
                        coverage.gameObject.SetActive(fit != 0);
                        foreach (float offset in Offsets)
                        {
                            bool ok = false;
                            yield return LiftOnce(hold, offset, result => ok = result, template);
                            if (ok) held[fit]++;
                        }
                    }
                    int difference = Math.Abs(held[1] - held[0]);
                    Debug.Log($"[PrizeFit] imported Main/Bear hold={hold:F2}; before={held[0]}/{Offsets.Length}; after={held[1]}/{Offsets.Length}; difference={difference}");
                    differences.Add(difference);
                }
                Assert.That(differences, Is.All.LessThanOrEqualTo(1), "같은 실행의 각 유지 힘에서 전후 유지 횟수 차이는 1회 이하여야 함");
            }
            finally { UnityEngine.Object.Destroy(template.gameObject); }
        }

        IEnumerator LiftOnce(float hold, float offset, Action<bool> result, Prize template = null)
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
            yield return null;
            _root = new GameObject("TestRoot");
            _tuning.grip.grabStrength = 1f;
            _tuning.grip.holdStrength = hold;
            _tuning.grip.exitStrength = hold;
            var r = Build(origin: template != null ? Vector3.up * 60f : Vector3.zero);
            var m = r.machine;
            var home = m.homeLocal;
            var position = r.root.TransformPoint(new Vector3(home.x + offset, ClawMachineBuilder.FloorY + 0.08f, home.y));
            var prize = template == null
                ? PrizeFactory.Create(_tuning, 0, r.root, position, Quaternion.identity)
                : UnityEngine.Object.Instantiate(template, position, Quaternion.identity, r.root);
            if (!prize.gameObject.activeSelf) prize.gameObject.SetActive(true);
            yield return new WaitForSeconds(0.8f);
            m.StartRound();
            yield return null;
            m.RequestDrop();
            yield return WaitUntilOrTimeout(() => m.State == ClawState.MovingToExit, 15f);
            Assert.AreEqual(ClawState.MovingToExit, m.State, "상승이 끝나지 않음");
            float height = r.root.InverseTransformPoint(prize.Body.worldCenterOfMass).y - ClawMachineBuilder.FloorY;
            result(height > 0.3f);
        }
    }
}
