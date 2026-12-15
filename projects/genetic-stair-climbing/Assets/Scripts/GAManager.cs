using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// 빈 GameObject 하나에 이 스크립트만 붙이면 끝.
/// 인형 / 계단 / 개체군 전부 런타임에 생성한다.
/// </summary>
public class GAManager : MonoBehaviour
{
    [Header("=== GA 파라미터 ===")]
    public int populationSize = 80;
    public int keyframes = 20;              // 유전자 길이 = keyframes * 7
    public int eliteCount = 6;              // 엘리트 보존 (0 이면 세대가 퇴보함)
    public int tournamentSize = 4;
    [Range(0f, 1f)] public float mutationRate = 0.08f;
    public float mutationStrength = 0.18f;

    [Header("=== 시뮬레이션 ===")]
    public float episodeDuration = 6f;      // 한 세대 시뮬 길이(초)
    [Range(1f, 20f)] public float timeScale = 8f;
    public float laneSpacing = 0.6f;        // 개체 간 X 간격
    public bool planarMode = true;          // ★ 처음엔 반드시 true
    public float jointDriveMultiplier = 1f; // 관절이 흐물거리면 ↑, 발작하면 ↓
    public bool showVisual = true;          // 끄면 훨씬 빠름

    [Header("=== 적합도 가중치 ===")]
    public float wForward = 1.0f;           // 전진 거리
    public float wHeight = 8.0f;            // 상승 높이 ★ 계단의 핵심
    public float wAlive = 0.4f;             // 생존 시간
    [Range(0f, 1f)] public float fallPenalty = 0.6f;

    [Header("=== 코스 ===")]
    public float stepHeight = 0f;           // ★ 0 = 평지. 1단계는 반드시 0 부터!
    public float stepDepth = 0.35f;
    public int stepCount = 25;
    public float flatLength = 3f;

    [Header("=== 커리큘럼 (자동 난이도 상승) ===")]
    public bool autoCurriculum = true;
    public float promoteThreshold = 6f;     // best fitness 가 이 값 이상이면 승급
    public int promoteStreak = 3;           // 연속 N세대 유지해야 승급
    public float stepHeightStep = 0.03f;
    public float maxStepHeight = 0.18f;

    [Header("=== 레이어 (기본값 그대로 두면 됨) ===")]
    public int agentLayer = 8;
    public int courseLayer = 9;

    [Header("=== 도구 ===")]
    public bool manualTest = false;         // 개체 1마리만 띄우고 슬라이더로 조종
    public bool cameraFollow = true;
    public int saveEveryNGenerations = 10;

    // ------------------------------------------------------------------
    List<Genome> population;
    RagdollAgent[] agents;
    Rigidbody[] pelvises;
    GameObject course;

    float elapsed;
    int generation;
    int streak;
    float bestEver = float.MinValue;
    float lastBest, lastAvg;
    readonly List<string> csv = new List<string>();

    int GenomeLength => keyframes * RagdollBuilder.JOINT_COUNT;

    void Awake()
    {
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Physics.IgnoreLayerCollision(agentLayer, agentLayer, true);   // 개체끼리 통과
        Physics.IgnoreLayerCollision(agentLayer, courseLayer, false);

        if (manualTest) populationSize = 1;
        csv.Add("generation,best,avg,stepHeight");
    }

    void Start()
    {
        BuildCourse();
        SpawnPopulation();

        Time.timeScale = manualTest ? 1f : timeScale;
        Time.maximumDeltaTime = 0.3f;
    }

    void BuildCourse()
    {
        if (course != null) Destroy(course);
        float width = populationSize * laneSpacing + 4f;
        course = StairBuilder.Build(stepHeight, stepDepth, stepCount, width, flatLength, courseLayer);
    }

    void SpawnPopulation()
    {
        population = new List<Genome>(populationSize);
        agents = new RagdollAgent[populationSize];
        pelvises = new Rigidbody[populationSize];

        float x0 = -(populationSize - 1) * laneSpacing * 0.5f;

        for (int i = 0; i < populationSize; i++)
        {
            var origin = new Vector3(x0 + i * laneSpacing, 0.01f, 0f);
            var go = RagdollBuilder.Build(origin, agentLayer, planarMode,
                                          jointDriveMultiplier, showVisual,
                                          out var joints, out var pelvis, out var torso);
            go.name = "Agent_" + i;

            var agent = go.AddComponent<RagdollAgent>();
            agent.Init(joints, pelvis, torso, keyframes);
            agent.manualMode = manualTest;

            // 수동 테스트: 골반을 공중에 고정해서 관절 부호를 눈으로 확인
            if (manualTest)
            {
                go.transform.position += new Vector3(0f, 0.6f, 0f);
                pelvis.isKinematic = true;
                agent.Init(joints, pelvis, torso, keyframes);
            }

            agents[i] = agent;
            pelvises[i] = pelvis;

            population.Add(Genome.CreateRandom(GenomeLength));
            agent.ResetAgent(population[i]);
        }
        Recolor();
    }

