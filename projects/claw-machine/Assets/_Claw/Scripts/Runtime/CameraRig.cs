using UnityEngine;

namespace Claw
{
    /// <summary>
    /// 1인칭 눈 카메라. 마우스로 고개를 돌리고(좌우는 몸이 같이 돈다),
    /// 가까이 보기 키를 누르는 동안 몸을 앞으로 숙이며 시야를 좁힌다.
    /// 기계 앞에서는 Q/E로 몸을 옆으로 기울여 깊이를 가늠할 수 있다.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public const float EyeHeight = 1.6f;
        public const float MaxPitch = 80f;
        public const float PlayLean = 0.10f, PlayLower = 0.10f;
        public const float PlayFov = 78f;
        public bool smoothShopMotion;
        public bool playLookAssist;
        const float PlayFovBoost = 4f;
        const float CloseSmooth = 0.10f, SideSmooth = 0.115f, BobSmooth = 0.14f;
        const float PlayEnterSeconds = 0.5f, PlayExitSeconds = 0.4f, PlayLookFollow = 0.4f;
        const float HeadRadius = 0.09f;

        public Camera eye;
        public PlayerController player;
        public InputHub input;
        [Header("마우스")]
        [Tooltip("마우스 1픽셀당 회전 각도")]
        [Min(0.005f)] public float mouseSensitivity = 0.07f;
        [Tooltip("마우스 보간 시간(초). 마우스 입력은 목표 각도에 쌓고, 카메라는 이 시간 상수로 목표 각도를 따라간다(0이면 즉시).")]
        [Range(0f, 0.1f)] public float lookSmoothing = 0.035f;
        [Header("가까이 보기")]
        public float baseFov = 62f;
        public float closeFov = 38f;
        [Tooltip("가까이 볼 때 앞으로 숙이는 거리(m)")]
        public float closeLean = 0.28f;
        [Tooltip("기계 앞에서 Q/E로 옆으로 기울이는 거리(m)")]
        public float sideLean = 0.24f;
        [Min(0.1f)] public float leanSpeed = 6f;
        [Header("걷기 흔들림")]
        public float bobHeight = 0.012f;
        [Tooltip("초당 걸음 수 = 기본 + 속도(m/s) × 계수")]
        public float stepRateBase = 1.0f;
        public float stepRatePerSpeed = 0.35f;

        public bool AtMachine { get; set; }
        public ClawMachine PlayMachine { get; set; }
        public float PlayAmount { get; private set; }
        /// <summary>잠깐 시선을 끌어당길 곳(동전 넣을 때 투입구). 비우면 원래 시선으로 돌아온다.</summary>
        public Transform Focus
        {
            get => _focus;
            set
            {
                if (_focus == value) return;
                if (playLookAssist && smoothShopMotion && _focus != null && value == null)
                    _manualLookDelay = Mathf.Max(_manualLookDelay, 0.15f);
                _focus = value;
                _focusVelocity = 0f;
            }
        }
        /// <summary>
        /// 고개를 묶어 둘 곳(집게 조작 중 유리 안만 보게 할 때). 비우면 자유롭게 돈다(낮 매장은 항상 비어 있다).
        /// 묶이면 이곳을 중심으로 좌우 <see cref="lookLockYaw"/>도, 위아래 <see cref="lookLockPitch"/>도 안에서만 돌아간다.
        /// </summary>
        public Transform LookLock { get; set; }
        [Header("고개 묶기(LookLock)")]
        public float lookLockYaw = 24f;
        public float lookLockPitch = 22f;
        Transform _focus;
        float _focusWeight, _focusVelocity;
        public float Pitch { get; private set; }
        public float Yaw => player != null ? player.transform.eulerAngles.y : 0f;
        /// <summary>0이면 평소, 1이면 완전히 숙여 가까이 본 상태.</summary>
        public float CloseAmount { get; private set; }
        /// <summary>-1 왼쪽 ~ 1 오른쪽 기울임.</summary>
        public float LeanAmount { get; private set; }

