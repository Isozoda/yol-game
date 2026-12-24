using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yol.Core;

namespace Yol.Game
{
    // The screens before the game: garage lobby -> modes -> place -> level grid.
    public sealed class MenuUi : MonoBehaviour
    {
        public enum Page { None, Lobby, Modes, Places, Levels }

        public static MenuUi Instance { get; private set; }
        World _w;
        public Page Current { get; private set; }
        public bool Open => Current != Page.None;

        GameObject _lobby, _modes, _places, _levels, _paints, _tune, _start, _buy, _room;
        Text _money, _carName, _price, _buyText, _soundText, _buzzText, _tiltText, _parkBadge, _levelsTitle;
        readonly Image[] _swatch = new Image[5];
        RectTransform _grid;
        CarSim _show; CarView _showView;
        int _gi, _pendingPaint = -1, _location;
        float _turn = 235f;
        LookPad _drag;

        public static readonly Color[] Paints =
        {
            new Color(0.035f, 0.085f, 0.22f), new Color(0.92f, 0.92f, 0.90f), new Color(0.75f, 0.12f, 0.10f), new Color(0.85f, 0.70f, 0.20f), new Color(0.25f, 0.45f, 0.28f)
        };
        static readonly Color Bar = new Color(0.05f, 0.05f, 0.06f, 0.82f), Key = new Color(0.13f, 0.13f, 0.14f, 0.96f), Back = new Color(0.165f, 0.165f, 0.168f, 1f);
        static readonly Color Gold = new Color(1f, 0.85f, 0.25f);
        static Sprite _star;

        public static Sprite StarSprite()
        {
            if (_star != null) return _star;
            const int n = 96;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++) { float a = Mathf.PI / 2 + i * Mathf.PI / 5; float r = i % 2 == 0 ? 0.47f : 0.2f; pts[i] = new Vector2(0.5f + Mathf.Cos(a) * r, 0.52f + Mathf.Sin(a) * r); }
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
                    bool inside = false;
                    for (int i = 0, j = 9; i < 10; j = i++)
                        if ((pts[i].y > p.y) != (pts[j].y > p.y) && p.x < (pts[j].x - pts[i].x) * (p.y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x) inside = !inside;
                    px[y * n + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            t.SetPixels32(px); t.Apply(false, false);
            return _star = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        public static MenuUi Create(RectTransform safe, World w)
        {
            var m = safe.gameObject.AddComponent<MenuUi>();
            Instance = m; m._w = w;
            m.BuildLobby(safe); m.BuildModes(safe); m.BuildPlaces(safe); m.BuildLevels(safe);
            return m;
        }

        // ---- small builders ----
        static void Stretch(RectTransform rt, float pad = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-pad, -pad); rt.offsetMax = new Vector2(pad, pad);
        }

        static Text Lbl(Transform p, string s, int size, TextAnchor a, Color c, Vector2 anchor, Vector2 pos, Vector2 sz, bool bold = true)
        {
            Text t = Hud.Label(p, s, size, a, c);
            if (bold) t.fontStyle = FontStyle.Bold;
            GarageUi.Place(t.rectTransform, anchor, pos, sz);
            return t;
        }

        static Button Btn(Transform p, string s, Color c, int size, Vector2 anchor, Vector2 pos, Vector2 sz, out Text label)
        {
            Button b = GarageUi.MakeButton(p, s, c, size, out label);
            GarageUi.Place((RectTransform)b.transform, anchor, pos, sz);
            return b;
        }

        GameObject Root(RectTransform safe, string name, bool solid)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(safe, false); Stretch(rt);
            if (solid)
            {
                var bg = Hud.Panel(rt, "Back", Back);
                Stretch(bg, 400);      // past the safe area, to the edges of the screen
                bg.GetComponent<Image>().raycastTarget = true;
            }
            rt.gameObject.SetActive(false);
            return rt.gameObject;
        }

