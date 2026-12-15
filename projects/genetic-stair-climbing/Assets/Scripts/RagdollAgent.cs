using UnityEngine;

/// <summary>
/// 개체 1마리. 유전자를 시간에 따라 관절 목표각도로 풀어서 적용하고,
/// 전진거리 / 상승높이 / 생존시간을 기록한다.
/// </summary>
public class RagdollAgent : MonoBehaviour
{
    [Header("수동 테스트 (GAManager 의 manualTest 켜야 동작)")]
    public bool manualMode = false;
    [Range(-1f, 1f)] public float[] manual = new float[RagdollBuilder.JOINT_COUNT];

    JointInfo[] joints;
    Rigidbody pelvis;
    Transform torso;

    Rigidbody[] bodies;
    Vector3[] initPos;
    Quaternion[] initRot;
    Renderer[] renderers;

    Genome genome;
    int keyframes;

    Vector3 startPos;
    float startPelvisY;

    public bool Alive { get; private set; }
    public float AliveTime { get; private set; }
    public float ScoreZ { get; private set; }   // 전진 거리
    public float ScoreY { get; private set; }   // 상승 높이

    public void Init(JointInfo[] j, Rigidbody pel, Transform tor, int keyframeCount)
    {
        joints = j; pelvis = pel; torso = tor; keyframes = keyframeCount;

        bodies    = GetComponentsInChildren<Rigidbody>();
        renderers = GetComponentsInChildren<Renderer>();
        initPos = new Vector3[bodies.Length];
        initRot = new Quaternion[bodies.Length];
        for (int i = 0; i < bodies.Length; i++)
        {
            initPos[i] = bodies[i].transform.position;
            initRot[i] = bodies[i].transform.rotation;
        }

        startPos = pelvis.transform.position;
        startPelvisY = startPos.y;
    }

    public void SetColor(Color c)
    {
        foreach (var r in renderers)
            r.material.color = c;
    }

    /// <summary>새 유전자로 초기 포즈부터 다시 시작. (파괴/재생성 없이 재사용)</summary>
    public void ResetAgent(Genome g)
    {
        genome = g;

        for (int i = 0; i < bodies.Length; i++)
        {
            var rb = bodies[i];
            rb.transform.SetPositionAndRotation(initPos[i], initRot[i]);
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = Vector3.zero;
#else
            rb.velocity = Vector3.zero;
#endif
            rb.angularVelocity = Vector3.zero;
            rb.WakeUp();
        }

        for (int j = 0; j < joints.Length; j++)
            joints[j].SetTargetAngle(0f);

        Alive = true;
        AliveTime = 0f;
        ScoreZ = 0f;
        ScoreY = 0f;
    }

    /// <param name="t01">에피소드 진행률 0~1</param>
    public void Step(float t01, float dt)
    {
        if (manualMode)
        {
            for (int j = 0; j < joints.Length; j++)
                joints[j].SetTargetAngle(Decode(manual[j], j));
            return;
        }

        if (!Alive || genome == null) return;

        // --- 유전자 해석: 키프레임 사이를 선형보간 ---
        float f = t01 * (keyframes - 1);
        int i0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, keyframes - 1);
        int i1 = Mathf.Min(i0 + 1, keyframes - 1);
        float a = f - i0;

        int J = RagdollBuilder.JOINT_COUNT;
        for (int j = 0; j < J; j++)
        {
            float g0 = genome.genes[i0 * J + j];
            float g1 = genome.genes[i1 * J + j];
            joints[j].SetTargetAngle(Decode(Mathf.Lerp(g0, g1, a), j));
        }

        // --- 넘어짐 판정 ---
        bool fallen = torso.up.y < 0.35f                     // 몸통이 약 70도 이상 기움
                   || pelvis.transform.position.y < startPelvisY * 0.45f;
        if (fallen)
        {
            Alive = false;   // 점수는 이 시점 값으로 동결
            return;
        }

        // --- 점수 갱신 ---
        AliveTime += dt;
        ScoreZ = pelvis.transform.position.z - startPos.z;
        ScoreY = pelvis.transform.position.y - startPos.y;
    }

    /// [-1,1] 정규화 유전자 → 실제 관절 각도(도)
    float Decode(float gene, int j)
    {
        return Mathf.Lerp(joints[j].min, joints[j].max, (gene + 1f) * 0.5f);
    }
}
