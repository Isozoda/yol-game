using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Yol.Core;

namespace Yol.Game
{
    // Full-screen village map with the place names. Opened from the minimap (or key M), closed by a tap.
    public sealed class BigMap : MonoBehaviour
    {
        const float Range = 800f;         // metres from the centre to the edge
        const float CentreX = 100f, CentreZ = 125f;   // middle of the named places, not of the map data
        const float SizePx = 1020f;

        World _world;
        RectTransform _me, _clip, _marks; int _marksVersion = -1;

        // Called when the player taps the map: put a mark there, or take a mark away.
        public void Tapped(PointerEventData e)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_clip, e.position, e.pressEventCamera, out Vector2 local)) return;
            float k = SizePx * 0.5f / Range;
            var at = new System.Numerics.Vector2(CentreX + local.x / k, CentreZ - local.y / k);
            _world.ToggleMark(at, 28f / k);
        }

        sealed class MapTap : MonoBehaviour, IPointerClickHandler
        {
            public BigMap Map;
            public void OnPointerClick(PointerEventData e) => Map.Tapped(e);
        }

        void RebuildMarks()
        {
            _marksVersion = _world.MarksVersion;
            if (_marks != null) Destroy(_marks.gameObject);
            _marks = new GameObject("Marks", typeof(RectTransform)).GetComponent<RectTransform>();
            _marks.SetParent(_clip, false);
            float k = SizePx * 0.5f / Range;
            for (int i = 0; i < _world.Marks.Count; i++)
            {
                var m = _world.Marks[i];
                var at = new Vector2((m.X - CentreX) * k, -(m.Y - CentreZ) * k);
                Dot(_marks, at, new Color(0.95f, 0.3f, 0.9f), 26);
                Text t = Hud.Label(_marks, "Нишона " + (i + 1), 22, TextAnchor.MiddleLeft, new Color(1f, 0.6f, 1f)); t.fontStyle = FontStyle.Bold;
                t.rectTransform.sizeDelta = new Vector2(200, 26); t.rectTransform.pivot = new Vector2(0, 0.5f); t.rectTransform.anchoredPosition = at + new Vector2(16, 0);
            }
        }

        public static BigMap Create(RectTransform parent, World world, Texture ground, Texture roads)
        {
            var back = Hud.Panel(parent, "BigMap", new Color(0.03f, 0.05f, 0.08f, 0.94f));
            back.anchorMin = Vector2.zero; back.anchorMax = Vector2.one; back.offsetMin = new Vector2(-300, -100); back.offsetMax = new Vector2(300, 100);
            back.GetComponent<Image>().raycastTarget = true;
            var map = back.gameObject.AddComponent<BigMap>();
            map._world = world;

            var clip = new GameObject("Clip", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            clip.SetParent(back, false);
            clip.sizeDelta = new Vector2(SizePx, SizePx);
            map._clip = clip;
            var tap = clip.gameObject.AddComponent<Image>(); tap.color = new Color(0, 0, 0, 0); tap.raycastTarget = true;
            clip.gameObject.AddComponent<MapTap>().Map = map;
            float size = world.Heights.Half * 2f, span = 2f * Range / size;
            var view = new Rect(0.5f + CentreX / size - span * 0.5f, 0.5f - CentreZ / size - span * 0.5f, span, span);
            foreach (Texture tex in new[] { ground, roads })
            {
                var r = new GameObject("Layer", typeof(RawImage)).GetComponent<RawImage>();
                r.transform.SetParent(clip, false);
                ((RectTransform)r.transform).sizeDelta = new Vector2(SizePx, SizePx);
                r.texture = tex; r.uvRect = view; r.raycastTarget = false;
            }

            float k = SizePx * 0.5f / Range;
            foreach (PlaceData p in world.Map.places)
            {
                var at = new Vector2((p.x - CentreX) * k, -(p.z - CentreZ) * k);
                Dot(clip, at, Minimap.PlaceColor(p.kind), 18);
                string name = p.kind == "school" ? "Мактаб" : p.kind == "mosque" ? (string.IsNullOrEmpty(p.name) ? "Масҷид" : p.name) : p.kind == "hospital" ? "Беморхона" :
                              p.kind == "shop" ? (p.name == "Магазин" || p.name == "Ларёк" ? p.name : "Мағоза " + p.name) : p.name;
                Text t = Hud.Label(clip, name, 21, TextAnchor.MiddleLeft, Color.white);
                t.fontStyle = FontStyle.Bold;
                var rt = t.rectTransform;
                // Some labels go to the left, so a neighbour (or the "you are here" mark beside home) does not cover them.
                bool left = p.kind == "house" || p.name == "Odil";   // Odil sits right beside the Ларёк
                if (left) t.alignment = TextAnchor.MiddleRight;
                rt.sizeDelta = new Vector2(300, 26); rt.pivot = new Vector2(left ? 1 : 0, 0.5f);
                rt.anchoredPosition = at + new Vector2(left ? -22 : 12, 0);
            }
            for (int li = 0; li < world.Levels.Count; li++)
            {
                var lp = world.Levels[li];
                if (lp.Location == 0) continue;
                var lat = new Vector2((lp.Center.X - CentreX) * k, -(lp.Center.Y - CentreZ) * k);
                if (Mathf.Abs(lat.x) > SizePx * 0.5f || Mathf.Abs(lat.y) > SizePx * 0.5f) continue;
                Dot(clip, lat, new Color(1f, 0.85f, 0.05f), 20);
                Text lt = Hud.Label(clip, "P · " + lp.Name, 20, TextAnchor.MiddleLeft, new Color(1f, 0.9f, 0.3f));
                lt.rectTransform.sizeDelta = new Vector2(300, 26); lt.rectTransform.pivot = new Vector2(0, 0.5f); lt.rectTransform.anchoredPosition = lat + new Vector2(14, 0);
            }
            if (world.HasTaxiStop)
            {
                var ta = new Vector2((world.TaxiStop.X - CentreX) * k, -(world.TaxiStop.Y - CentreZ) * k);
                Dot(clip, ta, new Color(1f, 0.55f, 0.1f), 22);
                Text tt = Hud.Label(clip, "ТАКСӢ · тагӣ чормағз", 21, TextAnchor.MiddleLeft, new Color(1f, 0.7f, 0.3f)); tt.fontStyle = FontStyle.Bold;
                tt.rectTransform.sizeDelta = new Vector2(300, 26); tt.rectTransform.pivot = new Vector2(0, 0.5f); tt.rectTransform.anchoredPosition = ta + new Vector2(14, -22);
            }
            if (world.Dealer.Found)
            {
                var da = new Vector2((world.Dealer.Pos.X - CentreX) * k, -(world.Dealer.Pos.Y - CentreZ) * k);
                Dot(clip, da, new Color(0.2f, 0.85f, 1f), 22);
                Text dt = Hud.Label(clip, "Бозори мошин", 22, TextAnchor.MiddleLeft, new Color(0.5f, 0.95f, 1f));
                dt.rectTransform.sizeDelta = new Vector2(300, 26); dt.rectTransform.pivot = new Vector2(0, 0.5f); dt.rectTransform.anchoredPosition = da + new Vector2(14, 0);
            }
            map._me = Dot(clip, Vector2.zero, new Color(1f, 0.9f, 0.1f), 24);
            Text me = Hud.Label(map._me, "МАН", 20, TextAnchor.LowerCenter, new Color(1f, 0.9f, 0.1f));
            me.fontStyle = FontStyle.Bold;
            me.rectTransform.anchoredPosition = new Vector2(0, 24);

            Text hint = Hud.Label(back, "ХАРИТАИ ЁЛ\n\nНишонаи худро гузоред: ба харита зер кунед. Барои тоза кардан ба нишона зер кунед.", 24, TextAnchor.UpperLeft, Color.white);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            hint.rectTransform.anchoredPosition = new Vector2(-SizePx * 0.5f - 150, 60);
            hint.rectTransform.sizeDelta = new Vector2(270, 330);
            var closeBox = UiKit.Box(back, "Close", new Color(0.6f, 0.15f, 0.15f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(-SizePx * 0.5f - 150, -190), new Vector2(250, 70), true);
            closeBox.gameObject.AddComponent<Button>().onClick.AddListener(map.Toggle);
            Text cl = Hud.Label(closeBox.transform, "ПӮШИДАН", 30, TextAnchor.MiddleCenter, Color.white); GarageUi.Place(cl.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240, 50));
            back.gameObject.SetActive(false);
            return map;
        }

        static RectTransform Dot(RectTransform parent, Vector2 at, Color c, float size)
        {
            var i = new GameObject("Dot", typeof(Image)).GetComponent<Image>();
            i.transform.SetParent(parent, false);
            i.sprite = ProcTextures.Disc(); i.color = c; i.raycastTarget = false;
            var rt = (RectTransform)i.transform;
            rt.anchoredPosition = at; rt.sizeDelta = new Vector2(size, size);
            return rt;
        }

        public void Toggle()
        {
            bool open = !gameObject.activeSelf;
            if (open) transform.SetAsLastSibling();
            gameObject.SetActive(open);
            if (open) Place();
        }

        void LateUpdate() { if (_marksVersion != _world.MarksVersion) RebuildMarks(); Place(); }

        void Place()
        {
            float k = SizePx * 0.5f / Range;
            System.Numerics.Vector2 p = _world.Player.Pos;
            _me.anchoredPosition = new Vector2(Mathf.Clamp(p.X - CentreX, -Range, Range) * k, -Mathf.Clamp(p.Y - CentreZ, -Range, Range) * k);
        }
    }
}
