using System;
using System.Collections.Generic;
using UnityEngine;

namespace Claw
{
    /// <summary>
    /// 3발 집게 기계의 물리 구동부.
    /// - 갠트리: Kinematic Rigidbody, 가속·감속으로 묵직하게 움직인다.
    /// - 집게 몸체: 동적 Rigidbody. ConfigurableJoint(구형 거리 제한 = 줄)로 갠트리에 매달려 진자처럼 흔들린다.
    /// - 손가락 3개: HingeJoint 모터. 모터 토크 = 집게 힘 곡선 × maxFingerTorque.
    /// 조작 로직은 <see cref="ClawStateMachine"/>(순수 C#)에 있다.
    /// </summary>
    public class ClawMachine : MonoBehaviour
    {
        [Header("튜닝")]
        public ClawTuning tuning;

        [Header("구성 요소(빌더가 채움)")]
        public Rigidbody gantryBody;
        public Rigidbody clawBody;
        public ConfigurableJoint rope;
        public HingeJoint[] fingers;
        public Transform gantryBarVisual;
        public LineRenderer ropeLine;
        [Tooltip("집게 몸체 로컬 좌표의 줄 연결점")]
        public Vector3 clawRopeAnchor = new Vector3(0f, 0.05f, 0f);

        [Header("이동 범위(기계 로컬 XZ)")]
        public Vector2 playMin = new Vector2(-0.36f, -0.26f);
        public Vector2 playMax = new Vector2(0.36f, 0.26f);
        public Vector2 homeLocal;
        public Vector2 exitLocal;
        public float gantryHeight = 1.75f;

        [Header("연출")]
        public ClawAudio clawAudio;
        [Tooltip("동전 투입구(틈 한가운데, 위가 +Y)")]
        public Transform coinSlot;
        [Tooltip("이 기계를 하는 사람이 서는 자리")]
        public Transform standPoint;
        public SuccessLights successLights;
        public Transform joystickPivot, joystickBall, dropButton;
        public bool waitForEmptyRelease;
        public bool useShopReleaseOpenTorque;

        public ClawStateMachine Machine { get; private set; }
        public ClawState State => Machine?.State ?? ClawState.Idle;
        public float TimeLeft => Machine?.TimeLeft ?? 0f;
        public float RopeLength { get; private set; }
        public float CurrentGrip { get; private set; }
        public Vector2 GantryVelocity => _gantryVel;
        public float GantrySpeed => _gantryVel.magnitude;
        public float RopeSpeed { get; private set; }
        public Vector2 GantryLocalXZ => _gantryPos;
        public Vector2 MoveInput => _moveInput;
        public int ReleasePrizeCount => _releasePrizes.Count;
        public int PrizesAtReleaseStart { get; private set; }

        public bool HasPrizeContact(Prize prize)
        {
            if (_releaseContacts == null) return false;
            foreach (var part in _releaseContacts)
                if (part.Touches(prize)) return true;
            return false;
        }

        public string DescribePrizeContacts(Prize prize)
        {
            var details = new List<string>();
            if (_releaseContacts != null)
                foreach (var part in _releaseContacts) part.Describe(details, prize);
            return string.Join(" | ", details);
        }

        /// <summary>갠트리 기준 집게의 수평 흔들림(m).</summary>
        public Vector3 SwingOffset
        {
            get
            {
                if (clawBody == null || gantryBody == null) return Vector3.zero;
                var d = clawBody.worldCenterOfMass - gantryBody.position;
                return Vector3.ProjectOnPlane(d, transform.up);
            }
        }

        public float DistanceToExit => Vector2.Distance(_gantryPos, exitLocal);

        public event Action<ClawState, ClawState> StateChanged;
        public event Action RoundFinished;
        public event Action<Prize> PrizeWon;
        /// <summary>하강 중 무언가에 닿음(햅틱·사운드 훅).</summary>
        public event Action Touched;
        /// <summary>출구로 가다 ㄴ자로 꺾는 곳·출구에서 '탁' 멈출 때(세기 = 멈추기 직전 속도 m/s).</summary>
        public event Action<float> CornerStopped;
        public event Action<int, string> ReleaseContactReport;
        int _exitLeg;
        float _cornerPause;

