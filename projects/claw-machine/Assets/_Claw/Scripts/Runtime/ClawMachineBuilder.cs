using System.Collections.Generic;
using UnityEngine;

namespace Claw
{
    /// <summary>
    /// 뽑기 기계 1대를 기본 도형으로 조립한다. 에디터 씬 빌더와 PlayMode 테스트가 같이 쓴다.
    /// 좌표(기계 로컬): 원점 = 바닥 중앙, -Z = 플레이어가 서는 정면, 플레이 바닥 높이 0.85m.
    /// 외형(Visual)과 물리(콜라이더)를 나눠 두어 나중에 에셋 모델로 바꿔 끼울 수 있다.
    /// </summary>
    public static class ClawMachineBuilder
    {
        public const float FloorY = 0.85f;
        public const float SlabBottomY = 0.6f;
        public const float GlassTopY = 1.85f;
        public const float HalfX = 0.45f;   // 바깥 패널 중심
        public const float HalfZ = 0.40f;
        public const float InnerX = 0.435f; // 안쪽 면
        public const float InnerZ = 0.385f;
        public const float HoleSize = 0.2f;
        public const float GantryY = 1.78f;
        /// <summary>손가락 위 마디 길이(m)</summary>
        public const float UpperLength = 0.09f;
        /// <summary>손가락 아래 마디(갈고리) 길이(m)</summary>
        public const float TipLength = 0.065f;
        /// <summary>아래 마디가 안쪽으로 기운 각도(도). 클수록 받침대처럼 되어 힘과 무관하게 버틴다</summary>
        public const float TipAngle = 55f;
        internal const float ReleaseGlassMargin = 0.003f;

        public struct Result
        {
            public ClawMachine machine;
            public Transform root;
            public Transform standPoint;
            public Transform lookTarget;
            public List<Prize> prizes;
        }

        static Vector2 HoleMin => new Vector2(-InnerX, -InnerZ);
        static Vector2 HoleMax => new Vector2(-InnerX + HoleSize, -InnerZ + HoleSize);
        public static Vector2 ExitCenter => (HoleMin + HoleMax) * 0.5f;

