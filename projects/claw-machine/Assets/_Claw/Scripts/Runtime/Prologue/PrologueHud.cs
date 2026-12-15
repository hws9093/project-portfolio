using UnityEngine;
using UnityEngine.UI;

namespace Claw
{
    /// <summary>
    /// 새벽 프롤로그 화면 표시. 낮 매장의 오락실 HUD 대신 최소한만 보여 준다:
    /// 아래 자막, 왼쪽 위 할 일, 가운데 위 알아챔 게이지, 오른쪽 아래 기계 정보, 화면 전체 어둡게, 가운데 큰 글자.
    /// </summary>
    public class PrologueHud : MonoBehaviour
    {
        public Text subtitle;
        public Text objective;
        public Text info;
        public Text title;
        public Text hint;
        public GameObject gaugeRoot;
        public Image gaugeFill;
        public Text gaugeLabel;
        public Image fade;

        float _subtitleUntil;
        float _fadeTarget, _fadeSpeed = 1f;

        public float FadeAlpha => fade != null ? fade.color.a : 0f;

        public void Say(string text, float seconds)
        {
            if (subtitle == null) return;
            subtitle.text = text;
            _subtitleUntil = Time.time + seconds;
        }

        public void SetObjective(string text)
        {
            if (objective != null) objective.text = string.IsNullOrEmpty(text) ? "" : "· " + text;
        }

        public void SetInfo(string text)
        {
            if (info != null) info.text = text ?? "";
        }

        public void SetHint(string text)
        {
            if (hint != null) hint.text = text ?? "";
        }

        public void SetTitle(string text)
        {
            if (title != null) title.text = text ?? "";
        }

        public void SetGauge(bool visible, float value, bool active)
        {
            if (gaugeRoot != null && gaugeRoot.activeSelf != visible) gaugeRoot.SetActive(visible);
            if (!visible) return;
            if (gaugeFill != null)
            {
                gaugeFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
                // 오를수록 진한 빨강, 볼 때는 깜빡이듯 밝게
                var c = Color.Lerp(new Color(0.55f, 0.1f, 0.1f, 0.85f), new Color(1f, 0.05f, 0.05f, 1f), value);
                if (active) c = Color.Lerp(c, Color.white, 0.25f + 0.25f * Mathf.Sin(Time.time * 12f));
                gaugeFill.color = c;
            }
            if (gaugeLabel != null) gaugeLabel.color = new Color(1f, 1f, 1f, active ? 0.95f : 0.55f);
        }

        /// <summary>화면을 alpha까지 seconds초 동안 어둡게(0이면 즉시).</summary>
        public void FadeTo(float alpha, float seconds)
        {
            _fadeTarget = Mathf.Clamp01(alpha);
            if (seconds <= 0f)
            {
                SetFade(_fadeTarget);
                _fadeSpeed = 1f;
            }
            else _fadeSpeed = Mathf.Abs(_fadeTarget - FadeAlpha) / seconds;
        }

        void SetFade(float a)
        {
            if (fade == null) return;
            var c = fade.color;
            c.a = a;
            fade.color = c;
            fade.raycastTarget = false;
        }

        void Update()
        {
            if (subtitle != null && subtitle.text.Length > 0 && Time.time > _subtitleUntil) subtitle.text = "";
            if (fade != null && !Mathf.Approximately(FadeAlpha, _fadeTarget))
                SetFade(Mathf.MoveTowards(FadeAlpha, _fadeTarget, _fadeSpeed * Time.deltaTime));
        }
    }
}