    void Recolor()
    {
        if (!showVisual) return;
        for (int i = 0; i < agents.Length; i++)
            agents[i].SetColor(i < eliteCount
                ? new Color(1f, 0.78f, 0.20f)      // 엘리트 = 금색
                : new Color(0.55f, 0.58f, 0.62f));
    }

    void FixedUpdate()
    {
        if (agents == null) return;

        float dt = Time.fixedDeltaTime;
        elapsed += dt;

        if (manualTest)
        {
            agents[0].Step(0f, dt);
            return;
        }

        float t01 = Mathf.Clamp01(elapsed / episodeDuration);
        for (int i = 0; i < agents.Length; i++)
            agents[i].Step(t01, dt);

        if (elapsed >= episodeDuration) EndGeneration();
    }

    // ------------------------------------------------------------------
    void EndGeneration()
    {
        float sum = 0f;
        for (int i = 0; i < population.Count; i++)
        {
            population[i].fitness = Fitness(agents[i]);
            sum += population[i].fitness;
        }
        population.Sort((a, b) => b.fitness.CompareTo(a.fitness));

        lastBest = population[0].fitness;
        lastAvg = sum / population.Count;
        bestEver = Mathf.Max(bestEver, lastBest);

        Debug.Log($"[Gen {generation}] best {lastBest:F2}  avg {lastAvg:F2}  " +
                  $"stepH {stepHeight:F2}");
        csv.Add($"{generation},{lastBest:F3},{lastAvg:F3},{stepHeight:F3}");

        if (saveEveryNGenerations > 0 && generation % saveEveryNGenerations == 0)
            SaveBest();

        bool coursePromoted = false;
        if (autoCurriculum)
        {
            streak = (lastBest >= promoteThreshold) ? streak + 1 : 0;
            if (streak >= promoteStreak && stepHeight < maxStepHeight)
            {
                stepHeight = Mathf.Min(stepHeight + stepHeightStep, maxStepHeight);
                streak = 0;
                coursePromoted = true;
                Debug.Log($"<color=cyan>▲ 계단 높이 승급 → {stepHeight:F2}m</color>");
            }
        }
        if (coursePromoted) BuildCourse();

        Evolve();

        generation++;
        elapsed = 0f;
        for (int i = 0; i < agents.Length; i++)
            agents[i].ResetAgent(population[i]);
    }

    float Fitness(RagdollAgent a)
    {
        float f = Mathf.Max(0f, a.ScoreZ) * wForward
                + Mathf.Max(0f, a.ScoreY) * wHeight
                + a.AliveTime * wAlive;
        if (!a.Alive) f *= fallPenalty;
        return f;
    }

    void Evolve()
    {
        var next = new List<Genome>(populationSize);

        for (int i = 0; i < eliteCount && i < population.Count; i++)
            next.Add(population[i].Clone());   // 엘리트는 무손상 복제

        while (next.Count < populationSize)
        {
            var p1 = Tournament();
            var p2 = Tournament();
            var child = Genome.Crossover(p1, p2);
            child.Mutate(mutationRate, mutationStrength);
            next.Add(child);
        }
        population = next;
    }

    Genome Tournament()
    {
        Genome best = population[Random.Range(0, population.Count)];
        for (int i = 1; i < tournamentSize; i++)
        {
            var c = population[Random.Range(0, population.Count)];
            if (c.fitness > best.fitness) best = c;
        }
        return best;
    }

    // ------------------------------------------------------------------
    void SaveBest()
    {
        string dir = Application.persistentDataPath;
        File.WriteAllText(Path.Combine(dir, "best_genome.json"),
                          JsonUtility.ToJson(population[0]));
        var sb = new StringBuilder();
        foreach (var line in csv) sb.AppendLine(line);
        File.WriteAllText(Path.Combine(dir, "log.csv"), sb.ToString());
    }

    void LateUpdate()
    {
        if (!cameraFollow || Camera.main == null || pelvises == null) return;

        float maxZ = float.MinValue; Vector3 target = Vector3.zero;
        foreach (var p in pelvises)
            if (p != null && p.transform.position.z > maxZ)
            { maxZ = p.transform.position.z; target = p.transform.position; }

        var cam = Camera.main.transform;
        var want = new Vector3(0f, target.y + 1.6f, target.z - 6f);
        cam.position = Vector3.Lerp(cam.position, want, Time.unscaledDeltaTime * 3f);
        cam.rotation = Quaternion.Euler(8f, 0f, 0f);
    }

    void OnGUI()
    {
        if (manualTest) return;
        var st = new GUIStyle(GUI.skin.label) { fontSize = 18 };
        GUI.color = Color.white;
        GUI.Label(new Rect(14, 10, 600, 30), $"세대 {generation}", st);
        GUI.Label(new Rect(14, 34, 600, 30), $"최고 {lastBest:F2}   평균 {lastAvg:F2}   역대최고 {bestEver:F2}", st);
        GUI.Label(new Rect(14, 58, 600, 30), $"계단 높이 {stepHeight:F2}m   진행 {(elapsed / episodeDuration * 100f):F0}%", st);
    }

    void OnApplicationQuit()
    {
        if (population != null && population.Count > 0) SaveBest();
    }
}