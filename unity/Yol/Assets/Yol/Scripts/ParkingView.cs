using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Yol.Core;

namespace Yol.Game
{
    // What the running parking exercise looks like in the world: slot lines, green guide line, cones, a "P" sign.
    public sealed class ParkingView : MonoBehaviour
    {
        sealed class Level
        {
            public ParkingLevel L; public GameObject Root; public Renderer Slot;
            public Transform[] ConeObj; public Cone[] Cone;
            public Transform Sign; public Vector3 SignPos;
            public bool Dressed;
        }
        readonly List<Level> _levels = new List<Level>();
        World _w;
        Material _yellow, _green;
        Mesh _coneMesh;

        public static ParkingView Create(World w, Transform parent)
        {
            var go = new GameObject("Parking");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<ParkingView>();
            v._w = w;
            v._yellow = Mats.Unlit(new Color(1f, 0.82f, 0.08f));
            v._green = Mats.Unlit(new Color(0.2f, 0.9f, 0.35f));
            var cm = new MeshBuilder();
            cm.Tube(new Vector3(0, 0, 0), Quaternion.identity, 0.24f, 0.24f, 0.05f, 12, Vector2.zero);       // base plate
            cm.Tube(new Vector3(0, 0.05f, 0), Quaternion.identity, 0.17f, 0.025f, 0.6f, 12, Vector2.zero);   // the cone
            v._coneMesh = cm.ToMesh("cone");
            foreach (ParkingLevel l in w.Levels) v.AddLevel(l);
            return v;
        }

        void Strip(MeshBuilder mb, System.Numerics.Vector2 a, System.Numerics.Vector2 b, float width)
        {
            var d = b - a; float len = d.Length();
            if (len < 0.01f) return;
            var dir = d / len; var side = new System.Numerics.Vector2(-dir.Y, dir.X) * (width * 0.5f);
            int n = Mathf.Max(1, Mathf.CeilToInt(len / 0.6f));
            Vector3 P(System.Numerics.Vector2 p) => YolSpace.ToUnity(p, _w.Heights.Sample(p.X, p.Y) + 0.08f);
            for (int i = 0; i < n; i++)
            {
                var p0 = a + dir * (len * i / n); var p1 = a + dir * (len * (i + 1) / n);
                mb.Face(P(p0 - side), P(p0 + side), P(p1 + side), P(p1 - side), Vector3.up, Vector2.zero);
            }
        }

