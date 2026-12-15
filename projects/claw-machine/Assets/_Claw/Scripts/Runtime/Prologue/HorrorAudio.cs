using UnityEngine;

namespace Claw
{
    /// <summary>
    /// 새벽 프롤로그용 공포 효과음을 코드로 만든다(외부 파일 없음).
    /// 같은 소리는 한 번만 만들어 캐시한다.
    /// </summary>
    public static class HorrorAudio
    {
        const int Rate = 44100;
        static readonly System.Collections.Generic.Dictionary<string, AudioClip> Cache = new();

        static AudioClip Cached(string key, System.Func<AudioClip> make)
        {
            if (Cache.TryGetValue(key, out var c) && c != null) return c;
            c = make();
            Cache[key] = c;
            return c;
        }

        static AudioClip Make(string name, float[] data)
        {
            float peak = 0f;
            foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            if (peak > 0.98f) for (int i = 0; i < data.Length; i++) data[i] *= 0.98f / peak;
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>양 끝을 교차 페이드해 이음매 없는 루프로 만든다.</summary>
        static float[] Loop(float[] d, int fade)
        {
            int n = d.Length - fade;
            var loop = new float[n];
            for (int i = 0; i < n; i++)
            {
                loop[i] = d[i];
                if (i < fade)
                {
                    float w = i / (float)fade;
                    loop[i] = d[i] * w + d[n + i] * (1f - w);
                }
            }
            return loop;
        }

        static float Env(float t, float attack, float release, float length)
            => Mathf.Clamp01(t / Mathf.Max(1e-4f, attack)) * Mathf.Clamp01((length - t) / Mathf.Max(1e-4f, release));

        static readonly float[] ChildCountHits = { 0f, 0.28f, 0.59f };
        public static AudioClip ChildCoinCount() => Coins("child_count", ChildCountHits);

        static AudioClip Coins(string id, float[] hits) => Cached(id, () =>
        {
            var data = new float[Rate];
            for (int hit = 0; hit < hits.Length; hit++)
            {
                int start = (int)(hits[hit] * Rate);
                for (int i = 0; i < Rate / 5; i++)
                {
                    float t = i / (float)Rate;
                    float f = 1840f - 96f * hit;
                    float metal = Mathf.Sin(2f * Mathf.PI * f * t) +
                        0.51f * Mathf.Sin(2f * Mathf.PI * f * 1.67f * t) +
                        0.25f * Mathf.Sin(2f * Mathf.PI * f * 2.43f * t);
                    data[start + i] += metal * Mathf.Exp(-t * 32f) * Mathf.Min(1f, t * 2700f) * 0.26f;
                }
            }
            return Make(id, data);
        });

        public static AudioClip BareSteps() => Cached("child_bare_steps", () =>
        {
            var data = new float[Rate / 2];
            var noise = new System.Random(47);
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float step = t < 0.22f ? t : t - 0.22f;
                low += ((float)(noise.NextDouble() * 2d - 1d) - low) * 0.085f;
                data[i] = (low + Mathf.Sin(step * 450f) * 0.19f) * Mathf.Exp(-step * 37f) * Mathf.Min(1f, step * 500f);
            }
            return Make("child_bare_steps", data);
        });

        /// <summary>보는 눈: 낮게 맥놀이 치는 드론(4초 루프).</summary>
        public static AudioClip Drone() => Cached("drone", () =>
        {
            int n = Rate * 4, fade = Rate / 2;
            var d = new float[n + fade];
            var rng = new System.Random(3);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float s = Mathf.Sin(2 * Mathf.PI * 55f * t) * 0.45f + Mathf.Sin(2 * Mathf.PI * 55.7f * t) * 0.4f
                          + Mathf.Sin(2 * Mathf.PI * 82.4f * t + Mathf.Sin(t * 0.9f) * 2f) * 0.18f
                          + Mathf.Sin(2 * Mathf.PI * 116.5f * t) * 0.08f * (0.5f + 0.5f * Mathf.Sin(t * 1.7f));
                lp += ((float)(rng.NextDouble() * 2 - 1) - lp) * 0.02f;
                d[i] = (s + lp * 0.6f) * 0.45f;
            }
            return Make("horror_drone", Loop(d, fade));
        });

