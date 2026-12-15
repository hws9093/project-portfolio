using System;
using System.Collections;
using UnityEngine;

namespace Claw
{
    /// <summary>
    /// 귀신 들린 인형. 집게 물리 상수는 건드리지 않고 인형·집게 Rigidbody에 힘만 더한다.
    /// - 피하기: 집게가 수평으로 가까이 오면 반대쪽으로 짧게 뛴다(판마다 횟수 제한).
    /// - 끌어내리기: 집게가 닿으면 집게 몸체를 아래로 잡아당기고, 들려 올라가는 동안 무거워진다.
    /// - 나를 본다: 가만히 있을 때 얼굴을 플레이어 쪽으로 천천히 돌린다.
    /// </summary>
    [RequireComponent(typeof(Prize))]
    public class PossessedPrize : MonoBehaviour
    {
        public ClawMachine machine;
        [Tooltip("알아챔 게이지(높을수록 더 세게 저항)")]
        public SpiritSight sight;
        [Tooltip("인형이 바라볼 대상(플레이어)")]
        public Transform watcher;
        [Tooltip("봉인되면 보이는 부적")]
        public GameObject talisman;
        [Tooltip("보는 눈에만 보이는 붉은 기운(봉인되면 끈다)")]
        public Renderer[] aura;
        public Light auraLight;

        [Header("피하기")]
        public bool canDodge = true;
        [Tooltip("집게와 인형의 수평 거리가 이 안이면 피한다(m)")]
        public float dodgeRadius = BalanceConfig.GhostDodgeRadius;
        [Tooltip("뛰는 수평 속도(m/s)")] public float hopSpeed = BalanceConfig.MaidenHopSpeed;
        [Tooltip("뛰는 위쪽 속도(m/s)")] public float hopUp = BalanceConfig.MaidenHopUp;
        public float dodgeCooldown = BalanceConfig.MaidenDodgeCooldown;
        [Tooltip("판마다 기본 피하기 횟수(알아챔이 절반을 넘으면 +1)")]
        public int dodgesPerRound = BalanceConfig.MaidenDodges;

        [Header("끌어내리기")]
        public bool canPull = true;
        [Tooltip("집게 몸체를 아래로 당기는 가속도(m/s²)")] public float pullAcceleration = BalanceConfig.MaidenPullAcceleration;
        public float pullDuration = BalanceConfig.MaidenPullDuration;
        [Tooltip("들려 올라갈 때 더해지는 무게(자기 무게 배수, 알아챔 0→1)")]
        public Vector2 heavyFactor = new Vector2(BalanceConfig.MaidenHeavyMin, BalanceConfig.MaidenHeavyMax);

        [Header("나를 본다")]
        public float faceTorque = BalanceConfig.GhostFaceTorque;

        public Prize Prize { get; private set; }
        public bool IsSealed { get; private set; }
        public int DodgeCount { get; private set; }
        public int PullCount { get; private set; }
        public bool Pulling { get; private set; }
        /// <summary>마지막으로 피할 때 집게와의 수평 거리(m).</summary>
        public float LastDodgeStartDistance { get; private set; }

        public event Action Dodged;
        public event Action PulledDown;
        public event Action Sealed;

        int _dodgesThisRound, _pullsThisRound;
        float _nextDodge;
        Rigidbody _clawBody;
        bool _heavyIndependent;
        float _bonusAwareness = BalanceConfig.MaidenBonusDodgeAwareness;
        float _pullDurationMultiplier = BalanceConfig.MaidenPullDurationMultiplier;
        int _pullLimit = BalanceConfig.MaidenPulls;
        float _strength = 1f;

        void Awake() => Prize = GetComponent<Prize>();

        void Start()
        {
            if (machine != null)
            {
                _clawBody = machine.clawBody;
                machine.StateChanged += ResetRound;
            }
            if (talisman != null) talisman.SetActive(false);
        }

        void OnDestroy()
        {
            if (machine != null) machine.StateChanged -= ResetRound;
        }

        void ResetRound(ClawState previous, ClawState next)
        {
            if (next == ClawState.Moving) { _dodgesThisRound = 0; _pullsThisRound = 0; }
        }

