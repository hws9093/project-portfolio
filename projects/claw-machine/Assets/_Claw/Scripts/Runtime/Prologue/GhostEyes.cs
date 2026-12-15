using UnityEngine;

namespace Claw
{
    /// <summary>
    /// 귀신 눈알이 고개와 상관없이 플레이어(카메라)를 따라 굴러간다.
    /// wander가 크면 눈알이 이리저리 흔들리다가, 0이 되면 플레이어에게 딱 고정된다.
    /// </summary>
    public class GhostEyes : MonoBehaviour
    {
        public Transform left, right;
        [Tooltip("눈이 쉬고 있을 때 보는 방향(부모 로컬)")]
        public Vector3 restForward = Vector3.forward;
        [Tooltip("눈알이 돌아갈 수 있는 최대 각도")]
        public float maxAngle = 34f;
        [Tooltip("따라붙는 빠르기(클수록 휙 돌아간다)")]
        public float followSpeed = 22f;
        [Range(0f, 1f), Tooltip("0이면 계속 응시, 1이면 이리저리 굴린다")]
        public float wander;
        [Tooltip("비워 두면 메인 카메라")]
        public Transform target;

        Vector3 _offset;
        float _nextDart;

        void LateUpdate()
        {
            var t = target;
            if (t == null && Camera.main != null) t = Camera.main.transform;
            if (t == null) return;
            if (Time.time >= _nextDart)
            {
                // 사람 눈처럼 멈췄다가 휙 움직인다(단속 운동).
                _nextDart = Time.time + Mathf.Lerp(1.6f, 0.12f, wander) * Random.Range(0.6f, 1.4f);
                _offset = wander > 0f ? Random.insideUnitSphere * (0.55f * wander) : Vector3.zero;
            }
            Aim(left, t.position);
            Aim(right, t.position);
        }

        /// <summary>바로 그 지점을 보게 돌린다(미리보기·연출용).</summary>
        public void AimNow(Vector3 at)
        {
            if (left != null) left.localRotation = Want(left, at);
            if (right != null) right.localRotation = Want(right, at);
        }

        Quaternion Want(Transform eye, Vector3 at)
        {
            var dir = eye.parent.InverseTransformDirection((at - eye.position).normalized) + _offset;
            var want = Quaternion.FromToRotation(restForward, dir);
            return Quaternion.RotateTowards(Quaternion.identity, want, maxAngle);
        }

        void Aim(Transform eye, Vector3 at)
        {
            if (eye == null || eye.parent == null) return;
            eye.localRotation = Quaternion.Slerp(eye.localRotation, Want(eye, at), 1f - Mathf.Exp(-followSpeed * Time.deltaTime));
        }
    }
}