        // ---- the garage lobby ----
        void BuildLobby(RectTransform safe)
        {
            _lobby = Root(safe, "Lobby", false);
            Transform r = _lobby.transform;

            var drag = new GameObject("Turn", typeof(Image)).GetComponent<Image>();
            drag.transform.SetParent(r, false); drag.color = Color.clear;
            Stretch((RectTransform)drag.transform);
            _drag = drag.gameObject.AddComponent<LookPad>();

            var top = Hud.Panel(r, "Top", Bar);
            top.anchorMin = new Vector2(0, 1); top.anchorMax = Vector2.one; top.pivot = new Vector2(0.5f, 1);
            top.offsetMin = new Vector2(-400, -72); top.offsetMax = new Vector2(400, 0);
            _money = Lbl(r, "", 32, TextAnchor.MiddleLeft, Color.white, new Vector2(0, 1), new Vector2(40, -14), new Vector2(520, 44));
            _carName = Lbl(r, "", 30, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(700, 44));
            _price = Lbl(r, "", 30, TextAnchor.MiddleRight, Color.white, new Vector2(1, 1), new Vector2(-40, -14), new Vector2(520, 44));

            var gear = UiKit.RoundButton(r, "Gear", Icons.Get("cog"), 76, new Vector2(0, 1), new Vector2(54, -128), new Color(1, 1, 1, 0.85f));
            gear.gameObject.AddComponent<Button>().onClick.AddListener(SettingsUi.OpenControls);
            var fly = Btn(r, "ПАРВОЗ", new Color(0, 0, 0, 0.30f), 34, new Vector2(0, 1), new Vector2(240, -128), new Vector2(220, 76), out _);
            fly.onClick.AddListener(() => { Hide(); DroneFlight.Instance?.Begin(); });
            Settings.Apply();

            var left = Btn(r, "◀", new Color(0, 0, 0, 0.30f), 70, new Vector2(0, 0.5f), new Vector2(36, 0), new Vector2(130, 180), out _);
            left.onClick.AddListener(() => GarageStep(-1));
            var right = Btn(r, "▶", new Color(0, 0, 0, 0.30f), 70, new Vector2(1, 0.5f), new Vector2(-36, 0), new Vector2(130, 180), out _);
            right.onClick.AddListener(() => GarageStep(1));

            var row = Hud.Panel(r, "Paints", Bar);
            GarageUi.Place(row, new Vector2(0.5f, 0), new Vector2(0, 138), new Vector2(560, 110));
            _paints = row.gameObject;
            for (int i = 0; i < 5; i++)
            {
                int k = i;
                var sw = Btn(row, "", Paints[i], 10, new Vector2(0.5f, 0.5f), new Vector2((i - 2) * 100, 0), new Vector2(76, 76), out Text d);
                Destroy(d.gameObject);
                _swatch[i] = sw.GetComponent<Image>();
                sw.onClick.AddListener(() => PickPaint(k));
            }

            var bar = Hud.Panel(r, "Bottom", Bar);
            GarageUi.Place(bar, new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(660, 104));
            var tune = Btn(bar, "РАНГ", Key, 40, new Vector2(0.5f, 0.5f), new Vector2(-162, 0), new Vector2(312, 80), out _);
            tune.onClick.AddListener(() => _paints.SetActive(!_paints.activeSelf));
            _tune = tune.gameObject;
            var start = Btn(bar, "СТАРТ", Key, 42, new Vector2(0.5f, 0.5f), new Vector2(162, 0), new Vector2(312, 80), out _);
            start.onClick.AddListener(() => { Choose(); Show(Page.Modes); });
            _start = start.gameObject;
            var buy = Btn(bar, "ХАРИДАН", new Color(0.13f, 0.45f, 0.22f), 40, new Vector2(0.5f, 0.5f), new Vector2(162, 0), new Vector2(312, 80), out _buyText);
            buy.onClick.AddListener(OnBuy);
            _buy = buy.gameObject;
        }

        void ShowSettings()
        {
            if (_buzzText != null) _buzzText.text = Settings.Vibrate ? "ЛАРЗИШ: ҲАСТ" : "ЛАРЗИШ: НЕСТ";
            if (_tiltText != null) _tiltText.text = Settings.Tilt ? "РУЛЬ: МОИЛ" : "РУЛЬ: ЭКРАН";
        }

