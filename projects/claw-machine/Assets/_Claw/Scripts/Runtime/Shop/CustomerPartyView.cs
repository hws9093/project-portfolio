using UnityEngine;

namespace Claw
{
    public sealed class CustomerPartyView
    {
        readonly GameObject _root;
        readonly Animator[] _animators;
        readonly CustomerPose[] _poses;
        CustomerMoodBadge _reaction;
        readonly Collider[] _obstacles = new Collider[12];
        int _spectatorSide = -1;
        Vector3 _doorStride;
        internal System.Func<Vector3, bool> SpectatorSpace { get; set; }
        bool _walking, _angry;
        string _message = "";
        static readonly int Speed = Animator.StringToHash(PlayerController.SpeedParam);

        public Vector3 Position => _root != null ? _root.transform.position : Vector3.zero;
        internal Vector3 Facing => _root.transform.forward;
        internal int BodyCount => _poses.Length;
        internal Vector3 BodyPosition(int index) => _poses[index].transform.position;

        public CustomerPartyView(Transform parent, Transform template, Font font, Vector3 position, CustomerPlan plan,
            Transform camera = null, Vector3 doorStride = default)
        {
            _root = new GameObject($"{Name(plan.kind)} {plan.arrivalOrder + 1}");
            _root.transform.SetParent(parent, false);
            _root.transform.position = position;
            _doorStride = doorStride;
            if (_doorStride != Vector3.zero) TurnTowards(_doorStride);
            _animators = new Animator[plan.groupSize];
            _poses = new CustomerPose[plan.groupSize];
            for (int i = 0; i < plan.groupSize; i++)
            {
                var person = Object.Instantiate(template, _root.transform, false);
                person.localPosition = i == 0 ? Vector3.zero : SpectatorOffset(i == 1 ? -1 : 1);
                person.localRotation = Quaternion.identity;
                foreach (var renderer in person.GetComponentsInChildren<Renderer>(true))
                    if (renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)
                        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                person.gameObject.SetActive(true);
                _animators[i] = person.GetComponentInChildren<Animator>();
                var pose = person.gameObject.AddComponent<CustomerPose>();
                pose.Bind(camera, plan.behaviorSeed ^ i, _animators[i]);
                _poses[i] = pose;
            }
            var label = new GameObject("손님 반응");
            label.transform.SetParent(_root.transform, false);
            label.transform.localPosition = Vector3.up * 1.95f;
            _reaction = label.AddComponent<CustomerMoodBadge>();
            _reaction.Initialize(font, camera);
            PlaceSpectators();
        }

        public bool WalkTo(Vector3 target, float seconds)
        {
            if (_root == null) return true;
            Vector3 direction = target - Position;
            bool moving = direction.sqrMagnitude > 0.0001f;
            if (moving && seconds > 0f)
            {
                TurnTowards(direction);
                _root.transform.position = Vector3.MoveTowards(Position, target, BalanceConfig.CustomerWalkSpeed * seconds);
                PlaceSpectators();
            }
            bool arrived = (target - Position).sqrMagnitude <= 0.0001f;
            if (_walking != !arrived)
            {
                _walking = !arrived;
                foreach (var animator in _animators)
                    if (animator != null)
                    {
                        animator.SetFloat(Speed, _walking ? 1f : 0f);
                        animator.speed = _walking && _angry ? 1.3f : 1f;
                    }
                if (_walking && !_angry) Stand();
            }
            return arrived;
        }

        public void Face(Vector3 target)
        {
            if (_root == null) return;
            TurnTowards(target - Position);
            PlaceSpectators();
        }

        void TurnTowards(Vector3 direction)
        {
            direction.y = 0;
            if (direction.sqrMagnitude > 0.0001f) _root.transform.rotation = Quaternion.LookRotation(direction);
        }

        static Vector3 SpectatorOffset(int side) => new Vector3(0.65f * side, 0f, -0.35f);