        float _bobPhase, _bobWeight;
        float _targetYaw, _targetPitch, _appliedYaw;
        Vector2 _playLook;
        float _manualLookDelay;
        float _playVelocity, _closeVelocity, _leanVelocity, _bobVelocity, _strideVelocity, _strideSpeed;
        float _clearFraction = 1f, _clearVelocity;
        bool _targetsReady;
        readonly RaycastHit[] _hits = new RaycastHit[16];

#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
        public (int Frame, Vector3 Anchor, Vector3 Eye, Vector3 Bob, Vector3 Stance,
            Vector3 Close, Vector3 Lean, Vector3 Clear, Collider Blocker) LastPlacement { get; private set; }
        Collider _headBlocker;
#endif

        void Awake()
        {
#if !UNITY_EDITOR
            // 화면 주사율에 맞춰 출력해 프레임이 들쭉날쭉하게 보이는 것을 막는다(에디터는 Game 뷰 VSync를 켠다).
            if (!Application.isMobilePlatform)
            {
                QualitySettings.vSyncCount = 1;
                Application.targetFrameRate = -1;
            }
#endif
        }

        void Start()
        {
            if (player != null) player.SetFirstPerson(true);
            if (eye != null) eye.fieldOfView = baseFov;
            Place(0f);
        }

        void LateUpdate()
        {
            if (player == null || eye == null) return;
            float dt = Time.deltaTime;
            if (input != null)
            {
                float zoomScale = eye.fieldOfView / baseFov; // 가까이 볼 때 더 세밀하게
                var look = input.Look;
                if (!playLookAssist && (!smoothShopMotion || Focus == null))
                    _manualLookDelay = 0f;
                else if (look.sqrMagnitude > 0f)
                {
                    _manualLookDelay = 0.15f;
                    _focusVelocity = 0f;
                    if (!smoothShopMotion) _playLook = Vector2.zero;
                }
                else _manualLookDelay = Mathf.Max(0f, _manualLookDelay - dt);
                InterpolateLook(look * (mouseSensitivity * zoomScale), dt);
                float close = input.CloseLook ? 1f : 0f, side = AtMachine ? input.Strafe : 0f;
                CloseAmount = Blend(CloseAmount, close, ref _closeVelocity, CloseSmooth, leanSpeed, dt);
                LeanAmount = Blend(LeanAmount, side, ref _leanVelocity, SideSmooth, leanSpeed, dt);
            }
            bool plays = PlayMachine != null;
            PlayAmount = Blend(PlayAmount, plays ? 1f : 0f, ref _playVelocity, plays ? 0.24f : 0.18f,
                1f / (plays ? PlayEnterSeconds : PlayExitSeconds), dt);
            Place(dt);
        }

        /// <summary>
        /// 마우스 입력은 목표 각도(yaw·pitch)에 그대로 쌓고, 실제 고개는 매 프레임 목표 쪽으로 지수 보간한다.
        /// 프레임마다 0·1·2칸으로 들쭉날쭉 들어오는 마우스 입력이 고른 회전으로 펴지고, 멈추면 목표 각도에 정확히 선다.
        /// </summary>
        void InterpolateLook(Vector2 degrees, float dt)
        {
            float bodyYaw = player.transform.eulerAngles.y;
            if (!_targetsReady)
            {
                _targetYaw = _appliedYaw = bodyYaw;
                _targetPitch = Pitch;
                _targetsReady = true;
            }
            // 텔레포트 등으로 몸 방향이 밖에서 바뀌면 목표도 같이 옮긴다.
            float external = Mathf.DeltaAngle(_appliedYaw, bodyYaw);
            if (Mathf.Abs(external) > 0.001f) _targetYaw += external;

            _targetYaw += degrees.x;
            _targetPitch = Mathf.Clamp(_targetPitch - degrees.y, -MaxPitch, MaxPitch);
            float bodyPitch = Pitch;
            if (LookLock != null)
            {
                var to = LookLock.position - (player.transform.position + Vector3.up * EyeHeight);
                float lockYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float lockPitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                _targetYaw = lockYaw + Mathf.Clamp(Mathf.DeltaAngle(lockYaw, _targetYaw), -lookLockYaw, lookLockYaw);
                _targetPitch = Mathf.Clamp(_targetPitch, lockPitch - lookLockPitch, lockPitch + lookLockPitch);
                // 조작이 시작되는 프레임부터 실제 시야도 제한 안에 둔다.
                bodyYaw = lockYaw + Mathf.Clamp(Mathf.DeltaAngle(lockYaw, bodyYaw), -lookLockYaw, lookLockYaw);
                bodyPitch = Mathf.Clamp(bodyPitch, lockPitch - lookLockPitch, lockPitch + lookLockPitch);
            }
            float k = lookSmoothing > 0f ? 1f - Mathf.Exp(-dt / lookSmoothing) : 1f;
            float yaw = bodyYaw + Mathf.DeltaAngle(bodyYaw, _targetYaw) * k;
            Pitch = Mathf.Lerp(bodyPitch, _targetPitch, k);
            player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _appliedYaw = player.transform.eulerAngles.y;
        }

