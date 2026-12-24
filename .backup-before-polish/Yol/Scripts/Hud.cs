using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Yol.Core;

namespace Yol.Game
{
    // Heads-up display in Tajik (Cyrillic) and the on-screen touch controls.
    public sealed class Hud : MonoBehaviour
    {
        public World World;
        public GameInput Input;
        public static bool ForceTouch;          // show the touch controls on a desktop too (also key T)

        Text _speed, _unit, _hint, _info;
        GameObject _touchRoot, _drivePad, _speedBox;
        Text _enterLabel;
        RectTransform _safe;
        Rect _lastSafe;
        bool _touchShown;

        static Font _font;
        public static Font UiFont
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static RectTransform Panel(Transform parent, string name, Color color)
        {
            var img = new GameObject(name, typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.color = color; img.raycastTarget = false;
            return (RectTransform)img.transform;
        }

        public static Text Label(Transform parent, string text, int size, TextAnchor align, Color color)
        {
            var t = new GameObject("Text", typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(parent, false);
            t.font = UiFont; t.text = text; t.fontSize = size; t.alignment = align; t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.85f); sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        public static Hud Create(World world, GameInput input, Texture ground, Transform parent)
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.transform.SetParent(parent, false);
            }
            var go = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;                                   // constant height: buttons keep their size on wide phones

            var hud = go.AddComponent<Hud>();
            hud.World = world; hud.Input = input;
            var safe = new GameObject("SafeArea", typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(go.transform, false);
            safe.anchorMin = Vector2.zero; safe.anchorMax = Vector2.one; safe.offsetMin = Vector2.zero; safe.offsetMax = Vector2.zero;
            hud._safe = safe;

            // Touch layer first, so everything else draws over it.
            hud.BuildTouch(safe);

            Text title = Label(safe, "Ёл", 54, TextAnchor.UpperLeft, Color.white);
            title.fontStyle = FontStyle.Bold;
            Place(title.rectTransform, new Vector2(0, 1), new Vector2(28, -18), new Vector2(600, 64));
            Text sub = Label(safe, "ноҳияи Шамсиддин Шоҳин · вилояти Хатлон", 24, TextAnchor.UpperLeft, new Color(1, 1, 1, 0.92f));
            Place(sub.rectTransform, new Vector2(0, 1), new Vector2(30, -82), new Vector2(800, 30));
            hud._info = Label(safe, "", 22, TextAnchor.UpperLeft, new Color(1, 1, 1, 0.9f));
            Place(hud._info.rectTransform, new Vector2(0, 1), new Vector2(30, -116), new Vector2(800, 60));

            const float mapSize = 250f;
            Minimap.Create(safe, world, ground, mapSize);
            MapStats st = world.Map.stats;
            Text real = Label(safe, $"Биноҳои воқеӣ (OSM): {st.osmBuildings} · нишонаҳо: {world.Map.places.Length}\nДарахтон аз рӯи акси моҳвора ҷойгир шудаанд", 17, TextAnchor.UpperRight, new Color(1, 1, 1, 0.85f));
            Place(real.rectTransform, new Vector2(1, 1), new Vector2(-24, -(mapSize + 40)), new Vector2(520, 44));

            var box = new GameObject("Speed", typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(safe, false);
            Place(box, new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(300, 120));
            hud._speedBox = box.gameObject;
            hud._speed = Label(box, "0", 84, TextAnchor.LowerCenter, Color.white);
            hud._speed.fontStyle = FontStyle.Bold;
            Place(hud._speed.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(300, 90));
            hud._unit = Label(box, "км/соат", 24, TextAnchor.LowerCenter, new Color(1, 1, 1, 0.9f));
            Place(hud._unit.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(300, 28));

            hud._hint = Label(safe, "", 30, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.6f));
            Place(hud._hint.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 170), new Vector2(900, 40));

            Text credits = Label(safe, "© OpenStreetMap contributors · Sentinel-2 cloudless – s2maps.eu by EOX IT Services GmbH (Contains modified Copernicus Sentinel data 2016) · SRTM · Quaternius (CC0)",
                13, TextAnchor.LowerLeft, new Color(1, 1, 1, 0.6f));
            Place(credits.rectTransform, new Vector2(0, 0), new Vector2(12, 4), new Vector2(1200, 18));
            return hud;
        }

