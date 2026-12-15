using UnityEngine;

public class JointInfo
{
    public HingeJoint joint;
    public float min, max;

    public void SetTargetAngle(float deg)
    {
        var s = joint.spring;
        s.targetPosition = Mathf.Clamp(deg, min, max);
        joint.spring = s;
    }
}

/// <summary>
/// 2족 보행 인형을 런타임에 절차적으로 생성한다.
/// 관절은 전부 X축 HingeJoint (= 앞뒤 굽힘만 가능).
///
/// 관절 인덱스
///   0 허리   (+ = 앞으로 숙임)
///   1 왼 고관절 / 2 오른 고관절  (- = 다리를 앞으로)
///   3 왼 무릎   / 4 오른 무릎    (+ = 접음)
///   5 왼 발목   / 6 오른 발목    (+ = 발끝 내림)
/// </summary>
public static class RagdollBuilder
{
    public const int JOINT_COUNT = 7;

    // 관절 가동범위 (도)
    public static readonly Vector2[] LIMITS =
    {
        new Vector2(-20f,  55f),   // 허리
        new Vector2(-100f, 35f),   // 고관절 L
        new Vector2(-100f, 35f),   // 고관절 R
        new Vector2(  0f, 140f),   // 무릎 L
        new Vector2(  0f, 140f),   // 무릎 R
        new Vector2(-40f,  45f),   // 발목 L
        new Vector2(-40f,  45f),   // 발목 R
    };

    // 관절 강성 (spring, damper) — 튜닝 1순위 값
    static readonly Vector2[] DRIVE =
    {
        new Vector2(1200f, 90f),   // 허리
        new Vector2(1600f,110f),   // 고관절
        new Vector2(1600f,110f),
        new Vector2(1200f, 80f),   // 무릎
        new Vector2(1200f, 80f),
        new Vector2( 500f, 40f),   // 발목
        new Vector2( 500f, 40f),
    };

    const float LEG_X = 0.11f;

    public static GameObject Build(Vector3 origin, int layer, bool planar,
                                   float driveMul, bool showVisual,
                                   out JointInfo[] joints, out Rigidbody pelvis, out Transform torso)
    {
        var root = new GameObject("Agent");
        root.transform.position = origin;

        var footMat = MakeFootMaterial();

        // --- 몸통 ---
        var pelvisGO = MakePart(root, "Pelvis", origin + new Vector3(0f, 0.95f, 0f),
                                new Vector3(0.30f, 0.18f, 0.20f), 10f, layer, showVisual, null);
        var torsoGO  = MakePart(root, "Torso",  origin + new Vector3(0f, 1.28f, 0f),
                                new Vector3(0.34f, 0.52f, 0.22f), 20f, layer, showVisual, null);

        if (showVisual) AddHeadVisual(torsoGO.transform);

        pelvis = pelvisGO.GetComponent<Rigidbody>();
        torso  = torsoGO.transform;

        joints = new JointInfo[JOINT_COUNT];
        joints[0] = MakeHinge(torsoGO, pelvis, origin + new Vector3(0f, 1.02f, 0f), 0, driveMul);

        // --- 다리 ---
        for (int side = 0; side < 2; side++)
        {
            float x = (side == 0 ? -LEG_X : LEG_X);
            string sfx = (side == 0 ? "L" : "R");

            var thigh = MakePart(root, "Thigh" + sfx, origin + new Vector3(x, 0.65f, 0f),
                                 new Vector3(0.14f, 0.42f, 0.14f), 7f, layer, showVisual, null);
            var shin  = MakePart(root, "Shin" + sfx,  origin + new Vector3(x, 0.23f, 0f),
                                 new Vector3(0.12f, 0.42f, 0.12f), 4f, layer, showVisual, null);
            var foot  = MakePart(root, "Foot" + sfx,  origin + new Vector3(x, 0.04f, 0.06f),
                                 new Vector3(0.13f, 0.08f, 0.28f), 1.5f, layer, showVisual, footMat);

            joints[1 + side] = MakeHinge(thigh, pelvis,
                                         origin + new Vector3(x, 0.86f, 0f), 1 + side, driveMul);
            joints[3 + side] = MakeHinge(shin, thigh.GetComponent<Rigidbody>(),
                                         origin + new Vector3(x, 0.44f, 0f), 3 + side, driveMul);
            joints[5 + side] = MakeHinge(foot, shin.GetComponent<Rigidbody>(),
                                         origin + new Vector3(x, 0.08f, 0f), 5 + side, driveMul);
        }

        // --- 평면 모드: 골반을 YZ 평면에 구속 ---
        if (planar)
        {
            pelvis.constraints = RigidbodyConstraints.FreezePositionX
                               | RigidbodyConstraints.FreezeRotationY
                               | RigidbodyConstraints.FreezeRotationZ;
        }

        return root;
    }

