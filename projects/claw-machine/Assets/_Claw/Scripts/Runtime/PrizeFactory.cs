using UnityEngine;

namespace Claw
{
    /// <summary>인형 5종 임시 모델 생성. 물리 모양(Colliders)과 외형(Visual)을 분리한다.</summary>
    public static class PrizeFactory
    {
        public static Prize Create(ClawTuning tuning, int index, Transform parent, Vector3 worldPos, Quaternion worldRot,
            ClawVisualModel model = null, bool shop = false)
        {
            var def = tuning.prizes[index];
            var root = new GameObject($"Prize_{index}_{def.shape}");
            root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(worldPos, worldRot);
            root.layer = parent != null ? parent.gameObject.layer : 0;

            var cols = new GameObject("Colliders").transform;
            cols.SetParent(root.transform, false);
            var vis = new GameObject("Visual").transform;
            vis.SetParent(root.transform, false);

            float s = def.size;
            var main = ClawMaterials.Lit(def.color, 0.2f);
            var dark = ClawMaterials.Lit(new Color(0.08f, 0.08f, 0.1f), 0.6f);
            var white = ClawMaterials.Lit(new Color(0.97f, 0.96f, 0.93f), 0.25f);
            var orange = ClawMaterials.Lit(new Color(1f, 0.55f, 0.15f), 0.3f);
            var pink = ClawMaterials.Lit(new Color(1f, 0.6f, 0.7f), 0.3f);

            switch (def.shape)
            {
                case PrizeShape.Bear:
                    Sphere(cols, Vector3.zero, 0.6f * s);
                    Sphere(cols, new Vector3(0, 0.95f * s, 0), 0.5f * s);
                    Shapes.Visual(PrimitiveType.Sphere, vis, Vector3.zero, Vector3.one * 1.2f * s, main, "Body");
                    Shapes.Visual(PrimitiveType.Sphere, vis, new Vector3(0, 0.95f * s, 0), Vector3.one * 1.0f * s, main, "Head");
                    Shapes.Visual(PrimitiveType.Sphere, vis, new Vector3(-0.36f * s, 1.35f * s, 0), Vector3.one * 0.35f * s, main, "EarL");
                    Shapes.Visual(PrimitiveType.Sphere, vis, new Vector3(0.36f * s, 1.35f * s, 0), Vector3.one * 0.35f * s, main, "EarR");
                    Shapes.Visual(PrimitiveType.Sphere, vis, new Vector3(0, 0.85f * s, 0.42f * s), new Vector3(0.4f, 0.3f, 0.3f) * s, white, "Snout");
                    Eyes(vis, 1.05f * s, 0.42f * s, 0.17f * s, 0.1f * s, dark);
                    break;

                case PrizeShape.Bunny:
                    Capsule(cols, Vector3.zero, 0.4f * s, 1.1f * s);
                    Capsule(cols, new Vector3(-0.2f * s, -0.85f * s, 0), 0.14f * s, 0.9f * s);
                    Capsule(cols, new Vector3(0.2f * s, -0.85f * s, 0), 0.14f * s, 0.9f * s);
                    Capsule(cols, new Vector3(-0.17f * s, 0.95f * s, 0), 0.11f * s, 0.9f * s);
                    Capsule(cols, new Vector3(0.17f * s, 0.95f * s, 0), 0.11f * s, 0.9f * s);
                    CapsuleVis(vis, Vector3.zero, 0.4f * s, 1.1f * s, main, "Body");
                    CapsuleVis(vis, new Vector3(-0.2f * s, -0.85f * s, 0), 0.14f * s, 0.9f * s, main, "LegL");
                    CapsuleVis(vis, new Vector3(0.2f * s, -0.85f * s, 0), 0.14f * s, 0.9f * s, main, "LegR");
                    CapsuleVis(vis, new Vector3(-0.17f * s, 0.95f * s, 0), 0.11f * s, 0.9f * s, main, "EarL");
                    CapsuleVis(vis, new Vector3(0.17f * s, 0.95f * s, 0), 0.11f * s, 0.9f * s, main, "EarR");
                    Shapes.Visual(PrimitiveType.Sphere, vis, new Vector3(0, 0.15f * s, 0.37f * s), Vector3.one * 0.12f * s, pink, "Nose");
                    Eyes(vis, 0.3f * s, 0.33f * s, 0.15f * s, 0.09f * s, dark);
                    break;

                case PrizeShape.Penguin:
                    Capsule(cols, Vector3.zero, 0.5f * s, 1.4f * s);
                    CapsuleVis(vis, Vector3.zero, 0.5f * s, 1.4f * s, main, "Body");
                    Shapes.Visual(PrimitiveType.Sphere, vis, new Vector3(0, -0.1f * s, 0.22f * s), new Vector3(0.75f, 1.0f, 0.6f) * s, white, "Belly");
                    Shapes.Visual(PrimitiveType.Sphere, vis, new Vector3(0, 0.3f * s, 0.5f * s), new Vector3(0.2f, 0.12f, 0.2f) * s, orange, "Beak");
                    Eyes(vis, 0.45f * s, 0.43f * s, 0.16f * s, 0.09f * s, dark);
                    break;

                case PrizeShape.Cushion:
                {
                    var box = new GameObject("Box").AddComponent<BoxCollider>();
                    box.transform.SetParent(cols, false);
                    box.size = new Vector3(1.6f, 0.6f, 1.2f) * s;
                    Shapes.Visual(PrimitiveType.Cube, vis, Vector3.zero, new Vector3(1.6f, 0.6f, 1.2f) * s, main, "Body");
                    Shapes.Visual(PrimitiveType.Sphere, vis, new Vector3(0, 0.3f * s, 0), new Vector3(1.5f, 0.25f, 1.1f) * s, main, "Puff");
                    Eyes(vis, 0.33f * s, 0.2f * s, 0.25f * s, 0.1f * s, dark, upFacing: true);
                    break;
                }

                case PrizeShape.Ball:
                    Sphere(cols, Vector3.zero, 0.5f * s);
                    Shapes.Visual(PrimitiveType.Sphere, vis, Vector3.zero, Vector3.one * s, main, "Body");
                    Shapes.Visual(PrimitiveType.Sphere, vis, new Vector3(0, 0.05f * s, 0.48f * s), new Vector3(0.2f, 0.12f, 0.2f) * s, orange, "Beak");
                    Shapes.Visual(PrimitiveType.Sphere, vis, new Vector3(0, 0.5f * s, 0), new Vector3(0.15f, 0.25f, 0.15f) * s, main, "Tuft");
                    Eyes(vis, 0.22f * s, 0.42f * s, 0.15f * s, 0.08f * s, dark);
                    break;
            }

            if (model != null)
            {
                var fallback = vis.GetComponentsInChildren<Renderer>();
                if (model.Mount(vis, ColliderBounds(cols)))
                {
                    foreach (var renderer in fallback) renderer.enabled = false;
                    Debug.Log($"[PrizeFactory] {root.name}: imported model");
                }
            }

            if (shop && def.shape == PrizeShape.Bunny)
            {
                // Keep the model's original fit, with a narrower neck for the three tips to close around.
                var body = cols.GetChild(0).GetComponent<CapsuleCollider>();
                body.name = "BunnyBody";
                body.center = Vector3.down * (0.22f * s);
                body.radius = 0.34f * s;
                body.height = 1.12f * s;
                Sphere(cols, Vector3.up * (0.47f * s), 0.37f * s, "BunnyHead");
            }

            var rb = root.AddComponent<Rigidbody>();
            var prize = root.AddComponent<Prize>();
            prize.tuning = tuning;
            prize.definitionIndex = index;
            prize.ApplyPhysics();
            return prize;
        }

