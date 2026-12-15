using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Claw.EditorTools
{
    public static partial class ClawSceneBuilder
    {
        public const string BootPath = Root + "/Scenes/Boot.unity";
        public const string ShopPath = Root + "/Scenes/Shop.unity";
        const string ShopGeneratedDir = Root + "/Generated_Shop";
        internal const string ShopTuningPath = Root + "/Settings/ShopClawTuning.asset";

        [MenuItem("Claw/7. 본편 메뉴와 매장 씬 다시 만들기")]
        public static void BuildStageOne()
        {
            EnsureUrp();
            if (!File.Exists(ScenePath)) BuildScene(EnsureTuning());
            if (!File.Exists(ProloguePath)) BuildPrologue();
            BuildBoot();
            BuildShop();
            RegisterScenes();
            AssetDatabase.SaveAssets();
        }

        public static void BuildStageOneBatch()
        {
            EnsureUrp();
            BuildScene(EnsureTuning());
            BuildPrologue();
            BuildBoot();
            BuildShop();
            RegisterScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"[ClawSceneBuilder] 완료: {BootPath}, {ShopPath}, {ProloguePath}");
        }

        [MenuItem("Claw/9. 손님이 있는 매장 씬 다시 만들기")]
        public static void BuildStageTwoShop()
        {
            BuildShop();
            RegisterScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"[ClawSceneBuilder] 매장 씬 저장 {ShopPath}");
        }

        static void BuildBoot()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("메뉴 카메라").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.025f, 0.05f, 0.07f);
            cam.cullingMask = 0;
            var menu = new GameObject("메인 메뉴").AddComponent<ShopMenu>();
            menu.font = LoadFont();
            BuildShopEventSystem();
            EditorSceneManager.SaveScene(scene, BootPath);
        }

        static void BuildShop()
        {
            ClawMaterials.ClearCache();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var visuals = new ClawVisualAssets();
            var tuning = EnsureShopTuning();
            var layout = GameState.NewGame(0);
            var world = new GameObject("World").transform;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.42f, 0.56f);
            RenderSettings.ambientEquatorColor = new Color(0.38f, 0.35f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.22f, 0.28f);
            RenderSettings.skybox = null;
            var sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.97f, 0.97f, 1f);
            sun.intensity = 0.55f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(78f, -20f, 0f);
            BuildRoom(world, visuals, stageOne: true);
            var room = world.Find("Shop");
            var changer = room.Find("BillChanger").GetComponent<BillChanger>();
            var switchBox = Shapes.SolidBox(room, "출입문 스위치", new Vector3(-0.90f, 1.24f, ShopFrontZ + 0.14f),
                new Vector3(0.16f, 0.24f, 0.07f), ClawMaterials.Lit(new Color(0.18f, 0.31f, 0.32f), 0.4f));
            var switchLabel = Label3D(room, "개장 / 퇴근", LoadFont(),
                switchBox.transform.localPosition + new Vector3(0, 0.18f, 0.038f), 0.045f, Color.white);
            switchLabel.transform.localRotation = Quaternion.Euler(0, 180f, 0);

            var slots = new[]
            {
                (new Vector3(-3.45f, 0, -5.55f), -85f), (new Vector3(3.45f, 0, -5.55f), 85f),
                (new Vector3(-2.2f, 0, -1.35f), -12f), (new Vector3(2.2f, 0, -1.35f), 12f),
                (new Vector3(-2.6f, 0, 4.45f), -10f), (new Vector3(2.6f, 0, 4.45f), 10f),
                (new Vector3(-4.6f, 0, 1.9f), -90f), (new Vector3(4.6f, 0, 1.9f), 90f)
            };
            var cabinets = new List<ShopPrizes>();
            var priceLabels = new List<Renderer>();
            var floorMarker = ClawMaterials.Lit(new Color(0.31f, 0.29f, 0.45f), 0.4f);
            for (int i = 0; i < layout.slots.Length; i++)
            {
                var (pos, yaw) = slots[i];
                var slot = Shapes.Empty(world, $"기계 칸 {i + 1}", pos).transform;
                slot.localRotation = Quaternion.Euler(0, yaw, 0);
                Shapes.Visual(PrimitiveType.Cube, slot, Vector3.up * 0.004f, new Vector3(1.06f, 0.008f, 0.98f), floorMarker, "칸 표시");
                if (!layout.slots[i].machineId.HasValue) continue;
                var state = layout.machines[i];
                float cabinetScale = state.IsMini ? BalanceConfig.MiniScale : 1f;
                var built = ClawMachineBuilder.Build(slot, tuning, pos, slot.rotation, spawnPrizes: false,
                    cabinetModel: visuals.Get($"Cabinet_{i % 4 + 1}"), frameModel: visuals.Get($"GlassFrame_{i % 4 + 1}"),
                    fullLights: false, name: $"ClawMachine_{i + 1:00}",
                    shopExitGuardHeight: BalanceConfig.ExitGuardHeight / cabinetScale, shopMini: state.IsMini);
                if (state.IsMini)
                {
                    built.root.localScale = Vector3.one * BalanceConfig.MiniScale;
                    built.machine.ropeLine.widthMultiplier *= BalanceConfig.MiniScale;
                }
                var glass = new Bounds(new Vector3(0, (ClawMachineBuilder.FloorY + ClawMachineBuilder.GlassTopY) * 0.5f, 0),
                    new Vector3(ClawMachineBuilder.HalfX * 2f, ClawMachineBuilder.GlassTopY - ClawMachineBuilder.FloorY, ClawMachineBuilder.HalfZ * 2f));
                AddMachineLighting(built.root, glass, i);
                var price = Label3D(built.root, $"{state.price:N0}원 / 1판", LoadFont(),
                    new Vector3(0, 0.69f, -ClawMachineBuilder.HalfZ - 0.054f), 0.051f, Color.white);
                priceLabels.Add(price.GetComponent<Renderer>());
                AssignAudioClips(built.machine.clawAudio);
                cabinets.Add(BuildShopPrizes(built, tuning, visuals, state));
            }
            changer.exchangeClip = cabinets[0].machine.clawAudio.billChange;

            var player = BuildPlayer(world, new Vector3(0, 0, -4.65f), visuals.Get("Player"));
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.13f, 0.2f);
            cam.nearClipPlane = 0.02f;
            cam.fieldOfView = 62f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            var rig = new GameObject("CameraRig").AddComponent<CameraRig>();
            rig.smoothShopMotion = true;
            rig.playLookAssist = false;
            rig.eye = cam;
            rig.player = player;
            var pose = rig.EyePose(player.transform.position, 0, 0, 0);
            cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
            var controls = new GameObject("매장 조작");
            var input = controls.AddComponent<InputHub>();
            var hand = controls.AddComponent<CoinHand>();
            hand.eye = cam;
            hand.rig = rig;
            hand.steerCamera = false;
            rig.input = input;
            var lightMode = controls.AddComponent<ShopModeLighting>();
            lightMode.eye = cam;
            lightMode.dayLights = new[] { sun.gameObject, room.Find("ShopLighting").gameObject };
            lightMode.priceLabels = priceLabels.ToArray();
            lightMode.music = room.GetComponentInChildren<ShopMusic>();
            lightMode.roomTone = room.GetComponentInChildren<RoomTone>();
            lightMode.flashlight = BuildFlashlight(cam.transform, out _);
            lightMode.flashlight.intensity = 12f;
            lightMode.flashlight.enabled = false;
            var night = Shapes.Empty(room, "새벽 조명", Vector3.zero);
            var nightLed = Shapes.Visual(PrimitiveType.Cube, night.transform, new Vector3(0, ShopHeight - 0.36f, ShopFrontZ + 0.18f),
                new Vector3(0.32f, 0.12f, 0.05f), ClawMaterials.Emissive(new Color(0.25f, 1f, 0.64f), 2.1f), "유도등");
            Label3D(nightLed.transform, "출구", LoadFont(), new Vector3(0, 0.02f, 0.52f), 0.28f, Color.black).transform.localRotation =
                Quaternion.Euler(0, 180f, 0);
            var cctv = Shapes.Visual(PrimitiveType.Sphere, night.transform, new Vector3(ShopHalfWidth - 0.35f, ShopHeight - 0.24f, ShopBackZ - 0.45f),
                Vector3.one * 0.055f, ClawMaterials.Emissive(Color.red, 2f), "CCTV 표시등");
            cctv.AddComponent<NightFlicker>().renderers = new[] { cctv.GetComponent<Renderer>() };
            lightMode.nightLights = night;
            night.SetActive(false);

            var hud = new GameObject("Shop HUD").AddComponent<ShopHud>();
            hud.font = LoadFont();
            hud.MorningSpawn = player.transform.position;
            var run = controls.AddComponent<ShopRun>();
            run.playHands = controls.AddComponent<ShopPlayHands>();
            run.playHands.eye = cam;
            run.player = player;
            run.cameraRig = rig;
            run.input = input;
            run.hand = hand;
            run.changer = changer;
            run.doorSwitch = switchBox.transform;
            run.customerDoor = Shapes.Empty(room, "손님 출입구", new Vector3(0f, 0f, ShopFrontZ - 0.65f)).transform;
            run.customerModels = new[]
            {
                BuildCustomerModel(world, visuals.Get("Student"), "학생 모델", StudentVisualHeight),
                BuildCustomerModel(world, visuals.Get("Worker"), "직장인 모델", AdultVisualHeight),
                player.visual
            };
            run.cabinets = cabinets.ToArray();
            run.lighting = lightMode;
            run.hud = hud;
            run.incidentVoice = Source2D(controls, "매장 대사", false);
            run.night = BuildShopNight(controls, cam, changer.transform, run.incidentVoice);
            BuildShopEventSystem();

            PersistGeneratedObjects(scene, ShopGeneratedDir);
            EditorSceneManager.SaveScene(scene, ShopPath);
        }

        static Transform BuildCustomerModel(Transform world, ClawVisualModel model, string name, float targetHeight)
        {
            var root = Shapes.Empty(world, name, Vector3.zero);
            var visual = Shapes.Empty(root.transform, "Visual", Vector3.zero).transform;
            if (model != null && model.Mount(visual, new Bounds(new Vector3(0f, 0.8f, 0f), new Vector3(0.56f, 1.6f, 0.56f)), uniform: true))
                SetupPlayerAnimator(visual, targetHeight);
            else
                throw new System.InvalidOperationException($"{name}을 불러올 수 없어요.");
            root.SetActive(false);
            return visual;
        }

        static ClawTuning EnsureShopTuning()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<ClawTuning>(ShopTuningPath);
            if (tuning != null) return tuning;
            tuning = Object.Instantiate(EnsureTuning());
            tuning.name = "ShopClawTuning";
            tuning.fingerOpenAngle = -46f;
            // The tips still cross the axis, but stay lower instead of rotating almost horizontal.
            tuning.fingerClosedAngle = 16f;
            tuning.shopMiniFingerGeometry = ShopFingerGeometry.InwardHook;
            tuning.shopTakeUpSlackBeforeGrip = true;
            tuning.shopReleaseOpenTorque = 1.2f;
            tuning.grip.holdStrength = 0.38f;
            tuning.grip.exitStrength = 0.28f;
            tuning.grip.weakenDuration = 0.50f;
            AssetDatabase.CreateAsset(tuning, ShopTuningPath);
            return tuning;
        }

        static ShopPrizes BuildShopPrizes(ClawMachineBuilder.Result built, ClawTuning tuning, ClawVisualAssets visuals, MachineState state)
        {
            var cabinet = built.root.gameObject.AddComponent<ShopPrizes>();
            cabinet.machine = built.machine;
            cabinet.exitTrigger = built.root.GetComponentInChildren<ExitChute>().GetComponent<Collider>();
            cabinet.FitGlassColliders();
            var shelf = Shapes.Empty(built.root, "Prizes", Vector3.zero).transform;
            int count = state.IsMini ? BalanceConfig.MiniPrizes : BalanceConfig.CranePrizes;
            int variant = state.id % ToyThemes.Length;
            cabinet.startingPrizes = new Prize[count];
            cabinet.prizePlaces = new Transform[count];
            for (int slot = 0; slot < count; slot++)
            {
                // Preserve the definition, UID and size of existing save slots.
                int def = (slot + state.id) % tuning.prizes.Length;
                var place = Shapes.Empty(shelf, $"자리 {slot + 1}", new Vector3(0, ClawMachineBuilder.FloorY, 0)).transform;
                cabinet.prizePlaces[slot] = place;
                var piece = PrizeFactory.Create(tuning, def, shelf, place.position, place.rotation,
                    visuals.Get("Toy_" + ToyThemes[variant][(int)tuning.prizes[def].shape]), shop: true);
                var line = ShopPrizes.LineAt(slot);
                float size = line switch
                {
                    PrizeLine.Small => BalanceConfig.SmallPrizeScale,
                    PrizeLine.Keyring => BalanceConfig.KeyringPrizeScale,
                    _ => 1f
                };
                if (state.IsMini) size *= BalanceConfig.MiniPrizeScale;
                piece.transform.localScale = Vector3.one * size;
                ClawPrizeColliders.Fit(piece);
                piece.ConfigureShopPilePhysics();
                piece.Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                piece.Body.isKinematic = true;
                cabinet.startingPrizes[slot] = piece;
            }
            ShopPileBaker.Bake(cabinet, tuning, state.id);
            return cabinet;
        }

        static void BuildShopEventSystem()
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }
    }
}
