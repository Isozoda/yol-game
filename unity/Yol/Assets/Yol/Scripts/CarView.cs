using System.Collections.Generic;
using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Draws one CarSim. Paint 0 is the player's own car, a BMW-style saloon; the rest are village sedans.
    public sealed class CarView : MonoBehaviour
    {
        public CarSim Sim;
        Transform[] _wheels;      // FL, FR, RL, RR
        Transform[] _steer;       // pivots of the two front wheels
        Transform _outside;
        CarInterior _inside;
        GameObject _driver, _passenger; MeshRenderer _barA, _barB;
        Color _paint;
        string _body = "gclass"; int _lastPaint;
        bool _luxury, _cabinView;
        MeshRenderer _tail; Material _tailIdle; List<MeshRenderer> _tails = new List<MeshRenderer>(); Light _head;
        float _pitch, _pitchV, _roll, _rollV, _lastVf, _lastHeading; bool _hasLast;
        static Material _tailBrake, _tailReverse;

        public static readonly List<CarView> All = new List<CarView>();

        static readonly Color[] Paints =
        {
            new Color(0.035f, 0.085f, 0.22f), new Color(0.92f, 0.92f, 0.90f), new Color(0.75f, 0.12f, 0.10f), new Color(0.85f, 0.70f, 0.20f), new Color(0.25f, 0.45f, 0.28f)
        };

        public static CarView Create(CarSim sim, Transform parent)
        {
            var go = new GameObject("Car");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<CarView>();
            v.Sim = sim;
            v._body = sim.Owned ? Catalogue.Get(sim.Model).Body : sim.Police ? "elantra" : "gclass";
            v._lastPaint = sim.Paint;
            v._luxury = v._body == "bmw" || v._body == "elantra" || v._body == "m5" || v._body == "x7";
            v._paint = sim.Police ? new Color(0.93f, 0.94f, 0.96f) : Paints[Mathf.Abs(sim.Paint) % Paints.Length];
            v.BuildModel();
            go.AddComponent<CarDamage>().Sim = sim;
            v.LateUpdate();
            All.Add(v);
            return v;
        }

        void OnDestroy() => All.Remove(this);

        // Off: the sources' own interiors came out shredded after reduction (see screenshots/v18), so the built cabin is used.
        static bool RealCabins(string body) => IsReal(body) && CarGlb.Exists(body + "_cabin");
        GameObject _cabinModel;
        public static bool IsReal(string body) => body == "elantra" || body == "m5" || body == "gclass" || body == "x7";
        static Vector3 SeatOf(string body) => body == "elantra" ? new Vector3(0, 0.47f, 0.30f) : body == "m5" ? new Vector3(0, 0.47f, -0.12f) : body == "gclass" ? new Vector3(0, 0.75f, 0.25f) : body == "x7" ? new Vector3(0, 0.58f, 0.08f) : Vector3.zero;
        // Where the driver's eyes are, in the car's local space.
        public static Vector3 EyeOf(CarSim sim)
        {
            foreach (CarView v in All) if (v.Sim == sim && RealCabins(v._body)) { Vector3 s = SeatOf(v._body); return new Vector3(-0.30f, s.y + 0.66f, s.z + 0.06f); }
            return CarInterior.Eye;
        }

        public static Quaternion Rotation(CarSim sim) => Quaternion.Euler(-sim.Pitch * Mathf.Rad2Deg, sim.Heading * Mathf.Rad2Deg, -sim.Roll * Mathf.Rad2Deg);

        // Switches one car (or none, when 'sim' is null) to its cabin model.
        public static void ShowCabin(CarSim sim)
        {
            foreach (CarView v in All) v.SetCabin(v.Sim == sim);
        }

        void SetCabin(bool on)
        {
            if (_body == "moto") return;
            if (on == _cabinView) return;
            _cabinView = on;
            if (RealCabins(_body))        // the real model has its own cabin: swap its rough inside for the detailed one, hide the driver (the camera is his head)
            {
                if (on && _cabinModel == null) _cabinModel = CarGlb.TryCabin(_body, _outside);
                if (_cabinModel != null) _cabinModel.SetActive(on);
                Transform inner = _outside.Find("inner") ?? FindDeep(_outside, "inner");
                if (inner != null) inner.gameObject.SetActive(!on);
                if (_driver != null) _driver.SetActive(!on && Sim.Occupied);
                return;
            }
            if (on && _inside == null) _inside = CarInterior.Build(transform, _paint, _luxury);
            if (_inside != null) _inside.Root.SetActive(on);
            _outside.gameObject.SetActive(!on);
            if (on) _inside.Update(Sim);
        }

        // Used by the capture tour: the same car object, another model.
        public void Reload() { _body = Sim.Owned ? Catalogue.Get(Sim.Model).Body : "gclass"; Rebuild(); }

        static Transform FindDeep(Transform t, string name)
        {
            foreach (Transform c in t) { if (c.name == name) return c; Transform r = FindDeep(c, name); if (r != null) return r; }
            return null;
        }

        void Rebuild()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            _inside = null; _cabinModel = null; _driver = null; _passenger = null; _cabinView = false;
            BuildModel();
        }

        void BuildModel()
        {
            _outside = new GameObject("Outside").transform;
            _outside.SetParent(transform, false);
            Transform[] glbWheels = null; _tails.Clear();
            Transform motoF = null, motoR = null;
            bool realMoto = _body == "moto" && CarGlb.TryMoto(_outside, out motoF, out motoR);
            bool glb = !realMoto && CarGlb.Exists(_body) && CarGlb.TryBuild(_body, _outside, _paint, out glbWheels, out _tails);
            if (realMoto) { }
            else if (glb) { }
            else if (_body == "bmw") CarExterior.Bmw(_outside, _paint);
            else if (_body == "suv") CarExterior.Suv(_outside, _paint);
            else if (_body == "moto") CarExterior.Moto(_outside, _paint);
            else CarExterior.Sedan(_outside, _paint);

            Transform tail = glb ? (_tails.Count > 0 ? _tails[0].transform : null) : _outside.Find("tail");
            _tail = tail != null ? tail.GetComponent<MeshRenderer>() : null;
            _tailIdle = _tail != null ? _tail.sharedMaterial : null;
            _head = null; _barA = _barB = null;
            if (Sim.Police)                                   // white car, blue stripes, roof light bar
            {
                var mb = new MeshBuilder(); Vector2 uv = Vector2.zero;
                foreach (float sx in new[] { -0.93f, 0.93f }) mb.Box(new Vector3(sx, 0.72f, 0.1f), new Vector3(0.03f, 0.2f, 2.5f), Quaternion.identity, uv);
                CarParts.Add(_outside, "stripe", mb, Mats.Lit(new Color(0.05f, 0.18f, 0.55f), 0.3f), false);
                var a = new MeshBuilder(); a.Box(new Vector3(-0.28f, 1.5f, 0.05f), new Vector3(0.5f, 0.12f, 0.22f), Quaternion.identity, uv);
                var b = new MeshBuilder(); b.Box(new Vector3(0.28f, 1.5f, 0.05f), new Vector3(0.5f, 0.12f, 0.22f), Quaternion.identity, uv);
                _barA = CarParts.Add(_outside, "barA", a, Mats.Unlit(new Color(0.9f, 0.1f, 0.1f)), false).GetComponent<MeshRenderer>();
                _barB = CarParts.Add(_outside, "barB", b, Mats.Unlit(new Color(0.1f, 0.25f, 1f)), false).GetComponent<MeshRenderer>();
            }
            if (Sim.Owned)           // one real headlight per owned car: used in the evening and in the yards
            {
                var lg = new GameObject("Headlight");
                lg.transform.SetParent(_outside, false);
                lg.transform.localPosition = new Vector3(0, 0.8f, CarSim.HalfLength - 0.1f);
                lg.transform.localRotation = Quaternion.Euler(5f, 0, 0);
                _head = lg.AddComponent<Light>();
                _head.type = LightType.Spot; _head.spotAngle = 80f; _head.innerSpotAngle = 35f; _head.range = 26f; _head.intensity = 30f;
                _head.color = new Color(1f, 0.95f, 0.82f); _head.shadows = LightShadows.None; _head.enabled = false;
            }
            if (realMoto)
            {
                _wheels = new[] { motoF, motoF, motoR, motoR };
                _steer = new[] { new GameObject("noSteerA").transform, new GameObject("noSteerB").transform };
                foreach (var st in _steer) st.SetParent(transform, false);
                return;
            }
            if (_body == "moto")
            {
                var tyreMb = new MeshBuilder(); var rimMb = new MeshBuilder();
                tyreMb.Tube(new Vector3(0.08f, 0, 0), Quaternion.Euler(0, 0, 90f), 0.34f, 0.34f, 0.16f, 20, Vector2.zero);
                tyreMb.Tube(new Vector3(-0.08f, 0, 0), Quaternion.Euler(0, 0, -90f), 0.34f, 0.34f, 0.16f, 20, Vector2.zero);
                rimMb.Tube(new Vector3(0.085f, 0, 0), Quaternion.Euler(0, 0, 90f), 0.24f, 0.24f, 0.17f, 16, Vector2.zero);
                rimMb.Tube(new Vector3(-0.085f, 0, 0), Quaternion.Euler(0, 0, -90f), 0.24f, 0.24f, 0.17f, 16, Vector2.zero);
                for (int sp = 0; sp < 3; sp++) rimMb.Box(Vector3.zero, new Vector3(0.20f, 0.46f, 0.03f), Quaternion.Euler(sp * 60f, 0, 0), Vector2.zero);
                Mesh tm = tyreMb.ToMesh("motoTyre"), rm = rimMb.ToMesh("motoRim");
                Material tyreM = Mats.Lit(new Color(0.05f, 0.05f, 0.05f), 0.15f);
                _wheels = new Transform[4]; _steer = new Transform[2];
                float[] zs = { 0.80f, 0.80f, -0.78f, -0.78f };
                for (int i = 0; i < 4; i++)
                {
                    var pivot = new GameObject("wheelPivot" + i).transform;
                    pivot.SetParent(transform, false);
                    pivot.localPosition = new Vector3(0, 0.34f, zs[i]);
                    if (i < 2) _steer[i] = pivot;
                    _wheels[i] = new GameObject("w").transform; _wheels[i].SetParent(pivot, false);
                    if (i == 0 || i == 2) { Mesh("tyre", _wheels[i], tm, tyreM); Mesh("rim", _wheels[i], rm, CarParts.Chrome); }
                }
                return;
            }
            const float wheelR = 0.33f;
            if (glb)
            {
                _wheels = new Transform[4]; _steer = new Transform[2];
                for (int i = 0; i < 4; i++)
                {
                    var pivot = new GameObject("wheelPivot" + i).transform;
                    pivot.SetParent(transform, false);
                    pivot.localPosition = glbWheels[i].localPosition;
                    glbWheels[i].SetParent(pivot, false);
                    glbWheels[i].localPosition = Vector3.zero; glbWheels[i].localRotation = Quaternion.identity;
                    _wheels[i] = glbWheels[i];
                    if (i < 2) _steer[i] = pivot;
                }
                return;
            }
            var wheel = new MeshBuilder(); var rim = new MeshBuilder(); var spoke = new MeshBuilder();
            Quaternion side = Quaternion.Euler(0, 0, 90f), other = Quaternion.Euler(0, 0, -90f);     // tube axis along X
            wheel.Tube(new Vector3(0.11f, 0, 0), side, wheelR, wheelR, 0.22f, 18, Vector2.zero);
            wheel.Tube(new Vector3(-0.11f, 0, 0), other, wheelR, wheelR, 0.22f, 18, Vector2.zero);     // second pass only for the other cap
            float rimR = _luxury ? 0.245f : 0.20f;
            rim.Tube(new Vector3(0.114f, 0, 0), side, rimR, rimR, 0.228f, 18, Vector2.zero);
            rim.Tube(new Vector3(-0.114f, 0, 0), other, rimR, rimR, 0.228f, 18, Vector2.zero);
            int spokes = _luxury ? 5 : 3;
            for (int i = 0; i < spokes; i++)                                                          // spokes show the wheel turning
            {
                Quaternion turn = Quaternion.Euler(i * (_luxury ? 72f : 60f), 0, 0);
                if (!_luxury) { spoke.Box(Vector3.zero, new Vector3(0.262f, 0.34f, 0.05f), turn, Vector2.zero); continue; }
                foreach (float z in new[] { -0.028f, 0.028f })
                    spoke.Box(turn * new Vector3(0, 0.12f, z), new Vector3(0.248f, 0.22f, 0.022f), turn, Vector2.zero);
            }
            Mesh wheelMesh = wheel.ToMesh("wheel"), rimMesh = rim.ToMesh("rim"), spokeMesh = spoke.ToMesh("spokes");
            Material tyre = Mats.Lit(new Color(0.05f, 0.05f, 0.05f), 0.15f);
            Material disc = _luxury ? Mats.Lit(new Color(0.12f, 0.12f, 0.14f), 0.5f, 0.5f) : CarParts.Chrome;
            _wheels = new Transform[4]; _steer = new Transform[2];
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2; float sx = i % 2 == 0 ? -1f : 1f;
                var pivot = new GameObject("wheelPivot" + i).transform;
                pivot.SetParent(transform, false);
                pivot.localPosition = new Vector3(sx * CarSim.Track * 0.5f, wheelR, (front ? 1f : -1f) * CarSim.Wheelbase * 0.5f);
                if (front) _steer[i] = pivot;
                _wheels[i] = Mesh("wheel", pivot, wheelMesh, tyre);
                Mesh("rim", _wheels[i], rimMesh, disc);
                Mesh("spokes", _wheels[i], spokeMesh, CarParts.Chrome);
            }
        }

        static Transform Mesh(string name, Transform parent, Mesh mesh, Material mat)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return t;
        }

        // The body leans like a real one on springs: nose down when braking, squat when pulling away, roll in turns.
        void Suspension()
        {
            float dt = Time.deltaTime;
            if (_outside == null || dt <= 0f || dt > 0.1f) { _hasLast = false; return; }
            float vf = Sim.ForwardSpeed;
            if (_hasLast)
            {
                float aLong = (vf - _lastVf) / dt;
                float yaw = Geo.WrapAngle(Sim.Heading - _lastHeading) / dt;
                float targetPitch = Mathf.Clamp(-aLong * 0.22f, -3.2f, 3.2f);
                float targetRoll = _body == "moto" ? Mathf.Clamp(-yaw * vf * 1.1f, -30f, 30f) : Mathf.Clamp(yaw * vf * 0.28f, -4f, 4f);
                _pitchV += ((targetPitch - _pitch) * 70f - _pitchV * 9f) * dt; _pitch += _pitchV * dt;
                _rollV += ((targetRoll - _roll) * 70f - _rollV * 9f) * dt; _roll += _rollV * dt;
                _pitch = Mathf.Clamp(_pitch, -5f, 5f); _roll = _body == "moto" ? Mathf.Clamp(_roll, -32f, 32f) : Mathf.Clamp(_roll, -6f, 6f);
                _outside.localRotation = Quaternion.Euler(_pitch, 0, _roll);
            }
            _lastVf = vf; _lastHeading = Sim.Heading; _hasLast = true;
        }

        void LateUpdate()
        {
            if (Sim == null) return;
            if (Sim.Paint != _lastPaint) { _lastPaint = Sim.Paint; _paint = Paints[Mathf.Abs(Sim.Paint) % Paints.Length]; Rebuild(); }
            transform.SetPositionAndRotation(YolSpace.ToUnity(Sim.Pos, Sim.Y), Rotation(Sim));
            Suspension();
            if (_barA != null)                                // the siren lights flash while the car is on a call
            {
                bool flash = Sim.Occupied && Mathf.Repeat(Time.time, 0.5f) < 0.25f;
                _barA.enabled = !Sim.Occupied || flash; _barB.enabled = !Sim.Occupied || !flash;
            }
            if (_head != null) { bool on = Sim.Occupied && EnvironmentBuilder.IsEvening; if (_head.enabled != on) _head.enabled = on; }
            if (_tail != null && _tailIdle != null && _tails.Count > 1)
            {
                if (_tailBrake == null) { _tailBrake = Mats.Unlit(new Color(1f, 0.07f, 0.05f)); _tailReverse = Mats.Unlit(new Color(1f, 0.93f, 0.8f)); }
                Material want = Sim.Reversing ? _tailReverse : Sim.Braking ? _tailBrake : _tailIdle;
                foreach (var t in _tails) if (t.sharedMaterial != want) t.sharedMaterial = want;
            }
            else if (_tail != null && _tailIdle != null)
            {
                if (_tailBrake == null) { _tailBrake = Mats.Unlit(new Color(1f, 0.07f, 0.05f)); _tailReverse = Mats.Unlit(new Color(1f, 0.93f, 0.8f)); }
                Material want = Sim.Reversing ? _tailReverse : Sim.Braking ? _tailBrake : _tailIdle;
                if (_tail.sharedMaterial != want) _tail.sharedMaterial = want;
            }
            if (_outside != null)
            {
                // Seat (hip) position per car, found by putting the scanned driver into each model (tools/blender/compose_driver.py).
                bool real = IsReal(_body);
                float sx = real ? 0.30f : 0.40f;
                Vector3 seat = SeatOf(_body);
                if (_body == "moto")
                {
                    if (Sim.Occupied && _driver == null) { _driver = CarGlb.TryPerson(_outside, new Vector3(0, 0.70f, -0.40f)); if (_driver != null) _driver.transform.localScale *= 0.95f; }
                    if (_driver != null && _driver.activeSelf != Sim.Occupied) _driver.SetActive(Sim.Occupied);
                }
                else
                {
                if (Sim.Occupied && _driver == null)
                {
                    _driver = real ? CarGlb.TryPerson(_outside, new Vector3(-sx, seat.y, seat.z)) : null;
                    if (_driver == null) { _driver = CarOccupants.Person(_outside, -sx, true, Sim.Look, Sim.Look % 3 == 1); _driver.transform.localPosition = real ? new Vector3(0, -0.31f, 0.52f) : Vector3.zero; }
                }
                if (Sim.Passenger && _passenger == null)
                {
                    _passenger = real ? CarGlb.TryPerson(_outside, new Vector3(sx, seat.y, seat.z)) : null;
                    if (_passenger == null) { _passenger = CarOccupants.Person(_outside, sx, false, Sim.Look + 5, false); _passenger.transform.localPosition = real ? new Vector3(0, -0.31f, 0.52f) : Vector3.zero; }
                }
                if (_driver != null && _driver.activeSelf != (Sim.Occupied && !_cabinView)) _driver.SetActive(Sim.Occupied && !_cabinView);
                if (_passenger != null && _passenger.activeSelf != Sim.Occupied) _passenger.SetActive(Sim.Occupied);
                }
            }
            if (_wheels == null) return;
            for (int i = 0; i < 2; i++) _steer[i].localRotation = Quaternion.Euler(0, Sim.SteerAngle * Mathf.Rad2Deg, 0);
            Quaternion spin = Quaternion.Euler(Sim.WheelSpin * Mathf.Rad2Deg, 0, 0);
            for (int i = 0; i < 4; i++) _wheels[i].localRotation = spin;
            if (_cabinView && _inside != null) _inside.Update(Sim);
        }
    }
}
