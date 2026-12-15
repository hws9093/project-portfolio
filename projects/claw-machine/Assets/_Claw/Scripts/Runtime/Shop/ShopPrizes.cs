using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Claw
{
    /// <summary>Scene bindings for one cabinet. UID order determines the order of restored bodies.</summary>
    public sealed class ShopPrizes : MonoBehaviour
    {
        public ClawMachine machine;
        public Prize[] startingPrizes;
        public Transform[] prizePlaces;
        public Collider exitTrigger;
        public bool hasBakedPile;

        readonly Dictionary<int, Prize> _pieces = new();
        readonly Dictionary<Prize, PrizeState> _display = new();
        bool _startAsleep;
        public IReadOnlyDictionary<Prize, PrizeState> Displayed => _display;
        internal Dictionary<Prize, PrizeState>.Enumerator EnumerateDisplayed() => _display.GetEnumerator();
        public bool AllPrizesSleeping
        {
            get
            {
                foreach (var piece in _pieces.Values)
                    if (!piece.Body.IsSleeping()) return false;
                return true;
            }
        }

        public static int Uid(int machineId, int place) => (machineId + 1) * 100 + place;
        public static PrizeLine LineAt(int place) => (PrizeLine)(place % 3);

        void Awake() => FitGlassColliders();

        /// <summary>Give the display walls depth outside the playing area without scaling the renderers.</summary>
        public void FitGlassColliders()
        {
            FitGlass("GlassLeft", 0, -ClawMachineBuilder.InnerX, -1);
            FitGlass("GlassRight", 0, ClawMachineBuilder.InnerX, 1);
            FitGlass("GlassFront", 2, -ClawMachineBuilder.InnerZ, -1);
            FitGlass("GlassBack", 2, ClawMachineBuilder.InnerZ, 1);
        }

        void FitGlass(string name, int axis, float innerFace, int outward)
        {
            var glass = machine.transform.Find("Glass/" + name);
            var collider = glass.GetComponent<BoxCollider>();
            float meshDepth = glass.localScale[axis];
            float depth = BalanceConfig.CabinetGlassCollisionDepth;
            var size = collider.size;
            var center = collider.center;
            size[axis] = depth / meshDepth;
            center[axis] = (innerFace + outward * depth * 0.5f - glass.localPosition[axis]) / meshDepth;
            collider.size = size;
            collider.center = center;
        }

        public bool CanRestore(MachineState cabinet) => cabinet.prizes.All(saved =>
            saved.slotId >= 0 && saved.slotId < startingPrizes.Length &&
            saved.uid == Uid(cabinet.id, saved.slotId) &&
            saved.defId == startingPrizes[saved.slotId].definitionIndex &&
            IsFinite(saved.localPos.x) && IsFinite(saved.localPos.y) && IsFinite(saved.localPos.z) &&
            IsFinite(saved.localRot.x) && IsFinite(saved.localRot.y) &&
            IsFinite(saved.localRot.z) && IsFinite(saved.localRot.w)) &&
            cabinet.prizes.Select(saved => saved.uid).Distinct().Count() == cabinet.prizes.Count;

        static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        public void Bind(MachineState cabinet, bool restore)
        {
            _pieces.Clear();
            _display.Clear();
            if (!restore)
            {
                for (int i = 0; i < startingPrizes.Length; i++)
                {
                    cabinet.prizes.Add(new PrizeState
                    {
                        uid = Uid(cabinet.id, i), defId = startingPrizes[i].definitionIndex, slotId = i,
                        line = LineAt(i)
                    });
                }
            }

            _startAsleep = hasBakedPile && (!restore || (cabinet.prizes.Count == startingPrizes.Length &&
                cabinet.prizes.All(saved => IsBakedPose(saved))));
            foreach (var piece in startingPrizes) piece.gameObject.SetActive(false);
            foreach (var saved in cabinet.prizes.OrderBy(saved => saved.uid))
            {
                var piece = startingPrizes[saved.slotId];
                piece.gameObject.SetActive(true);
                _pieces.Add(saved.uid, piece);
                _display.Add(piece, saved);
                if (restore) Place(piece, WorldPosition(saved), machine.transform.rotation * Rotation(saved));
                else if (!hasBakedPile) ReleaseBody(piece.Body);
            }
        }

        bool IsBakedPose(PrizeState saved)
        {
            var spot = prizePlaces[saved.slotId];
            return (WorldPosition(saved) - spot.position).sqrMagnitude <= 0.0001f * 0.0001f &&
                Quaternion.Angle(machine.transform.rotation * Rotation(saved), spot.rotation) < 0.05f;
        }

        public void BeginStabilization()
        {
            exitTrigger.enabled = false;
        }

        public void EndStabilization() => exitTrigger.enabled = true;

        public void ReleaseBodies()
        {
            foreach (var pair in _pieces.OrderBy(pair => pair.Key))
                ReleaseBody(pair.Value.Body);
        }

        public void SleepBakedBodies()
        {
            if (!_startAsleep) return;
            foreach (var piece in startingPrizes) piece.Body.Sleep();
        }

        public (int recovered, float maxDrift) CheckPositions(bool compare)
        {
            int recovered = 0;
            float maxDrift = 0;
            foreach (var pair in _display.OrderBy(pair => pair.Value.uid))
            {
                var piece = pair.Key;
                var saved = pair.Value;
                var local = machine.transform.InverseTransformPoint(piece.Body.position);
                if (Mathf.Abs(local.x) > ClawMachineBuilder.InnerX || Mathf.Abs(local.z) > ClawMachineBuilder.InnerZ ||
                    local.y < ClawMachineBuilder.FloorY - BalanceConfig.PrizePositionTolerance ||
                    local.y > ClawMachineBuilder.GlassTopY)
                {
                    var place = prizePlaces[saved.slotId];
                    Place(piece, place.position + BalanceConfig.PrizeRescueHeight * Vector3.up, place.rotation);
                    ReleaseBody(piece.Body);
                    recovered++;
                    Debug.LogWarning($"[ShopPrizes] 상품 {saved.uid} 안전 복구");
                    continue;
                }
                if (!compare) continue;
                float drift = Vector3.Distance(piece.Body.position, WorldPosition(saved));
                maxDrift = Mathf.Max(maxDrift, drift);
                if (drift > BalanceConfig.PrizePositionTolerance)
                    Debug.LogWarning($"[ShopPrizes] 상품 {saved.uid} 복원 이동 {drift:F4}m");
            }
            return (recovered, maxDrift);
        }

        public void Capture()
        {
            foreach (var pair in _display.OrderBy(pair => pair.Value.uid))
            {
                var body = pair.Key.Body;
                var position = machine.transform.InverseTransformPoint(body.position);
                var rotation = Quaternion.Inverse(machine.transform.rotation) * body.rotation;
                pair.Value.localPos = new SavedPosition { x = position.x, y = position.y, z = position.z };
                pair.Value.localRot = new SavedRotation { x = rotation.x, y = rotation.y, z = rotation.z, w = rotation.w };
            }
        }

        public PrizeState Remove(Prize prize, bool hide = true)
        {
            if (!_display.TryGetValue(prize, out var saved)) return null;
            _display.Remove(prize);
            _pieces.Remove(saved.uid);
            if (hide) prize.gameObject.SetActive(false);
            return saved;
        }

        Vector3 WorldPosition(PrizeState saved) =>
            machine.transform.TransformPoint(new Vector3(saved.localPos.x, saved.localPos.y, saved.localPos.z));
        static Quaternion Rotation(PrizeState saved) =>
            new Quaternion(saved.localRot.x, saved.localRot.y, saved.localRot.z, saved.localRot.w).normalized;

        static void ReleaseBody(Rigidbody body)
        {
            body.isKinematic = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        static void Place(Prize piece, Vector3 pos, Quaternion rot)
        {
            var body = piece.Body;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
            }
            body.position = pos;
            body.rotation = rot;
            piece.transform.SetPositionAndRotation(pos, rot);
        }

        public static IEnumerator WaitForPhysics()
        {
            int steps = Mathf.CeilToInt(BalanceConfig.PrizeSettleSeconds / Time.fixedDeltaTime);
            for (int step = 0; step < steps; step++) yield return new WaitForFixedUpdate();
        }
    }
}
