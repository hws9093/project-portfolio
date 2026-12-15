using UnityEngine;
using UnityEngine.Rendering;

namespace Claw
{
    [DefaultExecutionOrder(20)]
    public sealed class ShopPlayHands : MonoBehaviour
    {
        public Camera eye;
        public bool smoothTransitions = true;
        ClawMachine _target;
        ClawMachine _posedMachine, _transferMachine;
        Transform _models, _right, _left;
        CoinHand.Arm _rightArm, _leftArm;
        readonly System.Collections.Generic.List<Mesh> _sleeveMeshes = new();
        static readonly Vector3 RightWristLocal = new(0.026f, -0.002f, -0.078f);
        static readonly Vector3 LeftWristLocal = new(-0.025f, 0.035f, -0.093f);
        float _reach, _reachVelocity;
        bool _rightHandTransferred;
        public Transform RightHand => _right;
        public bool Visible => _models != null && _models.gameObject.activeSelf;
        public bool RightArmVisible => _right != null && _right.gameObject.activeInHierarchy;
        public bool LeftArmVisible => _left != null && _left.gameObject.activeInHierarchy;
        public Pose RightWristPose => new(_right.TransformPoint(RightWristLocal), _right.rotation);

        internal Pose? TakeRightHand()
        {
            var pose = RightArmVisible ? RightWristPose : (Pose?)null;
            _transferMachine = pose.HasValue ? _posedMachine : null;
            _rightHandTransferred = true;
            if (_right != null) _right.gameObject.SetActive(false);
            return pose;
        }

        internal Pose? LeverReturnWrist
        {
            get
            {
                if (!Visible || _transferMachine == null || _target != _transferMachine || _posedMachine != _transferMachine)
                    return null;
                var lever = _transferMachine.joystickBall;
                return new Pose(lever.position + StowOffset(_reach) + lever.rotation * RightWristLocal, lever.rotation);
            }
        }

        internal void ReleaseRightHand()
        {
            var returnWrist = LeverReturnWrist;
            _transferMachine = null;
            _rightHandTransferred = false;
            if (returnWrist.HasValue) PoseAt(_posedMachine, _reach);
        }

        public void SetTarget(ClawMachine target)
        {
            _target = target;
            if (!smoothTransitions && target == null) HideImmediately();
        }

        public void HideImmediately()
        {
            _target = _posedMachine = null;
            _reach = _reachVelocity = 0f;
            if (Visible) _models.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!smoothTransitions)
            {
                if (_target != null)
                {
                    _posedMachine = _target;
                    _reach = 1f;
                    PoseAt(_target);
                }
                return;
            }
            if (_posedMachine == null) _posedMachine = _target;
            if (_posedMachine == null) return;
            bool reaching = _target == _posedMachine;
            float dt = Time.deltaTime;
            if (dt > 0f) _reach = Mathf.SmoothDamp(_reach, reaching ? 1f : 0f, ref _reachVelocity, 0.09f, Mathf.Infinity, dt);
            if (!reaching && _reach < 0.01f)
            {
                if (Visible) _models.gameObject.SetActive(false);
                _posedMachine = null;
                _reach = _reachVelocity = 0f;
                return;
            }
            PoseAt(_posedMachine, _reach);
        }

