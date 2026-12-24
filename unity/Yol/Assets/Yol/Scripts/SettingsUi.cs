using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Yol.Game
{
    // The two pop-up windows: controls (steering, sound, buzz) and physics (sport or drift).
    public sealed class SettingsUi : MonoBehaviour
    {
        public static SettingsUi Instance { get; private set; }
        GameObject _controls, _physics;
        readonly List<System.Action> _refresh = new List<System.Action>();
        static readonly Color Green = new Color(0.12f, 0.72f, 0.22f), Idle = new Color(0.25f, 0.25f, 0.27f, 0.0f), Ink = new Color(0.14f, 0.14f, 0.16f);

        public static SettingsUi Create(RectTransform safe)
        {
            var go = new GameObject("SettingsUi", typeof(RectTransform));
            go.transform.SetParent(safe, false);
            GarageUi.Place((RectTransform)go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Fill((RectTransform)go.transform);
            var s = go.AddComponent<SettingsUi>();
            Instance = s;
            s._controls = s.Window("ИДОРА", 940, 520);
            s._physics = s.Window("ФИЗИКА", 940, 520);
            s.BuildControls(s._controls.transform.Find("Panel"));
            s.BuildPhysics(s._physics.transform.Find("Panel"));
            Settings.Changed += s.Refresh;
            s.Close();
            return s;
        }

        void OnDestroy() { Settings.Changed -= Refresh; if (Instance == this) Instance = null; }

        static void Fill(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        public static void OpenControls() { if (Instance != null) { Instance.Close(); Instance._controls.SetActive(true); Instance.Refresh(); } }
        public static void OpenPhysics() { if (Instance != null) { Instance.Close(); Instance._physics.SetActive(true); Instance.Refresh(); } }
        public static bool IsOpen => Instance != null && (Instance._controls.activeSelf || Instance._physics.activeSelf);
        public void Close() { _controls.SetActive(false); _physics.SetActive(false); }

        // A grey window with a dark title strip and a red close button, over a dimmed screen.
        GameObject Window(string title, float w, float h)
        {
            var dim = new GameObject(title, typeof(Image)).GetComponent<Image>();
            dim.transform.SetParent(transform, false);
            dim.color = new Color(0, 0, 0, 0.55f); dim.raycastTarget = true;
            Fill((RectTransform)dim.transform);
            dim.gameObject.AddComponent<Button>().onClick.AddListener(Close);
            var panel = UiKit.Box(dim.transform, "Panel", new Color(0.78f, 0.78f, 0.79f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, h), true);
            var strip = UiKit.Box(panel.transform, "Title", new Color(0.36f, 0.36f, 0.38f), new Vector2(0.5f, 1), new Vector2(0, -22), new Vector2(w, 44));
            Text t = Hud.Label(strip.transform, title, 24, TextAnchor.MiddleCenter, Color.white); t.fontStyle = FontStyle.Bold;
            Fill(t.rectTransform);
            var x = UiKit.RoundButton(panel.transform, "Close", Icons.Get("close"), 42, new Vector2(1, 1), new Vector2(-28, -22), new Color(1, 1, 1, 0.9f), 1f);
            x.color = new Color(0.82f, 0.18f, 0.16f);
            x.gameObject.AddComponent<Button>().onClick.AddListener(Close);
            Text name = Hud.Label(panel.transform, "ЁЛ", 78, TextAnchor.MiddleCenter, Color.white); name.fontStyle = FontStyle.Bold;
            var o = name.gameObject.AddComponent<Outline>(); o.effectColor = Color.black; o.effectDistance = new Vector2(3, -3);
            GarageUi.Place(name.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(w, 100));
            return dim.gameObject;
        }

        // A choice: a round picture with a label below. The picked one has a green ring.
        void Choice(Transform parent, Sprite icon, string label, Vector2 pos, System.Func<bool> picked, System.Action pick)
        {
            var b = UiKit.RoundButton(parent, label, icon, 118, new Vector2(0.5f, 0.5f), pos, Idle, 0f);
            UiKit.IconOf(b).color = Ink;
            b.gameObject.AddComponent<Button>().onClick.AddListener(() => pick());
            Text t = Hud.Label(b.transform, label, 25, TextAnchor.MiddleCenter, Ink); t.fontStyle = FontStyle.Bold;
            var sh = t.GetComponent<Shadow>(); if (sh != null) Destroy(sh);
            GarageUi.Place(t.rectTransform, new Vector2(0.5f, 0), new Vector2(0, -26), new Vector2(240, 36));
            Image ring = UiKit.RingOf(b);
            _refresh.Add(() => { ring.color = picked() ? Green : Idle; });
        }

        void BuildControls(Transform p)
        {
            Choice(p, Icons.Get("steering"), "РУЛЬ", new Vector2(-330, -70), () => !Settings.Tilt, () => Settings.Tilt = false);
            Choice(p, Icons.Get("phone-rotate-landscape"), "МОИЛ", new Vector2(-170, -70), () => Settings.Tilt, () => Settings.Tilt = true);
            var line = UiKit.Box(p, "Line", new Color(0.1f, 0.1f, 0.1f), new Vector2(0.5f, 0.5f), new Vector2(0, -70), new Vector2(4, 250));
            Choice(p, Icons.Get("volume-high"), "ОВОЗ", new Vector2(140, -70), () => Settings.Sound, () => Settings.Sound = !Settings.Sound);
            Choice(p, Icons.Get("vibrate"), "ЛАРЗИШ", new Vector2(300, -70), () => Settings.Vibrate, () => { Settings.Vibrate = !Settings.Vibrate; if (Settings.Vibrate) Haptics.Pulse(60); });
        }

        void BuildPhysics(Transform p)
        {
            Choice(p, Icons.Get("speedometer"), "СПОРТ", new Vector2(-110, -70), () => !Settings.Drift, () => Settings.Drift = false);
            Choice(p, Icons.Get("car-esp"), "ДРИФТ", new Vector2(110, -70), () => Settings.Drift, () => Settings.Drift = true);
        }

        void Refresh() { foreach (var r in _refresh) r(); }
    }
}
