using UnityEngine;
using UnityEngine.EventSystems;

namespace Yol.Game
{
    // Left thumb stick. Value: x right, y up, length 0..1.
    public sealed class TouchStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform Knob;
        public float Radius = 90f;
        public Vector2 Value { get; private set; }

        public void OnPointerDown(PointerEventData e) => OnDrag(e);

        public void OnDrag(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out Vector2 local);
            Vector2 v = Vector2.ClampMagnitude(local / Radius, 1f);
            Value = v;
            if (Knob != null) Knob.anchoredPosition = v * Radius;
        }

        public void OnPointerUp(PointerEventData e)
        {
            Value = Vector2.zero;
            if (Knob != null) Knob.anchoredPosition = Vector2.zero;
        }

        void OnDisable() => OnPointerUp(null);
    }
}
