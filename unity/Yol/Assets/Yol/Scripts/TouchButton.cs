using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Yol.Game
{
    // A round on-screen button that can be held (GAS) or tapped (enter / exit).
    public sealed class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Image Face;
        public Color Normal = new Color(1, 1, 1, 0.28f), Pressed = new Color(1, 1, 1, 0.6f);
        public bool Held { get; private set; }
        bool _pressed;

        public bool ConsumePressed() { bool p = _pressed; _pressed = false; return p; }

        public void OnPointerDown(PointerEventData e) { Held = true; _pressed = true; Paint(); }
        public void OnPointerUp(PointerEventData e) { Held = false; Paint(); }
        public void OnPointerExit(PointerEventData e) { Held = false; Paint(); }
        void OnDisable() { Held = false; _pressed = false; Paint(); }
        void Paint() { if (Face != null) Face.color = Held ? Pressed : Normal; }
    }
}
