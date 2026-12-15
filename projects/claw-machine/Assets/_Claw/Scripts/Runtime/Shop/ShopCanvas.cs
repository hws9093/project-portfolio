using System;
using UnityEngine;
using UnityEngine.UI;

namespace Claw
{
    internal sealed class ShopCanvas
    {
        internal static readonly Color Ink = new(0.91f, 0.92f, 0.94f);
        internal static readonly Color Muted = new(0.68f, 0.74f, 0.79f);
        internal static readonly Color Accent = new(0.58f, 0.94f, 0.81f);
        internal static readonly Color Warning = new(1f, 0.80f, 0.40f);
        static readonly Color Panel = new(0.055f, 0.075f, 0.10f, 0.97f);
        static readonly Color ButtonColor = new(0.14f, 0.24f, 0.27f);

        readonly Font _font;
        public Canvas Canvas { get; }

        public ShopCanvas(Transform parent, Font font)
        {
            _font = font;
            var root = new GameObject("매장 UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(parent, false);
            Canvas = root.GetComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
        }

        public RectTransform Root => (RectTransform)Canvas.transform;

        public static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 size, Vector2 offset)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
            return rect;
        }

        public static void Fill(RectTransform rect, int padding = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * padding;
            rect.offsetMax = Vector2.one * -padding;
        }

        public static Image Paint(RectTransform rect, Color color, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        public Text Label(Transform parent, string label, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var text = Box(parent, "글자", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = label;
            return text;
        }

        public static VerticalLayoutGroup Column(RectTransform rect, int padding = 0, float spacing = 10f)
        {
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        public static void Height(Component item, float height)
        {
            item.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        }

        public RectTransform Backdrop(string name, float opacity)
        {
            var rect = Box(Root, name, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Fill(rect);
            Paint(rect, new Color(0.012f, 0.018f, 0.032f, opacity), true);
            return rect;
        }

        public RectTransform Card(Transform parent, float width, float height)
        {
            var card = Box(parent, "패널", new Vector2(0.5f, 0.5f), new Vector2(width, height), Vector2.zero);
            Paint(card, Panel, true);
            return card;
        }

        public Button Button(Transform parent, string label, Action action)
        {
            var rect = Box(parent, label, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var image = Paint(rect, ButtonColor, true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(0.78f, 1f, 0.9f);
            colors.disabledColor = new Color(0.52f, 0.58f, 0.6f);
            button.colors = colors;
            Fill(Label(rect, label, 17, Ink, TextAnchor.MiddleCenter).rectTransform, 6);
            button.interactable = action != null;
            if (action != null) button.onClick.AddListener(() => action());
            Height(button, 44);
            return button;
        }

        public static void Remove(ref RectTransform rect)
        {
            if (rect == null) return;
            rect.gameObject.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(rect.gameObject);
            else UnityEngine.Object.DestroyImmediate(rect.gameObject);
            rect = null;
        }
    }
}