        Vector2 _gantryPos;
        Vector2 _gantryVel;
        Vector2 _moveInput;
        bool _initialized;
        float _appliedRopeLength = float.NaN;
        LineRenderer _updatedRopeLine;
        Vector3 _drawnRopeTop, _drawnRopeBottom;
        (float Min, float Max)? _appliedFingerLimits;
        (float Velocity, float Force)? _appliedFingerMotor;
        (Rigidbody body, Vector3 position, Quaternion rotation)[] _homeBodies;
        float MechanismScale => transform.lossyScale.y;
        const float PreGripLift = 0.012f, MaxPreGripReelTime = 0.25f;
        float? _preGripRopeTarget;
        float _preGripReelRemaining;
        const float MaxOpenRelease = 3f;
        readonly HashSet<Prize> _releasePrizes = new();
        ShopClawContact[] _releaseContacts;
        BoxCollider[][] _fingerBoxes;
        Vector3 _buttonRest;
        float _buttonTime;
        Vector2 _leverVisual, _leverVelocity;
        const float ButtonDown = 0.08f, ButtonUp = 0.15f;
        bool _releaseReported;

        void Awake() => Initialize();

        public void Initialize()
        {
            if (_initialized || tuning == null) return;
            _initialized = true;

            Time.fixedDeltaTime = tuning.fixedTimestep;
            Physics.defaultSolverIterations = tuning.solverIterations;
            Physics.defaultSolverVelocityIterations = tuning.solverVelocityIterations;

            Machine = new ClawStateMachine(tuning.closeDuration, tuning.releaseDuration);
            Machine.StateChanged += OnStateChanged;
            Machine.RoundFinished += () => RoundFinished?.Invoke();

            _gantryPos = homeLocal;
            _gantryVel = Vector2.zero;
            RopeLength = tuning.restRopeLength;
            ApplyBodySettings();
            IgnoreSelfCollisions();
            ApplyRope();
            ApplyFingers(0f, false);
            if (dropButton != null) _buttonRest = dropButton.localPosition;
            if (waitForEmptyRelease)
            {
                _fingerBoxes = Array.ConvertAll(fingers, finger => finger.GetComponentsInChildren<BoxCollider>());
                _releaseContacts = new ShopClawContact[fingers.Length + 1];
                _releaseContacts[0] = clawBody.gameObject.AddComponent<ShopClawContact>();
                for (int i = 0; i < fingers.Length; i++)
                    _releaseContacts[i + 1] = fingers[i].gameObject.AddComponent<ShopClawContact>();
            }
        }

        /// <summary>손가락끼리, 손가락과 몸체는 서로 부딪히지 않게 한다(씬 저장 시 유지되지 않아 런타임에 설정).</summary>
        void IgnoreSelfCollisions()
        {
            if (clawBody == null || fingers == null) return;
            var hub = clawBody.GetComponents<Collider>();
            var fcols = new System.Collections.Generic.List<Collider>();
            foreach (var f in fingers) fcols.AddRange(f.GetComponentsInChildren<Collider>());
            foreach (var a in fcols)
            {
                foreach (var h in hub) Physics.IgnoreCollision(a, h, true);
                foreach (var b in fcols)
                    if (a != b) Physics.IgnoreCollision(a, b, true);
            }
        }

        void ApplyBodySettings()
        {
            if (clawBody != null)
            {
                clawBody.mass = tuning.clawMass;
                clawBody.linearDamping = tuning.clawLinearDamping;
                clawBody.angularDamping = tuning.clawAngularDamping;
                clawBody.solverIterations = tuning.solverIterations;
                clawBody.solverVelocityIterations = tuning.solverVelocityIterations;
            }
            if (fingers != null)
            {
                foreach (var f in fingers)
                {
                    var rb = f.GetComponent<Rigidbody>();
                    rb.mass = tuning.fingerMass;
                    rb.solverIterations = tuning.solverIterations;
                    rb.solverVelocityIterations = tuning.solverVelocityIterations;
                    f.useLimits = true;
                }
            }
        }