        public static Result Build(Transform parent, ClawTuning tuning, Vector3 position, Quaternion rotation,
            bool spawnPrizes = true, int seed = 12345, ClawVisualModel cabinetModel = null,
            ClawVisualModel frameModel = null, System.Func<PrizeShape, ClawVisualModel> prizeModel = null,
            bool fullLights = true, string name = "ClawMachine", float shopExitGuardHeight = 0f, bool shopMini = false)
        {
            int glassLayer = ClawPhysicsLayers.Require(ClawPhysicsLayers.CabinetGlass);
            var rootGo = new GameObject(name);
            var root = rootGo.transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(position, rotation);

            var body = ClawMaterials.Lit(new Color(1f, 0.55f, 0.72f), 0.45f);
            var trim = ClawMaterials.Lit(new Color(1f, 0.92f, 0.55f), 0.5f);
            var inner = ClawMaterials.Lit(new Color(0.55f, 0.35f, 0.75f), 0.2f);
            var dark = ClawMaterials.Lit(new Color(0.1f, 0.08f, 0.12f), 0.3f);
            var metal = ClawMaterials.Lit(new Color(0.78f, 0.8f, 0.85f), 0.8f, 0.9f);
            var glass = ClawMaterials.Glass();

            var floorPm = new PhysicsMaterial("machine_floor") { staticFriction = 0.6f, dynamicFriction = 0.5f };
            var glassPm = new PhysicsMaterial("machine_glass") { staticFriction = 0.15f, dynamicFriction = 0.1f };

            // ── 캐비닛 아래쪽 ──
            var cab = Shapes.Empty(root, "Cabinet", Vector3.zero).transform;
            float t = HalfX - InnerX; // 패널 두께의 절반
            Shapes.SolidBox(cab, "PanelLeft", new Vector3(-HalfX, FloorY * 0.5f, 0), new Vector3(t * 2, FloorY, HalfZ * 2 + t * 2), body);
            Shapes.SolidBox(cab, "PanelRight", new Vector3(HalfX, FloorY * 0.5f, 0), new Vector3(t * 2, FloorY, HalfZ * 2 + t * 2), body);
            Shapes.SolidBox(cab, "PanelFront", new Vector3(0, FloorY * 0.5f, -HalfZ), new Vector3(HalfX * 2, FloorY, t * 2), body);
            Shapes.SolidBox(cab, "PanelBack", new Vector3(0, FloorY * 0.5f, HalfZ), new Vector3(HalfX * 2, FloorY, t * 2), body);
            Shapes.SolidBox(cab, "Core", new Vector3(0, SlabBottomY * 0.5f, 0), new Vector3(InnerX * 2, SlabBottomY, InnerZ * 2), body);
            Shapes.SolidBox(cab, "TrimBottom", new Vector3(0, 0.03f, -HalfZ - 0.01f), new Vector3(HalfX * 2 + 0.02f, 0.06f, 0.03f), trim);
            if (cabinetModel != null)
            {
                var cabinetParts = new List<GameObject>();
                foreach (Transform part in cab) cabinetParts.Add(part.gameObject);
                ClawVisualModel.Replace(cabinetModel, cab,
                    new Bounds(new Vector3(0, FloorY * 0.5f, 0), new Vector3(2 * (HalfX + t), FloorY, 2 * (HalfZ + t))),
                    cabinetParts.ToArray());
            }

            // ── 플레이 바닥(출구 구멍 포함) ──
            var floor = Shapes.Empty(root, "PlayFloor", Vector3.zero).transform;
            float slabH = FloorY - SlabBottomY, slabY = (FloorY + SlabBottomY) * 0.5f;
            var hm = HoleMin; var hx = HoleMax;
            // 구멍 뒤쪽 전체 폭
            SlabPiece(floor, "SlabBack", -InnerX, InnerX, hx.y, InnerZ, slabY, slabH, inner, floorPm);
            // 구멍 오른쪽 앞
            SlabPiece(floor, "SlabFrontRight", hx.x, InnerX, -InnerZ, hx.y, slabY, slabH, inner, floorPm);
            // 출구 턱(구멍 안쪽 두 변)
            if (shopExitGuardHeight > 0f)
                AddShopExitGuard(floor, shopExitGuardHeight, floorPm, glassLayer);
            else
            {
                const float lipH = 0.035f, lipT = 0.012f;
                Shapes.SolidBox(floor, "ExitLipSide", new Vector3(hx.x + lipT * 0.5f, FloorY + lipH * 0.5f, (hm.y + hx.y) * 0.5f),
                    new Vector3(lipT, lipH, HoleSize), trim, floorPm);
                Shapes.SolidBox(floor, "ExitLipBack", new Vector3((hm.x + hx.x) * 0.5f + lipT * 0.5f, FloorY + lipH * 0.5f, hx.y + lipT * 0.5f),
                    new Vector3(HoleSize + lipT, lipH, lipT), trim, floorPm);
            }
            // 구멍 바닥(어두운 면)
            Shapes.SolidBox(floor, "ChuteBottom", new Vector3(ExitCenter.x, SlabBottomY + 0.005f, ExitCenter.y),
                new Vector3(HoleSize, 0.01f, HoleSize), dark);

            // 출구 트리거
            var chuteGo = Shapes.Empty(floor, "ExitTrigger", new Vector3(ExitCenter.x, SlabBottomY + 0.1f, ExitCenter.y));
            var trig = chuteGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.size = new Vector3(HoleSize - 0.01f, 0.14f, HoleSize - 0.01f);
            var chute = chuteGo.AddComponent<ExitChute>();

            // 경품 배출구(정면 바깥 아래)
            var tray = Shapes.Empty(root, "PrizeTray", Vector3.zero).transform;
            Shapes.SolidBox(tray, "TrayShelf", new Vector3(-0.27f, 0.22f, -HalfZ - 0.09f), new Vector3(0.3f, 0.02f, 0.16f), dark, floorPm);
            Shapes.SolidBox(tray, "TrayLip", new Vector3(-0.27f, 0.26f, -HalfZ - 0.17f), new Vector3(0.3f, 0.08f, 0.01f), trim);
            Shapes.SolidBox(tray, "TraySideL", new Vector3(-0.42f, 0.26f, -HalfZ - 0.09f), new Vector3(0.01f, 0.08f, 0.16f), trim);
            Shapes.SolidBox(tray, "TraySideR", new Vector3(-0.12f, 0.26f, -HalfZ - 0.09f), new Vector3(0.01f, 0.08f, 0.16f), trim);
            var trayPoint = Shapes.Empty(tray, "TrayDropPoint", new Vector3(-0.27f, 0.36f, -HalfZ - 0.09f)).transform;
            chute.prizeTray = trayPoint;

            // ── 유리와 지붕 ──
            var glassRoot = Shapes.Empty(root, "Glass", Vector3.zero).transform;
            float gh = GlassTopY - FloorY, gy = (GlassTopY + FloorY) * 0.5f;
            Shapes.SolidBox(glassRoot, "GlassFront", new Vector3(0, gy, -HalfZ), new Vector3(HalfX * 2, gh, 0.01f), glass, glassPm).layer = glassLayer;
            Shapes.SolidBox(glassRoot, "GlassBack", new Vector3(0, gy, HalfZ), new Vector3(HalfX * 2, gh, 0.01f), inner, glassPm).layer = glassLayer;
            Shapes.SolidBox(glassRoot, "GlassLeft", new Vector3(-HalfX, gy, 0), new Vector3(0.01f, gh, HalfZ * 2), glass, glassPm).layer = glassLayer;
            Shapes.SolidBox(glassRoot, "GlassRight", new Vector3(HalfX, gy, 0), new Vector3(0.01f, gh, HalfZ * 2), glass, glassPm).layer = glassLayer;
            var pillars = new List<GameObject>(4);
            // The 40 mm posts sit outside both the pane's inner face and the Shop collision plane.
            const float pillarX = HalfX + 0.017f, pillarZ = HalfZ + 0.017f;
            foreach (var px in new[] { -pillarX, pillarX })
            foreach (var pz in new[] { -pillarZ, pillarZ })
                pillars.Add(Shapes.Visual(PrimitiveType.Cube, glassRoot, new Vector3(px, gy, pz), new Vector3(0.04f, gh, 0.04f), trim, "Pillar"));
            ClawVisualModel.Replace(frameModel, glassRoot,
                new Bounds(new Vector3(0, gy, 0), new Vector3(HalfX * 2 + 0.04f, gh, HalfZ * 2 + 0.04f)), pillars.ToArray());
            Shapes.SolidBox(root, "Roof", new Vector3(0, GlassTopY + 0.05f, 0), new Vector3(HalfX * 2 + 0.04f, 0.1f, HalfZ * 2 + 0.04f), body);
            // Mount the visual sign along the front fascia without moving the solid roof.
            const float marqueeTop = 2.0f;
            const float marqueeY = (GlassTopY + marqueeTop) * 0.5f;
            var marquee = Shapes.Visual(PrimitiveType.Cube, root, new Vector3(0, marqueeY, -HalfZ - 0.035f),
                new Vector3(HalfX * 2, marqueeTop - GlassTopY, 0.05f), ClawMaterials.Emissive(new Color(1f, 0.75f, 0.3f), 1.5f), "Marquee");

            // ── 조작 패널(외형) ──
            var panel = Shapes.Empty(root, "ControlPanel", Vector3.zero).transform;
            Shapes.SolidBox(panel, "PanelDesk", new Vector3(0, FloorY - 0.03f, -HalfZ - 0.09f), new Vector3(HalfX * 2, 0.06f, 0.18f), trim);
            bool shop = shopExitGuardHeight > 0f;
            float leverX = shop ? 0.15f : -0.15f;
            var joystick = Shapes.Empty(panel, "JoystickPivot", new Vector3(leverX, FloorY, -HalfZ - 0.1f)).transform;
            Shapes.Visual(PrimitiveType.Cylinder, joystick, Vector3.up * 0.04f, new Vector3(0.015f, 0.04f, 0.015f), dark, "JoystickShaft");
            var joystickBall = Shapes.Visual(PrimitiveType.Sphere, joystick, Vector3.up * 0.09f, Vector3.one * 0.045f,
                ClawMaterials.Lit(new Color(0.95f, 0.2f, 0.25f), 0.7f), "JoystickBall");
            var dropButton = Shapes.Visual(PrimitiveType.Cylinder, panel, new Vector3(-leverX, FloorY + 0.005f, -HalfZ - 0.1f), new Vector3(0.06f, 0.012f, 0.06f),
                ClawMaterials.Emissive(new Color(0.2f, 0.85f, 1f), 1.2f), "DropButton");
            // 동전 투입구: 패널 오른쪽 위 금속판 + 세로 틈 + 주황 불빛
            var slotPos = new Vector3(0.33f, FloorY, -HalfZ - 0.1f);
            Shapes.Visual(PrimitiveType.Cube, panel, slotPos + new Vector3(0, 0.004f, 0), new Vector3(0.07f, 0.008f, 0.09f),
                ClawMaterials.Lit(new Color(0.78f, 0.8f, 0.85f), 0.8f, 0.9f), "CoinPlate");
            Shapes.Visual(PrimitiveType.Cube, panel, slotPos + new Vector3(0, 0.0085f, 0.005f), new Vector3(0.006f, 0.002f, 0.034f), dark, "CoinSlit");
            Shapes.Visual(PrimitiveType.Cube, panel, slotPos + new Vector3(0, 0.0085f, -0.032f), new Vector3(0.05f, 0.002f, 0.012f),
                ClawMaterials.Emissive(new Color(1f, 0.6f, 0.15f), 1.6f), "CoinLight");
            var coinSlot = Shapes.Empty(panel, "CoinSlot", slotPos + new Vector3(0, 0.009f, 0.005f)).transform;

            // ── 갠트리 ──
            var mech = Shapes.Empty(root, "Mechanism", Vector3.zero).transform;
            Shapes.Visual(PrimitiveType.Cube, mech, new Vector3(0, GantryY + 0.03f, -InnerZ + 0.01f), new Vector3(InnerX * 2, 0.02f, 0.02f), metal, "RailFront");
            Shapes.Visual(PrimitiveType.Cube, mech, new Vector3(0, GantryY + 0.03f, InnerZ - 0.01f), new Vector3(InnerX * 2, 0.02f, 0.02f), metal, "RailBack");
            var bar = Shapes.Visual(PrimitiveType.Cube, mech, new Vector3(0, GantryY + 0.045f, 0), new Vector3(0.03f, 0.025f, InnerZ * 2), metal, "GantryBar");

            var home = ExitCenter + new Vector2(0.2f, 0.2f);
            var carriage = Shapes.Empty(mech, "GantryCarriage", new Vector3(home.x, GantryY, home.y));
            Shapes.Visual(PrimitiveType.Cube, carriage.transform, new Vector3(0, 0.02f, 0), new Vector3(0.07f, 0.04f, 0.07f), dark, "CarriageVisual");
            var gantryRb = carriage.AddComponent<Rigidbody>();
            gantryRb.isKinematic = true;
            gantryRb.interpolation = RigidbodyInterpolation.Interpolate;
            var line = carriage.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.widthMultiplier = 0.006f;
            line.sharedMaterial = dark;
            line.positionCount = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // ── 집게 몸체 ──
            var clawRoot = Shapes.Empty(mech, "ClawAssembly", Vector3.zero).transform;
            var ropeAnchor = new Vector3(0, 0.05f, 0);
            var clawPos = new Vector3(home.x, GantryY - tuning.restRopeLength - ropeAnchor.y, home.y);
            var clawGo = Shapes.Empty(clawRoot, "ClawHub", clawPos);
            Shapes.Visual(PrimitiveType.Cylinder, clawGo.transform, Vector3.zero, new Vector3(0.095f, 0.03f, 0.095f), metal, "HubVisual");
            Shapes.Visual(PrimitiveType.Cylinder, clawGo.transform, new Vector3(0, 0.04f, 0), new Vector3(0.03f, 0.012f, 0.03f), dark, "RopeClamp");
            var hubCol = clawGo.AddComponent<CapsuleCollider>();
            hubCol.radius = 0.045f;
            hubCol.height = 0.09f;
            hubCol.direction = 1;
            var clawRb = clawGo.AddComponent<Rigidbody>();
            clawRb.mass = tuning.clawMass;
            clawRb.interpolation = RigidbodyInterpolation.Interpolate;
            clawRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var joint = clawGo.AddComponent<ConfigurableJoint>();
            joint.connectedBody = gantryRb;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = ropeAnchor;
            joint.connectedAnchor = Vector3.zero;
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Limited;
            joint.angularXMotion = ConfigurableJointMotion.Free;
            joint.angularZMotion = ConfigurableJointMotion.Free;
            joint.angularYMotion = ConfigurableJointMotion.Locked;
            joint.linearLimit = new SoftJointLimit { limit = tuning.restRopeLength };
            joint.enableCollision = false;

            // ── 손가락 3개 ──
            var fingers = new List<HingeJoint>();
            var fingerCols = new List<Collider>();
            var rubber = ClawMaterials.Lit(new Color(0.2f, 0.2f, 0.22f), 0.2f);
            var fingerPm = new PhysicsMaterial("claw_finger") { staticFriction = 0.6f, dynamicFriction = 0.5f, frictionCombine = PhysicsMaterialCombine.Average };
            var geometry = !shop ? ShopFingerGeometry.Original
                : shopMini ? tuning.shopMiniFingerGeometry : tuning.shopFingerGeometry;
            float lengthScale = (geometry & ShopFingerGeometry.LongerLinks) != 0 ? 1.15f : 1f;
            float upperLength = UpperLength * lengthScale;
            float tipLength = TipLength * lengthScale;
            float hookLength = (geometry & ShopFingerGeometry.InwardHook) != 0 ? 0.018f * lengthScale : 0f;
            for (int k = 0; k < 3; k++)
            {
                float ang = k * 120f;
                var rot = Quaternion.Euler(0, ang, 0);
                var radial = rot * Vector3.forward;
                var pivot = clawPos + radial * 0.042f + Vector3.down * 0.025f;
                var fGo = new GameObject($"Finger{k}");
                fGo.transform.SetParent(clawRoot, false);
                fGo.transform.localPosition = pivot;
                fGo.transform.localRotation = rot;

                // 위 마디(수직) + 아래 마디(안쪽으로 TipAngle 기울어진 경사). 경사면에 실린 인형 무게가
                // 손가락을 벌리는 토크를 만들어, 집게 힘이 약하면 인형이 빠져나간다(실제 갈고리와 같은 원리).
                var upperCenter = new Vector3(0, -upperLength * 0.5f, 0);
                var upperSize = new Vector3(0.022f, upperLength, 0.014f);
                var tipRot = Quaternion.Euler(TipAngle, 0, 0);
                var tipDir = tipRot * Vector3.down;
                var tipStart = Vector3.down * upperLength;
                float straightLength = tipLength - hookLength;
                var tipCenter = tipStart + tipDir * (straightLength * 0.5f);
                var tipSize = new Vector3(0.024f, straightLength, 0.014f);
                var upper = AddBoxCollider(fGo.transform, "Upper", upperCenter, upperSize, fingerPm);
                var tip = AddBoxCollider(fGo.transform, "Tip", tipCenter, tipSize, fingerPm, tipRot);
                fingerCols.Add(upper);
                fingerCols.Add(tip);
                Shapes.Visual(PrimitiveType.Cube, fGo.transform, upperCenter, upperSize, metal, "UpperVisual");
                Shapes.Visual(PrimitiveType.Cube, fGo.transform, tipCenter, tipSize, rubber, "TipVisual", tipRot);
                if (hookLength > 0f)
                {
                    var hookRot = Quaternion.Euler(TipAngle + 30f, 0f, 0f);
                    var hookCenter = tipStart + tipDir * straightLength + hookRot * Vector3.down * (hookLength * 0.5f);
                    var hookSize = new Vector3(tipSize.x, hookLength, tipSize.z);
                    fingerCols.Add(AddBoxCollider(fGo.transform, "TipHook", hookCenter, hookSize, fingerPm, hookRot));
                    Shapes.Visual(PrimitiveType.Cube, fGo.transform, hookCenter, hookSize, rubber, "TipHookVisual", hookRot);
                }

                var frb = fGo.AddComponent<Rigidbody>();
                frb.mass = tuning.fingerMass;
                frb.interpolation = RigidbodyInterpolation.Interpolate;
                frb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                var hinge = fGo.AddComponent<HingeJoint>();
                hinge.connectedBody = clawRb;
                hinge.anchor = Vector3.zero;
                hinge.axis = Vector3.right;
                hinge.useLimits = true;
                hinge.limits = new JointLimits { min = tuning.fingerOpenAngle, max = tuning.fingerClosedAngle };
                hinge.useMotor = true;
                hinge.enableCollision = false;
                fingers.Add(hinge);
            }
            foreach (var a in fingerCols)
            {
                Physics.IgnoreCollision(a, hubCol, true);
                foreach (var b in fingerCols)
                    if (a != b) Physics.IgnoreCollision(a, b, true);
            }

            // ── 조명 ──
            var lightsRoot = Shapes.Empty(root, "Lights", Vector3.zero).transform;
            var lights = new List<Light>
            {
                MakeLight(lightsRoot, "InteriorLight", new Vector3(0, GlassTopY - 0.05f, -0.1f), new Color(1f, 0.95f, 0.88f), 0.35f, 1.6f),
            };
            // 매장에 기계가 많으면 실시간 조명 수를 줄인다(전면 마키 조명은 대표 기계만).
            if (fullLights)
            {
                lights.Add(MakeLight(lightsRoot, "MarqueeLightL", new Vector3(-0.3f, marqueeY, -HalfZ - 0.25f), new Color(1f, 0.7f, 0.85f), 0.25f, 1.5f));
                lights.Add(MakeLight(lightsRoot, "MarqueeLightR", new Vector3(0.3f, marqueeY, -HalfZ - 0.25f), new Color(0.7f, 0.85f, 1f), 0.25f, 1.5f));
            }

            // ── 구성 요소 연결 ──
            var machine = rootGo.AddComponent<ClawMachine>();
            machine.waitForEmptyRelease = shop;
            machine.useShopReleaseOpenTorque = shop && shopMini;
            machine.joystickPivot = joystick;
            machine.joystickBall = joystickBall.transform;
            if (shop) machine.dropButton = dropButton.transform;
            machine.coinSlot = coinSlot;
            machine.tuning = tuning;
            machine.gantryBody = gantryRb;
            machine.clawBody = clawRb;
            machine.rope = joint;
            machine.fingers = fingers.ToArray();
            machine.gantryBarVisual = bar.transform;
            machine.ropeLine = line;
            machine.clawRopeAnchor = ropeAnchor;
            float margin = 0.1f;
            machine.playMin = new Vector2(-InnerX + margin, -InnerZ + margin);
            machine.playMax = new Vector2(InnerX - margin, InnerZ - margin);
            machine.exitLocal = shop ? ShopReleasePoint(machine, clawPos, shopExitGuardHeight, shopMini) : ExitCenter;
            machine.homeLocal = home;
            machine.gantryHeight = GantryY;
            chute.machine = machine;

            var audio = mech.gameObject.AddComponent<ClawAudio>();
            audio.machine = machine;
            machine.clawAudio = audio;
            var sl = lightsRoot.gameObject.AddComponent<SuccessLights>();
            sl.lights = lights.ToArray();
            sl.marquee = new Renderer[] { marquee.GetComponent<Renderer>() };
            machine.successLights = sl;

            // ── 시점 기준점(사람이 설 수 있는 위치만) ──
            var stand = Shapes.Empty(root, "StandPoint", new Vector3(0, 0, -0.95f)).transform;
            var look = Shapes.Empty(root, "ViewTarget", new Vector3(0, 1.2f, 0.05f)).transform;
            machine.standPoint = stand;
            var result = new Result
            {
                machine = machine, root = root, standPoint = stand,
                lookTarget = look, prizes = new List<Prize>(),
            };
            if (spawnPrizes) result.prizes = SpawnPrizes(root, tuning, seed, prizeModel);
            return result;
        }