        public void Configure(GhostData definition, int strength)
        {
            canDodge = canPull = _heavyIndependent = false;
            faceTorque = 0f;
            _strength = NightRules.ResistanceMultiplier(strength);
            foreach (var resistance in definition.resistances)
            {
                switch (resistance.kind)
                {
                    case ResistanceKind.Dodge:
                        canDodge = true;
                        dodgeRadius = resistance.radius;
                        hopSpeed = resistance.force;
                        hopUp = resistance.upwardSpeed;
                        dodgeCooldown = resistance.cooldown;
                        dodgesPerRound = resistance.usesPerRound;
                        _bonusAwareness = resistance.bonusUseAwareness;
                        break;
                    case ResistanceKind.Pull:
                        canPull = true;
                        pullAcceleration = resistance.force;
                        pullDuration = resistance.duration;
                        _pullDurationMultiplier = resistance.durationMultiplier;
                        _pullLimit = resistance.usesPerRound;
                        break;
                    case ResistanceKind.Heavy:
                        _heavyIndependent = true;
                        heavyFactor = new Vector2(resistance.force, resistance.maxForce);
                        break;
                    case ResistanceKind.TurnFace:
                        faceTorque = resistance.force;
                        break;
                }
            }
        }

        float Threat => sight != null ? sight.Awareness : 0f;

        /// <summary>집게와 인형의 수평 거리(기계 로컬 XZ, m).</summary>
        public float HorizontalDistanceToClaw
        {
            get
            {
                if (machine == null || machine.clawBody == null) return float.MaxValue;
                var a = machine.transform.InverseTransformPoint(machine.clawBody.worldCenterOfMass);
                var b = machine.transform.InverseTransformPoint(Prize.Body.worldCenterOfMass);
                return new Vector2(a.x - b.x, a.z - b.z).magnitude;
            }
        }

        bool Held
        {
            get
            {
                if (machine == null) return false;
                var local = machine.transform.InverseTransformPoint(Prize.Body.worldCenterOfMass);
                return local.y > ClawMachineBuilder.FloorY + 0.18f;
            }
        }

        void FixedUpdate()
        {
            if (IsSealed || machine == null || Prize.Won) return;
            var state = machine.State;
            var rb = Prize.Body;

            // 피하기
            bool canHopNow = canDodge && (state == ClawState.Moving || state == ClawState.Descending) && !Held &&
                             Time.time >= _nextDodge && _dodgesThisRound < dodgesPerRound + (Threat > _bonusAwareness ? 1 : 0);
            if (canHopNow)
            {
                float d = HorizontalDistanceToClaw;
                // 하강 중에는 집게가 어느 정도 내려왔을 때(줄이 반 넘게 풀렸을 때) 피한다.
                bool low = state == ClawState.Moving ||
                           Mathf.InverseLerp(machine.tuning.restRopeLength, machine.tuning.maxRopeLength, machine.RopeLength) > 0.35f;
                if (d < dodgeRadius && low && Grounded(rb))
                {
                    LastDodgeStartDistance = d;
                    HopAwayFromClaw();
                }
            }

            // 들려 올라가는 동안 무거워진다(알아챔이 높을수록).
            if ((canPull || _heavyIndependent) && Held && (state == ClawState.Ascending || state == ClawState.MovingToExit))
            {
                float k = Mathf.Lerp(heavyFactor.x, heavyFactor.y, Threat);
                rb.AddForce(Physics.gravity * (k * _strength), ForceMode.Acceleration);
            }

            // 가만히 있을 때 플레이어 쪽으로 얼굴을 돌린다.
            if (watcher != null && faceTorque != 0f && !Held && rb.linearVelocity.sqrMagnitude < 0.01f && state != ClawState.Grabbing)
            {
                var to = watcher.position - rb.position;
                to.y = 0f;
                var fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                if (to.sqrMagnitude > 0.01f && fwd.sqrMagnitude > 0.01f)
                {
                    float err = Vector3.SignedAngle(fwd, to, Vector3.up);
                    rb.AddTorque(Vector3.up * Mathf.Clamp(err / 90f, -1f, 1f) * (faceTorque * _strength), ForceMode.VelocityChange);
                }
            }
        }

        static bool Grounded(Rigidbody rb) => Mathf.Abs(rb.linearVelocity.y) < 0.15f;

