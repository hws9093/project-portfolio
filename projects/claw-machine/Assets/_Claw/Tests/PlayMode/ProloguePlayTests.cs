using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Claw.Tests
{
    /// <summary>
    /// 새벽 프롤로그 씬: 귀신 들린 인형(피하기·끌어내리기), 보는 눈과 알아챔 게이지, 집게 조작 중 무방비,
    /// 성공(봉인)과 실패(덮침 → 재시도)를 실제 물리로 확인한다.
    /// </summary>
    public class ProloguePlayTests
    {
        float _prevScale;
#if UNITY_EDITOR
        bool _previousRunInBackground;
        InputSettings.EditorInputBehaviorInPlayMode _previousEditorInputBehavior;
        InputSettings.BackgroundBehavior _previousBackgroundBehavior;
#endif

        [SetUp]
        public void SetUp()
        {
            _prevScale = Time.timeScale;
            PrologueDirector.ResetProgress();
#if UNITY_EDITOR
            var settings = InputSystem.settings;
            _previousRunInBackground = Application.runInBackground;
            _previousEditorInputBehavior = settings.editorInputBehaviorInPlayMode;
            _previousBackgroundBehavior = settings.backgroundBehavior;
            Application.runInBackground = true;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _prevScale;
            PrologueDirector.ResetProgress();
#if UNITY_EDITOR
            var settings = InputSystem.settings;
            settings.editorInputBehaviorInPlayMode = _previousEditorInputBehavior;
            settings.backgroundBehavior = _previousBackgroundBehavior;
            Application.runInBackground = _previousRunInBackground;
#endif
        }

        static IEnumerator WaitUntilOrTimeout(Func<bool> cond, float gameSeconds)
        {
            float end = Time.time + gameSeconds;
            while (!cond() && Time.time < end) yield return null;
        }

        static PrologueDirector _director;

        /// <summary>프롤로그를 열고 바로 퇴마 단계로 건너뛴다.</summary>
        static IEnumerator LoadAtExorcism()
        {
            SceneManager.LoadScene("Prologue");
            yield return null;
            yield return null;
            _director = UnityEngine.Object.FindAnyObjectByType<PrologueDirector>();
            Assert.IsNotNull(_director, "Prologue 씬에 PrologueDirector 없음");
            _director.cinematicSpeed = 20f;
            _director.SkipToExorcism();
            yield return null;
            Assert.AreEqual(ProloguePhase.Exorcism, _director.Phase);
        }

        static Vector2 LocalXZ(ClawMachine m, Vector3 world)
        {
            var p = m.transform.InverseTransformPoint(world);
            return new Vector2(p.x, p.z);
        }

        /// <summary>집게(갠트리)를 인형 바로 위로 몬다. 피하면 멈춘다.</summary>
        static IEnumerator SteerOver(ClawMachine m, PossessedPrize doll, Func<bool> stop, float seconds)
        {
            float end = Time.time + seconds;
            while (!stop() && Time.time < end)
            {
                var d = LocalXZ(m, doll.Prize.Body.worldCenterOfMass) - m.GantryLocalXZ;
                m.SetMoveInput(Vector2.ClampMagnitude(d * 6f, 0.7f));
                yield return new WaitForFixedUpdate();
            }
            m.SetMoveInput(Vector2.zero);
        }

        [UnityTest]
        public IEnumerator Prologue_OpensAtNight_WithFlashlightAndIntro()
        {
            SceneManager.LoadScene("Prologue");
            yield return null;
            yield return null;
            var director = UnityEngine.Object.FindAnyObjectByType<PrologueDirector>();
            Assert.IsNotNull(director);
            Assert.AreEqual(ProloguePhase.Intro, director.Phase, "검은 화면 시작이 아님");
            Assert.IsNotNull(director.flashlight);
            Assert.IsTrue(director.flashlight.enabled, "손전등 꺼짐");
            Assert.AreEqual(LightType.Spot, director.flashlight.type);
            Assert.IsFalse(director.session.enabled, "점검 전에 기계를 할 수 있음");
            Assert.IsFalse(UnityEngine.Object.FindObjectsByType<Light>().Any(l => l.type == LightType.Directional),
                "새벽인데 해(방향광)가 있음");
            Assert.That(RenderSettings.ambientSkyColor.maxColorComponent, Is.LessThan(0.1f), "주변광이 너무 밝음");
            Assert.That(director.hud.FadeAlpha, Is.GreaterThan(0.9f), "시작 화면이 어둡지 않음");
            Assert.IsFalse(director.sight.Usable, "처음부터 보는 눈을 쓸 수 있음");
            director.cinematicSpeed = 20f;
            yield return WaitUntilOrTimeout(() => director.Phase == ProloguePhase.Checkout, 5f);
            Assert.AreEqual(ProloguePhase.Checkout, director.Phase, "도입 뒤 정산 단계로 넘어가지 않음");

            var changer = director.changer;
            Assert.IsNotNull(changer, "정산할 지폐교환기가 연결되지 않음");
            var front = changer.TransformPoint(new Vector3(0f, 0f, -0.85f));
            director.player.Teleport(front, Quaternion.LookRotation(changer.position - front));
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return WaitUntilOrTimeout(() => director.Phase == ProloguePhase.Investigate, 5f);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
            Assert.AreEqual(ProloguePhase.Investigate, director.Phase, "교환기에서 E로 정산할 수 없음");
            Assert.AreEqual("43,000", director.changerDisplay.text);

            var stand = director.haunted.standPoint;
            director.player.Teleport(stand.position, stand.rotation);
            yield return WaitUntilOrTimeout(() => director.Phase == ProloguePhase.Reveal, 30f);
            Assert.AreEqual(ProloguePhase.Reveal, director.Phase, "기계에 다가가도 보는 눈 단계로 넘어가지 않음");
            director.sight.SimulatedHold = true;
            yield return WaitUntilOrTimeout(() => director.Phase == ProloguePhase.Exorcism, 4f);
            director.sight.SimulatedHold = false;
            Assert.AreEqual(ProloguePhase.Exorcism, director.Phase, "보는 눈으로 확인한 뒤 퇴마가 시작되지 않음");
            Assert.AreEqual(director.TotalTries, director.TriesLeft);
        }

        [UnityTest]
        public IEnumerator Prologue_PossessedDoll_HopsAwayFromClaw()
        {
            yield return LoadAtExorcism();
            var m = _director.haunted;
            var doll = _director.possessed;
            doll.canPull = false;
            Assert.AreEqual(ClawState.Idle, m.State);
            bool dodged = false;
            float distAtDodge = 0f;
            doll.Dodged += () => { dodged = true; distAtDodge = doll.HorizontalDistanceToClaw; };
            Assert.IsTrue(m.StartRound());
            yield return SteerOver(m, doll, () => dodged, 10f);
            Assert.IsTrue(dodged, $"집게가 위에 와도 피하지 않음(최종 거리 {doll.HorizontalDistanceToClaw:F3}m)");
            Assert.That(distAtDodge, Is.LessThan(doll.dodgeRadius + 0.02f));
            yield return new WaitForSeconds(0.9f);
            float after = doll.HorizontalDistanceToClaw;
            Debug.Log($"[Test] 피하기: 시작 {distAtDodge:F3}m → 뒤 {after:F3}m");
            Assert.That(after, Is.GreaterThan(distAtDodge + 0.06f), "피했는데 집게와 거리가 늘지 않음");
        }

        [UnityTest]
        public IEnumerator Prologue_PossessedDoll_PullsClawDown_OnContact()
        {
            yield return LoadAtExorcism();
            var m = _director.haunted;
            var doll = _director.possessed;
            doll.canDodge = false;
            bool pulled = false;
            ClawState pulledIn = ClawState.Idle;
            doll.PulledDown += () => { pulled = true; pulledIn = m.State; };
            Assert.IsTrue(m.StartRound());
            yield return SteerOver(m, doll, () => doll.HorizontalDistanceToClaw < 0.015f, 8f);
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(m.RequestDrop());
            float clawY0 = m.clawBody.position.y;
            float minVy = 0f;
            float end = Time.time + 15f;
            while (!pulled && Time.time < end && m.State != ClawState.MovingToExit) yield return new WaitForFixedUpdate();
            Assert.IsTrue(pulled, "집게가 인형에 닿았는데 끌어내리지 않음");
            Assert.That(pulledIn, Is.EqualTo(ClawState.Descending).Or.EqualTo(ClawState.Grabbing).Or.EqualTo(ClawState.Ascending));
            Assert.IsTrue(doll.Pulling);
            for (int i = 0; i < 20; i++)
            {
                minVy = Mathf.Min(minVy, m.clawBody.linearVelocity.y);
                yield return new WaitForFixedUpdate();
            }
            Debug.Log($"[Test] 끌어내림: {pulledIn}, 집게 최저 속도 {minVy:F2}m/s (처음 높이 {clawY0:F2})");
            Assert.That(doll.PullCount, Is.EqualTo(1), "한 판에 여러 번 끌어내림");
        }

        [UnityTest]
        public IEnumerator Prologue_SpiritSight_RevealsGhost_AndRaisesAwareness()
        {
            yield return LoadAtExorcism();
            var sight = _director.sight;
            var ghostRenderers = _director.ghost.GetComponentsInChildren<Renderer>(true);
            Assert.That(ghostRenderers.Length, Is.GreaterThan(0), "귀신 렌더러 없음");
            Assert.IsTrue(ghostRenderers.All(r => !r.enabled), "보는 눈 없이도 귀신이 보임");
            Assert.IsTrue(_director.possessed.aura.All(r => !r.enabled), "보는 눈 없이도 인형 기운이 보임");
            Assert.That(sight.Awareness, Is.EqualTo(0f).Within(0.001f));

            sight.SimulatedHold = true;
            yield return null;
            Assert.IsTrue(sight.Active);
            Assert.IsTrue(ghostRenderers.All(r => r.enabled), "보는 눈을 켰는데 귀신이 안 보임");
            Assert.IsTrue(_director.possessed.aura.All(r => r.enabled), "보는 눈을 켰는데 인형 기운이 안 보임");
            yield return new WaitForSeconds(1.5f);
            float raised = sight.Awareness;
            Assert.That(raised, Is.GreaterThan(0.1f), "보는 동안 알아챔 게이지가 오르지 않음");
            Assert.That(sight.Weight, Is.GreaterThan(0.9f), "보는 눈 화면 효과가 켜지지 않음");

            sight.SimulatedHold = false;
            yield return null;
            Assert.IsFalse(sight.Active);
            Assert.IsTrue(ghostRenderers.All(r => !r.enabled), "보는 눈을 껐는데 귀신이 보임");
            yield return new WaitForSeconds(1.5f);
            Debug.Log($"[Test] 알아챔: 본 뒤 {raised:F3} → 끈 뒤 {sight.Awareness:F3}");
            Assert.That(sight.Awareness, Is.LessThan(raised - 0.02f), "눈을 감아도 게이지가 내려가지 않음");
            Assert.AreEqual(ProloguePhase.Exorcism, _director.Phase);
        }

        [UnityTest]
        public IEnumerator Prologue_AtMachine_CannotLookBehind_WhilePlaying()
        {
            yield return LoadAtExorcism();
            var session = _director.session;
            var m = _director.haunted;
            var stand = m.standPoint.position;
            var toMachine = m.transform.position - stand;
            toMachine.y = 0f;
            session.player.Teleport(stand, Quaternion.LookRotation(toMachine));
            yield return null;
            Assert.AreEqual(_director.coinsGiven, session.Coins, "퇴마를 시작할 때 코인을 못 받음");
            Assert.AreEqual(_director.TotalTries, _director.TriesLeft);
            Assert.IsTrue(session.EnterMachine(), "기계 앞인데 들어가지 못함");
            yield return WaitUntilOrTimeout(() => m.State == ClawState.Moving, 3f);
            Assert.AreEqual(ClawState.Moving, m.State, "코인을 넣었는데 판이 시작되지 않음");
            yield return null;
            Assert.IsNotNull(_director.rig.LookLock, "집게 조작 중인데 고개가 자유로움");
            // 마우스를 크게 돌려도 뒤를 볼 수 없다.
            session.input.SimulatedLook = new Vector2(3000f, 0f);
            for (int i = 0; i < 20; i++) yield return null;
            session.input.SimulatedLook = Vector2.zero;
            yield return new WaitForSeconds(0.3f);
            float machineYaw = Mathf.Atan2(toMachine.x, toMachine.z) * Mathf.Rad2Deg;
            float off = Mathf.Abs(Mathf.DeltaAngle(machineYaw, _director.rig.Yaw));
            Debug.Log($"[Test] 집게 조작 중 고개 돌림: 기계에서 {off:F1}도");
            Assert.That(off, Is.LessThan(_director.rig.lookLockYaw + 8f), "집게 조작 중에 뒤를 돌아봄");
            Assert.AreEqual(_director.TotalTries - 1, _director.TriesLeft, "한 판을 썼는데 남은 기회가 줄지 않음");
        }

        [UnityTest]
        public IEnumerator Prologue_Success_DollIntoExit_IsSealed()
        {
            yield return LoadAtExorcism();
            var m = _director.haunted;
            var doll = _director.possessed;
            doll.canDodge = false;
            doll.canPull = false;
            Assert.IsFalse(_director.IsSealed);
            // 출구 구멍 바로 위에 놓는다(집게가 옮겨 놓은 것과 같은 결과).
            var hole = m.transform.TransformPoint(new Vector3(ClawMachineBuilder.ExitCenter.x, ClawMachineBuilder.FloorY + 0.12f,
                ClawMachineBuilder.ExitCenter.y));
            var rb = doll.Prize.Body;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = hole;
            doll.transform.position = hole;
            yield return WaitUntilOrTimeout(() => _director.IsSealed, 5f);
            Assert.IsTrue(_director.IsSealed, "출구로 떨어졌는데 봉인되지 않음");
            Assert.IsTrue(doll.Prize.Won);
            Assert.IsTrue(doll.talisman.activeSelf, "부적이 붙지 않음");
            Assert.That(_director.Phase, Is.EqualTo(ProloguePhase.Sealed).Or.EqualTo(ProloguePhase.Leaving));
            Assert.IsFalse(_director.sight.Usable, "봉인 뒤에도 알아챔 게이지가 돌아감");
            yield return WaitUntilOrTimeout(() => _director.Phase == ProloguePhase.Leaving, 3f);
            Assert.AreEqual(ProloguePhase.Leaving, _director.Phase, "봉인 뒤 나가기 단계로 넘어가지 않음");
            Assert.IsFalse(_director.session.enabled, "봉인 뒤에도 기계를 조작할 수 있음");

            int scareCount = 0;
            _director.PhaseChanged += phase => { if (phase == ProloguePhase.FinalScare) scareCount++; };
            float nearDoor = _director.exitZ - 0.1f;
            var towardExit = Quaternion.Euler(0f, 180f, 0f);
            _director.player.Teleport(new Vector3(_director.exitHalfWidth + 1f, 0f, nearDoor), towardExit);
            yield return null;
            yield return null;
            Assert.AreEqual(ProloguePhase.Leaving, _director.Phase, "출입문 옆에서 마지막 장면이 나옴");
            _director.player.Teleport(new Vector3(0f, 0f, nearDoor), towardExit);
            yield return WaitUntilOrTimeout(() => _director.Phase == ProloguePhase.End, 3f);
            Assert.AreEqual(ProloguePhase.End, _director.Phase, "입구에서 엔딩으로 넘어가지 않음");
            Assert.AreEqual(1, scareCount, "마지막 장면의 재생 횟수가 다름");
        }

        [UnityTest]
        public IEnumerator Prologue_Fail_AwarenessFull_PouncesThenRestarts()
        {
            yield return LoadAtExorcism();
            var first = _director;
            int restarts = PrologueDirector.Restarts;
            bool sawDark = false;
            first.sight.SetAwareness(1f);
            Assert.AreEqual(ProloguePhase.Pounce, first.Phase, "게이지가 가득 찼는데 덮치지 않음");
            PrologueDirector next = null;
            float end = Time.time + 20f;
            while (Time.time < end)
            {
                if (first != null && first.flashlight != null && !first.flashlight.enabled && first.hud.FadeAlpha > 0.5f) sawDark = true;
                next = UnityEngine.Object.FindAnyObjectByType<PrologueDirector>();
                if (next != null && next != first && first == null) break;
                yield return null;
            }
            Assert.IsTrue(sawDark, "덮칠 때 조명이 꺼지고 화면이 어두워지지 않음");
            Assert.IsNotNull(next, "덮친 뒤 다시 시작하지 않음");
            Assert.AreEqual(restarts + 1, PrologueDirector.Restarts);
            yield return null;
            yield return null;
            Assert.AreEqual(ProloguePhase.Exorcism, next.Phase, "다시 시작했는데 기계 앞(퇴마)부터가 아님");
            Assert.AreEqual(next.TotalTries, next.TriesLeft, "다시 시작했는데 기회가 채워지지 않음");
            Assert.That(next.sight.Awareness, Is.EqualTo(0f).Within(0.01f), "다시 시작했는데 게이지가 남아 있음");
            Assert.IsFalse(next.IsSealed);
        }
    }
}