        static Vector2 ShopReleasePoint(ClawMachine machine, Vector3 clawHome, float guardHeight, bool mini)
        {
            var root = machine.transform;
            // The last hard stop is along Z. Leave more room there for the hanging claw to swing.
            var swingRoom = new Vector2(0.021f, 0.052f);
            float maxOffset = HoleSize * 0.5f - 0.03f;
            float pickupAngle = machine.tuning.fingerOpenAngle;
            float releaseAngle = Mathf.Min(pickupAngle, machine.tuning.shopReleaseOpenAngle);
            var swept = EnvelopeAt(pickupAngle);
            for (float angle = pickupAngle; angle > releaseAngle;)
            {
                angle = Mathf.Max(releaseAngle, angle - 1f);
                swept.Encapsulate(EnvelopeAt(angle));
            }
            var needed = RequiredOffset(swept);
            var offset = Vector2.ClampMagnitude(needed, maxOffset);
            float fittedAngle = pickupAngle;
            float lowest = EnvelopeAt(pickupAngle).min.y;
            while (fittedAngle > releaseAngle)
            {
                float next = Mathf.Max(releaseAngle, fittedAngle - 1f);
                var bounds = EnvelopeAt(next);
                var required = RequiredOffset(bounds);
                if (required.x > offset.x + 0.00001f || required.y > offset.y + 0.00001f) break;
                lowest = Mathf.Min(lowest, bounds.min.y);
                fittedAngle = next;
            }

            float scale = mini ? BalanceConfig.MiniScale : 1f;
            float guardClearance = (clawHome.y + lowest - FloorY - guardHeight) * scale;
            Debug.Log($"[ShopReleaseFit] {machine.name}; kind={(mini ? "mini" : "crane")}; " +
                $"offsetXZ={(offset * (scale * 1000f)):F1}mm; fittedOpening={fittedAngle:F1}deg; " +
                $"guardClearance={guardClearance * 1000f:F1}mm; shiftCapped={(needed.sqrMagnitude > maxOffset * maxOffset)}");
            return ExitCenter + offset;

            Vector2 RequiredOffset(Bounds bounds) => Vector2.Max(Vector2.zero,
                new Vector2(-InnerX - ExitCenter.x - bounds.min.x, -InnerZ - ExitCenter.y - bounds.min.z) +
                swingRoom + Vector2.one * ReleaseGlassMargin);

            Bounds EnvelopeAt(float angle)
            {
                var envelope = new Bounds(Vector3.zero, Vector3.zero);
                foreach (var finger in machine.fingers)
                {
                    var pivot = root.InverseTransformPoint(finger.transform.TransformPoint(finger.anchor));
                    var axis = root.InverseTransformDirection(finger.transform.TransformDirection(finger.axis));
                    var turn = Quaternion.AngleAxis(angle, axis);
                    foreach (var box in finger.GetComponentsInChildren<BoxCollider>(true))
                    {
                        var toCabinet = root.worldToLocalMatrix * box.transform.localToWorldMatrix;
                        var half = box.size * 0.5f;
                        for (int corner = 0; corner < 8; corner++)
                        {
                            var delta = new Vector3((corner & 1) == 0 ? -half.x : half.x,
                                (corner & 2) == 0 ? -half.y : half.y, (corner & 4) == 0 ? -half.z : half.z);
                            var point = toCabinet.MultiplyPoint3x4(box.center + delta);
                            envelope.Encapsulate(pivot + turn * (point - pivot) - clawHome);
                        }
                    }
                }
                return envelope;
            }
        }

