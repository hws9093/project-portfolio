using UnityEngine;

namespace Claw
{
    /// <summary>
    /// 기계 모서리 네온 LED의 색을 천천히 순환시킨다. 기계마다 위상을 달리해 매장 전체가 같은 박자로 깜빡이지 않게 한다.
    /// 머티리얼 에셋을 바꾸지 않도록 MaterialPropertyBlock을 쓴다.
    /// </summary>
    public class NeonCycler : MonoBehaviour
    {
        public Renderer[] strips;
        public Color[] palette = { new Color(1f, 0.45f, 0.8f), new Color(0.75f, 0.6f, 1f) };
        [Tooltip("한 바퀴(팔레트 전체)를 도는 시간(초)")]
        [Min(0.1f)] public float period = 7f;
        [Range(0f, 1f)] public float phase;
        [Min(0f)] public float intensity = 2.5f;

        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock _mpb;

        public Color CurrentColor { get; private set; }

        void Update()
        {
            if (strips == null || palette == null || palette.Length == 0) return;
            float t = Mathf.Repeat(Time.time / period + phase, 1f) * palette.Length;
            int i = (int)t;
            CurrentColor = Color.Lerp(palette[i % palette.Length], palette[(i + 1) % palette.Length], Mathf.SmoothStep(0f, 1f, t - i));
            _mpb ??= new MaterialPropertyBlock();
            foreach (var r in strips)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColor, CurrentColor);
                _mpb.SetColor(EmissionColor, CurrentColor * intensity);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