        TouchButton Button(RectTransform parent, string label, Vector2 pos, float size, Color tint, out Text text)
        {
            var img = new GameObject(label, typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.sprite = ProcTextures.Disc(); img.color = new Color(tint.r, tint.g, tint.b, 0.32f); img.raycastTarget = true;
            Place((RectTransform)img.transform, new Vector2(1, 0), pos, new Vector2(size, size));
            var b = img.gameObject.AddComponent<TouchButton>();
            b.Face = img; b.Normal = img.color; b.Pressed = new Color(tint.r, tint.g, tint.b, 0.7f);
            text = Label(img.transform, label, Mathf.RoundToInt(size * 0.2f), TextAnchor.MiddleCenter, Color.white);
            text.fontStyle = FontStyle.Bold;
            var rt = text.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return b;
        }

        void BuildTouch(RectTransform safe)
        {
            var root = new GameObject("Touch", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(safe, false);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = Vector2.zero; root.offsetMax = Vector2.zero;
            _touchRoot = root.gameObject;

            // Right half: drag to look. Transparent, but it must be a raycast target.
            var look = new GameObject("LookPad", typeof(Image)).GetComponent<Image>();
            look.transform.SetParent(root, false);
            look.color = new Color(0, 0, 0, 0);
            var lrt = (RectTransform)look.transform;
            lrt.anchorMin = new Vector2(0.42f, 0); lrt.anchorMax = new Vector2(1, 1); lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
            Input.Look = look.gameObject.AddComponent<LookPad>();

            // Left stick.
            var basePlate = new GameObject("Stick", typeof(Image)).GetComponent<Image>();
            basePlate.transform.SetParent(root, false);
            basePlate.sprite = ProcTextures.Disc(); basePlate.color = new Color(1, 1, 1, 0.16f);
            Place((RectTransform)basePlate.transform, new Vector2(0, 0), new Vector2(70, 60), new Vector2(300, 300));
            ((RectTransform)basePlate.transform).pivot = new Vector2(0.5f, 0.5f);      // TouchStick measures from the pivot
            ((RectTransform)basePlate.transform).anchoredPosition = new Vector2(220, 210);
            var knob = new GameObject("Knob", typeof(Image)).GetComponent<Image>();
            knob.transform.SetParent(basePlate.transform, false);
            knob.sprite = ProcTextures.Disc(); knob.color = new Color(1, 1, 1, 0.5f); knob.raycastTarget = false;
            var krt = (RectTransform)knob.transform;
            krt.anchorMin = krt.anchorMax = krt.pivot = new Vector2(0.5f, 0.5f); krt.sizeDelta = new Vector2(120, 120);
            var stick = basePlate.gameObject.AddComponent<TouchStick>();
            stick.Knob = krt; stick.Radius = 100f;
            Input.Stick = stick;

            // Right-hand buttons. The enter/exit button is always there; the pedals only while driving.
            Input.Enter = Button(root, "САВОР", new Vector2(-70, 400), 150, new Color(0.3f, 0.6f, 1f), out _enterLabel);
            var pad = new GameObject("DrivePad", typeof(RectTransform)).GetComponent<RectTransform>();
            pad.SetParent(root, false);
            pad.anchorMin = Vector2.zero; pad.anchorMax = Vector2.one; pad.offsetMin = Vector2.zero; pad.offsetMax = Vector2.zero;
            _drivePad = pad.gameObject;
            Input.Gas = Button(pad, "ГАЗ", new Vector2(-70, 70), 230, new Color(0.3f, 0.9f, 0.4f), out _);
            Input.Brake = Button(pad, "ТОРМОЗ", new Vector2(-330, 60), 190, new Color(1f, 0.35f, 0.3f), out _);
            Input.Handbrake = Button(pad, "ДАСТӢ", new Vector2(-270, 280), 150, new Color(1f, 0.8f, 0.25f), out _);
            _touchRoot.SetActive(false);
        }

        void Update()
        {
            if (World == null) return;
            // Notch / home-indicator safe area.
            Rect sa = Screen.safeArea;
            if (sa != _lastSafe && Screen.width > 0 && Screen.height > 0)
            {
                _lastSafe = sa;
                _safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
                _safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.tKey.wasPressedThisFrame) ForceTouch = !ForceTouch;
            bool touch = ForceTouch || Application.isMobilePlatform;
            if (touch != _touchShown) { _touchShown = touch; _touchRoot.SetActive(touch); }

            bool driving = World.PlayerCar >= 0;
            if (_drivePad.activeSelf != driving) _drivePad.SetActive(driving);
            if (_speedBox.activeSelf != driving) _speedBox.SetActive(driving);
            _enterLabel.text = driving ? "ФАРОМАДАН" : "САВОР";

            float alt = World.Player.Y;
            string surface = "";
            if (driving)
            {
                CarSim c = World.Cars[World.PlayerCar];
                _speed.text = Mathf.RoundToInt(c.SpeedKmh).ToString();
                surface = c.Surface == Surface.Asphalt ? "асфалт" : c.Surface == Surface.Gravel ? "роҳи шағалӣ" : c.Surface == Surface.Dirt ? "роҳи хокӣ" : "берун аз роҳ";
                _hint.text = World.CanExit ? (touch ? "" : "F — аз мошин фаромадан") : "";
            }
            else _hint.text = World.CanEnter ? (touch ? "Ба мошин савор шавед" : "F — ба мошин савор шудан") : "";
            _info.text = $"Баландӣ: {Mathf.RoundToInt(alt)} м" + (surface != "" ? " · " + surface : "");
        }
    }
}
