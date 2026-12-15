using UnityEngine;

namespace Claw
{
    /// <summary>
    /// 인형. 루트에 Rigidbody, 자식 "Colliders"에 물리 모양, 자식 "Visual"에 외형.
    /// 에셋 모델로 바꿀 때는 Visual 아래만 교체하면 된다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Prize : MonoBehaviour
    {
        public ClawTuning tuning;
        public int definitionIndex;
        public bool Won { get; private set; }

        [SerializeField] Vector3 _coreInertiaTensor;
        [SerializeField] Quaternion _coreInertiaRotation = Quaternion.identity;
        [SerializeField] float _coreInertiaMass;
        [SerializeField] bool _shopPilePrize;

        Rigidbody _rb;
        Collider[] _aimColliders;
        PhysicsMaterial _mat;
#if UNITY_EDITOR
        float _nextSync;
#endif
        (float mass, float linearDamping, float angularDamping, Vector3 centerOfMass,
            float staticFriction, float dynamicFriction, float bounciness)? _appliedPhysics;

        internal Collider[] AimColliders => _aimColliders ??= GetComponentsInChildren<Collider>();

        public Rigidbody Body => _rb != null ? _rb : (_rb = GetComponent<Rigidbody>());

        public PrizeDefinition Definition =>
            tuning != null && tuning.prizes != null && definitionIndex >= 0 && definitionIndex < tuning.prizes.Length
                ? tuning.prizes[definitionIndex]
                : null;

        void Awake() => ApplyPhysics();

#if UNITY_EDITOR
        void Update()
        {
            // 에디터에서 Play 중 튜닝 값을 바꾸면 1초 안에 반영.
            float now = Time.unscaledTime;
            if (now < _nextSync) return;
            _nextSync = now + 1f;
            ApplyPhysics(onlyIfChanged: true);
        }
#endif

        public void ApplyPhysics() => ApplyPhysics(onlyIfChanged: false);

        public void ConfigureShopPilePhysics()
        {
            _shopPilePrize = true;
            Body.maxDepenetrationVelocity = BalanceConfig.PrizeMaxDepenetrationSpeed;
            Body.sleepThreshold = BalanceConfig.PrizeSleepThreshold;
            Body.solverIterations = tuning.solverIterations;
            Body.solverVelocityIterations = tuning.solverVelocityIterations;
            foreach (var collider in GetComponentsInChildren<Collider>())
                collider.contactOffset = BalanceConfig.PrizeContactOffset;
        }

        /// <summary>Called at the final prize scale, before the visual shell colliders are added.</summary>
        public void CaptureCoreInertia()
        {
            var body = Body;
            Physics.SyncTransforms();
            body.ResetInertiaTensor();
            _coreInertiaTensor = body.inertiaTensor;
            _coreInertiaRotation = body.inertiaTensorRotation;
            _coreInertiaMass = body.mass;
        }

        void ApplyPhysics(bool onlyIfChanged)
        {
            var def = Definition;
            if (def == null) return;
            var values = (def.mass, def.linearDamping, def.angularDamping,
                centerOfMass: def.centerOfMassOffset * def.size, def.staticFriction, def.dynamicFriction, def.bounciness);
            if (onlyIfChanged && _appliedPhysics.HasValue && _appliedPhysics.Value.Equals(values)) return;

            var rb = Body;
            rb.mass = values.mass;
            rb.linearDamping = values.linearDamping;
            rb.angularDamping = values.angularDamping;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            if (!_shopPilePrize || !rb.isKinematic)
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.centerOfMass = values.centerOfMass;
            if (_coreInertiaMass > 0f)
            {
                // Mass is still editable in the tuning. The original shape and dimensions are fixed per template.
                rb.automaticInertiaTensor = false;
                rb.inertiaTensor = _coreInertiaTensor * (rb.mass / _coreInertiaMass);
                rb.inertiaTensorRotation = _coreInertiaRotation;
            }

            if (_mat == null)
            {
                _mat = new PhysicsMaterial("prize_" + def.displayName);
                foreach (var c in GetComponentsInChildren<Collider>())
                    if (!c.isTrigger) c.sharedMaterial = _mat;
            }
            _mat.staticFriction = values.staticFriction;
            _mat.dynamicFriction = values.dynamicFriction;
            _mat.bounciness = values.bounciness;
            _mat.frictionCombine = PhysicsMaterialCombine.Average;
            _mat.bounceCombine = PhysicsMaterialCombine.Maximum;
            _appliedPhysics = values;
        }

        /// <summary>출구로 떨어졌을 때 한 번만 true.</summary>
        public bool MarkWon()
        {
            if (Won) return false;
            Won = true;
            return true;
        }
    }
}
