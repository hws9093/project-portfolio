using System;
using System.Collections;
using UnityEngine;

namespace Claw
{
    /// <summary>성공 시 기계 조명 점멸.</summary>
    public class SuccessLights : MonoBehaviour
    {
        public Light[] lights;
        public Renderer[] marquee;
        public Color flashColorA = new Color(1f, 0.3f, 0.6f);
        public Color flashColorB = new Color(0.3f, 0.9f, 1f);
        public float duration = 2.5f;
        public float blinkInterval = 0.12f;

        float[] _baseIntensity;
        Color[] _baseColor;
        Coroutine _co;
        MaterialPropertyBlock _mpb;

        public bool IsFlashing => _co != null;

        void Awake() => CacheBase();

        void CacheBase()
        {
            if (lights == null) lights = Array.Empty<Light>();
            _baseIntensity = new float[lights.Length];
            _baseColor = new Color[lights.Length];
            for (int i = 0; i < lights.Length; i++)
            {
                _baseIntensity[i] = lights[i].intensity;
                _baseColor[i] = lights[i].color;
            }
        }

        public void Flash()
        {
            if (!isActiveAndEnabled) return;
            if (_co != null) StopCoroutine(_co);
            _co = StartCoroutine(FlashRoutine());
        }

        IEnumerator FlashRoutine()
        {
            if (_baseIntensity == null || _baseIntensity.Length != lights.Length) CacheBase();
            _mpb ??= new MaterialPropertyBlock();
            float t = 0f;
            bool on = false;
            while (t < duration)
            {
                on = !on;
                var c = on ? flashColorA : flashColorB;
                for (int i = 0; i < lights.Length; i++)
                {
                    lights[i].color = c;
                    lights[i].intensity = _baseIntensity[i] * (on ? 3f : 1.5f);
                }
                if (marquee != null)
                    foreach (var r in marquee)
                    {
                        r.GetPropertyBlock(_mpb);
                        _mpb.SetColor("_EmissionColor", c * 4f);
                        _mpb.SetColor("_BaseColor", c);
                        r.SetPropertyBlock(_mpb);
                    }
                yield return new WaitForSeconds(blinkInterval);
                t += blinkInterval;
            }
            for (int i = 0; i < lights.Length; i++)
            {
                lights[i].color = _baseColor[i];
                lights[i].intensity = _baseIntensity[i];
            }
            if (marquee != null)
                foreach (var r in marquee) r.SetPropertyBlock(null);
            _co = null;
        }
    }
}
