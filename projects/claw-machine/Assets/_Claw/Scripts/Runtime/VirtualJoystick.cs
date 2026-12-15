using UnityEngine;
using UnityEngine.EventSystems;

namespace Claw
{
    /// <summary>모바일용 가상 조이스틱(uGUI).</summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform background;
        public RectTransform handle;
        [Tooltip("핸들 최대 이동 반경(px)")]
        public float radius = 70f;

        public Vector2 Value { get; private set; }

        public void OnPointerDown(PointerEventData e) => OnDrag(e);

        public void OnDrag(PointerEventData e)
        {
            var rt = background != null ? background : (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var local)) return;
            var clamped = Vector2.ClampMagnitude(local, radius);
            Value = clamped / radius;
            if (handle != null) handle.anchoredPosition = clamped;
        }

        public void OnPointerUp(PointerEventData e)
        {
            Value = Vector2.zero;
            if (handle != null) handle.anchoredPosition = Vector2.zero;
        }

        void OnDisable() => Value = Vector2.zero;
    }
}
