using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Claw.EditorTools
{
    /// <summary>
    /// 메인 씬을 코드로 다시 만든다(재현 가능). 메뉴: Claw → 1. 메인 씬 다시 만들기
    /// batchmode: -executeMethod Claw.EditorTools.ClawSceneBuilder.BuildAllBatch
    /// </summary>
    public static partial class ClawSceneBuilder
    {
        public const string Root = "Assets/_Claw";
        public const string ScenePath = Root + "/Scenes/Main.unity";
        public const string TuningPath = Root + "/Settings/ClawTuning.asset";
        public const string GeneratedDir = Root + "/Generated";
        const string FontPath = Root + "/Fonts/NotoSansKR-Bold.ttf";

        [MenuItem("Claw/1. 메인 씬 다시 만들기")]
        public static void BuildAll()
        {
            EnsureUrp();
            var tuning = EnsureTuning();
            BuildScene(tuning);
        }

        public static void BuildAllBatch()
        {
            BuildAll();
            Debug.Log("[ClawSceneBuilder] 완료: " + ScenePath);
            // 새벽 프롤로그 씬도 같이 다시 만든다(낮 씬과 생성 에셋 폴더가 따로라 서로 지우지 않는다).
            BuildPrologue();
            Debug.Log("[ClawSceneBuilder] 완료: " + ProloguePath);
        }

        // ───────── URP ─────────

        public static void EnsureUrp()
        {
            Directory.CreateDirectory(Root + "/Settings");
            const string urpPath = Root + "/Settings/ClawURP.asset";
            const string rendererPath = Root + "/Settings/ClawURP_Renderer.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
            if (urp == null)
            {
                ScriptableRendererData data = null;
                var m = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset", BindingFlags.NonPublic | BindingFlags.Static);
                if (m != null)
                    data = (ScriptableRendererData)m.Invoke(null, new object[] { rendererPath, RendererType.UniversalRenderer, false, "Renderer" });
                if (data == null)
                {
                    data = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(data, rendererPath);
                }
                urp = UniversalRenderPipelineAsset.Create(data);
                urp.shadowDistance = 25f;
                urp.msaaSampleCount = 4;
                AssetDatabase.CreateAsset(urp, urpPath);
                AssetDatabase.SaveAssets();
            }
            urp.supportsHDR = true;
            urp.maxAdditionalLightsCount = 8;
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            int cur = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(cur, false);
            AssetDatabase.SaveAssets();
        }

        // ───────── 튜닝 에셋 ─────────

        public static ClawTuning EnsureTuning()
        {
            var t = AssetDatabase.LoadAssetAtPath<ClawTuning>(TuningPath);
            if (t != null) return t;
            Directory.CreateDirectory(Path.GetDirectoryName(TuningPath));
            t = ScriptableObject.CreateInstance<ClawTuning>();
            AssetDatabase.CreateAsset(t, TuningPath);
            AssetDatabase.SaveAssets();
            return t;
        }

        // ───────── 씬 ─────────

        public static void BuildScene(ClawTuning tuning)
        {
            ClawMaterials.ClearCache();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var visuals = new ClawVisualAssets();

            // 조명·환경
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // 실내 기본광: 밝게, 살짝 연보라 기운
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.42f, 0.56f);
            RenderSettings.ambientEquatorColor = new Color(0.38f, 0.35f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.22f, 0.28f);
            RenderSettings.skybox = null;
            var sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            // 천장 조명 전체를 대신하는 거의 수직 키 라이트(인형·기계 그림자용)
            sun.color = new Color(0.97f, 0.97f, 1f);
            sun.intensity = 0.55f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(78f, -20f, 0f);

            var world = new GameObject("World").transform;
            BuildRoom(world, visuals);

            // 기계
            var res = ClawMachineBuilder.Build(world, tuning, MainMachinePos, Quaternion.identity,
                cabinetModel: visuals.Get("Cabinet"), frameModel: visuals.Get("GlassFrame"),
                prizeModel: shape => visuals.Get("Prize" + shape), name: "ClawMachine_Main");
            foreach (var prize in res.prizes) ClawPrizeColliders.Fit(prize);
            var machineGlass = new Bounds(
                new Vector3(0, (ClawMachineBuilder.FloorY + ClawMachineBuilder.GlassTopY) * 0.5f, 0),
                new Vector3(ClawMachineBuilder.HalfX * 2f, ClawMachineBuilder.GlassTopY - ClawMachineBuilder.FloorY, ClawMachineBuilder.HalfZ * 2f));
            AddMachineLighting(res.root, machineGlass, 0);
            // 매장의 나머지 기계도 모두 실제로 작동한다(색 4종 × 인형 구성 4종).
            var allMachines = new List<ClawMachine> { res.machine };
            var machinesRoot = new GameObject("Machines").transform;
            machinesRoot.SetParent(world, false);
            int index = 1;
            foreach (var (pos, yaw) in MachineSlots())
            {
                int look = index % 4 + 1, theme = (index / 2) % ToyThemes.Length;
                var built = ClawMachineBuilder.Build(machinesRoot, tuning, pos, Quaternion.Euler(0f, yaw, 0f), seed: 1000 + index * 37,
                    cabinetModel: visuals.Get("Cabinet_" + look), frameModel: visuals.Get("GlassFrame_" + look),
                    prizeModel: shape => visuals.Get("Toy_" + ToyThemes[theme][(int)shape]), fullLights: false,
                    name: $"ClawMachine_{index:00}");
                foreach (var prize in built.prizes) ClawPrizeColliders.Fit(prize);
                AddMachineLighting(built.root, machineGlass, index);
                AssignAudioClips(built.machine.clawAudio);
                allMachines.Add(built.machine);
                index++;
            }
            SettlePhysics(400);

            // 플레이어
            var player = BuildPlayer(world, PlayerStart, visuals.Get("Player"));

            // 카메라
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.13f, 0.2f);
            cam.nearClipPlane = 0.02f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            BuildPostProcessing();
            cam.fieldOfView = 62f;

            // 1인칭 눈: 몸(플레이어) 방향과 고개 기울기를 CameraRig가 매 프레임 맞춘다.
            var rigGo = new GameObject("CameraRig");
            var rig = rigGo.AddComponent<CameraRig>();
            rig.eye = cam;
            rig.player = player;
            var startEye = rig.EyePose(player.transform.position, player.transform.eulerAngles.y, 0f, 0f);
            camGo.transform.SetPositionAndRotation(startEye.position, startEye.rotation);

            // 입력·HUD·세션
            var inputGo = new GameObject("InputHub");
            var input = inputGo.AddComponent<InputHub>();
            rig.input = input;
            var hud = BuildHud(input);
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            var sessionGo = new GameObject("GameSession");
            var session = sessionGo.AddComponent<GameSession>();
            session.machine = res.machine;
            session.player = player;
            session.cameraRig = rig;
            session.input = input;
            session.hud = hud;
            session.standPoint = res.standPoint;
            session.machines = allMachines.ToArray();
            var changer = GameObject.Find("BillChanger");
            if (changer != null)
            {
                session.billChanger = changer.transform;
                session.changer = changer.GetComponent<BillChanger>();
            }
            input.virtualJoystick = hud.joystick;

            AssignAudioClips(res.machine.clawAudio);
            PersistGeneratedObjects(scene);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterScenes();
            AssetDatabase.SaveAssets();
            visuals.LogPackMounts();
        }

        static void SettlePhysics(int steps)
        {
            var prev = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            for (int i = 0; i < steps; i++) Physics.Simulate(0.01f);
            Physics.simulationMode = prev;
        }

        // ───────── 매장: 한국 무인 인형뽑기방 (레퍼런스_한국뽑기방.md) ─────────

        // 안쪽 면 기준 치수(가로 11m × 세로 12.25m). 메인 기계는 안쪽 벽 가운데에서 -Z(입구)를 바라본다.
        public const float ShopHalfWidth = 5.5f;
        public const float ShopBackZ = 6.0f;
        public const float ShopFrontZ = -6.25f;
        public const float ShopHeight = 3.0f;
        const float StorefrontDoorWidth = 1.5f;
        public static readonly Vector3 PlayerStart = new Vector3(0f, 0f, -3.2f);
        public static readonly Vector3 MainMachinePos = new Vector3(0f, 0f, ShopBackZ - 0.55f);

        // 배경 기계 한 대 크기(Claw Machine Free 캐비닛을 메인 기계와 비슷한 크기로 맞춤)
        static readonly Vector3 CabinetSize = new Vector3(0.94f, 1.95f, 0.84f);
        static readonly string[] ToyNames =
        {
            "Bear_01", "Cat_01", "Chick_01", "Crocodile_01", "Dog_01", "Elephant_01", "Fox_01", "Koala_01",
            "Lion_01", "Panda_01", "Penguin_01", "Pig_01", "Rabbit_01", "Shark_01", "Unicorn_01"
        };

        static void BuildRoom(Transform world, ClawVisualAssets visuals, bool night = false, bool stageOne = false)
        {
            var room = new GameObject("Shop").transform;
            room.SetParent(world, false);
            float depth = ShopBackZ - ShopFrontZ;
            float midZ = (ShopBackZ + ShopFrontZ) * 0.5f;
            float width = ShopHalfWidth * 2f;

            var floorM = ClawMaterials.Lit(new Color(0.86f, 0.86f, 0.88f), 0.5f);
            var groutM = ClawMaterials.Lit(new Color(0.7f, 0.7f, 0.73f), 0.3f);
            var wallM = ClawMaterials.Lit(new Color(0.9f, 0.89f, 0.92f), 0.15f);
            var ceilingM = ClawMaterials.Lit(new Color(0.98f, 0.98f, 1f), 0.1f);
            var frameM = ClawMaterials.Lit(new Color(0.78f, 0.8f, 0.84f), 0.7f, 0.9f);
            var skirtingM = ClawMaterials.Lit(new Color(0.55f, 0.55f, 0.6f), 0.4f);
            var glassM = ClawMaterials.Glass();

            // 바닥: 밝은 회색 폴리싱 타일(60cm 줄눈)
            Shapes.SolidBox(room, "Floor", new Vector3(0, -0.05f, midZ), new Vector3(width, 0.1f, depth), floorM);
            var grout = Shapes.Empty(room, "FloorGrout", Vector3.zero).transform;
            for (float x = -ShopHalfWidth + 0.6f; x < ShopHalfWidth; x += 0.6f)
                Shapes.Visual(PrimitiveType.Cube, grout, new Vector3(x, 0.0005f, midZ), new Vector3(0.006f, 0.001f, depth), groutM, "GroutX");
            for (float z = ShopFrontZ + 0.6f; z < ShopBackZ; z += 0.6f)
                Shapes.Visual(PrimitiveType.Cube, grout, new Vector3(0, 0.0005f, z), new Vector3(width, 0.001f, 0.006f), groutM, "GroutZ");

            // 천장(흰색 판). 조명 기구는 3단계에서 단다. 해를 가리지 않게 그림자는 끈다.
            var ceiling = Shapes.SolidBox(room, "Ceiling", new Vector3(0, ShopHeight + 0.05f, midZ), new Vector3(width + 0.4f, 0.1f, depth + 0.4f), ceilingM);
            ceiling.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // 벽: 흰색 + 아래 걸레받이
            Shapes.SolidBox(room, "WallBack", new Vector3(0, ShopHeight * 0.5f, ShopBackZ + 0.1f), new Vector3(width + 0.4f, ShopHeight, 0.2f), wallM);
            Shapes.SolidBox(room, "WallLeft", new Vector3(-ShopHalfWidth - 0.1f, ShopHeight * 0.5f, midZ), new Vector3(0.2f, ShopHeight, depth), wallM);
            Shapes.SolidBox(room, "WallRight", new Vector3(ShopHalfWidth + 0.1f, ShopHeight * 0.5f, midZ), new Vector3(0.2f, ShopHeight, depth), wallM);
            Shapes.Visual(PrimitiveType.Cube, room, new Vector3(0, 0.05f, ShopBackZ - 0.005f), new Vector3(width, 0.1f, 0.01f), skirtingM, "SkirtingBack");
            Shapes.Visual(PrimitiveType.Cube, room, new Vector3(-ShopHalfWidth + 0.005f, 0.05f, midZ), new Vector3(0.01f, 0.1f, depth), skirtingM, "SkirtingLeft");
            Shapes.Visual(PrimitiveType.Cube, room, new Vector3(ShopHalfWidth - 0.005f, 0.05f, midZ), new Vector3(0.01f, 0.1f, depth), skirtingM, "SkirtingRight");

            BuildStorefront(room, frameM, glassM);
            BuildStreet(room);

            // 입구 쪽: 지폐교환기(왼쪽 벽), 벤치(오른쪽 벽), 화분, CCTV
            BuildBillChanger(room, new Vector3(-ShopHalfWidth + 0.23f, 0, -4.1f), LoadFont(), stageOne);
            var woodM = ClawMaterials.Lit(new Color(0.6f, 0.42f, 0.3f), 0.3f);
            var benchRoot = Shapes.Empty(room, "Bench", new Vector3(ShopHalfWidth - 0.3f, 0, -4.6f)).transform;
            var bench = Shapes.SolidBox(benchRoot, "Seat", new Vector3(0, 0.25f, 0), new Vector3(0.5f, 0.5f, 1.6f), woodM);
            ClawVisualModel.Replace(visuals.Get("Bench"), benchRoot,
                new Bounds(new Vector3(0, 0.25f, 0), new Vector3(0.5f, 0.5f, 1.6f)), bench);
            BuildPlant(room, visuals, "Plant_0", new Vector3(-ShopHalfWidth + 0.35f, 0, ShopFrontZ + 0.4f));
            BuildPlant(room, visuals, "Plant_1", new Vector3(ShopHalfWidth - 0.35f, 0, ShopFrontZ + 0.4f));
            BuildCctv(room, new Vector3(ShopHalfWidth - 0.25f, ShopHeight, ShopBackZ - 0.25f));
            BuildCctv(room, new Vector3(-ShopHalfWidth + 0.25f, ShopHeight, ShopFrontZ + 0.25f));

            if (night) BuildNightLighting(room);
            else BuildShopLighting(room);
            Shapes.Empty(room, "RoomTone", new Vector3(0, 2f, -1.5f)).AddComponent<RoomTone>();
            var bgm = Shapes.Empty(room, "ShopMusic", Vector3.zero).AddComponent<ShopMusic>();
            bgm.playlist = ShopPlaylist();
            bgm.speakers = new[]
            {
                // 기계 바로 위가 아니라 통로 천장에 둔다(모든 기계에서 1.5m 이상).
                BuildCeilingSpeaker(room, new Vector3(0f, ShopHeight, -3.2f)),
                BuildCeilingSpeaker(room, new Vector3(0f, ShopHeight, 2.0f)),
                BuildCeilingSpeaker(room, new Vector3(-3.8f, ShopHeight, -3.0f)),
                BuildCeilingSpeaker(room, new Vector3(3.8f, ShopHeight, -3.0f)),
            };
            // 작은 매장의 잔향(모든 소리에 적용)
            var reverb = Shapes.Empty(room, "ShopReverb", new Vector3(0, 1.4f, (ShopFrontZ + ShopBackZ) * 0.5f)).AddComponent<AudioReverbZone>();
            reverb.reverbPreset = AudioReverbPreset.Room;
            reverb.minDistance = 8f;
            reverb.maxDistance = 12f;
        }

        // 바닥부터 천장까지 통유리 쇼윈도 + 가운데 자동문 개구부(나가지 못하게 투명 막)
        static void BuildStorefront(Transform room, Material frameM, Material glassM)
        {
            var front = Shapes.Empty(room, "Storefront", new Vector3(0, 0, ShopFrontZ)).transform;
            const float door = StorefrontDoorWidth;
            float paneW = ShopHalfWidth - door * 0.5f;
            foreach (int side in new[] { -1, 1 })
            {
                float cx = side * (door * 0.5f + paneW * 0.5f);
                Shapes.Visual(PrimitiveType.Cube, front, new Vector3(cx, ShopHeight * 0.5f, 0), new Vector3(paneW, ShopHeight, 0.02f), glassM, side < 0 ? "GlassL" : "GlassR");
                Shapes.Visual(PrimitiveType.Cube, front, new Vector3(side * door * 0.5f, ShopHeight * 0.5f, 0), new Vector3(0.06f, ShopHeight, 0.08f), frameM, "DoorPost");
                Shapes.Visual(PrimitiveType.Cube, front, new Vector3(side * (door * 0.5f + paneW * 0.5f), ShopHeight * 0.5f, 0), new Vector3(0.04f, ShopHeight, 0.06f), frameM, "Mullion");
                Shapes.Visual(PrimitiveType.Cube, front, new Vector3(cx, 0.06f, 0), new Vector3(paneW, 0.12f, 0.08f), frameM, "Sill");
            }
            Shapes.Visual(PrimitiveType.Cube, front, new Vector3(0, ShopHeight - 0.04f, 0), new Vector3(ShopHalfWidth * 2f, 0.08f, 0.08f), frameM, "Head");
            Shapes.Visual(PrimitiveType.Cube, front, new Vector3(0, 2.25f, 0), new Vector3(door, 0.06f, 0.08f), frameM, "DoorHead");
            Shapes.Visual(PrimitiveType.Cube, front, new Vector3(0, (2.28f + ShopHeight) * 0.5f, 0), new Vector3(door, ShopHeight - 2.28f, 0.02f), glassM, "Transom");
            // 열린 자동문 유리 두 장(양옆으로 밀려 있음)
            Shapes.Visual(PrimitiveType.Cube, front, new Vector3(-door * 0.5f - 0.38f, 1.12f, -0.06f), new Vector3(0.74f, 2.2f, 0.015f), glassM, "SlideDoorL");
            Shapes.Visual(PrimitiveType.Cube, front, new Vector3(door * 0.5f + 0.38f, 1.12f, -0.06f), new Vector3(0.74f, 2.2f, 0.015f), glassM, "SlideDoorR");
            // 충돌: 정면 전체를 막는다(플레이어·카메라가 밖으로 나가지 않게)
            Shapes.SolidBox(front, "FrontBlocker", new Vector3(0, ShopHeight * 0.5f, 0), new Vector3(ShopHalfWidth * 2f, ShopHeight, 0.1f), null, visible: false);
        }

        // 유리 너머 바깥: 보도와 맞은편 건물(단순 면)
        static void BuildStreet(Transform room)
        {
            var street = Shapes.Empty(room, "Street", Vector3.zero).transform;
            Shapes.Visual(PrimitiveType.Cube, street, new Vector3(0, -0.06f, ShopFrontZ - 3f), new Vector3(30f, 0.1f, 6f), ClawMaterials.Lit(new Color(0.62f, 0.62f, 0.64f), 0.2f), "Sidewalk");
            Shapes.Visual(PrimitiveType.Cube, street, new Vector3(0, -0.1f, ShopFrontZ - 9f), new Vector3(30f, 0.1f, 6f), ClawMaterials.Lit(new Color(0.25f, 0.25f, 0.28f), 0.3f), "Road");
            Shapes.Visual(PrimitiveType.Cube, street, new Vector3(0, 4f, ShopFrontZ - 13f), new Vector3(30f, 8f, 0.5f), ClawMaterials.Lit(new Color(0.55f, 0.52f, 0.6f), 0.2f), "Opposite");
            Shapes.Visual(PrimitiveType.Cube, street, new Vector3(0, ShopHeight + 0.35f, ShopFrontZ - 0.15f), new Vector3(ShopHalfWidth * 2f + 0.4f, 0.7f, 0.3f), ClawMaterials.Lit(new Color(0.96f, 0.6f, 0.82f), 0.4f), "SignBoard");
        }

        // 기계마다 인형 구성: PrizeShape(곰·토끼·펭귄·쿠션·공) 순서로 Claw Machine Free 인형을 고른다.
        internal static readonly string[][] ToyThemes =
        {
            new[] { "Bear_01", "Rabbit_01", "Penguin_01", "Shark_01", "Chick_01" },
            new[] { "Panda_01", "Cat_01", "Penguin_01", "Crocodile_01", "Pig_01" },
            new[] { "Koala_01", "Fox_01", "Unicorn_01", "Shark_01", "Chick_01" },
            new[] { "Lion_01", "Dog_01", "Penguin_01", "Crocodile_01", "Elephant_01" },
        };

        /// <summary>
        /// 작동하는 기계 자리(메인 기계 제외). 한국 뽑기방처럼 양쪽 벽에 한 줄, 안쪽 벽에 한 줄,
        /// 가운데 통로 양옆에 등을 맞댄 섬 두 개. 기계 앞(0.95m)은 사람이 설 자리로 비운다.
        /// </summary>
        public static IEnumerable<(Vector3 pos, float yaw)> MachineSlots()
        {
            float sideX = ShopHalfWidth - ClawMachineBuilder.HalfX - 0.03f;
            foreach (float z in new[] { 4.4f, 3.4f, 2.4f, 1.4f, 0.4f, -0.6f })
            {
                yield return (new Vector3(-sideX, 0, z), -90f); // 왼쪽 벽: +X를 바라봄
                yield return (new Vector3(sideX, 0, z), 90f);   // 오른쪽 벽: -X를 바라봄
            }
            foreach (float x in new[] { -2.6f, -1.5f, 1.5f, 2.6f })
                yield return (new Vector3(x, 0, MainMachinePos.z), 0f); // 안쪽 벽(메인 양옆)
            const float islandX = 2.4f, half = ClawMachineBuilder.HalfZ + 0.02f;
            foreach (float side in new[] { -1f, 1f })
            foreach (float z in new[] { 2.3f, 1.3f, 0.3f })
            {
                // yaw +90은 -X, -90은 +X를 바라본다.
                yield return (new Vector3(side * (islandX + half), 0, z), -side * 90f); // 섬 바깥쪽(벽 줄을 마주 봄)
                yield return (new Vector3(side * (islandX - half), 0, z), side * 90f);  // 섬 안쪽(가운데 통로)
            }
        }

        // 배경 기계 1대: 박스 콜라이더 + Claw Machine Free 외형 + 정적 인형 더미
        static void PlaceCabinet(Transform room, ClawVisualAssets visuals, string name, Vector3 pos, float yaw, int seed)
        {
            var cab = new GameObject(name).transform;
            cab.SetParent(room, false);
            cab.localPosition = pos;
            cab.localRotation = Quaternion.Euler(0, yaw, 0);
            var center = new Vector3(0, CabinetSize.y * 0.5f, 0);
            var body = Shapes.SolidBox(cab, "Body", center, CabinetSize, ClawMaterials.Lit(new Color(0.95f, 0.8f, 0.9f), 0.4f));
            int variant = seed % 4;
            if (!ClawVisualModel.Replace(visuals.Get("ClawCabinetProp_" + variant), cab, new Bounds(center, CabinetSize), body))
                return;
            var glass = GlassBounds(cab);
            FillWithToys(cab, visuals, seed, glass);
            foreach (var t in cab.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            AddMachineLighting(cab, glass, seed);
        }

        // 유리 재질 렌더러 범위 = 기계 내부(기계 로컬 좌표)
        static Bounds GlassBounds(Transform cab)
        {
            Bounds glass = default;
            bool found = false;
            foreach (var r in cab.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.sharedMaterial == null || !r.sharedMaterial.name.StartsWith("Glass")) continue;
                var local = WorldToLocalBounds(cab, r.bounds);
                if (found) glass.Encapsulate(local); else { glass = local; found = true; }
            }
            return !found || glass.size.y < 0.3f ? new Bounds(new Vector3(0, 1.3f, 0), new Vector3(0.8f, 0.9f, 0.7f)) : glass;
        }

        // 바닥에 인형을 1~2층으로 쌓는다(렌더러만).
        static void FillWithToys(Transform cab, ClawVisualAssets visuals, int seed, Bounds glass)
        {
            var rng = new System.Random(seed * 7919 + 17);
            var pile = Shapes.Empty(cab, "Toys", Vector3.zero).transform;
            const float toyH = 0.17f;
            float inset = 0.11f;
            float minX = glass.min.x + inset, maxX = glass.max.x - inset;
            float minZ = glass.min.z + inset, maxZ = glass.max.z - inset;
            if (maxX <= minX || maxZ <= minZ) return;
            int kinds = 2 + rng.Next(3);
            var palette = new string[kinds];
            for (int i = 0; i < kinds; i++) palette[i] = ToyNames[rng.Next(ToyNames.Length)];
            int cols = 3, rows = 3;
            int layers = 1 + rng.Next(2);
            for (int layer = 0; layer < layers; layer++)
            for (int c = 0; c < cols; c++)
            for (int r = 0; r < rows; r++)
            {
                if (layer > 0 && rng.NextDouble() < 0.35) continue;
                float x = Mathf.Lerp(minX, maxX, (c + 0.5f) / cols) + (float)(rng.NextDouble() - 0.5) * 0.04f;
                float z = Mathf.Lerp(minZ, maxZ, (r + 0.5f) / rows) + (float)(rng.NextDouble() - 0.5) * 0.04f;
                float y = glass.min.y + toyH * (0.5f + layer * 0.8f);
                var slot = Shapes.Empty(pile, "Toy", new Vector3(x, y, z)).transform;
                slot.localRotation = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 30f, (float)rng.NextDouble() * 360f, (float)(rng.NextDouble() - 0.5) * 30f);
                var model = visuals.Get("Toy_" + palette[rng.Next(kinds)]);
                if (model == null || !model.Mount(slot, new Bounds(Vector3.zero, Vector3.one * toyH), uniform: true))
                    Object.DestroyImmediate(slot.gameObject);
            }
        }

        static Bounds WorldToLocalBounds(Transform t, Bounds world)
        {
            var b = new Bounds(t.InverseTransformPoint(world.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = world.center + Vector3.Scale(world.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                b.Encapsulate(t.InverseTransformPoint(corner));
            }
            return b;
        }

        // ───────── 조명 (3단계: 밝은 매장 + 연보라 간접 + 기계 네온) ─────────

        static readonly Color Lavender = new Color(0.72f, 0.6f, 1f);       // 연보라(약 #B899FF)
        static readonly Color CoolWhite = new Color(0.95f, 0.97f, 1f);      // 약 6000K
        static readonly Color[][] NeonPalettes =
        {
            new[] { new Color(1f, 0.42f, 0.78f), new Color(0.72f, 0.55f, 1f) },                       // 핑크↔보라
            new[] { new Color(0.75f, 0.6f, 1f), new Color(0.35f, 0.85f, 1f) },                        // 보라↔하늘
            new[] { new Color(1f, 0.55f, 0.85f), new Color(1f, 0.85f, 0.95f), new Color(0.8f, 0.65f, 1f) },
            new[] { new Color(0.55f, 0.75f, 1f), new Color(1f, 0.5f, 0.8f) },
        };

        // 기계 1대: 내부 상단 흰 LED 바 + 정면 양쪽 모서리 네온 띠(색 순환)
        static void AddMachineLighting(Transform machine, Bounds glass, int seed)
        {
            var root = Shapes.Empty(machine, "MachineLighting", Vector3.zero).transform;
            Shapes.Visual(PrimitiveType.Cube, root, new Vector3(glass.center.x, glass.max.y - 0.03f, glass.center.z),
                new Vector3(glass.size.x * 0.85f, 0.015f, 0.05f), ClawMaterials.Emissive(CoolWhite, 3f), "TopLedBar");
            var palette = NeonPalettes[seed % NeonPalettes.Length];
            var neonM = ClawMaterials.Emissive(palette[0], 1.8f);
            float h = glass.size.y + 0.05f;
            var strips = new Renderer[2];
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? glass.min.x - 0.012f : glass.max.x + 0.012f;
                var strip = Shapes.Visual(PrimitiveType.Cube, root, new Vector3(x, glass.center.y, glass.min.z - 0.012f),
                    new Vector3(0.018f, h, 0.018f), neonM, i == 0 ? "NeonL" : "NeonR");
                var r = strip.GetComponent<Renderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                strips[i] = r;
            }
            var cycler = root.gameObject.AddComponent<NeonCycler>();
            cycler.strips = strips;
            cycler.palette = palette;
            cycler.intensity = 1.8f;
            cycler.period = 6f + (seed % 5) * 0.8f;
            cycler.phase = (seed * 0.137f) % 1f;
        }

        static void BuildShopLighting(Transform room)
        {
            var lighting = Shapes.Empty(room, "ShopLighting", Vector3.zero).transform;
            // 천장 사각 LED 패널(발광) 3열 × 4행 + 그 아래 실제 포인트 라이트(그림자 없음)
            var panelM = ClawMaterials.Emissive(CoolWhite, 1.6f);
            var frameM = ClawMaterials.Lit(new Color(0.9f, 0.9f, 0.92f), 0.4f);
            float[] xs = { -3.6f, -1.8f, 0f, 1.8f, 3.6f };
            float[] zs = { 5.0f, 3.0f, 1.0f, -1.0f, -3.0f, -5.0f };
            foreach (float z in zs)
            foreach (float x in xs)
            {
                Shapes.Visual(PrimitiveType.Cube, lighting, new Vector3(x, ShopHeight - 0.012f, z), new Vector3(0.64f, 0.02f, 0.64f), frameM, "PanelFrame")
                    .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                Shapes.Visual(PrimitiveType.Cube, lighting, new Vector3(x, ShopHeight - 0.024f, z), new Vector3(0.58f, 0.006f, 0.58f), panelM, "LedPanel")
                    .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (var pos in new[] { new Vector3(-3.6f, 2.3f, 4f), new Vector3(0f, 2.3f, 4f), new Vector3(3.6f, 2.3f, 4f),
                         new Vector3(-3.6f, 2.3f, 0.5f), new Vector3(0f, 2.3f, 1f), new Vector3(3.6f, 2.3f, 0.5f),
                         new Vector3(-2.5f, 2.3f, -2.8f), new Vector3(2.5f, 2.3f, -2.8f), new Vector3(0f, 2.3f, -4.8f) })
                AddPointLight(lighting, "CeilingLight", pos, CoolWhite, 0.65f, 5f);

            // 연보라 간접 조명: 천장 테두리 LED 띠 + 은은한 보라 라이트
            var coveM = ClawMaterials.Emissive(Lavender, 3.5f);
            float depth = ShopBackZ - ShopFrontZ, midZ = (ShopBackZ + ShopFrontZ) * 0.5f;
            const float coveY = ShopHeight - 0.06f;
            Shapes.Visual(PrimitiveType.Cube, lighting, new Vector3(0, coveY, ShopBackZ - 0.02f), new Vector3(ShopHalfWidth * 2f, 0.04f, 0.03f), coveM, "CoveBack");
            Shapes.Visual(PrimitiveType.Cube, lighting, new Vector3(-ShopHalfWidth + 0.02f, coveY, midZ), new Vector3(0.03f, 0.04f, depth), coveM, "CoveLeft");
            Shapes.Visual(PrimitiveType.Cube, lighting, new Vector3(ShopHalfWidth - 0.02f, coveY, midZ), new Vector3(0.03f, 0.04f, depth), coveM, "CoveRight");
            foreach (var pos in new[] { new Vector3(-3.5f, 2.2f, -1f), new Vector3(3.5f, 2.2f, -1f), new Vector3(0f, 2.2f, 2.5f),
                         new Vector3(-3.5f, 2.2f, 3.5f), new Vector3(3.5f, 2.2f, 3.5f) })
                AddPointLight(lighting, "LavenderWash", pos, Lavender, 0.55f, 4.5f);

            // 메인 기계 뒤 벽 핑크 네온 아치(눈에 띄는 대표 기계)
            var archM = ClawMaterials.Emissive(new Color(1f, 0.5f, 0.82f), 3f);
            float wallZ = ShopBackZ - 0.015f;
            Shapes.Visual(PrimitiveType.Cube, lighting, new Vector3(-0.68f, 1.35f, wallZ), new Vector3(0.025f, 1.9f, 0.025f), archM, "NeonArchL");
            Shapes.Visual(PrimitiveType.Cube, lighting, new Vector3(0.68f, 1.35f, wallZ), new Vector3(0.025f, 1.9f, 0.025f), archM, "NeonArchR");
            Shapes.Visual(PrimitiveType.Cube, lighting, new Vector3(0, 2.3f, wallZ), new Vector3(1.385f, 0.025f, 0.025f), archM, "NeonArchTop");
            Shapes.Visual(PrimitiveType.Cube, lighting, new Vector3(0, 2.42f, wallZ), new Vector3(0.9f, 0.025f, 0.025f), coveM, "NeonArchTop2");
        }

        static void AddPointLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            var l = Shapes.Empty(parent, name, pos).AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        // 전역 Volume: 약한 블룸 + Neutral 톤매핑 + 살짝 차갑고 보라 쪽 화이트밸런스
        static void BuildPostProcessing()
        {
            const string path = Root + "/Settings/ShopVolume.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 1.2f;
            bloom.intensity.value = 0.45f;
            bloom.scatter.value = 0.65f;
            bloom.tint.value = new Color(1f, 0.93f, 1f);
            profile.Add<Tonemapping>(true).mode.value = TonemappingMode.Neutral;
            var adjust = profile.Add<ColorAdjustments>(true);
            adjust.postExposure.value = -0.15f;
            adjust.contrast.value = 12f;
            adjust.saturation.value = 12f;
            adjust.colorFilter.value = Color.white;
            adjust.hueShift.overrideState = false;
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.value = -6f;
            wb.tint.value = 6f;
            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        // 지폐교환기(레퍼런스: 앞면 투입식 지폐교환기 - 위 조명 간판, LED 표시창, 초록 불빛 지폐 투입구와
        // 사용 가능 지폐 안내판, 반환 버튼, 열쇠 구멍, 환기구, 아래 스테인리스 동전 받이). 정면은 로컬 -Z(벽에서 매장 안쪽).
        static void BuildBillChanger(Transform room, Vector3 pos, Font font, bool stageOne = false)
        {
            var root = new GameObject("BillChanger").transform;
            root.SetParent(room, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0, -90f, 0); // 로컬 -Z가 +X(매장 안)
            const float W = 0.5f, H = 1.7f, D = 0.42f, F = -D * 0.5f; // F: 앞면 z
            var steel = ClawMaterials.Lit(new Color(0.72f, 0.74f, 0.78f), 0.75f, 0.85f);
            var door = ClawMaterials.Lit(new Color(0.12f, 0.3f, 0.62f), 0.55f, 0.2f);
            var dark = ClawMaterials.Lit(new Color(0.05f, 0.05f, 0.06f), 0.5f);
            var chrome = ClawMaterials.Lit(new Color(0.85f, 0.86f, 0.9f), 0.92f, 1f);
            var white = ClawMaterials.Lit(new Color(0.95f, 0.95f, 0.96f), 0.3f);

            // 몸통(스테인리스 측면·윗면) + 푸른 앞문 + 아래 걷어차기 판
            Shapes.SolidBox(root, "Body", new Vector3(0, H * 0.5f, 0), new Vector3(W, H, D), steel);
            Shapes.Visual(PrimitiveType.Cube, root, new Vector3(0, 0.82f, F - 0.006f), new Vector3(W - 0.04f, 1.22f, 0.012f), door, "FrontDoor");
            Shapes.Visual(PrimitiveType.Cube, root, new Vector3(0, 0.1f, F - 0.004f), new Vector3(W, 0.2f, 0.008f), dark, "KickPlate");
            // 문 테두리(크롬 몰딩)
            foreach (float x in new[] { -(W - 0.04f) * 0.5f, (W - 0.04f) * 0.5f })
                Shapes.Visual(PrimitiveType.Cube, root, new Vector3(x, 0.82f, F - 0.013f), new Vector3(0.012f, 1.22f, 0.004f), chrome, "DoorTrim");

            // 위: 조명 간판(앞으로 조금 튀어나온 라이트박스)
            var header = Shapes.Visual(PrimitiveType.Cube, root, new Vector3(0, 1.56f, F - 0.03f), new Vector3(W + 0.02f, 0.26f, 0.06f),
                ClawMaterials.Emissive(new Color(1f, 0.86f, 0.3f), 1.4f), "HeaderSign");
            header.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Label3D(root, "지폐교환기", font, new Vector3(0, 1.6f, F - 0.062f), 0.05f, new Color(0.15f, 0.08f, 0.02f));
            Label3D(root, "BILL CHANGER", font, new Vector3(0, 1.505f, F - 0.062f), 0.022f, new Color(0.35f, 0.15f, 0.05f));

            // LED 표시창(검은 창 + 빨간 숫자)
            Shapes.Visual(PrimitiveType.Cube, root, new Vector3(0, 1.33f, F - 0.014f), new Vector3(0.24f, 0.08f, 0.01f), dark, "DisplayWindow");
            var display = Label3D(root, "0", font, new Vector3(0, 1.33f, F - 0.021f), 0.045f, new Color(1f, 0.15f, 0.1f));
            Label3D(root, "투입 금액", font, new Vector3(0, 1.395f, F - 0.014f), 0.016f, Color.white);

            // 지폐 인식기: 검은 베젤이 튀어나오고 가운데 초록 불빛 틈
            Shapes.Visual(PrimitiveType.Cube, root, new Vector3(0, 1.14f, F - 0.04f), new Vector3(0.17f, 0.17f, 0.07f), dark, "BillValidator");
            var slotLight = Shapes.Visual(PrimitiveType.Cube, root, new Vector3(0, 1.165f, F - 0.076f), new Vector3(0.13f, 0.022f, 0.004f),
                ClawMaterials.Emissive(new Color(0.2f, 1f, 0.35f), 2.2f), "BillSlotLight");
            slotLight.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Shapes.Visual(PrimitiveType.Cube, root, new Vector3(0, 1.165f, F - 0.079f), new Vector3(0.085f, 0.005f, 0.004f), dark, "BillSlot");
            var billSlot = Shapes.Empty(root, "BillSlotPoint", new Vector3(0, 1.165f, F - 0.078f)).transform;
            billSlot.localRotation = Quaternion.Euler(0, 180f, 0); // 앞쪽(+forward)이 기계 안
            Label3D(root, "지폐 넣는 곳 ▲", font, new Vector3(0, 1.085f, F - 0.076f), 0.014f, Color.white);

            // 반환 버튼(빨강) + 열쇠 구멍
            Shapes.Visual(PrimitiveType.Cylinder, root, new Vector3(0.155f, 1.15f, F - 0.016f), new Vector3(0.045f, 0.008f, 0.045f),
                ClawMaterials.Emissive(new Color(1f, 0.2f, 0.2f), 0.8f), "ReturnButton", Quaternion.Euler(90f, 0, 0));
            Label3D(root, "반환", font, new Vector3(0.155f, 1.105f, F - 0.014f), 0.014f, Color.white);
            Shapes.Visual(PrimitiveType.Cylinder, root, new Vector3(0.17f, 0.66f, F - 0.016f), new Vector3(0.025f, 0.006f, 0.025f), chrome, "KeyLock",
                Quaternion.Euler(90f, 0, 0));
            Shapes.Visual(PrimitiveType.Cube, root, new Vector3(0.17f, 0.66f, F - 0.023f), new Vector3(0.004f, 0.012f, 0.002f), dark, "KeyHole");

            // 사용 가능 지폐 안내판 + 교환 안내
            Shapes.Visual(PrimitiveType.Cube, root, new Vector3(0, 0.93f, F - 0.014f), new Vector3(0.34f, 0.16f, 0.004f), white, "BillGuide");
            Label3D(root, "사용 가능 지폐", font, new Vector3(0, 0.99f, F - 0.017f), 0.016f, new Color(0.1f, 0.1f, 0.15f));
            (string label, Color c)[] bills =
            {
                ("1,000", new Color(0.55f, 0.72f, 0.86f)), ("5,000", new Color(0.95f, 0.62f, 0.35f)), ("10,000", new Color(0.55f, 0.78f, 0.5f)),
            };
            for (int i = 0; i < (stageOne ? 1 : bills.Length); i++)
            {
                float x = stageOne ? 0f : (i - 1) * 0.105f;
                Shapes.Visual(PrimitiveType.Cube, root, new Vector3(x, 0.925f, F - 0.017f), new Vector3(0.09f, 0.045f, 0.002f), ClawMaterials.Lit(bills[i].c, 0.2f), "Bill");
                Label3D(root, bills[i].label, font, new Vector3(x, 0.925f, F - 0.019f), 0.013f, new Color(0.1f, 0.1f, 0.15f));
            }
            Label3D(root, stageOne ? $"{BalanceConfig.BillWon:N0}원 → {BalanceConfig.CoinWon:N0}원 동전 {BalanceConfig.CoinsPerBill}개"
                : "1,000원 → 코인 1개 (코인 1개 = 2판)", font, new Vector3(0, 0.875f, F - 0.017f), 0.012f, new Color(0.8f, 0.1f, 0.25f));
            // CCTV 경고 스티커 + 환기구
            Shapes.Visual(PrimitiveType.Cube, root, new Vector3(-0.13f, 0.7f, F - 0.014f), new Vector3(0.12f, 0.06f, 0.002f),
                ClawMaterials.Lit(new Color(1f, 0.85f, 0.1f), 0.3f), "CctvSticker");
            Label3D(root, "CCTV 녹화중", font, new Vector3(-0.13f, 0.7f, F - 0.016f), 0.012f, new Color(0.1f, 0.1f, 0.1f));
            for (int i = 0; i < 5; i++)
                Shapes.Visual(PrimitiveType.Cube, root, new Vector3(0, 0.5f + i * 0.025f, F - 0.014f), new Vector3(0.3f, 0.008f, 0.004f), dark, "Vent");

            // 동전 받이: 크롬 테두리 + 움푹 들어간 검은 구멍 + 바닥
            Shapes.Visual(PrimitiveType.Cube, root, new Vector3(0, 0.3f, F - 0.05f), new Vector3(0.26f, 0.15f, 0.1f), chrome, "CoinTrayHousing");
            Shapes.Visual(PrimitiveType.Cube, root, new Vector3(0, 0.31f, F - 0.1f), new Vector3(0.21f, 0.09f, 0.004f), dark, "CoinTrayOpening");
            Shapes.Visual(PrimitiveType.Cube, root, new Vector3(0, 0.24f, F - 0.07f), new Vector3(0.21f, 0.01f, 0.07f), steel, "CoinTrayFloor");
            var tray = Shapes.Empty(root, "CoinTrayPoint", new Vector3(0, 0.247f, F - 0.075f)).transform;
            Label3D(root, "코인 받는 곳", font, new Vector3(0, 0.4f, F - 0.101f), 0.013f, new Color(0.15f, 0.15f, 0.2f));

            var changer = root.gameObject.AddComponent<BillChanger>();
            changer.billSlot = billSlot;
            changer.tray = tray;
            changer.display = display;
            changer.slotLight = slotLight.GetComponent<Renderer>();
        }

        /// <summary>정면(로컬 -Z)을 향한 3D 글자. 크기는 글자 높이(m).</summary>
        static TextMesh Label3D(Transform parent, string text, Font font, Vector3 localPos, float height, Color color)
        {
            var go = new GameObject("Label_" + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity; // TextMesh는 -Z 쪽에서 읽힌다
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = height / 6.4f * 10f / 10f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = font.material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return tm;
        }

        static void BuildPlant(Transform room, ClawVisualAssets visuals, string name, Vector3 pos)
        {
            var p = new GameObject(name).transform;
            p.SetParent(room, false);
            p.localPosition = pos;
            var pot = Shapes.SolidBox(p, "Pot", new Vector3(0, 0.2f, 0), new Vector3(0.4f, 0.4f, 0.4f), ClawMaterials.Lit(new Color(0.8f, 0.45f, 0.3f), 0.2f));
            var leaves = Shapes.Visual(PrimitiveType.Sphere, p, new Vector3(0, 0.75f, 0), Vector3.one * 0.7f, ClawMaterials.Lit(new Color(0.35f, 0.7f, 0.35f), 0.1f), "Leaves");
            if (ClawVisualModel.Replace(visuals.Get("Plant"), p, new Bounds(new Vector3(0, 0.55f, 0), new Vector3(0.7f, 1.1f, 0.7f)), pot, leaves))
                return;
            var potModel = visuals.Get("PlantPot");
            var leavesModel = visuals.Get("PlantLeaves");
            if (potModel == null || leavesModel == null) return;
            var plantVisual = Shapes.Empty(p, "Visual", Vector3.zero);
            bool mounted = potModel.Mount(plantVisual.transform, new Bounds(new Vector3(0, 0.2f, 0), Vector3.one * 0.4f))
                && leavesModel.Mount(plantVisual.transform, new Bounds(new Vector3(0, 0.74f, 0), new Vector3(0.52f, 0.72f, 0.52f)));
            if (!mounted)
            {
                Object.DestroyImmediate(plantVisual);
                return;
            }
            pot.GetComponent<Renderer>().enabled = false;
            leaves.GetComponent<Renderer>().enabled = false;
        }

        // 천장 CCTV 돔(무인 매장 필수 소품)
        // 천장 매립 스피커: 흰 원형 그릴. 매장 BGM이 여기서 나온다.
        static Transform BuildCeilingSpeaker(Transform room, Vector3 ceilingPos)
        {
            var root = Shapes.Empty(room, "CeilingSpeaker", ceilingPos).transform;
            Shapes.Visual(PrimitiveType.Cylinder, root, new Vector3(0, -0.006f, 0), new Vector3(0.24f, 0.006f, 0.24f), ClawMaterials.Lit(new Color(0.94f, 0.94f, 0.96f), 0.3f), "Rim");
            Shapes.Visual(PrimitiveType.Cylinder, root, new Vector3(0, -0.009f, 0), new Vector3(0.2f, 0.004f, 0.2f), ClawMaterials.Lit(new Color(0.72f, 0.72f, 0.76f), 0.2f), "Grille");
            return Shapes.Empty(root, "Output", new Vector3(0, -0.05f, 0)).transform;
        }

        static void BuildCctv(Transform room, Vector3 ceilingPos)
        {
            var root = Shapes.Empty(room, "CCTV", ceilingPos).transform;
            Shapes.Visual(PrimitiveType.Cylinder, root, new Vector3(0, -0.015f, 0), new Vector3(0.16f, 0.015f, 0.16f), ClawMaterials.Lit(Color.white, 0.5f), "Base");
            Shapes.Visual(PrimitiveType.Sphere, root, new Vector3(0, -0.04f, 0), new Vector3(0.12f, 0.1f, 0.12f), ClawMaterials.Lit(new Color(0.06f, 0.06f, 0.08f), 0.9f), "Dome");
        }

        static PlayerController BuildPlayer(Transform world, Vector3 pos, ClawVisualModel model)
        {
            var go = new GameObject("Player");
            go.tag = "Player";
            go.transform.SetParent(world, false);
            go.transform.position = pos;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.6f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0, 0.8f, 0);
            // 프레임이 아주 빠르면 한 프레임 이동량이 기본 최소값(0.001m)보다 작아 무시된다.
            cc.minMoveDistance = 0f;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            var shirt = ClawMaterials.Lit(new Color(0.35f, 0.6f, 0.95f), 0.3f);
            var skin = ClawMaterials.Lit(new Color(1f, 0.85f, 0.72f), 0.3f);
            var pants = ClawMaterials.Lit(new Color(0.25f, 0.25f, 0.4f), 0.3f);
            var capM = ClawMaterials.Lit(new Color(1f, 0.4f, 0.45f), 0.3f);
            var dark = ClawMaterials.Lit(new Color(0.08f, 0.08f, 0.1f), 0.5f);
            Shapes.Visual(PrimitiveType.Capsule, visual, new Vector3(-0.1f, 0.3f, 0), new Vector3(0.16f, 0.3f, 0.16f), pants, "LegL");
            Shapes.Visual(PrimitiveType.Capsule, visual, new Vector3(0.1f, 0.3f, 0), new Vector3(0.16f, 0.3f, 0.16f), pants, "LegR");
            Shapes.Visual(PrimitiveType.Capsule, visual, new Vector3(0, 0.85f, 0), new Vector3(0.48f, 0.32f, 0.36f), shirt, "Body");
            Shapes.Visual(PrimitiveType.Sphere, visual, new Vector3(0, 1.36f, 0), Vector3.one * 0.46f, skin, "Head");
            Shapes.Visual(PrimitiveType.Sphere, visual, new Vector3(-0.09f, 1.4f, 0.2f), Vector3.one * 0.06f, dark, "EyeL");
            Shapes.Visual(PrimitiveType.Sphere, visual, new Vector3(0.09f, 1.4f, 0.2f), Vector3.one * 0.06f, dark, "EyeR");
            Shapes.Visual(PrimitiveType.Cylinder, visual, new Vector3(0, 1.55f, 0), new Vector3(0.44f, 0.06f, 0.44f), capM, "Cap");
            Shapes.Visual(PrimitiveType.Cube, visual, new Vector3(0, 1.53f, 0.22f), new Vector3(0.3f, 0.03f, 0.18f), capM, "CapBrim");
            Animator animator = null;
            if (model != null)
            {
                var fallback = visual.GetComponentsInChildren<Renderer>();
                if (model.Mount(visual, new Bounds(cc.center, new Vector3(cc.radius * 2, cc.height, cc.radius * 2)), uniform: true))
                {
                    foreach (var renderer in fallback) renderer.enabled = false;
                    animator = SetupPlayerAnimator(visual, AdultVisualHeight);
                }
            }
            var pc = go.AddComponent<PlayerController>();
            pc.visual = visual;
            pc.animator = animator;
            pc.SetFirstPerson(true); // 1인칭: 몸은 그림자만
            return pc;
        }

        // ───────── 플레이어 애니메이션(대기·걷기) ─────────

        const string AnimDir = ClawVisualAssets.Characters + "Unity FBX/Animations/";
        const string PlayerControllerPath = Root + "/Settings/PlayerAnimator.controller";
        const float PlayerModelYaw = -90f;
        const float AdultVisualHeight = 1.72f, StudentVisualHeight = 1.62f;

        /// <summary>장착된 캐릭터 복사본의 뿌리에 Animator를 달고 대기(Idle_A)·걷기(Walk_A) 컨트롤러를 연결한다.</summary>
        static Animator SetupPlayerAnimator(Transform visual, float targetHeight)
        {
            var idle = LoadLoopingClip(AnimDir + "Idle_A.fbx");
            var walk = LoadLoopingClip(AnimDir + "Walk_A.fbx");
            var fit = visual.Find("Model");
            if (idle == null || walk == null || fit == null || fit.childCount == 0)
            {
                Debug.LogWarning("[ClawSceneBuilder] 플레이어 애니메이션 없음: 정지 자세로 둔다.");
                return null;
            }
            var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(PlayerControllerPath);
            if (controller == null)
            {
                controller = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(PlayerControllerPath);
                controller.AddParameter(PlayerController.SpeedParam, AnimatorControllerParameterType.Float);
                var sm = controller.layers[0].stateMachine;
                var idleState = sm.AddState("Idle");
                idleState.motion = idle;
                var walkState = sm.AddState("Walk");
                walkState.motion = walk;
                sm.defaultState = idleState;
                var toWalk = idleState.AddTransition(walkState);
                toWalk.hasExitTime = false;
                toWalk.duration = 0.15f;
                toWalk.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Greater, 0.15f, PlayerController.SpeedParam);
                var toIdle = walkState.AddTransition(idleState);
                toIdle.hasExitTime = false;
                toIdle.duration = 0.2f;
                toIdle.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Less, 0.15f, PlayerController.SpeedParam);
                AssetDatabase.SaveAssets();
            }

            var root = fit.GetChild(0).gameObject;
            var animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            idle.SampleAnimation(root, 0f); // 씬에 T자 대신 대기 자세로 저장
            // 이 팩의 캐릭터 애니메이션은 +X를 바라본다. 플레이어 기준(+Z)으로 몸 중심축을 따라 돌린다.
            var turn = Quaternion.Euler(0f, PlayerModelYaw, 0f);
            fit.localPosition = turn * fit.localPosition;
            fit.localRotation = turn * fit.localRotation;
            // Measure the posed vertices in Visual coordinates, applying the renderer transform once.
            float lowest = float.MaxValue;
            float highest = float.MinValue;
            var baked = new Mesh();
            try
            {
                foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    skin.BakeMesh(baked, useScale: true);
                    var toVisual = visual.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                    foreach (var vertex in baked.vertices)
                    {
                        float y = toVisual.MultiplyPoint3x4(vertex).y;
                        lowest = Mathf.Min(lowest, y);
                        highest = Mathf.Max(highest, y);
                    }
                }
            }
            finally { Object.DestroyImmediate(baked); }

            float originalHeight = highest - lowest;
            if (originalHeight <= 0.001f)
                throw new System.InvalidOperationException($"{visual.parent.name}의 대기 자세 키를 잴 수 없어요.");
            float scale = targetHeight / originalHeight;
            fit.localScale *= scale;
            fit.localPosition = (fit.localPosition - Vector3.up * lowest) * scale;
            Debug.Log(System.FormattableString.Invariant(
                $"[CharacterHeight] {visual.parent.name} idle={idle.name} originalM={originalHeight:F4} scale={scale:F5} targetM={targetHeight:F2}"));
            return animator;
        }

        static AnimationClip LoadLoopingClip(string path)
        {
            if (AssetImporter.GetAtPath(path) is ModelImporter importer)
            {
                var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
                bool changed = importer.animationType != ModelImporterAnimationType.Generic || importer.clipAnimations.Length == 0;
                foreach (var c in clips)
                {
                    changed |= !c.loopTime;
                    c.loopTime = true;
                }
                if (changed)
                {
                    importer.animationType = ModelImporterAnimationType.Generic;
                    importer.clipAnimations = clips;
                    importer.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__", System.StringComparison.Ordinal));
        }

        // ───────── HUD ─────────

        static Font LoadFont()
        {
            var f = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // HUD 색
        static readonly Color HudCard = new Color(0.09f, 0.07f, 0.16f, 0.72f);
        static readonly Color HudAccent = new Color(1f, 0.42f, 0.66f);
        static readonly Color HudGold = new Color(1f, 0.8f, 0.25f);
        static readonly Color HudDrop = new Color(0.98f, 0.27f, 0.38f);

        static HudView BuildHud(InputHub input)
        {
            var font = LoadFont();
            var round = ClawUiSprites.Round;
            var circle = ClawUiSprites.Circle;
            var canvasGo = new GameObject("HUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var hud = canvasGo.AddComponent<HudView>();
            var rt = (RectTransform)canvasGo.transform;

            // ── 왼쪽 위 지갑 카드: 분홍 띠 + 동전 아이콘 + 두 줄 ──
            var info = Rounded(Panel(rt, "InfoPanel", new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -32), new Vector2(470, 132), HudCard), round);
            Panel(info, "Accent", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(6, 84), HudAccent);
            var coin = Rounded(Panel(info, "CoinIcon", new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(64, 0), new Vector2(68, 68), HudGold), circle);
            Rounded(Panel(coin, "Inner", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50, 50), new Color(1f, 0.9f, 0.5f)), circle);
            var coinMark = Label(coin, "Mark", font, 30, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(68, 68), new Vector2(0.5f, 0.5f), Vector2.zero);
            coinMark.text = "C";
            coinMark.color = new Color(0.55f, 0.35f, 0.05f);
            coinMark.GetComponent<Outline>().enabled = false;
            hud.playsText = Label(info, "Plays", font, 36, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(360, 54), new Vector2(0, 1), new Vector2(118, -14));
            hud.successText = Label(info, "Success", font, 28, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(360, 46), new Vector2(0, 1), new Vector2(118, -70));
            hud.successText.color = new Color(1f, 1f, 1f, 0.8f);

            // ── 가운데 위 타이머 카드(플레이 중) ──
            var timer = Rounded(Panel(rt, "TimerPanel", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(260, 128), HudCard), round);
            hud.timerPanel = timer.gameObject;
            hud.stateText = Label(timer, "State", font, 26, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(260, 40), new Vector2(0.5f, 1), new Vector2(0, -8));
            hud.stateText.color = new Color(1f, 0.75f, 0.88f);
            hud.timeText = Label(timer, "Time", font, 60, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(260, 80), new Vector2(0.5f, 0), new Vector2(0, 6));

            // ── 아래 안내 문구(자동 폭) ──
            var hintRt = Rounded(Panel(rt, "HintPanel", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 28), new Vector2(600, 56), HudCard), round);
            var hintLayout = hintRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hintLayout.padding = new RectOffset(32, 32, 8, 8);
            hintLayout.childAlignment = TextAnchor.MiddleCenter;
            hintLayout.childControlWidth = hintLayout.childControlHeight = true;
            hintLayout.childForceExpandWidth = hintLayout.childForceExpandHeight = false;
            var hintFit = hintRt.gameObject.AddComponent<ContentSizeFitter>();
            hintFit.horizontalFit = hintFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            hud.hintPanel = hintRt.gameObject;
            hud.hintText = Label(hintRt, "Hint", font, 28, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(600, 40), new Vector2(0.5f, 0.5f), Vector2.zero);

            // ── 상호작용 버튼(동전 넣기/바꾸기) ──
            hud.playButton = MakeButton(rt, "PlayButton", font, "동전 넣기", new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(380, 96), HudGold, out hud.playButtonLabel);
            Rounded((RectTransform)hud.playButton.transform, round);
            hud.playButtonLabel.color = new Color(0.25f, 0.15f, 0.05f);
            hud.playButtonLabel.GetComponent<Outline>().enabled = false;

            var panelGo = new GameObject("MachinePanel", typeof(RectTransform));
            var panelRt = (RectTransform)panelGo.transform;
            panelRt.SetParent(rt, false);
            Stretch(panelRt);
            hud.machinePanel = panelGo;

            // 둥근 하강 버튼(오락실 버튼처럼 테두리 + 아래 키 안내)
            var ring = Rounded(Panel(panelRt, "DropRing", new Vector2(1, 0), new Vector2(0.5f, 0.5f), new Vector2(-170, 190), new Vector2(236, 236), new Color(1f, 1f, 1f, 0.85f)), circle);
            ring.GetComponent<Image>().raycastTarget = false;
            hud.dropButton = MakeButton(panelRt, "DropButton", font, "하강", new Vector2(1, 0), new Vector2(-170, 190), new Vector2(210, 210), HudDrop, out hud.dropButtonLabel);
            Rounded((RectTransform)hud.dropButton.transform, circle);
            hud.dropKeyText = Label(panelRt, "DropKey", font, 26, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(236, 40), new Vector2(1, 0), new Vector2(-170, 50));
            hud.dropKeyText.color = new Color(1f, 1f, 1f, 0.85f);
            ((RectTransform)hud.dropKeyText.transform).pivot = new Vector2(0.5f, 0.5f);

            hud.exitButton = MakeButton(panelRt, "ExitButton", font, "나가기", new Vector2(1, 1), new Vector2(-150, -76), new Vector2(240, 80), HudCard, out hud.exitButtonLabel);
            Rounded((RectTransform)hud.exitButton.transform, round);
            hud.exitButtonLabel.fontSize = 30;

            var strafe = new GameObject("TouchStrafe", typeof(RectTransform));
            var strafeRect = (RectTransform)strafe.transform;
            strafeRect.SetParent(panelRt, false);
            Stretch(strafeRect);
            hud.touchStrafePanel = strafe;
            input.strafeLeft = MakeStrafeButton("StrafeLeft", "◀", -232f);
            input.strafeRight = MakeStrafeButton("StrafeRight", "▶", -108f);
            strafe.SetActive(false);

            // 가상 조이스틱(터치 기기에서만 보임)
            var joyBg = Rounded(Panel(rt, "Joystick", new Vector2(0, 0), new Vector2(0.5f, 0.5f), new Vector2(200, 200), new Vector2(260, 260), new Color(1, 1, 1, 0.18f)), circle);
            var handle = Rounded(Panel(joyBg, "Handle", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110, 110), new Color(1, 1, 1, 0.55f)), circle);
            handle.GetComponent<Image>().raycastTarget = false;
            var joy = joyBg.gameObject.AddComponent<VirtualJoystick>();
            joy.background = joyBg;
            joy.handle = handle;
            joy.radius = 90f;
            hud.joystick = joy;
            return hud;

            HoldDirectionButton MakeStrafeButton(string name, string arrow, float x)
            {
                var button = MakeButton(strafeRect, name, font, arrow, new Vector2(1, 0),
                    new Vector2(x, 360), new Vector2(108, 92), new Color(0.55f, 0.45f, 0.95f), out _);
                Rounded((RectTransform)button.transform, round);
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                return button.gameObject.AddComponent<HoldDirectionButton>();
            }
        }

        /// <summary>패널 이미지를 둥근(9-slice) 스프라이트로 바꾼다.</summary>
        static RectTransform Rounded(RectTransform r, Sprite sprite)
        {
            var img = r.GetComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            return r;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        static RectTransform Panel(RectTransform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            return r;
        }

        static Text Label(RectTransform parent, string name, Font font, int size, TextAnchor align, Vector2 pos, Vector2 box,
            Vector2? anchor = null, Vector2? anchored = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            var a = anchor ?? new Vector2(0, 1);
            r.anchorMin = r.anchorMax = a;
            r.pivot = anchor.HasValue ? a : new Vector2(0, 1);
            r.anchoredPosition = anchored ?? pos;
            r.sizeDelta = box;
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow; // 한글 줄 높이가 상자보다 크면 줄이 통째로 사라지는 문제 방지
            go.GetComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            return t;
        }

        static Button MakeButton(RectTransform parent, string name, Font font, string text, Vector2 anchor, Vector2 pos, Vector2 size,
            Color color, out Text label)
        {
            var r = Panel(parent, name, anchor, new Vector2(0.5f, 0.5f), pos, size, color);
            var b = r.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            b.colors = colors;
            label = Label(r, "Label", font, size.y > 150 ? 56 : 38, TextAnchor.MiddleCenter, Vector2.zero, size, new Vector2(0.5f, 0.5f), Vector2.zero);
            label.text = text;
            return b;
        }

        // ───────── 사운드 ─────────

        // 파일 이름(소문자) 부분 일치. 앞쪽 키워드가 우선. Claw Machine Free의 SFX를 먼저 쓴다.
        static readonly Dictionary<string, string[]> AudioKeys = new()
        {
            { "motor", new[] { "claw_movement_v1", "motor", "engine", "servo" } },
            { "rope", new[] { "claw_down_v1", "claw_down", "winch" } },
            { "start", new[] { "button_v1", "coin", "insert" } },
            { "press", new[] { "button_v2", "button", "press" } },
            { "close", new[] { "impactmechanical01", "click", "clack", "close", "lock" } },
            { "open", new[] { "impactmechanical02", "open", "release" } },
            { "touch", new[] { "impactplasticraw01", "toy_stuck_v1", "bump", "tap" } },
            { "drop", new[] { "toy_drop_v1", "impactbigsoft01", "drop", "thud" } },
            { "success", new[] { "win_sound_v2", "win", "success", "fanfare" } },
            { "lose", new[] { "lose_sound_v2", "lose", "fail" } },
        };

        static List<string> AllClipPaths() => AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => !p.StartsWith(Root + "/"))
            .OrderBy(p => p, System.StringComparer.Ordinal)
            .ToList();

        /// <summary>임포트된 무료 사운드 팩(Assets 아래)에서 이름으로 클립을 찾아 넣는다. 없으면 임시 소리.</summary>
        public static void AssignAudioClips(ClawAudio audio)
        {
            if (audio == null) return;
            var clips = AllClipPaths();
            var used = new HashSet<string>();
            AudioClip Pick(string key)
            {
                foreach (var kw in AudioKeys[key])
                {
                    var p = clips.FirstOrDefault(c => !used.Contains(c) && Path.GetFileNameWithoutExtension(c).ToLowerInvariant().Contains(kw));
                    if (p != null)
                    {
                        used.Add(p);
                        return AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                    }
                }
                return null;
            }
            // 사용자가 넣은 동전 투입 멜로디(Assets/_Claw/Audio/coin_jingle.*)가 있으면 판 시작 소리로 쓴다.
            audio.startJingle = UserClip("coin_jingle");
            audio.winJingle = UserClip("win_jingle");
            audio.motorLoop = Pick("motor");
            audio.ropeLoop = Pick("rope");
            audio.roundStart = Pick("start");
            audio.dropPress = Pick("press");
            audio.clawClose = Pick("close");
            audio.clawOpen = Pick("open");
            audio.touch = Pick("touch");
            audio.prizeDrop = Pick("drop");
            audio.success = Pick("success");
            audio.lose = Pick("lose");
            audio.attractMusic = null; // 기계별 음악 대신 매장 BGM 하나(ShopMusic)
            Debug.Log($"[ClawSceneBuilder] 사운드: motor={Name(audio.motorLoop)} rope={Name(audio.ropeLoop)} start={Name(audio.roundStart)} " +
                      $"press={Name(audio.dropPress)} close={Name(audio.clawClose)} open={Name(audio.clawOpen)} touch={Name(audio.touch)} " +
                      $"drop={Name(audio.prizeDrop)} success={Name(audio.success)} lose={Name(audio.lose)} music={Name(audio.attractMusic)} (비면 임시 소리)");
        }

        // 매장 BGM 목록: Claw Machine Free의 음악 4곡
        public const string UserAudioDir = Root + "/Audio";

        /// <summary>Assets/_Claw/Audio에서 이름이 name으로 시작하는 소리 파일(없으면 null → 코드로 만든 멜로디).</summary>
        static AudioClip UserClip(string name) => AssetDatabase.FindAssets("t:AudioClip", new[] { UserAudioDir })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(c => Path.GetFileNameWithoutExtension(c).ToLowerInvariant().StartsWith(name))
            .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).FirstOrDefault(c => c != null);

        static AudioClip[] ShopPlaylist() => AllClipPaths()
            .Where(p => p.Contains("/Claw_Machine_Free/Music/"))
            .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(c => c != null).ToArray();

        static string Name(Object o) => o != null ? o.name : "-";

        [MenuItem("Claw/2. 받아 둔 무료 사운드 팩 임포트")]
        public static void ImportCachedAudioPacks()
            => ImportCachedPackages("FREE Casual Game SFX Pack", "Regular Impact Sounds - Sound Effects");

        [MenuItem("Claw/4. 받아 둔 무료 모델 팩 임포트")]
        public static void ImportCachedModelPacks()
            => ImportCachedPackages("Claw Machine Free", "Arcade Machines Pack 02");

        static void ImportCachedPackages(params string[] packNames)
        {
            var cache = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData), "Unity", "Asset Store-5.x");
            if (!Directory.Exists(cache)) { Debug.LogWarning("Asset Store 캐시 없음: " + cache); return; }
            foreach (var pkg in Directory.GetFiles(cache, "*.unitypackage", SearchOption.AllDirectories))
            {
                var n = Path.GetFileNameWithoutExtension(pkg);
                if (packNames.Any(pack => n.StartsWith(pack, System.StringComparison.OrdinalIgnoreCase)))
                {
                    Debug.Log("[ClawSceneBuilder] 임포트: " + pkg);
                    AssetDatabase.ImportPackage(pkg, false);
                }
            }
        }

        // ───────── 생성 머티리얼 저장 ─────────

        /// <summary>코드로 만든 머티리얼·물리 머티리얼을 에셋으로 저장해 씬 참조가 끊기지 않게 한다.</summary>
        static void PersistGeneratedObjects(UnityEngine.SceneManagement.Scene scene, string generatedDir = GeneratedDir)
        {
            if (Directory.Exists(generatedDir))
            {
                AssetDatabase.DeleteAsset(generatedDir);
            }
            Directory.CreateDirectory(generatedDir);
            AssetDatabase.Refresh();
            var saved = new HashSet<Object>();
            int idx = 0;
            void Save(Object o, string ext)
            {
                if (o == null || saved.Contains(o) || AssetDatabase.Contains(o)) return;
                saved.Add(o);
                var safe = string.Concat(o.name.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_'));
                AssetDatabase.CreateAsset(o, $"{generatedDir}/{idx++:000}_{safe}.{ext}");
            }
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials) Save(m, "mat");
                foreach (var c in root.GetComponentsInChildren<Collider>(true))
                    Save(c.sharedMaterial, "physicMaterial");
            }
            AssetDatabase.SaveAssets();
        }
    }
}
