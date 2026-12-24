using System;
using System.Collections.Generic;
using System.Numerics;

namespace Yol.Core
{
    public sealed class ShopItem { public string Name; public int Price; public float BoostSeconds; }

    // Punch and kick on foot, and the shops. A blow knocks a villager down; if somebody else saw it, the police are called.
    // Bought food and drink give a speed boost for a while.
    public sealed partial class World
    {
        public float AttackT; public int AttackKind;            // for the view: time left in the swing, 0 punch / 1 kick
        float _attackCd;
        public int Blows, KnockDowns;
        // The player's own marks on the big map (tap to add, tap a mark to remove). Saved with the game.
        public const int MaxMarks = 12;
        public readonly List<Vector2> Marks = new List<Vector2>(); public int MarksVersion;
        public void ToggleMark(Vector2 at, float removeRadius)
        {
            for (int i = 0; i < Marks.Count; i++) if (Vector2.Distance(Marks[i], at) < removeRadius) { Marks.RemoveAt(i); MarksVersion++; return; }
            if (Marks.Count >= MaxMarks) Marks.RemoveAt(0);
            Marks.Add(at); MarksVersion++;
        }
        public void ClearMarks() { Marks.Clear(); MarksVersion++; }
        public float Health = 5f; public int KnockedOut;
        public float Boost;                                     // seconds of extra running speed left
        public bool ShopOpen; public string ShopName = "";
        public readonly int[] Bag = new int[5];
        public static readonly ShopItem[] ShopItems =
        {
            new ShopItem { Name = "Нон", Price = 3, BoostSeconds = 40 },
            new ShopItem { Name = "Оби нӯшокӣ", Price = 2, BoostSeconds = 20 },
            new ShopItem { Name = "Шоколад", Price = 6, BoostSeconds = 60 },
            new ShopItem { Name = "Чипс", Price = 5, BoostSeconds = 45 },
            new ShopItem { Name = "Лимонад", Price = 4, BoostSeconds = 30 },
        };

        // Is the buy menu available here (the kiosk window, or the counter inside a shop)?
        public bool NearShop(out string name)
        {
            name = "";
            if (ActionKind(out _) != 4) return false;
            name = InRoom >= 0 ? RoomLabel : "Ларёк";
            if (InRoom < 0) foreach (var p in Map.places) if (p.kind == "shop" && p.name == "Ларёк") name = "Ларёк";
            return true;
        }

        public void StopPoliceForTest() => StopPolice();
        public void OpenShop() { if (NearShop(out string n)) { ShopOpen = true; ShopName = n; } }
        public void CloseShop() { ShopOpen = false; }

        public bool BuyFood(int item)
        {
            ShopItem it = ShopItems[item];
            if (Money < it.Price) { Say("Пул намерасад: " + it.Name + " " + it.Price + " сомонӣ", 3f); return false; }
            Money -= it.Price; Bag[item]++; Boost += it.BoostSeconds;
            Say(it.Name + " харидед (−" + it.Price + "). Қувват: " + (int)Boost + " сония", 3f);
            return true;
        }

        public void HurtPlayer(float amount)
        {
            if (Mode != GameMode.Free) return;
            Health -= amount; HitFlash = 0.4f;
            if (Health > 0) return;
            KnockedOut++; Health = 5f;
            int loss = Math.Min(Money, Math.Max(10, Money / 5)); Money -= loss;
            foreach (var v in Villagers) v.Angry = 0;
            Player.Pos = HomeSpot; Player.Y = Heights.Sample(Player.Pos.X, Player.Pos.Y); Player.Heading = HomeHeading;
            if (Wanted) StopPolice();
            Say("Бехуш шудед… дар назди хона ба худ омадед. Ҷарима: " + loss + " сомонӣ", 6f);
        }
        public float HitFlash;
        public Vector2 HomeSpot; public float HomeHeading;

        void StepFight(float dt, PlayerInput input)
        {
            if (HitFlash > 0) HitFlash -= dt;
            if (InRoom >= 0 && Player.Pos.Y - Rooms[InRoom].Origin.Y > Rooms[InRoom].HalfD + 0.25f) LeaveRoom();      // walked out of the door
            if (PlayerCar < 0 && Health < 5f) Health = Math.Min(5f, Health + dt * 0.08f);
            if (Boost > 0) Boost = Math.Max(0, Boost - dt);
            if (AttackT > 0) AttackT -= dt;
            if (_attackCd > 0) _attackCd -= dt;
            if (ShopOpen && (PlayerCar >= 0 || !NearShop(out _))) ShopOpen = false;
            if (PlayerCar >= 0 || Mode != GameMode.Free || ShopOpen || _attackCd > 0) return;
            if (!input.Punch && !input.Kick) return;
            bool kick = input.Kick;
            AttackKind = kick ? 1 : 0; AttackT = kick ? 0.7f : 0.5f; _attackCd = kick ? 0.8f : 0.55f; Blows++;
            Vector2 fwd = Geo.Forward(Player.Heading);
            int dmg = kick ? 2 : 1;
            Villager target = null; Pupil tp = null; Animal ts = null; float best = 2.0f;
            bool InFront(Vector2 pos, out float l) { Vector2 d = pos - Player.Pos; l = d.Length(); return l <= best && l > 1e-3f && Vector2.Dot(d / l, fwd) >= 0.35f; }
            foreach (var v in Villagers) if (v.Down <= 0 && InFront(v.Pos, out float l)) { best = l; target = v; tp = null; ts = null; }
            foreach (var p in Pupils) if (p.Visible && p.Down <= 0 && InFront(p.M.Pos, out float l)) { best = l; tp = p; target = null; ts = null; }
            foreach (var h in Herds) { var s = h.Shepherd; if (s != null && s.Visible && s.Down <= 0 && InFront(s.M.Pos, out float l)) { best = l; ts = s; target = null; tp = null; } }
            if (target == null && tp == null && ts == null) return;
            Vector2 at;
            bool fell;
            if (target != null)
            {
                target.Health -= dmg; target.Hurt = true; if (target.Health > 0) target.Angry = 14f;
                target.Pos += fwd * 0.5f; at = target.Pos; fell = target.Health <= 0;
                if (fell) { target.Down = 5f; target.Angry = 0; }
            }
            else if (tp != null)
            {
                tp.Health -= dmg; tp.M.Pos += fwd * 0.5f; at = tp.M.Pos; fell = tp.Health <= 0;
                if (fell) tp.Down = 5f;
            }
            else
            {
                ts.Health -= dmg; ts.M.Pos += fwd * 0.5f; at = ts.M.Pos; fell = ts.Health <= 0;
                if (fell) ts.Down = 5f;
            }
            if (!fell) return;
            KnockDowns++;
            bool seen = false;
            foreach (var v in Villagers) if (v != target && Vector2.Distance(v.Pos, at) < WitnessRange) seen = true;
            foreach (var p in Pupils) if (p != tp && p.Visible && Vector2.Distance(p.M.Pos, at) < WitnessRange) seen = true;
            foreach (var h in Herds) if (h.Shepherd != null && h.Shepherd != ts && h.Shepherd.Visible && Vector2.Distance(h.Shepherd.M.Pos, at) < WitnessRange) seen = true;
            if (seen) Alert("Задухӯрд! Касе дид — милиса меояд!");
            else Say("Касе надид… зуд дур шавед", 3f);
        }
    }
}
