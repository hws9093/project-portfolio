using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Claw.EditorTools
{
    /// <summary>1인칭 시작 시점, 기계 앞, 가까이 보기, 입구 전경을 PNG로 저장한다.</summary>
    public static class ClawScreenshots
    {
        [MenuItem("Claw/3. 시점 스크린샷 저장")]
        public static void Capture()
        {
            EditorSceneManager.OpenScene(ClawSceneBuilder.ScenePath, OpenSceneMode.Single);
            var cam = Camera.main;
            var rig = Object.FindAnyObjectByType<CameraRig>();
            var player = Object.FindAnyObjectByType<PlayerController>();
            var session = Object.FindAnyObjectByType<GameSession>();
            if (cam == null || rig == null || player == null || session == null || session.standPoint == null)
                throw new System.InvalidOperationException("1인칭 카메라가 포함된 메인 씬을 먼저 재생성하세요.");

            var previousPose = new Pose(cam.transform.position, cam.transform.rotation);
            float previousFov = cam.fieldOfView;
            Directory.CreateDirectory("Screenshots");
            // 시작 위치에서 앞을 본 1인칭
            var startPose = rig.EyePose(player.transform.position, player.transform.eulerAngles.y, 4f, 0f);
            // 기계 앞에 서서 내려다본 시점과, 가까이 보기 키를 눌러 숙인 시점
            var stand = session.standPoint.position;
            var toMachine = session.machine.transform.position - stand;
            float yaw = Mathf.Atan2(toMachine.x, toMachine.z) * Mathf.Rad2Deg;
            var standPose = rig.EyePose(stand, yaw, 24f, 0f);
            var closePose = rig.EyePose(stand, yaw, 34f, 1f);
            // 입구 안쪽에서 본 매장 전경
            var entrance = new Vector3(0, 1.7f, ClawSceneBuilder.ShopFrontZ + 0.35f);
            var overviewPose = new Pose(entrance, Quaternion.LookRotation(new Vector3(0, 1.0f, 1.2f) - entrance));
            // 입구 한쪽 구석에서 대각선으로 본 매장(기계 줄·섬 배치 확인)
            var corner = new Vector3(ClawSceneBuilder.ShopHalfWidth - 0.4f, 2.4f, ClawSceneBuilder.ShopFrontZ + 0.4f);
            var widePose = new Pose(corner, Quaternion.LookRotation(new Vector3(-1.5f, 0.6f, 3f) - corner));
            // 지폐 교환기 정면
            Pose changerPose = default;
            bool hasChanger = session.billChanger != null;
            if (hasChanger)
            {
                var ch = session.billChanger;
                var eyePos = ch.TransformPoint(new Vector3(0, 0, -1.35f));
                eyePos.y = 1.5f;
                changerPose = new Pose(eyePos, Quaternion.LookRotation(ch.TransformPoint(new Vector3(0, 0.9f, 0)) - eyePos));
            }
            try
            {
                Shot(cam, startPose, rig.baseFov, null);
                Shot(cam, startPose, rig.baseFov, "Screenshots/first_person.png");
                Shot(cam, standPose, rig.baseFov, "Screenshots/front.png");
                Shot(cam, closePose, rig.closeFov, "Screenshots/close.png");
                Shot(cam, overviewPose, 62f, "Screenshots/overview.png");
                Shot(cam, widePose, 70f, "Screenshots/shop_wide.png");
                if (hasChanger) Shot(cam, changerPose, 62f, "Screenshots/changer.png");
            }
            finally
            {
                cam.transform.SetPositionAndRotation(previousPose.position, previousPose.rotation);
                cam.fieldOfView = previousFov;
            }
            Debug.Log("[ClawScreenshots] 저장: " + Path.GetFullPath("Screenshots"));
            if (File.Exists(ClawSceneBuilder.ProloguePath)) CaptureNight();
            if (File.Exists(ClawSceneBuilder.ShopPath))
            {
                CaptureStageOne();
                CaptureStageThree();
            }
        }

        [MenuItem("Claw/10. 매장 새벽 스크린샷 저장")]
        public static void CaptureStageThree()
        {
            var scene = EditorSceneManager.OpenScene(ClawSceneBuilder.ShopPath, OpenSceneMode.Single);
            var run = Object.FindAnyObjectByType<ShopRun>();
            if (run.night == null) throw new System.InvalidOperationException("매장 씬을 다시 만드세요.");
            Directory.CreateDirectory("Screenshots");
            var cam = run.cameraRig.eye;
            var hud = run.hud;
            hud.Initialize();
            ShopCanvasMode(hud.Canvas, cam, 0.25f);
            try
            {
                var start = run.cameraRig.EyePose(hud.MorningSpawn, 0f, 0f, 0f);
                var state = GameState.NewGame(3);
                state.day = state.morningProcessedDay = BalanceConfig.FirstStoryGhostDay;
                const int cabinetIndex = 2;
                state.machines[cabinetIndex].prizes.Add(new PrizeState { uid = 1 });
                var cycle = new DayCycle(state, run.night.MainStory());
                cycle.MakeMorningPlan();
                cycle.EnterMorning();
                hud.ShowMorning(cycle, () => true);
                Shot(cam, start, 62f, "Screenshots/stage3_omen_report.png");
                hud.HideDialog();

                var phone = new ShopPhone(hud.transform, hud.font, cycle, () => { });
                phone.Open(PhoneApp.Tools);
                ShopCanvasMode(phone.Canvas, cam, 0.20f);
                Shot(cam, start, 62f, "Screenshots/stage3_shop_tools.png");
                phone.Close();

                cycle.Open();
                cycle.Tick(BalanceConfig.OpenSeconds);
                cycle.SettleClosing(true);
                state.tools.talisman = 0;
                hud.ShowClosing(cycle, () => true, () => true, () => { });
                Shot(cam, start, 62f, "Screenshots/stage3_warning_red.png");
                state.tools.talisman = 1;
                hud.ShowClosing(cycle, () => true, () => true, () => { });
                Shot(cam, start, 62f, "Screenshots/stage3_warning_yellow.png");
                cycle.ConfirmClosing();
                hud.HideDialog();

                run.lighting.SetNight(true);
                run.night.SetPresentationActive(true);
                void LightAt(Pose pose, float sightWeight)
                {
                    cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
                    Physics.SyncTransforms();
                    run.lighting.ApplyNightFlashlight(false, sightWeight);
                }
                LightAt(start, 0f);
                hud.Refresh(cycle, "V 보는 눈", "");
                hud.RefreshNightTools(cycle, -1);
                Shot(cam, start, 62f, "Screenshots/stage3_night.png");

                var art = run.night.ghosts[1];
                var stand = run.cabinets[cabinetIndex].machine.standPoint;
                Vector3 away = -stand.forward;
                Vector3 ghostPosition = stand.position + away * 0.55f;
                ghostPosition.y = 0.02f;
                var child = Object.Instantiate(art.model, run.night.presentationRoot.transform);
                var eye = ghostPosition + away * 2.25f + Vector3.up * 1.5f;
                child.transform.SetPositionAndRotation(ghostPosition, Quaternion.LookRotation(away));
                var childPose = new Pose(eye, Quaternion.LookRotation(child.transform.TransformPoint(art.eyeLocal) - eye));
                run.night.sight.sightVolume.weight = 1f;
                LightAt(childPose, 1f);
                Shot(cam, childPose, 57f, "Screenshots/stage3_child.png");
                child.SetActive(false);

                cam.transform.SetPositionAndRotation(childPose.position, childPose.rotation);
                run.night.ShowFace(art, run.lighting);
                run.night.awarenessVolume.weight = 1f;
                hud.Canvas.enabled = false;
                Shot(cam, childPose, 57f, "Screenshots/stage3_child_face.png");
                art.face.SetActive(false);
                hud.Canvas.enabled = true;
                run.night.awarenessVolume.weight = 0.3f;
                LightAt(childPose, 1f);

                var ghostId = state.night.roster.Single(ghost => ghost.status == GhostStatus.Active).ghostId;
                cycle.EvaluateNightFrame(exits: new[] { ghostId });
                hud.ShowSeal(state.tools.talisman, () => { });
                Shot(cam, childPose, 62f, "Screenshots/stage3_seal.png");

                cycle.EvaluateNightFrame(1f);
                run.night.SetPresentationActive(false);
                LightAt(childPose, 0f);
                hud.Refresh(cycle, "", "");
                hud.RefreshNightTools(cycle, -1);
                hud.ShowResult(cycle, () => true);
                Shot(cam, childPose, 62f, "Screenshots/stage3_result_fail.png");
            }
            finally
            {
                EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
            }
        }

        [MenuItem("Claw/8. 본편 하루 스크린샷 저장")]
        public static void CaptureStageOne()
        {
            var scene = EditorSceneManager.OpenScene(ClawSceneBuilder.ShopPath, OpenSceneMode.Single);
            var run = Object.FindAnyObjectByType<ShopRun>();
            var cam = run.cameraRig.eye;
            var hud = run.hud;
            hud.Initialize();
            hud.Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            hud.Canvas.worldCamera = cam;
            hud.Canvas.planeDistance = 0.25f;
            Directory.CreateDirectory("Screenshots");

            var cycle = new DayCycle(GameState.NewGame(0));
            cycle.PrepareMorning();
            cycle.MakeMorningPlan();
            cycle.EnterMorning();
            var eye = run.cameraRig.EyePose(hud.MorningSpawn, 0, 0, 0);
            hud.Refresh(cycle, "출입문 옆 스위치에서 E 개장", "");
            Shot(cam, eye, 62f, "Screenshots/stage1_morning.png");

            cycle.Open();
            hud.Canvas.enabled = false;
            var playMachine = run.cabinets[2].machine;
            var playPose = run.cameraRig.EyePose(playMachine.standPoint.position, playMachine.transform.eulerAngles.y, 0f, 0f, 1f);
            float playPitch = CameraRig.PlayFramingPitch(playMachine, playPose.position);
            playPose.rotation = Quaternion.Euler(playPitch, playMachine.transform.eulerAngles.y, 0f);
            cam.transform.SetPositionAndRotation(playPose.position, playPose.rotation);
            run.playHands.PoseAt(playMachine);
            Shot(cam, playPose, run.cameraRig.StanceFov, "Screenshots/stage1_play_stance.png");
            run.playHands.HideImmediately();
            var corner = new Vector3(3.8f, 2.3f, ClawSceneBuilder.ShopFrontZ + 0.6f);
            var wide = new Pose(corner, Quaternion.LookRotation(new Vector3(-0.8f, 1.0f, 1.8f) - corner));
            Shot(cam, wide, 74f, "Screenshots/stage1_shop.png");
            CaptureFrontRail(cam, run.cabinets[2], "Screenshots/stage1_rail_crane.png");
            CaptureFrontRail(cam, run.cabinets[0], "Screenshots/stage1_rail_mini.png");
            CapturePile(cam, run.cabinets[2], "Screenshots/stage1_pile_crane.png");
            CapturePile(cam, run.cabinets[0], "Screenshots/stage1_pile_mini.png");
            var guard = run.cabinets[2].machine.transform;
            var guardEye = guard.TransformPoint(new Vector3(-0.64f, 1.47f, -0.77f));
            var hole = ClawMachineBuilder.ExitCenter;
            var guardFocus = guard.TransformPoint(new Vector3(hole.x + 0.04f, ClawMachineBuilder.FloorY + 0.07f, hole.y));
            Shot(cam, new Pose(guardEye, Quaternion.LookRotation(guardFocus - guardEye)), 39f, "Screenshots/stage1_exit_guard.png");
            var guardCloseEye = guard.TransformPoint(new Vector3(-0.04f, 1.27f, -0.68f));
            var guardCloseFocus = guard.TransformPoint(new Vector3(-0.26f, ClawMachineBuilder.FloorY + 0.07f, -0.25f));
            Shot(cam, new Pose(guardCloseEye, Quaternion.LookRotation(guardCloseFocus - guardCloseEye)), 38f,
                "Screenshots/stage1_exit_guard_close.png");
            hud.Canvas.enabled = true;
            cycle.Tick(BalanceConfig.OpenSeconds);
            cycle.SettleClosing(true);
            cycle.ConfirmClosing();
            run.lighting.SetNight(true);
            hud.Refresh(cycle, "문 옆 스위치에서 나갈 수 있어요", "");
            Shot(cam, eye, 62f, "Screenshots/stage1_night.png");

            cycle.FinishQuietNight();
            hud.Refresh(cycle, "", "");
            hud.ShowResult(cycle, cycle.NextMorning);
            Shot(cam, eye, 62f, "Screenshots/stage1_result.png");
            // Reload the scene to discard the capture-only camera, lighting and UI changes.
            EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
        }

        static void CapturePile(Camera camera, ShopPrizes cabinet, string path)
        {
            var machine = cabinet.machine.transform;
            var eye = machine.TransformPoint(new Vector3(0f, 1.47f, -1.26f));
            var focus = machine.TransformPoint(new Vector3(0f, 1.13f, 0f));
            Shot(camera, new Pose(eye, Quaternion.LookRotation(focus - eye)), 48f, path);
        }

        [MenuItem("Claw/11. 손님과 휴대폰 스크린샷 저장")]
        public static void CaptureStageTwo()
        {
            var run = Object.FindAnyObjectByType<ShopRun>();
            if (!Application.isPlaying || run?.Cycle?.Phase != DayPhase.Open || run.Customers.PeopleInside == 0 || run.IsPaused)
                throw new System.InvalidOperationException("영업 중 손님이 들어온 뒤 스크린샷을 저장하세요.");

            var cam = run.cameraRig.eye;
            var previousPose = new Pose(cam.transform.position, cam.transform.rotation);
            float previousFov = cam.fieldOfView;
            var hud = run.hud.Canvas;
            var phone = run.Phone.Canvas;
            bool hadPhone = run.Phone.IsOpen;
            var previousApp = run.Phone.App;
            var oldHud = CanvasSettings(hud);
            var oldPhone = CanvasSettings(phone);
            Directory.CreateDirectory("Screenshots");
            try
            {
                ShopCanvasMode(hud, cam, 0.32f);
                ShopCanvasMode(phone, cam, 0.25f);
                run.ClosePhone();
                var corner = new Vector3(3.65f, 2.2f, ClawSceneBuilder.ShopFrontZ + 0.63f);
                var wide = new Pose(corner, Quaternion.LookRotation(new Vector3(-0.8f, 1.15f, 1.9f) - corner));
                Shot(cam, wide, 74f, "Screenshots/stage2_customers.png");
                run.OpenPhone(PhoneApp.Ledger);
                Shot(cam, wide, 74f, "Screenshots/stage2_ledger.png");
                run.OpenPhone(PhoneApp.Bank);
                Shot(cam, wide, 74f, "Screenshots/stage2_bank.png");
            }
            finally
            {
                run.ClosePhone();
                if (hadPhone) run.OpenPhone(previousApp);
                (hud.renderMode, hud.worldCamera, hud.planeDistance) = oldHud;
                (phone.renderMode, phone.worldCamera, phone.planeDistance) = oldPhone;
                cam.transform.SetPositionAndRotation(previousPose.position, previousPose.rotation);
                cam.fieldOfView = previousFov;
            }
        }

        public static void CaptureCustomerQueue(Camera camera, Vector3 eye, Vector3 focus, string path)
        {
            var previous = new Pose(camera.transform.position, camera.transform.rotation);
            float previousFov = camera.fieldOfView;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            try { Shot(camera, new Pose(eye, Quaternion.LookRotation(focus - eye)), 59f, path); }
            finally
            {
                camera.transform.SetPositionAndRotation(previous.position, previous.rotation);
                camera.fieldOfView = previousFov;
            }
        }

        public static void CaptureCustomerPose(Camera camera, CustomerPartyView party, Transform actors,
            Vector3 eye, Vector3 focus, string path)
        {
            var previous = new Pose(camera.transform.position, camera.transform.rotation);
            float previousFov = camera.fieldOfView;
            var snapshots = new List<(SkinnedMeshRenderer source, GameObject snapshot, Mesh mesh)>();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            try
            {
                // A manual Camera.Render can evaluate the live Animator again. Keep the sampled
                // post-LateUpdate geometry for this still and restore the live renderers afterward.
                foreach (var skin in actors.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!skin.enabled || skin.forceRenderingOff) continue;
                    var mesh = new Mesh();
                    var snapshot = new GameObject("자세 캡처 메시") { layer = skin.gameObject.layer };
                    snapshots.Add((skin, snapshot, mesh));
                    skin.BakeMesh(mesh, useScale: true);
                    snapshot.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                    snapshot.transform.localScale = skin.transform.lossyScale;
                    snapshot.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = snapshot.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = skin.sharedMaterials;
                    renderer.shadowCastingMode = skin.shadowCastingMode;
                    renderer.receiveShadows = skin.receiveShadows;
                    skin.forceRenderingOff = true;
                }
                var rotation = Quaternion.LookRotation(focus - eye);
                camera.transform.SetPositionAndRotation(eye, rotation);
                party.FaceCamera();
                Shot(camera, new Pose(eye, rotation), 52f, path);
            }
            finally
            {
                foreach (var (source, snapshot, mesh) in snapshots)
                {
                    source.forceRenderingOff = false;
                    Object.DestroyImmediate(snapshot);
                    Object.DestroyImmediate(mesh);
                }
                camera.transform.SetPositionAndRotation(previous.position, previous.rotation);
                camera.fieldOfView = previousFov;
                party.FaceCamera();
            }
        }

        static (RenderMode, Camera, float) CanvasSettings(Canvas canvas) =>
            (canvas.renderMode, canvas.worldCamera, canvas.planeDistance);

        static void ShopCanvasMode(Canvas canvas, Camera camera, float distance)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = distance;
        }

        static void CaptureFrontRail(Camera camera, ShopPrizes cabinet, string path)
        {
            var machine = cabinet.machine.transform;
            var prize = cabinet.startingPrizes.First(piece => piece.Definition.shape == PrizeShape.Bunny);
            var oldPose = new Pose(prize.transform.position, prize.transform.rotation);
            var pose = PrizeMeshGeometry.FrontRailPose(machine, prize);
            var hidden = new System.Collections.Generic.List<Renderer>();
            try
            {
                prize.transform.SetPositionAndRotation(pose.position, pose.rotation);
                var front = prize.GetComponentsInChildren<Renderer>().First(renderer => renderer.enabled).bounds;
                foreach (var other in cabinet.startingPrizes)
                {
                    if (other == prize) continue;
                    foreach (var renderer in other.GetComponentsInChildren<Renderer>())
                    {
                        if (renderer.forceRenderingOff || !renderer.bounds.Intersects(front)) continue;
                        renderer.forceRenderingOff = true;
                        hidden.Add(renderer);
                    }
                }

                var eye = machine.TransformPoint(new Vector3(0.46f, 1.23f, -0.94f));
                var focus = machine.TransformPoint(new Vector3(0.27f, 0.90f, -0.37f));
                Shot(camera, new Pose(eye, Quaternion.LookRotation(focus - eye)), 41f, path);
            }
            finally
            {
                prize.transform.SetPositionAndRotation(oldPose.position, oldPose.rotation);
                foreach (var renderer in hidden) renderer.forceRenderingOff = false;
            }
        }

        /// <summary>새벽 프롤로그 씬의 플레이어 시점과 정산기 옆 CCTV를 찍는다.</summary>
        [MenuItem("Claw/6. 새벽 프롤로그 스크린샷 저장")]
        public static void CaptureNight()
        {
            EditorSceneManager.OpenScene(ClawSceneBuilder.ProloguePath, OpenSceneMode.Single);
            var cam = Camera.main;
            var rig = Object.FindAnyObjectByType<CameraRig>();
            var player = Object.FindAnyObjectByType<PlayerController>();
            var director = Object.FindAnyObjectByType<PrologueDirector>();
            var cctv = Object.FindAnyObjectByType<LoFiScreen>();
            if (cam == null || rig == null || player == null || director == null || director.haunted == null ||
                director.flashlight == null || director.flashlightBeam == null ||
                director.changer == null || cctv == null || cctv.picture == null ||
                director.sight == null || director.ghost == null || director.finalFace == null)
                throw new System.InvalidOperationException("프롤로그 씬을 먼저 만드세요(Claw → 5).");
            Directory.CreateDirectory("Screenshots");
            var haunted = director.haunted.transform;
            var entrance = rig.EyePose(player.transform.position, 0f, 6f, 0f);
            var ch = director.changer;
            var changerEye = ch.TransformPoint(new Vector3(0f, 1.55f, -1.2f));
            var changerPose = new Pose(changerEye, Quaternion.LookRotation(ch.TransformPoint(new Vector3(0f, 1f, 0f)) - changerEye));
            var cctvEye = ch.TransformPoint(new Vector3(0.27f, 1.55f, -1.05f));
            var cctvFocus = cctv.picture.transform.position - ch.right * 0.06f;
            var cctvPose = new Pose(cctvEye, Quaternion.LookRotation(cctvFocus - cctvEye));
            var aisleEye = new Vector3(0.2f, CameraRig.EyeHeight, 0.2f);
            var aisle = new Pose(aisleEye, Quaternion.LookRotation(haunted.position + Vector3.up * 0.58f - aisleEye));
            var stand = director.haunted.standPoint.position;
            var machinePose = rig.EyePose(stand, 0f, 22f, 0f);
            var sightEye = director.RevealStandPosition + Vector3.up * CameraRig.EyeHeight;
            var sightPose = new Pose(sightEye, Quaternion.LookRotation(director.RevealFocus - sightEye));

            var sight = director.sight;
            var ghost = director.ghost;
            var previousGhost = new Pose(ghost.transform.position, ghost.transform.rotation);
            var previousCamera = new Pose(cam.transform.position, cam.transform.rotation);
            float previousFov = cam.fieldOfView;
            var flashlight = director.flashlight;
            var beam = director.flashlightBeam;
            float baseIntensity = flashlight.intensity;
            var previousFlashlightRotation = flashlight.transform.localRotation;
            bool beamWasEnabled = beam.enabled;
            Physics.SyncTransforms();

            void NightShot(Pose pose, float fov, string path, bool atMachine = false, float sightWeight = 0f,
                bool refreshCctv = false)
            {
                cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
                cam.fieldOfView = fov;
                flashlight.transform.rotation = PrologueDirector.FlashlightRotation(pose.rotation);
                var beamPose = new Pose(flashlight.transform.position, flashlight.transform.rotation);
                flashlight.intensity = PrologueDirector.FlashlightIntensity(beamPose, atMachine, baseIntensity, sightWeight);
                beam.enabled = flashlight.enabled && !atMachine;
                if (refreshCctv) cctv.RenderFeed(0.82f);
                RenderShot(cam, path);
            }

            try
            {
                NightShot(cctvPose, 40f, "Screenshots/night_cctv.png", refreshCctv: true);
                NightShot(entrance, rig.baseFov, null);
                NightShot(entrance, rig.baseFov, "Screenshots/night_entrance.png");
                NightShot(changerPose, 62f, "Screenshots/night_changer.png");
                NightShot(aisle, 62f, "Screenshots/night_aisle.png");
                NightShot(machinePose, rig.baseFov, "Screenshots/night_machine.png", atMachine: true);
                // 보는 눈: 귀신을 기계 옆에 세우고 숨겨 둔 것들을 켠 채로 찍는다.
                ghost.transform.position = haunted.TransformPoint(PrologueDirector.GhostBesideMachine);
                var to = sightEye - ghost.transform.position;
                to.y = 0f;
                ghost.transform.rotation = Quaternion.LookRotation(to);
                foreach (var r in sight.revealed) if (r != null) r.enabled = true;
                foreach (var l in sight.revealedLights) if (l != null) l.enabled = true;
                if (sight.sightVolume != null) sight.sightVolume.weight = 1f;
                NightShot(sightPose, 62f, null, sightWeight: 1f);
                NightShot(sightPose, 62f, "Screenshots/night_sight.png", sightWeight: 1f);
            }
            finally
            {
                cctv.ReleaseFeed();
                foreach (var r in sight.revealed) if (r != null) r.enabled = false;
                foreach (var l in sight.revealedLights) if (l != null) l.enabled = false;
                if (sight.sightVolume != null) sight.sightVolume.weight = 0f;
                ghost.transform.SetPositionAndRotation(previousGhost.position, previousGhost.rotation);
                flashlight.intensity = baseIntensity;
                flashlight.transform.localRotation = previousFlashlightRotation;
                beam.enabled = beamWasEnabled;
                cam.transform.SetPositionAndRotation(previousCamera.position, previousCamera.rotation);
                cam.fieldOfView = previousFov;
            }

            var exit = rig.EyePose(new Vector3(0f, 0f, director.exitZ - 0.1f), 180f, 4f, 0f);
            CaptureFinalFace(cam, director, exit);
            Debug.Log("[ClawScreenshots] 새벽 스크린샷 저장: " + Path.GetFullPath("Screenshots"));
        }

        static void CaptureFinalFace(Camera cam, PrologueDirector director, Pose pose)
        {
            var previousCamera = new Pose(cam.transform.position, cam.transform.rotation);
            float fov = cam.fieldOfView;
            var face = director.finalFace;
            var previousFace = new Pose(face.transform.position, face.transform.rotation);
            bool faceWasActive = face.activeSelf;
            var flashlight = director.flashlight;
            var beam = director.flashlightBeam;
            var pulse = director.finalScarePulse;
            float previousPulseWeight = pulse != null ? pulse.weight : 0f;
            bool flashlightWasEnabled = flashlight.enabled;
            bool beamWasEnabled = beam.enabled;
            var previousFlashlightRotation = flashlight.transform.localRotation;
            float intensity = flashlight.intensity;
            var activeLights = director.sceneLights.Where(light => light != null && light.enabled).ToArray();
            var activeGlows = director.glowRenderers.Where(r => r != null && r.enabled).ToArray();
            try
            {
                foreach (var light in activeLights) light.enabled = false;
                foreach (var glow in activeGlows) glow.enabled = false;
                cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
                flashlight.transform.rotation = PrologueDirector.FlashlightRotation(pose.rotation);
                director.PlaceFinalFace(pose);
                flashlight.enabled = true;
                flashlight.intensity = PrologueDirector.FinalFaceFlashlightIntensity;
                beam.enabled = false;
                if (pulse != null) pulse.weight = 0.58f;
                RenderShot(cam, null);
                RenderShot(cam, "Screenshots/night_finalface.png");
            }
            finally
            {
                if (pulse != null) pulse.weight = previousPulseWeight;
                foreach (var light in activeLights) light.enabled = true;
                foreach (var glow in activeGlows) glow.enabled = true;
                face.SetActive(faceWasActive);
                face.transform.SetPositionAndRotation(previousFace.position, previousFace.rotation);
                flashlight.enabled = flashlightWasEnabled;
                flashlight.intensity = intensity;
                flashlight.transform.localRotation = previousFlashlightRotation;
                beam.enabled = beamWasEnabled;
                cam.transform.SetPositionAndRotation(previousCamera.position, previousCamera.rotation);
                cam.fieldOfView = fov;
            }
        }

        static void Shot(Camera cam, Pose pose, float fov, string path)
        {
            cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
            cam.fieldOfView = fov;
            RenderShot(cam, path);
        }

        static void RenderShot(Camera cam, string path)
        {
            var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
            var previousTarget = cam.targetTexture;
            var previousActive = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                cam.targetTexture = rt;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                if (path == null) return;
                RenderTexture.active = rt;
                tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                Object.DestroyImmediate(rt);
                if (tex != null) Object.DestroyImmediate(tex);
            }
        }
    }
}
