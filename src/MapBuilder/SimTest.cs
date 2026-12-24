using System.Numerics;
using System.Text.Json;
using Yol.Core;

namespace MapBuilder;

// Runs the game core on the built map without any graphics and checks basic behaviour.
public static class SimTest
{
    static int _fail;
    static void Check(bool ok, string what) { Console.WriteLine((ok ? "  ok    " : "  FAIL  ") + what); if (!ok) _fail++; }

    public static int Run(string mapPath)
    {
        var map = JsonSerializer.Deserialize<MapData>(File.ReadAllText(mapPath), new JsonSerializerOptions { IncludeFields = true });
        map.hasStart = false;           // the driving checks need a road under the car
        var w = new World(map);
        {
            var od = map.places.First(q => q.name == "Odil");
            var shop = new Vector2(od.x, od.z);
            Console.WriteLine($"shop {shop} heading {w.PlaceHeading[Array.IndexOf(map.places, od)]:F2} player {w.Player.Pos} dist {Vector2.Distance(shop, w.Player.Pos):F1}");
            foreach (var b in map.buildings) { var c = new Vector2(); int n = b.xz.Length/2; for (int i=0;i<n;i++) c += new Vector2(b.xz[2*i], b.xz[2*i+1]); c /= n; if (Vector2.Distance(c, shop) < 25) Console.WriteLine($"  bld {b.kind} at {c} d={Vector2.Distance(c, shop):F1} ring {n}"); }
        }
        Console.WriteLine($"start: player {w.Player.Pos}, car {w.Cars[0].Pos}");
        const float dt = 1f / 60f;
        Console.WriteLine($"World: {w.Roads.Roads.Count} road pieces, {w.Cars.Count} cars, {w.Villagers.Count} villagers, {w.Poles.Count} poles");
        Check(w.PlayerCar < 0 && w.CanEnter, "player starts on foot next to a car");

        Vector2 p0 = w.Player.Pos;
        for (int i = 0; i < 120; i++) w.Step(dt, new PlayerInput { Move = new Vector2(1, 0) });
        Check(Vector2.Distance(p0, w.Player.Pos) > 3f, $"walking moves the player ({Vector2.Distance(p0, w.Player.Pos):F1} m in 2 s)");
        for (int i = 0; i < 120; i++) w.Step(dt, new PlayerInput { Move = new Vector2(-1, 0) });

        w.Step(dt, new PlayerInput { ToggleVehicle = true });
        Check(w.PlayerCar == 0, "F enters the car");
        CarSim car = w.Cars[0];
        RoadHit onRoad0 = w.Roads.Nearest(0, 0, 3000f);          // the game starts off-road at the shop; this check wants a street
        if (onRoad0.Found) { car.Pos = onRoad0.Point; car.Vel = Vector2.Zero; }
        Vector2 c0 = car.Pos; float top = 0;
        for (int i = 0; i < 60 * 12; i++)
        {
            // Follow the road: steer towards a point 12 m ahead on the nearest road.
            RoadHit h = w.Roads.Nearest(car.Pos.X, car.Pos.Y, 60f);
            float steer = 0;
            if (h.Found)
            {
                Road r = w.Roads.Roads[h.Road];
                r.PointAt(h.S, out Vector2 t);
                float dir = Vector2.Dot(t, car.Forward) >= 0 ? 1 : -1;
                Vector2 aim = r.PointAt(h.S + dir * 12f, out _);
                steer = Math.Clamp(Geo.WrapAngle(Geo.HeadingOf(aim - car.Pos) - car.Heading) * 2.5f, -1, 1);
            }
            w.Step(dt, new PlayerInput { Throttle = 1, Steer = steer });
            top = Math.Max(top, car.SpeedKmh);
        }
        Check(Vector2.Distance(c0, car.Pos) > 40f, $"driving 12 s moves the car {Vector2.Distance(c0, car.Pos):F0} m, top {top:F0} km/h, surface {car.Surface}");
        Check(!float.IsNaN(car.Pos.X) && !float.IsNaN(car.Y), "no NaN in the car state");
        Check(Math.Abs(car.Y - w.Heights.Sample(car.Pos.X, car.Pos.Y)) < 1.5f, "car sits on the terrain");

        for (int i = 0; i < 240; i++) w.Step(dt, new PlayerInput { Throttle = -1 });
        float vBrake = car.Vel.Length();
        for (int i = 0; i < 120; i++) w.Step(dt, new PlayerInput { Handbrake = true });
        Check(car.Vel.Length() < 0.5f, $"brake + handbrake stop the car ({vBrake:F1} → {car.Vel.Length():F2} m/s)");
        w.Step(dt, new PlayerInput { ToggleVehicle = true });
        Check(w.PlayerCar < 0 && !w.Player.Hidden, "F exits the stopped car");

        // Off-road is slower than the road.
        var off = new CarSim { Pos = new Vector2(600, 900), Heading = 0, Occupied = true };
        w.Cars.Add(off); w.PlayerCar = w.Cars.Count - 1;
        float offTop = 0;
        for (int i = 0; i < 60 * 10; i++) { w.Step(dt, new PlayerInput { Throttle = 1 }); if (off.Surface == Surface.OffRoad) offTop = Math.Max(offTop, off.ForwardSpeed * 3.6f); }
        Check(offTop < CarSim.TopSpeed(Surface.Asphalt) * 3.6f * 0.6f, $"off-road top speed is limited ({offTop:F0} km/h)");

        var v0 = w.Villagers.Select(v => v.Pos).ToArray();
        for (int i = 0; i < 600; i++) w.Step(dt, new PlayerInput());
        int moved = w.Villagers.Where((v, i) => Vector2.Distance(v.Pos, v0[i]) > 2f).Count();
        Check(w.Villagers.Count == 0 || moved > w.Villagers.Count / 2, $"{moved}/{w.Villagers.Count} villagers walked more than 2 m in 10 s");
        Check(w.Villagers.All(v => !float.IsNaN(v.Pos.X)), "no NaN in villagers");

        var t0 = w.Traffic.Select(d => d.Car.Pos).ToArray();
        float onRoad = 0; int samples = 0;
        for (int i = 0; i < 60 * 40; i++)
        {
            w.Step(dt, new PlayerInput());
            if (i % 60 == 0) foreach (var d in w.Traffic) { samples++; if (w.Roads.SurfaceAt(d.Car.Pos.X, d.Car.Pos.Y) != Surface.OffRoad) onRoad++; }
        }
        int drove = w.Traffic.Where((d, i) => Vector2.Distance(d.Car.Pos, t0[i]) > 25f).Count();
        Check(w.Traffic.Count == 0 || drove >= (w.Traffic.Count + 1) / 2, $"{drove}/{w.Traffic.Count} traffic cars drove more than 25 m in 40 s");
        Check(samples == 0 || onRoad / samples > 0.8f, $"traffic stays on the roads ({onRoad / Math.Max(1, samples):P0})");
        Check(w.Traffic.All(d => !float.IsNaN(d.Car.Pos.X)), "no NaN in traffic");
        Check(w.Cars[0].Ai == false && w.Player.Pos != Vector2.Zero, "player car is not a traffic car");


        // Parking exercises, the market, money and saving.
        {
            Console.WriteLine($"parking: {w.Levels.Count} levels, market at {(w.Dealer.Found ? w.Dealer.Pos.ToString() : "none")}");
            foreach (var l in w.Levels) Console.WriteLine($"  level {l.Number} '{l.Name}' {l.Info} start {l.Start} slot {l.Center} cones {l.Cones.Count} limit {l.TimeLimit}");
            Check(w.Levels.Count == World.VillageLevels + World.YardLevels, $"{w.Levels.Count} parking levels were placed (village + yards)");
            {
                int blockedRoutes = 0, noFinish = 0;
                for (int i = World.VillageLevels; i < w.Levels.Count; i++)
                {
                    var y = w.Levels[i]; bool blocked = false;
                    for (int k = 0; k < y.Path.Count; k++)
                    {
                        var at = y.Path[k];
                        var dir = Vector2.Normalize(k + 1 < y.Path.Count ? y.Path[k + 1] - at : at - y.Path[k - 1]);
                        var side = new Vector2(-dir.Y, dir.X);
                        foreach (var cn in y.Cones) if (Math.Abs(Vector2.Dot(cn.Pos - at, dir)) < CarSim.HalfLength + 0.15f && Math.Abs(Vector2.Dot(cn.Pos - at, side)) < CarSim.HalfWidth + 0.15f) blocked = true;
                        foreach (float o in new[] { -CarSim.DiscOffset, CarSim.DiscOffset }) if (w.Static.Overlaps(at + dir * o, CarSim.DiscRadius)) blocked = true;
                    }
                    if (blocked) { blockedRoutes++; Console.WriteLine($"  yard {y.Number} route is blocked"); }
                    var probe = new CarSim { Pos = y.Center, Heading = y.Heading };
                    if (!y.Fits(probe, out _, out _, out _)) noFinish++;
                }
                Check(blockedRoutes == 0, "every yard route is clear of cones, walls, cars and buses");
                Check(noFinish == 0, "a car in the middle of every yard slot counts as parked");
                Check(w.IsUnlocked(World.VillageLevels) && !w.IsUnlocked(World.VillageLevels + 1), "the yard chain opens one level at a time");
            }
            Check(w.Dealer.Found, "the car market was placed");
            Console.WriteLine($"  info  {w.HouseYards.Count} house yards of {w.Map.buildings.Length} buildings");
            Check(w.HouseYards.Count > 20, "walled courtyards were generated round the houses");
            LifeChecks(w);
            var pw = new World(map);
            Check(!pw.IsUnlocked(1) && pw.IsUnlocked(0), "only the first level is open at the start");
            Check(pw.StartLevel(0) && pw.PlayerCar == 0 && Vector2.Distance(pw.Cars[0].Pos, pw.Levels[0].Start) < 0.1f, "starting a level puts the car at its start");
            var lv = pw.Levels[0];
            // Slightly off the mark: not parked yet.
            pw.Cars[0].Pos = lv.Center + lv.Right * 2.5f; pw.Cars[0].Heading = lv.Heading; pw.Cars[0].Vel = Vector2.Zero;
            for (int i = 0; i < 150; i++) pw.Step(dt, new PlayerInput { Handbrake = true });
            Check(pw.Money == 0 && pw.SessionState == 0, "no reward when the car stands outside the slot");
            pw.Cars[0].Pos = lv.Center + lv.Forward * 0.2f; pw.Cars[0].Heading = lv.Heading + 0.05f;
            for (int i = 0; i < 150; i++) pw.Step(dt, new PlayerInput { Handbrake = true });
            Check(pw.SessionState == 1 && lv.Done && pw.EarnedStars == 3 && pw.Money == lv.Reward, $"parked cleanly: 3 stars, +{lv.Reward} somoni");
            Check(pw.IsUnlocked(1), "finishing a level opens the next one");
            // A hard level: knocking cones costs stars; the clock can run out.
            pw.Levels[1].Stars = 1; pw.Levels[2].Stars = 1; pw.Levels[3].Stars = 1; pw.Levels[4].Stars = 1;
            Check(pw.StartLevel(4), "a harder level starts");
            var hard = pw.Levels[4];
            Check(hard.Cones.Count > 4 && hard.TimeLimit > 0, $"the harder level has {hard.Cones.Count} cones and a clock");
            for (int i = 0; i < 60; i++) pw.Step(dt, new PlayerInput { Handbrake = true });
            pw.Cars[0].Pos = hard.Cones[0].Pos; pw.Step(dt, new PlayerInput { Handbrake = true });
            Check(pw.Hits >= 1 && hard.Cones[0].Down, "driving into a cone knocks it over and counts a hit");
            for (int i = 0; i < (int)(hard.TimeLimit * 60) + 120; i++) { pw.Cars[0].Vel = Vector2.Zero; pw.Step(dt, new PlayerInput { Handbrake = true }); }
            Check(pw.SessionState == 2, "the level fails when the clock runs out");
            Check(pw.Retry() && pw.SessionState == 0 && pw.Hits == 0, "retry starts again clean");
            pw.Cars[0].Pos = hard.Center; pw.Cars[0].Heading = hard.Heading; pw.Cars[0].Vel = Vector2.Zero;
            for (int i = 0; i < 150; i++) pw.Step(dt, new PlayerInput { Handbrake = true });
            Check(pw.SessionState == 1 && pw.EarnedStars >= 1, $"finishing the harder level: {pw.EarnedStars} star(s), +{pw.EarnedMoney}");
            // Market: leave the car, walk to it, buy.
            pw.PlayerCar = -1; pw.Cars[0].Occupied = false; pw.Player.Hidden = false; pw.Mode = GameMode.Free;
            Check(!pw.Buy(3), "cannot buy away from the market");
            pw.Player.Pos = pw.Dealer.Pos;
            pw.Money = 100;
            Check(!pw.Buy(3) && pw.LastEvent == GameEvent.NoMoney, "cannot buy without enough money");
            pw.Money = 50000; int before = pw.Cars.Count;
            Check(pw.Buy(3) && pw.Cars.Count == before + 1 && pw.Money == 50000 - Catalogue.Get(3).Price, "buying a car adds it and takes the money");
            var bought = pw.Cars[pw.Cars.Count - 1];
            Check(bought.Owned && bought.Model == 3 && pw.SelectedCar == pw.Cars.Count - 1, "the bought car is yours and selected");
            pw.Player.Pos = new Vector2(-9000, -9000);
            Check(pw.Buy(1, true), "buying from the garage menu works from anywhere");
            // Save and load into a fresh world.
            bought.Pos += new Vector2(40, 20); bought.Heading = 1.0f;
            Vector2 away = pw.Cars[0].Pos; pw.EnterMenu();
            Check(Vector2.Distance(away, pw.Cars[0].Pos) > 1f, "leaving a level puts your car back where it was");
            string json = JsonSerializer.Serialize(pw.Export(), new JsonSerializerOptions { IncludeFields = true });
            var back = JsonSerializer.Deserialize<SaveData>(json, new JsonSerializerOptions { IncludeFields = true });
            var nw = new World(map);
            var added = nw.Import(back);
            Check(nw.Money == pw.Money && nw.Levels[0].Stars == 3 && nw.Levels[4].Stars == pw.Levels[4].Stars, "money and level stars are restored");
            Check(added.Count == 2 && Vector2.Distance(added[0].Pos, bought.Pos) < 0.01f && added[0].Model == 3, "the bought cars come back where they were left");
            Check(Vector2.Distance(nw.Cars[0].Pos, pw.Cars[0].Pos) < 0.01f, "the first car comes back where it was left");
        }
        TaxiChecks(w); PoliceChecks(w); FightChecks(w); MayhemChecks(w);
        Console.WriteLine(_fail == 0 ? "SIM OK" : $"SIM FAILED: {_fail}");
        return _fail == 0 ? 0 : 1;
    }

