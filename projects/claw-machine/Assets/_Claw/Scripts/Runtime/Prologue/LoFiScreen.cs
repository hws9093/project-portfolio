using UnityEngine;

namespace Claw
{
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(250)] // Sample the scene after the player camera and flashlight have moved.
    public sealed class LoFiScreen : MonoBehaviour
    {
        [Min(1)] public int targetHeight = 240;
        [Range(8f, 10f)] public float refreshRate = 9f;
        public Renderer picture;
        public TextMesh timestamp;

        public const string InitialTimestamp = "03:12:47";
        const int StartSeconds = 3 * 3600 + 12 * 60 + 47;
        static readonly int MainTex = Shader.PropertyToID("_MainTex");
        static readonly int SourceSize = Shader.PropertyToID("_SourceSize");
        static readonly int SignalTime = Shader.PropertyToID("_SignalTime");

        Camera _camera;
        RenderTexture _frame;
        MaterialPropertyBlock _signal;
        float _startedAt;
        float _nextFrame;
        int _displayedSecond = -1;

        void OnEnable()
        {
            _camera = GetComponent<Camera>();
            _camera.enabled = false;
            _startedAt = _nextFrame = Time.unscaledTime;
        }

        void LateUpdate()
        {
            float now = Time.unscaledTime;
            if (picture == null || !picture.enabled || now < _nextFrame) return;
            float interval = 1f / refreshRate;
            _nextFrame += interval;
            if (_nextFrame <= now) _nextFrame = now + interval;
            RenderFeed(now - _startedAt);
        }

        public void RenderFeed(float elapsed)
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            if (_frame == null)
            {
                int width = Mathf.RoundToInt(targetHeight * (4f / 3f));
                _frame = new RenderTexture(width, targetHeight, 24, RenderTextureFormat.ARGB32)
                {
                    name = "CCTV CAM 03",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    antiAliasing = 1,
                    hideFlags = HideFlags.DontSave
                };
                _signal = new MaterialPropertyBlock();
                _signal.SetTexture(MainTex, _frame);
                _signal.SetVector(SourceSize, new Vector4(width, targetHeight, 1f / width, 1f / targetHeight));
            }

            var previousTarget = _camera.targetTexture;
            var previousActive = RenderTexture.active;
            bool wasHidden = picture.forceRenderingOff;
            try
            {
                picture.forceRenderingOff = true; // The feed must never sample its own render target.
                _camera.targetTexture = _frame;
                _camera.aspect = 4f / 3f;
                _camera.Render();
            }
            finally
            {
                _camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                picture.forceRenderingOff = wasHidden;
            }

            _signal.SetFloat(SignalTime, elapsed);
            picture.SetPropertyBlock(_signal);
            int second = (StartSeconds + Mathf.FloorToInt(elapsed)) % 86400;
            if (timestamp != null && _displayedSecond != second)
            {
                timestamp.text = $"{second / 3600:00}:{second / 60 % 60:00}:{second % 60:00}";
                _displayedSecond = second;
            }
        }

        void OnDisable() => ReleaseFeed();

        public void ReleaseFeed()
        {
            if (_frame == null) return;
            if (picture != null) picture.SetPropertyBlock(null);
            _frame.Release();
            if (Application.isPlaying) Destroy(_frame);
            else DestroyImmediate(_frame);
            _frame = null;
            _signal = null;
            _displayedSecond = -1;
            if (timestamp != null) timestamp.text = InitialTimestamp;
        }
    }
}