        void OnDestroy() { Settings.Changed -= ShowSettings; }

        static void SetSound(bool on)
        {
            AudioListener.volume = on ? 1f : 0f;
            PlayerPrefs.SetInt("sound", on ? 1 : 0);
            if (Instance != null && Instance._soundText != null) Instance._soundText.text = on ? "ОВОЗ: ҲАСТ" : "ОВОЗ: НЕСТ";
        }

        // ---- cards: modes and places ----
        void Card(Transform p, float x, string picture, string title, string about, System.Action go, out Text badge)
        {
            var frame = Btn(p, "", new Color(0.24f, 0.26f, 0.30f), 10, new Vector2(0.5f, 0.5f), new Vector2(x, 70), new Vector2(470, 700), out Text d);
            Destroy(d.gameObject);
            var tex = Resources.Load<Texture2D>("Cards/" + picture);
            if (tex != null)
            {
                var img = new GameObject("Picture", typeof(RawImage)).GetComponent<RawImage>();
                img.transform.SetParent(frame.transform, false);
                Stretch((RectTransform)img.transform);
                img.texture = tex; img.raycastTarget = false;
            }
            var shade = Hud.Panel(frame.transform, "Shade", new Color(0, 0, 0, 0.55f));
            GarageUi.Place(shade, new Vector2(0.5f, 0), Vector2.zero, new Vector2(470, 116));
            Text info = Lbl(shade, about, 24, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440, 100), false);
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            badge = Lbl(frame.transform, "", 30, TextAnchor.MiddleCenter, Gold, new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(400, 40));
            Lbl(p, title, 48, TextAnchor.UpperCenter, Color.white, new Vector2(0.5f, 0.5f), new Vector2(x, -385), new Vector2(490, 130));
            frame.onClick.AddListener(() => go());
        }

        void BackButton(GameObject page, Page to)
        {
            var b = Btn(page.transform, "◀  БОЗГАШТ", Key, 28, new Vector2(0, 1), new Vector2(30, -30), new Vector2(240, 72), out _);
            b.onClick.AddListener(() => Show(to));
        }

        void BuildModes(RectTransform safe)
        {
            _modes = Root(safe, "Modes", true);
            Transform r = _modes.transform;
            Card(r, -520, "parking", "ПАРКИНГ", "Мошинро аз байни конусҳо гузаронда, дар ҷои зард нигоҳ доред.", () => Show(Page.Places), out _parkBadge);
            Card(r, 0, "free", "РЕЖИМИ\nОЗОД", "Бо мошини интихобкардаатон дар деҳаи Ёл ва биёбон гардед.", () => { _w.DriveSelected(); Hide(); }, out _);
            Card(r, 520, "garage", "БАРГАШТ\nБА ГАРАЖ", "Мошин иваз кунед, ранг диҳед ё нав харед.", () => Show(Page.Lobby), out _);
            BackButton(_modes, Page.Lobby);
        }

        void BuildPlaces(RectTransform safe)
        {
            _places = Root(safe, "Places", true);
            Transform r = _places.transform;
            Card(r, -270, "yard", "ҲАВЛӢ", "15 сатҳ: ҳавлии деворбаста бо конус, мошинҳои истода ва автобус.", () => ShowLevels(0), out _);
            Card(r, 270, "village", "ДЕҲА", "8 сатҳ дар кӯчаҳои Ёл. Ҳавлиҳои паркинг бозианд, деҳа аз харитаи воқеӣ.", () => ShowLevels(1), out _);
            BackButton(_places, Page.Modes);
        }

        // ---- the level grid ----
        void BuildLevels(RectTransform safe)
        {
            _levels = Root(safe, "Levels", true);
            _levelsTitle = Lbl(_levels.transform, "", 44, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(1000, 60));
            _grid = Hud.Panel(_levels.transform, "Grid", new Color(0.75f, 0.75f, 0.75f, 1f));
            GarageUi.Place(_grid, new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(1160, 660));
            var close = Btn(_grid, "✕", new Color(0.85f, 0.12f, 0.10f), 40, new Vector2(1, 1), new Vector2(34, 34), new Vector2(68, 68), out _);
            close.onClick.AddListener(() => Show(Page.Places));
        }