        // ───────── 외부 조작 ─────────

        public bool StartRound()
        {
            Initialize();
            return Machine.StartRound(tuning.roundTime);
        }

        public bool RequestDrop()
        {
            if (Machine == null || !Machine.RequestDrop()) return false;
            PlayButtonPress();
            return true;
        }

        public void PlayButtonPress() => _buttonTime = ButtonDown + ButtonUp;

        public void RememberHomePose()
        {
            var bodies = new System.Collections.Generic.List<Rigidbody> { gantryBody, clawBody };
            foreach (var finger in fingers) bodies.Add(finger.GetComponent<Rigidbody>());
            _homeBodies = bodies.ConvertAll(body =>
                (body, transform.InverseTransformPoint(body.position), Quaternion.Inverse(transform.rotation) * body.rotation)).ToArray();
        }

        public void ReturnHomeImmediately()
        {
            if (_homeBodies == null) return;
            _gantryPos = homeLocal;
            _gantryVel = _moveInput = Vector2.zero;
            RopeLength = tuning.restRopeLength;
            ApplyRope();
            ApplyFingers(0f, false);
            foreach (var (body, position, rotation) in _homeBodies)
            {
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.position = transform.TransformPoint(position);
                body.rotation = transform.rotation * rotation;
            }
            Machine.ResetToIdle();
        }

        /// <summary>조이스틱 입력(-1~1). x = 좌우, y = 앞뒤(안쪽이 +).</summary>
        public void SetMoveInput(Vector2 input) => _moveInput = Vector2.ClampMagnitude(input, 1f);

        public void NotifyPrizeWon(Prize p)
        {
            if (p == null || !p.MarkWon()) return;
            PrizeWon?.Invoke(p);
            if (successLights != null) successLights.Flash();
            if (clawAudio != null) clawAudio.PlaySuccess();
            Haptics.Play(HapticKind.Success);
        }

        // ───────── 물리 루프 ─────────

