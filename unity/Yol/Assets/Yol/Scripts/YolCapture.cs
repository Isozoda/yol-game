#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using V2 = System.Numerics.Vector2;
using System.IO;
using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Test helper, editor only: when YOL_CAPTURE_DIR is set, plays a short scripted tour,
    // saves screenshots of the real game view and quits the editor.
    public sealed class YolCapture : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            string dir = System.Environment.GetEnvironmentVariable("YOL_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dir)) return;
            new GameObject("YolCapture").AddComponent<YolCapture>().StartCoroutine(Tour(dir));
        }

        static IEnumerator Shot(string dir, string name)
        {
            yield return new WaitForEndOfFrame();
            Directory.CreateDirectory(dir);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null; yield return null;
        }

        static IEnumerator Look(Vector3 from, Vector3 at)
        {
            var cam = YolGame.Instance.Cam;
            cam.enabled = false;
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            yield return null; yield return null;
        }


        static IEnumerator Wait(string dir, string name, int frames)
        {
            for (int f = 0; f < frames; f++) yield return null;
            yield return Shot(dir, name);
        }

        static IEnumerator CabinTour(string dir, YolGame g, World w)
        {
            Hud.ForceTouch = true;
            w.StartLevel(World.VillageLevels);
            yield return Wait(dir, "cab_start", 60);
            for (int m = 0; m < Catalogue.All.Length; m++)
            {
                w.Cars[w.PlayerCar].Model = m;
                foreach (var v in CarView.All) if (v.Sim == w.Cars[w.PlayerCar]) v.Reload();
                g.Cam.Cabin = false; yield return Wait(dir, "cab" + m + "_out", 20);
                g.Cam.Cabin = true; yield return Wait(dir, "cab" + m + "_in", 20);
            }
        }

        static IEnumerator MenuTour(string dir, YolGame g, World w)
        {
            Hud.ForceTouch = true;
            var menu = MenuUi.Instance;
            yield return Wait(dir, "lobby_0", 50);
            w.Money = 9000;
            for (int i = 1; i < 6; i++) { menu.GarageStep(1); yield return Wait(dir, "lobby_" + i, 20); }
            menu.ShowModes(); yield return Wait(dir, "modes", 10);
            menu.ShowPlaces(); yield return Wait(dir, "places", 10);
            menu.ShowLevelGrid(0); yield return Wait(dir, "grid_start", 10);
            for (int i = 0; i < 6; i++) w.Levels[World.VillageLevels + i].Stars = 1 + i % 3;
            menu.ShowLevelGrid(0); yield return Wait(dir, "grid_progress", 10);
            foreach (int n in new[] { 1, 5, 14 })
            {
                for (int i = 0; i < n - 1; i++) if (w.Levels[World.VillageLevels + i].Stars == 0) w.Levels[World.VillageLevels + i].Stars = 1;
                menu.Hide(); w.StartLevel(World.VillageLevels + n - 1);
                yield return Wait(dir, "yard" + n, 90);
                g.Cam.enabled = false;
                ParkingLevel y = w.Levels[World.VillageLevels + n - 1];
                Vector3 c = YolSpace.ToUnity(y.YardCenter, w.Heights.ArenaY);
                yield return Look(c + new Vector3(0, 42, -30), c);
                yield return Shot(dir, "yard" + n + "_above");
                g.Cam.enabled = true;
            }
            ParkingLevel L = w.Levels[World.VillageLevels]; CarSim car = w.Cars[w.PlayerCar];
            w.StartLevel(World.VillageLevels);
            for (int f = 0; f < 10; f++) yield return null;
            car.Pos = L.Center; car.Heading = L.Heading; car.Vel = System.Numerics.Vector2.Zero;
            yield return Wait(dir, "yard_result", 150);
            Debug.Log($"Yol capture: state {w.SessionState} stars {w.EarnedStars} money {w.Money}");
            menu.Hide(); w.StartLevel(0); yield return Wait(dir, "village1", 60);
            menu.ShowModes(); menu.Hide(); w.DriveSelected(); yield return Wait(dir, "free", 60);
            SettingsUi.OpenControls(); yield return Wait(dir, "settings_controls", 20);
            SettingsUi.OpenPhysics(); yield return Wait(dir, "settings_physics", 20);
            SettingsUi.Instance.Close();
            menu.ShowGarage(); yield return Wait(dir, "lobby_back", 30);
            SettingsUi.OpenControls(); yield return Wait(dir, "lobby_settings", 20); SettingsUi.Instance.Close();
            // Clean pictures, without buttons, for the menu cards.
            GameObject hud = GameObject.Find("HUD");
            var canvas = hud.GetComponent<Canvas>();
            canvas.enabled = false; yield return Wait(dir, "card_garage", 10); canvas.enabled = true;
            menu.Hide(); w.StartLevel(World.VillageLevels + 6); canvas.enabled = false; yield return Wait(dir, "card_parking", 60);
            menu.Hide(); w.DriveSelected(); yield return Wait(dir, "card_free", 90);
            w.StartLevel(World.VillageLevels + 14); for (int f = 0; f < 20; f++) yield return null;
            Vector3 yc = YolSpace.ToUnity(w.Levels[World.VillageLevels + 14].YardCenter, w.Heights.ArenaY);
            yield return Look(yc + new Vector3(9, 13, -30), yc + new Vector3(0, 0, -2));
            yield return Shot(dir, "card_yard");
            g.Cam.enabled = true;
            w.DriveSelected(); EnvironmentBuilder.Evening(false); for (int f = 0; f < 10; f++) yield return null;
            Vector3 home = YolSpace.ToUnity(w.Cars[0].Pos, w.Cars[0].Y);
            yield return Look(home + new Vector3(30, 45, -70), home + new Vector3(0, 0, 20));
            yield return Shot(dir, "card_village");
            UnityEditor.EditorApplication.Exit(0);
        }

        static IEnumerator FeelTour(string dir, YolGame g, World w)
        {
            Hud.ForceTouch = true;
            MenuUi.Instance.Hide();
            for (int i = 0; i < World.YardLevels; i++) w.Levels[World.VillageLevels + i].Stars = 1;       // open them all
            w.StartLevel(World.VillageLevels + 14);
            for (int f = 0; f < 60; f++) yield return null;
            g.Force = (1f, 0f, false);
            for (float t = 0; t < 2.2f; t += Time.deltaTime) yield return null;
            yield return Shot(dir, "feel_headlights");
            g.Force = (-1f, 0f, false);
            for (float t = 0; t < 0.35f; t += Time.deltaTime) yield return null;
            yield return Shot(dir, "feel_brake");
            g.Force = (0f, 0f, false);
            for (float t = 0; t < 1.5f; t += Time.deltaTime) yield return null;
            g.Force = (1f, 0f, false);
            for (float t = 0; t < 1.6f; t += Time.deltaTime) yield return null;
            g.Force = (1f, 1f, true);
            for (float t = 0; t < 0.45f; t += Time.deltaTime) yield return null;
            {
                int puffs = 0; foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) puffs += ps.particleCount;
                Debug.Log($"Yol capture: particles alive {puffs}, marks {Object.FindObjectsByType<TrailRenderer>(FindObjectsSortMode.None).Length}, speed {w.Cars[w.PlayerCar].SpeedKmh:F0}");
            }
            for (float t = 0; t < 0.25f; t += Time.deltaTime) yield return null;
            yield return Shot(dir, "feel_skid");
            {
                CarSim sc = w.Cars[w.PlayerCar];
                g.Cam.enabled = false;
                yield return Look(YolSpace.ToUnity(sc.Pos, sc.Y) + CarView.Rotation(sc) * new Vector3(2.2f, 1.2f, -4.2f), YolSpace.ToUnity(sc.Pos, sc.Y) + Vector3.up * 0.4f);
                yield return Shot(dir, "feel_smoke");
                g.Cam.enabled = true;
            }
            for (float t = 0; t < 0.6f; t += Time.deltaTime) yield return null;
            g.Force = (0f, 0f, true);
            for (float t = 0; t < 1.5f; t += Time.deltaTime) yield return null;
            CarSim car = w.Cars[w.PlayerCar];
            Vector3 at = YolSpace.ToUnity(car.Pos, car.Y);
            g.Cam.enabled = false;
            yield return Look(at + new Vector3(0, 9, -8), at);
            yield return Shot(dir, "feel_marks");
            g.Cam.enabled = true; g.Force = null;
            MenuUi.Instance.Hide(); w.EnterMenu(); w.DriveSelected();
            EnvironmentBuilder.Evening(false);
            g.Force = (1f, 0.25f, false);
            for (float t = 0; t < 6f; t += Time.deltaTime) yield return null;
            yield return Shot(dir, "feel_free");
            Debug.Log($"Yol capture: feel done, speed {w.Cars[w.PlayerCar].SpeedKmh:F0} km/h on {w.Cars[w.PlayerCar].Surface}");
            UnityEditor.EditorApplication.Exit(0);
        }

        static IEnumerator PeopleTour(string dir, YolGame g, World w)
        {
            g.Cam.enabled = false;
            GameObject.Find("HUD").GetComponent<Canvas>().enabled = false;
            var p = w.Player;
            Vector3 at = YolSpace.ToUnity(p.Pos, p.Y);
            Quaternion q = YolSpace.Rot(p.Heading);
            yield return Look(at + q * new Vector3(0.7f, 1.5f, 2.6f), at + Vector3.up * 1.0f);
            for (int f = 0; f < 20; f++) yield return null;
            yield return Shot(dir, "player_front");
            yield return Look(at + q * new Vector3(0.3f, 1.75f, 1.0f), at + Vector3.up * 1.55f);
            yield return Shot(dir, "player_face");
            yield return Look(at + q * new Vector3(-1.0f, 1.9f, -2.6f), at + Vector3.up * 1.1f);
            yield return Shot(dir, "player_back");
            foreach (int kind in new[] { 0, 1 })
            {
                Villager v = w.Villagers.Find(x => x.Kind == kind);
                if (v == null) continue;
                for (int f = 0; f < 3; f++) yield return null;
                Vector3 vp = YolSpace.ToUnity(v.Pos, v.Y);
                yield return Look(vp + YolSpace.Rot(v.Heading) * new Vector3(0.8f, 1.5f, 2.6f), vp + Vector3.up * 0.95f);
                yield return Shot(dir, "villager" + kind);
            }
            UnityEditor.EditorApplication.Exit(0);
        }

        static IEnumerator LifeTour(string dir, YolGame g, World w)
        {
            g.Cam.enabled = false;
            GameObject.Find("HUD").GetComponent<Canvas>().enabled = false;
            var p = w.Player; var car = w.Cars[0];
            Vector3 at = YolSpace.ToUnity(p.Pos, p.Y);
            Quaternion q = YolSpace.Rot(p.Heading);
            for (int f = 0; f < 20; f++) yield return null;
            yield return Look(at + q * new Vector3(1.5f, 1.8f, 5.5f), at + Vector3.up * 1.4f);
            yield return Shot(dir, "start_home");
            yield return Look(at + new Vector3(18, 22, -26), at + Vector3.up);
            yield return Shot(dir, "start_home_above");
            HouseYard hy = null; float bd = 1e9f;
            foreach (var y in w.HouseYards) { float d = System.Numerics.Vector2.Distance(y.Gate, p.Pos); if (d < bd) { bd = d; hy = y; } }
            if (hy != null)
            {
                Vector3 gp = YolSpace.ToUnity(hy.Gate, w.Heights.Sample(hy.Gate.X, hy.Gate.Y));
                Vector3 outv = new Vector3(hy.GateOut.X, 0, -hy.GateOut.Y);
                yield return Look(gp + outv * 7f + Vector3.up * 1.7f, gp + Vector3.up * 1.2f);
                yield return Shot(dir, "gate");
                yield return Look(gp + outv * 5f + Vector3.Cross(Vector3.up, outv) * 4f + Vector3.up * 2.2f, gp + Vector3.up * 1.0f - outv * 2f);
                yield return Shot(dir, "gate_side");
            }
            foreach (var h in w.Herds)
            {
                w.SetHour(7.12f);
                for (int f = 0; f < 30; f++) yield return null;
                Vector3 gp = YolSpace.ToUnity(h.Gather, w.Heights.Sample(h.Gather.X, h.Gather.Y));
                yield return Look(gp + new Vector3(10, 7, -14), gp + Vector3.up * 1f);
                yield return Shot(dir, "herd_gather_" + h.Name.GetHashCode().ToString("x"));
                w.SetHour(11f);
                for (int f = 0; f < 30; f++) yield return null;
                Vector3 pp = YolSpace.ToUnity(h.Pasture, w.Heights.Sample(h.Pasture.X, h.Pasture.Y));
                yield return Look(pp + new Vector3(12, 8, -16), pp + Vector3.up * 1f);
                yield return Shot(dir, "herd_pasture_" + h.Name.GetHashCode().ToString("x"));
            }
            w.SetHour(6.75f);
            for (int f = 0; f < 40; f++) yield return null;
            Pupil one = w.Pupils.Find(x => x.Visible && x.Shift == 1);
            if (one != null)
            {
                Vector3 vp = YolSpace.ToUnity(one.M.Pos, one.M.Y);
                yield return Look(vp + YolSpace.Rot(one.M.Heading) * new Vector3(1.0f, 1.6f, 3.2f), vp + Vector3.up * 0.9f);
                yield return Shot(dir, "pupil");
            }
            Vector3 sp = YolSpace.ToUnity(w.SchoolFront, w.Heights.Sample(w.SchoolFront.X, w.SchoolFront.Y));
            yield return Look(sp + new Vector3(10, 7, -14), sp + Vector3.up * 1f);
            yield return Shot(dir, "school_front");
            UnityEditor.EditorApplication.Exit(0);
        }

        static IEnumerator TaxiTour(string dir, YolGame g, World w)
        {
            w.PlayerCar = 0; w.Cars[0].Occupied = true; w.Player.Hidden = true;
            for (int f = 0; f < 400 && w.Taxi != TaxiState.Waiting; f++) { w.Cars[0].Pos = w.TaxiStop + new System.Numerics.Vector2(60, 0); yield return null; }
            Vector3 sp = YolSpace.ToUnity(w.TaxiStop, w.Heights.Sample(w.TaxiStop.X, w.TaxiStop.Y));
            g.Cam.enabled = false;
            yield return Look(sp + new Vector3(8, 4, -10), sp + Vector3.up * 3f);
            yield return Shot(dir, "taxi_stop");
            g.Cam.enabled = true;
            w.Cars[0].Pos = w.TaxiStop; w.Cars[0].Vel = System.Numerics.Vector2.Zero;
            for (int f = 0; f < 30; f++) yield return null;
            yield return Shot(dir, "taxi_boarded");
            { var tp = w.TaxiTarget.Point; w.Cars[0].Pos = tp + new System.Numerics.Vector2(25, 0); w.Cars[0].Vel = System.Numerics.Vector2.Zero;
              for (int f = 0; f < 30; f++) yield return null; yield return Shot(dir, "taxi_dest_near");
              g.Cam.enabled = false; Vector3 dp = YolSpace.ToUnity(tp, w.Heights.Sample(tp.X, tp.Y)); yield return Look(dp + new Vector3(30, 14, -30), dp + Vector3.up * 5f); yield return Shot(dir, "taxi_dest_view"); g.Cam.enabled = true; }
            w.Cars[0].Pos = w.TaxiTarget.Point; w.Cars[0].Vel = System.Numerics.Vector2.Zero;
            for (int f = 0; f < 30; f++) yield return null;
            yield return Shot(dir, "taxi_fare");
            w.TaxiAnswer(1);
            for (int f = 0; f < 20; f++) yield return null;
            yield return Shot(dir, "taxi_paid");
            UnityEditor.EditorApplication.Exit(0);
        }

        static IEnumerator PoliceTour(string dir, YolGame g, World w)
        {
            CarSim parked = w.Cars.Find(c => !c.Owned && !c.Ai && !c.Police);
            w.Villagers[0].Pos = parked.Pos + new System.Numerics.Vector2(8, 0);
            w.Player.Pos = parked.Pos + new System.Numerics.Vector2(2, 0); w.Player.Hidden = false;
            for (int f = 0; f < 5; f++) yield return null;
            w.Step(0.02f, new PlayerInput { ToggleVehicle = true });
            var u = w.Police[0];
            u.Car.Pos = parked.Pos - parked.Forward * 9f; u.Car.Heading = parked.Heading; u.Car.Vel = System.Numerics.Vector2.Zero;
            var u2 = w.Police[1];
            u2.Car.Pos = parked.Pos - parked.Forward * 15f + parked.Right * 3f; u2.Car.Heading = parked.Heading;
            for (int f = 0; f < 20; f++) yield return null;
            yield return Shot(dir, "police_chase");
            g.Cam.enabled = false;
            Vector3 at = YolSpace.ToUnity(u.Car.Pos, u.Car.Y);
            yield return Look(at + new Vector3(5, 2.5f, -6), at + Vector3.up * 0.8f);
            yield return Shot(dir, "police_car");
            w.Money = 300; for (int f = 0; f < 5; f++) yield return null;
            u.Car.Pos = parked.Pos - parked.Forward * 4f; if (w.PlayerCar >= 0) w.Cars[w.PlayerCar].Vel = System.Numerics.Vector2.Zero;
            g.Cam.enabled = true;
            for (int f = 0; f < 120; f++) yield return null;
            yield return Shot(dir, "police_busted");
            UnityEditor.EditorApplication.Exit(0);
        }


        static int _vf;
        static IEnumerator Rec(string dir)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(dir, "f" + (_vf++).ToString("D5") + ".jpg"), tex.EncodeToJPG(90));
            Object.Destroy(tex);
        }

        // Orbit around a point: radius, height and angle go from a to b over 'frames' frames (smoothstep).
        static IEnumerator Orbit(string dir, Vector3 c, float r0, float r1, float h0, float h1, float a0, float a1, float lookY, int frames)
        {
            for (int f = 0; f < frames; f++)
            {
                float t = f / (float)(frames - 1); t = t * t * (3 - 2 * t);
                float r = Mathf.Lerp(r0, r1, t), h = Mathf.Lerp(h0, h1, t), a = Mathf.Lerp(a0, a1, t) * Mathf.Deg2Rad;
                Vector3 from = c + new Vector3(Mathf.Sin(a) * r, h, Mathf.Cos(a) * r);
                var cam = YolGame.Instance.Cam; cam.enabled = false;
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(c + Vector3.up * lookY - from));
                yield return Rec(dir);
            }
        }

        static IEnumerator VideoTour(string dir, YolGame g, World w)
        {
            Directory.CreateDirectory(dir); Time.captureFramerate = 30;
            g.Cam.enabled = false; GameObject.Find("HUD").GetComponent<Canvas>().enabled = false;
            w.SetHour(7.0f);
            for (int f = 0; f < 30; f++) yield return null;
            var p = w.Player; Vector3 home = YolSpace.ToUnity(p.Pos, p.Y);
            yield return Orbit(dir, home, 40, 7, 30, 2.4f, 200, 330, 1.3f, 180);                      // fly down to the player at home
            yield return Orbit(dir, home, 7, 6, 2.4f, 2.2f, 330, 420, 1.3f, 90);
            if (w.HasTaxiStop)
            {
                Vector3 sp = YolSpace.ToUnity(w.TaxiStop, w.Heights.Sample(w.TaxiStop.X, w.TaxiStop.Y));
                yield return Orbit(dir, sp, 14, 6, 4, 2.0f, 60, 150, 1.2f, 180);                        // the bus stop with people
            }
            foreach (var h in w.Herds)
            {
                w.SetHour(7.12f); for (int f = 0; f < 20; f++) yield return null;
                Vector3 gp = YolSpace.ToUnity(h.Gather, w.Heights.Sample(h.Gather.X, h.Gather.Y));
                yield return Orbit(dir, gp, 26, 14, 12, 5, 20, 120, 1.0f, 210);                         // the herd
                break;
            }
            w.SetHour(15.5f); for (int f = 0; f < 20; f++) yield return null;
            yield return Orbit(dir, home, 260, 120, 140, 90, 0, 120, 0f, 210);                          // the whole village from above
            Time.captureFramerate = 0;
            UnityEditor.EditorApplication.Exit(0);
        }


        static IEnumerator Dive(string dir, Vector3 c, float h0, float h1, float off0, float off1, float a, int frames)
        {
            for (int f = 0; f < frames; f++)
            {
                float t = f / (float)(frames - 1); float e = t * t * (3 - 2 * t);
                float h = Mathf.Exp(Mathf.Lerp(Mathf.Log(h0), Mathf.Log(h1), e)), off = Mathf.Lerp(off0, off1, e);
                Vector3 from = c + new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * off, h, Mathf.Cos(a * Mathf.Deg2Rad) * off);
                var cam = YolGame.Instance.Cam; cam.enabled = false;
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(c + Vector3.up * 1.2f - from, Vector3.forward));
                yield return Rec(dir);
            }
        }

        static IEnumerator Presentation(string dir, YolGame g, World w)
        {
            Directory.CreateDirectory(dir); Time.captureFramerate = 30;
            var hud = GameObject.Find("HUD").GetComponent<Canvas>(); var menu = MenuUi.Instance;
            g.Cam.enabled = false; hud.enabled = false;
            w.SetHour(10.0f); for (int f = 0; f < 30; f++) yield return null;
            var p = w.Player; Vector3 home = YolSpace.ToUnity(p.Pos, p.Y);
            Debug.Log("PRES A frame " + _vf);
            yield return Dive(dir, home, 1800, 60, 1, 55, 20, 240);                                       // A: from the sky
            Debug.Log("PRES B frame " + _vf);
            yield return Orbit(dir, home, 55, 7, 60, 2.4f, 20, 140, 1.3f, 120);                          // B: home, people
            Debug.Log("PRES G frame " + _vf);
            { // G: a punch (no kick)
                var v = w.Villagers[1]; w.Player.Pos = v.Pos - Geo.Forward(0) * 1.3f; w.Player.Heading = Geo.HeadingOf(v.Pos - w.Player.Pos);
                v.Pause = 60f; for (int f = 0; f < 15; f++) yield return null;
                var cam = g.Cam; cam.enabled = false;
                w.Step(0.02f, new PlayerInput { Punch = true }); w.AttackT = 5f;
                for (int f = 0; f < 100; f++)
                {
                    if (f == 45) { w.Step(0.02f, new PlayerInput { Punch = true }); w.AttackT = 5f; }
                    v.Pause = 60f; Vector3 mid = YolSpace.ToUnity((w.Player.Pos + v.Pos) * 0.5f, w.Player.Y);
                    float a2 = (30 + f * 0.5f) * Mathf.Deg2Rad; Vector3 from = mid + new Vector3(Mathf.Sin(a2) * 3.4f, 1.6f, Mathf.Cos(a2) * 3.4f);
                    cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(mid + Vector3.up * 1.0f - from));
                    yield return Rec(dir);
                }
                w.AttackT = 0.01f;
            }
            Debug.Log("PRES C frame " + _vf);
            { // C: the garage, buying cars
                hud.enabled = true; w.Money = 9000; menu.ShowGarage();
                for (int f = 0; f < 20; f++) yield return Rec(dir);
                for (int i = 0; i < 5; i++) { menu.GarageStep(1); for (int f = 0; f < 28; f++) yield return Rec(dir); }
            }
            Debug.Log("PRES D frame " + _vf);
            { // D: parking levels
                foreach (int n in new[] { 1, 5 })
                {
                    for (int i = 0; i < n - 1; i++) if (w.Levels[World.VillageLevels + i].Stars == 0) w.Levels[World.VillageLevels + i].Stars = 1;
                    menu.Hide(); w.StartLevel(World.VillageLevels + n - 1); g.Cam.enabled = true; g.Force = null;
                    for (int f = 0; f < 20; f++) yield return Rec(dir);
                    g.Force = (0.6f, 0f, false);
                    for (int f = 0; f < 70; f++) { if (f == 25) g.Force = (0.6f, 0.4f, false); if (f == 50) g.Force = (0.5f, -0.4f, false); yield return Rec(dir); }
                    g.Force = (0f, 0f, true); for (int f = 0; f < 10; f++) yield return Rec(dir);
                }
            }
            Debug.Log("PRES E frame " + _vf);
            { // E: driving in the village
                g.Force = null; menu.Hide(); w.DriveSelected(); g.Cam.enabled = true;
                for (int f = 0; f < 15; f++) yield return null;
                g.Force = (1f, 0f, false);
                for (int f = 0; f < 180; f++) { if (f == 60) g.Force = (1f, 0.35f, false); if (f == 100) g.Force = (1f, -0.35f, false); if (f == 140) g.Force = (1f, 0f, false); yield return Rec(dir); }
                g.Force = (0f, 0f, true); for (int f = 0; f < 5; f++) yield return null; g.Force = null;
            }
            Debug.Log("PRES F frame " + _vf);
            if (w.HasTaxiStop && w.PlayerCar >= 0)
            { // F: taxi: wait at the stop, take the passenger, deliver
                var car = w.Cars[w.PlayerCar];
                for (int f = 0; f < 600 && w.Taxi != TaxiState.Waiting; f++) { car.Pos = w.TaxiStop + new System.Numerics.Vector2(60, 0); car.Vel = System.Numerics.Vector2.Zero; yield return null; }
                hud.enabled = false; Vector3 sp = YolSpace.ToUnity(w.TaxiStop, w.Heights.Sample(w.TaxiStop.X, w.TaxiStop.Y));
                yield return Orbit(dir, sp, 12, 7, 3.5f, 2.2f, 80, 160, 1.3f, 120);
                hud.enabled = true; g.Cam.enabled = true;
                car.Pos = w.TaxiStop + new System.Numerics.Vector2(-5, 0); car.Vel = System.Numerics.Vector2.Zero; car.Heading = 0;
                for (int f = 0; f < 30; f++) yield return null;
                car.Pos = w.TaxiStop; car.Vel = System.Numerics.Vector2.Zero;
                for (int f = 0; f < 90; f++) yield return Rec(dir);
                if (w.TaxiTarget != null)
                {
                    var tp = w.TaxiTarget.Point; car.Pos = tp + new System.Numerics.Vector2(40, 0); car.Vel = System.Numerics.Vector2.Zero;
                    g.Force = (0.5f, 0f, false);
                    for (int f = 0; f < 90; f++) yield return Rec(dir);
                    g.Force = null; car.Pos = tp; car.Vel = System.Numerics.Vector2.Zero;
                    for (int f = 0; f < 80; f++) yield return Rec(dir);
                    w.TaxiAnswer(1); for (int f = 0; f < 60; f++) yield return Rec(dir);
                }
            }
            Debug.Log("PRES H frame " + _vf);
            hud.enabled = false; g.Force = null;
            yield return Dive(dir, home, 60, 1800, 55, 1, 200, 150);                                       // H: back up to the sky
            Time.captureFramerate = 0;
            UnityEditor.EditorApplication.Exit(0);
        }


        static IEnumerator PlacesTour(string dir, YolGame g, World w)
        {
            Directory.CreateDirectory(dir); Time.captureFramerate = 30;
            g.Cam.enabled = false; GameObject.Find("HUD").GetComponent<Canvas>().enabled = false;
            w.SetHour(11.0f); for (int f = 0; f < 40; f++) yield return null;
            string[] want = { "Odil", "Акай Хизрали", "hospital", "Ҷамоати деҳоти Ёл", "Дидбонгоҳи сарҳадӣ", "Аэропорт", "Масҷиди сари деҳ", "Лаби мазор", "school", "stadium" };
            foreach (string key in want)
            {
                PlaceData pl = null;
                foreach (var q in w.Map.places) if (q.name == key || (q.kind == key && string.IsNullOrEmpty(q.name)) || q.kind == key) { pl = q; if (q.name == key) break; }
                if (pl == null) { Debug.Log("PLACE missing " + key); continue; }
                var pos = new System.Numerics.Vector2(pl.x, pl.z); Vector3 c = YolSpace.ToUnity(pos, w.Heights.Sample(pos.X, pos.Y));
                Debug.Log("PLACE " + key + " (" + pl.kind + "/" + pl.name + ") frame " + _vf);
                if (key == "Дидбонгоҳи сарҳадӣ")
                {
                    foreach (var ar in w.Map.areas) if (ar.kind == "military") { float sx = 0, sz = 0; int cnt = ar.xz.Length / 2; for (int k = 0; k < cnt; k++) { sx += ar.xz[2 * k]; sz += ar.xz[2 * k + 1]; } var cp = new System.Numerics.Vector2(sx / cnt, sz / cnt); c = YolSpace.ToUnity(cp, w.Heights.Sample(cp.X, cp.Y)); }
                    yield return Orbit(dir, c, 190, 120, 130, 70, 200, 290, 0f, 90);
                }
                else if (key == "Аэропорт") yield return Orbit(dir, c, 60, 35, 30, 14, 30, 100, 3f, 90);
                else yield return Orbit(dir, c, 30, 20, 11, 7, 30, 95, 3.5f, 90);
            }
            Time.captureFramerate = 0;
            UnityEditor.EditorApplication.Exit(0);
        }


        // ---------- final video, part 1: parking, village driving, taxi (cars on real roads, never in walls/shelter) ----------
        static float _stN, _lastH = float.NaN;
        // Human-like steering: the wheel turns smoothly with the road's curvature (the on-screen wheel and the car's front wheels follow).
        static void Steer(float newHeading, float ds)
        {
            var g = YolGame.Instance;
            if (float.IsNaN(_lastH)) _lastH = newHeading;
            float dh = Geo.WrapAngle(newHeading - _lastH); _lastH = newHeading;
            float kappa = ds > 0.01f ? dh / ds : 0f;
            float target = Mathf.Clamp(kappa * 10f, -1f, 1f);
            _stN = Mathf.Lerp(_stN, target, 0.2f);
            g.Force = (0f, _stN, false);
            var wh = Object.FindFirstObjectByType<SteeringWheel>();
            if (wh != null) { wh.External = true; wh.Show(_stN * SteeringWheel.MaxAngle); }
        }

        static IEnumerator Auto(string dir, CarSim car, Road r, float s0, float dirn, float speed, int frames)
        {
            float s = s0;
            for (int f = 0; f < frames; f++)
            {
                s = Mathf.Clamp(s + dirn * speed / 30f, 1f, r.Length - 1f);
                var pt = r.PointAt(s, out var tg); if (dirn < 0) tg = -tg;
                car.Pos = pt; car.Heading = Geo.HeadingOf(tg); car.Vel = tg * speed; car.Settle(YolGame.Instance.World.Heights, 0); Steer(car.Heading, speed / 30f);
                yield return Rec(dir);
            }
        }

        static IEnumerator FinalA(string dir, YolGame g, World w)
        {
            Directory.CreateDirectory(dir); Time.captureFramerate = 30;
            var hud = GameObject.Find("HUD").GetComponent<Canvas>(); var menu = MenuUi.Instance;
            g.Cam.enabled = false; hud.enabled = false; w.SetHour(10.0f); for (int f = 0; f < 30; f++) yield return null;
            Debug.Log("FIN D frame " + _vf);
            { // D: parking: the car follows the guide line and settles inside the slot
                hud.enabled = true;
                foreach (int n in new[] { 1, 5 })
                {
                    for (int i = 0; i < n - 1; i++) if (w.Levels[World.VillageLevels + i].Stars == 0) w.Levels[World.VillageLevels + i].Stars = 1;
                    menu.Hide(); int li = World.VillageLevels + n - 1; w.StartLevel(li); g.Cam.enabled = true; g.Force = (0f, 0f, true);
                    var lv = w.Levels[li]; var car = w.Cars[w.PlayerCar]; _lastH = float.NaN; _stN = 0;
                    for (int f = 0; f < 25; f++) { car.Pos = lv.Start; car.Heading = lv.StartHeading; car.Vel = V2.Zero; yield return Rec(dir); }
                    float len = 0; for (int i = 1; i < lv.Path.Count; i++) len += V2.Distance(lv.Path[i - 1], lv.Path[i]);
                    int steps = Mathf.RoundToInt(len / 5.5f * 30f);
                    for (int f = 0; f < steps; f++)
                    {
                        float d = (f + 1) / (float)steps * len, acc = 0; V2 pos = lv.Path[lv.Path.Count - 1], tg = lv.Forward;
                        for (int i = 1; i < lv.Path.Count; i++) { float sl = V2.Distance(lv.Path[i - 1], lv.Path[i]); if (acc + sl >= d) { tg = V2.Normalize(lv.Path[i] - lv.Path[i - 1]); pos = V2.Lerp(lv.Path[i - 1], lv.Path[i], (d - acc) / sl); break; } acc += sl; }
                        float k = Mathf.Clamp01((f - (steps - 40)) / 40f); // last 40 frames blend heading into the slot's direction
                        car.Pos = pos; car.Heading = Geo.HeadingOf(tg) + Geo.WrapAngle(lv.Heading - Geo.HeadingOf(tg)) * k; car.Vel = tg * 3f; car.Settle(w.Heights, 0); Steer(car.Heading, 5.5f / 30f);
                        yield return Rec(dir);
                    }
                    car.Pos = lv.Center; car.Heading = lv.Heading; car.Vel = V2.Zero;
                    for (int f = 0; f < 100; f++) { car.Pos = lv.Center; car.Heading = lv.Heading; car.Vel = V2.Zero; yield return Rec(dir); }
                    Debug.Log("FIN D level " + n + " state=" + w.SessionState + " hits=" + w.Hits);
                }
            }
            Debug.Log("FIN E frame " + _vf);
            { // E: free driving on the road
                g.Force = null; menu.Hide(); w.DriveSelected(); g.Cam.enabled = true;
                var car = w.Cars[w.PlayerCar]; var hit = w.Roads.Nearest(w.Player.Pos.X, w.Player.Pos.Y, 400f);
                var r = w.Roads.Roads[hit.Road]; float dirn = (r.Length - hit.S) > hit.S ? 1f : -1f; Debug.Log("FIN E road len " + r.Length + " s " + hit.S);
                _lastH = float.NaN; _stN = 0; g.Force = (0f, 0f, false);
                for (int f = 0; f < 10; f++) { car.Pos = hit.Point; car.Vel = V2.Zero; yield return null; }
                yield return Auto(dir, car, r, hit.S, dirn, 18f, 200);
                g.Force = null;
            }
            Debug.Log("FIN F frame " + _vf);
            if (w.HasTaxiStop && w.PlayerCar >= 0)
            { // F: taxi: the car stops on the ROAD beside the shelter
                var car = w.Cars[w.PlayerCar];
                var sh = w.Roads.Nearest(w.TaxiStop.X, w.TaxiStop.Y, 60f); var r = w.Roads.Roads[sh.Road]; sh.Point = r.PointAt(sh.S, out var tg0);
                for (int f = 0; f < 600 && w.Taxi != TaxiState.Waiting; f++) { car.Pos = w.TaxiStop + new V2(80, 0); car.Vel = V2.Zero; yield return null; }
                hud.enabled = false; Vector3 sp = YolSpace.ToUnity(w.TaxiStop, w.Heights.Sample(w.TaxiStop.X, w.TaxiStop.Y));
                car.Pos = sh.Point - tg0 * 40f; car.Heading = Geo.HeadingOf(tg0); car.Vel = V2.Zero; car.Settle(w.Heights, 0);
                yield return Orbit(dir, sp, 13, 8, 4.5f, 2.6f, 80, 150, 1.4f, 100);
                hud.enabled = true; g.Cam.enabled = true; g.Force = (0f, 0f, false);
                _lastH = float.NaN; _stN = 0; float s = sh.S - 40f; // approach along the road to a point alongside the shelter
                for (int f = 0; f < 150; f++) { s = Mathf.Min(s + (sh.S - s > 3 ? 13f : 2.5f) / 30f, sh.S); var pt = r.PointAt(s, out var tg); car.Pos = pt; car.Heading = Geo.HeadingOf(tg); car.Vel = tg * (sh.S - s > 3 ? 13f : 2.5f); car.Settle(w.Heights, 0); Steer(car.Heading, (sh.S - s > 3 ? 13f : 2.5f) / 30f); yield return Rec(dir); }
                car.Vel = V2.Zero; car.Pos = sh.Point; w.Step(0.02f, new PlayerInput { Handbrake = true });
                for (int f = 0; f < 110; f++) { car.Pos = sh.Point; car.Vel = V2.Zero; yield return Rec(dir); }
                Debug.Log("FIN F taxi=" + w.Taxi + " target=" + (w.TaxiTarget != null ? w.TaxiTarget.Name : "none"));
                if (w.TaxiTarget != null)
                {
                    var th = w.Roads.Nearest(w.TaxiTarget.Point.X, w.TaxiTarget.Point.Y, 60f); var tr = w.Roads.Roads[th.Road];
                    _lastH = float.NaN; _stN = 0; float ts = th.S, st = Mathf.Max(1f, ts - 60f);
                    for (int f = 0; f < 120; f++) { st = Mathf.Min(st + 16f / 30f, ts); var pt = tr.PointAt(st, out var tg); car.Pos = pt; car.Heading = Geo.HeadingOf(tg); car.Vel = tg * 16f; car.Settle(w.Heights, 0); Steer(car.Heading, 16f / 30f); yield return Rec(dir); }
                    car.Pos = w.TaxiTarget.Point; car.Vel = V2.Zero; g.Force = (0f, 0f, true);
                    for (int f = 0; f < 80; f++) { car.Vel = V2.Zero; yield return Rec(dir); }
                    w.TaxiAnswer(1); for (int f = 0; f < 60; f++) yield return Rec(dir);
                }
            }
            hud.enabled = false; g.Force = null; Time.captureFramerate = 0;
            UnityEditor.EditorApplication.Exit(0);
        }

        // ---------- final video, part 1b: real physics driving (pure pursuit along the road, the wheel turns like a driver's) ----------
        public sealed class WheelDriver : MonoBehaviour
        {
            public static bool On; public static float Angle;
            void LateUpdate()
            {
                if (!On) return; var wh = FindFirstObjectByType<SteeringWheel>();
                if (wh != null) { wh.External = true; wh.Show(Angle); }
            }
        }

        static IEnumerator Pursue(string dir, World w, CarSim car, Road r, float dirn, float vT, float sEnd, bool slowEnd, int maxFrames)
        {
            var g = YolGame.Instance; float s = 0; { var h = w.Roads.Nearest(car.Pos.X, car.Pos.Y, 60f); s = h.Found ? h.S : 0; }
            float st = 0;
            for (int f = 0; f < maxFrames; f++)
            {
                float bs = s, bd = 1e9f;
                for (float q = s - 4f; q <= s + 30f; q += 0.5f) { float qq = Mathf.Clamp(q, 0f, r.Length); float d = V2.Distance(r.PointAt(qq, out _), car.Pos); if (d < bd) { bd = d; bs = qq; } }
                s = bs; float v = car.Vel.Length(); float L = 5f + 0.45f * v;
                float remain = (sEnd - s) * dirn; if (remain < 0.6f) break;
                var tp = r.PointAt(Mathf.Clamp(s + dirn * Mathf.Min(L, remain + 2f), 0f, r.Length), out _);
                float err = Geo.WrapAngle(Geo.HeadingOf(tp - car.Pos) - car.Heading);
                st = Mathf.Lerp(st, Mathf.Clamp(err * 1.7f, -1f, 1f), 0.25f);
                float vTarget = slowEnd ? Mathf.Min(vT, 2.2f + remain * 0.5f) : vT; if (Mathf.Abs(err) > 0.5f) vTarget = Mathf.Min(vTarget, 7f);
                float thr = Mathf.Clamp((vTarget - v) * 0.5f, 0f, 1f);
                g.Force = (thr, st, v > vTarget + 4f);
                WheelDriver.Angle = st * SteeringWheel.MaxAngle;
                yield return Rec(dir);
            }
            g.Force = (0f, 0f, true);
        }

        static IEnumerator FinalC(string dir, YolGame g, World w)
        {
            Directory.CreateDirectory(dir); Time.captureFramerate = 30;
            var hud = GameObject.Find("HUD").GetComponent<Canvas>(); var menu = MenuUi.Instance;
            new GameObject("WheelDriver").AddComponent<WheelDriver>(); WheelDriver.On = true;
            g.Cam.enabled = false; hud.enabled = false; w.SetHour(10.0f); for (int f = 0; f < 30; f++) yield return null;
            hud.enabled = true; menu.Hide(); w.DriveSelected(); g.Cam.enabled = true;
            var car = w.Cars[w.PlayerCar];
            Debug.Log("FIN E frame " + _vf);
            {
                var hit = w.Roads.Nearest(w.Player.Pos.X, w.Player.Pos.Y, 400f); var r = w.Roads.Roads[hit.Road];
                float dirn = (r.Length - hit.S) > hit.S ? 1f : -1f; float sEnd = dirn > 0 ? r.Length - 2f : 2f;
                var p0 = r.PointAt(hit.S, out var tg); if (dirn < 0) tg = -tg;
                car.Pos = p0; car.Heading = Geo.HeadingOf(tg); car.Vel = V2.Zero; car.Settle(w.Heights, 0); g.Force = (0f, 0f, true);
                for (int f = 0; f < 15; f++) yield return null;
                yield return Pursue(dir, w, car, r, dirn, 17f, sEnd, false, 280);
            }
            Debug.Log("FIN F frame " + _vf);
            if (w.HasTaxiStop)
            {
                var sh = w.Roads.Nearest(w.TaxiStop.X, w.TaxiStop.Y, 60f); var r = w.Roads.Roads[sh.Road]; var stopPt = r.PointAt(sh.S, out var tg0);
                float dirn = sh.S > 80f ? 1f : -1f; float sStart = sh.S - dirn * 90f; var sp0 = r.PointAt(sStart, out var tgS); if (dirn < 0) tgS = -tgS;
                for (int f = 0; f < 600 && w.Taxi != TaxiState.Waiting; f++) { car.Pos = w.TaxiStop + new V2(80, 0); car.Vel = V2.Zero; g.Force = (0f, 0f, true); yield return null; }
                hud.enabled = false; Vector3 sp = YolSpace.ToUnity(w.TaxiStop, w.Heights.Sample(w.TaxiStop.X, w.TaxiStop.Y));
                car.Pos = sp0; car.Heading = Geo.HeadingOf(tgS); car.Vel = V2.Zero; car.Settle(w.Heights, 0);
                yield return Orbit(dir, sp, 13, 8, 4.5f, 2.6f, 80, 150, 1.4f, 100);
                hud.enabled = true; g.Cam.enabled = true;
                car.Pos = sp0; car.Heading = Geo.HeadingOf(tgS); car.Vel = tgS * 6f; car.Settle(w.Heights, 0);
                yield return Pursue(dir, w, car, r, dirn, 15f, sh.S, true, 420);
                for (int f = 0; f < 110; f++) { g.Force = (0f, 0f, true); yield return Rec(dir); }
                Debug.Log("FIN F taxi=" + w.Taxi + " target=" + (w.TaxiTarget != null ? w.TaxiTarget.Name : "none"));
                if (w.TaxiTarget != null)
                {
                    var th = w.Roads.Nearest(w.TaxiTarget.Point.X, w.TaxiTarget.Point.Y, 60f); var tr = w.Roads.Roads[th.Road];
                    float td = th.S > 90f ? 1f : -1f; float ss = th.S - td * 85f; var q0 = tr.PointAt(ss, out var tq); if (td < 0) tq = -tq;
                    car.Pos = q0; car.Heading = Geo.HeadingOf(tq); car.Vel = tq * 6f; car.Settle(w.Heights, 0);
                    yield return Pursue(dir, w, car, tr, td, 16f, th.S, true, 420);
                    for (int f = 0; f < 80; f++) { g.Force = (0f, 0f, true); yield return Rec(dir); }
                    w.TaxiAnswer(1); for (int f = 0; f < 60; f++) yield return Rec(dir);
                }
            }
            WheelDriver.On = false; hud.enabled = false; g.Force = null; Time.captureFramerate = 0;
            UnityEditor.EditorApplication.Exit(0);
        }

        // ---------- final video, part 1c: parking by real driving along the guide line ----------
        static IEnumerator ParkDrive(string dir, World w, CarSim car, ParkingLevel lv, int maxFrames)
        {
            var g = YolGame.Instance; float st = 0; int idx = 0; var P = lv.Path;
            for (int f = 0; f < maxFrames; f++)
            {
                float bd = 1e9f; for (int i = idx; i < Mathf.Min(P.Count, idx + 8); i++) { float d = V2.Distance(P[i], car.Pos); if (d < bd) { bd = d; idx = i; } }
                float v = car.Vel.Length(), L = 3.2f + 0.5f * v; int j = idx; float acc = 0;
                while (j < P.Count - 1 && acc < L) { acc += V2.Distance(P[j], P[j + 1]); j++; }
                V2 tp = j >= P.Count - 1 ? lv.Center : P[j]; float dc = V2.Distance(car.Pos, lv.Center);
                if (dc < 0.45f && v < 0.8f) break;
                float err = Geo.WrapAngle(Geo.HeadingOf(tp - car.Pos) - car.Heading);
                if (dc < 2.5f) err = err * 0.6f + Geo.WrapAngle(lv.Heading - car.Heading) * 0.5f;
                st = Mathf.Lerp(st, Mathf.Clamp(err * 1.8f, -1f, 1f), 0.25f);
                float vT = Mathf.Min(4.2f, 0.5f + dc * 0.45f), thr = dc < 1.3f ? 0f : Mathf.Clamp((vT - v) * 0.6f, 0f, 1f);
                bool past = V2.Dot(lv.Center - car.Pos, Geo.Forward(car.Heading)) < 0.2f && dc < 3f;
                g.Force = (thr, st, v > vT + 0.7f || dc < 1.0f || past);
                WheelDriver.Angle = st * SteeringWheel.MaxAngle;
                yield return Rec(dir);
            }
            g.Force = (0f, 0f, true);
        }

        static IEnumerator FinalD(string dir, YolGame g, World w)
        {
            Directory.CreateDirectory(dir); Time.captureFramerate = 30;
            var hud = GameObject.Find("HUD").GetComponent<Canvas>(); var menu = MenuUi.Instance;
            new GameObject("WheelDriver").AddComponent<WheelDriver>(); WheelDriver.On = true;
            g.Cam.enabled = false; hud.enabled = false; w.SetHour(10.0f); for (int f = 0; f < 30; f++) yield return null;
            hud.enabled = true;
            foreach (int n in new[] { 1, 5 })
            {
                for (int i = 0; i < n - 1; i++) if (w.Levels[World.VillageLevels + i].Stars == 0) w.Levels[World.VillageLevels + i].Stars = 1;
                menu.Hide(); int li = World.VillageLevels + n - 1; w.StartLevel(li); g.Cam.enabled = true; g.Force = (0f, 0f, true);
                var lv = w.Levels[li]; var car = w.Cars[w.PlayerCar];
                for (int f = 0; f < 25; f++) yield return Rec(dir);
                g.Force = (0f, 0f, false);
                yield return ParkDrive(dir, w, car, lv, 600);
                for (int f = 0; f < 120 && w.SessionState == 0; f++) yield return Rec(dir);
                for (int f = 0; f < 60; f++) yield return Rec(dir);
                Debug.Log("FIN D level " + n + " state=" + w.SessionState + " hits=" + w.Hits + " frame " + _vf);
            }
            WheelDriver.On = false; hud.enabled = false; g.Force = null; Time.captureFramerate = 0;
            UnityEditor.EditorApplication.Exit(0);
        }

        // ---------- final video, part 2: a calm, low flight that approaches each place and circles it ----------
        class PL { public string name; public V2 pos; public float r, sweep, speed, hh; }

        static IEnumerator FinalB(string dir, YolGame g, World w)
        {
            Directory.CreateDirectory(dir); Time.captureFramerate = 30;
            g.Cam.enabled = false; GameObject.Find("HUD").GetComponent<Canvas>().enabled = false;
            w.SetHour(10.5f); for (int f = 0; f < 40; f++) yield return null;
            V2 border = new V2(342, -598);
            foreach (var ar in w.Map.areas) if (ar.kind == "military") { float sx = 0, sz = 0; int cnt = ar.xz.Length / 2; for (int k = 0; k < cnt; k++) { sx += ar.xz[2 * k]; sz += ar.xz[2 * k + 1]; } border = new V2(sx / cnt, sz / cnt); }
            var pls = new List<PL> {
                new PL{name="Одил",pos=new V2(-75,77),r=26,sweep=110,speed=11,hh=13},
                new PL{name="Масҷид",pos=new V2(46,-134),r=28,sweep=110,speed=11,hh=13},
                new PL{name="Беморхона",pos=new V2(65,-278),r=36,sweep=270,speed=10,hh=15},
                new PL{name="Варзишгоҳ",pos=new V2(-252,-496),r=70,sweep=120,speed=15,hh=24},
                new PL{name="Раҳмон",pos=new V2(69,-426),r=26,sweep=110,speed=11,hh=13},
                new PL{name="Дидбонгоҳ",pos=border,r=95,sweep=110,speed=15,hh=34},
            };
            Vector3 U(V2 m, float up) { return YolSpace.ToUnity(m, w.Heights.Sample(m.X, m.Y)) + Vector3.up * up; }
            Vector3 Gnd(Vector3 u) { var m = new V2(u.x, -u.z); return YolSpace.ToUnity(m, w.Heights.Sample(m.X, m.Y)); }
            var keys = new List<(Vector3 p, Vector3 l, float speed)>(); var marks = new List<(string, int)>(); var keyMark = new List<string>();
            V2 home = w.Player.Pos;
            keys.Add((U(home, 70), U(pls[0].pos, 4), 14)); keyMark.Add(null);
            for (int i = 0; i < pls.Count; i++)
            {
                var pl = pls[i]; Vector3 c = U(pl.pos, 0); Vector3 look = c + Vector3.up * 4;
                V2 nxt = i + 1 < pls.Count ? pls[i + 1].pos : pl.pos + new V2(0, 200);
                Vector3 dn = U(nxt, 0) - c; float aEnd = Mathf.Atan2(dn.x, dn.z), aStart = aEnd - pl.sweep * Mathf.Deg2Rad;
                Vector3 At(float a, float r, float up) { var p = c + new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r); return Gnd(p) + Vector3.up * up; }
                keys.Add((At(aStart, pl.r * 2.2f, pl.hh * 2.0f), look, 14)); keyMark.Add(pl.name);
                keys.Add((At(aStart, pl.r * 1.5f, pl.hh * 1.5f), look, pl.speed)); keyMark.Add(null);
                int steps = Mathf.Max(3, Mathf.RoundToInt(pl.sweep / 30f));
                for (int k = 0; k <= steps; k++) { float a = Mathf.Lerp(aStart, aEnd, k / (float)steps); keys.Add((At(a, pl.r, pl.hh), look, pl.speed)); keyMark.Add(null); }
                keys.Add((At(aEnd, pl.r * 1.7f, pl.hh * 2.2f), Vector3.Lerp(c, U(nxt, 0), 0.35f) + Vector3.up * 4, 22)); keyMark.Add(null);
                if (i + 1 < pls.Count) { Vector3 mid = (c + U(nxt, 0)) * 0.5f; keys.Add((Gnd(mid) + Vector3.up * 46, U(nxt, 4), 26)); keyMark.Add(null); }
            }
            // dense samples: centripetal-free Catmull-Rom per segment, frames from distance / speed
            var P = new List<Vector3>(); var Lk = new List<Vector3>(); var markFrame = new Dictionary<int, string>();
            for (int i = 0; i < keys.Count - 1; i++)
            {
                Vector3 p0 = keys[Mathf.Max(0, i - 1)].p, p1 = keys[i].p, p2 = keys[i + 1].p, p3 = keys[Mathf.Min(keys.Count - 1, i + 2)].p;
                Vector3 l1 = keys[i].l, l2 = keys[i + 1].l;
                int n = Mathf.Max(20, Mathf.RoundToInt(Vector3.Distance(p1, p2) / (keys[i + 1].speed * 1.45f) * 30f));
                if (keyMark[i] != null) markFrame[P.Count] = keyMark[i];
                for (int f = 0; f < n; f++)
                {
                    float t = f / (float)n, t2 = t * t, t3 = t2 * t;
                    P.Add(0.5f * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3));
                    Lk.Add(Vector3.Lerp(l1, l2, t * t * (3 - 2 * t)));
                }
            }
            Vector3[] Smooth(List<Vector3> a, int rad) { var o = new Vector3[a.Count]; for (int i = 0; i < a.Count; i++) { Vector3 s = Vector3.zero; float ws = 0; for (int k = -rad; k <= rad; k++) { int j = Mathf.Clamp(i + k, 0, a.Count - 1); float wgt = Mathf.Exp(-(k * k) / (2f * rad * rad / 4f)); s += a[j] * wgt; ws += wgt; } o[i] = s / ws; } return o; }
            var SP = Smooth(P, 24); var SL = Smooth(Lk, 18);
            Debug.Log("FINB frames " + SP.Length);
            foreach (var kv in markFrame) Debug.Log("FINB STOP|" + kv.Value + "|" + (kv.Key));
            var cam = g.Cam; cam.enabled = false;
            for (int f = 0; f < SP.Length; f++)
            {
                Vector3 p = SP[f]; Vector3 gr = Gnd(p); if (p.y < gr.y + 9f) p.y = gr.y + 9f;
                cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(SL[f] - p));
                yield return Rec(dir);
            }
            Time.captureFramerate = 0;
            UnityEditor.EditorApplication.Exit(0);
        }

        static IEnumerator DroneTour(string dir, YolGame g, World w)
        {
            Directory.CreateDirectory(dir); Time.captureFramerate = 30;
            var d = DroneFlight.Instance; Debug.Log("DRONE route length " + d.RouteLength);
            int frames = int.TryParse(System.Environment.GetEnvironmentVariable("YOL_FRAMES"), out int nf) ? nf : 900;
            w.SetHour(10.5f); for (int f = 0; f < 20; f++) yield return null;
            d.High = System.Environment.GetEnvironmentVariable("YOL_DRONE_HIGH") == "1"; if (float.TryParse(System.Environment.GetEnvironmentVariable("YOL_SPEED"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sp)) d.SpeedScale = sp;
            d.Begin(); string lastStop = ""; int lastLog = -999;
            for (int f = 0; f < frames; f++)
            {
                if (d.NearDist < 140f && d.NearName != lastStop && f - lastLog > 75) { lastStop = d.NearName; lastLog = f; Debug.Log("STOP|" + d.NearName + "|" + f); }
                yield return Rec(dir);
            }
            Time.captureFramerate = 0;
            UnityEditor.EditorApplication.Exit(0);
        }

        static IEnumerator FightTour(string dir, YolGame g, World w)
        {
            var v = w.Villagers[1];
            w.Player.Pos = v.Pos - Geo.Forward(0) * 1.3f; w.Player.Heading = Geo.HeadingOf(v.Pos - w.Player.Pos);
            Vector3 at = YolSpace.ToUnity(w.Player.Pos, w.Player.Y);
            g.Cam.enabled = false;
            v.Pause = 30f;
            w.Step(0.02f, new PlayerInput { Punch = true }); w.AttackT = 5f;
            for (int f = 0; f < 14; f++) yield return null;
            Vector3 mid = YolSpace.ToUnity((w.Player.Pos + v.Pos) * 0.5f, w.Player.Y);
            yield return Look(mid + new Vector3(2.5f, 1.6f, -2.5f), mid + Vector3.up * 1.0f);
            yield return Shot(dir, "fight_punch");
            for (int f = 0; f < 40; f++) { v.Pause = 30f; yield return null; }
            v.Health = 1; v.Pos = w.Player.Pos + Geo.Forward(w.Player.Heading) * 1.3f;
            w.Step(0.02f, new PlayerInput { Kick = true }); w.AttackT = 5f;
            for (int f = 0; f < 14; f++) yield return null;
            mid = YolSpace.ToUnity((w.Player.Pos + v.Pos) * 0.5f, w.Player.Y);

            w.AttackT = 0.01f;
            Debug.Log("FIGHT down=" + v.Down + " health=" + v.Health);
            for (int f = 0; f < 60; f++) yield return null;
            mid = YolSpace.ToUnity((w.Player.Pos + v.Pos) * 0.5f, w.Player.Y);
            yield return Look(mid + new Vector3(2.5f, 1.8f, -2.5f), mid + Vector3.up * 0.4f);
            yield return Shot(dir, "fight_down");
            g.Cam.enabled = true;
            foreach (var p in w.Map.places) if (p.kind == "shop") { w.Player.Pos = new System.Numerics.Vector2(p.x, p.z) + new System.Numerics.Vector2(4, 0); break; }
            w.Money = 25; w.Boost = 0; w.OpenShop();
            for (int f = 0; f < 20; f++) yield return null;
            w.BuyFood(0);
            for (int f = 0; f < 10; f++) yield return null;
            yield return Shot(dir, "shop");
            w.CloseShop();
            Animal don = null; foreach (var h in w.Herds) foreach (var a in h.Animals) if (a.Kind == 3) { don = a; break; }
            if (don != null)
            {
                w.SetHour(11f); for (int f = 0; f < 20; f++) yield return null;
                Vector3 dp = YolSpace.ToUnity(don.M.Pos, don.M.Y);
                g.Cam.enabled = false;
                yield return Look(dp + new Vector3(4, 2, -5), dp + Vector3.up);
                yield return Shot(dir, "donkey");
            }
            UnityEditor.EditorApplication.Exit(0);
        }

        static IEnumerator MapTour(string dir, YolGame g, World w)
        {
            w.ToggleMark(new System.Numerics.Vector2(40, 60), 10f); w.ToggleMark(new System.Numerics.Vector2(-120, 200), 10f);
            for (int f = 0; f < 10; f++) yield return null;
            var bm = Object.FindFirstObjectByType<BigMap>(FindObjectsInactive.Include);
            bm.Toggle();
            for (int f = 0; f < 10; f++) yield return null;
            yield return Shot(dir, "bigmap_marks");
            UnityEditor.EditorApplication.Exit(0);
        }

        static IEnumerator RoomTour(string dir, YolGame g, World w)
        {
            foreach (var p in w.Map.places) if (p.kind == "shop" && p.name != "Ларёк") { w.Player.Pos = new System.Numerics.Vector2(p.x, p.z) + new System.Numerics.Vector2(5, 0); break; }
            w.DoAction();
            for (int f = 0; f < 30; f++) yield return null;
            yield return Shot(dir, "room_shop_follow");
            w.Player.Pos = w.Rooms[0].W(new System.Numerics.Vector2(0.5f, 0.2f)); w.Player.Heading = 0;
            for (int f = 0; f < 30; f++) yield return null;
            yield return Shot(dir, "room_shop_counter");
            w.LeaveRoom();
            foreach (var y in w.HouseYards) { w.Player.Pos = y.Gate; break; }
            w.DoAction();
            w.Player.Pos = w.Rooms[1].W(new System.Numerics.Vector2(1.5f, 1.5f)); w.Player.Heading = (float)System.Math.PI * 1.9f;
            for (int f = 0; f < 40; f++) yield return null;
            yield return Shot(dir, "room_house");
            g.Cam.enabled = false;
            Vector3 c = YolSpace.ToUnity(w.Rooms[1].Origin, w.Heights.Sample(w.Rooms[1].Origin.X, w.Rooms[1].Origin.Y));
            yield return Look(c + new Vector3(0, 7.5f, 5.5f), c + new Vector3(0, 0.3f, -1f));
            yield return Shot(dir, "room_house_above");
            UnityEditor.EditorApplication.Exit(0);
        }

        static IEnumerator MotoTour(string dir, YolGame g, World w)
        {
            var car = w.Cars[0]; car.Model = 4; car.Owned = true;
            foreach (var v in CarView.All) if (v.Sim == car) v.Reload();
            w.PlayerCar = 0; car.Occupied = true; w.Player.Hidden = true;
            for (int f = 0; f < 20; f++) yield return null;
            Vector3 at = YolSpace.ToUnity(car.Pos, car.Y);
            g.Cam.enabled = false;
            Quaternion q = YolSpace.Rot(car.Heading);
            yield return Look(at + q * new Vector3(2.6f, 1.2f, 1.5f), at + Vector3.up * 0.7f);
            yield return Shot(dir, "moto_side");
            yield return Look(at + q * new Vector3(-1.2f, 1.6f, -3.0f), at + Vector3.up * 0.8f);
            yield return Shot(dir, "moto_back");
            g.Cam.enabled = true;
            // ride in a curve to see the lean
            g.Force = (1f, 0.6f, false);
            for (int f = 0; f < 150; f++) yield return null;
            yield return Shot(dir, "moto_lean");
            UnityEditor.EditorApplication.Exit(0);
        }

        static IEnumerator Tour(string dir)
        {
            for (float t = 0; t < 8f; t += Time.unscaledDeltaTime) yield return null;
            var g = YolGame.Instance;
            Debug.Log("Yol capture: loadError=" + g.LoadError + " frame=" + Time.frameCount);
            if (g.World == null) { UnityEditor.EditorApplication.Exit(2); yield break; }
            var w = g.World; var car = w.Cars[0];
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "fina") { yield return FinalA(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "finc") { yield return FinalC(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "find") { yield return FinalD(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "finb") { yield return FinalB(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "drone") { yield return DroneTour(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "places") { yield return PlacesTour(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "present") { yield return Presentation(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "video") { yield return VideoTour(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "menu") { yield return MenuTour(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "cabins") { yield return CabinTour(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "feel") { yield return FeelTour(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "moto") { yield return MotoTour(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "room") { yield return RoomTour(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "map") { yield return MapTour(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "fight") { yield return FightTour(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "police") { yield return PoliceTour(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "taxi") { yield return TaxiTour(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "life") { yield return LifeTour(dir, g, w); yield break; }
            if (System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") == "people") { yield return PeopleTour(dir, g, w); yield break; }
            Vector3 carPos = YolSpace.ToUnity(car.Pos, car.Y);

            yield return Look(carPos + new Vector3(0, 1100, -1900), carPos + new Vector3(0, -250, 400));
            yield return Shot(dir, "stage2_overview");
            yield return Look(carPos + new Vector3(60, 160, -240), carPos + new Vector3(0, 0, 60));
            yield return Shot(dir, "stage2_roads_closeup");
            yield return Look(carPos + new Vector3(-6, 3.5f, -9), carPos + Vector3.up);
            yield return Shot(dir, "stage2_road_level");

            for (int i = 0; i < w.Map.places.Length; i++)
            {
                var pl = w.Map.places[i];
                Vector3 pp = YolSpace.ToUnity(pl.x, pl.z, w.Heights.Sample(pl.x, pl.z));
                Quaternion face = YolSpace.Rot(w.PlaceHeading[i]);
                Vector3 front = face * Vector3.forward;
                yield return Look(pp + front * 30f + Vector3.up * 6f + face * Vector3.right * 10f, pp + Vector3.up * 3f);
                yield return Shot(dir, "stage4_" + i + "_" + pl.kind);
            }
            if (w.Map.buildings.Length > 0)
            {
                var b = w.Map.buildings[0];
                float cx = 0, cz = 0; int n = b.xz.Length / 2;
                for (int i = 0; i < n; i++) { cx += b.xz[2 * i]; cz += b.xz[2 * i + 1]; }
                cx /= n; cz /= n;
                Vector3 bp = YolSpace.ToUnity(cx, cz, w.Heights.Sample(cx, cz));
                yield return Look(bp + new Vector3(25, 14, -30), bp + Vector3.up * 2f);
                yield return Shot(dir, "stage4_osm_building");
            }
            foreach (var b in w.Map.buildings)
                if (b.kind == "home" && b.name.Length > 0)
                {
                    Vector3 hp = YolSpace.ToUnity(b.xz[0], b.xz[1], w.Heights.Sample(b.xz[0], b.xz[1]));
                    yield return Look(hp + new Vector3(45, 55, -75), hp + new Vector3(-5, 0, -10));
                    for (int f = 0; f < 40; f++) yield return null;
                    yield return Shot(dir, "home_above");
                    yield return Look(hp + new Vector3(230, 220, -260), hp + new Vector3(180, 0, 20));
                    yield return Shot(dir, "village_above");
                }
            {
                // Close-ups of the player and of one villager man and woman.
                g.Cam.enabled = false;
                var pl0 = w.Player;
                Vector3 pp0 = YolSpace.ToUnity(pl0.Pos, pl0.Y);
                Quaternion pq = YolSpace.Rot(pl0.Heading);
                yield return Look(pp0 + pq * new Vector3(0.9f, 1.75f, 2.0f), pp0 + Vector3.up * 1.55f);
                yield return Shot(dir, "person_player");
                yield return Look(pp0 + pq * new Vector3(-1.2f, 1.9f, -2.2f), pp0 + Vector3.up * 1.4f);
                yield return Shot(dir, "person_player_back");
                foreach (int kind in new[] { 0, 1 })
                {
                    Villager vv = w.Villagers.Find(x => x.Kind == kind);
                    if (vv == null) continue;
                    Vector3 vp2 = YolSpace.ToUnity(vv.Pos, vv.Y);
                    Quaternion vq = YolSpace.Rot(vv.Heading);
                    yield return Look(vp2 + vq * new Vector3(0.8f, 1.7f, 2.1f), vp2 + Vector3.up * 1.45f);
                    yield return Shot(dir, "person_villager" + kind);
                }
            }
            g.Cam.enabled = true;
            for (int f = 0; f < 40; f++) yield return null;
            yield return Shot(dir, "start_at_shop");
            // Let the traffic roll for a while, then look at the first driven car from the side.
            for (int f = 0; f < 240; f++) yield return null;
            if (w.Traffic.Count > 0)
            {
                CarSim tc = w.Traffic[0].Car;
                Vector3 ta = YolSpace.ToUnity(tc.Pos, tc.Y);
                Quaternion tq = CarView.Rotation(tc);
                g.Cam.enabled = false;
                yield return Look(ta + tq * new Vector3(-3.4f, 1.7f, 2.2f), ta + tq * new Vector3(0, 1.1f, -0.2f));
                yield return Shot(dir, "traffic_driver");
                yield return Look(ta + tq * new Vector3(3.2f, 1.9f, 0.8f), ta + tq * new Vector3(0, 1.1f, -0.2f));
                yield return Shot(dir, "traffic_side");
                Debug.Log("Yol capture: traffic car speed " + tc.SpeedKmh + " km/h, " + w.Traffic.Count + " drivers");
                g.Cam.enabled = true;
            }
            yield return Shot(dir, "start_at_home");
            if (w.Villagers.Count > 0)
            {
                var v = w.Villagers[0];
                Vector3 vp = YolSpace.ToUnity(v.Pos, v.Y);
                yield return Look(vp + new Vector3(0, 2.2f, -5.5f), vp + Vector3.up * 1.2f);
                yield return Shot(dir, "stage4_villager");
            }
            g.Cam.enabled = true;
            Hud.ForceTouch = true;                       // show the phone controls on the desktop
            string missing = "";
            foreach (char ch in "ҒғӢӣҚқӮӯҲҳҶҷЁёЎўЪъ") if (!Hud.UiFont.HasCharacter(ch)) missing += ch;
            Debug.Log("Yol capture: font missing characters: [" + missing + "]");
            yield return null; yield return null;
            yield return Shot(dir, "stage3_on_foot");
            w.ToggleVehicle();
            g.AutoDrive = 20f;
            for (float t = 0; t < 7f; t += Time.deltaTime) yield return null;
            yield return Shot(dir, "stage3_driving");
            for (float t = 0; t < 5f; t += Time.deltaTime) yield return null;
            yield return Shot(dir, "stage3_driving2");
            Debug.Log($"Yol capture: car {w.Cars[w.PlayerCar].SpeedKmh:F0} km/h, surface {w.Cars[w.PlayerCar].Surface}");

            // Cabin view, then turn the on-screen wheel with a simulated finger.
            g.AutoDrive = 12f;
            g.Cam.Cabin = true;
            for (float t = 0; t < 4f; t += Time.deltaTime) yield return null;
            yield return Shot(dir, "cabin_driving");
            g.AutoDrive = 0f;
            var wheel = FindFirstObjectByType<SteeringWheel>();
            Vector2 centre = RectTransformUtility.WorldToScreenPoint(null, wheel.transform.position);
            var finger = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { pointerId = 7, position = centre + new Vector2(0, 100) };
            wheel.OnPointerDown(finger);
            finger.position = centre + new Vector2(100, 0);          // a quarter turn to the right
            wheel.OnDrag(finger);
            for (float t = 0; t < 0.6f; t += Time.deltaTime) yield return null;
            Debug.Log($"Yol capture: wheel angle {wheel.Angle:F0}, car steer {w.Cars[w.PlayerCar].SteerAngle:F2} rad");
            yield return Shot(dir, "cabin_wheel_right");
            wheel.OnPointerUp(finger);
            for (float t = 0; t < 1f; t += Time.deltaTime) yield return null;
            Debug.Log($"Yol capture: wheel angle after release {wheel.Angle:F0}");

            Vector3 at = YolSpace.ToUnity(car.Pos, car.Y);
            Quaternion q = CarView.Rotation(car);
            g.Cam.Cabin = false;
            yield return null; yield return null;
            yield return Look(at + q * new Vector3(2.9f, 1.5f, 3.9f), at + Vector3.up * 0.7f);
            yield return Shot(dir, "bmw_front");
            yield return Look(at + q * new Vector3(-3.4f, 1.6f, -3.6f), at + Vector3.up * 0.7f);
            yield return Shot(dir, "bmw_rear");
            g.Cam.enabled = true;
            FindFirstObjectByType<Minimap>().Big.Toggle();
            yield return null; yield return null;
            yield return Shot(dir, "big_map");
            UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
