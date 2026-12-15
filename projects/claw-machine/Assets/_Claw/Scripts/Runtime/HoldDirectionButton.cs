using UnityEngine;
using UnityEngine.EventSystems;

namespace Claw
{
    public class HoldDirectionButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        int? _pointerId;
        public bool Held => _pointerId.HasValue;

        public void OnPointerDown(PointerEventData e)
        {
            if (!Held && e.button == PointerEventData.InputButton.Left)
                _pointerId = e.pointerId;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (_pointerId == e.pointerId) _pointerId = null;
        }

        public void OnPointerExit(PointerEventData e) => OnPointerUp(e);
        void OnDisable() => _pointerId = null;

        void OnApplicationFocus(bool focused)
        {
            if (!focused) _pointerId = null;
        }
    }
}
