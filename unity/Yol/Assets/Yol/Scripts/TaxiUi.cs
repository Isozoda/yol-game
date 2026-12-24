using UnityEngine;
using UnityEngine.UI;
using Yol.Core;

namespace Yol.Game
{
    // Taxi work on screen: the passenger at the stop, yellow beams over the stop and the destination, the speech banner and the fare buttons.
    public sealed class TaxiUi : MonoBehaviour
    {
        World _w; Text _banner, _status; GameObject _fare; Text[] _price = new Text[3];
        Transform _stopBeam, _destBeam; TaxiState _lastState;
        Text _health; Image _flash; int _shotsSeen;
        GameObject _shop; Text _shopTitle, _bagText; Text[] _goods = new Text[5];

        public static void Create(World w, Transform actors)
        {
            var go = new GameObject("Taxi"); go.transform.SetParent(actors, false);
            var t = go.AddComponent<TaxiUi>(); t._w = w;
            Transform safe = GameObject.Find("HUD").transform.Find("SafeArea");
            t._banner = Hud.Label(safe, "", 34, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.6f)); t._banner.fontStyle = FontStyle.Bold;
            GarageUi.Place(t._banner.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(1200, 50));
            t._status = Hud.Label(safe, "", 28, TextAnchor.MiddleCenter, Color.white);
            GarageUi.Place(t._status.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(1200, 40));
            t._fare = new GameObject("Fare", typeof(RectTransform)); t._fare.transform.SetParent(safe, false);
            GarageUi.Place((RectTransform)t._fare.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(900, 200));
            string[] names = { "Арзон", "Одилона", "Қимат" };
            for (int i = 0; i < 3; i++)
            {
                int ci = i;
                var box = UiKit.Box(t._fare.transform, "Price" + i, new Color(0.13f, 0.13f, 0.15f, 0.92f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 300, 0), new Vector2(280, 150), true);
                box.gameObject.AddComponent<Button>().onClick.AddListener(() => w.TaxiAnswer(ci));
                Text a = Hud.Label(box.transform, names[i], 28, TextAnchor.MiddleCenter, Color.white); GarageUi.Place(a.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 38), new Vector2(260, 40));
                t._price[i] = Hud.Label(box.transform, "", 44, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.3f)); t._price[i].fontStyle = FontStyle.Bold;
                GarageUi.Place(t._price[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -22), new Vector2(260, 60));
            }
            t._health = Hud.Label(safe, "", 34, TextAnchor.MiddleLeft, new Color(1f, 0.3f, 0.35f));
            GarageUi.Place(t._health.rectTransform, new Vector2(0, 1), new Vector2(24, -(Hud.BarH + 16 + 210 + 30)), new Vector2(300, 44));
            t._flash = UiKit.Box(safe, "Flash", new Color(1, 0, 0, 0), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000, 4000)); t._flash.raycastTarget = false;
            t._fare.SetActive(false);
            t._shop = new GameObject("Shop", typeof(RectTransform)); t._shop.transform.SetParent(safe, false);
            GarageUi.Place((RectTransform)t._shop.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(1150, 420));
            var back = UiKit.Box(t._shop.transform, "Back", new Color(0.08f, 0.08f, 0.1f, 0.9f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1150, 420), true);
            t._shopTitle = Hud.Label(t._shop.transform, "", 38, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.3f)); t._shopTitle.fontStyle = FontStyle.Bold;
            GarageUi.Place(t._shopTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 165), new Vector2(1000, 50));
            for (int i = 0; i < 5; i++)
            {
                int ci = i;
                var box = UiKit.Box(t._shop.transform, "Item" + i, new Color(0.17f, 0.17f, 0.2f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2((i - 2) * 212, 30), new Vector2(200, 170), true);
                box.gameObject.AddComponent<Button>().onClick.AddListener(() => w.BuyFood(ci));
                t._goods[i] = Hud.Label(box.transform, "", 28, TextAnchor.MiddleCenter, Color.white);
                GarageUi.Place(t._goods[i].rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190, 150));
            }
            t._bagText = Hud.Label(t._shop.transform, "", 24, TextAnchor.MiddleLeft, new Color(0.8f, 0.9f, 0.8f));
            GarageUi.Place(t._bagText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-190, -150), new Vector2(700, 40));
            var close = UiKit.Box(t._shop.transform, "Close", new Color(0.6f, 0.15f, 0.15f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(430, -150), new Vector2(240, 66), true);
            close.gameObject.AddComponent<Button>().onClick.AddListener(() => w.CloseShop());
            Text cl = Hud.Label(close.transform, "БАРОМАДАН", 28, TextAnchor.MiddleCenter, Color.white); GarageUi.Place(cl.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(230, 50));
            t._shop.SetActive(false);
            t._stopBeam = Beam(go.transform, new Color(1f, 0.85f, 0.1f)); t._destBeam = Beam(go.transform, new Color(0.3f, 1f, 0.4f));
            // the waiting passenger
            CharacterView.Create(w.TaxiLook % 2 == 0 ? "eric" : "carla", go.transform, 1.7f, 77).Source = () =>
                (w.TaxiStop, w.Heights.Sample(w.TaxiStop.X, w.TaxiStop.Y), 0f, 0f, w.Taxi != TaxiState.Waiting);
            if (w.HasTaxiStop) BuildStop(w, go.transform);
            t._destSign = MakeLabel(go.transform, 2.6f); t._destSign.localScale = Vector3.one * 0.03f;
        }

        Transform _destSign; Text _destText;

        // Bus-stop shelter with a bench and a board, plus a few people waiting around it. Decorative: they are not real people.
        static void BuildStop(World w, Transform parent)
        {
            var stop = w.TaxiStop; float gy = w.Heights.Sample(stop.X, stop.Y) - YolSpace.BaseH;
            Vector3 c = YolSpace.ToUnity(stop, w.Heights.Sample(stop.X, stop.Y)); c.y = gy;
            var root = new GameObject("TaxiStop").transform; root.SetParent(parent, false); root.position = c;
            var mb = new MeshBuilder(); Vector2 uv = Vector2.zero;
            foreach (float sx in new[] { -1.7f, 1.7f }) foreach (float sz in new[] { -0.8f, 0.8f }) mb.Box(new Vector3(sx, 1.2f, sz), new Vector3(0.12f, 2.4f, 0.12f), Quaternion.identity, uv);
            mb.Box(new Vector3(0, 2.45f, 0), new Vector3(4.1f, 0.14f, 2.1f), Quaternion.Euler(0, 0, 3), uv);
            mb.Box(new Vector3(0, 0.5f, -0.65f), new Vector3(3.0f, 0.1f, 0.5f), Quaternion.identity, uv);
            mb.Box(new Vector3(0, 1.25f, -0.82f), new Vector3(3.3f, 1.5f, 0.06f), Quaternion.identity, uv);
            var go = new GameObject("Shelter", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root, false);
            go.GetComponent<MeshFilter>().sharedMesh = mb.ToMesh("stop");
            go.GetComponent<MeshRenderer>().sharedMaterial = Mats.Lit(new Color(0.22f, 0.4f, 0.62f), 0.2f);
            var sign = MakeLabel(root, 2.2f); sign.localPosition = new Vector3(0, 2.95f, 0); sign.GetComponentInChildren<Text>().text = "ИСТГОҲ · тагӣ чормағз";
            sign.gameObject.AddComponent<FaceCamera>();
            // people waiting: positions around the shelter, deterministic
            string[] who = { "nathan", "carla", "eric", "carla" }; Vector2[] at = { new Vector2(-1.1f, -0.1f), new Vector2(0.2f, 0.2f), new Vector2(1.2f, -0.2f), new Vector2(2.3f, 0.9f) };
            for (int i = 0; i < who.Length; i++)
            {
                Vector3 wp = c + new Vector3(at[i].x, 0, at[i].y); var pos = new System.Numerics.Vector2(wp.x, -wp.z); float hy = w.Heights.Sample(pos.X, pos.Y); float hd = (i % 2 == 0 ? 0.3f : -0.3f);
                CharacterView.Create(who[i], parent, 1.55f + 0.1f * (i % 3), 300 + i * 17).Source = () => (pos, hy, hd, 0f, false);
            }
        }

        static Transform MakeLabel(Transform parent, float width)
        {
            var go = new GameObject("Label", typeof(Canvas)); go.transform.SetParent(parent, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(width * 100f, 60f); rt.localScale = Vector3.one * 0.01f;
            var bg = new GameObject("Bg", typeof(Image)).GetComponent<Image>(); bg.transform.SetParent(go.transform, false); bg.color = new Color(0.05f, 0.1f, 0.2f, 0.9f);
            var brt = (RectTransform)bg.transform; brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
            var t = new GameObject("Text", typeof(Text)).GetComponent<Text>(); t.transform.SetParent(go.transform, false);
            var trt = (RectTransform)t.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            t.font = Hud.UiFont; t.color = Color.white; t.alignment = TextAnchor.MiddleCenter; t.fontStyle = FontStyle.Bold;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 10; t.resizeTextMaxSize = 40; t.raycastTarget = false;
            return go.transform;
        }

        static Transform Beam(Transform parent, Color c)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(parent, false);
            b.transform.localScale = new Vector3(0.8f, 30f, 0.8f);
            var mr = b.GetComponent<MeshRenderer>(); mr.sharedMaterial = Mats.Unlit(c); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return b.transform;
        }

        void Update()
        {
            if (_w == null) return;
            var t = _w.Taxi;
            bool menu = _w.Mode == GameMode.Menu || _w.Mode == GameMode.Parking;
            _stopBeam.gameObject.SetActive(!menu && _w.HasTaxiStop && t == TaxiState.Waiting);
            _destBeam.gameObject.SetActive(!menu && t == TaxiState.Riding && _w.TaxiTarget != null);
            if (_stopBeam.gameObject.activeSelf) _stopBeam.position = YolSpace.ToUnity(_w.TaxiStop, _w.Heights.Sample(_w.TaxiStop.X, _w.TaxiStop.Y)) + new Vector3(1.4f, 30f, 0f);
            if (_destSign != null)
            {
                bool on = _destBeam.gameObject.activeSelf; _destSign.gameObject.SetActive(on);
                if (on)
                {
                    var p0 = _w.TaxiTarget.Point; _destSign.position = YolSpace.ToUnity(p0, _w.Heights.Sample(p0.X, p0.Y)) + Vector3.up * 12f;
                    _destSign.GetComponentInChildren<Text>().text = "↓ " + _w.TaxiTarget.Name;
                    var cam = Camera.main; if (cam != null) { _destSign.rotation = Quaternion.LookRotation(_destSign.position - cam.transform.position); _destSign.position += cam.transform.right * 5f; }
                }
            }
            if (_destBeam.gameObject.activeSelf) { var p = _w.TaxiTarget.Point; _destBeam.position = YolSpace.ToUnity(p, _w.Heights.Sample(p.X, p.Y)) + Vector3.up * 30f; }
            _banner.text = !menu && _w.Time < _w.TaxiTextUntil ? _w.TaxiText : "";
            string st = "";
            if (!menu && t == TaxiState.Waiting && _w.PlayerCar >= 0) st = "ТАКСӢ: мусофир дар истгоҳ «тагӣ чормағз» — ба наздаш равед · " + Mathf.RoundToInt(System.Numerics.Vector2.Distance(_w.Cars[_w.PlayerCar].Pos, _w.TaxiStop)) + " м";
            else if (!menu && t == TaxiState.Riding) st = "ТАКСӢ: ба «" + _w.TaxiTarget.Name + "» · " + Mathf.RoundToInt(_w.PlayerCar >= 0 ? System.Numerics.Vector2.Distance(_w.Cars[_w.PlayerCar].Pos, _w.TaxiTarget.Point) : 0) + " м";
            if (!menu && _w.Wanted) { float nd = float.MaxValue; foreach (var u in _w.Police) if (u.Active) nd = Mathf.Min(nd, System.Numerics.Vector2.Distance(u.Car.Pos, _w.Player.Pos)); st = "МИЛИСА ТАЪҚИБ МЕКУНАД! Бо тез равед · милиса " + Mathf.RoundToInt(nd) + " м"; }
            { float sv = 0f; if (!menu && _w.Wanted) { float nd2 = float.MaxValue; foreach (var u in _w.Police) if (u.Active) nd2 = Mathf.Min(nd2, System.Numerics.Vector2.Distance(u.Car.Pos, _w.Player.Pos)); sv = Mathf.Clamp01(1.1f - nd2 / 260f) * 0.7f; } EngineSound.Siren(sv); }
            if (st == "" && !menu && _w.Marks.Count > 0) { var mk = _w.Marks[_w.Marks.Count - 1]; st = "Нишона: " + Mathf.RoundToInt(System.Numerics.Vector2.Distance(mk, _w.Player.Pos)) + " м"; }
            _status.color = _w.Wanted ? new Color(1f, 0.35f, 0.3f) : Color.white;
            _status.text = st;
            if (_w.Shots != _shotsSeen)
            {
                _shotsSeen = _w.Shots; float nd3 = float.MaxValue; foreach (var u in _w.Police) if (u.Active) nd3 = Mathf.Min(nd3, System.Numerics.Vector2.Distance(u.Car.Pos, _w.Player.Pos));
                EngineSound.Gun(Mathf.Clamp01(1.2f - nd3 / 60f));
            }
            bool hurtShown = !menu && _w.PlayerCar < 0 && _w.Health < 5f;
            string carHp = "";
            if (!menu && _w.PlayerCar >= 0) { var pc = _w.Cars[_w.PlayerCar]; if (!pc.Owned && pc.Health < 99f) carHp = "Мошин: " + Mathf.CeilToInt(Mathf.Max(0f, pc.Health)) + "%"; }
            _health.text = hurtShown ? "♥ " + Mathf.CeilToInt(_w.Health) + " / 5" : carHp;
            _flash.color = new Color(1, 0, 0, Mathf.Clamp01(_w.HitFlash) * 0.35f);
            bool shopOn = !menu && _w.ShopOpen;
            if (_shop.activeSelf != shopOn) _shop.SetActive(shopOn);
            if (shopOn)
            {
                _shopTitle.text = _w.ShopName + " · " + _w.Money + " сомонӣ";
                for (int i = 0; i < 5; i++) _goods[i].text = World.ShopItems[i].Name + "\n" + World.ShopItems[i].Price + " сомонӣ\n+" + (int)World.ShopItems[i].BoostSeconds + " с қувват" + (_w.Bag[i] > 0 ? "\nдар халта: " + _w.Bag[i] : "");
                _bagText.text = _w.Boost > 0 ? "Қувват (давидан тезтар): " + Mathf.CeilToInt(_w.Boost) + " сония" : "Нон ва нӯшокӣ — қувват медиҳад";
            }
            bool ask = !menu && t == TaxiState.AskFare;
            if (_fare.activeSelf != ask) _fare.SetActive(ask);
            if (ask) for (int i = 0; i < 3; i++) _price[i].text = _w.FareChoices[i] + " сомонӣ";
        }
    }
}

namespace Yol.Game
{
    public sealed class FaceCamera : UnityEngine.MonoBehaviour
    {
        void LateUpdate() { var c = UnityEngine.Camera.main; if (c != null) transform.rotation = UnityEngine.Quaternion.LookRotation(transform.position - c.transform.position); }
    }
}