    static void LifeChecks(World w)
    {
        int animals = 0; foreach (var h in w.Herds) animals += h.Animals.Count;
        Console.WriteLine($"  info  {w.Herds.Count} herds, {animals} animals, {w.Pupils.Count} pupils");
        Check(w.Herds.Count == 2 && animals > 20, "two herds with animals exist");
        Check(w.HasSchool && w.Pupils.Count > 10, "pupils exist");
        w.SetHour(10f);
        int s1 = 0; foreach (var p in w.Pupils) if (p.InSchool && p.Shift == 1) s1++;
        Check(s1 > 0, "first-shift pupils are in lessons at 10:00");
        w.SetHour(15f);
        int in2 = 0; foreach (var p in w.Pupils) if (p.Shift == 2 && p.InSchool) in2++;
        Check(in2 > 0, "second-shift pupils are in lessons at 15:00");
        w.SetHour(10.5f);
        int pasture = 0; foreach (var h in w.Herds) foreach (var a in h.Animals) if (System.Numerics.Vector2.Distance(a.M.Pos, h.Pasture) < 40f) pasture++;
        Check(pasture > animals * 0.9f, "at 10:30 the animals are out on the pasture");
        w.SetHour(5f); float dt = 0.1f; int steps = (int)(20f * World.GameHourSeconds / dt);
        for (int i = 0; i < steps; i++) w.StepLifeOnly(dt);
        int skips = 0, home2 = 0; foreach (var h in w.Herds) foreach (var a in h.Animals) { skips += a.M.Skips; if (System.Numerics.Vector2.Distance(a.M.Pos, a.Spot) < 4f) home2++; }
        foreach (var p in w.Pupils) skips += p.M.Skips;
        int sr = 0, sf = 0, pr = 0, pf = 0; foreach (var h in w.Herds) foreach (var a in h.Animals) { sr += a.M.SkipsRoad; sf += a.M.SkipsFree; }
        foreach (var p in w.Pupils) { pr += p.M.SkipsRoad; pf += p.M.SkipsFree; }
        int nearGate = 0, nearGather = 0, byKind0 = 0, byKind12 = 0; foreach (var h in w.Herds) foreach (var a in h.Animals) if (a.M.Skips > 0) { if (System.Numerics.Vector2.Distance(a.M.LastSkip, a.Yard.Gate) < 6f) nearGate++; if (System.Numerics.Vector2.Distance(a.M.LastSkip, h.Gather) < 15f) nearGather++; if (a.Kind == 0) byKind0++; else byKind12++; }
        Console.WriteLine($"  info  stuck animals: near gate {nearGate}, near gather {nearGather}, cows {byKind0}, small {byKind12}");
        Console.WriteLine($"  info  animal skips road/free {sr}/{sf}, pupil skips {pr}/{pf}");
        Console.WriteLine($"  info  after a day: {home2}/{animals} animals home, {skips} stuck jumps");
        Check(home2 > animals * 0.8f, "in the evening the animals are back in their yards");
        Check(skips < (animals + w.Pupils.Count) * 0.4f, "few animals got stuck on the way");
    }