        void Place(float dt)
        {
            if (player == null || eye == null) return;
            var body = player.transform;
            var head = body.position + Vector3.up * EyeHeight;

            float speed = player.Controller != null ? new Vector2(player.Controller.velocity.x, player.Controller.velocity.z).magnitude : 0f;
            float bobTarget = smoothShopMotion ? Mathf.InverseLerp(0.08f, 0.6f, speed) : speed > 0.2f ? 1f : 0f;
            _bobWeight = Blend(_bobWeight, bobTarget, ref _bobVelocity, BobSmooth, 4f, dt);
            _strideSpeed = smoothShopMotion ? Blend(_strideSpeed, speed, ref _strideVelocity, 0.12f, 0f, dt) : speed;
            _bobPhase += dt * 2f * Mathf.PI * (stepRateBase + stepRatePerSpeed * _strideSpeed);

            var ease = Mathf.SmoothStep(0f, 1f, CloseAmount);
            float lean = Mathf.Sign(LeanAmount) * Mathf.SmoothStep(0f, 1f, Mathf.Abs(LeanAmount));
            var flatForward = body.forward;
            float stance = Mathf.SmoothStep(0f, 1f, PlayAmount);
            var stanceOffset = (flatForward * PlayLean + Vector3.down * PlayLower) * stance;
            var closeOffset = (flatForward * closeLean + Vector3.down * 0.08f) * ease;
            var leanOffset = body.right * (sideLean * lean);
            var offset = stanceOffset + closeOffset + leanOffset;
            var bob = Vector3.up * (Mathf.Sin(_bobPhase) * bobHeight * _bobWeight);
            var baseHead = head;
            // The vertical bob stays over the character controller. Sweep the pose from that
            // height so the walk cycle alone cannot toggle the lean collision correction.
            var cleared = Clear(smoothShopMotion ? baseHead + bob : baseHead, offset, dt);
            head = baseHead + bob + cleared;
#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
            LastPlacement = (Time.frameCount, baseHead, head, bob, stanceOffset, closeOffset,
                leanOffset, cleared - offset, _headBlocker);
#endif

            float pitch = Pitch;
            if (!smoothShopMotion)
                _focusWeight = Mathf.MoveTowards(_focusWeight, Focus != null ? 1f : 0f, dt * 4f);
            if (Focus != null)
            {
                var to = Focus.position - head;
                float focusPitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                float target = Mathf.Clamp(focusPitch - 8f, -MaxPitch, MaxPitch);
                if (smoothShopMotion)
                {
                    if (dt > 0f && _manualLookDelay <= 0f)
                        pitch = Pitch = _targetPitch = Mathf.SmoothDamp(Pitch, target, ref _focusVelocity, 0.25f, Mathf.Infinity, dt);
                }
                else if (_focusWeight > 0f)
                    pitch = Mathf.Lerp(Pitch, target, Mathf.SmoothStep(0f, 1f, _focusWeight));
            }
            var assist = Vector2.zero;
            float yaw = body.eulerAngles.y;
            if (playLookAssist && PlayMachine != null && _manualLookDelay <= 0f && Focus == null)
            {
                var claw = PlayMachine.clawBody.transform.position;
                float floor = PlayMachine.transform.TransformPoint(Vector3.up * ClawMachineBuilder.FloorY).y;
                var belowClaw = new Vector3(claw.x, floor, claw.z);
                var to = Vector3.Lerp(belowClaw, claw, 0.75f) - head;
                float yawError = Mathf.DeltaAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                float pitchError = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg - pitch;
                if (Mathf.Abs(yawError) < 45f)
                    assist = new Vector2(Mathf.Clamp(yawError * 0.18f, -5f, 5f), Mathf.Clamp(pitchError * 0.18f, -5f, 5f));
            }
            if (playLookAssist)
            {
                float follow = smoothShopMotion && _manualLookDelay > 0f ? 0.09f : PlayLookFollow;
                _playLook = Vector2.Lerp(_playLook, assist, 1f - Mathf.Exp(-dt / follow));
            }
            else _playLook = Vector2.zero;
            eye.transform.SetPositionAndRotation(head, Quaternion.Euler(pitch + _playLook.y * stance, yaw + _playLook.x * stance, -4f * lean));
            eye.fieldOfView = Mathf.Lerp(Mathf.Lerp(baseFov, StanceFov, stance), closeFov, ease);
        }

