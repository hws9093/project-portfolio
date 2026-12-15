using UnityEngine;
using UnityEngine.Rendering;

namespace Claw
{
    /// <summary>
    /// 1인칭 걷기. 몸의 방향(마우스 좌우)을 기준으로 WASD 이동한다.
    /// 외형은 자식 "Visual"에 있고, 1인칭에서는 그림자만 남긴다.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Tooltip("앞으로 걷는 속도(m/s)")]
        public float moveSpeed = 3f;
        [Tooltip("뒷걸음·옆걸음 속도 비율")]
        [Range(0.3f, 1f)] public float sideBackFactor = 0.8f;
        [Tooltip("멈춤→걷기 가속(m/s²)")]
        public float acceleration = 14f;
        public float gravity = -15f;
        public Transform visual;
        [Tooltip("대기·걷기 애니메이터(그림자용)")]
        public Animator animator;
        public const string SpeedParam = "Speed";
        static readonly int SpeedHash = Animator.StringToHash(SpeedParam);

        CharacterController _cc;
        float _vy;
        Vector3 _planar;

        public Vector2 MoveInput { get; set; }
        public CharacterController Controller => _cc != null ? _cc : (_cc = GetComponent<CharacterController>());

        void Update()
        {
            var cc = Controller;
            if (!cc.enabled) return;

            var dir = transform.forward * MoveInput.y + transform.right * MoveInput.x;
            dir.y = 0f;
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            // 뒷걸음·옆걸음은 조금 느리게
            float speed = moveSpeed * (MoveInput.y < 0f || Mathf.Abs(MoveInput.x) > Mathf.Abs(MoveInput.y) ? sideBackFactor : 1f);
            _planar = Vector3.MoveTowards(_planar, dir * speed, acceleration * Time.deltaTime);

            _vy = cc.isGrounded ? -1f : _vy + gravity * Time.deltaTime;
            cc.Move((_planar + Vector3.up * _vy) * Time.deltaTime);

            if (animator != null) animator.SetFloat(SpeedHash, _planar.magnitude);
        }

        /// <summary>순간 이동(CharacterController 우회).</summary>
        public void Teleport(Vector3 pos, Quaternion rot)
        {
            var cc = Controller;
            bool was = cc.enabled;
            cc.enabled = false;
            transform.SetPositionAndRotation(pos, rot);
            _planar = Vector3.zero;
            cc.enabled = was;
        }

        /// <summary>1인칭이면 몸은 보이지 않고 바닥 그림자만 남긴다.</summary>
        public void SetFirstPerson(bool firstPerson)
        {
            if (visual == null) return;
            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = firstPerson ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            if (animator != null) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
    }
}