    static void TaxiChecks(World w)
    {
        Console.WriteLine($"  info  taxi stop {w.HasTaxiStop}, {w.TaxiPlaces.Count} destinations");
        Check(w.HasTaxiStop && w.TaxiPlaces.Count >= 5, "taxi stop and destinations exist");
        w.EnterFreeRoam(); w.Step(0.05f, new PlayerInput());
        var car = w.Cars[0]; w.PlayerCar = 0; car.Occupied = true; w.Player.Hidden = true;
        for (int i = 0; i < 400 && w.Taxi != TaxiState.Waiting; i++) w.Step(0.05f, new PlayerInput());
        Check(w.Taxi == TaxiState.Waiting, "a passenger appears at the stop");
        car.Pos = w.TaxiStop; car.Vel = System.Numerics.Vector2.Zero;
        w.Step(0.05f, new PlayerInput());
        Check(w.Taxi == TaxiState.Riding && w.TaxiTarget != null, "the passenger boards and names a destination: " + (w.TaxiTarget?.Name ?? "?"));
        car.Pos = w.TaxiTarget.Point; car.Vel = System.Numerics.Vector2.Zero;
        w.Step(0.05f, new PlayerInput());
        Check(w.Taxi == TaxiState.AskFare, "at the destination he asks the fare");
        int m0 = w.Money; w.TaxiAnswer(1);
        Check(w.Money > m0 && w.Taxi == TaxiState.Idle, "the fair price is paid: +" + (w.Money - m0));
    }