        void AddLevel(ParkingLevel l)
        {
            var lv = new Level { L = l, Root = new GameObject("Level" + l.Number) };
            lv.Root.transform.SetParent(transform, false);
            var mb = new MeshBuilder();
            var f = l.Forward * (l.Length * 0.5f); var r = l.Right * (l.Width * 0.5f);
            var c = new[] { l.Center - f - r, l.Center - f + r, l.Center + f + r, l.Center + f - r };
            for (int i = 0; i < 4; i++) Strip(mb, c[i], c[(i + 1) % 4], 0.18f);
            Strip(mb, l.Center - l.Right * 0.5f, l.Center + l.Right * 0.5f, 0.1f);
            Strip(mb, l.Center - l.Forward * 0.5f, l.Center + l.Forward * 0.5f, 0.1f);
            lv.Slot = mb.ToObject("Slot", _yellow, lv.Root.transform, false).GetComponent<Renderer>();

            // Green guide line: dashes along the path, getting the eye to the slot.
            var pb = new MeshBuilder();
            for (int i = 0; i + 1 < l.Path.Count; i++)
            {
                var a = l.Path[i]; var b = l.Path[i + 1];
                var mid = (a + b) * 0.5f; var d = System.Numerics.Vector2.Normalize(b - a);
                Strip(pb, mid - d * 0.55f, mid + d * 0.55f, 0.45f);
            }
            // no guide line and no arrow: the driver reads the yard himself, as in a real parking test

            lv.Cone = l.Cones.ToArray();
            lv.ConeObj = new Transform[lv.Cone.Length];
            Material orange = Mats.Lit(new Color(1f, 0.38f, 0.05f), 0.3f);
            for (int i = 0; i < lv.Cone.Length; i++)
            {
                var g = new GameObject("Cone");
                g.transform.SetParent(lv.Root.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = _coneMesh;
                g.AddComponent<MeshRenderer>().sharedMaterial = orange;
                var p = lv.Cone[i].Pos;
                g.transform.position = YolSpace.ToUnity(p, _w.Heights.Sample(p.X, p.Y));
                lv.ConeObj[i] = g.transform;
            }

            // An arrow head where the guide line reaches the slot.
            if (false && l.Path.Count > 2)
            {
                var dir = System.Numerics.Vector2.Normalize(l.Path[l.Path.Count - 1] - l.Path[l.Path.Count - 3]);
                var side = new System.Numerics.Vector2(-dir.Y, dir.X);
                var tip = l.Center - dir * (l.Length * 0.5f);
                var ab = new MeshBuilder();
                Strip(ab, tip - dir * 1.3f + side * 0.9f, tip, 0.45f);
                Strip(ab, tip - dir * 1.3f - side * 0.9f, tip, 0.45f);
                ab.ToObject("Arrow", _green, lv.Root.transform, false);
            }
            if (l.Location == 0) { lv.Root.SetActive(false); _levels.Add(lv); return; }     // yards need no tall sign

            // A tall pole and a sign so the target can be seen from far away.
            Vector3 foot = YolSpace.ToUnity(l.Center + l.Forward * (l.Length * 0.5f + 1.2f), _w.Heights.Sample(l.Center.X, l.Center.Y));
            var poleMb = new MeshBuilder();
            poleMb.Box(foot + Vector3.up * 4.5f, new Vector3(0.18f, 9f, 0.18f), Quaternion.identity, Vector2.zero);
            poleMb.Box(foot + Vector3.up * 9.2f, new Vector3(2.6f, 1.5f, 0.12f), Quaternion.identity, Vector2.zero);
            poleMb.ToObject("Pole", _yellow, lv.Root.transform, false);
            var g2 = new GameObject("P", typeof(Canvas));
            g2.transform.SetParent(lv.Root.transform, false);
            g2.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)g2.transform; rt.sizeDelta = new Vector2(300, 160); rt.localScale = Vector3.one * 0.012f;
            Text t = Hud.Label(g2.transform, "P", 110, TextAnchor.MiddleCenter, new Color(0.05f, 0.05f, 0.05f));
            t.fontStyle = FontStyle.Bold;
            var sh = t.GetComponent<Shadow>(); if (sh != null) Destroy(sh);
            var trt = t.rectTransform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            lv.Sign = g2.transform; lv.SignPos = foot + Vector3.up * 9.2f;
            lv.Root.SetActive(false);
            _levels.Add(lv);
        }

        // Walls, parked cars and buses are only built when a yard is first played.
        void Dress(Level lv)
        {
            lv.Dressed = true;
            ParkingLevel l = lv.L;
            Stage.Yard(lv.Root.transform, l, _w.Heights.ArenaY - 0.005f);
            for (int i = 0; i < l.Parked.Count; i++)
            {
                ParkedCar p = l.Parked[i];
                var sim = new CarSim { Pos = p.Pos, Heading = p.Heading, Paint = p.Paint };
                if (i % 2 == 1) { sim.Owned = true; sim.Model = 1; }
                sim.Settle(_w.Heights, 0);
                CarView.Create(sim, lv.Root.transform);
            }
        }

        void LateUpdate()
        {
            bool parking = _w.Mode == GameMode.Parking;
            Camera cam = Camera.main;
            for (int i = 0; i < _levels.Count; i++)
            {
                Level lv = _levels[i];
                bool on = parking && _w.ActiveLevel == i;
                if (lv.Root.activeSelf != on) lv.Root.SetActive(on);
                if (!on) continue;
                if (lv.L.Location == 0 && !lv.Dressed) Dress(lv);
                lv.Slot.sharedMaterial = lv.L.Hold > 0.05f ? _green : _yellow;
                for (int k = 0; k < lv.Cone.Length; k++)
                {
                    Transform t = lv.ConeObj[k];
                    Vector3 ground = YolSpace.ToUnity(lv.Cone[k].Pos, _w.Heights.Sample(lv.Cone[k].Pos.X, lv.Cone[k].Pos.Y));
                    if (lv.Cone[k].Down) { t.rotation = Quaternion.Euler(0, 0, 90f); t.position = ground + Vector3.up * 0.22f; }     // knocked over: lies on its side
                    else { t.rotation = Quaternion.identity; t.position = ground; }
                }
                if (cam != null && lv.Sign != null)
                {
                    Vector3 d = lv.SignPos - cam.transform.position; d.y = 0;
                    if (d.sqrMagnitude > 0.01f) { lv.Sign.rotation = Quaternion.LookRotation(d); lv.Sign.position = lv.SignPos - d.normalized * 0.4f; }
                }
            }
        }
    }
}