        /// <summary>집게 반대쪽으로 짧게 뛴다. 벽·출구 구멍은 피한다.</summary>
        public void HopAwayFromClaw()
        {
            if (machine == null) return;
            var m = machine.transform;
            var claw = m.InverseTransformPoint(machine.clawBody != null ? machine.clawBody.worldCenterOfMass : m.position);
            var self = m.InverseTransformPoint(Prize.Body.worldCenterOfMass);
            var away = new Vector2(self.x - claw.x, self.z - claw.z);
            if (away.sqrMagnitude < 1e-6f) away = UnityEngine.Random.insideUnitCircle;
            Hop(m.TransformDirection(new Vector3(away.x, 0f, away.y)));
        }

        /// <summary>주어진 방향 근처로 뛴다(안전한 방향으로 조금 꺾는다).</summary>
        public void Hop(Vector3 worldDirection)
        {
            var m = machine.transform;
            var self = m.InverseTransformPoint(Prize.Body.worldCenterOfMass);
            var want = m.InverseTransformDirection(worldDirection);
            var wanted = new Vector2(want.x, want.z).normalized;
            Vector2 best = wanted;
            float bestScore = float.MinValue;
            const float travel = 0.2f, margin = 0.09f;
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var land = new Vector2(self.x, self.z) + dir * travel;
                float score = Vector2.Dot(dir, wanted);
                if (Mathf.Abs(land.x) > ClawMachineBuilder.InnerX - margin) score -= 3f;
                if (Mathf.Abs(land.y) > ClawMachineBuilder.InnerZ - margin) score -= 3f;
                var hole = ClawMachineBuilder.ExitCenter;
                if (Vector2.Distance(land, hole) < ClawMachineBuilder.HoleSize * 0.5f + 0.12f) score -= 4f;
                if (score > bestScore) { bestScore = score; best = dir; }
            }
            var rb = Prize.Body;
            rb.WakeUp();
            var v = (m.TransformDirection(new Vector3(best.x, 0f, best.y)) * hopSpeed + Vector3.up * hopUp) * _strength;
            rb.AddForce(v - rb.linearVelocity, ForceMode.VelocityChange);
            rb.AddTorque(UnityEngine.Random.insideUnitSphere * 2f, ForceMode.VelocityChange);
            _dodgesThisRound++;
            DodgeCount++;
            _nextDodge = Time.time + dodgeCooldown;
            Dodged?.Invoke();
        }

        void OnCollisionEnter(Collision c) => TryPull(c);
        void OnCollisionStay(Collision c) => TryPull(c);

        void TryPull(Collision c)
        {
            if (!canPull || IsSealed || Pulling || machine == null || c.rigidbody == null) return;
            var s = machine.State;
            if (s != ClawState.Descending && s != ClawState.Grabbing && s != ClawState.Ascending) return;
            if (_pullsThisRound >= _pullLimit) return;
            if (!IsClawPart(c.rigidbody)) return;
            StartCoroutine(Pull());
        }

        bool IsClawPart(Rigidbody rb)
        {
            if (rb == machine.clawBody) return true;
            if (machine.fingers != null)
                foreach (var f in machine.fingers)
                    if (f != null && f.GetComponent<Rigidbody>() == rb) return true;
            return false;
        }

        /// <summary>집게를 붙잡아 아래로 끌어내린다.</summary>
        public void ForcePull()
        {
            if (!Pulling) StartCoroutine(Pull());
        }

        IEnumerator Pull()
        {
            Pulling = true;
            _pullsThisRound++;
            PullCount++;
            PulledDown?.Invoke();
            float end = Time.time + pullDuration * Mathf.Lerp(1f, _pullDurationMultiplier, Threat);
            while (Time.time < end && machine != null && _clawBody != null)
            {
                _clawBody.AddForce(Vector3.down * (pullAcceleration * _strength), ForceMode.Acceleration);
                yield return new WaitForFixedUpdate();
            }
            Pulling = false;
        }

        /// <summary>출구로 떨어지면 부적으로 봉인한다.</summary>
        public void Seal()
        {
            if (IsSealed) return;
            IsSealed = true;
            canDodge = canPull = false;
            if (talisman != null) talisman.SetActive(true);
            if (aura != null) foreach (var r in aura) if (r != null) r.gameObject.SetActive(false);
            if (auraLight != null) auraLight.gameObject.SetActive(false);
            Sealed?.Invoke();
        }
    }
}