        public float StanceFov => smoothShopMotion ? baseFov + PlayFovBoost : PlayFov;

        float Blend(float current, float target, ref float velocity, float smoothTime, float legacySpeed, float dt) =>
            smoothShopMotion && dt > 0f ? Mathf.SmoothDamp(current, target, ref velocity, smoothTime, Mathf.Infinity, dt)
                : Mathf.MoveTowards(current, target, legacySpeed * dt);

        public static float PlayFramingPitch(ClawMachine machine, Vector3 head)
        {
            var control = machine.dropButton != null ? machine.dropButton.position : machine.coinSlot.position;
            var clawTop = machine.clawBody.transform.position + Vector3.up * (0.07f * machine.transform.lossyScale.y);
            return (PitchTo(clawTop) + PitchTo(control)) * 0.5f;

            float PitchTo(Vector3 point)
            {
                var to = point - head;
                return -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            }
        }

        /// <summary>머리를 숙이거나 기울여도 유리·벽을 뚫지 않게 이동량을 줄인다.</summary>
        Vector3 Clear(Vector3 from, Vector3 offset, float dt)
        {
#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
            _headBlocker = null;
#endif
            float distance = offset.magnitude;
            if (distance < 0.0001f)
            {
                _clearFraction = 1f;
                _clearVelocity = 0f;
                return offset;
            }
            var direction = offset / distance;
            int count = Physics.SphereCastNonAlloc(from, HeadRadius, direction, _hits, distance,
                ClawPhysicsLayers.WorldQueryMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (_hits[i].collider.transform.IsChildOf(player.transform)) continue;
                if (_hits[i].distance <= 0f) continue;
                float allowed = Mathf.Max(0f, _hits[i].distance - 0.02f);
                if (allowed >= distance) continue;
                distance = allowed;
#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
                _headBlocker = _hits[i].collider;
#endif
            }
            if (!smoothShopMotion || dt <= 0f) return direction * distance;

            // Collision can retract immediately when needed. Only the safe recovery is allowed to lag.
            float safe = distance / offset.magnitude;
            if (safe < _clearFraction)
            {
                _clearFraction = safe;
                _clearVelocity = 0f;
            }
            else _clearFraction = Mathf.SmoothDamp(_clearFraction, safe, ref _clearVelocity, 0.08f, Mathf.Infinity, dt);
            return offset * Mathf.Min(safe, _clearFraction);
        }

        /// <summary>스크린샷·테스트용: 몸 위치·방향과 숙임 정도로 눈 위치를 계산한다.</summary>
        public Pose EyePose(Vector3 bodyPosition, float yaw, float pitch, float close, float play = 0f)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var head = bodyPosition + Vector3.up * EyeHeight;
            var ease = Mathf.SmoothStep(0f, 1f, close);
            float stance = Mathf.SmoothStep(0f, 1f, play);
            head += rotation * Vector3.forward * (closeLean * ease + PlayLean * stance) + Vector3.down * (0.08f * ease + PlayLower * stance);
            return new Pose(head, Quaternion.Euler(pitch, yaw, 0f));
        }

        /// <summary>연출용 시선을 맞춘 뒤 그 각도에서 일반 조작을 이어 간다.</summary>
        public void AimAt(Vector3 target)
        {
            if (player == null || eye == null) return;
            var to = target - (player.transform.position + Vector3.up * EyeHeight);
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            _targetPitch = Pitch = Mathf.Clamp(pitch, -MaxPitch, MaxPitch);
            player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _targetYaw = _appliedYaw = player.transform.eulerAngles.y;
            _targetsReady = true;
            CloseAmount = 0f;
            LeanAmount = 0f;
            _playLook = Vector2.zero;
            _closeVelocity = _leanVelocity = _clearVelocity = 0f;
            _clearFraction = 1f;
            Place(0f);
        }
    }
}
