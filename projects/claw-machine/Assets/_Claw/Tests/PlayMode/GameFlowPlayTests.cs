using System.Collections.Generic;
using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Claw.Tests
{
    /// <summary>메인 씬의 1인칭 걷기·시점, 기계 앞 가까이 보기, 한 판 진행과 성공 카운트를 검사한다.</summary>
    public class GameFlowPlayTests
    {
        float _prevScale;
        float? _previousCaptureDeltaTime;
        Keyboard _escapeKeyboard;
#if UNITY_EDITOR
        bool _previousRunInBackground;
        InputSettings.EditorInputBehaviorInPlayMode _previousEditorInputBehavior;
        InputSettings.BackgroundBehavior _previousBackgroundBehavior;
#endif

        [SetUp]
        public void SetUp()
        {
            _prevScale = Time.timeScale;
#if UNITY_EDITOR
            var settings = InputSystem.settings;
            _previousRunInBackground = Application.runInBackground;
            _previousEditorInputBehavior = settings.editorInputBehaviorInPlayMode;
            _previousBackgroundBehavior = settings.backgroundBehavior;
            // Batchmode has no focused Game view for the synthetic keyboard.
            Application.runInBackground = true;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _prevScale;
            if (_previousCaptureDeltaTime.HasValue)
            {
                Time.captureDeltaTime = _previousCaptureDeltaTime.Value;
                _previousCaptureDeltaTime = null;
            }
            if (_escapeKeyboard != null)
            {
                InputSystem.RemoveDevice(_escapeKeyboard);
                _escapeKeyboard = null;
            }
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

        [UnityTest]
        public IEnumerator MainScene_FullFlow()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            var session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            Assert.IsNotNull(session, "Main 씬에 GameSession 없음");
            var rig = session.cameraRig;
            var eye = rig.eye.transform;
            var m = session.machine;

            // 1) 1인칭 걷기: 눈높이, 이동, 마우스로 몸 방향 회전
            var p0 = session.player.transform.position;
            Assert.That(eye.position.y - p0.y, Is.EqualTo(CameraRig.EyeHeight).Within(0.05f), "눈높이가 아님");
            Assert.That(session.player.visual.GetComponentsInChildren<Renderer>()[0].shadowCastingMode,
                Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly), "1인칭인데 몸이 보임");
            session.input.SimulatedMove = new Vector2(0f, 1f);
            yield return new WaitForSeconds(0.5f);
            Assert.That(session.player.Controller.velocity.magnitude, Is.GreaterThan(2.5f), "걷는 속도가 너무 느림");
            session.input.SimulatedMove = Vector2.zero;
            yield return new WaitForSeconds(0.3f);
            Assert.That(Vector3.Distance(p0, session.player.transform.position), Is.GreaterThan(0.5f), "캐릭터가 움직이지 않음");
            Assert.IsFalse(rig.AtMachine);
            Assert.IsFalse(session.CanInteract, "멀리서도 상호작용 가능");
            // 부드럽게 해도 총 회전량은 (마우스 픽셀 × 감도)와 같아야 한다
            float yaw0 = rig.Yaw;
            session.input.SimulatedLook = new Vector2(40f, 0);
            for (int i = 0; i < 3; i++) yield return null;
            session.input.SimulatedLook = Vector2.zero;
            yield return new WaitForSeconds(0.3f);
            float turned = Mathf.DeltaAngle(yaw0, rig.Yaw);
            Assert.That(turned, Is.EqualTo(120f * rig.mouseSensitivity).Within(120f * rig.mouseSensitivity * 0.1f), "마우스 회전량이 감도와 다름");
            Assert.That(rig.mouseSensitivity, Is.LessThanOrEqualTo(0.1f), "감도가 너무 빠름");
            Assert.That(Mathf.DeltaAngle(eye.eulerAngles.y, rig.Yaw), Is.EqualTo(0f).Within(0.5f), "눈과 몸 방향이 어긋남");

            // 2) 기계 앞에서 등을 돌리고 있으면 못 하고, 바라보면 한다
            session.player.Teleport(session.standPoint.position + new Vector3(0.2f, 0, -0.3f), Quaternion.Euler(0, 180, 0));
            yield return null;
            Assert.IsFalse(session.CanInteract, "기계를 등지고도 상호작용 가능");
            session.player.Teleport(session.standPoint.position + new Vector3(0.2f, 0, -0.3f), Quaternion.identity);
            yield return null;
            Assert.IsTrue(session.CanInteract);
            // 동전이 없으면 시작하지 못하고, 동전 1개를 넣으면 손 애니메이션 뒤 2판이 쌓이고 1판이 시작된다
            Assert.AreEqual(0, session.Coins);
            Assert.AreEqual(session.startMoney, session.Money);
            Assert.IsTrue(session.EnterMachine());
            Assert.AreEqual(SessionMode.AtMachine, session.Mode);
            Assert.AreEqual(ClawState.Idle, m.State, "동전 없이 판이 시작됨");
            session.GiveCoins(3);
            Assert.IsTrue(session.InsertCoin());
            Assert.AreEqual(2, session.Coins);
            Assert.IsTrue(session.Inserting);
            Assert.IsFalse(session.InsertCoin(), "넣는 중에 또 넣어짐");
            yield return WaitUntilOrTimeout(() => m.State == ClawState.Moving, 2.5f);
            Assert.AreEqual(ClawState.Moving, m.State, "동전을 넣었는데 판이 시작되지 않음");
            Assert.AreEqual(session.playsPerCoin - 1, session.Credits, "동전 1개 = 2판이 아님");
            Assert.IsTrue(rig.AtMachine);
            var body = session.player.transform.position;
            yield return null;
            Assert.That(Vector3.Distance(body, session.player.transform.position), Is.LessThan(0.01f), "기계 앞에서 순간이동함");

            // 3) 기계 앞에서도 고개는 자유롭게 돌아간다(고정 시점 아님)
            session.input.SimulatedLook = new Vector2(100f, 0);
            for (int i = 0; i < 3; i++) yield return null;
            session.input.SimulatedLook = Vector2.zero;
            yield return new WaitForSeconds(0.2f);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f, rig.Yaw)), Is.GreaterThan(5f), "기계 앞에서 고개가 안 돌아감");
            session.player.Teleport(session.player.transform.position, Quaternion.identity);

            // 3-1) 하는 중에도 WASD로 걸을 수 있고, 손이 닿는 거리에선 판이 이어진다
            var front = session.player.transform.position;
            session.input.SimulatedMove = new Vector2(1f, 0f);
            yield return new WaitForSeconds(0.15f);
            session.input.SimulatedMove = Vector2.zero;
            yield return new WaitForSeconds(0.2f);
            Assert.That(Vector3.Distance(front, session.player.transform.position), Is.GreaterThan(0.1f), "기계 하는 중 걷지 못함");
            Assert.AreEqual(SessionMode.AtMachine, session.Mode, "옆으로 한 걸음에 기계에서 빠짐");
            session.player.Teleport(front, Quaternion.identity);
            yield return null;

            // 4) 가까이 보기: 앞으로 숙이고 시야가 좁아지되 유리를 뚫지 않는다
            var normalEye = eye.position;
            float normalFov = rig.eye.fieldOfView;
            session.input.SimulatedClose = true;
            yield return WaitUntilOrTimeout(() => rig.CloseAmount >= 1f, 1f);
            yield return null;
            Assert.That(rig.eye.fieldOfView, Is.LessThan(normalFov - 10f), "가까이 보기에서 시야가 안 좁아짐");
            Assert.That(eye.position.z - normalEye.z, Is.GreaterThan(0.1f), "가까이 보기에서 앞으로 안 숙임");
            var glassZ = m.transform.TransformPoint(new Vector3(0, 0, -ClawMachineBuilder.HalfZ)).z;
            Assert.That(eye.position.z, Is.LessThan(glassZ - 0.05f), "가까이 보기가 유리를 뚫음");
            session.input.SimulatedClose = false;

            // 5) Q/E 몸 기울이기(옆으로 고개 내밀기)
            session.input.SimulatedStrafe = -1;
            yield return WaitUntilOrTimeout(() => rig.LeanAmount <= -1f, 1f);
            yield return null;
            session.input.SimulatedStrafe = 0;
            Assert.That(eye.position.x - session.player.transform.position.x, Is.LessThan(-0.1f), "왼쪽으로 안 기울어짐");

            // 판 중에는 나갈 수 없음
            Assert.IsFalse(session.ExitMachine());

            // 6) 집게 조작 → 하강 → 한 판 끝
            Time.timeScale = 3f;
            // Ground the controller after the earlier teleport and sample the arrow input window itself.
            yield return null;
            yield return WaitUntilOrTimeout(() => session.player.Controller.isGrounded, 1f);
            Assert.That(session.player.Controller.isGrounded, Is.True, "방향키 입력 전 플레이어가 바닥에 닿아야 함");
            Assert.That(session.player.MoveInput, Is.EqualTo(Vector2.zero), "방향키 입력 전 걷기 입력");
            if (m.joystickPivot != null)
                Assert.That(m.joystickPivot.GetComponentsInChildren<Collider>(true), Is.Empty, "Main 레버 외형 콜라이더");
            var beforeClaw = session.player.transform.position;
            var priorDrift = beforeClaw - front;
            Assert.That(new Vector2(priorDrift.x, priorDrift.z).magnitude, Is.LessThan(0.01f),
                $"방향키 입력 전 수평 이동. prior drift={priorDrift:F4}");
            if (Mathf.Abs(priorDrift.y) >= 0.01f)
                Debug.Log($"[MainFlow] vertical drift before claw input={priorDrift.y:F4}m; skin={session.player.Controller.skinWidth:F4}m");
            var gantryBefore = m.transform.InverseTransformPoint(m.gantryBody.position);
            session.input.SimulatedClaw = Vector2.right;
            yield return new WaitForSeconds(0.5f);
            Assert.That(m.GantrySpeed, Is.GreaterThan(0.01f), "집게가 방향키 입력으로 움직이지 않음");
            var playerDelta = session.player.transform.position - beforeClaw;
            Assert.That(session.player.MoveInput, Is.EqualTo(Vector2.zero), "방향키를 누르는 중 걷기 입력");
            Assert.That(playerDelta.magnitude, Is.LessThan(0.01f),
                $"방향키가 플레이어를 움직임. input-window delta={playerDelta:F4}; prior drift={priorDrift:F4}; " +
                $"grounded={session.player.Controller.isGrounded}");
            var gantryDelta = m.transform.InverseTransformPoint(m.gantryBody.position) - gantryBefore;
            Assert.That(gantryDelta.x, Is.GreaterThan(0.02f), "기계 기준 오른쪽으로 움직여야 함");
            Assert.That(gantryDelta.z, Is.EqualTo(0f).Within(0.02f), "고개 방향이 집게 입력을 회전시키면 안 됨");
            session.input.SimulatedClaw = Vector2.zero;
            session.PressDrop();
            Assert.AreNotEqual(ClawState.Moving, m.State);
            yield return WaitUntilOrTimeout(() => m.State == ClawState.Idle, 40f);
            Assert.AreEqual(ClawState.Idle, m.State, "한 판이 끝나지 않음");

            // 7) 인형이 출구로 떨어지면 성공 카운트 증가(장면 속 인형 하나를 출구 위로 옮김)
            int before = session.SuccessCount;
            // 긴 인형(토끼·쿠션)은 구멍에 걸칠 수 있어(실제 기계의 턱 걸림) 항상 공 인형을 똑바로 놓는다.
            Prize prize = null;
            foreach (var pz in UnityEngine.Object.FindObjectsByType<Prize>())
                if (pz.Definition != null && pz.Definition.shape == PrizeShape.Ball && !pz.Won) { prize = pz; break; }
            Assert.IsNotNull(prize, "공 인형이 없음");
            prize.Body.rotation = Quaternion.identity;
            prize.Body.angularVelocity = Vector3.zero;
            var exit = ClawMachineBuilder.ExitCenter;
            var root = m.transform;
            prize.Body.position = root.TransformPoint(new Vector3(exit.x, ClawMachineBuilder.FloorY + 0.15f, exit.y));
            prize.Body.linearVelocity = Vector3.zero;
            yield return WaitUntilOrTimeout(() => session.SuccessCount > before, 3f);
            Assert.AreEqual(before + 1, session.SuccessCount, "성공 카운트가 오르지 않음");
            Time.timeScale = 1f;

            // 8) Esc로 기계에서 물러나 다시 걷기
            _escapeKeyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(_escapeKeyboard, new KeyboardState(Key.Escape));
            yield return WaitUntilOrTimeout(() => session.Mode == SessionMode.Walking, 1f);
            Assert.That(_escapeKeyboard.escapeKey.isPressed, Is.True, "Escape 이벤트가 테스트 키보드에 전달되지 않음");
            Assert.AreEqual(SessionMode.Walking, session.Mode);
            Assert.IsFalse(rig.AtMachine);
            var before8 = session.player.transform.position;
            session.input.SimulatedMove = new Vector2(0f, -1f);
            yield return new WaitForSeconds(0.3f);
            session.input.SimulatedMove = Vector2.zero;
            Assert.That(Vector3.Distance(before8, session.player.transform.position), Is.GreaterThan(0.1f), "나간 뒤 걷지 못함");

            // 9) 판이 없을 때 기계에서 걸어 멀어지면 저절로 기계에서 물러난다
            session.player.Teleport(session.standPoint.position, Quaternion.identity);
            yield return null;
            Assert.IsTrue(session.EnterMachine());
            yield return WaitUntilOrTimeout(() => m.State == ClawState.Moving, 2.5f);
            Time.timeScale = 3f;
            session.PressDrop();
            yield return WaitUntilOrTimeout(() => m.State == ClawState.Idle, 40f);
            Time.timeScale = 1f;
            session.input.SimulatedMove = new Vector2(0f, -1f);
            yield return WaitUntilOrTimeout(() => session.Mode == SessionMode.Walking, 3f);
            session.input.SimulatedMove = Vector2.zero;
            Assert.AreEqual(SessionMode.Walking, session.Mode, "멀어져도 기계에서 안 빠짐");
        }

        /// <summary>메인 기계 단계별 소리, 매장 BGM 하나(2D), 룸톤이 씬에 연결되어 재생된다.</summary>
        [UnityTest]
        public IEnumerator MainScene_AudioWired()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            // 기계가 여러 대라 아무 ClawAudio가 아니라 플레이어가 처음 서는 메인 기계의 것을 쓴다.
            var mainMachine = UnityEngine.Object.FindAnyObjectByType<GameSession>().machine;
            var audio = System.Array.Find(UnityEngine.Object.FindObjectsByType<ClawAudio>(), a => a.machine == mainMachine);
            Assert.IsNotNull(audio);
            foreach (var (name, clip) in new (string, AudioClip)[]
                     {
                         ("motor", audio.motorLoop), ("rope", audio.ropeLoop), ("start", audio.roundStart), ("press", audio.dropPress),
                         ("drop", audio.prizeDrop), ("success", audio.success), ("lose", audio.lose)
                     })
                Assert.IsNotNull(clip, $"{name} 클립 없음");
            Assert.AreNotSame(audio.motorLoop, audio.ropeLoop, "이동·하강 모터가 같은 소리");
            Assert.IsNull(audio.attractMusic, "메인 기계가 따로 음악을 틀면 안 됨");
            Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType<RoomTone>(), "룸톤 없음");
            var music = UnityEngine.Object.FindObjectsByType<ShopMusic>();
            Assert.AreEqual(1, music.Length, "매장 BGM은 하나여야 함");
            Assert.That(music[0].playlist.Length, Is.GreaterThanOrEqualTo(1));
            yield return null;
            Assert.IsNotNull(music[0].Current);
            Assert.IsTrue(music[0].Current.isPlaying, "매장 BGM이 재생되지 않음");
            Assert.That(music[0].SpeakerCount, Is.GreaterThanOrEqualTo(2), "천장 스피커가 2개 미만");
            foreach (var speaker in music[0].speakers)
                Assert.That(speaker.position.y, Is.GreaterThan(2.3f), "BGM 스피커가 천장에 있지 않음");
            foreach (var cm in UnityEngine.Object.FindObjectsByType<ClawMachine>())
            {
                var machine = cm.transform.position;
                foreach (var speaker in music[0].speakers)
                    Assert.That(Vector3.Distance(new Vector3(speaker.position.x, 0, speaker.position.z), new Vector3(machine.x, 0, machine.z)),
                        Is.GreaterThan(1.5f), $"BGM 스피커가 기계 위에 있음: {cm.name}");
            }
            Assert.That(music[0].Current.spatialBlend, Is.InRange(0.3f, 0.7f), "천장 스피커 소리는 반쯤만 3D여야 함");

            // 판을 시작하면 기계에서 빠라라라 밤빠 멜로디가 나온다
            Assert.IsNotNull(audio.startJingle);
            Assert.IsNotNull(audio.winJingle);
            var session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            session.player.Teleport(session.standPoint.position, Quaternion.identity);
            yield return null;
            foreach (var (name, clip) in new (string, AudioClip)[]
                     {
                         ("coin", audio.coinInsert), ("credit", audio.creditBeep), ("whoosh", audio.startWhoosh), ("tick", audio.dropBeep), ("thud", audio.landThud),
                         ("startJingle", audio.startJingle), ("tune", audio.machineTune), ("winJingle", audio.winJingle)
                     })
                Assert.IsNotNull(clip, $"{name} 클립 없음");
            // 저작권 있는 음원은 쓰지 않는다: 시작 멜로디·기계 음악은 코드로 만든 원곡
            Assert.AreEqual("start_chime", audio.startJingle.name);
            Assert.AreEqual("machine_tune", audio.machineTune.name);

            // 동전 → 띠링 → 시작 멜로디 → 판 중 기계 음악
            session.GiveCoins(1);
            Assert.IsTrue(session.EnterMachine());
            yield return null;
            Assert.IsFalse(audio.JinglePlaying, "동전 소리 전에 멜로디가 먼저 나옴");
            yield return WaitUntilOrTimeout(() => audio.JinglePlaying, 2.5f);
            Assert.IsTrue(audio.JinglePlaying, "동전 투입 뒤 시작 멜로디가 안 나옴");
            yield return WaitUntilOrTimeout(() => audio.TunePlaying, 4f);
            Assert.IsTrue(audio.TunePlaying, "시작 멜로디 뒤 기계 음악이 안 나옴");

            // 틱 → 음악 멈춤 → 슈우웅(음이 내려감) → 쿵 → 윈치 위이잉(음이 올라감) → 쿠구구궁
            var m = session.machine;
            session.PressDrop();
            yield return WaitUntilOrTimeout(() => audio.ChipActive, 0.5f);
            Assert.IsTrue(audio.ChipActive, "하강 전자음이 안 나옴");
            float f1 = audio.ChipFrequency;
            yield return new WaitForSeconds(0.5f);
            Assert.That(audio.ChipFrequency, Is.LessThan(f1 - 50f), "하강음 음높이가 내려가지 않음");
            Assert.IsFalse(audio.TunePlaying, "하강해도 기계 음악이 계속 나옴");
            yield return WaitUntilOrTimeout(() => m.State == ClawState.Ascending, 10f);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(audio.WinchActive, "상승 윈치 소리가 안 나옴");
            Assert.IsFalse(audio.ChipActive, "상승 중에 칩 전자음이 남아 있음");
            float r1 = audio.WinchPitch;
            yield return new WaitForSeconds(0.5f);
            if (m.State == ClawState.Ascending)
                Assert.That(audio.WinchPitch, Is.GreaterThan(r1 + 0.03f), "윈치 음높이가 올라가지 않음");
            // 인형을 들고 출구로 옮길 때 '쿠구구궁'
            yield return WaitUntilOrTimeout(() => m.State == ClawState.MovingToExit, 6f);
            yield return WaitUntilOrTimeout(() => audio.RumbleActive, 1.5f);
            Assert.IsTrue(audio.RumbleActive, "출구로 옮길 때 '쿠구구궁'이 안 나옴");
        }

        /// <summary>입구 쪽 시작 위치에서 앞으로만 걸어도 기계 줄에 막히지 않고 메인 기계 앞에 닿는다.</summary>
        [UnityTest]
        public IEnumerator MainScene_WalkFromEntrance_ReachesMachine()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            var session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            Assert.IsNotNull(session);
            Assert.IsFalse(session.CanInteract, "시작 위치에서 바로 상호작용 가능");
            var animator = session.player.animator;
            Assert.IsNotNull(animator, "플레이어 애니메이터 없음(빨간 재킷 캐릭터 모델 미장착)");
            session.input.SimulatedMove = new Vector2(0f, 1f);
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Walk"), "걷는 중 Walk 상태가 아님");
            yield return WaitUntilOrTimeout(() => session.CanInteract, 10f);
            session.input.SimulatedMove = Vector2.zero;
            Assert.IsTrue(session.CanInteract, $"메인 기계 앞에 닿지 못함: {session.player.transform.position}");
            Assert.IsTrue(session.EnterMachine());
        }

        /// <summary>지폐 교환기 앞에서 E를 누르면 1000원이 동전 1개가 된다. 돈이 모자라면 안 바뀐다.</summary>
        [UnityTest]
        public IEnumerator MainScene_BillChanger_SellsCoins()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            var session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            Assert.IsNotNull(session.billChanger, "지폐 교환기 연결 안 됨");
            Assert.IsNotNull(session.machine.coinSlot, "동전 투입구 없음");
            Assert.IsNotNull(session.changer, "지폐 교환기 동작 컴포넌트 없음");
            Assert.IsNotNull(session.changer.billSlot, "지폐 투입구 없음");
            Assert.IsNotNull(session.changer.tray, "동전 받이 없음");
            var front = session.billChanger.TransformPoint(new Vector3(0, 0, -0.6f));
            var face = Quaternion.LookRotation(Vector3.ProjectOnPlane(session.billChanger.position - front, Vector3.up));
            session.player.Teleport(new Vector3(front.x, session.player.transform.position.y, front.z), face);
            yield return null;
            Assert.IsTrue(session.NearChanger, "교환기 앞인데 상호작용이 안 됨");
            int money = session.Money;
            // 지폐를 넣으면 손이 지폐를 밀어 넣고 → 기계가 빨아들이고 → 코인이 받이로 나온다
            Assert.IsTrue(session.Interact());
            Assert.AreEqual(money - session.coinPrice, session.Money);
            Assert.AreEqual(0, session.Coins, "애니메이션 전에 코인이 먼저 나옴");
            Assert.IsTrue(session.Exchanging || session.coinHand.Busy);
            yield return WaitUntilOrTimeout(() => session.Coins == 1, 4f);
            Assert.AreEqual(1, session.Coins, "지폐를 넣었는데 코인이 안 나옴");
            Time.timeScale = 4f;
            while (session.Money >= session.coinPrice)
            {
                yield return WaitUntilOrTimeout(() => !session.Exchanging && !session.coinHand.Busy, 5f);
                Assert.IsTrue(session.BuyCoin(), "교환이 끝났는데 다시 바꿀 수 없음");
            }
            yield return WaitUntilOrTimeout(() => !session.Exchanging && !session.coinHand.Busy, 5f);
            Time.timeScale = 1f;
            Assert.AreEqual(session.startMoney / session.coinPrice, session.Coins);
            int coins = session.Coins;
            Assert.IsFalse(session.BuyCoin(), "돈이 없는데 동전이 나옴");
            Assert.AreEqual(coins, session.Coins);
        }
    
        [UnityTest]
        public IEnumerator MainScene_CoinHand_ArmCaptures()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("PNG 캡처에는 그래픽 장치가 필요합니다. -nographics 없이 실행하세요.");

            _previousCaptureDeltaTime = Time.captureDeltaTime;
            const int captureFrameRate = 60;
            Time.captureFramerate = captureFrameRate;
            Time.timeScale = 1f;
            string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));
            Directory.CreateDirectory(directory);

            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            var session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            Assert.IsNotNull(session);
            var main = session.machine;
            Assert.IsNotNull(main);
            var stand = main.standPoint.position;
            var faceMachine = Quaternion.LookRotation(Vector3.ProjectOnPlane(main.transform.position - stand, Vector3.up));
            session.player.Teleport(new Vector3(stand.x, session.player.transform.position.y, stand.z), faceMachine);
            yield return null;
            Assert.IsTrue(session.CanInteract, "메인 기계 앞에서 플레이할 수 없음");
            Assert.AreSame(main, session.machine);
            session.GiveCoins(1);
            yield return CaptureHandSequence(session, session.EnterMachine, false, captureFrameRate, directory);

            // 교환기는 걷는 상태의 새 세션에서 사용한다.
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            Assert.IsNotNull(session);
            Assert.IsNotNull(session.billChanger);
            var front = session.billChanger.TransformPoint(new Vector3(0, 0, -0.6f));
            var faceChanger = Quaternion.LookRotation(Vector3.ProjectOnPlane(session.billChanger.position - front, Vector3.up));
            session.player.Teleport(new Vector3(front.x, session.player.transform.position.y, front.z), faceChanger);
            yield return null;
            Assert.IsTrue(session.NearChanger, "지폐 교환기 앞에서 교환할 수 없음");
            yield return CaptureHandSequence(session, session.BuyCoin, true, captureFrameRate, directory);
            yield return WaitUntilOrTimeout(() => !session.Exchanging && !session.coinHand.Busy, 5f);
            Assert.AreEqual(1, session.Coins, "지폐 교환이 끝났는데 동전이 없음");
        }

        static IEnumerator CaptureHandSequence(GameSession session, Func<bool> begin, bool bill, int frameRate, string directory)
        {
            var coinHand = session.coinHand;
            var eye = session.cameraRig.eye;
            Assert.IsNotNull(coinHand);
            Assert.IsNotNull(eye);
            string prefix = bill ? "hand_bill" : "hand_coin";
            float pushDuration = bill ? coinHand.pushTime * 1.5f : coinHand.pushTime;
            int reachFrames = Mathf.CeilToInt(coinHand.reachTime * frameRate);
            int pushFrames = Mathf.CeilToInt(pushDuration * frameRate);
            int retractMidFrame = Mathf.CeilToInt(coinHand.retractTime * 0.5f * frameRate);
            int[] captureFrames = { (reachFrames + 1) / 2, reachFrames, reachFrames + pushFrames + retractMidFrame };

            int startFrame = Time.frameCount;
            Assert.IsTrue(begin(), $"{prefix} 투입 시작 실패");
            Assert.IsTrue(coinHand.Busy, $"{prefix} 손 애니메이션이 시작되지 않음");
            var hand = GameObject.Find("CoinHand");
            Assert.IsNotNull(hand);
            var sleeve = hand.transform.Find("Sleeve");
            var upperArm = hand.transform.Find("UpperArm");
            Assert.IsNotNull(upperArm, "위팔이 없음");
            var upperMesh = upperArm.GetComponent<MeshFilter>().sharedMesh.bounds;
            var palm = hand.transform.Find("Palm");
            var skinWrist = hand.transform.Find("Wrist");
            Assert.IsNotNull(sleeve);
            Assert.IsNotNull(palm);
            Assert.IsNotNull(skinWrist);
            var sleeveRenderer = sleeve.GetComponent<Renderer>();
            Assert.IsNotNull(sleeveRenderer);
            var sleeveMesh = sleeve.GetComponent<MeshFilter>().sharedMesh.bounds;
            var palmMesh = palm.GetComponent<MeshFilter>().sharedMesh.bounds;

            for (int i = 0; i < captureFrames.Length; i++)
            {
                // 첫 애니메이션 프레임은 begin()에서 즉시 실행된다.
                while (Time.frameCount < startFrame + captureFrames[i] - 1)
                    yield return null;
                // 이전 프레임의 LateUpdate(카메라와 팔뚝 배치)가 끝난 자세를 캡처한다.
                yield return new WaitForFixedUpdate();

                string path = Path.Combine(directory, $"{prefix}_{i + 1}.png");
                CaptureEyePng(eye, path);
                Assert.IsTrue(coinHand.Busy && sleeve.gameObject.activeInHierarchy && sleeveRenderer.enabled &&
                    !sleeveRenderer.forceRenderingOff, $"{path}: 팔뚝 렌더러가 비활성");
                var cuff = sleeve.TransformPoint(new Vector3(sleeveMesh.center.x, sleeveMesh.max.y, sleeveMesh.center.z));
                var elbow = sleeve.TransformPoint(new Vector3(sleeveMesh.center.x, sleeveMesh.min.y, sleeveMesh.center.z));
                var upperEnd = upperArm.TransformPoint(new Vector3(upperMesh.center.x, upperMesh.max.y, upperMesh.center.z));
                var shoulder = upperArm.TransformPoint(new Vector3(upperMesh.center.x, upperMesh.min.y, upperMesh.center.z));
                Assert.That(Vector3.Distance(cuff, skinWrist.position), Is.LessThanOrEqualTo(0.02f), $"{path}: 소매와 손목이 떨어짐");
                Assert.That(Vector3.Distance(upperEnd, elbow), Is.LessThan(0.002f), $"{path}: 위팔과 아래팔이 팔꿈치에서 떨어짐");
                // 팔 길이는 고정(늘어나지 않음)
                Assert.That(Vector3.Distance(elbow, cuff), Is.EqualTo(CoinHand.ForearmLength).Within(0.002f), $"{path}: 아래팔 길이가 늘어남");
                Assert.That(Vector3.Distance(shoulder, elbow), Is.EqualTo(CoinHand.UpperArmLength).Within(0.002f), $"{path}: 위팔 길이가 늘어남");
                // 어깨 끝은 화면 밖(몸에 붙은 팔)
                var vp = eye.WorldToViewportPoint(shoulder);
                Assert.IsTrue(vp.z < eye.nearClipPlane || vp.x > 1f || vp.x < 0f || vp.y < 0f || vp.y > 1f,
                    $"{path}: 어깨 끝이 화면 안에 보임 {vp}");

                // 소매의 가장 넓은 반지름으로 손바닥 중심까지의 시선 여유를 검사한다.
                var scale = sleeve.lossyScale;
                float sleeveRadius = Mathf.Max(Mathf.Max(sleeveMesh.extents.x * scale.x, sleeveMesh.extents.z * scale.z), upperMesh.extents.x * upperArm.lossyScale.x);
                var palmCenter = palm.TransformPoint(palmMesh.center);
                float sightlineDistance = Mathf.Min(SegmentDistance(eye.transform.position, palmCenter, elbow, cuff),
                    SegmentDistance(eye.transform.position, palmCenter, shoulder, elbow));
                Assert.That(sightlineDistance, Is.GreaterThan(sleeveRadius), $"{path}: 소매가 손바닥 중심으로 향하는 시선을 가림");
            }
        }

        static float SegmentDistance(Vector3 firstStart, Vector3 firstEnd, Vector3 secondStart, Vector3 secondEnd)
        {
            var first = firstEnd - firstStart;
            var second = secondEnd - secondStart;
            var normal = Vector3.Cross(first, second);
            float normalSquared = normal.sqrMagnitude;
            if (normalSquared > 1e-12f)
            {
                var betweenStarts = secondStart - firstStart;
                float firstT = Vector3.Dot(Vector3.Cross(betweenStarts, second), normal) / normalSquared;
                float secondT = Vector3.Dot(Vector3.Cross(betweenStarts, first), normal) / normalSquared;
                if (firstT >= 0f && firstT <= 1f && secondT >= 0f && secondT <= 1f)
                    return Mathf.Abs(Vector3.Dot(betweenStarts, normal)) / Mathf.Sqrt(normalSquared);
            }

            // 두 직선의 최근접점이 선분 밖에 있거나 평행하면 적어도 한쪽은 끝점이다.
            return Mathf.Min(
                DistanceToSegment(firstStart, secondStart, secondEnd),
                DistanceToSegment(firstEnd, secondStart, secondEnd),
                DistanceToSegment(secondStart, firstStart, firstEnd),
                DistanceToSegment(secondEnd, firstStart, firstEnd));
        }

        static float DistanceToSegment(Vector3 point, Vector3 start, Vector3 end)
        {
            var segment = end - start;
            float lengthSquared = segment.sqrMagnitude;
            if (lengthSquared == 0f) return Vector3.Distance(point, start);
            float t = Mathf.Clamp01(Vector3.Dot(point - start, segment) / lengthSquared);
            return Vector3.Distance(point, start + segment * t);
        }

        /// <summary>HUD가 보이는 화면을 상황별로 찍는다(UI 확인용). 걷기 / 기계 앞 / 플레이 중 / 교환기 앞.</summary>
        [UnityTest]
        public IEnumerator MainScene_HudCaptures()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            var session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            var eye = session.cameraRig.eye;
            var canvas = session.hud.GetComponent<Canvas>();
            string directory = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots");
            Directory.CreateDirectory(directory);

            IEnumerator Shot(string name)
            {
                yield return null;
                yield return null;
                var mode = canvas.renderMode;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = eye;
                canvas.planeDistance = 0.1f;
                Canvas.ForceUpdateCanvases();
                CaptureEyePng(eye, Path.Combine(directory, name));
                canvas.renderMode = mode;
                canvas.worldCamera = null;
            }

            yield return Shot("hud_walk.png");

            session.player.Teleport(session.standPoint.position, Quaternion.LookRotation(Vector3.ProjectOnPlane(session.machine.transform.position - session.standPoint.position, Vector3.up)));
            yield return null;
            yield return Shot("hud_near_machine.png");

            session.GiveCoins(2);
            Assert.IsTrue(session.EnterMachine());
            yield return WaitUntilOrTimeout(() => session.machine.State == ClawState.Moving, 4f);
            yield return Shot("hud_playing.png");

            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            eye = session.cameraRig.eye;
            canvas = session.hud.GetComponent<Canvas>();
            var front = session.billChanger.TransformPoint(new Vector3(0, 0, -0.6f));
            session.player.Teleport(new Vector3(front.x, session.player.transform.position.y, front.z),
                Quaternion.LookRotation(Vector3.ProjectOnPlane(session.billChanger.position - front, Vector3.up)));
            yield return null;
            yield return Shot("hud_changer.png");
        }

        static void CaptureEyePng(Camera eye, string path)
        {
            const int width = 1280;
            const int height = 720;
            var target = eye.targetTexture;
            var active = RenderTexture.active;
            var renderTexture = new RenderTexture(width, height, 24);
            Texture2D texture = null;
            try
            {
                eye.targetTexture = renderTexture;
                eye.Render();
                RenderTexture.active = renderTexture;
                texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                eye.targetTexture = target;
                RenderTexture.active = active;
                renderTexture.Release();
                UnityEngine.Object.Destroy(renderTexture);
                if (texture != null) UnityEngine.Object.Destroy(texture);
            }
        }

        /// <summary>
        /// 출구로 갈 때 대각선이 아니라 ㄴ자(옆 → 앞)로 가고, 꺾는 곳·출구에서 '탁' 멈춘다.
        /// </summary>
        [UnityTest]
        public IEnumerator MainScene_ExitPath_IsLShape_WithCornerStops()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            var session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            var m = session.machine;
            Assert.IsTrue(m.tuning.exitLShape);
            var stops = new List<float>();
            m.CornerStopped += v => stops.Add(v);
            Time.timeScale = 2f;
            Assert.IsTrue(m.StartRound());
            // 출구(왼쪽 앞)에서 멀리: 오른쪽 뒤로 보낸다
            m.SetMoveInput(new Vector2(1f, 1f));
            yield return new WaitForSeconds(1.2f);
            m.SetMoveInput(Vector2.zero);
            m.RequestDrop();
            yield return WaitUntilOrTimeout(() => m.State == ClawState.MovingToExit, 20f);
            Assert.AreEqual(ClawState.MovingToExit, m.State);
            Vector3 Local() => m.transform.InverseTransformPoint(m.gantryBody.position);
            var start = Local();
            var exit = m.exitLocal;
            Assert.That(Mathf.Abs(start.x - exit.x), Is.GreaterThan(0.1f), "시작이 출구 줄과 너무 가까움");
            Assert.That(Mathf.Abs(start.z - exit.y), Is.GreaterThan(0.1f), "시작이 출구 행과 너무 가까움");
            int offPath = 0, samples = 0;
            while (m.State == ClawState.MovingToExit)
            {
                yield return new WaitForFixedUpdate();
                var p = Local();
                samples++;
                // ㄴ자: 첫 구간은 z가 시작 그대로, 둘째 구간은 x가 출구 줄 그대로
                bool firstLeg = Mathf.Abs(p.z - start.z) < 0.004f;
                bool secondLeg = Mathf.Abs(p.x - exit.x) < 0.004f;
                if (!firstLeg && !secondLeg) offPath++;
            }
            Time.timeScale = 1f;
            Assert.That(samples, Is.GreaterThan(10));
            Assert.AreEqual(0, offPath, $"출구로 대각선으로 감({offPath}/{samples})");
            Assert.That(stops.Count, Is.EqualTo(2), "꺾는 곳과 출구에서 '탁' 멈춰야 함");
            Assert.That(stops[0], Is.GreaterThan(0.1f), "꺾는 곳에서 브레이크를 걸고 멈춤");
            Assert.IsNotNull(m.clawAudio.cornerStop, "'탁' 소리 없음");
        }

        [UnityTest]
        public IEnumerator MainScene_IdleShop_PhysicsSleeps_AndFrameBudget()
        {
            const float mechanismSettleSeconds = 3f;
            const float sampleSeconds = 3f;
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;

            var session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            Assert.IsNotNull(session);
            Assert.IsNotNull(session.machine, "현재 기계가 연결되지 않음");
            Assert.That(session.machines, Has.Length.EqualTo(29));
            yield return new WaitForSecondsRealtime(mechanismSettleSeconds);

            var prizeBodies = new List<Rigidbody>();
            int mechanismBodies = 0;
            int awakeMechanismBodies = 0;
            foreach (var machine in session.machines)
            {
                if (machine == session.machine) continue;
                Assert.AreEqual(ClawState.Idle, machine.State);
                foreach (var body in machine.GetComponentsInChildren<Rigidbody>())
                {
                    if (body.TryGetComponent<Prize>(out _))
                    {
                        prizeBodies.Add(body);
                        continue;
                    }
                    mechanismBodies++;
                    if (!body.IsSleeping()) awakeMechanismBodies++;
                }
            }
            Assert.That(mechanismBodies, Is.GreaterThan(0));
            Assert.That(prizeBodies, Is.Not.Empty);

            int frames = 0;
            int totalFixedSteps = 0;
            int maxFixedSteps = 0;
            double totalFrameTime = 0d;
            float maxFrameTime = 0f;
            double start = Time.realtimeSinceStartupAsDouble;
            double previousFixedTime = Time.fixedTimeAsDouble;
            do
            {
                yield return null;
                float frameTime = Time.unscaledDeltaTime;
                double fixedTime = Time.fixedTimeAsDouble;
                // The fixed clock advances once per FixedUpdate at the configured timestep.
                int fixedSteps = (int)Math.Round((fixedTime - previousFixedTime) / Time.fixedDeltaTime);
                previousFixedTime = fixedTime;
                frames++;
                totalFrameTime += frameTime;
                maxFrameTime = Mathf.Max(maxFrameTime, frameTime);
                totalFixedSteps += fixedSteps;
                maxFixedSteps = Mathf.Max(maxFixedSteps, fixedSteps);
            }
            while (Time.realtimeSinceStartupAsDouble - start < sampleSeconds);

            // 프레임을 측정하는 3초 동안 인형이 더 정착하도록 둔다.
            int awakePrizeBodies = 0;
            foreach (var body in prizeBodies)
                if (!body.IsSleeping()) awakePrizeBodies++;
            double awakePrizeFraction = (double)awakePrizeBodies / prizeBodies.Count;
            Debug.Log(FormattableString.Invariant(
                $"[IdleShop] mechanism awake after 3s: {awakeMechanismBodies}/{mechanismBodies}; prizes awake after 6s: {awakePrizeBodies}/{prizeBodies.Count} ({awakePrizeFraction:P1}); frames over 3s: {frames}; frame avg/max: {1000d * totalFrameTime / frames:F2}/{1000f * maxFrameTime:F2} ms; fixed steps/frame avg/max: {(double)totalFixedSteps / frames:F2}/{maxFixedSteps}; maximumDeltaTime: {Time.maximumDeltaTime:F3} s"));
            Assert.That(awakeMechanismBodies, Is.Zero, "대기 3초 뒤 깨어 있는 집게·손가락·갠트리가 있음");
            Assert.AreEqual(0, session.SuccessCount, "플레이하지 않았는데 성공 수가 올라감(자리 잡던 인형이 출구로 떨어진 것을 셈)");
            Assert.That(awakePrizeFraction, Is.LessThanOrEqualTo(0.10d), "대기 6초 뒤 인형의 10%를 초과해 깨어 있음");
        }

        /// <summary>
        /// 매장의 모든 기계가 실제로 작동한다: 한 판 시작 → 이동 → 하강 → 잡기 → 상승 → 출구 이동/놓기 → 복귀 → 대기.
        /// 그리고 메인이 아닌 기계도 걸어가서 코인을 넣으면 그 기계로 판이 시작된다.
        /// </summary>
        [UnityTest]
        public IEnumerator MainScene_AllMachines_PlayFullRound()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            var session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            var machines = session.machines;
            Assert.That(machines.Length, Is.GreaterThanOrEqualTo(20), "뽑기방 기계 수가 너무 적음");
            var seen = new Dictionary<ClawMachine, HashSet<ClawState>>();
            foreach (var m in machines)
            {
                Assert.IsNotNull(m.standPoint, $"{m.name} 서는 자리 없음");
                Assert.IsNotNull(m.coinSlot, $"{m.name} 동전 투입구 없음");
                Assert.IsNotNull(m.clawAudio, $"{m.name} 소리 없음");
                Assert.That(m.GetComponentsInChildren<Prize>().Length, Is.GreaterThan(5), $"{m.name} 인형이 없음");
                Assert.AreEqual(ClawState.Idle, m.State, $"{m.name} 대기 상태가 아님");
                var set = new HashSet<ClawState>();
                seen[m] = set;
                m.StateChanged += (_, next) => set.Add(next);
            }
            // 기계 앞자리끼리 겹치지 않고, 앞자리에 서면 그 기계를 바라본다
            for (int i = 0; i < machines.Length; i++)
            for (int j = i + 1; j < machines.Length; j++)
                Assert.That(Vector3.Distance(machines[i].standPoint.position, machines[j].standPoint.position), Is.GreaterThan(0.3f),
                    $"{machines[i].name}와 {machines[j].name} 앞자리가 겹침");

            Time.timeScale = 3f;
            for (int i = 0; i < machines.Length; i++)
                Assert.IsTrue(machines[i].StartRound(), $"{machines[i].name} 판 시작 실패");
            for (int i = 0; i < machines.Length; i++)
                machines[i].SetMoveInput(new Vector2((i % 3) - 1f, (i % 2) * 2f - 1f));
            yield return new WaitForSeconds(0.6f);
            for (int i = 0; i < machines.Length; i++)
            {
                Assert.That(machines[i].GantrySpeed, Is.GreaterThan(0.01f), $"{machines[i].name} 집게가 안 움직임");
                machines[i].SetMoveInput(Vector2.zero);
                Assert.IsTrue(machines[i].RequestDrop(), $"{machines[i].name} 하강 실패");
            }
            yield return WaitUntilOrTimeout(() => System.Array.TrueForAll(machines, m => m.State == ClawState.Idle), 60f);
            Time.timeScale = 1f;
            foreach (var m in machines)
            {
                Assert.AreEqual(ClawState.Idle, m.State, $"{m.name} 판이 끝나지 않음");
                foreach (var st in new[] { ClawState.Descending, ClawState.Grabbing, ClawState.Ascending, ClawState.Returning })
                    Assert.IsTrue(seen[m].Contains(st), $"{m.name}가 {st} 단계를 거치지 않음");
            }

            // 메인이 아닌 기계도 걸어가서 코인을 넣으면 그 기계로 시작된다
            var other = System.Array.Find(machines, m => m != session.machine && m.name.StartsWith("ClawMachine_"));
            Assert.IsNotNull(other);
            var stand = other.standPoint.position;
            var faceOther = Quaternion.LookRotation(Vector3.ProjectOnPlane(other.transform.position - stand, Vector3.up));
            session.player.Teleport(new Vector3(stand.x, session.player.transform.position.y, stand.z), faceOther);
            yield return null;
            yield return null;
            Assert.IsTrue(session.CanInteract, $"{other.name} 앞인데 상호작용이 안 됨");
            Assert.AreSame(other, session.machine, "바라보는 기계가 선택되지 않음");
            session.GiveCoins(1);
            Assert.IsTrue(session.EnterMachine());
            yield return WaitUntilOrTimeout(() => other.State == ClawState.Moving, 3f);
            Assert.AreEqual(ClawState.Moving, other.State, $"{other.name}에 코인을 넣었는데 시작되지 않음");
            Assert.AreEqual(session.playsPerCoin - 1, session.Credits);
        }
    }
}