    static void PoliceChecks(World w)
    {
        w.EnterFreeRoam();
        // a parked car near a villager
        CarSim parked = null; foreach (var c in w.Cars) if (!c.Owned && !c.Ai && !c.Police) { parked = c; break; }
        Check(parked != null, "there is a parked car to steal");
        if (parked == null) return;
        w.Villagers[0].Pos = parked.Pos + new System.Numerics.Vector2(10, 0);
        w.Player.Pos = parked.Pos + new System.Numerics.Vector2(2, 0); w.PlayerCar = -1; w.Player.Hidden = false;
        w.Cars[0].Occupied = false;
        var inp = new PlayerInput { ToggleVehicle = true };
        w.Step(0.02f, inp);
        Check(w.PlayerCar >= 0 && w.Wanted, "stealing a car in front of a witness starts a chase");
        int caughtAt = -1; int money0 = w.Money = 500;
        var still = new PlayerInput();
        for (int i = 0; i < 1500 && w.Wanted; i++) { w.Step(0.1f, still); if (!w.Wanted) caughtAt = i; if (i % 100 == 0) Console.WriteLine($"   t={i/10}s dist {System.Numerics.Vector2.Distance(w.Police[0].Car.Pos, w.Player.Pos):F0} / {System.Numerics.Vector2.Distance(w.Police[1].Car.Pos, w.Player.Pos):F0} v={w.Police[0].Car.Vel.Length():F1} esc={w.EscapeTimer:F1}"); }
        { var u = w.Police[0]; var pr = w.Roads.Nearest(w.Player.Pos.X, w.Player.Pos.Y, 500f); var cr = w.Roads.Nearest(u.Car.Pos.X, u.Car.Pos.Y, 500f);
          Console.WriteLine($"   police {u.Car.Pos} aim {u.Aim} player {w.Player.Pos} playerRoadDist {pr.Distance:F1} (road {pr.Road}) policeRoadDist {cr.Distance:F1} (road {cr.Road}) overlapsAhead {w.Static.Overlaps(u.Car.Pos + u.Car.Forward * 3f, 1f)}"); }
        Console.WriteLine($"   escapes {w.Escapes} fines {w.Fines} wanted {w.Wanted} wantedTime {w.WantedTime:F0}");
        Console.WriteLine($"  info  police reached the stationary thief after {caughtAt / 10f:F0} s, fine {w.LastFine}");
        Check(caughtAt > 0 && w.Fines == 1 && w.Money < money0, "the police catch a thief who stops and fine him");
        Check(!(w.Police[0].Active) && Math.Abs((parked.Pos - parked.HomePos).Length()) < 0.5f, "the car is taken back to where it stood");
        // a second theft of the same car after being caught
        w.Player.Pos = parked.Pos + new System.Numerics.Vector2(2, 0); w.PlayerCar = -1; w.Player.Hidden = false;
        Console.WriteLine($"   after bust: PlayerCar {w.PlayerCar} CanEnter {w.CanEnter} occupied {parked.Occupied} ai {parked.Ai} police {parked.Police}");
        w.Step(0.02f, new PlayerInput());
        Check(w.CanEnter, "the stolen car can be entered again after the bust");
        w.Step(0.02f, inp);
        Check(w.PlayerCar >= 0, "a second theft of the same car works");
        for (int i = 0; i < 60; i++) w.Step(0.05f, new PlayerInput { Throttle = 1f });
        for (int i = 0; i < 200 && w.Cars[w.PlayerCar].Vel.Length() > 2.5f; i++) w.Step(0.05f, new PlayerInput { Throttle = -1f });
        w.Step(0.02f, inp);
        Console.WriteLine($"   after exit: PlayerCar {w.PlayerCar} CanEnter {w.CanEnter} wanted {w.Wanted}");
        Check(w.PlayerCar < 0, "the thief can step out again");
        w.Step(0.02f, new PlayerInput());
        Check(w.CanEnter, "and can get back in");
    }