        static void AddShopExitGuard(Transform floor, float height, PhysicsMaterial material, int glassLayer)
        {
            // Height already accounts for the mini's scene scale. Use the same conversion for the sheet and trim.
            float toLocal = height / BalanceConfig.ExitGuardHeight;
            float depth = BalanceConfig.ExitGuardThickness * toLocal;
            float sheet = BalanceConfig.ExitGuardPanelThickness * toLocal;
            float trim = BalanceConfig.ExitGuardTrimWidth * toLocal;
            float backLength = HoleSize + depth;
            var edge = ClawMaterials.Lit(new Color(0.78f, 0.80f, 0.83f), 0.78f, 0.55f);

            AddPanel("ExitLipSide", new Vector3(HoleMax.x, FloorY, HoleMin.y + HoleSize * 0.5f),
                Quaternion.identity, HoleSize, atCorner: false);
            AddPanel("ExitLipBack", new Vector3(HoleMin.x + backLength * 0.5f, FloorY, HoleMax.y),
                Quaternion.Euler(0f, -90f, 0f), backLength, atCorner: true);

            void AddPanel(string name, Vector3 position, Quaternion rotation, float length, bool atCorner)
            {
                // The local X origin is the chute edge. All thickness extends into the pile side.
                var wall = AddBoxCollider(floor, name, position, new Vector3(depth, height, length), material, rotation);
                wall.center = new Vector3(depth * 0.5f, height * 0.5f, 0f);
                AddShellGuard(wall, glassLayer);

                const float capDepthWorld = 0.003f, capMetalWorld = 0.001f;
                float capDepth = capDepthWorld * toLocal;
                float metal = capMetalWorld * toLocal;
                float sheetHeight = height - capDepth;
                var visual = wall.transform;
                Shapes.Visual(PrimitiveType.Cube, visual, new Vector3(sheet * 0.5f, sheetHeight * 0.5f, 0f),
                    new Vector3(sheet, sheetHeight, length), ClawMaterials.Acrylic(), "AcrylicPanel");
                Shapes.Visual(PrimitiveType.Cube, visual, new Vector3(trim * 0.5f, height - metal * 0.5f, 0f),
                    new Vector3(trim, metal, length), edge, "TopCap");
                float flangeHeight = capDepth - metal;
                foreach (float x in new[] { metal * 0.5f, trim - metal * 0.5f })
                    Shapes.Visual(PrimitiveType.Cube, visual, new Vector3(x, height - metal - flangeHeight * 0.5f, 0f),
                        new Vector3(metal, flangeHeight, length), edge, "CapFlange");
                if (atCorner)
                    Shapes.Visual(PrimitiveType.Cube, visual, new Vector3(trim * 0.5f, sheetHeight * 0.5f, (trim - length) * 0.5f),
                        new Vector3(trim, sheetHeight, trim), edge, "CornerTrim");
            }
        }

