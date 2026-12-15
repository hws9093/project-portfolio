using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Claw
{
    /// <summary>
    /// 보는 눈. 키(V·마우스 가운데·게임패드 오른쪽 트리거)를 누르고 있는 동안 귀신과 귀신 들린 인형이 보인다.
    /// 대신 귀신도 나를 알아챈다: 보는 동안 알아챔 게이지가 오르고, 눈을 감으면 천천히 내려간다.
    /// 게이지가 가득 차면 <see cref="Full"/>이 한 번 울린다.
    /// </summary>
    public class SpiritSight : MonoBehaviour
    {
        [Tooltip("보는 눈을 켰을 때만 보이는 것(귀신 실루엣·인형 기운)")]
        public Renderer[] revealed;
        [Tooltip("보는 눈을 켰을 때만 켜지는 빛(귀신·붉은 인형 기운)")]
        public Light[] revealedLights;
        [Tooltip("보는 눈 화면 효과(무게 0~1)")]
        public Volume sightVolume;
        public Volume entryPulse;
        [Tooltip("귀신(보고 있으면 게이지가 더 빨리 오름)")]
        public Transform ghost;
        public Camera eye;

        [Header("알아챔 게이지")]
        [Tooltip("보는 동안 초당 상승")] public float riseRate = BalanceConfig.AwarenessRiseRate;
        [Tooltip("귀신을 화면 안에 두고 볼 때 곱")] public float lookAtGhostMultiplier = BalanceConfig.AwarenessInViewMultiplier;
        [Tooltip("안 볼 때 초당 하강")] public float decayRate = BalanceConfig.AwarenessDecayRate;
        [Tooltip("켜고 끄는 화면 전환 속도(초당)")] public float blendSpeed = 5f;

        [Header("소리")]
        public AudioSource drone;
        public AudioSource whisper;
        public AudioSource heartbeat;
        public AudioSource entrySound;

        /// <summary>프롤로그 흐름이 허락해야 쓸 수 있다(처음 인형을 본 뒤부터).</summary>
        public bool Usable { get; set; }
        /// <summary>테스트·연출용: 키를 누른 것처럼 다룬다.</summary>
        public bool SimulatedHold { get; set; }
        /// <summary>게이지를 멈춘다(연출 중).</summary>
        public bool Frozen { get; set; }
        public bool ExternallyDriven { get; set; }
        public bool Active { get; private set; }
        public float Awareness { get; private set; }
        public float Weight { get; private set; }
        /// <summary>지금까지 보는 눈을 켠 누적 시간(초).</summary>
        public float TotalSeconds { get; private set; }

        public event Action Full;
        public event Action<bool> Toggled;

        bool _fullRaised;
        float _whisperTimer;
        const float EntryPulseDuration = 0.15f;
        float _entryPulseLeft;

        public static bool KeyHeld =>
            (Keyboard.current != null && Keyboard.current.vKey.isPressed) ||
            (Mouse.current != null && Mouse.current.middleButton.isPressed) ||
            (Gamepad.current != null && Gamepad.current.rightTrigger.isPressed);

        void Start()
        {
            Apply(false);
            if (sightVolume != null) sightVolume.weight = 0f;
            if (entryPulse != null) entryPulse.weight = 0f;
            // 코드로 만든 소리는 씬에 저장되지 않으니 시작할 때 넣는다.
            if (drone != null && drone.clip == null) drone.clip = HorrorAudio.Drone();
            if (heartbeat != null && heartbeat.clip == null) heartbeat.clip = HorrorAudio.Heartbeat();
            foreach (var src in new[] { drone, whisper, heartbeat })
                if (src != null) { src.volume = 0f; if (src.loop && src.clip != null) src.Play(); }
        }

        public void SetAwareness(float value)
        {
            Awareness = Mathf.Clamp01(value);
            if (Awareness < 0.98f) _fullRaised = false;
            CheckFull();
        }

        public void AddAwareness(float delta) => SetAwareness(Awareness + delta);

        void CheckFull()
        {
            if (Awareness >= 1f && !_fullRaised)
            {
                _fullRaised = true;
                Full?.Invoke();
            }
        }

        void OnEnable()
        {
            if (!ExternallyDriven) return;
            if (drone != null && drone.clip != null) drone.Play();
            if (heartbeat != null && heartbeat.clip != null) heartbeat.Play();
        }

        void Update()
        {
            if (!ExternallyDriven) Tick(Time.deltaTime);
        }

        public void Tick(float dt, float? rise = null)
        {
            bool want = Usable && (SimulatedHold || KeyHeld);
            if (want != Active)
            {
                Active = want;
                _entryPulseLeft = Active ? EntryPulseDuration : 0f;
                if (Active)
                {
                    Weight = Mathf.Max(Weight, 0.65f);
                    _whisperTimer = Mathf.Max(_whisperTimer, 0.32f);
                    if (entrySound != null) entrySound.PlayOneShot(HorrorAudio.SightEntry(), 0.85f);
                }
                Apply(Active);
                Toggled?.Invoke(Active);
            }
            Weight = Mathf.MoveTowards(Weight, Active ? 1f : 0f, blendSpeed * dt);
            if (sightVolume != null) sightVolume.weight = Weight;
            if (entryPulse != null)
                entryPulse.weight = Mathf.SmoothStep(0f, 1f, _entryPulseLeft / EntryPulseDuration);
            _entryPulseLeft = Mathf.Max(0f, _entryPulseLeft - dt);

            if (Active) TotalSeconds += dt;
            if (!Frozen)
            {
                if (Active) Awareness += (rise ?? (riseRate * (GhostInView() ? lookAtGhostMultiplier : 1f))) * dt;
                else Awareness -= decayRate * dt;
                Awareness = Mathf.Clamp01(Awareness);
                CheckFull();
            }

            // 소리: 켜면 드론·속삭임, 게이지가 오르면 심장이 빨라진다.
            if (drone != null) drone.volume = Mathf.MoveTowards(drone.volume, Active ? 0.55f : 0f, dt * 2.5f);
            if (heartbeat != null)
            {
                float target = Awareness > 0.08f ? Mathf.Lerp(0.15f, 0.85f, Awareness) : 0f;
                heartbeat.volume = Mathf.MoveTowards(heartbeat.volume, target, dt * 0.8f);
                heartbeat.pitch = Mathf.Lerp(0.8f, 1.6f, Awareness);
            }
            if (whisper != null && Active)
            {
                _whisperTimer -= dt;
                if (_whisperTimer <= 0f)
                {
                    _whisperTimer = UnityEngine.Random.Range(1.4f, 3.2f);
                    whisper.pitch = UnityEngine.Random.Range(0.85f, 1.1f);
                    whisper.panStereo = UnityEngine.Random.Range(-0.8f, 0.8f);
                    whisper.PlayOneShot(HorrorAudio.Whisper(UnityEngine.Random.Range(1, 5)), Mathf.Lerp(0.25f, 0.7f, Awareness));
                }
            }
        }

        bool GhostInView()
        {
            if (ghost == null || eye == null || !ghost.gameObject.activeInHierarchy) return false;
            var vp = eye.WorldToViewportPoint(ghost.position + Vector3.up * 1.2f);
            return vp.z > 0f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f;
        }

        void Apply(bool on)
        {
            if (revealed != null)
                foreach (var r in revealed) if (r != null) r.enabled = on;
            if (revealedLights != null)
                foreach (var l in revealedLights) if (l != null) l.enabled = on;
        }

        /// <summary>보이는 대상 목록이 바뀐 뒤(인형 봉인 등) 현재 상태로 다시 맞춘다.</summary>
        public void Refresh() => Apply(Active);
    }
}
