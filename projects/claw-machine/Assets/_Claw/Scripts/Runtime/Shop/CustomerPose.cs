using UnityEngine;

namespace Claw
{
    public enum CustomerGesture { Idle, Play, Clap, Celebrate, Sigh, Hit, Angry, Wait, Exchange, Frightened }

    // The Animator supplies the base pose. Only these local rotation offsets are added.
    [DefaultExecutionOrder(100)]
    public sealed class CustomerPose : MonoBehaviour
    {
        const float BlendSeconds = 0.22f;
        const float RangeSquared = 15f * 15f;

        struct Bone
        {
            public Transform Joint;
            public Quaternion Base, Offset, From;
            public bool Applied;

            public Bone(Transform joint)
            {
                Joint = joint;
                Base = Offset = From = Quaternion.identity;
                Applied = false;
            }

            public void Restore()
            {
                if (!Applied) return;
                if (Joint != null) Joint.localRotation = Base;
                Applied = false;
            }

            public void Apply(Quaternion worldDelta, float blend, float weight)
            {
                if (Joint == null) return;
                if (worldDelta.Equals(Quaternion.identity) && (blend >= 1f || From.Equals(Quaternion.identity)))
                {
                    Offset = Quaternion.identity;
                    return;
                }
                var parent = Joint.parent.rotation;
                Base = Joint.localRotation;
                var rotation = parent * Base;
                var target = Quaternion.Inverse(rotation) * Quaternion.SlerpUnclamped(Quaternion.identity, worldDelta, weight) * rotation;
                Offset = Quaternion.Slerp(From, target, blend);
                Joint.localRotation = Base * Offset;
                Applied = true;
            }
        }

        struct Arm
        {
            public Bone Shoulder, Upper, Fore;
            public Transform Hand;

            public void Restore() { Shoulder.Restore(); Upper.Restore(); Fore.Restore(); }
            public void BeginBlend() { Shoulder.From = Shoulder.Offset; Upper.From = Upper.Offset; Fore.From = Fore.Offset; }
        }

        Arm _left, _right;
        Bone _torso, _head, _thigh, _shin;
        Transform _foot, _camera;
        ClawMachine _machine;
        Plane _glassFront;
        bool _protectHands;
        CustomerClawPilot _pilot;
        CustomerGesture _gesture;
        float _age = BlendSeconds, _urgency, _pressAge = 1f, _phase;
        bool _outsideLine;
        bool _pressed, _playingVisible;

        public void Bind(Transform camera, int seed, Animator animator)
        {
            _camera = camera;
            _phase = (uint)seed % 97 * 0.071f;
            var joints = animator != null ? animator.GetComponentsInChildren<Transform>(true) :
                GetComponentsInChildren<Transform>(true);
            _torso = new Bone(Joint(joints, "Torso", "Spine"));
            _head = new Bone(Joint(joints, "Head", "Neck"));
            _left = new Arm
            {
                Shoulder = new Bone(Joint(joints, "Shoulder.L", "LeftShoulder")),
                Upper = new Bone(Joint(joints, "Arm.L", "LeftArm")),
                Fore = new Bone(Joint(joints, "ForeArm.L", "LeftForeArm")),
                Hand = Joint(joints, "Hand.L", "LeftHand")
            };
            _right = new Arm
            {
                Shoulder = new Bone(Joint(joints, "Shoulder.R", "RightShoulder")),
                Upper = new Bone(Joint(joints, "Arm.R", "RightArm")),
                Fore = new Bone(Joint(joints, "ForeArm.R", "RightForeArm")),
                Hand = Joint(joints, "Hand.R", "RightHand")
            };
            _thigh = new Bone(Joint(joints, "UpperLeg.R", "RightUpLeg"));
            _shin = new Bone(Joint(joints, "Leg.R", "RightLeg"));
            _foot = Joint(joints, "Foot.R", "RightFoot");
        }

        static Transform Joint(Transform[] joints, string name, string alternate)
        {
            string suffix = ":" + name;
            foreach (var joint in joints)
                if (joint.name == name || joint.name == alternate || joint.name.EndsWith(suffix, System.StringComparison.Ordinal))
                    return joint;
            return null;
        }

