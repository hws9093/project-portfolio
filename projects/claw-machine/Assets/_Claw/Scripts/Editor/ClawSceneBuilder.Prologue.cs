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
using UnityEngine.UI;

namespace Claw.EditorTools
{
    /// <summary>
    /// 시제품 1 "프롤로그 새벽 한 판" 씬(Prologue.unity). 낮 매장 생성 코드를 그대로 쓰고 조명만 새벽으로 바꾼다.
    /// 낮 씬(Main.unity)과 생성 에셋 폴더·볼륨 에셋이 따로라 서로 덮어쓰지 않는다.
    /// batchmode: -executeMethod Claw.EditorTools.ClawSceneBuilder.BuildPrologueBatch
    /// </summary>
    public static partial class ClawSceneBuilder
    {
        public const string ProloguePath = Root + "/Scenes/Prologue.unity";
        public const string PrologueGeneratedDir = Root + "/Generated_Prologue";
        public static readonly Vector3 ProloguePlayerStart = new Vector3(0.3f, 0f, ShopFrontZ + 0.9f);

        [MenuItem("Claw/5. 새벽 프롤로그 씬 다시 만들기")]
        public static void BuildPrologueMenu()
        {
            EnsureUrp();
            BuildPrologue();
        }

        public static void BuildPrologueBatch()
        {
            EnsureUrp();
            BuildPrologue();
            Debug.Log("[ClawSceneBuilder] 완료: " + ProloguePath);
        }

        /// <summary>본편 메뉴를 첫 씬으로 두고, 시험장도 직접 열 수 있게 등록한다.</summary>
        static void RegisterScenes()
        {
            var list = new List<EditorBuildSettingsScene>();
            foreach (var path in new[] { BootPath, ProloguePath, ShopPath, ScenePath })
                if (File.Exists(path)) list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        public static void BuildPrologue()
        {
            var tuning = EnsureTuning();
            EnableAdditionalLightShadows();
            ClawMaterials.ClearCache();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var visuals = new ClawVisualAssets();

            // 새벽: 거의 깜깜한 실내 + 옅은 안개. 해는 없다.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.035f, 0.04f, 0.06f);
            RenderSettings.ambientEquatorColor = new Color(0.025f, 0.025f, 0.035f);
            RenderSettings.ambientGroundColor = new Color(0.012f, 0.012f, 0.016f);
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.040f;
            RenderSettings.fogColor = new Color(0.008f, 0.01f, 0.016f);

            var world = new GameObject("World").transform;
            BuildRoom(world, visuals, night: true);

            // 귀신 들린 기계: 낮의 대표 기계 자리(안쪽 벽 가운데). 인형은 적게 넣어 움직임이 보이게.
            var res = ClawMachineBuilder.Build(world, tuning, MainMachinePos, Quaternion.identity, spawnPrizes: false,
                cabinetModel: visuals.Get("Cabinet"), frameModel: visuals.Get("GlassFrame"), name: "ClawMachine_Haunted");
            var glass = new Bounds(
                new Vector3(0, (ClawMachineBuilder.FloorY + ClawMachineBuilder.GlassTopY) * 0.5f, 0),
                new Vector3(ClawMachineBuilder.HalfX * 2f, ClawMachineBuilder.GlassTopY - ClawMachineBuilder.FloorY, ClawMachineBuilder.HalfZ * 2f));
            var darkMaterials = new Dictionary<Material, Material>();
            DarkenMachineExterior(res.machine, darkMaterials);
            AddNightMachineLighting(res.machine, glass, 0, haunted: true);
            var possessedPrize = SpawnHauntedPrizes(res.root, tuning, visuals);
            AssignAudioClips(res.machine.clawAudio);

            var others = new List<ClawMachine>();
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
                DarkenMachineExterior(built.machine, darkMaterials);
                AddNightMachineLighting(built.machine, glass, index, haunted: false);
                AssignAudioClips(built.machine.clawAudio);
                others.Add(built.machine);
                index++;
            }
            SettlePhysics(400);

            // 플레이어·카메라·손전등
            var player = BuildPlayer(world, ProloguePlayerStart, visuals.Get("Player"));
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.005f, 0.006f, 0.01f);
            cam.nearClipPlane = 0.02f;
            cam.fieldOfView = 62f;
            cam.allowMSAA = true;
            camGo.AddComponent<AudioListener>();
            var cameraData = camGo.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraData.requiresDepthTexture = true;
            cameraData.antialiasing = AntialiasingMode.None;
            var flashlight = BuildFlashlight(camGo.transform, out var flashlightBeam);
            var sightVolume = BuildNightPostProcessing(out var sightEntryPulse, out var finalScarePulse);

            var rig = new GameObject("CameraRig").AddComponent<CameraRig>();
            rig.eye = cam;
            rig.player = player;
            var startEye = rig.EyePose(player.transform.position, 0f, 4f, 0f);
            camGo.transform.SetPositionAndRotation(startEye.position, startEye.rotation);

