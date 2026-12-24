using System;
using System.Collections.Generic;
using System.Numerics;

namespace Yol.Core
{
    public sealed class InteriorBox { public Vector2 C; public float W, D, H, Y0; public int Mat; public bool Solid; }

    // A generated room far outside the map. IT IS NOT THE REAL INSIDE of any real house or shop: nobody knows what they look like.
    public sealed class InteriorRoom
    {
        public int Kind;                 // 0 shop, 1 house
        public string Name = "";
        public Vector2 Origin;
        public float HalfW, HalfD;
        public Vector2 Spawn, ExitZone, Counter, Keeper, Person;
        public readonly List<InteriorBox> Boxes = new List<InteriorBox>();

        public Vector2 W(Vector2 local) => Origin + local;
        public void Box(float x, float z, float w, float d, float h, int mat, bool solid, float y0 = 0f) =>
            Boxes.Add(new InteriorBox { C = new Vector2(x, z), W = w, D = d, H = h, Y0 = y0, Mat = mat, Solid = solid });
    }

    public sealed partial class World
    {
        // Mat ids: 0 wall, 1 counter wood, 2 shelf, 3 red, 4 blue, 5 green, 6 yellow, 7 white, 8 sofa, 9 carpet, 10 carpet border, 11 table, 12 black (TV), 13 lit window, 14 cupboard, 15 door frame
        public readonly List<InteriorRoom> Rooms = new List<InteriorRoom>();
        public int InRoom = -1; public string RoomLabel = "";
        Vector2 _outPos; float _outHeading;

        static void Walls(InteriorRoom r, float hw, float hd)
        {
            const float t = 0.3f, h = 3.0f, door = 0.75f;
            r.Box(0, -hd - t / 2, 2 * hw + 2 * t, t, h, 0, true);
            r.Box(-hw - t / 2, 0, t, 2 * hd, h, 0, true);
            r.Box(hw + t / 2, 0, t, 2 * hd, h, 0, true);
            float seg = hw - door;
            r.Box(-door - seg / 2, hd + t / 2, seg, t, h, 0, true);
            r.Box(door + seg / 2, hd + t / 2, seg, t, h, 0, true);
            r.Box(0, hd + t / 2, 2 * door, t, h - 2.2f, 0, false, 2.2f);           // above the door
            r.Box(-door, hd + t / 2, 0.1f, t + 0.05f, 2.2f, 15, false); r.Box(door, hd + t / 2, 0.1f, t + 0.05f, 2.2f, 15, false);
        }

        void BuildInteriors(Rng rng)
        {
            var shop = new InteriorRoom { Kind = 0, Origin = new Vector2(8000, 0), HalfW = 4.5f, HalfD = 3.5f, Name = "Мағоза" };
            Walls(shop, 4.5f, 3.5f);
            for (int i = -1; i <= 1; i++)
            {
                shop.Box(i * 3.0f, -3.15f, 2.4f, 0.5f, 2.0f, 2, true);
                for (int row = 0; row < 4; row++)
                    for (int k = 0; k < 6; k++) shop.Box(i * 3.0f - 1.0f + k * 0.4f, -2.85f, 0.28f, 0.12f, 0.26f, 3 + rng.Int(5), false, 0.2f + row * 0.45f);
            }
            shop.Box(3.9f, -0.2f, 0.8f, 1.3f, 1.9f, 7, true);                          // the fridge
            shop.Box(-3.9f, 0.2f, 0.8f, 1.6f, 1.2f, 2, true);                          // a side shelf
            for (int k = 0; k < 4; k++) shop.Box(-3.9f, -0.4f + k * 0.4f, 0.3f, 0.25f, 0.3f, 3 + k, false, 1.2f);
            shop.Box(0, -1.2f, 4.0f, 0.8f, 1.0f, 1, true);                             // the counter
            for (int k = 0; k < 5; k++) shop.Box(-1.4f + k * 0.7f, -1.2f, 0.3f, 0.25f, 0.28f, 3 + k % 4, false, 1.0f);
            shop.Spawn = new Vector2(0, 2.4f); shop.ExitZone = new Vector2(0, 3.0f); shop.Counter = new Vector2(0, -1.2f); shop.Keeper = new Vector2(0, -2.1f);
            Rooms.Add(shop);

            var house = new InteriorRoom { Kind = 1, Origin = new Vector2(8040, 0), HalfW = 5.5f, HalfD = 4.0f, Name = "Хона" };
            Walls(house, 5.5f, 4.0f);
            house.Box(0, -0.4f, 6.4f, 4.4f, 0.03f, 9, false);                           // the carpet
            house.Box(0, -0.4f, 6.8f, 4.8f, 0.02f, 10, false);
            house.Box(0, -3.45f, 9.0f, 0.9f, 0.4f, 8, true);                            // sitting mattresses along the wall
            house.Box(-4.95f, -0.6f, 0.9f, 5.0f, 0.4f, 8, true);
            house.Box(0, -0.4f, 2.6f, 1.2f, 0.45f, 11, false);                          // the low table
            for (int k = 0; k < 4; k++) house.Box(-0.9f + k * 0.6f, -0.4f, 0.3f, 0.3f, 0.12f, 6 + k % 2, false, 0.45f);
            house.Box(5.1f, 1.0f, 0.6f, 2.0f, 2.1f, 14, true);                          // cupboard
            house.Box(4.9f, -2.6f, 0.7f, 1.6f, 0.6f, 14, true); house.Box(4.9f, -2.6f, 0.1f, 1.2f, 0.7f, 12, false, 0.6f);     // TV on a cabinet
            house.Box(-3.0f, -3.84f, 1.6f, 0.05f, 1.2f, 13, false, 1.1f); house.Box(3.0f, -3.84f, 1.6f, 0.05f, 1.2f, 13, false, 1.1f);
            house.Spawn = new Vector2(0, 3.0f); house.ExitZone = new Vector2(0, 3.6f); house.Person = new Vector2(-2.4f, 1.2f);
            Rooms.Add(house);

            foreach (var r in Rooms)
                foreach (var b in r.Boxes) if (b.Solid) Static.AddBox(r.W(b.C), b.W / 2, b.D / 2, 0f);
        }

