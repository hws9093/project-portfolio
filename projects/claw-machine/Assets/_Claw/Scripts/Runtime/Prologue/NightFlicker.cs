using UnityEngine;

namespace Claw
{
    /// <summary>새벽 조명 깜빡임: CCTV 빨간 불(일정 간격), 고장 난 기계 조명(불규칙 지직).</summary>
    public class NightFlicker : MonoBehaviour
    {
        public enum Mode { Blink, Faulty }

        public Mode mode = Mode.Blink;
        public Renderer[] renderers;
        public Light[] lights;
        [Tooltip("Blink: 한 주기(초)")] public float period = 1.6f;
        [Tooltip("Blink: 켜져 있는 비율")] [Range(0f, 1f)] public float duty = 0.12f;
        [Tooltip("Faulty: 지직거림 사이 평균 간격(초)")] public float faultyGap = 5f;
        [Tooltip("Faulty: 지직거릴 때 소리")] public AudioSource buzz;

        float[] _baseIntensity;
        float _nextFault, _faultEnd;
        bool _on = true;

        void Start()
        {
            _baseIntensity = new float[lights != null ? lights.Length : 0];
            for (int i = 0; i < _baseIntensity.Length; i++) _baseIntensity[i] = lights[i] != null ? lights[i].intensity : 0f;
            _nextFault = Time.time + Random.Range(1f, faultyGap);
            if (buzz != null && buzz.clip == null) buzz.clip = HorrorAudio.Buzz();
        }

        void Update()
        {
            bool on;
            if (mode == Mode.Blink)
            {
                float phase = Mathf.Repeat(Time.time / Mathf.Max(0.05f, period) + transform.position.x * 0.37f, 1f);
                on = phase < duty;
            }
            else
            {
                if (Time.time > _nextFault)
                {
                    _faultEnd = Time.time + Random.Range(0.25f, 0.9f);
                    _nextFault = _faultEnd + Random.Range(faultyGap * 0.5f, faultyGap * 1.5f);
                    if (buzz != null && buzz.clip != null) buzz.Play();
                }
                on = Time.time > _faultEnd || Random.value > 0.55f;
            }
            if (on == _on) return;
            _on = on;
            if (renderers != null) foreach (var r in renderers) if (r != null) r.enabled = on;
            for (int i = 0; i < _baseIntensity.Length; i++)
                if (lights[i] != null) lights[i].intensity = on ? _baseIntensity[i] : _baseIntensity[i] * 0.05f;
        }
    }
}
