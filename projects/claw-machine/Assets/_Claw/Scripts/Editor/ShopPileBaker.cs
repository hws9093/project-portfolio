using System;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Claw.EditorTools
{
    /// <summary>Computes Shop display poses from temporary physics copies in the Editor.</summary>
    static class ShopPileBaker
    {
        const int Attempts = 5;
        const float DropGap = 0.026f;
        const float BakeSkin = BalanceConfig.PrizePlacementClearance * 0.5f;
        const float SkinPenetrationTolerance = 0.0001f;

        public static void Bake(ShopPrizes cabinet, ClawTuning tuning, int id)
        {
            var source = cabinet.machine.transform;
            var scratch = EditorSceneManager.NewPreviewScene();
            if (!scratch.IsValid()) throw new InvalidOperationException("상품 더미의 미리보기 씬을 만들 수 없습니다.");
            GameObject binObject = null;
            try
            {
                var physics = scratch.GetPhysicsScene();
                if (!physics.IsValid() || physics.Equals(Physics.defaultPhysicsScene))
                    throw new InvalidOperationException("상품 더미의 미리보기 씬에 독립된 3D 물리 씬이 없습니다.");

                binObject = new GameObject("Bake cabinet");
                SceneManager.MoveGameObjectToScene(binObject, scratch);
                var bin = binObject.transform;
                float scale = source.lossyScale.x;
                bin.localScale = Vector3.one * scale;
                foreach (string group in new[] { "Glass", "PlayFloor" })
                foreach (var original in source.Find(group).GetComponentsInChildren<BoxCollider>())
                    if (!original.isTrigger) CopyWall(original, source, bin);

                string failure = "";
                for (int attempt = 0; attempt < Attempts; attempt++)
                {
                    var rack = CreatePreviewChild("Bake prizes", bin);
                    try
                    {
                        int seed = 14087 + id * 271 + attempt * 997;
                        if (TryBake(cabinet, rack, physics, tuning.fixedTimestep, seed, out failure))
                            return;
                        Debug.LogWarning($"[ShopPile] {source.name} seed={seed}, rebake: {failure}");
                    }
                    finally
                    {
                        Object.DestroyImmediate(rack.gameObject);
                    }
                }
                throw new InvalidOperationException($"{source.name}: 진열 더미를 굽지 못했습니다. {failure}");
            }
            finally
            {
                // Also remove the temporary root if moving it to the preview failed.
                if (binObject != null) Object.DestroyImmediate(binObject);
                EditorSceneManager.ClosePreviewScene(scratch);
            }
        }

        static bool TryBake(ShopPrizes cabinet, Transform rack, PhysicsScene physics, float step, int seed, out string failure)
        {
            var random = new System.Random(seed);
            float scale = rack.lossyScale.x;
            var bodies = new Rigidbody[cabinet.startingPrizes.Length];
            var colliders = new Collider[bodies.Length][];
            var occupied = new Bounds[bodies.Length];
            int stacked = 0;
            for (int i = 0; i < bodies.Length; i++)
            {
                var copy = Object.Instantiate(cabinet.startingPrizes[i].gameObject, rack, false);
                copy.SetActive(true);
                var body = bodies[i] = copy.GetComponent<Rigidbody>();
                body.interpolation = RigidbodyInterpolation.None;
                colliders[i] = copy.GetComponentsInChildren<Collider>();
                foreach (var collider in colliders[i])
                {
                    // Reserve space for the visual shell without enabling prize/prize shell contacts in the Player.
                    collider.gameObject.layer = 0;
                    AdjustSkin(collider, BakeSkin);
                }

                var rotation = Quaternion.Euler(Range(random, -70, 70), Range(random, 0, 360), Range(random, -70, 70));
                body.transform.SetPositionAndRotation(Vector3.up * 2f, rotation);
                body.position = body.transform.position;
                body.rotation = rotation;
                Physics.SyncTransforms();
                var footprint = BoundsOf(colliders[i]);
                footprint.center -= Vector3.up * 2f;
                for (int j = 0; j < i; j++) occupied[j] = BoundsOf(colliders[j]);
                bool upperLayer = i >= bodies.Length * 2 / 3;
                if (!FindDrop(random, footprint, occupied, i, scale, upperLayer, out var position, out float support))
                {
                    failure = $"상품 {i + 1}의 낙하 위치 부족";
                    return false;
                }
                if (support > (ClawMachineBuilder.FloorY + 0.025f) * scale) stacked++;

                body.transform.SetPositionAndRotation(position, rotation);
                body.position = position;
                body.rotation = rotation;
                body.isKinematic = false;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.WakeUp();
                for (int tick = 0; tick < Mathf.CeilToInt(0.48f / step); tick++) physics.Simulate(step);
            }

            // Natural sleep must hold for a full half-second before capturing the pile.
            int stable = 0;
            int required = Mathf.CeilToInt(0.5f / step);
            for (int tick = 0; tick < Mathf.CeilToInt(16f / step) && stable < required; tick++)
            {
                physics.Simulate(step);
                stable = bodies.All(body => body.IsSleeping()) ? stable + 1 : 0;
            }
            if (stable < required || stacked < bodies.Length / 5)
            {
                failure = $"sleep={bodies.Count(body => body.IsSleeping())}/{bodies.Length}, upper drops={stacked}";
                return false;
            }

            foreach (var body in bodies)
            {
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
            }
            foreach (var collider in colliders.SelectMany(parts => parts)) AdjustSkin(collider, -BakeSkin);
            Physics.SyncTransforms();
            var highest = 0f;
            int upperSettled = 0;
            for (int i = 0; i < bodies.Length; i++)
            {
                var bounds = BoundsOf(colliders[i]);
                occupied[i] = bounds;
                highest = Mathf.Max(highest, bounds.max.y / scale);
                if (bounds.min.y / scale > ClawMachineBuilder.FloorY + 0.025f) upperSettled++;
                if (!WithinBin(bounds, scale))
                {
                    failure = $"상품 {i + 1} 경계·출구 침범 (min={bounds.min / scale:F3}, max={bounds.max / scale:F3})";
                    return false;
                }
                for (int j = 0; j < i; j++)
                {
                    if (!bounds.Intersects(occupied[j]) || !Intersects(colliders[i], colliders[j])) continue;
                    failure = $"상품 {i + 1}/{j + 1} 콜라이더 겹침";
                    return false;
                }
            }
            if (upperSettled < bodies.Length / 10)
            {
                failure = $"바닥보다 위에서 멈춘 상품이 부족합니다 ({upperSettled}/{bodies.Length})";
                return false;
            }

            for (int i = 0; i < bodies.Length; i++)
            {
                var place = cabinet.prizePlaces[i];
                var target = cabinet.startingPrizes[i];
                place.SetLocalPositionAndRotation(bodies[i].position / scale, bodies[i].rotation);
                target.transform.SetLocalPositionAndRotation(place.localPosition, place.localRotation);
                target.Body.position = place.position;
                target.Body.rotation = place.rotation;
            }
            cabinet.hasBakedPile = true;
            Debug.Log($"[ShopPile] {cabinet.name}; seed={seed}; sleep={bodies.Length}/{bodies.Length}; " +
                $"overlap=0; upper drops={stacked}; upper settled={upperSettled}; " +
                $"height={(highest - ClawMachineBuilder.FloorY) * scale:F3}m; " +
                $"glass clearance={(ClawMachineBuilder.GlassTopY - highest) * scale:F3}m");
            failure = "";
            return true;
        }

        static bool FindDrop(System.Random random, Bounds footprint, Bounds[] occupied, int count, float scale, bool upperLayer,
            out Vector3 position, out float support)
        {
            const float floor = ClawMachineBuilder.FloorY;
            position = default;
            support = 0f;
            float best = float.PositiveInfinity;
            for (int i = 0; i < 70; i++)
            {
                float x = Range(random, -0.33f, 0.33f), z = Range(random, -0.28f, 0.29f);
                var offset = new Vector3(x * scale, 0f, z * scale);
                var area = new Bounds(footprint.center + offset, footprint.size);
                if (!FitsShelf(area, scale, 0.018f)) continue;
                float y = floor * scale;
                for (int j = 0; j < count; j++)
                {
                    var other = occupied[j];
                    if (area.min.x <= other.max.x && area.max.x >= other.min.x &&
                        area.min.z <= other.max.z && area.max.z >= other.min.z)
                        y = Mathf.Max(y, other.max.y);
                }

                float supportHeight = y / scale - floor;
                if (supportHeight + footprint.size.y / scale > BalanceConfig.PrizePileMaxHeight + 0.03f) continue;
                // The last third can land on an existing layer. Keep those drops low and away from the chute.
                float score = supportHeight + 0.2f * (x * x + z * z) + (x < -0.13f && z < -0.08f ? 0.15f : 0f);
                if (upperLayer && supportHeight < 0.025f) score += 0.32f;
                if (score >= best) continue;
                best = score;
                support = y;
                position = offset + Vector3.up * (y - footprint.min.y + DropGap * scale);
            }
            return !float.IsPositiveInfinity(best);
        }

        static bool FitsShelf(Bounds bounds, float scale, float clearance) =>
            bounds.min.x >= (-ClawMachineBuilder.InnerX + clearance) * scale &&
            bounds.max.x <= (ClawMachineBuilder.InnerX - clearance) * scale &&
            bounds.min.z >= (-ClawMachineBuilder.InnerZ + clearance) * scale &&
            bounds.max.z <= (ClawMachineBuilder.InnerZ - clearance) * scale &&
            (bounds.min.x >= (-ClawMachineBuilder.InnerX + ClawMachineBuilder.HoleSize + clearance) * scale ||
             bounds.min.z >= (-ClawMachineBuilder.InnerZ + ClawMachineBuilder.HoleSize + clearance) * scale);

        static bool WithinBin(Bounds bounds, float scale) => FitsShelf(bounds, scale, -0.001f) &&
            bounds.min.y >= (ClawMachineBuilder.FloorY - 0.001f) * scale &&
            bounds.max.y <= (ClawMachineBuilder.FloorY + BalanceConfig.PrizePileMaxHeight) * scale;

        static Bounds BoundsOf(Collider[] parts)
        {
            var bounds = parts[0].bounds;
            for (int i = 1; i < parts.Length; i++) bounds.Encapsulate(parts[i].bounds);
            return bounds;
        }

        static bool Intersects(Collider[] first, Collider[] second)
        {
            foreach (var a in first)
            foreach (var b in second)
            {
                if (!a.bounds.Intersects(b.bounds)) continue;
                if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation,
                    b, b.transform.position, b.transform.rotation, out _, out float depth) && depth > SkinPenetrationTolerance)
                    return true;
            }
            return false;
        }

        static void AdjustSkin(Collider collider, float skin)
        {
            skin /= collider.transform.lossyScale.x;
            switch (collider)
            {
                case BoxCollider box:
                    box.size += Vector3.one * (2f * skin);
                    break;
                case SphereCollider sphere:
                    sphere.radius += skin;
                    break;
                case CapsuleCollider capsule:
                    capsule.radius += skin;
                    capsule.height += 2f * skin;
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported bake collider {collider.GetType()}");
            }
        }

        static void CopyWall(BoxCollider original, Transform source, Transform bin)
        {
            var go = CreatePreviewChild(original.name, bin).gameObject;
            var pose = source.worldToLocalMatrix * original.transform.localToWorldMatrix;
            go.transform.SetLocalPositionAndRotation(pose.MultiplyPoint3x4(Vector3.zero), pose.rotation);
            go.transform.localScale = pose.lossyScale;
            go.layer = original.gameObject.layer;
            var copy = go.AddComponent<BoxCollider>();
            copy.center = original.center;
            copy.size = original.size;
            copy.contactOffset = original.contactOffset;
            copy.sharedMaterial = original.sharedMaterial;
            copy.includeLayers = original.includeLayers;
            copy.excludeLayers = original.excludeLayers;
            copy.layerOverridePriority = original.layerOverridePriority;
        }

        static Transform CreatePreviewChild(string name, Transform parent)
        {
            var child = new GameObject(name);
            try
            {
                SceneManager.MoveGameObjectToScene(child, parent.gameObject.scene);
                child.transform.SetParent(parent, false);
                return child.transform;
            }
            catch
            {
                Object.DestroyImmediate(child);
                throw;
            }
        }

        static float Range(System.Random random, float min, float max) => min + (max - min) * (float)random.NextDouble();
    }
}
