using System;
using System.Collections.Generic;
using System.Numerics;

namespace Yol.Core
{
    public enum TaxiState { Idle, Waiting, Riding, AskFare }

    public sealed class TaxiDest { public string Name; public Vector2 Point; }

    // Taxi work: a passenger waits at the bus stop (the villagers call it "тагӣ чормағз"), says where he goes,
    // the player drives him there, then names the fare. The passengers are generated, not real people.
    // The stop is placed at the kiosk "Ларёк": its exact real position as a stop is an assumption.
    public sealed partial class World
    {
        public Vector2 TaxiStop; public bool HasTaxiStop;
        public readonly List<TaxiDest> TaxiPlaces = new List<TaxiDest>();
        public TaxiState Taxi = TaxiState.Idle;
        public TaxiDest TaxiTarget;
        public int TaxiLook;                              // which passenger look
        public float TaxiFair; public int[] FareChoices = new int[3];
        public string TaxiText = ""; public double TaxiTextUntil;
        public int TaxiRides, TaxiEarned;
        float _taxiTimer = 3f; double _rideStart; Rng _taxiRng;
        public Villager HailPerson; float _hailCd = 6f; Vector2 _rideFrom;

        static string DestName(PlaceData p)
        {
            if (p.kind == "school") return "Мактаб";
            if (p.kind == "mosque") return string.IsNullOrEmpty(p.name) ? "Масҷид" : p.name;
            if (p.kind == "hospital") return "Беморхона";
            if (p.kind == "shop") return p.name == "Магазин" ? p.name : "Мағозаи " + p.name;
            if (p.kind == "house") return p.name;
            return p.name;
        }

        void BuildTaxi(Rng rng)
        {
            _taxiRng = rng;
            foreach (var p in Map.places)
                if (p.kind == "shop" && p.name == "Ларёк")
                {
                    RoadHit h = Roads.Nearest(p.x, p.z, 80f);
                    Vector2 c = new Vector2(p.x, p.z);
                    TaxiStop = h.Found ? h.Point + Vector2.Normalize(c - h.Point + new Vector2(0.01f, 0)) * 3.2f : c;   // beside the road, in front of the kiosk
                    if (Static.Overlaps(TaxiStop, 0.5f)) TaxiStop = h.Found ? h.Point : c;
                    HasTaxiStop = true;
                }
            foreach (var p in Map.places)
            {
                bool ok = p.kind == "school" || p.kind == "mosque" || p.kind == "hospital" || p.kind == "stadium" ||
                          (p.kind == "shop" && p.name != "Ларёк") || p.name == "Хонаи мо" || p.name == "Лаби мазор" || p.name == "Гузари дарозак" || p.name.StartsWith("Ҷамоати");
                if (!ok) continue;
                RoadHit h = Roads.Nearest(p.x, p.z, 400f);
                Vector2 pt = h.Found ? h.Point : new Vector2(p.x, p.z);
                if (HasTaxiStop && Vector2.Distance(pt, TaxiStop) < 150f) continue;
                TaxiPlaces.Add(new TaxiDest { Name = p.kind == "stadium" ? "Варзишгоҳ" : DestName(p), Point = pt });
            }
        }

        void Say(string text, float seconds = 5f) { TaxiText = text; TaxiTextUntil = Time + seconds; }