        public void Set(CustomerGesture gesture)
        {
            if (_gesture == gesture) return;
            StartGesture(gesture);
        }

        public void StartGesture(CustomerGesture gesture)
        {
            _gesture = gesture;
            _age = 0f;
            _torso.From = _torso.Offset;
            _head.From = _head.Offset;
            _thigh.From = _thigh.Offset;
            _shin.From = _shin.Offset;
            _left.BeginBlend();
            _right.BeginBlend();
        }

        public void Play(ClawMachine machine, CustomerClawPilot pilot)
        {
            SetCabinet(machine);
            _pilot = pilot;
            _pressed = false;
            _pressAge = 1f;
            Set(CustomerGesture.Play);
        }

        public void SetCabinet(ClawMachine machine)
        {
            _machine = machine;
            var cabinet = machine.transform;
            var glass = cabinet.Find("Glass/GlassFront");
            var face = glass != null ? glass.TransformPoint(Vector3.back * 0.5f) :
                cabinet.TransformPoint(Vector3.back * ClawMachineBuilder.HalfZ);
            _glassFront = new Plane(-cabinet.forward, face);
        }

        public void Wait(float urgency, bool outsideLine = false)
        {
            _urgency = urgency;
            _outsideLine = outsideLine;
            Set(CustomerGesture.Wait);
        }

        void Update() => Restore();
        void OnDisable() => Restore();