        static void Stroke(Transform p, Color c, Vector2 pos, float angle, float len)
        {
            var s = Hud.Panel(p, "Mark", c);
            GarageUi.Place(s, new Vector2(1, 0), pos, new Vector2(len, 12));
            s.pivot = new Vector2(0.5f, 0.5f); s.localRotation = Quaternion.Euler(0, 0, angle);
        }

        void ShowLevels(int location)
        {
            _location = location;
            Show(Page.Levels);
            _levelsTitle.text = (location == 0 ? "ҲАВЛӢ" : "ДЕҲА") + " · сатҳро интихоб кунед";
            for (int i = _grid.childCount - 1; i >= 0; i--)
                if (_grid.GetChild(i).name == "Tile") Destroy(_grid.GetChild(i).gameObject);
            int n = 0;
            for (int i = 0; i < _w.Levels.Count; i++)
            {
                ParkingLevel l = _w.Levels[i];
                if (l.Location != location) continue;
                int k = i;
                bool open = _w.IsUnlocked(i);
                var b = Btn(_grid, (n + 1).ToString(), open ? new Color(0.37f, 0.37f, 0.37f) : new Color(0.52f, 0.52f, 0.52f), 44,
                    new Vector2(0.5f, 0.5f), new Vector2((n % 5 - 2) * 212, 200 - (n / 5) * 200), new Vector2(170, 160), out _);
                b.name = "Tile";
                if (l.Stars > 0)
                {
                    var green = new Color(0.30f, 0.66f, 0.10f);
                    Stroke(b.transform, green, new Vector2(-42, 22), -45f, 30);
                    Stroke(b.transform, green, new Vector2(-16, 32), 50f, 58);
                    for (int s = 0; s < 3; s++)
                    {
                        var im = new GameObject("Star", typeof(Image)).GetComponent<Image>();
                        im.transform.SetParent(b.transform, false); im.sprite = StarSprite(); im.raycastTarget = false;
                        im.color = s < l.Stars ? Gold : new Color(1, 1, 1, 0.2f);
                        GarageUi.Place((RectTransform)im.transform, new Vector2(0, 0), new Vector2(8 + s * 30, 8), new Vector2(30, 30));
                    }
                }
                else if (!open)
                {
                    var red = new Color(0.90f, 0.16f, 0.10f);
                    Stroke(b.transform, red, new Vector2(-24, 26), 45f, 52);
                    Stroke(b.transform, red, new Vector2(-24, 26), -45f, 52);
                }
                b.onClick.AddListener(() => { if (_w.StartLevel(k)) Hide(); });
                n++;
            }
        }

        // ---- navigation ----
        void Show(Page p)
        {
            Current = p;
            _lobby.SetActive(p == Page.Lobby); _modes.SetActive(p == Page.Modes); _places.SetActive(p == Page.Places); _levels.SetActive(p == Page.Levels);
            if (_room != null) _room.SetActive(p == Page.Lobby);
            if (p != Page.None)
            {
                _w.EnterMenu(); YolGame.Instance.Cam.enabled = false; CarView.ShowCabin(null);
                GameObject top = p == Page.Lobby ? _lobby : p == Page.Modes ? _modes : p == Page.Places ? _places : _levels;
                top.transform.SetAsLastSibling();
            }
            if (p == Page.Lobby) RefreshGarage();
            if (p == Page.Modes)
            {
                int got = 0; foreach (ParkingLevel l in _w.Levels) got += l.Stars;
                _parkBadge.text = "★ " + got + " / " + _w.Levels.Count * 3;
            }
        }

