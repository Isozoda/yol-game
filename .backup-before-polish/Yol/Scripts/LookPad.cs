using UnityEngine;
using UnityEngine.EventSystems;

namespace Yol.Game
{
    // Invisible area on the right half of the screen: dragging turns the camera.
    public sealed class LookPad : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        Vector2 _delta;

        public Vector2 ConsumeDelta() { Vector2 d = _delta; _delta = Vector2.zero; return d; }
        public void OnPointerDown(PointerEventData e) { }
        public void OnDrag(PointerEventData e) => _delta += e.delta * (1080f / Mathf.Max(1, Screen.height));
    }
}