        // What the action button does here: 0 nothing, 1 enter a shop, 2 enter a house, 3 leave, 4 buy (counter or kiosk).
        public int ActionKind(out string label)
        {
            label = "";
            if (PlayerCar >= 0 || Mode != GameMode.Free) return 0;
            if (InRoom >= 0)
            {
                var r = Rooms[InRoom];
                if (Vector2.Distance(Player.Pos, r.W(r.ExitZone)) < 1.9f) { label = "БАРОМАД"; return 3; }
                if (r.Kind == 0 && Vector2.Distance(Player.Pos, r.W(r.Counter)) < 2.7f) { label = "ХАРИД"; return 4; }
                return 0;
            }
            foreach (var p in Map.places)
                if (p.kind == "shop" && Vector2.Distance(new Vector2(p.x, p.z), Player.Pos) < 11f)
                {
                    if (p.name == "Ларёк") { label = "ХАРИД"; return 4; }
                    label = "ДОХИЛ"; return 1;
                }
            foreach (var y in HouseYards) if (Vector2.Distance(y.Gate, Player.Pos) < 3.5f) { label = "ДОХИЛ"; return 2; }
            return 0;
        }

        public void DoAction()
        {
            int k = ActionKind(out _);
            if (k == 0) return;
            if (k == 4) { if (ShopOpen) CloseShop(); else OpenShop(); return; }
            if (k == 3) { LeaveRoom(); return; }
            ShopOpen = false;
            _outPos = Player.Pos; _outHeading = Player.Heading;
            if (k == 2)
            {
                HouseYard near = null; float best = 1e9f;
                foreach (var y in HouseYards) { float d = Vector2.Distance(y.Gate, Player.Pos); if (d < best) { best = d; near = y; } }
                if (near != null) _outPos = near.Outside;
            }
            InRoom = k == 1 ? 0 : 1;
            var r = Rooms[InRoom];
            Player.Pos = r.W(r.Spawn); Player.Heading = 0f; Player.Y = Heights.Sample(Player.Pos.X, Player.Pos.Y);
            string at = ""; float bd = 1e9f;
            if (k == 1) foreach (var p in Map.places) if (p.kind == "shop") { float d = Vector2.Distance(new Vector2(p.x, p.z), _outPos); if (d < bd) { bd = d; at = p.name; } }
            RoomLabel = k == 1 ? "Мағозаи " + at : "Хона";
            foreach (var p in Map.places) if (k == 2 && p.name == "Хонаи мо" && Vector2.Distance(new Vector2(p.x, p.z), _outPos) < 30f) RoomLabel = "Хонаи мо";
            r.Name = RoomLabel; ShopName = RoomLabel;
            Say("Дохили " + RoomLabel + " — сохтаи бозӣ, на дохили воқеӣ", 5f);
        }

        public void LeaveRoom()
        {
            if (InRoom < 0) return;
            ShopOpen = false; InRoom = -1;
            Player.Pos = _outPos; Player.Heading = _outHeading + (float)Math.PI; Player.Y = Heights.Sample(Player.Pos.X, Player.Pos.Y);
        }
    }
}
