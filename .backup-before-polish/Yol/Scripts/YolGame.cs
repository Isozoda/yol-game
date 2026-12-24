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

        GameInput _input;
        float _acc;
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
            YolSpace.BaseH = World.Heights.Sample(0, 0);

            Transform root = transform;
            EnvironmentBuilder.Build(root);
            TerrainBuilder.Build(World.Heights, ground, root);
            TerrainBuilder.BuildBackdrop(map, World.Heights, backdrop, root);
            RoadBuilder.Build(World, root);
            BuildingBuilder.Build(World, root);
            TreeBuilder.Build(World, root);

            var actors = new GameObject("Actors").transform;
            actors.SetParent(root, false);
            foreach (CarSim c in World.Cars) CarView.Create(c, actors);
            CharacterSim p = World.Player;
            CharacterView.Create("man", actors).Source = () => (p.Pos, p.Y, p.Heading, p.Speed, p.Hidden);
            foreach (Villager v in World.Villagers)
            {
                Villager vv = v;
                CharacterView.Create(v.Kind == 0 ? "man" : "woman", actors, v.Kind == 0 ? 1.74f : 1.64f).Source =
                    () => (vv.Pos, vv.Y, vv.Heading, vv.Moving ? vv.Speed : 0f, false);
            }

            _input = gameObject.AddComponent<GameInput>();
            Camera cam = EnvironmentBuilder.BuildCamera(root);
            Cam = cam.gameObject.AddComponent<FollowCamera>();
            Cam.World = World; Cam.Input = _input; Cam.Yaw = p.Heading * Mathf.Rad2Deg;
            Hud.Create(World, _input, ground, root);
            EngineSound.Create(World, _input, root);

            MapStats st = map.stats;
            Debug.Log($"Yol: map loaded — {map.roads.Length} road pieces, {st.osmBuildings} real building(s) from OSM, {map.places.Length} landmark(s), " +
                      $"{st.generatedTrees} generated trees, {World.Villagers.Count} villagers, {World.Cars.Count} cars.");
        }

        void Update()
        {
            if (World == null) return;
            var pi = new PlayerInput();
            // Stick is relative to where the camera looks.
            float yaw = Cam.Yaw * Mathf.Deg2Rad;
            Vector2 m = _input.Move;
            Vector3 dir = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)) * m.y + new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw)) * m.x;
            pi.Move = new System.Numerics.Vector2(dir.x, -dir.z);
            pi.Run = _input.Run;
            pi.Throttle = _input.Throttle;
            pi.Steer = m.x;
            pi.Handbrake = _input.HandbrakeHeld;
            pi.ToggleVehicle = _input.TogglePressed;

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

            _acc = Mathf.Min(_acc + Time.deltaTime, 0.1f);
            while (_acc >= Step)
            {
                World.Step(Step, pi);
                pi.ToggleVehicle = false;       // an edge, not a level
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