        static void AddShellGuard(BoxCollider wall, int glassLayer)
        {
            var shell = Shapes.Empty(wall.transform, "PrizeShellGuard", Vector3.zero);
            shell.layer = glassLayer;
            var collider = shell.AddComponent<BoxCollider>();
            collider.center = wall.center;
            collider.size = wall.size;
            int prizeShell = 1 << ClawPhysicsLayers.Require(ClawPhysicsLayers.PrizeShell);
            collider.includeLayers = prizeShell;
            collider.excludeLayers = ~prizeShell;
            collider.layerOverridePriority = 1;
        }

        static void SlabPiece(Transform parent, string name, float x0, float x1, float z0, float z1, float y, float h,
            Material m, PhysicsMaterial pm)
        {
            Shapes.SolidBox(parent, name, new Vector3((x0 + x1) * 0.5f, y, (z0 + z1) * 0.5f), new Vector3(x1 - x0, h, z1 - z0), m, pm);
        }

        static BoxCollider AddBoxCollider(Transform parent, string name, Vector3 center, Vector3 size, PhysicsMaterial pm,
            Quaternion? rot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = rot ?? Quaternion.identity;
            var c = go.AddComponent<BoxCollider>();
            c.size = size;
            c.sharedMaterial = pm;
            return c;
        }

