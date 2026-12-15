using UnityEngine;

/// <summary>
/// 유전자 = 관절 목표각도 키프레임의 나열.
/// genes 는 항상 [-1, 1] 정규화 값으로 저장하고,
/// 실제 각도는 RagdollAgent 에서 관절 limit 범위로 매핑한다.
///
/// 배열 구조: genes[ keyframe * JOINT_COUNT + jointIndex ]
/// </summary>
[System.Serializable]
public class Genome
{
    public float[] genes;
    [System.NonSerialized] public float fitness;

    public Genome(int length)
    {
        genes = new float[length];
    }

    public static Genome CreateRandom(int length)
    {
        var g = new Genome(length);
        for (int i = 0; i < length; i++)
            g.genes[i] = Random.Range(-1f, 1f);
        return g;
    }

    public Genome Clone()
    {
        var g = new Genome(genes.Length);
        System.Array.Copy(genes, g.genes, genes.Length);
        g.fitness = fitness;
        return g;
    }

    /// <summary>균등 교차: 유전자마다 50% 확률로 부모 선택.</summary>
    public static Genome Crossover(Genome a, Genome b)
    {
        var c = new Genome(a.genes.Length);
        for (int i = 0; i < c.genes.Length; i++)
            c.genes[i] = (Random.value < 0.5f) ? a.genes[i] : b.genes[i];
        return c;
    }

    /// <summary>가우시안 변이. rate 확률로 strength 크기의 노이즈를 더한다.</summary>
    public void Mutate(float rate, float strength)
    {
        for (int i = 0; i < genes.Length; i++)
        {
            if (Random.value < rate)
                genes[i] = Mathf.Clamp(genes[i] + Gaussian() * strength, -1f, 1f);
        }
    }

    static float Gaussian()
    {
        // Box-Muller
        float u1 = 1f - Random.value;
        float u2 = Random.value;
        return Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Sin(2f * Mathf.PI * u2);
    }
}