        void FixedUpdate()
        {
            if (!_initialized) return;
            float dt = Time.fixedDeltaTime;
            Machine.CloseDuration = tuning.closeDuration;
            Machine.ReleaseDuration = waitForEmptyRelease ? Mathf.Min(tuning.releaseDuration, MaxOpenRelease) : tuning.releaseDuration;

            var state = Machine.State;
            var sensors = new ClawSensors();
            if (_releaseContacts != null && state == ClawState.Releasing)
            {
                SampleReleaseContacts();
                float elapsed = Machine.TimeInState + dt;
                if (!_releaseReported && elapsed >= Machine.ReleaseDuration)
                {
                    _releaseReported = true;
                    ReportReleaseContacts("release deadline");
                }
                sensors.KeepReleaseOpen = elapsed < MaxOpenRelease && (_releasePrizes.Count > 0 || !FingersOpen());
            }

            // 줄 길이
            float prevRope = RopeLength;
            if (state == ClawState.Descending && _preGripRopeTarget.HasValue)
            {
                float reelTime = Mathf.Min(dt, _preGripReelRemaining);
                _preGripReelRemaining -= reelTime;
                float target = _preGripRopeTarget.Value;
                RopeLength = Mathf.MoveTowards(RopeLength, target, tuning.riseSpeed * reelTime);
                sensors.ReachedBottom = RopeLength <= target || _preGripReelRemaining <= 0f;
            }
            else if (state == ClawState.Descending)
                RopeLength = Mathf.Min(tuning.maxRopeLength, RopeLength + tuning.dropSpeed * dt);
            else if (state == ClawState.Ascending)
                RopeLength = Mathf.Max(tuning.restRopeLength, RopeLength - tuning.riseSpeed * dt);
            RopeSpeed = Mathf.Abs(RopeLength - prevRope) / dt;
            ApplyRope();

            if (state == ClawState.Descending && !_preGripRopeTarget.HasValue && Machine.TimeInState >= tuning.minDescendTime)
            {
                bool atMax = RopeLength >= tuning.maxRopeLength - 1e-4f;
                float distance = CurrentRopeDistance();
                bool slack = distance < RopeLength - tuning.slackThreshold;
                if (slack)
                {
                    Touched?.Invoke();
                    Haptics.Play(HapticKind.Touch);
                    if (clawAudio != null) clawAudio.PlayTouch();
                }
                if (slack && !atMax && waitForEmptyRelease && tuning.shopTakeUpSlackBeforeGrip)
                {
                    // Rope length is expressed in cabinet-local meters, including on mini machines.
                    _preGripRopeTarget = Mathf.Max(tuning.restRopeLength, distance - PreGripLift);
                    _preGripReelRemaining = MaxPreGripReelTime;
                }
                else if (atMax || slack)
                {
                    sensors.ReachedBottom = true;
                    // 닿은 자리에서 줄을 멈춘다(실제 기계의 줄 처짐 감지).
                    RopeLength = Mathf.Min(RopeLength, distance + 0.005f);
                    ApplyRope();
                }
            }
            if (state == ClawState.Ascending)
                sensors.ReachedTop = RopeLength <= tuning.restRopeLength + 1e-4f;

            // 갠트리 수평 이동
            bool arrived = false;
            switch (state)
            {
                case ClawState.Moving:
                    DriveManual(dt);
                    break;
                case ClawState.MovingToExit:
                    arrived = tuning.exitLShape ? DriveExitLShape(dt) : DriveTo(exitLocal, dt);
                    sensors.AtExit = arrived;
                    break;
                case ClawState.Returning:
                    arrived = DriveTo(homeLocal, dt);
                    sensors.AtHome = arrived;
                    break;
                default:
                    _gantryVel = Vector2.MoveTowards(_gantryVel, Vector2.zero, tuning.gantryDeceleration * dt);
                    _gantryPos += _gantryVel * dt;
                    break;
            }
            ClampGantry();
            if (gantryBody != null)
            {
                var target = transform.TransformPoint(new Vector3(_gantryPos.x, gantryHeight, _gantryPos.y));
                const float moveThreshold = 1e-5f;
                if ((target - gantryBody.position).sqrMagnitude > moveThreshold * moveThreshold)
                    gantryBody.MovePosition(target);
            }

            // 손가락
            CurrentGrip = tuning.grip.Evaluate(state, Machine.TimeInState, DistanceToExit);
            ApplyFingers(CurrentGrip, GripCurve.IsClosingState(state), state == ClawState.Releasing);

            Machine.Tick(dt, sensors);
        }

        void LateUpdate()
        {
            if (joystickPivot != null)
            {
                var move = State == ClawState.Moving ? _moveInput : Vector2.zero;
                if (waitForEmptyRelease && Time.deltaTime > 0f)
                {
                    _leverVisual = Vector2.SmoothDamp(_leverVisual, move, ref _leverVelocity, 0.085f, Mathf.Infinity, Time.deltaTime);
                    move = Vector2.ClampMagnitude(_leverVisual, 1f);
                }
                var tilt = move.sqrMagnitude > 0f ? Quaternion.AngleAxis(20f * move.magnitude, new Vector3(move.y, 0f, -move.x)) : Quaternion.identity;
                joystickPivot.localRotation = waitForEmptyRelease ? tilt :
                    Quaternion.Slerp(joystickPivot.localRotation, tilt, 1f - Mathf.Exp(-Time.deltaTime / 0.05f));
            }
            if (dropButton != null && _buttonTime > 0f)
            {
                _buttonTime = Mathf.Max(0f, _buttonTime - Time.deltaTime);
                float depth = _buttonTime > ButtonUp
                    ? Mathf.SmoothStep(0f, 1f, (ButtonDown + ButtonUp - _buttonTime) / ButtonDown)
                    : Mathf.SmoothStep(0f, 1f, _buttonTime / ButtonUp);
                dropButton.localPosition = _buttonRest + Vector3.down * (0.007f * depth);
            }
            if (gantryBarVisual != null && gantryBody != null)
            {
                var p = gantryBarVisual.localPosition;
                float x = transform.InverseTransformPoint(gantryBody.transform.position).x;
                if (p.x != x)
                {
                    p.x = x;
                    gantryBarVisual.localPosition = p;
                }
            }
            if (ropeLine != null && gantryBody != null && clawBody != null)
            {
                var top = gantryBody.transform.position;
                var bottom = clawBody.transform.TransformPoint(clawRopeAnchor);
                if (_updatedRopeLine != ropeLine || !_drawnRopeTop.Equals(top) || !_drawnRopeBottom.Equals(bottom))
                {
                    if (ropeLine.positionCount != 2) ropeLine.positionCount = 2;
                    ropeLine.SetPosition(0, top);
                    ropeLine.SetPosition(1, bottom);
                    _updatedRopeLine = ropeLine;
                    _drawnRopeTop = top;
                    _drawnRopeBottom = bottom;
                }
            }
        }