        void Restore()
        {
            _torso.Restore();
            _head.Restore();
            _left.Restore();
            _right.Restore();
            _thigh.Restore();
            _shin.Restore();
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            _age += dt;
            if (_gesture == CustomerGesture.Play)
            {
                _pressAge += dt;
                if (!_pressed && (_pilot?.DropPressed ?? false))
                {
                    _pressed = true;
                    _pressAge = 0f;
                }
            }
            if (_age >= Duration(_gesture)) Set(CustomerGesture.Idle);
            if (_gesture == CustomerGesture.Idle && _age >= BlendSeconds)
            {
                if (_age - dt < BlendSeconds) ClearOffsets();
                return;
            }
            if (_camera != null)
            {
                var relative = transform.position + Vector3.up - _camera.position;
                if (relative.sqrMagnitude > RangeSquared || Vector3.Dot(_camera.forward, relative) < -0.5f)
                {
                    _playingVisible = false;
                    return;
                }
            }
            if (!_playingVisible)
            {
                _playingVisible = true;
                ClearOffsets();
            }
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_age / BlendSeconds));
            ApplyPose(blend);
        }

        void ClearOffsets()
        {
            _torso.From = _torso.Offset = _head.From = _head.Offset = Quaternion.identity;
            _left.Shoulder.From = _left.Shoulder.Offset = _left.Upper.From = _left.Upper.Offset =
                _left.Fore.From = _left.Fore.Offset = Quaternion.identity;
            _right.Shoulder.From = _right.Shoulder.Offset = _right.Upper.From = _right.Upper.Offset =
                _right.Fore.From = _right.Fore.Offset = Quaternion.identity;
            _thigh.From = _thigh.Offset = _shin.From = _shin.Offset = Quaternion.identity;
        }

        public static float Duration(CustomerGesture gesture) => gesture switch
        {
            CustomerGesture.Clap => 1.45f,
            CustomerGesture.Celebrate => 2.05f,
            CustomerGesture.Sigh => 1.30f,
            CustomerGesture.Hit => 0.72f,
            CustomerGesture.Exchange => 0.83f,
            CustomerGesture.Frightened => BalanceConfig.GhostIncidentReactionSeconds,
            _ => float.PositiveInfinity
        };

        void ApplyPose(float blend)
        {
            _protectHands = _machine != null && _gesture is CustomerGesture.Play or CustomerGesture.Clap
                or CustomerGesture.Celebrate or CustomerGesture.Hit;
            float lean = 0f, nod = 0f, look = 0f, tap = 0f, shrug = 0f;
            Vector3 leftUpper = Vector3.zero, rightUpper = Vector3.zero, leftFore = Vector3.zero, rightFore = Vector3.zero;
            switch (_gesture)
            {
                case CustomerGesture.Play:
                    lean = 9f;
                    leftUpper = new Vector3(-0.18f, -0.60f, 0.75f);
                    rightUpper = new Vector3(0.14f, -0.59f, 0.78f);
                    // The shop layout puts the joystick on the customer's right.
                    rightFore = new Vector3(0.04f, 0.06f, 1f);
                    leftFore = new Vector3(-0.05f, 0.02f, 1f);
                    if (_machine != null && _machine.clawBody != null && _head.Joint != null)
                    {
                        var sight = transform.InverseTransformDirection(_machine.clawBody.position - _head.Joint.position);
                        look = Mathf.Clamp(Mathf.Atan2(sight.x, Mathf.Max(0.1f, sight.z)) * Mathf.Rad2Deg, -20f, 20f);
                        nod = Mathf.Clamp(-Mathf.Atan2(sight.y, Mathf.Max(0.1f, sight.z)) * Mathf.Rad2Deg, -16f, 18f);
                    }
                    break;
                case CustomerGesture.Clap:
                case CustomerGesture.Celebrate:
                    float clapAge = _gesture == CustomerGesture.Celebrate ? _age - 0.6f : _age;
                    float clap = _gesture == CustomerGesture.Celebrate
                        ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(clapAge / BlendSeconds)) : 1f;
                    float apart = 0.20f + 0.80f * (0.5f + 0.5f * Mathf.Cos(Mathf.Max(0f, clapAge) * Mathf.PI * 4.4f));
                    leftUpper = Vector3.Lerp(new Vector3(-0.16f, 1f, 0.10f), new Vector3(-0.36f * apart, -0.12f, 0.94f), clap);
                    rightUpper = new Vector3(-leftUpper.x, leftUpper.y, leftUpper.z);
                    leftFore = Vector3.Lerp(new Vector3(-0.04f, 1f, 0.06f), new Vector3(0.80f, 0.40f, 0.60f), clap);
                    rightFore = new Vector3(-leftFore.x, leftFore.y, leftFore.z);
                    lean = Mathf.Lerp(-8f, -5f, clap);
                    nod = Mathf.Lerp(-11f, 0f, clap);
                    break;
                case CustomerGesture.Sigh:
                    lean = 17f;
                    nod = 24f;
                    shrug = 13f;
                    leftUpper = new Vector3(-0.1f, -1f, 0.02f);
                    rightUpper = new Vector3(0.1f, -1f, 0.02f);
                    break;
                case CustomerGesture.Frightened:
                    lean = -24f;
                    nod = -12f;
                    leftUpper = new Vector3(-0.54f, -0.30f, 0.24f);
                    rightUpper = new Vector3(0.53f, -0.24f, 0.28f);
                    leftFore = new Vector3(-0.08f, 0.72f, 0.51f);
                    rightFore = new Vector3(0.10f, 0.65f, 0.50f);
                    break;
                case CustomerGesture.Hit:
                    float strike = Pulse(_age, 0.31f, 0.22f);
                    lean = 6f + 16f * strike;
                    nod = 8f;
                    rightUpper = new Vector3(0.48f - 0.38f * strike, -0.34f, 0.35f + strike);
                    rightFore = new Vector3(0.12f, 0.55f - strike * 0.68f, 0.17f + strike);
                    break;
                case CustomerGesture.Angry:
                    lean = 12f;
                    nod = -6f;
                    shrug = -10f;
                    float swing = 0.22f * Mathf.Sin(_age * 18f);
                    leftUpper = new Vector3(-0.08f, -1f, swing);
                    rightUpper = new Vector3(0.08f, -1f, -swing);
                    leftFore = new Vector3(0.05f, -1f, 0.27f + swing);
                    rightFore = new Vector3(-0.05f, -1f, 0.27f - swing);
                    break;
                case CustomerGesture.Wait:
                    float beat = Mathf.Repeat(_age + _phase, Mathf.Lerp(5.6f, 2.5f, _urgency));
                    look = 22f * Pulse(beat, 0.65f, 0.62f) * (_phase > 3f ? -1f : 1f);
                    tap = Pulse(beat, 1.52f, 0.14f) * Mathf.Lerp(2f, 4f, _urgency);
                    if (_outsideLine) nod = 22f * Pulse(beat, 2.12f, 0.33f);
                    break;
                case CustomerGesture.Exchange:
                    lean = 10f;
                    nod = 10f;
                    rightUpper = new Vector3(0.12f, -0.55f, 0.82f);
                    rightFore = new Vector3(-0.03f, 0.13f, 1f);
                    break;
            }
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Duration(_gesture) - _age) / BlendSeconds));
            _torso.Apply(WorldEuler(lean, 0f, 0f), blend, weight);
            _head.Apply(WorldEuler(nod, look, 0f), blend, weight);
            var move = _gesture == CustomerGesture.Play ? _pilot?.MoveInput ?? Vector2.zero : Vector2.zero;
            float button = _gesture == CustomerGesture.Play ? Pulse(_pressAge, 0.16f, 0.16f) : 0f;
            ApplyArm(ref _left, leftUpper, leftFore, shrug, blend, weight, _machine?.dropButton,
                new Vector3(0f, 0.067f - 0.043f * button, 0.005f));
            ApplyArm(ref _right, rightUpper, rightFore, -shrug, blend, weight, _machine?.joystickBall,
                new Vector3(move.x * 0.033f, 0.045f, move.y * 0.028f));
            _thigh.Apply(_shin.Joint != null && _foot != null ? WorldEuler(-tap, 0f, 0f) : Quaternion.identity, blend, weight);
            _shin.Apply(_thigh.Joint != null && _foot != null ? WorldEuler(2f * tap, 0f, 0f) : Quaternion.identity, blend, weight);
        }

        static float Pulse(float age, float peak, float halfWidth) =>
            Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - Mathf.Abs(age - peak) / halfWidth));

        void ApplyArm(ref Arm arm, Vector3 upper, Vector3 fore, float shoulderRoll, float blend, float weight,
            Transform control, Vector3 controlOffset)
        {
            arm.Shoulder.Apply(WorldEuler(0f, 0f, shoulderRoll), blend, weight);
            Aim(ref arm.Upper, arm.Fore.Joint, upper, blend, weight);
            Protect(ref arm.Upper, arm.Fore.Joint, 0.075f);
            if (_gesture == CustomerGesture.Play && control != null && arm.Fore.Joint != null)
            {
                var target = control.position + transform.TransformDirection(controlOffset);
                fore = transform.InverseTransformDirection(target - arm.Fore.Joint.position);
            }
            Aim(ref arm.Fore, arm.Hand, fore, blend, weight);
            Protect(ref arm.Fore, arm.Hand, 0.085f);
        }

        void Protect(ref Bone bone, Transform endpoint, float clearance)
        {
            if (!_protectHands || !bone.Applied || endpoint == null || _glassFront.GetDistanceToPoint(endpoint.position) >= clearance)
                return;
            var direction = endpoint.position - bone.Joint.position;
            float length = direction.magnitude;
            if (length <= 0.0001f) return;
            var outward = _glassFront.normal;
            float component = Mathf.Clamp((clearance - _glassFront.GetDistanceToPoint(bone.Joint.position)) / length, -1f, 1f);
            var tangent = Vector3.ProjectOnPlane(direction, outward).normalized;
            if (tangent == Vector3.zero) tangent = Vector3.down;
            var safeDirection = tangent * Mathf.Sqrt(1f - component * component) + outward * component;
            bone.Joint.rotation = Quaternion.FromToRotation(direction, safeDirection) * bone.Joint.rotation;
            bone.Offset = Quaternion.Inverse(bone.Base) * bone.Joint.localRotation;
        }

        void Aim(ref Bone bone, Transform child, Vector3 local, float blend, float weight)
        {
            var delta = bone.Joint != null && child != null && local != Vector3.zero
                ? Quaternion.FromToRotation(child.position - bone.Joint.position, transform.TransformDirection(local))
                : Quaternion.identity;
            bone.Apply(delta, blend, weight);
        }

        Quaternion WorldEuler(float pitch, float yaw, float roll) =>
            pitch == 0f && yaw == 0f && roll == 0f ? Quaternion.identity :
                transform.rotation * Quaternion.Euler(pitch, yaw, roll) * Quaternion.Inverse(transform.rotation);
    }
}
