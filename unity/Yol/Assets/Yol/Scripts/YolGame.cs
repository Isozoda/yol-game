using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Loads the map from Resources, builds the whole scene from code and runs the simulation.
    public sealed class YolGame : MonoBehaviour
    {
        public static YolGame Instance { get; private set; }
        public World World { get; private set; }
        public FollowCamera Cam { get; private set; }
        public string LoadError { get; private set; }

        // Debug help for automated checks: drive along the nearest road for this many seconds.
        public float AutoDrive;
        public (float throttle, float steer, bool handbrake)? Force;      // test helper: fixed controls

        GameInput _input;
        Transform _actors; int _views;
        float _acc;
        bool _pendToggle, _pendPunch, _pendKick;      // taps wait here until a physics step has really seen them
        const float Step = 1f / 60f;

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
            try { Build(); }
            catch (System.Exception e)
            {
                LoadError = e.Message;
                Debug.LogError("Yol: could not build the world: " + e);
            }
        }

        void Build()
        {
            var json = Resources.Load<TextAsset>("yol_map");
            if (json == null) throw new System.Exception("Assets/Resources/yol_map.json нест. Аввал MapBuilder-ро иҷро кунед.");
            MapData map = JsonUtility.FromJson<MapData>(json.text);
            if (map == null || map.gridN < 2) throw new System.Exception("yol_map.json хонда нашуд.");
            var ground = Resources.Load<Texture2D>("yol_ground");
            var backdrop = Resources.Load<Texture2D>("yol_backdrop");
            if (ground == null || backdrop == null) throw new System.Exception("yol_ground.jpg ё yol_backdrop.jpg нест.");
            ground.wrapMode = TextureWrapMode.Clamp; ground.anisoLevel = 8;
            backdrop.wrapMode = TextureWrapMode.Clamp;

            World = new World(map);
            SaveData save = SaveManager.Load();
            if (save != null) World.Import(save);
            YolSpace.BaseH = World.Heights.Sample(0, 0);

            Transform root = transform;
            EnvironmentBuilder.Build(root);
            var village = Resources.Load<Texture2D>("yol_village");
            var villageRect = Resources.Load<TextAsset>("yol_village_rect");
            if (village != null && villageRect != null) { village.wrapMode = TextureWrapMode.Clamp; village.anisoLevel = 8; }
            TerrainBuilder.Build(World.Heights, ground, root, village, village != null && villageRect != null ? JsonUtility.FromJson<TerrainBuilder.PatchRect>(villageRect.text) : null);
            TerrainBuilder.BuildBackdrop(map, World.Heights, backdrop, root);
            RoadBuilder.Build(World, root);
            BuildingBuilder.Build(World, root);
            TreeBuilder.Build(World, root);
            GrassField.Create(World, ground, root);

            var actors = new GameObject("Actors").transform;
            actors.SetParent(root, false);
            _actors = actors;
            foreach (CarSim c in World.Cars) { CarView.Create(c, actors); _views++; }
            ParkingView.Create(World, root);
            SaveManager.Create(World, root);
            CharacterSim p = World.Player;
            { var pv = CharacterView.Create("nathan", actors, 1.78f, -1); pv.Source = () => (p.Pos, p.Y, p.Heading, p.Speed, p.Hidden); pv.Act = () => World.AttackT > 0 ? (World.AttackKind == 0 ? 1 : 2) : 0; }
            int person = 0;
            foreach (Villager v in World.Villagers)
            {
                Villager vv = v;
                var cv = CharacterView.Create(v.Kind == 0 ? (person % 5 == 0 ? "eric" : person % 5 < 3 ? "nathan" : "man") : (person % 5 < 2 ? "carla" : "woman"), actors, v.Kind == 0 ? 1.74f : 1.64f, ++person);
                cv.Source = () => (vv.Pos, vv.Y, vv.Heading, vv.Moving ? vv.Speed * (vv.Flee > 0 ? 2.4f : 1f) : 0f, vv.Taken);
                cv.Act = () => vv.Down > 0 ? 3 : vv.Swing > 0 ? 1 : 0;
            }

            InteriorBuilder.Build(World, root);
            foreach (var room in World.Rooms)
            {
                InteriorRoom rr = room;
                if (rr.Kind == 0) CharacterView.Create("eric", actors, 1.76f, 52).Source = () => (rr.W(rr.Keeper), World.Heights.Sample(rr.Origin.X, rr.Origin.Y), (float)System.Math.PI, 0f, false);
                else CharacterView.Create("carla", actors, 1.66f, 53).Source = () => (rr.W(rr.Person), World.Heights.Sample(rr.Origin.X, rr.Origin.Y), (float)System.Math.PI * 0.8f, 0f, false);
            }
            AnimalView.CreateAll(World, actors);
            foreach (Herd h in World.Herds)
            {
                Animal sh = h.Shepherd; if (sh == null) continue;
                var shv = CharacterView.Create(sh.Look % 2 == 0 ? "nathan" : "eric", actors, 1.72f, 40 + sh.Look);
                shv.Source = () => (sh.M.Pos, sh.M.Y, sh.M.Heading, sh.M.Moving && sh.Down <= 0 ? 1.5f : 0f, !sh.Visible);
                shv.Act = () => sh.Down > 0 ? 3 : 0;
            }
            foreach (Pupil pu in World.Pupils)
            {
                Pupil pp = pu;
                var puv = CharacterView.Create(pu.Girl ? "woman" : "man", actors, pu.Grade <= 4 ? (pu.Girl ? 1.25f : 1.3f) : pu.Grade <= 8 ? (pu.Girl ? 1.45f : 1.5f) : (pu.Girl ? 1.6f : 1.68f), pu.Look, true);
                puv.Source = () => (pp.M.Pos, pp.M.Y, pp.M.Heading, pp.M.Moving && pp.Down <= 0 ? 1.5f : 0f, !pp.Visible);
                puv.Act = () => pp.Down > 0 ? 3 : 0;
            }
            string hourEnv = System.Environment.GetEnvironmentVariable("YOL_HOUR");
            if (!string.IsNullOrEmpty(hourEnv) && float.TryParse(hourEnv, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float hh)) World.SetHour(hh);

            _input = gameObject.AddComponent<GameInput>();
            Camera cam = EnvironmentBuilder.BuildCamera(root);
            Cam = cam.gameObject.AddComponent<FollowCamera>();
            Cam.World = World; Cam.Input = _input; Cam.Yaw = p.Heading * Mathf.Rad2Deg;
            Hud.Create(World, _input, ground, root);
            TaxiUi.Create(World, actors);
            DroneFlight.Create(World, root);
            MenuUi.Instance.ShowMain();
            if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("YOL_CAPTURE_DIR")) && System.Environment.GetEnvironmentVariable("YOL_CAPTURE_MODE") != "menu")
            { World.EnterFreeRoam(); MenuUi.Instance.Hide(); }       // the old capture tours start in the world
            EngineSound.Create(World, _input, root);
            DriveFeel.Create(World, _input, root);

            MapStats st = map.stats;
            Debug.Log($"Yol: map loaded — {map.roads.Length} road pieces, {st.osmBuildings} real building(s) from OSM, {map.places.Length} landmark(s), " +
                      $"{st.generatedTrees} generated trees, {World.Villagers.Count} villagers, {World.Cars.Count} cars.");
        }

        void Update()
        {
            if (World == null) return;
            while (_views < World.Cars.Count) CarView.Create(World.Cars[_views++], _actors);     // a car was bought
            var pi = new PlayerInput();
            // Stick is relative to where the camera looks.
            float yaw = Cam.Yaw * Mathf.Deg2Rad;
            Vector2 m = _input.Move;
            Vector3 dir = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)) * m.y + new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw)) * m.x;
            pi.Move = new System.Numerics.Vector2(dir.x, -dir.z);
            pi.Run = _input.Run;
            pi.Throttle = _input.Throttle;
            pi.Steer = _input.Steer;
            pi.Handbrake = _input.HandbrakeHeld;
            _pendToggle |= _input.TogglePressed; _pendPunch |= _input.PunchPressed; _pendKick |= _input.KickPressed;
            pi.ToggleVehicle = _pendToggle; pi.Punch = _pendPunch; pi.Kick = _pendKick;
            if (_input.ShopPressed) World.DoAction();

            if (Force != null) { pi.Throttle = Force.Value.throttle; pi.Steer = Force.Value.steer; pi.Handbrake = Force.Value.handbrake; }
            if (AutoDrive > 0 && World.PlayerCar >= 0)
            {
                AutoDrive -= Time.deltaTime;
                CarSim car = World.Cars[World.PlayerCar];
                RoadHit h = World.Roads.Nearest(car.Pos.X, car.Pos.Y, 80f);
                if (h.Found)
                {
                    Road r = World.Roads.Roads[h.Road];
                    r.PointAt(h.S, out System.Numerics.Vector2 t);
                    float sign = System.Numerics.Vector2.Dot(t, car.Forward) >= 0 ? 1 : -1;
                    System.Numerics.Vector2 aim = r.PointAt(h.S + sign * 14f, out _);
                    pi.Steer = Mathf.Clamp(Geo.WrapAngle(Geo.HeadingOf(aim - car.Pos) - car.Heading) * 2.5f, -1f, 1f);
                }
                pi.Throttle = car.SpeedKmh < 55f ? 1f : 0f;
            }

            if (World.Mode == GameMode.Menu) { _acc = 0; return; }       // the world waits while the menu is open
            _acc = Mathf.Min(_acc + Time.deltaTime, 0.1f);
            while (_acc >= Step)
            {
                World.Step(Step, pi);
                pi.ToggleVehicle = false; pi.Punch = false; pi.Kick = false; _pendToggle = _pendPunch = _pendKick = false;       // an edge, not a level
                _acc -= Step;
            }
        }

        void OnGUI()
        {
            if (LoadError == null) return;
            GUI.Label(new Rect(20, 20, Screen.width - 40, 200), "Ёл: харита бор нашуд.\n" + LoadError);
        }
    }
}