        float CurrentRopeDistance()
        {
            if (gantryBody == null || clawBody == null) return RopeLength;
            return Vector3.Distance(gantryBody.position, clawBody.transform.TransformPoint(clawRopeAnchor)) / MechanismScale;
        }

        void ApplyRope()
        {
            if (rope == null || RopeLength == _appliedRopeLength) return;
            float scale = MechanismScale;
            rope.linearLimit = new SoftJointLimit { limit = RopeLength * scale, bounciness = 0f, contactDistance = 0.005f * scale };
            _appliedRopeLength = RopeLength;
            if (clawBody != null) clawBody.WakeUp();
        }

        void ApplyFingers(float strength, bool closing, bool releasing = false)
        {
            if (fingers == null) return;
            var limits = (Min: tuning.fingerOpenAngle, Max: tuning.fingerClosedAngle);
            float openingTorque = releasing && useShopReleaseOpenTorque && tuning.shopReleaseOpenTorque > 0f
                ? tuning.shopReleaseOpenTorque : tuning.openTorque;
            var motor = (Velocity: closing ? tuning.fingerSpeed : -tuning.fingerSpeed,
                Force: closing ? strength * tuning.maxFingerTorque : openingTorque);
            bool widenForRelease = releasing && _fingerBoxes != null && tuning.shopReleaseOpenAngle < limits.Min;
            bool limitsChanged = _appliedFingerLimits != limits || widenForRelease;
            bool motorChanged = _appliedFingerMotor != motor;
            if (!limitsChanged && !motorChanged) return;

            for (int i = 0; i < fingers.Length; i++)
            {
                var f = fingers[i];
                if (limitsChanged)
                {
                    float minimum = widenForRelease ? ClearReleaseOpening(f, _fingerBoxes[i], limits.Min) : limits.Min;
                    var current = f.limits;
                    if (current.min != minimum || current.max != limits.Max)
                        f.limits = new JointLimits { min = minimum, max = limits.Max };
                }
                if (motorChanged)
                {
                    if (!f.useMotor) f.useMotor = true;
                    f.motor = new JointMotor { targetVelocity = motor.Velocity, force = motor.Force, freeSpin = false };
                }
            }
            _appliedFingerLimits = widenForRelease ? null : limits;
            _appliedFingerMotor = motor;
        }