        public void PoseAt(ClawMachine machine, float reach = 1f)
        {
            if (eye == null || machine.joystickBall == null || machine.dropButton == null) return;
            if (_models == null)
            {
                _models = Shapes.Empty(transform, "Play hands", Vector3.zero).transform;
                var skin = CoinHand.SkinMaterial();
                _right = BuildLeverGrip(skin);
                _left = BuildButtonHand(skin);
                _rightArm = new CoinHand.Arm(_right, _sleeveMeshes);
                _leftArm = new CoinHand.Arm(_left, _sleeveMeshes);
                foreach (var renderer in _models.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (!_models.gameObject.activeSelf) _models.gameObject.SetActive(true);
            var stow = StowOffset(reach);
            _right.SetPositionAndRotation(machine.joystickBall.position + stow, machine.joystickBall.rotation);
            _rightArm.Place(eye.transform, RightWristPose.position, 1f);
            _right.gameObject.SetActive(!_rightHandTransferred);
            _left.SetPositionAndRotation(machine.dropButton.position + Vector3.up * 0.015f + stow, machine.transform.rotation);
            _leftArm.Place(eye.transform, _left.TransformPoint(LeftWristLocal), -1f);
        }

        Vector3 StowOffset(float reach) =>
            (eye.transform.up * -0.26f - eye.transform.forward * 0.10f) * (1f - reach);

        Transform BuildLeverGrip(Material skin)
        {
            var hand = Shapes.Empty(_models, "Right hand", Vector3.zero).transform;
            Shapes.Visual(PrimitiveType.Sphere, hand, new Vector3(0.024f, -0.002f, -0.035f), new Vector3(0.049f, 0.060f, 0.065f), skin, "Palm");
            FingerSegment(hand, skin, "Wrist", new Vector3(0.026f, -0.002f, -0.078f), new Vector3(0.028f, -0.007f, -0.047f), 0.042f);
            for (int finger = 0; finger < 4; finger++)
            {
                float y = -0.020f + finger * 0.013f;
                var baseJoint = new Vector3(0.037f, y, -0.030f);
                var knuckle = new Vector3(0.031f, y, 0.004f);
                var middleJoint = new Vector3(0.016f, y, 0.027f);
                var tip = new Vector3(-0.005f, y, 0.026f);
                FingerSegment(hand, skin, "Finger", baseJoint, knuckle, 0.013f);
                FingerSegment(hand, skin, "Finger", knuckle, middleJoint, 0.012f);
                FingerSegment(hand, skin, "Finger tip", middleJoint, tip, 0.010f);
            }
            FingerSegment(hand, skin, "Thumb", new Vector3(0.011f, 0.020f, -0.038f), new Vector3(-0.015f, 0.026f, -0.023f), 0.018f);
            FingerSegment(hand, skin, "Thumb tip", new Vector3(-0.015f, 0.026f, -0.023f), new Vector3(-0.026f, 0.019f, -0.003f), 0.015f);
            return hand;
        }

        Transform BuildButtonHand(Material skin)
        {
            var hand = Shapes.Empty(_models, "Left hand", Vector3.zero).transform;
            Shapes.Visual(PrimitiveType.Sphere, hand, new Vector3(-0.019f, 0.030f, -0.049f), new Vector3(0.062f, 0.024f, 0.066f), skin, "Palm");
            FingerSegment(hand, skin, "Wrist", new Vector3(-0.025f, 0.035f, -0.093f), new Vector3(-0.025f, 0.030f, -0.065f), 0.036f);
            FingerSegment(hand, skin, "Index finger", new Vector3(0f, 0.029f, -0.030f), new Vector3(0f, 0.021f, -0.012f), 0.013f);
            FingerSegment(hand, skin, "Index tip", new Vector3(0f, 0.021f, -0.012f), new Vector3(0f, 0.003f, 0.004f), 0.012f);
            for (int finger = 1; finger <= 3; finger++)
            {
                float x = -finger * 0.013f;
                FingerSegment(hand, skin, "Resting finger", new Vector3(x, 0.029f, -0.031f), new Vector3(x, 0.014f, -0.013f), 0.012f);
                FingerSegment(hand, skin, "Resting tip", new Vector3(x, 0.014f, -0.013f), new Vector3(x, 0.008f, -0.022f), 0.010f);
            }
            FingerSegment(hand, skin, "Thumb", new Vector3(0.007f, 0.027f, -0.058f), new Vector3(0.019f, 0.019f, -0.036f), 0.016f);
            return hand;
        }

        static void FingerSegment(Transform parent, Material skin, string name, Vector3 from, Vector3 to, float width)
        {
            var direction = to - from;
            Shapes.Visual(PrimitiveType.Capsule, parent, (from + to) * 0.5f,
                new Vector3(width, (direction.magnitude + width) * 0.5f, width), skin, name, Quaternion.FromToRotation(Vector3.up, direction));
        }

        void OnDestroy()
        {
            foreach (var mesh in _sleeveMeshes)
            {
                if (mesh == null) continue;
                if (Application.isPlaying) Destroy(mesh);
                else DestroyImmediate(mesh);
            }
        }
    }
}