            var input = new GameObject("InputHub").AddComponent<InputHub>();
            rig.input = input;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            // 기계 조작은 낮과 같은 GameSession을 쓴다(지갑 0원, 귀신 들린 기계 하나만, 낮 HUD 없음). 퇴마 단계에서 켠다.
            var session = new GameObject("GameSession").AddComponent<GameSession>();
            session.machine = res.machine;
            session.machines = new[] { res.machine };
            session.player = player;
            session.cameraRig = rig;
            session.input = input;
            session.standPoint = res.standPoint;
            session.startMoney = 0;
            session.enabled = false;

            var hud = BuildPrologueHud();
            GhostWomanBuilder.ClearCache();
            _ghostMeshes.Clear();
            var ghost = BuildGhost(world, player.transform, out var ghostLight);
            var finalFace = BuildFinalFace(world, out var faceHead);

            // 귀신 들린 인형: 붉은 기운(보는 눈) + 봉인 부적
            var possessed = possessedPrize.gameObject.AddComponent<PossessedPrize>();
            possessed.machine = res.machine;
            possessed.watcher = player.transform;
            var (auraRenderers, auraLight) = BuildAura(possessedPrize.transform);
            possessed.aura = auraRenderers;
            possessed.auraLight = auraLight;
            possessed.talisman = BuildTalisman(possessedPrize.transform);

            // 보는 눈
            var sightGo = new GameObject("SpiritSight");
            var sight = sightGo.AddComponent<SpiritSight>();
            sight.eye = cam;
            sight.sightVolume = sightVolume;
            sight.entryPulse = sightEntryPulse;
            sight.ghost = ghost.transform;
            sight.revealed = ghost.GetComponentsInChildren<Renderer>(true).Concat(auraRenderers).ToArray();
            sight.revealedLights = new[] { auraLight, ghostLight };
            sight.drone = Source2D(sightGo, "Drone", loop: true);
            sight.whisper = Source2D(sightGo, "Whisper", loop: false);
            sight.heartbeat = Source2D(sightGo, "Heartbeat", loop: true);
            sight.entrySound = Source2D(sightGo, "SightEntry", loop: false);
            foreach (var r in sight.revealed) r.enabled = false;
            foreach (var l in sight.revealedLights) l.enabled = false;
            possessed.sight = sight;
            ghost.sight = sight;

