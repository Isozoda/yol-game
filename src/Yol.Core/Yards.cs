using System;
using System.Collections.Generic;
using System.Numerics;

namespace Yol.Core
{
    public struct ParkedCar { public Vector2 Pos; public float Heading; public int Paint; }
    public struct Block { public Vector2 Pos; public float Heading, HalfW, HalfL; }

    // The walled parking yards. They are invented game spaces, not places in the village:
    // they stand far outside the map, on a flat floor high above it.
    public sealed partial class World
    {
        public const int VillageLevels = 8;
        public const int YardLevels = 15;
        public static readonly Vector2 ShowroomPos = new Vector2(4400f, 0f);

        // Turtle routes: F = straight (metres), R / L = turn right / left (degrees) on an 8 m radius.
        static readonly string[] Routes =
        {
            "F20",               "F8 R90 F7",         "F8 L90 F7",         "F5 R90 F3 L90 F5",   "F8 R90 F2 R90 F6",
            "F12 R90 F9",        "F6 L90 F3 R90 F7",  "F8 L90 F2 L90 F8",  "F5 R90 F6 R90 F10",  "F6 L45 F6 R45 F8",
            "F5 R90 F3 L90 F3 R90 F6", "F10 L90 F6 L90 F4 R90 F6", "F6 R90 F6 L90 F6 L90 F6", "F14 R90 F4 R90 F4 R90 F5", "F5 L90 F5 R90 F5 R90 F5 L90 F6",
        };
        const float TurnRadius = 8f;

        static List<Vector2> Drive(string route, out float endHeading)
        {
            var pts = new List<Vector2> { Vector2.Zero };
            Vector2 p = Vector2.Zero; float h = 0;
            foreach (string step in route.Split(' '))
            {
                float v = float.Parse(step.Substring(1), System.Globalization.CultureInfo.InvariantCulture);
                if (step[0] == 'F')
                {
                    int n = Math.Max(1, (int)Math.Ceiling(v / 1.2f));
                    for (int i = 0; i < n; i++) { p += Geo.Forward(h) * (v / n); pts.Add(p); }
                }
                else
                {
                    float turn = v * (float)Math.PI / 180f * (step[0] == 'R' ? 1f : -1f);
                    int n = Math.Max(1, (int)Math.Ceiling(Math.Abs(turn) * TurnRadius / 1.2f));
                    float chord = 2f * TurnRadius * (float)Math.Sin(Math.Abs(turn) / n / 2f);
                    for (int i = 0; i < n; i++)
                    {
                        p += Geo.Forward(h + turn / n * 0.5f) * chord;
                        h += turn / n; pts.Add(p);
                    }
                }
            }
            endHeading = Geo.WrapAngle(h);
            return pts;
        }