    static void MayhemChecks(World w)
    {
        // numerics alias below
        w.EnterFreeRoam(); w.StopPoliceForTest(); w.InRoom = -1; w.ShopOpen = false; w.Health = 5f; w.Mode = GameMode.Free;
        // beating a pupil and a shepherd
        Pupil pu = w.Pupils[0]; pu.Visible = true; pu.Down = 0; pu.Health = 3; pu.M.Pos = w.Player.Pos + Geo.Forward(0) * 1.2f; w.PlayerCar = -1; w.Player.Hidden = false; w.Player.Heading = 0;
        for (int k = 0; k < 3 && pu.Down <= 0; k++) { for (int i = 0; i < 40; i++) w.Step(0.05f, new PlayerInput()); pu.Visible = true; pu.M.Pos = w.Player.Pos + Geo.Forward(w.Player.Heading) * 1.2f; w.Step(0.02f, new PlayerInput { Kick = true }); }
        Check(pu.Down > 0, "a pupil can be beaten down too");
        Animal sh = null; foreach (var h in w.Herds) if (h.Shepherd != null) { sh = h.Shepherd; break; }
        if (sh != null)
        {
            sh.Visible = true; sh.Down = 0; sh.Health = 3;
            for (int k = 0; k < 3 && sh.Down <= 0; k++) { for (int i = 0; i < 40; i++) w.Step(0.05f, new PlayerInput()); sh.Visible = true; sh.M.Pos = w.Player.Pos + Geo.Forward(w.Player.Heading) * 1.2f; w.Step(0.02f, new PlayerInput { Kick = true }); }
            Check(sh.Down > 0, "a shepherd can be beaten down too");
        }
        // run over
        bool wasOwned = false;
        w.StopPoliceForTest(); w.Wanted = false;
        CarSim car = null; foreach (var c in w.Cars) if (!c.Owned && !c.Ai && !c.Police) { car = c; break; }
        car.Wrecked = false; car.Health = 100f;
        w.Player.Pos = car.Pos + System.Numerics.Vector2.UnitX * 2f; w.Step(0.02f, new PlayerInput { ToggleVehicle = true });
        Check(w.PlayerCar >= 0, "got into a car"); car = w.Cars[w.PlayerCar]; wasOwned = car.Owned; car.Owned = false;
        bool wasOwned2 = false; var vv = w.Villagers[3]; vv.Down = 0; vv.Health = 3; vv.Pos = car.Pos + car.Forward * 4f; car.Vel = car.Forward * 9f;
        for (int i = 0; i < 25 && vv.Down <= 0; i++) { w.Step(0.05f, new PlayerInput { Throttle = 1f }); vv.Pos = vv.Pos; }
        Check(vv.Down > 0 || w.RunOvers > 0, "a car that hits a pedestrian knocks him down");
        // livestock: a car hits a sheep next to a witness → it dies and the driver pays a small fixed fine
        if (w.PlayerCar >= 0 && w.Herds.Count > 0 && w.Herds[0].Animals.Count > 0)
        {
            var hc = w.Cars[w.PlayerCar]; hc.Wrecked = false; hc.Health = 100f; hc.Owned = false; w.Money = 500; int fines0 = w.Fines;
            var an = w.Herds[0].Animals[0]; an.Visible = true; an.Down = 0; an.Health = 3;
            w.Villagers[4].Pos = hc.Pos + hc.Forward * 6f; w.Villagers[4].Down = 0;
            for (int i = 0; i < 25 && an.Down <= 0; i++) { hc.Vel = hc.Forward * 9f; an.M.Pos = hc.Pos + hc.Forward * 2.4f; w.Step(0.05f, new PlayerInput { Throttle = 1f }); }
            Check(an.Down > 0 && w.AnimalKills > 0, "a car that hits livestock kills the animal");
            Check(w.Fines > fines0 && w.Money == 400, "witnessed livestock hit costs exactly 100 somoni (money " + w.Money + ")");
        }
        Console.WriteLine($"   after runover: wrecked {car.Wrecked} health {car.Health} playerCar {w.PlayerCar} idx {w.Cars.IndexOf(car)}");
        // crash wrecks a stolen car and throws the player out
        car.Health = 1f; car.Hit(20f); if (car.Health <= 0) { car.Wrecked = true; car.Health = 0; w.CarWrecked(car); }
        Console.WriteLine($"   wreck: wrecked {car.Wrecked} health {car.Health} playerCar {w.PlayerCar} owned {car.Owned}");
        Check(car.Wrecked && w.PlayerCar < 0, "a crashed stolen car breaks and the driver is thrown out");
        car.Owned = wasOwned; car.Wrecked = false; car.Health = 100f;
        // a pedestrian by a slow car asks for a taxi ride
        w.StopPoliceForTest(); w.Wanted = false; w.Taxi = TaxiState.Idle;
        { var cc = w.Cars[w.PlayerCar >= 0 ? w.PlayerCar : 0]; if (w.PlayerCar < 0) { w.Player.Pos = cc.Pos + System.Numerics.Vector2.UnitX; w.Step(0.02f, new PlayerInput { ToggleVehicle = true }); }
          cc = w.Cars[w.PlayerCar]; cc.Wrecked = false; cc.Vel = System.Numerics.Vector2.Zero; var hv = w.Villagers[5]; hv.Down = 0; hv.Angry = 0; hv.Flee = 0; hv.Taken = false; hv.Pos = cc.Pos + System.Numerics.Vector2.UnitX * 3f;
          for (int i = 0; i < 100 && w.Taxi != TaxiState.Riding; i++) { cc.Vel = System.Numerics.Vector2.Zero; hv.Pos = cc.Pos + System.Numerics.Vector2.UnitX * 3f; w.Step(0.05f, new PlayerInput()); }
          Check(w.Taxi == TaxiState.Riding && hv.Taken, "a pedestrian next to a stopped car asks for a ride");
          cc.Pos = w.TaxiTarget.Point; cc.Vel = System.Numerics.Vector2.Zero; for (int i = 0; i < 20; i++) w.Step(0.05f, new PlayerInput());
          Check(w.Taxi == TaxiState.AskFare, "he is delivered"); w.TaxiAnswer(1); Check(!hv.Taken, "and gets out at the destination"); }
        // police shoot at a thief on foot
        w.StopPoliceForTest(); w.Wanted = true; w.Health = 5f; w.Player.Hidden = false; w.PlayerCar = -1;
        foreach (var u in w.Police) { u.Active = true; u.Car.Pos = w.Player.Pos + System.Numerics.Vector2.UnitX * 15f; u.Car.Vel = System.Numerics.Vector2.Zero; u.Car.Occupied = true; }
        float h0 = w.Health; int shots0 = w.Shots;
        for (int i = 0; i < 200 && w.Health >= h0; i++) { foreach (var u in w.Police) { u.Car.Pos = w.Player.Pos + System.Numerics.Vector2.UnitX * 15f; } w.Step(0.05f, new PlayerInput()); }
        Check(w.Shots > shots0 && w.Health < h0, "the police shoot and the thief loses health");
        w.StopPoliceForTest();
    }