        void PlaceSpectators()
        {
            if (_poses.Length < 2) return;
            if (_doorStride != Vector3.zero)
            {
                for (int i = 1; i < _poses.Length; i++)
                    _poses[i].transform.position = Position - _doorStride * i;
                return;
            }
            var first = SpectatorOffset(_spectatorSide);
            var other = SpectatorOffset(-_spectatorSide);
            bool firstBlocked = IsBlocked(first);
            bool otherBlocked = IsBlocked(other);
            if (firstBlocked && !otherBlocked)
            {
                _spectatorSide = -_spectatorSide;
                (first, other) = (other, first);
                otherBlocked = true;
            }
            else if (firstBlocked)
            {
                var inline = new Vector3(0f, 0f, -0.72f);
                if (!IsBlocked(inline)) first = inline;
            }
            _poses[1].transform.localPosition = first;
            if (_poses.Length > 2)
            {
                // Keep the third body behind the second if a wall takes away its side.
                var behind = first + Vector3.back * 0.65f;
                _poses[2].transform.localPosition = otherBlocked && !IsBlocked(behind) ? behind : other;
            }
        }

        bool IsBlocked(Vector3 offset)
        {
            var center = _root.transform.TransformPoint(offset);
            if (SpectatorSpace != null && !SpectatorSpace(center)) return true;
            int count = Physics.OverlapCapsuleNonAlloc(center + Vector3.up * 0.36f, center + Vector3.up * 1.36f,
                0.26f, _obstacles, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (_obstacles[i].attachedRigidbody == null) return true;
            return false;
        }

        public void Play(ClawMachine machine, CustomerClawPilot pilot)
        {
            _poses[0].Play(machine, pilot);
            for (int i = 1; i < _poses.Length; i++) _poses[i].SetCabinet(machine);
        }

        internal void StopWalking() => SetWalking(0f);

        internal void MoveStep(Vector3 point, Vector3 lookAt, float speed, float seconds)
        {
            Face(lookAt, seconds);
            _root.transform.position = point;
            PlaceSpectators();
            SetWalking(speed);
        }

        internal void Face(Vector3 target, float seconds)
        {
            var direction = target - Position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.000001f) return;
            _root.transform.rotation = Quaternion.RotateTowards(_root.transform.rotation, Quaternion.LookRotation(direction),
                Mathf.Min(360f, direction.magnitude * 950f) * seconds);
        }

        void SetWalking(float speed)
        {
            bool moving = speed > 0.04f;
            bool changed = moving != _walking;
            _walking = moving;
            foreach (var animator in _animators)
            {
                if (animator == null) continue;
                if (changed) animator.SetFloat(Speed, moving ? 1f : 0f);
                animator.speed = moving ? Mathf.Clamp(speed / BalanceConfig.CustomerWalkSpeed, 0.35f, 1.15f) * (_angry ? 1.3f : 1f) : 1f;
            }
            if (changed && moving && !_angry) Stand();
        }

        public void BeginExchange() => _poses[0].StartGesture(CustomerGesture.Exchange);

        internal void SetDoorStride(Vector3 stride)
        {
            _doorStride = stride;
            PlaceSpectators();
        }

        public void Wait(float urgency, bool outsideLine = false)
        {
            if (_walking) return;
            if (outsideLine)
            {
                foreach (var pose in _poses) pose.Wait(urgency, outsideLine: true);
            }
            else _poses[0].Wait(urgency);
        }

        public void Stand()
        {
            foreach (var pose in _poses) pose.Set(CustomerGesture.Idle);
        }

        public void React(string message, CustomerGesture gesture = CustomerGesture.Idle)
        {
            if (_reaction == null) return;
            if (gesture == CustomerGesture.Idle && message == _message)
            {
                _angry = false;
                Stand();
                return;
            }
            _message = message;
            _angry = gesture == CustomerGesture.Angry;
            if (gesture == CustomerGesture.Clap) gesture = CustomerGesture.Celebrate;
            for (int i = 0; i < _poses.Length; i++)
            {
                var motion = i == 0 ? gesture : gesture is CustomerGesture.Clap or CustomerGesture.Celebrate
                    ? CustomerGesture.Clap : CustomerGesture.Idle;
                _poses[i].StartGesture(motion);
            }
            _reaction.Show(gesture, message);
        }

        public void ReachDoor()
        {
            if (!_angry || _reaction == null) return;
            _reaction.Slam(_root.transform.parent);
            _reaction = null;
        }

        public void FaceCamera() => _reaction?.FaceCamera();

        public void Remove()
        {
            if (_root == null) return;
            if (Application.isPlaying) Object.Destroy(_root);
            else Object.DestroyImmediate(_root);
        }

        static string Name(CustomerKind kind) => kind switch
        {
            CustomerKind.Student => "학생",
            CustomerKind.Worker => "직장인",
            _ => "뽑기 고수"
        };
    }
}
