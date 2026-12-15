using UnityEngine;

namespace Claw
{
    /// <summary>
    /// 귀신 실루엣. 보는 눈으로 보고 있을 때는 움직이지 않고, 눈을 감고 있는 동안에만 자리를 옮긴다.
    /// 그래서 눈을 다시 뜰 때마다 조금씩 더 가까이 서 있다.
    /// </summary>
    public class GhostFigure : MonoBehaviour
    {
        public SpiritSight sight;
        [Tooltip("움직일 때 바라볼 대상(플레이어)")]
        public Transform watcher;
        [Tooltip("숨을 쉬듯 미세하게 흔들리는 정도(도)")]
        public float sway = 1.2f;

        Vector3 _target;
        bool _hasTarget;
        float _swaySeed;

        public Vector3 Target => _hasTarget ? _target : transform.position;

        void Awake()
        {
            _swaySeed = Random.value * 10f;
            _target = transform.position;
        }

        /// <summary>다음에 눈을 감았을 때 서 있을 곳.</summary>
        public void SetTarget(Vector3 worldPos)
        {
            _target = new Vector3(worldPos.x, 0f, worldPos.z);
            _hasTarget = true;
        }

        /// <summary>보든 말든 바로 옮긴다(연출용).</summary>
        public void Place(Vector3 worldPos)
        {
            SetTarget(worldPos);
            transform.position = _target;
            Face();
        }

        void Update()
        {
            bool seen = sight != null && sight.Active;
            if (!seen && _hasTarget && (transform.position - _target).sqrMagnitude > 0.0004f)
            {
                transform.position = _target;
                Face();
            }
            // 보고 있을 때는 아주 조금만 흔들린다(살아 있는 듯).
            float t = Time.time + _swaySeed;
            var e = transform.eulerAngles;
            transform.rotation = Quaternion.Euler(Mathf.Sin(t * 0.7f) * sway * 0.5f, e.y, Mathf.Sin(t * 0.43f) * sway);
        }

        void Face()
        {
            if (watcher == null) return;
            var to = watcher.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(to);
        }
    }
}