            // 흐름
            var director = new GameObject("PrologueDirector").AddComponent<PrologueDirector>();
            director.session = session;
            director.player = player;
            director.rig = rig;
            director.input = input;
            director.sight = sight;
            director.hud = hud;
            director.haunted = res.machine;
            director.hauntedView = res.lookTarget;
            director.possessed = possessed;
            director.ghost = ghost;
            director.finalFace = finalFace;
            director.finalFaceHead = faceHead;
            director.finalFaceRoll = GhostWomanVariants.Get(GhostWomanVariants.Selected).faceRoll;
            director.music = Object.FindAnyObjectByType<ShopMusic>();
            if (director.music != null) director.music.volume = 0.1f;
            director.flashlight = flashlight;
            director.flashlightBeam = flashlightBeam;
            director.finalScarePulse = finalScarePulse;
            var changer = GameObject.Find("BillChanger").GetComponent<BillChanger>();
            director.changer = changer.transform;
            director.changerDisplay = changer.display;
            var monitorGlows = BuildCctvMonitor(world, director.changer, res.machine.transform);
            director.otherMachines = others.ToArray();
            director.exitZ = ShopFrontZ + 0.8f;
            director.exitHalfWidth = StorefrontDoorWidth * 0.5f;
            director.sfx2D = Source2D(director.gameObject, "Sfx2D", loop: false);
            var behind = new GameObject("BehindSound").AddComponent<AudioSource>();
            behind.playOnAwake = false;
            behind.spatialBlend = 1f;
            behind.rolloffMode = AudioRolloffMode.Linear;
            behind.minDistance = 0.4f;
            behind.maxDistance = 9f;
            behind.dopplerLevel = 0f;
            director.behind = behind;
            director.sceneLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include)
                .Where(l => l != flashlight && !sight.revealedLights.Contains(l) && !l.transform.IsChildOf(finalFace.transform)).ToArray();
            director.glowRenderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include)
                .Where(r => r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("emit_") &&
                            r.GetComponentInParent<Prize>(true) == null && r.GetComponentInParent<GhostFigure>(true) == null &&
                            !r.transform.IsChildOf(finalFace.transform))
                .Concat(monitorGlows)
                .ToArray();

            // 귀신 피부·눈 텍스처는 재질보다 먼저 에셋이 돼야 재질에 참조가 남는다.
            const string ghostTexDir = PrologueGeneratedDir + "_GhostTextures";
            if (Directory.Exists(ghostTexDir)) AssetDatabase.DeleteAsset(ghostTexDir);
            Directory.CreateDirectory(ghostTexDir);
            AssetDatabase.Refresh();
            foreach (var tex in GhostWomanBuilder.GeneratedTextures)
                if (!AssetDatabase.Contains(tex)) AssetDatabase.CreateAsset(tex, ghostTexDir + "/" + tex.name + ".asset");
            PersistGeneratedObjects(scene, PrologueGeneratedDir);
            foreach (var mesh in _ghostMeshes) AssetDatabase.CreateAsset(mesh, PrologueGeneratedDir + "/" + mesh.name + ".asset");
            Directory.CreateDirectory(Path.GetDirectoryName(ProloguePath));
            if (!EditorSceneManager.SaveScene(scene, ProloguePath))
                throw new System.IO.IOException("프롤로그 씬을 저장하지 못했습니다: " + ProloguePath);
            RegisterScenes();
            AssetDatabase.SaveAssets();
            visuals.LogPackMounts();
        }

        /// <summary>손전등 그림자가 보이도록 URP의 추가 조명 그림자를 켠다(낮 씬 조명은 그림자를 쓰지 않아 영향 없음).</summary>
        static void EnableAdditionalLightShadows()
        {
            if (GraphicsSettings.defaultRenderPipeline is not UniversalRenderPipelineAsset urp) return;
            var so = new SerializedObject(urp);
            var p = so.FindProperty("m_AdditionalLightShadowsSupported");
            if (p == null || p.boolValue) return;
            p.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        static AudioSource Source2D(GameObject host, string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(host.transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            return src;
        }

        static Light BuildFlashlight(Transform cam, out Renderer beam)
        {
            var go = Shapes.Empty(cam, "Flashlight", new Vector3(0.12f, -0.1f, 0.05f));
            go.transform.localRotation = PrologueDirector.FlashlightRotation(Quaternion.identity);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1f, 0.94f, 0.84f);
            l.intensity = 24f;
            l.range = 14f;
            l.spotAngle = 50f;
            l.innerSpotAngle = 16f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.9f;
            l.shadowNearPlane = 0.1f;

            var beamMaterial = new Material(LoadPrologueShader("PrologueFlashlightBeam")) { name = "FlashlightDust" };
            beam = Shapes.Visual(PrimitiveType.Cube, go.transform, new Vector3(0f, 0f, 1.85f),
                new Vector3(2.35f, 2.35f, 3.7f), beamMaterial, "Flashlight Dust").GetComponent<Renderer>();
            beam.shadowCastingMode = ShadowCastingMode.Off;
            beam.receiveShadows = false;
            beam.enabled = false;
            return l;
        }

        // ───────── 새벽 조명: 천장 등은 꺼지고 기계 안 조명·비상구 유도등·CCTV 빨간 불·창밖 가로등만 ─────────

        static void BuildNightLighting(Transform room)
        {
            var lighting = Shapes.Empty(room, "NightLighting", Vector3.zero).transform;
            // 꺼진 천장 LED 패널
            var frameM = ClawMaterials.Lit(new Color(0.5f, 0.5f, 0.52f), 0.3f);
            var deadPanelM = ClawMaterials.Lit(new Color(0.32f, 0.33f, 0.36f), 0.6f);
            foreach (float z in new[] { 5.0f, 3.0f, 1.0f, -1.0f, -3.0f, -5.0f })
            foreach (float x in new[] { -3.6f, -1.8f, 0f, 1.8f, 3.6f })
            {
                Shapes.Visual(PrimitiveType.Cube, lighting, new Vector3(x, ShopHeight - 0.012f, z), new Vector3(0.64f, 0.02f, 0.64f), frameM, "PanelFrame")
                    .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                Shapes.Visual(PrimitiveType.Cube, lighting, new Vector3(x, ShopHeight - 0.024f, z), new Vector3(0.58f, 0.006f, 0.58f), deadPanelM, "DeadPanel")
                    .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // 비상구 유도등(문 위, 매장 안쪽을 향함)
            var font = LoadFont();
            var exitSign = Shapes.Empty(lighting, "ExitSign", new Vector3(0f, ShopHeight - 0.37f, ShopFrontZ + 0.1f)).transform;
            exitSign.localRotation = Quaternion.Euler(0f, 180f, 0f); // 글자 앞면(로컬 -Z)이 매장 안(+Z)을 본다
            Shapes.Visual(PrimitiveType.Cube, exitSign, Vector3.zero, new Vector3(0.46f, 0.17f, 0.05f),
                ClawMaterials.Emissive(new Color(0.1f, 0.95f, 0.35f), 2.4f), "Box").GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Label3D(exitSign, "비상구", font, new Vector3(0.05f, 0f, -0.03f), 0.08f, Color.white);
            Shapes.Visual(PrimitiveType.Cube, exitSign, new Vector3(-0.15f, 0f, -0.027f), new Vector3(0.07f, 0.11f, 0.002f),
                ClawMaterials.Lit(Color.white, 0.2f), "RunnerIcon");
            AddPointLight(lighting, "ExitSignLight", new Vector3(0f, ShopHeight - 0.5f, ShopFrontZ + 0.45f), new Color(0.2f, 1f, 0.4f), 0.7f, 3.2f);
            // 왼쪽 벽 아래 작은 유도등
            var guide = Shapes.Visual(PrimitiveType.Cube, lighting, new Vector3(-ShopHalfWidth + 0.01f, 0.35f, -1.6f), new Vector3(0.02f, 0.1f, 0.26f),
                ClawMaterials.Emissive(new Color(0.1f, 0.95f, 0.35f), 1.6f), "FloorGuideLight");
            guide.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            AddPointLight(lighting, "FloorGuideGlow", new Vector3(-ShopHalfWidth + 0.15f, 0.35f, -1.6f), new Color(0.2f, 1f, 0.4f), 0.35f, 1.4f);

            // 지폐교환기 간판 불빛(24시간 켜져 있음): 첫 목표가 어둠 속에서 보이게
            AddPointLight(lighting, "ChangerGlow", new Vector3(-ShopHalfWidth + 0.75f, 1.55f, -4.1f), new Color(1f, 0.82f, 0.4f), 0.45f, 2f);

            // 입구 CCTV는 가운데 통로가 기계에 가려지지 않도록 출입문 옆 천장 모서리로 옮긴다.
            foreach (var housing in room.Cast<Transform>().Where(t => t.name == "CCTV"))
            {
                if (housing.localPosition.z < 0f)
                {
                    var position = housing.localPosition;
                    position.x = -StorefrontDoorWidth * 0.5f;
                    housing.localPosition = position;
                }
                var led = Shapes.Visual(PrimitiveType.Sphere, housing, Vector3.down * 0.075f, Vector3.one * 0.018f,
                    ClawMaterials.Emissive(new Color(1f, 0.05f, 0.05f), 6f), "CctvLed");
                led.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var blink = led.AddComponent<NightFlicker>();
                blink.mode = NightFlicker.Mode.Blink;
                blink.renderers = new[] { led.GetComponent<Renderer>() };
                blink.period = 1.6f;
                blink.duty = 0.5f;
            }

            // 창밖 가로등(주황 나트륨등): 쇼윈도 창틀 그림자가 바닥에 길게 진다
            var street = Shapes.Empty(lighting, "StreetLamp", new Vector3(2.4f, 4.2f, ShopFrontZ - 3.2f));
            street.transform.rotation = Quaternion.LookRotation(new Vector3(0.6f, 0f, ShopFrontZ + 3.5f) - street.transform.position);
            var sl = street.AddComponent<Light>();
            sl.type = LightType.Spot;
            sl.color = new Color(1f, 0.6f, 0.3f);
            sl.intensity = 3.2f;
            sl.range = 16f;
            sl.spotAngle = 80f;
            sl.innerSpotAngle = 35f;
            sl.shadows = LightShadows.Soft;
        }

        static void DarkenMachineExterior(ClawMachine machine, Dictionary<Material, Material> copies)
        {
            // 공용 모델·머티리얼은 그대로 두고 이 씬에서 쓰는 복사본만 저장한다.
            foreach (var renderer in machine.GetComponentsInChildren<Renderer>())
            {
                if (renderer.GetComponentInParent<Prize>() != null) continue;
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (source == null || !source.HasProperty("_EmissionColor") || !source.IsKeywordEnabled("_EMISSION")) continue;
                    if (!copies.TryGetValue(source, out var copy))
                    {
                        copy = new Material(source) { name = source.name + "_NightOff" };
                        copy.DisableKeyword("_EMISSION");
                        copy.SetColor("_EmissionColor", Color.black);
                        copy.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                        copies.Add(source, copy);
                    }
                    materials[i] = copy;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
            foreach (var light in machine.successLights.lights) light.enabled = false;
        }

        /// <summary>
        /// 새벽의 기계 조명. 귀신 들린 기계는 안쪽이 환하고, 나머지는 몇 대만 켜져 있거나 고장 나 지직거린다.
        /// </summary>
        static void AddNightMachineLighting(ClawMachine machine, Bounds glass, int seed, bool haunted)
        {
            var root = Shapes.Empty(machine.transform, "MachineLighting", Vector3.zero).transform;
            int kind = haunted ? -1 : seed % 8; // 0 켜짐, 1 희미, 3 고장, 나머지는 꺼짐
            var barM = kind switch
            {
                -1 => ClawMaterials.Emissive(new Color(0.85f, 0.95f, 1f), 3f),
                0 => ClawMaterials.Emissive(new Color(0.8f, 0.9f, 1f), 1.4f),
                1 => ClawMaterials.Emissive(new Color(0.48f, 0.58f, 0.75f), 0.25f),
                3 => ClawMaterials.Emissive(new Color(0.72f, 0.8f, 0.95f), 0.75f),
                _ => ClawMaterials.Lit(new Color(0.3f, 0.3f, 0.32f), 0.5f),
            };
            var bar = Shapes.Visual(PrimitiveType.Cube, root, new Vector3(glass.center.x, glass.max.y - 0.03f, glass.center.z),
                new Vector3(glass.size.x * 0.85f, 0.015f, 0.05f), barM, "TopLedBar");
            bar.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            if (kind is not (-1 or 0 or 3)) return;
            var inside = new Vector3(glass.center.x, glass.max.y - 0.12f, glass.center.z - 0.05f);
            var light = Shapes.Empty(root, "InsideLight", inside).AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.8f, 0.9f, 1f);
            light.intensity = haunted ? 0.72f : 0.2f;
            light.range = haunted ? 1.9f : 1.3f;
            light.shadows = LightShadows.None;
            machine.successLights.lights = new[] { light };
            if (kind == 3)
            {
                var f = root.gameObject.AddComponent<NightFlicker>();
                f.mode = NightFlicker.Mode.Faulty;
                f.renderers = new[] { bar.GetComponent<Renderer>() };
                f.lights = new[] { light };
                f.faultyGap = 3.5f + seed % 3;
                var buzz = root.gameObject.AddComponent<AudioSource>();
                buzz.playOnAwake = false;
                buzz.spatialBlend = 1f;
                buzz.rolloffMode = AudioRolloffMode.Linear;
                buzz.minDistance = 0.5f;
                buzz.maxDistance = 6f;
                buzz.volume = 0.35f;
                f.buzz = buzz;
            }
        }

        /// <summary>귀신 들린 기계 안 인형(적게). 귀신 들린 곰은 안쪽 오른편, 출구(앞 왼쪽)에서 가장 멀다.</summary>
        static Prize SpawnHauntedPrizes(Transform machineRoot, ClawTuning tuning, ClawVisualAssets visuals)
        {
            var container = Shapes.Empty(machineRoot, "Prizes", Vector3.zero).transform;
            (int index, float x, float z)[] layout =
            {
                (0, 0.17f, 0.15f),   // 귀신 들린 곰
                (0, -0.18f, 0.0f),   // 똑같이 생긴 평범한 곰(보는 눈 없이는 구별 못 함)
                (1, -0.04f, 0.2f), (2, 0.3f, 0.02f), (3, -0.27f, 0.17f), (4, 0.04f, -0.06f),
                (1, 0.27f, -0.2f), (2, -0.05f, 0.05f), (4, 0.12f, -0.22f),
            };
            Prize first = null;
            int i = 0;
            foreach (var (idx, x, z) in layout)
            {
                var local = new Vector3(x, ClawMachineBuilder.FloorY + 0.1f + 0.04f * (i % 2), z);
                var rot = Quaternion.Euler(0f, 180f + (i * 47f) % 50f - 25f, 0f);
                var p = PrizeFactory.Create(tuning, idx, container, machineRoot.TransformPoint(local), machineRoot.rotation * rot,
                    visuals.Get("Prize" + tuning.prizes[idx].shape));
                if (first == null)
                {
                    first = p;
                    p.name = "Prize_Possessed";
                }
                i++;
            }
            return first;
        }

        // ───────── 귀신 ─────────

        static Material TransparentGlow(Color color, float alpha)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "PossessedAura" };
            color.a = alpha;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 1f); // 더하기
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            // 유리보다 먼저 합성해 안에 있는 인형에서 빛이 나게 한다.
            m.renderQueue = (int)RenderQueue.Transparent - 10;
            return m;
        }

        static readonly List<Mesh> _ghostMeshes = new List<Mesh>();

        static GameObject GhostVisual(Transform parent, GhostWomanBuilder.Result built)
        {
            var visual = Shapes.Empty(parent, "Visual", Vector3.zero);
            visual.AddComponent<MeshFilter>().sharedMesh = built.mesh;
            var r = visual.AddComponent<MeshRenderer>();
            r.sharedMaterials = built.materials;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
            _ghostMeshes.Add(built.mesh);
            // 눈알은 따로 두고 플레이어를 따라 굴린다.
            var eyes = visual.AddComponent<GhostEyes>();
            eyes.restForward = built.eyeForward;
            eyes.left = GhostEye(visual.transform, "EyeL", built.eyeMeshL, built.eyeMatsL, built.eyePosL);
            eyes.right = GhostEye(visual.transform, "EyeR", built.eyeMeshR, built.eyeMatsR, built.eyePosR);
            return visual;
        }

        static Transform GhostEye(Transform parent, string name, Mesh mesh, Material[] mats, Vector3 pos)
        {
            var go = Shapes.Empty(parent, name, pos);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;
            _ghostMeshes.Add(mesh);
            return go.transform;
        }

        /// <summary>보는 눈으로만 보이는 처녀귀신: 실사 몸 + 긴 생머리 + 바랜 소복. 팔을 늘어뜨리고 고개를 숙였다.</summary>
        static GhostFigure BuildGhost(Transform world, Transform watcher, out Light glow)
        {
            var go = Shapes.Empty(world, "Ghost", MainMachinePos + PrologueDirector.GhostBesideMachine);
            var built = GhostWomanBuilder.Build("GhostWoman", GhostWomanVariants.Get(GhostWomanVariants.Selected).ghost, upperBodyOnly: false);
            GhostVisual(go.transform, built);

            glow = Shapes.Empty(go.transform, "GhostLight", new Vector3(0.08f, 0.64f, 0.34f)).AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(0.54f, 0.69f, 0.86f);
            glow.intensity = 0.055f;
            glow.range = 1.30f;
            glow.shadows = LightShadows.None;

            var ghost = go.AddComponent<GhostFigure>();
            ghost.watcher = watcher;
            return ghost;
        }

        /// <summary>마지막 얼굴: 같은 귀신이 고개를 들고 입을 벌린 채 눈앞에 있다. headLocal은 두 눈 가운데.</summary>
        static GameObject BuildFinalFace(Transform world, out Vector3 headLocal)
        {
            var go = Shapes.Empty(world, "FinalFace", new Vector3(0f, -10f, ShopFrontZ + 1f));
            var built = GhostWomanBuilder.Build("GhostWomanFace", GhostWomanVariants.Get(GhostWomanVariants.Selected).face, upperBodyOnly: true);
            GhostVisual(go.transform, built);
            headLocal = built.eyeCenter;
            var head = built.eyeCenter;

            var key = Shapes.Empty(go.transform, "ColdFaceLight", head + new Vector3(-0.07f, -0.20f, 0.35f)).AddComponent<Light>();
            key.type = LightType.Spot;
            key.transform.localRotation = Quaternion.LookRotation(head + new Vector3(0f, -0.02f, 0.03f) - key.transform.localPosition);
            key.color = new Color(0.78f, 0.88f, 1f);
            key.intensity = 0.22f;
            key.range = 0.7f;
            key.spotAngle = 75f;
            key.innerSpotAngle = 46f;
            key.shadows = LightShadows.None;

            var rim = Shapes.Empty(go.transform, "ColdRimLight", head + new Vector3(0.19f, 0.08f, -0.16f)).AddComponent<Light>();
            rim.type = LightType.Point;
            rim.color = new Color(0.54f, 0.69f, 0.88f);
            rim.intensity = 0.48f;
            rim.range = 0.52f;
            rim.shadows = LightShadows.None;
            go.SetActive(false);
            return go;
        }

        /// <summary>보는 눈에만 보이는 붉은 기운: 반투명 덩어리 + 붉은 눈 두 개 + 작은 붉은 빛.</summary>
        static (Renderer[] renderers, Light light) BuildAura(Transform prize)
        {
            var b = LocalBounds(prize);
            var root = Shapes.Empty(prize, "Aura", b.center).transform;
            var glow = Shapes.Visual(PrimitiveType.Sphere, root, Vector3.zero, b.size * 1.32f + Vector3.one * 0.025f,
                TransparentGlow(new Color(1.65f, 0.013f, 0.007f), 0.39f), "Glow");
            var eyeM = ClawMaterials.Emissive(new Color(1f, 0.008f, 0.004f), 10f);
            float eyeY = b.extents.y * 0.45f, eyeZ = b.extents.z * 0.95f + 0.004f;
            var eyeL = Shapes.Visual(PrimitiveType.Sphere, root, new Vector3(-0.018f, eyeY, eyeZ), Vector3.one * 0.012f, eyeM, "EyeL");
            var eyeR = Shapes.Visual(PrimitiveType.Sphere, root, new Vector3(0.018f, eyeY, eyeZ), Vector3.one * 0.012f, eyeM, "EyeR");
            var renderers = new[] { glow.GetComponent<Renderer>(), eyeL.GetComponent<Renderer>(), eyeR.GetComponent<Renderer>() };
            foreach (var r in renderers) r.shadowCastingMode = ShadowCastingMode.Off;
            var light = Shapes.Empty(root, "AuraLight", Vector3.up * 0.04f).AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.06f, 0.025f);
            light.intensity = 0.75f;
            light.range = 0.8f;
            light.shadows = LightShadows.None;
            return (renderers, light);
        }

        /// <summary>봉인 부적: 노란 종이에 붉은 글씨. 인형 앞면에 붙는다(평소 꺼짐).</summary>
        static GameObject BuildTalisman(Transform prize)
        {
            var b = LocalBounds(prize);
            var root = Shapes.Empty(prize, "Talisman", new Vector3(b.center.x, b.center.y, b.max.z + 0.004f)).transform;
            root.localRotation = Quaternion.Euler(0f, 180f, 6f); // 글자 앞면(로컬 -Z)이 인형 앞(+Z)을 본다
            var paper = Shapes.Visual(PrimitiveType.Cube, root, Vector3.zero, new Vector3(0.06f, 0.1f, 0.002f),
                ClawMaterials.Emissive(new Color(1f, 0.85f, 0.3f), 0.35f), "Paper");
            paper.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Label3D(root, "封", LoadFont(), new Vector3(0f, 0.012f, -0.0015f), 0.03f, new Color(0.75f, 0.05f, 0.05f));
            Label3D(root, "急急如律令", LoadFont(), new Vector3(0f, -0.028f, -0.0015f), 0.007f, new Color(0.75f, 0.05f, 0.05f));
            root.gameObject.SetActive(false);
            return root.gameObject;
        }

        /// <summary>자식 메시들을 모은 경계(대상 로컬 좌표).</summary>
        static Bounds LocalBounds(Transform owner)
        {
            bool found = false;
            Bounds b = default;
            foreach (var mf in owner.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = owner.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (found) b.Encapsulate(p); else { b = new Bounds(p, Vector3.zero); found = true; }
                }
            }
            return found ? b : new Bounds(Vector3.up * 0.05f, Vector3.one * 0.12f);
        }

        // ───────── 화면 효과 ─────────

        /// <summary>새벽 볼륨(어둡고 거친 화면) + 보는 눈 볼륨(무게 0에서 시작). 보는 눈 볼륨을 돌려준다.</summary>
        static Volume BuildNightPostProcessing(out Volume entryPulse, out Volume finalScarePulse)
        {
            const string nightPath = Root + "/Settings/NightVolume.asset";
            const string sightPath = Root + "/Settings/SightVolume.asset";
            AssetDatabase.DeleteAsset(nightPath);
            AssetDatabase.DeleteAsset(sightPath);

            var night = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(night, nightPath);
            var bloom = night.Add<Bloom>(true);
            bloom.threshold.value = 1.15f;
            bloom.intensity.value = 0.32f;
            bloom.scatter.value = 0.7f;
            night.Add<Tonemapping>(true).mode.value = TonemappingMode.ACES;
            var adjust = night.Add<ColorAdjustments>(true);
            adjust.postExposure.value = 0.35f;
            adjust.contrast.value = 18f;
            adjust.saturation.value = -28f;
            adjust.colorFilter.value = Color.white;
            adjust.hueShift.overrideState = false;
            var wb = night.Add<WhiteBalance>(true);
            wb.temperature.value = -14f;
            wb.tint.value = 4f;
            var vignette = night.Add<Vignette>(true);
            vignette.intensity.value = 0.38f;
            vignette.smoothness.value = 0.45f;
            vignette.color.value = Color.black;
            var grain = night.Add<FilmGrain>(true);
            grain.type.value = FilmGrainLookup.Medium3;
            grain.intensity.value = 0.38f;
            grain.response.value = 0.75f;
            foreach (var c in night.components) AssetDatabase.AddObjectToAsset(c, night);
            EditorUtility.SetDirty(night);

            var sight = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(sight, sightPath);
            var sAdjust = sight.Add<ColorAdjustments>(true);
            sAdjust.postExposure.value = 0.24f;
            sAdjust.contrast.value = 29f;
            sAdjust.saturation.value = -38f;
            sAdjust.colorFilter.value = new Color(1f, 0.85f, 0.86f);
            sAdjust.hueShift.overrideState = false;
            var sVignette = sight.Add<Vignette>(true);
            sVignette.intensity.value = 0.50f;
            sVignette.smoothness.value = 0.76f;
            sVignette.color.value = new Color(0.34f, 0.025f, 0.034f);
            sight.Add<ChromaticAberration>(true).intensity.value = 0.75f;
            sight.Add<LensDistortion>(true).intensity.value = -0.22f;
            var sGrain = sight.Add<FilmGrain>(true);
            sGrain.type.value = FilmGrainLookup.Large02;
            sGrain.intensity.value = 0.8f;
            foreach (var c in sight.components) AssetDatabase.AddObjectToAsset(c, sight);
            EditorUtility.SetDirty(sight);

            var pulseProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            pulseProfile.name = "Sight Entry Distortion";
            var pulseDistortion = pulseProfile.Add<LensDistortion>(false);
            pulseDistortion.intensity.Override(-0.58f);
            AssetDatabase.AddObjectToAsset(pulseProfile, sight);
            AssetDatabase.AddObjectToAsset(pulseDistortion, sight);
            EditorUtility.SetDirty(pulseProfile);

            var finalProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            finalProfile.name = "Final Scare Distortion";
            var finalDistortion = finalProfile.Add<LensDistortion>(false);
            finalDistortion.intensity.Override(-0.44f);
            var finalChroma = finalProfile.Add<ChromaticAberration>(true);
            finalChroma.intensity.value = 0.85f;
            AssetDatabase.AddObjectToAsset(finalProfile, night);
            AssetDatabase.AddObjectToAsset(finalDistortion, night);
            AssetDatabase.AddObjectToAsset(finalChroma, night);
            EditorUtility.SetDirty(finalProfile);
            AssetDatabase.SaveAssets();

            var nightVolume = new GameObject("Night Volume").AddComponent<Volume>();
            nightVolume.isGlobal = true;
            nightVolume.sharedProfile = night;
            var sightVolume = new GameObject("Sight Volume").AddComponent<Volume>();
            sightVolume.isGlobal = true;
            sightVolume.priority = 10f;
            sightVolume.weight = 0f;
            sightVolume.sharedProfile = sight;
            entryPulse = new GameObject("Sight Entry Volume").AddComponent<Volume>();
            entryPulse.isGlobal = true;
            entryPulse.priority = 11f;
            entryPulse.weight = 0f;
            entryPulse.sharedProfile = pulseProfile;
            finalScarePulse = new GameObject("Final Scare Volume").AddComponent<Volume>();
            finalScarePulse.isGlobal = true;
            finalScarePulse.priority = 12f;
            finalScarePulse.weight = 0f;
            finalScarePulse.sharedProfile = finalProfile;
            return sightVolume;
        }

        // ───────── 화면 표시 ─────────

        static Shader LoadPrologueShader(string name)
        {
            var path = Root + "/Shaders/" + name + ".shader";
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (shader == null) throw new FileNotFoundException("Prologue shader is missing.", path);
            return shader;
        }

        static Renderer[] BuildCctvMonitor(Transform world, Transform changer, Transform haunted)
        {
            var monitor = Shapes.Empty(changer, "CCTV Monitor", new Vector3(0.56f, 1.58f, -0.09f)).transform;
            var casing = ClawMaterials.Lit(new Color(0.025f, 0.027f, 0.031f), 0.24f);
            Shapes.Visual(PrimitiveType.Cube, monitor, Vector3.zero, new Vector3(0.51f, 0.395f, 0.18f),
                casing, "MonitorCase");
            Shapes.Visual(PrimitiveType.Cube, monitor, new Vector3(0f, -0.07f, 0.205f),
                new Vector3(0.12f, 0.09f, 0.23f), casing, "WallMount");
            var signalMaterial = new Material(LoadPrologueShader("PrologueSignal")) { name = "CCTV Signal" };
            var picture = Shapes.Visual(PrimitiveType.Quad, monitor, new Vector3(0f, 0f, -0.091f),
                new Vector3(0.45f, 0.3375f, 1f), signalMaterial, "CCTV Picture").GetComponent<Renderer>();
            picture.shadowCastingMode = ShadowCastingMode.Off;
            var font = LoadFont();
            var ink = new Color(0.69f, 0.82f, 0.80f);
            var label = Label3D(monitor, "CAM 03", font, new Vector3(-0.205f, 0.153f, -0.093f), 0.028f, ink);
            label.anchor = TextAnchor.UpperLeft;
            label.alignment = TextAlignment.Left;
            var clock = Label3D(monitor, LoFiScreen.InitialTimestamp, font,
                new Vector3(0.205f, -0.15f, -0.093f), 0.028f, ink);
            clock.anchor = TextAnchor.LowerRight;
            clock.alignment = TextAlignment.Right;

            var glow = Shapes.Empty(monitor, "Screen Glow", new Vector3(0f, 0f, -0.17f)).AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(0.60f, 0.77f, 1f);
            glow.intensity = 0.095f;
            glow.range = 0.57f;
            glow.shadows = LightShadows.None;

            var housing = world.GetComponentsInChildren<Transform>()
                .Where(t => t.name == "CCTV").OrderBy(t => t.position.z).First();
            var camera = Shapes.Empty(housing, "CAM 03", new Vector3(0.075f, -0.10f, 0.08f)).AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.008f, 0.012f, 0.018f);
            camera.nearClipPlane = 0.04f;
            camera.farClipPlane = 20f;
            camera.fieldOfView = 23f;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.transform.LookAt(haunted.TransformPoint(new Vector3(0f, 1.17f, -1.05f)));
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>().renderShadows = false;
            var feed = camera.gameObject.AddComponent<LoFiScreen>();
            feed.picture = picture;
            feed.timestamp = clock;
            return new[] { picture, label.GetComponent<Renderer>(), clock.GetComponent<Renderer>() };
        }

        static PrologueHud BuildPrologueHud()
        {
            var font = LoadFont();
            var canvasGo = new GameObject("PrologueHUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var hud = canvasGo.AddComponent<PrologueHud>();
            var rt = (RectTransform)canvasGo.transform;

            hud.objective = Label(rt, "Objective", font, 26, TextAnchor.UpperLeft, Vector2.zero, new Vector2(900, 40), new Vector2(0, 1), new Vector2(44, -40));
            hud.objective.color = new Color(0.85f, 0.85f, 0.88f, 0.8f);
            ((RectTransform)hud.objective.transform).pivot = new Vector2(0, 1);
            hud.info = Label(rt, "Info", font, 26, TextAnchor.LowerRight, Vector2.zero, new Vector2(700, 40), new Vector2(1, 0), new Vector2(-44, 40));
            ((RectTransform)hud.info.transform).pivot = new Vector2(1, 0);
            hud.info.color = new Color(0.9f, 0.9f, 0.92f, 0.8f);

            // 알아챔 게이지(가운데 위): 글자 + 가는 막대
            var gauge = new GameObject("Gauge", typeof(RectTransform));
            var gRt = (RectTransform)gauge.transform;
            gRt.SetParent(rt, false);
            gRt.anchorMin = gRt.anchorMax = new Vector2(0.5f, 1f);
            gRt.pivot = new Vector2(0.5f, 1f);
            gRt.anchoredPosition = new Vector2(0, -34);
            gRt.sizeDelta = new Vector2(380, 50);
            hud.gaugeRoot = gauge;
            hud.gaugeLabel = Label(gRt, "Label", font, 22, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(380, 26), new Vector2(0.5f, 1f), Vector2.zero);
            hud.gaugeLabel.text = "◉  알아챔";
            ((RectTransform)hud.gaugeLabel.transform).pivot = new Vector2(0.5f, 1f);
            var bg = Panel(gRt, "Bar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 6), new Vector2(360, 8), new Color(0f, 0f, 0f, 0.55f));
            var fill = Panel(bg, "Fill", new Vector2(0, 0), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, new Color(0.8f, 0.1f, 0.1f));
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            hud.gaugeFill = fill.GetComponent<Image>();
            gauge.SetActive(false);

            hud.hint = Label(rt, "Hint", font, 26, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1400, 40), new Vector2(0.5f, 0f), new Vector2(0, 58));
            hud.hint.color = new Color(1f, 1f, 1f, 0.7f);

            var fade = Panel(rt, "Fade", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            Stretch(fade);
            fade.GetComponent<Image>().raycastTarget = false;
            hud.fade = fade.GetComponent<Image>();

            hud.subtitle = Label(rt, "Subtitle", font, 34, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1600, 50), new Vector2(0.5f, 0f), new Vector2(0, 130));
            hud.title = Label(rt, "Title", font, 52, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1600, 300), new Vector2(0.5f, 0.5f), Vector2.zero);
            hud.title.color = new Color(0.92f, 0.92f, 0.95f);
            foreach (var t in new[] { hud.subtitle, hud.title, hud.objective, hud.info, hud.hint }) t.text = "";
            return hud;
        }
    }
}