        float ClearReleaseOpening(HingeJoint finger, BoxCollider[] boxes, float pickupLimit)
        {
            // Keep an individual finger clear if the claw swings toward the glass.
            var toCabinet = transform.worldToLocalMatrix;
            var pivot = toCabinet.MultiplyPoint3x4(finger.transform.TransformPoint(finger.anchor));
            var axis = transform.InverseTransformDirection(finger.transform.TransformDirection(finger.axis));
            Span<Vector3> corners = stackalloc Vector3[boxes.Length * 8];
            int count = 0;
            foreach (var box in boxes)
            {
                var toCabinetFromBox = toCabinet * box.transform.localToWorldMatrix;
                var half = box.size * 0.5f;
                for (int corner = 0; corner < 8; corner++)
                {
                    var offset = new Vector3((corner & 1) == 0 ? -half.x : half.x,
                        (corner & 2) == 0 ? -half.y : half.y, (corner & 4) == 0 ? -half.z : half.z);
                    corners[count++] = toCabinetFromBox.MultiplyPoint3x4(box.center + offset) - pivot;
                }
            }
            float current = finger.angle;
            float safe = pickupLimit;
            while (safe > tuning.shopReleaseOpenAngle)
            {
                float next = Mathf.Max(tuning.shopReleaseOpenAngle, safe - 1f);
                Quaternion turn = Quaternion.AngleAxis(next - current, axis);
                foreach (var corner in corners)
                {
                    var point = pivot + turn * corner;
                    if (Mathf.Abs(point.x) >= ClawMachineBuilder.InnerX - ClawMachineBuilder.ReleaseGlassMargin ||
                        Mathf.Abs(point.z) >= ClawMachineBuilder.InnerZ - ClawMachineBuilder.ReleaseGlassMargin)
                        return safe;
                }
                safe = next;
            }
            return safe;
        }

        void DriveManual(float dt)
        {
            var target = _moveInput * tuning.gantryMaxSpeed;
            bool speedingUp = target.sqrMagnitude > _gantryVel.sqrMagnitude && Vector2.Dot(target, _gantryVel) >= 0f;
            float rate = speedingUp ? tuning.gantryAcceleration : tuning.gantryDeceleration;
            _gantryVel = Vector2.MoveTowards(_gantryVel, target, rate * dt);
            _gantryPos += _gantryVel * dt;
        }

        /// <summary>
        /// 실제 기계처럼 출구까지 ㄴ자로 간다: 먼저 옆(X)으로 출구 줄까지, 다음 앞뒤(Z)로 출구까지.
        /// 각 축 끝에서 브레이크 없이 '탁' 멈춰 집게와 인형이 관성으로 흔들린다.
        /// </summary>
        bool DriveExitLShape(float dt)
        {
            if (_cornerPause > 0f)
            {
                _cornerPause -= dt;
                return false;
            }
            if (_exitLeg >= 2) return true;
            int axis = _exitLeg;
            float target = axis == 0 ? exitLocal.x : exitLocal.y;
            if (DriveAxisHardStop(axis, target, dt, out float impact))
            {
                _exitLeg++;
                if (impact > 0.05f)
                {
                    _cornerPause = tuning.cornerPause;
                    CornerStopped?.Invoke(impact);
                    if (clawAudio != null) clawAudio.PlayCornerStop(impact);
                    Haptics.Play(HapticKind.Touch);
                }
            }
            return false;
        }

        /// <summary>한 축으로만 가속해 목표에서 바로 멈춘다(감속 없음). 도착하면 true와 멈추기 직전 속도.</summary>
        bool DriveAxisHardStop(int axis, float target, float dt, out float impact)
        {
            impact = 0f;
            float pos = axis == 0 ? _gantryPos.x : _gantryPos.y;
            float v = axis == 0 ? _gantryVel.x : _gantryVel.y;
            float d = target - pos;
            if (Mathf.Abs(d) < 0.002f)
            {
                SetAxis(axis, target);
                impact = Mathf.Abs(v);
                _gantryVel = Vector2.zero;
                return true;
            }
            float speed = tuning.gantryMaxSpeed * tuning.autoMoveSpeedMultiplier;
            v = Mathf.MoveTowards(v, Mathf.Sign(d) * speed, tuning.gantryAcceleration * dt);
            float step = v * dt;
            if (Mathf.Sign(step) == Mathf.Sign(d) && Mathf.Abs(step) >= Mathf.Abs(d))
            {
                SetAxis(axis, target);
                impact = Mathf.Abs(v);
                _gantryVel = Vector2.zero;
                return true;
            }
            SetAxis(axis, pos + step);
            _gantryVel = axis == 0 ? new Vector2(v, 0f) : new Vector2(0f, v);
            return false;
        }

