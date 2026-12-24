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

        Text _hint, _info, _credits;
        float _t0 = -1f;
        Gauge _gauge;
        readonly System.Collections.Generic.List<GameObject> _chrome = new System.Collections.Generic.List<GameObject>();
        GameObject _touchRoot, _drivePad, _speedBox, _footPad, _shopBtn; Text _shopLabel;
        Text _enterLabel, _viewLabel, _gearLabel;
        GameObject _stickObject, _calibrate;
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

            if (System.Environment.GetEnvironmentVariable("YOL_TOUCH") == "1") ForceTouch = true;
            var hud = go.AddComponent<Hud>();
            hud.World = world; hud.Input = input;
            var safe = new GameObject("SafeArea", typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(go.transform, false);
            safe.anchorMin = Vector2.zero; safe.anchorMax = Vector2.one; safe.offsetMin = Vector2.zero; safe.offsetMax = Vector2.zero;
            hud._safe = safe;

            // Touch layer first, so everything else draws over it.
            hud.BuildTouch(safe);

            GarageUi.Create(safe, world);
            MenuUi.Create(safe, world);
            hud._info = Label(safe, "", 1, TextAnchor.UpperLeft, Color.clear);      // (no longer shown; kept so the HUD code stays simple)

            const float mapSize = 210f;
            hud._chrome.Add(Minimap.Create(safe, world, ground, mapSize).gameObject);
            var mm = hud._chrome[hud._chrome.Count - 1];
            GarageUi.Place((RectTransform)mm.transform, new Vector2(0, 1), new Vector2(20, -(BarH + 16)), new Vector2(mapSize, mapSize));      // under the bar, left

            hud._gauge = Gauge.Create(safe, 300f);
            hud._speedBox = hud._gauge.gameObject;

            hud.BuildBar(safe);
            hud._hint = Label(safe, "", 30, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.6f));
            Place(hud._hint.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 260), new Vector2(900, 40));

            hud._credits = Label(safe, "© OpenStreetMap contributors · Sentinel-2 cloudless – s2maps.eu by EOX IT Services GmbH (Contains modified Copernicus Sentinel data 2016) · SRTM · Quaternius (CC0) · People: Renderpeople (Sketchfab, CC BY) · Hyundai Elantra N: geyges (Sketchfab, Free Standard) · Mercedes G-class: Lexyc16 (Sketchfab, CC BY) · BMW M5: Res1n (Sketchfab, CC BY) · BMW X7: Ddiaz Design (Sketchfab, CC BY-NC-SA) · Wheel: DailyArt (Sketchfab, CC BY-NC) · Driver: Mike Alger (Sketchfab, CC BY) · Motorcycle Honda CB750: Alex.Ka. (Sketchfab, CC BY)",
                10, TextAnchor.LowerLeft, new Color(1, 1, 1, 0.6f));
            Place(hud._credits.rectTransform, new Vector2(0, 0), new Vector2(12, 4), new Vector2(1800, 16));
            SettingsUi.Create(safe);                      // last, so the windows lie over everything
            Settings.Apply();
            return hud;
        }

        readonly System.Collections.Generic.Dictionary<TouchButton, Image> IconImage = new System.Collections.Generic.Dictionary<TouchButton, Image>();


        public const float BarH = 92f;
        GameObject _bar, _viewBtn; Text _cash, _clock;
        Image _soundBtn, _buzzBtn;

        // The strip along the top: two text buttons on the left, round picture buttons on the right.
        void BuildBar(RectTransform safe)
        {
            var strip = new GameObject("Bar", typeof(Image)).GetComponent<Image>();
            strip.transform.SetParent(safe, false); strip.color = new Color(0.09f, 0.09f, 0.1f, 0.90f); strip.raycastTarget = true;
            var srt = (RectTransform)strip.transform;
            srt.anchorMin = new Vector2(0, 1); srt.anchorMax = Vector2.one; srt.pivot = new Vector2(0.5f, 1);
            srt.offsetMin = new Vector2(-300, -BarH); srt.offsetMax = new Vector2(300, 0);
            _bar = strip.gameObject;
            var controls = UiKit.Box(srt, "Controls", new Color(0.17f, 0.17f, 0.19f), new Vector2(0, 0.5f), new Vector2(330, 0), new Vector2(200, 62), true);
            Text c1 = Label(controls.transform, "ИДОРА", 30, TextAnchor.MiddleCenter, Color.white); c1.fontStyle = FontStyle.Bold; GarageUi.Place(c1.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 62));
            controls.gameObject.AddComponent<Button>().onClick.AddListener(SettingsUi.OpenControls);
            var physics = UiKit.Box(srt, "Physics", new Color(0.17f, 0.17f, 0.19f), new Vector2(0, 0.5f), new Vector2(550, 0), new Vector2(200, 62), true);
            Text c2 = Label(physics.transform, "ФИЗИКА", 30, TextAnchor.MiddleCenter, Color.white); c2.fontStyle = FontStyle.Bold; GarageUi.Place(c2.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 62));
            physics.gameObject.AddComponent<Button>().onClick.AddListener(SettingsUi.OpenPhysics);

            _cash = Label(srt, "", 32, TextAnchor.MiddleLeft, new Color(1f, 0.9f, 0.3f)); _cash.fontStyle = FontStyle.Bold;
            GarageUi.Place(_cash.rectTransform, new Vector2(0, 0.5f), new Vector2(790, 0), new Vector2(360, 50));

            _clock = Label(srt, "", 32, TextAnchor.MiddleLeft, Color.white); _clock.fontStyle = FontStyle.Bold;
            GarageUi.Place(_clock.rectTransform, new Vector2(0, 0.5f), new Vector2(1160, 0), new Vector2(160, 50));

            Color ring = new Color(1, 1, 1, 0.85f);
            var pause = UiKit.RoundButton(srt, "Pause", Icons.Get("pause"), 68, new Vector2(1, 0.5f), new Vector2(-340, 0), ring);
            pause.gameObject.AddComponent<Button>().onClick.AddListener(() => MenuUi.Instance.ShowModes());
            _buzzBtn = UiKit.RoundButton(srt, "Buzz", Icons.Get("vibrate"), 68, new Vector2(1, 0.5f), new Vector2(-422, 0), ring);
            _buzzBtn.gameObject.AddComponent<Button>().onClick.AddListener(() => { Settings.Vibrate = !Settings.Vibrate; if (Settings.Vibrate) Haptics.Pulse(60); });
            _soundBtn = UiKit.RoundButton(srt, "Sound", Icons.Get("volume-high"), 68, new Vector2(1, 0.5f), new Vector2(-504, 0), ring);
            _soundBtn.gameObject.AddComponent<Button>().onClick.AddListener(() => Settings.Sound = !Settings.Sound);
            var cam = UiKit.RoundButton(srt, "View", Icons.Camera(0), 68, new Vector2(1, 0.5f), new Vector2(-586, 0), ring);
            var tb = cam.gameObject.AddComponent<TouchButton>(); tb.Face = cam; tb.Normal = cam.color; tb.Pressed = new Color(0.3f, 0.3f, 0.35f, 0.9f);
            Input.View = tb; _viewBtn = cam.gameObject;
            Settings.Changed += BarIcons; BarIcons();
        }

        void BarIcons()
        {
            if (_soundBtn != null) UiKit.IconOf(_soundBtn).sprite = Icons.Get(Settings.Sound ? "volume-high" : "volume-off");
            if (_buzzBtn != null) UiKit.IconOf(_buzzBtn).sprite = Icons.Get(Settings.Vibrate ? "vibrate" : "vibrate-off");
        }
        void OnDestroy() { Settings.Changed -= BarIcons; }

        TouchButton Button(RectTransform parent, string label, Vector2 pos, float size, Color tint, out Text text, Sprite icon = null)
        {
            var img = new GameObject(label, typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.sprite = ProcTextures.Disc(); img.color = new Color(tint.r * 0.75f, tint.g * 0.75f, tint.b * 0.75f, 0.50f); img.raycastTarget = true;
            Place((RectTransform)img.transform, new Vector2(1, 0), pos, new Vector2(size, size));
            var b = img.gameObject.AddComponent<TouchButton>();
            b.Face = img; b.Normal = img.color; b.Pressed = new Color(tint.r, tint.g, tint.b, 0.7f);
            var ring = new GameObject("Ring", typeof(Image)).GetComponent<Image>();
            ring.transform.SetParent(img.transform, false);
            ring.sprite = ProcTextures.Ring(); ring.color = new Color(1, 1, 1, 0.45f); ring.raycastTarget = false;
            var ringRt = (RectTransform)ring.transform;
            ringRt.anchorMin = Vector2.zero; ringRt.anchorMax = Vector2.one; ringRt.offsetMin = Vector2.zero; ringRt.offsetMax = Vector2.zero;
            if (icon != null)
            {
                var pic = new GameObject("Icon", typeof(Image)).GetComponent<Image>();
                pic.transform.SetParent(img.transform, false);
                pic.sprite = icon; pic.color = Color.white; pic.raycastTarget = false;
                var prt = (RectTransform)pic.transform;
                prt.anchorMin = new Vector2(0.14f, 0.14f); prt.anchorMax = new Vector2(0.86f, 0.86f); prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
                IconImage[b] = pic;
                label = "";
            }
            text = Label(img.transform, label, Mathf.RoundToInt(size * 0.2f), TextAnchor.MiddleCenter, Color.white);
            text.fontStyle = FontStyle.Bold;
            var rt = text.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(14, 0); rt.offsetMax = new Vector2(-14, 0);
            // Long Tajik words shrink to fit inside their circle.
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true; text.resizeTextMinSize = 12; text.resizeTextMaxSize = text.fontSize;
            return b;
        }

        static TouchButton Pedal(RectTransform parent, string label, Vector2 pos, Vector2 size, int bars)
        {
            var img = new GameObject("Pedal", typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.sprite = Gauge.Pedal((int)size.x, (int)size.y, bars); img.raycastTarget = true;
            img.color = new Color(1, 1, 1, 0.70f);
            Place((RectTransform)img.transform, new Vector2(1, 0), pos, size);
            var b = img.gameObject.AddComponent<TouchButton>();
            b.Face = img; b.Normal = img.color; b.Pressed = new Color(1f, 0.85f, 0.35f, 1f);
            Text t = Label(img.transform, label, 24, TextAnchor.LowerCenter, Color.white);
            t.fontStyle = FontStyle.Bold;
            Place(t.rectTransform, new Vector2(0.5f, 0), new Vector2(0, -34), new Vector2(size.x, 30));
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (label.Contains("\n")) { t.rectTransform.anchoredPosition = new Vector2(0, size.y + 6); t.alignment = TextAnchor.LowerCenter; }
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
            _stickObject = basePlate.gameObject;

            // Right-hand buttons. The enter/exit button is always there; the pedals only while driving.
            Input.Enter = Button(root, "САВОР", new Vector2(-105, 436), 112, new Color(0.3f, 0.6f, 1f), out _enterLabel, Icons.DoorIn);
            var pad = new GameObject("DrivePad", typeof(RectTransform)).GetComponent<RectTransform>();
            pad.SetParent(root, false);
            pad.anchorMin = Vector2.zero; pad.anchorMax = Vector2.one; pad.offsetMin = Vector2.zero; pad.offsetMax = Vector2.zero;
            _drivePad = pad.gameObject;
            Input.Wheel = SteeringWheel.Create(pad, new Vector2(250, 240), 390f);
            Input.Gas = Pedal(pad, "", new Vector2(-60, 46), new Vector2(180, 370), 9);
            Input.Brake = Pedal(pad, "", new Vector2(-280, 46), new Vector2(190, 200), 4);
            var cal = GarageUi.MakeButton(pad, "", new Color(0.1f, 0.1f, 0.12f, 0.7f), 22, out _);
            GarageUi.Place((RectTransform)cal.transform, new Vector2(0, 0), new Vector2(250, 470), new Vector2(84, 84));
            var calIcon = new GameObject("Icon", typeof(Image)).GetComponent<Image>();
            calIcon.transform.SetParent(cal.transform, false); calIcon.sprite = Icons.Target; calIcon.raycastTarget = false;
            var cir = (RectTransform)calIcon.transform; cir.anchorMin = new Vector2(0.1f, 0.1f); cir.anchorMax = new Vector2(0.9f, 0.9f); cir.offsetMin = cir.offsetMax = Vector2.zero;
            cal.onClick.AddListener(() => Input.Calibrate());
            _calibrate = cal.gameObject;
            Input.Handbrake = Button(pad, "ДАСТӢ", new Vector2(-100, 586), 120, new Color(1f, 0.55f, 0.15f), out _, Icons.Handbrake);
            Input.Gear = Button(pad, "D", new Vector2(-250, 436), 112, new Color(0.4f, 0.7f, 1f), out _gearLabel);
            Input.Horn = Button(pad, "ТУТ", new Vector2(-250, 566), 96, new Color(1f, 0.85f, 0.2f), out _);
            var foot = new GameObject("FootPad", typeof(RectTransform)).GetComponent<RectTransform>();
            foot.SetParent(root, false);
            foot.anchorMin = Vector2.zero; foot.anchorMax = Vector2.one; foot.offsetMin = Vector2.zero; foot.offsetMax = Vector2.zero;
            _footPad = foot.gameObject;
            Input.Punch = Button(foot, "МУШТ", new Vector2(-50, 70), 160, new Color(1f, 0.35f, 0.3f), out _, Icons.Get("fist"));
            Input.Kick = Button(foot, "ЛАГАД", new Vector2(-240, 90), 124, new Color(1f, 0.55f, 0.25f), out _, Icons.Get("kick"));
            Input.Shop = Button(root, "ДОХИЛ", new Vector2(-70, 420), 124, new Color(0.3f, 0.9f, 0.4f), out _shopLabel);
            _shopBtn = Input.Shop.gameObject;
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

            if (_t0 < 0) _t0 = Time.unscaledTime;
            if (_credits != null) { bool showC = World.Mode == GameMode.Menu || Time.unscaledTime - _t0 < 12f; if (_credits.gameObject.activeSelf != showC) _credits.gameObject.SetActive(showC); }
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.tKey.wasPressedThisFrame) ForceTouch = !ForceTouch;
            bool touch = (ForceTouch || Application.isMobilePlatform) && World.Mode != GameMode.Menu;
            if (touch != _touchShown) { _touchShown = touch; _touchRoot.SetActive(touch); }

            bool inMenu = World.Mode == GameMode.Menu, parking = World.Mode == GameMode.Parking;
            foreach (GameObject o in _chrome) if (o.activeSelf == (inMenu || parking)) o.SetActive(!inMenu && !parking);      // a clean screen while parking
            if (_bar.activeSelf == inMenu) _bar.SetActive(!inMenu);
            if (inMenu) { _hint.text = ""; _info.text = ""; _speedBox.SetActive(false); return; }
            _cash.text = World.Money + " сомонӣ";
            { int hm = Mathf.FloorToInt(World.Hour * 60f); _clock.text = (hm / 60 % 24).ToString("00") + ":" + (hm % 60).ToString("00"); }
            if (_viewBtn.activeSelf != (World.PlayerCar >= 0)) _viewBtn.SetActive(World.PlayerCar >= 0);
            bool driving = World.PlayerCar >= 0;
            if (!driving) Input.Reverse = false;
            if (_gearLabel != null) _gearLabel.text = Input.Reverse ? "R" : "D";
            // The door button appears only next to a car (to get in) or inside one (to get out).
            bool doorShown = _touchShown && !parking && (driving || World.CanEnter);
            { var er = (RectTransform)Input.Enter.transform; Vector2 want = driving ? new Vector2(-105, 436) : new Vector2(-70, 270); if (er.anchoredPosition != want) { er.anchoredPosition = want; er.sizeDelta = Vector2.one * (driving ? 112 : 124); } }
            if (Input.Enter.gameObject.activeSelf != doorShown) Input.Enter.gameObject.SetActive(doorShown);
            if (IconImage.TryGetValue(Input.Enter, out Image doorPic)) doorPic.sprite = driving ? Icons.DoorOut : Icons.DoorIn;
            if (IconImage.TryGetValue(Input.View, out Image camPic)) camPic.sprite = Icons.Camera((int)YolGame.Instance.Cam.Mode);
            if (_calibrate.activeSelf != Input.TiltOn) _calibrate.SetActive(Input.TiltOn);
            if (_drivePad.activeSelf != driving) _drivePad.SetActive(driving);
            if (_footPad.activeSelf == driving) _footPad.SetActive(!driving);
            string actLabel = ""; bool shopNear = !driving && !parking && World.ActionKind(out actLabel) != 0;
            if (_shopBtn.activeSelf != shopNear) _shopBtn.SetActive(shopNear);
            if (shopNear && _shopLabel != null && _shopLabel.text != actLabel) _shopLabel.text = actLabel;
            if (_stickObject.activeSelf == driving) _stickObject.SetActive(!driving);     // on foot a stick, in the car a wheel
            FollowCamera cam = YolGame.Instance.Cam;
            bool showSpeed = driving && !cam.Cabin;       // the cabin has its own screen
            if (_speedBox.activeSelf != showSpeed) _speedBox.SetActive(showSpeed);
            var g = (RectTransform)_speedBox.transform;       // top right while parking; the minimap needs that corner otherwise
            bool inYard = World.Mode == GameMode.Parking;        // top left in the yards, as in Caucasus Parking
            Place(g, inYard ? new Vector2(0, 1) : new Vector2(1, 1), new Vector2(inYard ? 24 : -24, -(BarH + 10)), new Vector2(300, 300));
            g.localScale = Vector3.one * 0.9f;

            float alt = World.Player.Y;
            string surface = "";
            if (driving)
            {
                CarSim c = World.Cars[World.PlayerCar];
                _gauge.Show(c.SpeedKmh);
                surface = c.Surface == Surface.Asphalt ? "асфалт" : c.Surface == Surface.Gravel ? "роҳи шағалӣ" : c.Surface == Surface.Dirt ? "роҳи хокӣ" : "берун аз роҳ";
                _hint.text = World.CanExit && !touch ? "F — аз мошин фаромадан · V — салон" : "";
            }
            else _hint.text = World.CanEnter && !touch ? "F — ба мошин савор шудан" : "";
            _info.text = parking ? "" : $"Баландӣ: {Mathf.RoundToInt(alt)} м" + (surface != "" ? " · " + surface : "");
        }
    }
}
