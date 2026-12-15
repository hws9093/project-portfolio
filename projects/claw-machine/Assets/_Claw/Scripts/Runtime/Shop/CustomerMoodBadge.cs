using UnityEngine;

namespace Claw
{
    public sealed class CustomerMoodBadge : MonoBehaviour
    {
        enum Mood { Joy, Sigh, Angry, Surprise }
        static readonly Sprite[] Icons = new Sprite[4];
        SpriteRenderer _icon;
        TextMesh _text;
        Transform _camera;
        float _expires;

        public void Initialize(Font font, Transform camera)
        {
            _camera = camera;
            _icon = gameObject.AddComponent<SpriteRenderer>();
            var label = new GameObject("말풍선 글자");
            label.transform.SetParent(transform, false);
            label.transform.localPosition = new Vector3(0f, -0.23f, -0.01f);
            _text = label.AddComponent<TextMesh>();
            if (font != null)
            {
                _text.font = font;
                label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
            _text.anchor = TextAnchor.MiddleCenter;
            _text.fontSize = 38;
            _text.characterSize = 0.034f;
            _text.color = Color.white;
            gameObject.SetActive(false);
        }

        public void Show(CustomerGesture gesture, string message)
        {
            bool visible = message.Length > 0 || gesture is CustomerGesture.Clap or CustomerGesture.Celebrate
                or CustomerGesture.Sigh or CustomerGesture.Hit or CustomerGesture.Angry;
            if (!visible)
            {
                gameObject.SetActive(false);
                return;
            }
            var mood = gesture switch
            {
                CustomerGesture.Clap or CustomerGesture.Celebrate => Mood.Joy,
                CustomerGesture.Sigh => Mood.Sigh,
                CustomerGesture.Hit or CustomerGesture.Angry => Mood.Angry,
                _ => Mood.Surprise
            };
            float duration = gesture == CustomerGesture.Angry ? float.PositiveInfinity :
                gesture == CustomerGesture.Idle ? 5f : Mathf.Max(1.15f, CustomerPose.Duration(gesture));
            ShowIcon(mood, message, duration);
        }

        void ShowIcon(Mood mood, string message, float seconds)
        {
            _icon.sprite = Icons[(int)mood] ??= CreateIcon(mood);
            _text.text = message;
            _text.gameObject.SetActive(message.Length > 0);
            _expires = Time.time + seconds;
            gameObject.SetActive(true);
            FaceCamera();
        }

        public void Slam(Transform parent)
        {
            transform.SetParent(parent, true);
            _text.gameObject.SetActive(false);
            _icon.sprite = Icons[(int)Mood.Angry] ??= CreateIcon(Mood.Angry);
            _expires = float.PositiveInfinity;
            gameObject.SetActive(true);
            Object.Destroy(gameObject, 0.55f);
        }

        public void FaceCamera()
        {
            if (_camera != null && transform.rotation != _camera.rotation)
                transform.rotation = _camera.rotation;
        }

        void LateUpdate()
        {
            if (Time.time >= _expires) gameObject.SetActive(false);
            else FaceCamera();
        }

        static Sprite CreateIcon(Mood mood)
        {
            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = $"손님 {mood}", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[size * size];
            Color32 outline = new(47, 36, 52, 255), paper = new(255, 247, 225, 255);
            Color32 ink = mood switch
            {
                Mood.Joy => new Color32(176, 41, 83, 255),
                Mood.Sigh => new Color32(38, 110, 155, 255),
                Mood.Angry => new Color32(181, 43, 43, 255),
                _ => new Color32(119, 64, 29, 255)
            };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                float r = p.magnitude;
                if (r > 0.95f) continue;
                pixels[y * size + x] = r > 0.84f ? outline : Glyph(mood, p) ? ink : paper;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 131f);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        static bool Glyph(Mood mood, Vector2 p)
        {
            if (mood == Mood.Joy)
            {
                p = p * 1.75f + new Vector2(0, -0.21f);
                float v = p.sqrMagnitude - 0.65f;
                return v * v * v < p.x * p.x * p.y * p.y * p.y;
            }
            if (mood == Mood.Sigh)
                return (p + Vector2.up * 0.18f).sqrMagnitude < 0.30f * 0.30f ||
                    (p.y >= -0.13f && Mathf.Abs(p.x) < (0.56f - p.y) * 0.45f);
            if (mood == Mood.Angry)
            {
                // Four inward-facing corners form the anger mark, with a clear center.
                p = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
                return (Mathf.Abs(p.x - 0.18f) < 0.065f && p.y > 0.17f && p.y < 0.52f) ||
                    (Mathf.Abs(p.y - 0.18f) < 0.065f && p.x > 0.17f && p.x < 0.52f);
            }
            return (Mathf.Abs(p.x) < 0.10f && p.y > -0.12f && p.y < 0.54f) ||
                (p + Vector2.up * 0.36f).sqrMagnitude < 0.11f * 0.11f;
        }
    }
}
