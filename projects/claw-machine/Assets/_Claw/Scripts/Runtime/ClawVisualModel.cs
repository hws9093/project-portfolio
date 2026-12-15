using System;
using System.Collections.Generic;
using UnityEngine;

namespace Claw
{
    /// <summary>Copies a model's meshes and rig into a Visual hierarchy without importing its behavior.</summary>
    public sealed class ClawVisualModel
    {
        readonly GameObject prefab;
        readonly Func<Material, Material> resolveMaterial;
        readonly float yaw;

        public event Action<Transform> Mounted;

        public ClawVisualModel(GameObject prefab, Func<Material, Material> resolveMaterial, float yaw = 0)
        {
            this.prefab = prefab;
            this.resolveMaterial = resolveMaterial;
            this.yaw = yaw;
        }

        public bool Mount(Transform visual, Bounds target, bool uniform = false)
        {
            if (!prefab.activeSelf) return false;
            var transforms = new Dictionary<Transform, Transform>();
            var model = CopyTransforms(prefab.transform, visual, transforms);
            model.localRotation = Quaternion.Euler(0, yaw, 0) * model.localRotation;
            var lowerLods = new HashSet<Renderer>();
            foreach (var group in prefab.GetComponentsInChildren<LODGroup>())
            {
                var lods = group.GetLODs();
                for (int i = 1; i < lods.Length; i++)
                    foreach (var renderer in lods[i].renderers)
                        if (Array.IndexOf(lods[0].renderers, renderer) < 0)
                            lowerLods.Add(renderer);
            }

            var bounds = new Bounds();
            bool hasBounds = false;
            foreach (var source in prefab.GetComponentsInChildren<Renderer>())
            {
                if (!source.enabled || lowerLods.Contains(source)) continue;
                var materials = source.sharedMaterials;
                var renderer = CopyMesh(source, transforms);
                if (renderer == null) continue;
                if (materials.Length == 0)
                {
                    Debug.LogWarning($"[ClawVisualModel] {prefab.name}/{source.name} has no material; using the default visual.");
                    UnityEngine.Object.DestroyImmediate(model.gameObject);
                    return false;
                }
                for (int i = 0; i < materials.Length; i++)
                {
                    materials[i] = resolveMaterial(materials[i]);
                    if (materials[i] == null)
                    {
                        UnityEngine.Object.DestroyImmediate(model.gameObject);
                        return false;
                    }
                }
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = source.shadowCastingMode;
                renderer.receiveShadows = source.receiveShadows;

                var matrix = visual.worldToLocalMatrix * renderer.localToWorldMatrix;
                var local = renderer.localBounds;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    var point = matrix.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, new Vector3(x, y, z)));
                    if (hasBounds) bounds.Encapsulate(point);
                    else { bounds = new Bounds(point, Vector3.zero); hasBounds = true; }
                }
            }

            if (!hasBounds || bounds.size.sqrMagnitude <= 0.00000001f || (uniform && bounds.size.y <= 0.0001f))
            {
                Debug.LogWarning($"[ClawVisualModel] {prefab.name} has no usable mesh bounds; using the default visual.");
                UnityEngine.Object.DestroyImmediate(model.gameObject);
                return false;
            }

            float FitAxis(float source, float size) => source > 0.0001f ? size / source : 1f;
            float heightScale = FitAxis(bounds.size.y, target.size.y);
            var scale = uniform ? Vector3.one * heightScale : new Vector3(
                FitAxis(bounds.size.x, target.size.x), heightScale, FitAxis(bounds.size.z, target.size.z));
            // Scale in the parent's axes, after the model's authored rotation.
            var fit = Shapes.Empty(visual, "Model", target.center - Vector3.Scale(bounds.center, scale)).transform;
            fit.localScale = scale;
            model.SetParent(fit, false);
            Mounted?.Invoke(fit);
            return true;
        }

        public static bool Replace(ClawVisualModel model, Transform owner, Bounds target, params GameObject[] fallback)
        {
            if (model == null) return false;
            var visual = Shapes.Empty(owner, "Visual", Vector3.zero);
            if (!model.Mount(visual.transform, target))
            {
                UnityEngine.Object.DestroyImmediate(visual);
                return false;
            }
            foreach (var part in fallback)
                foreach (var renderer in part.GetComponentsInChildren<Renderer>())
                    renderer.enabled = false;
            Debug.Log($"[ClawVisualModel] {owner.name}: {model.prefab.name}");
            return true;
        }

        static Transform CopyTransforms(Transform source, Transform parent, Dictionary<Transform, Transform> transforms)
        {
            var copy = Shapes.Empty(parent, source.name, source.localPosition).transform;
            copy.localRotation = source.localRotation;
            copy.localScale = source.localScale;
            copy.gameObject.SetActive(source.gameObject.activeSelf);
            transforms.Add(source, copy);
            foreach (Transform child in source)
                CopyTransforms(child, copy, transforms);
            return copy;
        }

        static Renderer CopyMesh(Renderer source, Dictionary<Transform, Transform> transforms)
        {
            var destination = transforms[source.transform].gameObject;
            if (source is MeshRenderer && source.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
            {
                destination.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                return destination.AddComponent<MeshRenderer>();
            }
            if (source is SkinnedMeshRenderer skin && skin.sharedMesh != null)
            {
                var bones = skin.bones;
                for (int i = 0; i < bones.Length; i++)
                    if (bones[i] != null && !transforms.TryGetValue(bones[i], out bones[i]))
                        return null;
                var copy = destination.AddComponent<SkinnedMeshRenderer>();
                copy.sharedMesh = skin.sharedMesh;
                copy.bones = bones;
                if (skin.rootBone != null && transforms.TryGetValue(skin.rootBone, out var rootBone))
                    copy.rootBone = rootBone;
                copy.localBounds = skin.localBounds;
                for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++)
                    copy.SetBlendShapeWeight(i, skin.GetBlendShapeWeight(i));
                return copy;
            }
            return null;
        }
    }
}