        // Prize colliders are unrotated children of Colliders; cover them in prize-local coordinates.
        static Bounds ColliderBounds(Transform cols)
        {
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            foreach (Transform child in cols)
            {
                var collider = child.GetComponent<Collider>();
                var part = collider switch
                {
                    SphereCollider sphere => new Bounds(sphere.center, Vector3.one * (sphere.radius * 2f)),
                    CapsuleCollider capsule => new Bounds(capsule.center,
                        new Vector3(capsule.radius * 2f, capsule.height, capsule.radius * 2f)),
                    BoxCollider box => new Bounds(box.center, box.size),
                    _ => new Bounds()
                };
                bounds.Encapsulate(child.localPosition + part.min);
                bounds.Encapsulate(child.localPosition + part.max);
            }
            return bounds;
        }

        static void Sphere(Transform parent, Vector3 pos, float radius, string name = "Sphere")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<SphereCollider>().radius = radius;
        }

        static void Capsule(Transform parent, Vector3 pos, float radius, float height)
        {
            var go = new GameObject("Capsule");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var c = go.AddComponent<CapsuleCollider>();
            c.radius = radius;
            c.height = Mathf.Max(height, radius * 2f);
            c.direction = 1;
        }

        static void CapsuleVis(Transform parent, Vector3 pos, float radius, float height, Material m, string name)
        {
            float h = Mathf.Max(height, radius * 2f);
            Shapes.Visual(PrimitiveType.Capsule, parent, pos, new Vector3(radius * 2f, h * 0.5f, radius * 2f), m, name);
        }

        static void Eyes(Transform parent, float y, float z, float dx, float size, Material m, bool upFacing = false)
        {
            if (upFacing)
            {
                Shapes.Visual(PrimitiveType.Sphere, parent, new Vector3(-dx, y, z), Vector3.one * size, m, "EyeL");
                Shapes.Visual(PrimitiveType.Sphere, parent, new Vector3(dx, y, z), Vector3.one * size, m, "EyeR");
                return;
            }
            Shapes.Visual(PrimitiveType.Sphere, parent, new Vector3(-dx, y, z), Vector3.one * size, m, "EyeL");
            Shapes.Visual(PrimitiveType.Sphere, parent, new Vector3(dx, y, z), Vector3.one * size, m, "EyeR");
        }
    }
}