    // ------------------------------------------------------------------

    static GameObject MakePart(GameObject root, string name, Vector3 center, Vector3 size,
                               float mass, int layer, bool showVisual, object physMat)
    {
        // 스케일을 1로 유지해야 Joint anchor 계산이 꼬이지 않는다.
        // → 크기는 Transform.scale 이 아니라 BoxCollider.size 로 준다.
        var go = new GameObject(name);
        go.layer = layer;
        go.transform.SetParent(root.transform, true);
        go.transform.position = center;

        var bc = go.AddComponent<BoxCollider>();
        bc.size = size;
#if UNITY_6000_0_OR_NEWER
        if (physMat != null) bc.material = (PhysicsMaterial)physMat;
#else
        if (physMat != null) bc.material = (PhysicMaterial)physMat;
#endif

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.solverIterations = 24;           // 기본 6 → 관절 안정성 크게 개선
        rb.solverVelocityIterations = 12;
        rb.maxAngularVelocity = 30f;        // 기본 7 은 너무 낮아 다리가 못 휘두름
        rb.interpolation = RigidbodyInterpolation.None;
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;

        if (showVisual)
        {
            var vis = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(vis.GetComponent<BoxCollider>());
            vis.name = "vis";
            vis.transform.SetParent(go.transform, false);
            vis.transform.localScale = size;
            vis.GetComponent<Renderer>().shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return go;
    }

    static void AddHeadVisual(Transform torso)
    {
        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.Destroy(head.GetComponent<SphereCollider>());
        head.name = "HeadVis";
        head.transform.SetParent(torso, false);
        head.transform.localPosition = new Vector3(0f, 0.37f, 0f);
        head.transform.localScale = Vector3.one * 0.22f;
        head.GetComponent<Renderer>().shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static JointInfo MakeHinge(GameObject body, Rigidbody connectedTo, Vector3 anchorWorld,
                               int idx, float driveMul)
    {
        var hj = body.AddComponent<HingeJoint>();
        hj.connectedBody = connectedTo;
        hj.autoConfigureConnectedAnchor = false;
        hj.anchor = body.transform.InverseTransformPoint(anchorWorld);
        hj.connectedAnchor = connectedTo.transform.InverseTransformPoint(anchorWorld);
        hj.axis = Vector3.right;                 // X축 = 앞뒤 굽힘
        hj.enableCollision = false;
        hj.enablePreprocessing = false;          // 관절 폭발 방지

        hj.useLimits = true;
        hj.limits = new JointLimits
        {
            min = LIMITS[idx].x,
            max = LIMITS[idx].y,
            bounciness = 0f,
            bounceMinVelocity = 0f
        };

        hj.useSpring = true;
        hj.useMotor = false;
        hj.spring = new JointSpring
        {
            spring = DRIVE[idx].x * driveMul,
            damper = DRIVE[idx].y * driveMul,
            targetPosition = 0f
        };

        return new JointInfo { joint = hj, min = LIMITS[idx].x, max = LIMITS[idx].y };
    }

    static object MakeFootMaterial()
    {
#if UNITY_6000_0_OR_NEWER
        var pm = new PhysicsMaterial("Foot");
        pm.frictionCombine = PhysicsMaterialCombine.Maximum;
#else
        var pm = new PhysicMaterial("Foot");
        pm.frictionCombine = PhysicMaterialCombine.Maximum;
#endif
        pm.dynamicFriction = 1.2f;
        pm.staticFriction = 1.4f;
        pm.bounciness = 0f;
        return pm;
    }
}