        static Light MakeLight(Transform parent, string name, Vector3 pos, Color c, float intensity, float range)
        {
            var go = Shapes.Empty(parent, name, pos);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>출구 근처를 피해 인형을 무작위로 쌓는다.</summary>
        public static List<Prize> SpawnPrizes(Transform machineRoot, ClawTuning tuning, int seed,
            System.Func<PrizeShape, ClawVisualModel> prizeModel = null)
        {
            var list = new List<Prize>();
            var rng = new System.Random(seed);
            var container = Shapes.Empty(machineRoot, "Prizes", Vector3.zero).transform;
            int layer = 0;
            for (int i = 0; i < tuning.prizes.Length; i++)
            {
                var model = prizeModel?.Invoke(tuning.prizes[i].shape);
                for (int n = 0; n < tuning.prizes[i].count; n++)
                {
                    Vector3 local;
                    int guard = 0;
                    do
                    {
                        float x = Mathf.Lerp(-InnerX + 0.08f, InnerX - 0.08f, (float)rng.NextDouble());
                        float z = Mathf.Lerp(-InnerZ + 0.08f, InnerZ - 0.08f, (float)rng.NextDouble());
                        local = new Vector3(x, FloorY + 0.1f + 0.12f * (layer % 4), z);
                    } while (++guard < 50 && local.x < HoleMax.x + 0.06f && local.z < HoleMax.y + 0.06f);
                    layer++;
                    var rot = Quaternion.Euler((float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f);
                    var p = PrizeFactory.Create(tuning, i, container, machineRoot.TransformPoint(local), machineRoot.rotation * rot, model);
                    list.Add(p);
                }
            }
            return list;
        }
    }
}