        public void ShowMain() => ShowGarage();
        public void ShowModes() => Show(Page.Modes);
        public void ShowPlaces() => Show(Page.Places);
        public void ShowLevelGrid(int location) => ShowLevels(location);
        public void ShowGarage()
        {
            if (_show == null) MakeShowroom();
            int sel = _w.SelectedCar >= 0 && _w.SelectedCar < _w.Cars.Count ? _w.Cars[_w.SelectedCar].Model : 0;
            _gi = Mathf.Clamp(sel, 0, Catalogue.All.Length - 1);
            _paints.SetActive(false);
            Show(Page.Lobby);
        }
        public void GarageStep(int d) { _gi = (_gi + d + Catalogue.All.Length) % Catalogue.All.Length; _pendingPaint = -1; RefreshGarage(); }
        public void Hide()
        {
            Show(Page.None);
            YolGame.Instance.Cam.enabled = true;
        }

        // ---- the car on show ----
        void MakeShowroom()
        {
            System.Numerics.Vector2 at = World.ShowroomPos;
            _show = new CarSim { Pos = at, Heading = 0 };
            _show.Settle(_w.Heights, 0);
            _room = Stage.Showroom(YolGame.Instance.transform, YolSpace.ToUnity(at, _show.Y - 0.005f));
        }

        void RefreshGarage()
        {
            CarModel m = Catalogue.All[_gi];
            int owned = _w.FindOwned(m.Id);
            _show.Model = m.Id; _show.Owned = true;
            _show.Paint = owned >= 0 ? _w.Cars[owned].Paint : (_pendingPaint >= 0 ? _pendingPaint : m.Paint);
            if (_showView != null) Destroy(_showView.gameObject);
            _showView = CarView.Create(_show, _room.transform);
            _carName.text = m.Name;
            _price.text = owned >= 0 ? "ДАР ГАРАЖИ ШУМО" : "НАРХ  -  " + m.Price + " сомонӣ";
            _start.SetActive(owned >= 0);
            _buy.SetActive(owned < 0);
            if (owned < 0) _buyText.text = _w.Money >= m.Price ? "ХАРИДАН" : "ПУЛ КАМ";
            for (int i = 0; i < 5; i++) _swatch[i].transform.localScale = Vector3.one * (i == _show.Paint ? 1.2f : 1f);
        }

        void PickPaint(int p)
        {
            int owned = _w.FindOwned(Catalogue.All[_gi].Id);
            if (owned >= 0) _w.Cars[owned].Paint = p; else _pendingPaint = p;
            RefreshGarage();
        }

        void Choose()
        {
            int owned = _w.FindOwned(Catalogue.All[_gi].Id);
            if (owned >= 0) _w.SelectedCar = owned;
        }

        void OnBuy()
        {
            if (_w.Buy(Catalogue.All[_gi].Id, true, _pendingPaint)) _pendingPaint = -1;
            RefreshGarage();
        }

        void Update()
        {
            Keyboard kb = Keyboard.current;      // the phone's back key arrives as Escape
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (Current == Page.Modes) Show(Page.Lobby);
                else if (Current == Page.Places) Show(Page.Modes);
                else if (Current == Page.Levels) Show(Page.Places);
                else if (Current == Page.None) Show(Page.Modes);
            }
            if (Current == Page.Lobby) _money.text = "Пул:  " + _w.Money + " сомонӣ";
        }

        void LateUpdate()
        {
            bool yard = _w.Mode == GameMode.Parking && _w.ActiveLevel >= 0 && _w.Levels[_w.ActiveLevel].Location == 0;
            EnvironmentBuilder.Evening(Open || yard || _w.InRoom >= 0);
            Camera cam = Camera.main;
            if (!Open || cam == null || _show == null) return;
            if (Current == Page.Lobby && _drag != null) _turn -= _drag.ConsumeDelta().x * 0.25f;       // swipe to turn the car
            _show.Heading = _turn * Mathf.Deg2Rad;
            Vector3 floor = YolSpace.ToUnity(_show.Pos, _show.Y);
            cam.fieldOfView = 36f; cam.nearClipPlane = 0.3f;
            cam.transform.position = floor + new Vector3(-1.6f, 2.35f, -8.4f);
            cam.transform.rotation = Quaternion.LookRotation(floor + new Vector3(0, 0.85f, 0) - cam.transform.position);
        }
    }
}
