using UnityEngine;

/// <summary>
/// 외부 에셋 없이 유니티 기본 파티클로 연기를 만드는 데모용 컴포넌트.
/// 빈 오브젝트에 부착하면 자동으로 Particle System을 생성한다.
/// ZoneManager의 Smoke VFX Object 슬롯에 연결해서 사용.
/// </summary>
[RequireComponent(typeof(ParticleSystem))]
public class ProceduralSmokeVFX : MonoBehaviour
{
    [Header("연기 설정")]
    [SerializeField] private Color  smokeColor     = new Color(0.3f, 0.3f, 0.3f, 0.4f);
    [SerializeField] private float  startSize      = 2.0f;
    [SerializeField] private float  endSize        = 5.0f;
    [SerializeField] private float  emissionRate   = 8f;
    [SerializeField] private float  lifetime       = 4.0f;
    [SerializeField] private float  riseSpeed      = 0.5f;

    private ParticleSystem ps;

    private void Awake()
    {
        ps = GetComponent<ParticleSystem>();
        BuildSmokeParticle();
    }

    private void BuildSmokeParticle()
    {
        // ── Main 모듈 ─────────────────────────────────────────
        var main              = ps.main;
        main.loop             = true;
        main.playOnAwake      = true;
        main.startLifetime    = lifetime;
        main.startSpeed       = riseSpeed;
        main.startSize        = startSize;
        main.startColor       = smokeColor;
        main.maxParticles     = 100;
        main.simulationSpace  = ParticleSystemSimulationSpace.World;

        // 크기가 커지도록 (시작 → 끝)
        main.startSize        = new ParticleSystem.MinMaxCurve(startSize, endSize);

        // ── Emission 모듈 ─────────────────────────────────────
        var emission          = ps.emission;
        emission.enabled      = true;
        emission.rateOverTime = emissionRate;

        // ── Shape 모듈 (넓게 퍼짐) ────────────────────────────
        var shape             = ps.shape;
        shape.enabled         = true;
        shape.shapeType       = ParticleSystemShapeType.Box;
        shape.scale           = new Vector3(2f, 0.1f, 2f);

        // ── Color Over Lifetime (점점 투명해짐) ───────────────
        var col               = ps.colorOverLifetime;
        col.enabled           = true;

        Gradient grad         = new Gradient();
        grad.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(0.3f, 0.3f, 0.3f), 0f),
                new GradientColorKey(new Color(0.6f, 0.6f, 0.6f), 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0f,   0f),
                new GradientAlphaKey(0.4f, 0.2f),
                new GradientAlphaKey(0.3f, 0.8f),
                new GradientAlphaKey(0f,   1f)
            }
        );
        col.color = new ParticleSystem.MinMaxGradient(grad);

        // ── Size Over Lifetime ────────────────────────────────
        var sol               = ps.sizeOverLifetime;
        sol.enabled           = true;
        AnimationCurve curve  = new AnimationCurve();
        curve.AddKey(0f, 0.3f);
        curve.AddKey(1f, 1.0f);
        sol.size              = new ParticleSystem.MinMaxCurve(1f, curve);

        // ── Renderer (기본 머티리얼 사용) ─────────────────────
        var renderer          = ps.GetComponent<ParticleSystemRenderer>();
        renderer.material     = new Material(Shader.Find("Particles/Standard Unlit"));
        renderer.material.SetColor("_Color", smokeColor);
        renderer.renderMode   = ParticleSystemRenderMode.Billboard;
        renderer.sortingOrder = 1;
    }
}