        void StepTaxi(float dt)
        {
            if (!HasTaxiStop || TaxiPlaces.Count == 0) return;
            if (Mode == GameMode.Parking || Mode == GameMode.Menu) return;
            CarSim car = PlayerCar >= 0 ? Cars[PlayerCar] : null;
            if (_hailCd > 0) _hailCd -= dt;
            // a pedestrian next to a slow car waves and asks for a lift
            if (car != null && !car.Police && Taxi != TaxiState.Riding && Taxi != TaxiState.AskFare && !Wanted && _hailCd <= 0 && car.Vel.Length() < 2.5f)
                foreach (var v in Villagers)
                {
                    if (v.Taken || v.Down > 0 || v.Angry > 0 || v.Flee > 0 || Vector2.Distance(v.Pos, car.Pos) > 6f) continue;
                    TaxiDest d = null;
                    for (int k = 0; k < 30 && d == null; k++) { var c = TaxiPlaces[_taxiRng.Int(TaxiPlaces.Count)]; if (Vector2.Distance(c.Point, v.Pos) > 150f) d = c; }
                    if (d == null) break;
                    HailPerson = v; v.Taken = true; TaxiTarget = d; _rideFrom = v.Pos; Taxi = TaxiState.Riding; _rideStart = Time;
                    Say((v.Kind == 0 ? "Бародар" : "Додар") + ", маро ба «" + d.Name + "» бебаред?", 6f);
                    TaxiFair = Math.Max(5f, (float)Math.Round(Vector2.Distance(v.Pos, d.Point) * 1.25f / 40f / 5f) * 5f);
                    break;
                }
            switch (Taxi)
            {
                case TaxiState.Idle:
                    _taxiTimer -= dt;
                    if (_taxiTimer <= 0 && Vector2.Distance(Player.Pos, TaxiStop) > 12f) { Taxi = TaxiState.Waiting; TaxiLook = _taxiRng.Int(1000); }
                    break;
                case TaxiState.Waiting:
                    if (car != null && Vector2.Distance(car.Pos, TaxiStop) < 9f && car.Vel.Length() < 3f)
                    {
                        TaxiDest d = null;
                        for (int k = 0; k < 20 && d == null; k++) { var c = TaxiPlaces[_taxiRng.Int(TaxiPlaces.Count)]; if (c != TaxiTarget && Vector2.Distance(c.Point, TaxiStop) > 150f) d = c; }
                        TaxiTarget = d ?? TaxiPlaces[0];
                        Taxi = TaxiState.Riding; _rideStart = Time;
                        Say("Салом! Маро ба «" + TaxiTarget.Name + "» баред", 6f);
                        float dist = Vector2.Distance(TaxiStop, TaxiTarget.Point) * 1.25f;
                        TaxiFair = Math.Max(5f, (float)Math.Round(dist / 40f / 5f) * 5f);
                    }
                    break;
                case TaxiState.Riding:
                    if (car != null && Vector2.Distance(car.Pos, TaxiTarget.Point) < 16f && car.Vel.Length() < 2.5f)
                    {
                        Taxi = TaxiState.AskFare;
                        FareChoices[0] = (int)Math.Max(2, Math.Round(TaxiFair * 0.6f)); FareChoices[1] = (int)TaxiFair; FareChoices[2] = (int)Math.Round(TaxiFair * 2.2f);
                        Say("Расидем! Чанд сомонӣ мешавад?", 30f);
                    }
                    break;
            }
        }

        // The player names a price: 0 cheap, 1 fair, 2 dear. The passenger answers and pays.
        public void TaxiAnswer(int choice)
        {
            if (Taxi != TaxiState.AskFare) return;
            int asked = FareChoices[Math.Max(0, Math.Min(2, choice))], pay; string msg;
            float ratio = asked / TaxiFair;
            if (ratio <= 1.15f) { pay = asked; msg = ratio < 0.8f ? "Ташаккур, чӣ арзон! " + pay + " сомонӣ" : "Ма'қул. " + pay + " сомонӣ, ташаккур!"; }
            else if (ratio <= 1.7f) { pay = (int)TaxiFair; msg = "Каме қимат аст, " + pay + " медиҳам"; }
            else { pay = (int)Math.Max(2f, TaxiFair * 0.5f); msg = "Ин қадар қимат?! Ҳамин " + pay + " сомонӣ, бас!"; }
            Money += pay; TaxiEarned += pay; TaxiRides++;
            Say(msg + "  (+" + pay + ")", 6f);
            Taxi = TaxiState.Idle; _taxiTimer = 12f; _hailCd = 25f;
            if (HailPerson != null)
            {
                var v = HailPerson; HailPerson = null; v.Taken = false;
                RoadHit h = Roads.Nearest(TaxiTarget.Point.X, TaxiTarget.Point.Y, 80f);
                if (h.Found) { v.Road = h.Road; v.S = h.S; v.Pos = h.Point; v.Offset = 0; }
                else v.Pos = TaxiTarget.Point;
                v.Y = Heights.Sample(v.Pos.X, v.Pos.Y);
            }
        }
    }
}