        void SetAxis(int axis, float value)
        {
            if (axis == 0) _gantryPos.x = value;
            else _gantryPos.y = value;
        }

        bool DriveTo(Vector2 target, float dt)
        {
            var delta = target - _gantryPos;
            float dist = delta.magnitude;
            if (dist < 0.004f && _gantryVel.magnitude < 0.03f)
            {
                _gantryPos = target;
                _gantryVel = Vector2.zero;
                return true;
            }
            float maxSpeed = tuning.gantryMaxSpeed * tuning.autoMoveSpeedMultiplier;
            float brakeSpeed = Mathf.Sqrt(2f * tuning.gantryDeceleration * dist);
            var desired = (dist > 1e-5f ? delta / dist : Vector2.zero) * Mathf.Min(maxSpeed, brakeSpeed);
            _gantryVel = Vector2.MoveTowards(_gantryVel, desired, Mathf.Max(tuning.gantryAcceleration, tuning.gantryDeceleration) * dt);
            var step = _gantryVel * dt;
            if (step.magnitude >= dist) { _gantryPos = target; }
            else _gantryPos += step;
            return false;
        }

        void ClampGantry()
        {
            if (_gantryPos.x < playMin.x) { _gantryPos.x = playMin.x; if (_gantryVel.x < 0) _gantryVel.x = 0; }
            if (_gantryPos.x > playMax.x) { _gantryPos.x = playMax.x; if (_gantryVel.x > 0) _gantryVel.x = 0; }
            if (_gantryPos.y < playMin.y) { _gantryPos.y = playMin.y; if (_gantryVel.y < 0) _gantryVel.y = 0; }
            if (_gantryPos.y > playMax.y) { _gantryPos.y = playMax.y; if (_gantryVel.y > 0) _gantryVel.y = 0; }
        }

        void OnStateChanged(ClawState prev, ClawState next)
        {
            if (prev == ClawState.Descending)
            {
                _preGripRopeTarget = null;
                _preGripReelRemaining = 0f;
            }
            if (_releaseContacts != null && next == ClawState.Releasing)
            {
                SampleReleaseContacts();
                PrizesAtReleaseStart = ReleasePrizeCount;
                _releaseReported = false;
            }
            if (_releaseContacts != null && prev == ClawState.Releasing) ReportReleaseContacts("release end");
            if (next == ClawState.MovingToExit)
            {
                _exitLeg = 0;
                _cornerPause = 0f;
            }
            if (next == ClawState.Moving)
            {
                _moveInput = Vector2.zero;
                if (clawBody != null) clawBody.WakeUp();
            }
            if (clawAudio != null) clawAudio.OnStateChanged(prev, next);
            if (next == ClawState.Grabbing) Haptics.Play(HapticKind.Grab);
            if (next == ClawState.Descending) Haptics.Play(HapticKind.Light);
            StateChanged?.Invoke(prev, next);
        }

        bool FingersOpen()
        {
            foreach (var finger in fingers)
                if (finger.angle > finger.limits.min + 3f) return false;
            return true;
        }

        void SampleReleaseContacts()
        {
            _releasePrizes.Clear();
            foreach (var contact in _releaseContacts) contact.Collect(_releasePrizes);
        }

        void ReportReleaseContacts(string checkpoint)
        {
            bool log = false;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            log = ReleasePrizeCount > 0;
#endif
            if (!log && ReleaseContactReport == null) return;
            var details = new List<string>();
            foreach (var part in _releaseContacts) part.Describe(details);
            var angles = Array.ConvertAll(fingers, finger => finger.angle.ToString("F1"));
            var report = $"{checkpoint}; angles={string.Join(",", angles)}; {string.Join(" | ", details)}";
            if (log) Debug.Log($"[ReleaseTrace] {name}; stillOnClaw={ReleasePrizeCount}; {report}");
            ReleaseContactReport?.Invoke(ReleasePrizeCount, report);
        }
    }
}
