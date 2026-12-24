using UnityEngine;
using UnityEngine.UI;
using Yol.Core;

namespace Yol.Game
{
    // The in-game heads-up part of money and parking: money, messages, the exercise clock, the result panel and the MENU button.
    public sealed class GarageUi : MonoBehaviour
    {
        World _w;
        Text _money, _notice, _session, _hint;
        GameObject _result, _menuBtn, _nextBtn;
        Text _resTitle, _resInfo;
        Image[] _stars;

        public static Button MakeButton(Transform parent, string label, Color col, int fontSize, out Text text)
        {
            var img = new GameObject("Button", typeof(Image), typeof(Button)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.color = col; img.raycastTarget = true;
            text = Hud.Label(img.transform, label, fontSize, TextAnchor.MiddleCenter, Color.white);
            text.fontStyle = FontStyle.Bold;
            var rt = text.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return img.GetComponent<Button>();
        }
        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        public static GarageUi Create(RectTransform safe, World w)
        {
            var g = safe.gameObject.AddComponent<GarageUi>();
            g._w = w;
            g._money = Hud.Label(safe, "", 34, TextAnchor.UpperLeft, new Color(1f, 0.9f, 0.3f));
            g._money.fontStyle = FontStyle.Bold;
            Place(g._money.rectTransform, new Vector2(0, 1), new Vector2(30, -150), new Vector2(700, 40));
            g._notice = Hud.Label(safe, "", 40, TextAnchor.MiddleCenter, new Color(0.6f, 1f, 0.6f));
            g._notice.fontStyle = FontStyle.Bold;
            Place(g._notice.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -190), new Vector2(1200, 60));
            g._session = Hud.Label(safe, "", 38, TextAnchor.MiddleCenter, Color.white);
            g._session.fontStyle = FontStyle.Bold;
            Place(g._session.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(1000, 60));
            g._hint = Hud.Label(safe, "", 30, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.5f));
            Place(g._hint.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(1100, 70));

            var menu = MakeButton(safe, "МЕНЮ", new Color(0.12f, 0.14f, 0.2f, 0.88f), 30, out _);
            Place((RectTransform)menu.transform, new Vector2(0.5f, 1), new Vector2(-520, -50), new Vector2(190, 66));
            menu.onClick.AddListener(() => MenuUi.Instance.ShowModes());
            g._menuBtn = menu.gameObject;