        public static AudioClip SightEntry() => Cached("sight_entry", () =>
        {
            const float length = 0.28f;
            var samples = new float[(int)(Rate * length)];
            Drone().GetData(samples, 0);
            for (int i = 0; i < samples.Length; i++)
                samples[i] *= Env(i / (float)Rate, 0.018f, 0.21f, length);
            return Make("horror_sight_entry", samples);
        });

        /// <summary>속삭임: 걸러진 잡음을 음절처럼 끊는다(seed마다 다른 문장).</summary>
        public static AudioClip Whisper(int seed = 1) => Cached("whisper" + seed, () =>
        {
            float len = 2.6f;
            int n = (int)(Rate * len);
            var d = new float[n];
            var rng = new System.Random(100 + seed);
            float bp1 = 0f, bp2 = 0f, lp = 0f;
            float syll = 0f, syllLen = 0.12f, syllAmp = 0f, cutoff = 0.25f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                syll += 1f / Rate;
                if (syll > syllLen)
                {
                    syll = 0f;
                    syllLen = 0.07f + (float)rng.NextDouble() * 0.16f;
                    syllAmp = rng.NextDouble() < 0.18 ? 0f : 0.4f + (float)rng.NextDouble() * 0.6f;
                    cutoff = 0.12f + (float)rng.NextDouble() * 0.3f;
                }
                float shape = Mathf.Sin(Mathf.PI * Mathf.Clamp01(syll / syllLen));
                float noise = (float)(rng.NextDouble() * 2 - 1);
                // 간단한 대역 통과(치찰음 '스-' 느낌)
                bp1 += (noise - bp1) * cutoff;
                bp2 += (bp1 - bp2) * cutoff;
                lp += (bp2 - lp) * 0.5f;
                float s = (bp1 - bp2) * 1.6f + lp * 0.3f;
                d[i] = s * shape * syllAmp * Env(t, 0.3f, 0.6f, len) * 0.8f;
            }
            return Make("horror_whisper" + seed, d);
        });

        /// <summary>심장 박동 '쿵-쿵'(1초 루프).</summary>
        public static AudioClip Heartbeat() => Cached("heart", () =>
        {
            int n = Rate;
            var d = new float[n];
            void Beat(float at, float amp)
            {
                int start = (int)(at * Rate);
                for (int i = 0; i < Rate / 5 && start + i < n; i++)
                {
                    float t = i / (float)Rate;
                    float f = 62f - 30f * t * 5f;
                    d[start + i] += Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t * 22f) * amp;
                }
            }
            Beat(0f, 0.9f);
            Beat(0.24f, 0.6f);
            return Make("horror_heartbeat", d);
        });

        /// <summary>뒤에서 들리는 발소리 한 번(신발 끌림 + 낮은 쿵).</summary>
        public static AudioClip Footstep(int seed = 0) => Cached("step" + seed, () =>
        {
            float len = 0.35f;
            int n = (int)(Rate * len);
            var d = new float[n];
            var rng = new System.Random(40 + seed);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2 - 1);
                lp += (noise - lp) * 0.08f;
                float thud = Mathf.Sin(2 * Mathf.PI * (90f - 120f * t) * t) * Mathf.Exp(-t * 30f);
                float scuff = lp * Mathf.Exp(-Mathf.Abs(t - 0.06f) * 25f) * 1.4f;
                d[i] = (thud * 0.8f + scuff) * 0.8f;
            }
            return Make("horror_step" + seed, d);
        });

        /// <summary>귀 바로 뒤의 숨소리(들이쉼-내쉼).</summary>
        public static AudioClip Breath() => Cached("breath", () =>
        {
            float len = 3f;
            int n = (int)(Rate * len);
            var d = new float[n];
            var rng = new System.Random(77);
            float a = 0f, b = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2 - 1);
                a += (noise - a) * 0.18f;
                b += (a - b) * 0.18f;
                float inhale = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 1.1f));
                float exhale = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 1.4f) / 1.4f)) * (t > 1.4f ? 1f : 0f);
                float rasp = 1f + 0.4f * Mathf.Sin(2 * Mathf.PI * 31f * t);
                d[i] = (a - b) * (inhale * 0.7f + exhale * rasp) * 1.2f;
            }
            return Make("horror_breath", d);
        });

        /// <summary>집게를 끌어내릴 때: 금속이 늘어나는 '끼이익' + 낮은 신음.</summary>
        public static AudioClip Creak() => Cached("creak", () =>
        {
            float len = 1.4f;
            int n = (int)(Rate * len);
            var d = new float[n];
            var rng = new System.Random(9);
            float phase = 0f, phase2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float f = 210f + 60f * Mathf.Sin(t * 7f) + (float)rng.NextDouble() * 25f;
                phase += f / Rate;
                float saw = (phase % 1f) * 2f - 1f;
                float stick = (Mathf.Sin(2 * Mathf.PI * 23f * t) > 0.3f ? 1f : 0.35f); // 끼익끼익 끊김
                phase2 += (48f - 12f * t) / Rate;
                float groan = Mathf.Sin(2 * Mathf.PI * phase2) + 0.4f * Mathf.Sin(4 * Mathf.PI * phase2);
                d[i] = (saw * 0.25f * stick + groan * 0.35f) * Env(t, 0.05f, 0.5f, len);
            }
            return Make("horror_creak", d);
        });

        /// <summary>기계가 흔들릴 때: 유리·금속이 빠르게 덜그럭거림.</summary>
        public static AudioClip Rattle() => Cached("rattle", () =>
        {
            float len = 1.2f;
            int n = (int)(Rate * len);
            var d = new float[n];
            var rng = new System.Random(21);
            float next = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                if (t >= next)
                {
                    next = t + 0.025f + (float)rng.NextDouble() * 0.04f;
                    float amp = Env(t, 0.02f, 0.4f, len) * (0.5f + (float)rng.NextDouble() * 0.5f);
                    float f = 1800f + (float)rng.NextDouble() * 2500f;
                    for (int k = 0; k < Rate / 30 && i + k < n; k++)
                    {
                        float tt = k / (float)Rate;
                        d[i + k] += (Mathf.Sin(2 * Mathf.PI * f * tt) * 0.5f + (float)(rng.NextDouble() * 2 - 1) * 0.5f)
                                    * Mathf.Exp(-tt * 90f) * amp;
                        d[i + k] += Mathf.Sin(2 * Mathf.PI * 70f * tt) * Mathf.Exp(-tt * 40f) * amp * 0.7f;
                    }
                }
            }
            return Make("horror_rattle", d);
        });

        /// <summary>덮칠 때: 낮은 충격 + 불협 화음 + 잡음 폭발.</summary>
        public static AudioClip Pounce() => Cached("pounce", () =>
        {
            float len = 3f;
            int n = (int)(Rate * len);
            var d = new float[n];
            var rng = new System.Random(66);
            float[] freqs = { 233f, 247f, 311f, 329f, 466f };
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float s = 0f;
                foreach (var f in freqs) s += Mathf.Sin(2 * Mathf.PI * f * t * (1f - 0.08f * t)) / freqs.Length;
                float noise = (float)(rng.NextDouble() * 2 - 1);
                lp += (noise - lp) * 0.3f;
                float hit = Mathf.Sin(2 * Mathf.PI * (50f - 10f * t) * t) * Mathf.Exp(-t * 3f);
                d[i] = (s * 0.6f * Env(t, 0.01f, 1.5f, len) + lp * Mathf.Exp(-t * 2.2f) * 0.9f + hit * 1.1f);
            }
            return Make("horror_pounce", d);
        });

        /// <summary>마지막 점프 스케어: 날카로운 비명 같은 고음 + 잡음.</summary>
        public static AudioClip Scream() => Cached("scream", () =>
        {
            float len = 1.8f;
            int n = (int)(Rate * len);
            var d = new float[n];
            var rng = new System.Random(13);
            float p1 = 0, p2 = 0, p3 = 0, hp = 0, prev = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float vib = Mathf.Sin(2 * Mathf.PI * 9f * t) * 40f;
                p1 += (880f + vib + 300f * t) / Rate;
                p2 += (933f - vib + 280f * t) / Rate;
                p3 += (1320f + vib * 1.5f) / Rate;
                float saw = ((p1 % 1f) + (p2 % 1f) + 0.6f * (p3 % 1f)) / 2.6f * 2f - 1f;
                float noise = (float)(rng.NextDouble() * 2 - 1);
                hp = 0.9f * (hp + noise - prev);
                prev = noise;
                float hit = Mathf.Sin(2 * Mathf.PI * 45f * t) * Mathf.Exp(-t * 6f);
                d[i] = (saw * 0.55f + hp * 0.35f) * Env(t, 0.005f, 0.6f, len) + hit;
            }
            return Make("horror_scream", d);
        });

        /// <summary>봉인: 종이 부적 '착' + 맑은 종소리 여운.</summary>
        public static AudioClip Seal() => Cached("seal", () =>
        {
            float len = 3.5f;
            int n = (int)(Rate * len);
            var d = new float[n];
            var rng = new System.Random(5);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float slap = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 60f) * 0.8f;
                float bell = (Mathf.Sin(2 * Mathf.PI * 523f * t) + 0.5f * Mathf.Sin(2 * Mathf.PI * 1307f * t)
                              + 0.3f * Mathf.Sin(2 * Mathf.PI * 2093f * t)) * Mathf.Exp(-t * 1.1f) * 0.35f;
                float tt = Mathf.Max(0f, t - 0.05f);
                d[i] = slap + bell * Mathf.Clamp01(tt * 40f);
            }
            return Make("horror_seal", d);
        });

        /// <summary>정산: 동전을 쏟아 세는 짤랑짤랑.</summary>
        public static AudioClip CoinCount() => Cached("coincount", () =>
        {
            float len = 2.6f;
            int n = (int)(Rate * len);
            var d = new float[n];
            var rng = new System.Random(31);
            float next = 0.05f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                if (t >= next && t < len - 0.3f)
                {
                    next = t + 0.05f + (float)rng.NextDouble() * 0.12f;
                    float f1 = 3200f + (float)rng.NextDouble() * 1500f, f2 = f1 * 1.47f;
                    float amp = 0.25f + (float)rng.NextDouble() * 0.3f;
                    for (int k = 0; k < Rate / 6 && i + k < n; k++)
                    {
                        float tt = k / (float)Rate;
                        d[i + k] += (Mathf.Sin(2 * Mathf.PI * f1 * tt) + 0.6f * Mathf.Sin(2 * Mathf.PI * f2 * tt)) * Mathf.Exp(-tt * 28f) * amp;
                    }
                }
            }
            return Make("horror_coincount", d);
        });

        /// <summary>형광등·전기가 지직거리는 소리(0.5초).</summary>
        public static AudioClip Buzz() => Cached("buzz", () =>
        {
            float len = 0.5f;
            int n = (int)(Rate * len);
            var d = new float[n];
            var rng = new System.Random(2);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float s = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 120f * t)) * 0.3f + (float)(rng.NextDouble() * 2 - 1) * 0.25f;
                float gate = rng.NextDouble() < 0.0008 ? 0f : 1f;
                d[i] = s * gate * Env(t, 0.01f, 0.08f, len) * 0.6f;
            }
            return Make("horror_buzz", d);
        });

        /// <summary>바닥에 동전 하나가 떨어져 구르는 소리(뒤에서).</summary>
        public static AudioClip CoinDrop() => Cached("coindrop", () =>
        {
            float len = 1.6f;
            int n = (int)(Rate * len);
            var d = new float[n];
            float[] hits = { 0f, 0.22f, 0.38f, 0.5f, 0.58f, 0.64f, 0.69f, 0.73f };
            for (int h = 0; h < hits.Length; h++)
            {
                int start = (int)(hits[h] * Rate);
                float amp = 0.7f * Mathf.Pow(0.75f, h);
                for (int k = 0; k < Rate / 3 && start + k < n; k++)
                {
                    float tt = k / (float)Rate;
                    d[start + k] += (Mathf.Sin(2 * Mathf.PI * 4100f * tt) + 0.5f * Mathf.Sin(2 * Mathf.PI * 6900f * tt)) * Mathf.Exp(-tt * 18f) * amp;
                }
            }
            // 마지막에 빙글빙글 도는 소리
            for (int i = (int)(0.8f * Rate); i < n; i++)
            {
                float t = i / (float)Rate - 0.8f;
                float rate = 8f + 30f * t;
                d[i] += Mathf.Sin(2 * Mathf.PI * 4100f * t) * Mathf.Max(0f, Mathf.Sin(2 * Mathf.PI * rate * t)) * 0.12f * (1f - t / 0.8f);
            }
            return Make("horror_coindrop", d);
        });
    }
}
