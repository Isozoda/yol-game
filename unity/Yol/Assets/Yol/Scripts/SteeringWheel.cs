using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Yol.Game
{
    // On-screen steering wheel: grab it and turn it round like a real one. It springs back when released.
    public sealed class SteeringWheel : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public const float MaxAngle = 135f;     // degrees of turn for full lock
        const float ReturnSpeed = 420f;         // degrees per second

        public float Angle { get; private set; }            // + is clockwise (right)
        public float Value => Angle / MaxAngle;             // -1 .. +1

        public bool External;                    // the phone's tilt turns it, not a finger
        int _pointer = int.MinValue;
        float _last;

        float PointerAngle(PointerEventData e)
        {
            Vector2 d = e.position - RectTransformUtility.WorldToScreenPoint(e.pressEventCamera, transform.position);
            return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;   // clockwise from straight up
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (_pointer != int.MinValue || External) return;
            _pointer = e.pointerId;
            _last = PointerAngle(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != _pointer || External) return;
            float now = PointerAngle(e);
            Angle = Mathf.Clamp(Angle + Mathf.DeltaAngle(_last, now), -MaxAngle, MaxAngle);
            _last = now;
            Show();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == _pointer) _pointer = int.MinValue;
        }

        void Update()
        {
            if (External || _pointer != int.MinValue || Angle == 0f) return;
            Angle = Mathf.MoveTowards(Angle, 0f, ReturnSpeed * Time.unscaledDeltaTime);
            Show();
        }

        void Show() => transform.localRotation = Quaternion.Euler(0, 0, -Angle);
        public void Show(float angle) { Angle = angle; Show(); }

        void OnDisable() { _pointer = int.MinValue; Angle = 0f; Show(); }

        public static SteeringWheel Create(Transform parent, Vector2 position, float size)
        {
            var img = new GameObject("SteeringWheel", typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.sprite = Icons.Get("wheel") ?? Draw(512);
            img.raycastTarget = true;
            var rt = (RectTransform)img.transform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = new Vector2(size, size);
            return img.gameObject.AddComponent<SteeringWheel>();
        }

        // Leather rim, three spokes, a plain centre hub and a mark at twelve o'clock.
        static Sprite Draw(int s)
        {
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[s * s];
            float c = (s - 1) * 0.5f, R = s * 0.5f - 2f;
            var leather = new Color(0.07f, 0.07f, 0.08f, 0.93f); var silver = new Color(0.78f, 0.80f, 0.84f, 0.95f);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - c) / R, dy = (y - c) / R, d = Mathf.Sqrt(dx * dx + dy * dy);
                    Color col = Color.clear;
                    bool side = Mathf.Abs(dy + 0.02f) < 0.09f && d < 0.84f;
                    bool bottom = Mathf.Abs(dx) < 0.10f && dy < 0f && d < 0.84f;
                    if (side || bottom) col = (side && Mathf.Abs(dy + 0.02f) < 0.025f) || (bottom && Mathf.Abs(dx) < 0.03f) ? silver : leather;
                    if (d > 0.78f && d < 1f) col = d > 0.97f || d < 0.805f ? silver : leather;
                    if (d > 0.80f && d < 0.97f && dy > 0 && Mathf.Abs(dx) < 0.045f) col = new Color(0.85f, 0.12f, 0.10f, 1f);
                    if (d < 0.30f) col = leather;
                    if (d < 0.22f) col = d > 0.19f ? silver : d > 0.14f ? new Color(0.02f, 0.02f, 0.02f, 1f) : new Color(0.13f, 0.13f, 0.15f, 1f);      // a plain hub, no make's badge
                    col.a *= Mathf.Clamp01((1f - d) * R);
                    px[y * s + x] = col;
                }
            t.SetPixels(px);
            t.Apply(false, false);
            return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