            // Result panel.
            var box = Hud.Panel(safe, "Result", new Color(0.06f, 0.08f, 0.12f, 0.94f));
            Place(box, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 560));
            box.GetComponent<Image>().raycastTarget = true;
            g._result = box.gameObject;
            g._resTitle = Hud.Label(box, "", 52, TextAnchor.MiddleCenter, Color.white); g._resTitle.fontStyle = FontStyle.Bold;
            Place(g._resTitle.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(800, 70));
            g._stars = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var im = new GameObject("Star", typeof(Image)).GetComponent<Image>();
                im.transform.SetParent(box, false); im.sprite = MenuUi.StarSprite(); im.raycastTarget = false;
                Place((RectTransform)im.transform, new Vector2(0.5f, 1), new Vector2((i - 1) * 150, -190), new Vector2(130, 130));
                g._stars[i] = im;
            }
            g._resInfo = Hud.Label(box, "", 34, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.4f));
            Place(g._resInfo.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -320), new Vector2(800, 90));
            var again = MakeButton(box, "ТАКРОР", new Color(0.2f, 0.4f, 0.75f), 32, out _);
            Place((RectTransform)again.transform, new Vector2(0.5f, 0), new Vector2(-290, 70), new Vector2(250, 84));
            again.onClick.AddListener(() => w.Retry());
            var next = MakeButton(box, "ДАВОМ", new Color(0.15f, 0.65f, 0.3f), 32, out _);
            Place((RectTransform)next.transform, new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(250, 84));
            next.onClick.AddListener(() => { int n = w.NextLevel(w.ActiveLevel); if (n >= 0) w.StartLevel(n); });
            g._nextBtn = next.gameObject;
            var toMenu = MakeButton(box, "МЕНЮ", new Color(0.4f, 0.4f, 0.45f), 32, out _);
            Place((RectTransform)toMenu.transform, new Vector2(0.5f, 0), new Vector2(290, 70), new Vector2(250, 84));
            toMenu.onClick.AddListener(() => MenuUi.Instance.ShowLevelGrid(w.Levels[w.ActiveLevel].Location));
            g._result.SetActive(false);
            return g;
        }

        static string Clock(float t) => ((int)t / 60) + ":" + ((int)t % 60).ToString("00");

        void Update()
        {
            if (_w == null) return;
            bool menu = _w.Mode == GameMode.Menu;
            _money.text = "";
            _menuBtn.SetActive(false);
            bool parking = _w.Mode == GameMode.Parking;
            Place((RectTransform)_menuBtn.transform, new Vector2(parking ? 0 : 0.5f, 1), parking ? new Vector2(30, -24) : new Vector2(-520, -50), new Vector2(190, 66));
            _money.rectTransform.anchoredPosition = new Vector2(30, parking ? -110 : -150);
            double age = _w.Time - _w.LastEventTime;
            string msg = null; Color col = new Color(0.6f, 1f, 0.6f);
            if (!menu && age < 3.5 && _w.Mode != GameMode.Parking)
                switch (_w.LastEvent) { case GameEvent.Bought: msg = "Мошин харида шуд!"; break; }
            _notice.text = msg ?? ""; _notice.color = col;

            string session = "", hint = "";
            bool showResult = false;
            if (_w.Mode == GameMode.Parking && _w.ActiveLevel >= 0)
            {
                ParkingLevel lv = _w.Levels[_w.ActiveLevel];
                session = "Сатҳи " + lv.Number + " · " + (lv.TimeLimit > 0 ? Clock(Mathf.Max(0, lv.TimeLimit - _w.SessionTime)) : Clock(_w.SessionTime));
                if (_w.SessionState == 0 && _w.PlayerCar >= 0)
                {
                    CarSim car = _w.Cars[_w.PlayerCar];
                    bool fits = lv.Fits(car, out float along, out float across, out float angle);
                    float dist = System.Numerics.Vector2.Distance(lv.Center, car.Pos);
                    if (fits || lv.Hold > 0f) hint = "Нигоҳ доред… " + Mathf.Min(lv.Hold, ParkingLevel.HoldNeeded).ToString("0.0") + " / " + ParkingLevel.HoldNeeded.ToString("0.0");
                    else if (dist < 14f) hint = car.Vel.Length() >= 0.35f ? "Истед ва мошинро рост кунед" : angle > 0.16f ? "Мошинро ба ҷои зард рост кунед" : "Каме пеш ё қафо";
                    else hint = "Ба ҷои зард равед · ба ҳеҷ чиз нарасед";
                }
                showResult = _w.SessionState != 0;
                if (showResult)
                {
                    bool won = _w.SessionState == 1;
                    _resTitle.text = won ? "Сатҳ гузашт!" : (lv.TimeLimit > 0 && _w.SessionTime > lv.TimeLimit ? "Вақт тамом шуд" : "Зарба хӯрд!");
                    _resTitle.color = won ? new Color(0.5f, 1f, 0.55f) : new Color(1f, 0.55f, 0.45f);
                    for (int i = 0; i < 3; i++) _stars[i].color = won && i < _w.EarnedStars ? new Color(1f, 0.85f, 0.15f) : new Color(1, 1, 1, 0.18f);
                    _resInfo.text = won ? "Вақт " + Clock(_w.SessionTime) + "\n+" + _w.EarnedMoney + " сомонӣ" : "Аз нав оғоз кунед";
                    _nextBtn.SetActive(won && _w.NextLevel(_w.ActiveLevel) >= 0);
                }
            }
            _session.text = session; _hint.text = hint;
            if (_result.activeSelf != showResult) { _result.SetActive(showResult); if (showResult) _result.transform.SetAsLastSibling(); }
        }
    }
}