        void BuildYards()
        {
            for (int i = 0; i < YardLevels; i++)
            {
                int d = i / 5;                       // difficulty 0..2
                var path = Drive(Routes[i], out float end);
                Vector2 mn = path[0], mx = path[0];
                foreach (var q in path) { mn = Vector2.Min(mn, q); mx = Vector2.Max(mx, q); }
                Vector2 origin = new Vector2(4600f + i * 120f, 0f);
                Vector2 shift = origin - (mn + mx) * 0.5f;
                for (int k = 0; k < path.Count; k++) path[k] += shift;

                var lv = new ParkingLevel
                {
                    Location = 0, Number = i + 1, Name = "Ҳавлӣ " + (i + 1),
                    Center = path[path.Count - 1], Heading = end,
                    Length = d == 0 ? 6.6f : d == 1 ? 5.9f : 5.4f, Width = d == 0 ? 3.6f : d == 1 ? 3.0f : 2.65f,
                    Reward = 200 + i * 120, TimeLimit = d == 0 ? 0f : d == 1 ? 90f : 70f, ParTime = d == 0 ? 0f : d == 1 ? 45f : 35f,
                    Start = path[0], StartHeading = 0f, Path = path,
                    YardCenter = origin,
                    YardHalf = new Vector2(Math.Max(13f, (mx.X - mn.X) * 0.5f + 8f), (mx.Y - mn.Y) * 0.5f + 9f),
                };
                lv.Info = d == 0 ? "конус" : d == 1 ? "конус · мошинҳо · вақт" : "танг · автобус · вақт";

                // Walls round the yard.
                Vector2 h = lv.YardHalf;
                Static.AddBox(origin + new Vector2(0, -h.Y - 0.4f), h.X + 0.8f, 0.4f, 0);
                Static.AddBox(origin + new Vector2(0, h.Y + 0.4f), h.X + 0.8f, 0.4f, 0);
                Static.AddBox(origin + new Vector2(-h.X - 0.4f, 0), 0.4f, h.Y, 0);
                Static.AddBox(origin + new Vector2(h.X + 0.4f, 0), 0.4f, h.Y, 0);

                // Parked cars each side of the slot.
                if (d > 0)
                {
                    float gap = lv.Width * 0.5f + CarSim.HalfWidth + 0.15f;
                    foreach (float s in new[] { -1f, 1f }) AddParked(lv, lv.Center + lv.Right * (s * gap), lv.Heading, (i + (s > 0 ? 2 : 1)) % 5);
                }
                else if (i >= 2) AddParked(lv, lv.Center + lv.Right * (lv.Width * 0.5f + 1.6f), lv.Heading, i % 5);

                // A parked bus somewhere it does not block the route.
                if (d == 2)
                {
                    Vector2[] spots = { new Vector2(-h.X + 2f, -h.Y + 7f), new Vector2(h.X - 2f, -h.Y + 7f), new Vector2(-h.X + 2f, h.Y - 7f), new Vector2(h.X - 2f, h.Y - 7f) };
                    foreach (var sp in spots)
                    {
                        Vector2 c = origin + sp; bool clear = true;
                        foreach (var q in path) if (Math.Abs(q.X - c.X) < 4.6f && Math.Abs(q.Y - c.Y) < 7.5f) { clear = false; break; }
                        if (!clear) continue;
                        var bus = new Block { Pos = c, Heading = 0, HalfW = 1.25f, HalfL = 4.8f };
                        lv.Buses.Add(bus); Static.AddBox(bus.Pos, bus.HalfW, bus.HalfL, bus.Heading);
                        break;
                    }
                }

                // Cones along the route.
                float lane = d == 0 ? 2.5f : d == 1 ? 2.3f : 2.1f;
                for (int k = 3; k < path.Count - 1; k += 3)
                {
                    Vector2 dir = Vector2.Normalize(path[k + 1] - path[k]);
                    Vector2 nrm = new Vector2(-dir.Y, dir.X);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vector2 q = path[k] + nrm * (s * lane);
                        if (Vector2.Distance(q, lv.Center) < lv.Length * 0.5f + 1.2f || Vector2.Distance(q, lv.Start) < 3.5f) continue;
                        if (Static.Overlaps(q, 0.5f)) continue;
                        bool onRoute = false;      // another part of the same route runs here
                        foreach (var r in path) if (Vector2.Distance(r, q) < lane - 0.15f) { onRoute = true; break; }
                        bool crowded = false; foreach (var cn in lv.Cones) if (Vector2.Distance(cn.Pos, q) < 1.6f) { crowded = true; break; }
                        if (!onRoute && !crowded) lv.Cones.Add(new Cone { Pos = q });
                    }
                }
                Levels.Add(lv);
            }
        }

        void AddParked(ParkingLevel lv, Vector2 pos, float heading, int paint)
        {
            lv.Parked.Add(new ParkedCar { Pos = pos, Heading = heading, Paint = paint });
            Static.AddBox(pos, CarSim.HalfWidth, CarSim.HalfLength, heading);
        }
    }
}