    static void FightChecks(World w)
    {
        w.EnterFreeRoam(); w.PlayerCar = -1; w.Player.Hidden = false;
        if (w.Wanted) { w.Money = 0; }
        var v = w.Villagers[1]; var other = w.Villagers[2];
        w.Player.Pos = v.Pos - Geo.Forward(0) * 1.2f; w.Player.Heading = Geo.HeadingOf(v.Pos - w.Player.Pos);
        other.Pos = v.Pos + new System.Numerics.Vector2(5, 0);
        var punch = new PlayerInput { Punch = true };
        v.Health = 3; int h0 = v.Health;
        w.Step(0.02f, punch);
        Check(v.Health < h0, "a punch hurts the villager");
        for (int k = 0; k < 2; k++)
        {
            for (int i = 0; i < 40; i++) w.Step(0.05f, new PlayerInput());
            other.Pos = v.Pos + new System.Numerics.Vector2(5, 0);
            w.Player.Pos = v.Pos - Geo.Forward(0) * 1.2f; w.Player.Heading = Geo.HeadingOf(v.Pos - w.Player.Pos);
            w.Step(0.02f, new PlayerInput { Kick = true });
        }
        Check(v.Down > 0, "a kick and a punch knock him down");
        Check(w.Wanted, "a witness calls the police");
        // fighting back
        w.StopPoliceForTest(); w.Health = 5f; v.Down = 0; v.Health = 3; v.Pos = w.Player.Pos + Geo.Forward(0) * 3f; other.Pos = v.Pos + new System.Numerics.Vector2(30, 0);
        v.Angry = 14f;
        for (int i = 0; i < 100 && w.Health >= 5f; i++) w.Step(0.05f, new PlayerInput());
        Check(w.Health < 5f, "an angry villager walks up and hits back");
        w.HurtPlayer(10f);
        Check(w.KnockedOut == 1 && w.Health == 5f, "being beaten knocks the player out and sends him home");
        // own map marks
        w.ClearMarks(); w.ToggleMark(new System.Numerics.Vector2(10, 20), 15f); w.ToggleMark(new System.Numerics.Vector2(100, 20), 15f);
        Check(w.Marks.Count == 2, "map marks can be added");
        var sv = w.Export(); w.ClearMarks(); w.Import(sv);
        Check(w.Marks.Count == 2, "map marks survive saving");
        w.ToggleMark(new System.Numerics.Vector2(104, 22), 15f);
        Check(w.Marks.Count == 1, "tapping a mark removes it");
        // rooms
        w.InRoom = -1; w.ShopOpen = false; w.PlayerCar = -1; w.Mode = GameMode.Free;
        foreach (var p in w.Map.places) if (p.kind == "shop" && p.name != "Ларёк") { w.Player.Pos = new System.Numerics.Vector2(p.x, p.z) + new System.Numerics.Vector2(5, 0); break; }
        Check(w.ActionKind(out string lab) == 1, "near a shop the button says enter: " + lab);
        w.DoAction();
        Check(w.InRoom == 0 && w.Player.Pos.X > 7900, "the player is inside the shop room");
        // walk north from the door to the counter and try to go through the counter and the back wall
        for (int i = 0; i < 200; i++) w.Step(0.05f, new PlayerInput { Move = new System.Numerics.Vector2(0, -1) });
        Check(w.Player.Pos.Y > -2.0f && w.Player.Pos.Y < 1.0f, "the counter stops the player: z=" + w.Player.Pos.Y);
        Check(w.ActionKind(out _) == 4, "at the counter he can buy");
        for (int i = 0; i < 25; i++) w.Step(0.05f, new PlayerInput { Move = new System.Numerics.Vector2(0, 1) });
        Check(w.ActionKind(out _) == 3, "by the door he can leave");
        for (int i = 0; i < 60; i++) w.Step(0.05f, new PlayerInput { Move = new System.Numerics.Vector2(0, 1) });
        Check(w.InRoom < 0, "walking out of the door leaves the room");
        w.Player.Pos = w.Player.Pos; foreach (var p in w.Map.places) if (p.kind == "shop" && p.name != "Ларёк") { w.Player.Pos = new System.Numerics.Vector2(p.x, p.z) + new System.Numerics.Vector2(5, 0); break; }
        w.DoAction(); w.Step(0.05f, new PlayerInput()); w.DoAction();
        Check(w.InRoom < 0 && w.Player.Pos.X < 4000, "back outside");
        HouseYard hy = null; foreach (var y in w.HouseYards) { bool far = true; foreach (var p in w.Map.places) if (p.kind == "shop" && System.Numerics.Vector2.Distance(new System.Numerics.Vector2(p.x, p.z), y.Gate) < 14f) far = false; if (far) { hy = y; break; } }
        w.Player.Pos = hy.Gate;
        Check(w.ActionKind(out _) == 2, "at a gate he can enter a house");
        w.DoAction(); Check(w.InRoom == 1, "inside a house"); w.LeaveRoom();
        // shop
        w.StopPoliceForTest();
        foreach (var p in w.Map.places) if (p.kind == "shop" && p.name == "Ларёк") { w.Player.Pos = new System.Numerics.Vector2(p.x, p.z) + new System.Numerics.Vector2(4, 0); break; }
        w.InRoom = -1; w.Money = 20; w.OpenShop();
        Check(w.ShopOpen, "near a shop it can be opened");
        Check(w.BuyFood(0) && w.Money == 17 && w.Boost > 0, "buying bread costs money and gives energy");
    }
}
