using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Third-person orbit camera: free look by drag, swings back behind the car while driving.
    public sealed class FollowCamera : MonoBehaviour
    {
        public World World;
        public GameInput Input;
        public float Yaw;                 // degrees, compass bearing the camera looks along
        float _pitch = 14f, _distance = 5f, _sinceLook = 10f;
        Vector3 _focus;
        bool _hasFocus;
        Camera _camera;
        public enum View { Chase, Cabin, Orbit }
        public View Mode;                 // chase from behind, sit inside, or fly round the car freely
        public bool Cabin { get => Mode == View.Cabin; set => Mode = value ? View.Cabin : View.Chase; }
        float _headYaw, _headPitch;

        void LateUpdate()
        {
            if (World == null) return;
            bool driving = World.PlayerCar >= 0;
            if (driving && Mode == View.Cabin && Catalogue.Get(World.Cars[World.PlayerCar].Model).Body == "moto" && World.Cars[World.PlayerCar].Owned) Mode = View.Chase;      // a motorcycle has no cabin
            float dt = Time.deltaTime;
            Vector2 look = Input != null ? Input.LookDelta : Vector2.zero;
            if (_camera == null) _camera = GetComponent<Camera>();
            if (!driving) Mode = View.Chase;
            else if (Input != null && Input.ViewPressed) Mode = (View)(((int)Mode + 1) % 3);
            CarSim seat = driving && Cabin ? World.Cars[World.PlayerCar] : null;
            CarView.ShowCabin(seat);
            _camera.nearClipPlane = seat != null ? 0.08f : 0.3f;
            if (seat != null) { LookFromSeat(seat, look, dt); return; }
            if (look.sqrMagnitude > 0.0001f) { Yaw += look.x; _pitch = Mathf.Clamp(_pitch - look.y, -8f, 65f); _sinceLook = 0; }
            else _sinceLook += dt;

            Vector3 target; float wantDist;
            if (driving)
            {
                CarSim c = World.Cars[World.PlayerCar];
                target = YolSpace.ToUnity(c.Pos, c.Y) + Vector3.up * 1.5f;
                bool parking = World.Mode == GameMode.Parking;
                wantDist = parking ? 7.2f : 7.2f + Mathf.Min(3f, c.Vel.Length() * 0.09f);
                bool moto = c.Owned && Catalogue.Get(c.Model).Body == "moto";
                if (moto) { wantDist = 4.3f + Mathf.Min(1.5f, c.Vel.Length() * 0.05f); target = YolSpace.ToUnity(c.Pos, c.Y) + Vector3.up * 1.25f; }      // a small bike: come closer so the rider is seen
                if (Mode == View.Orbit) wantDist = 7.5f;
                if (parking && World.SessionTime < 0.1f) { Yaw = c.Heading * Mathf.Rad2Deg; _pitch = 44f; _hasFocus = false; _sinceLook = 10f; }
                if (Mode != View.Orbit && _sinceLook > (parking ? 3f : 1.2f))
                {
                    // Parking: stay higher and do not swing round when reversing.
                    float behind = c.Heading * Mathf.Rad2Deg + (!parking && c.ForwardSpeed < -1.5f ? 180f : 0f);
                    Yaw = Mathf.LerpAngle(Yaw, behind, 1f - Mathf.Exp((parking ? -1.6f : -2.6f) * dt));
                    _pitch = Mathf.Lerp(_pitch, parking ? 36f : 13f, 1f - Mathf.Exp(-1.5f * dt));
                }
            }
            else
            {
                target = YolSpace.ToUnity(World.Player.Pos, World.Player.Y) + Vector3.up * 1.55f;
                wantDist = 4.2f;
            }
            _distance = Mathf.Lerp(_distance, wantDist, 1f - Mathf.Exp(-4f * dt));
            float speedNow = driving ? World.Cars[World.PlayerCar].Vel.Length() : 0f;
            float follow = Mathf.Lerp(16f, 6.5f, Mathf.Clamp01(speedNow / 28f));      // at speed the camera trails behind a little
            _focus = _hasFocus ? Vector3.Lerp(_focus, target, 1f - Mathf.Exp(-follow * dt)) : target;
            _hasFocus = true;

            float kmh = driving ? World.Cars[World.PlayerCar].SpeedKmh : 0f;
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, 60f + Mathf.Min(14f, kmh * 0.16f), 1f - Mathf.Exp(-3f * dt));   // sense of speed

            Quaternion rot = Quaternion.Euler(_pitch, Yaw, 0);
            Vector3 pos = _focus - rot * Vector3.forward * _distance;
            // Never dip under the ground.
            System.Numerics.Vector2 m = YolSpace.ToMap(pos);
            float ground = World.Heights.Sample(m.X, m.Y) - YolSpace.BaseH + 0.6f;
            if (pos.y < ground) pos.y = ground;
            Quaternion aim = Quaternion.LookRotation(_focus - pos, Vector3.up);
            if (driving) Rumble(ref pos, ref aim, World.Cars[World.PlayerCar]);
            transform.SetPositionAndRotation(pos, aim);
        }

        // A little shake from speed on rough ground, and a bigger one from knocks.
        void Rumble(ref Vector3 pos, ref Quaternion rot, CarSim c)
        {
            float v = c.Vel.Length();
            float rough = c.Surface == Surface.Asphalt ? 0.004f : c.Surface == Surface.Gravel ? 0.012f : 0.022f;
            float amp = rough * Mathf.Clamp01(v / 25f) + (DriveFeel.Instance != null ? DriveFeel.Instance.Shake * 0.10f : 0f);
            if (amp < 0.0005f) return;
            float t = Time.time * 23f;
            Vector3 n = new Vector3(Mathf.PerlinNoise(t, 1.3f) - 0.5f, Mathf.PerlinNoise(t, 7.9f) - 0.5f, 0f) * 2f;
            pos += transform.right * (n.x * amp) + Vector3.up * (n.y * amp);
            rot *= Quaternion.Euler(n.y * amp * 18f, n.x * amp * 18f, n.x * amp * 24f);
        }

        // Driver's eye: drag to look around; the head turns back to the road when you let go.
        void LookFromSeat(CarSim car, Vector2 look, float dt)
        {
            if (look.sqrMagnitude > 0.0001f)
            {
                _headYaw = Mathf.Clamp(_headYaw + look.x, -130f, 130f);
                _headPitch = Mathf.Clamp(_headPitch - look.y, -20f, 35f);
                _sinceLook = 0;
            }
            else if (_sinceLook > 1.5f)
            {
                float back = 1f - Mathf.Exp(-3f * dt);
                _headYaw = Mathf.Lerp(_headYaw, 0f, back);
                _headPitch = Mathf.Lerp(_headPitch, 0f, back);
            }
            Quaternion body = CarView.Rotation(car);
            Vector3 pos = YolSpace.ToUnity(car.Pos, car.Y) + body * CarView.EyeOf(car);
            transform.SetPositionAndRotation(pos, body * Quaternion.Euler(9f + _headPitch, _headYaw, 0));
            _camera.fieldOfView = 68f;
            Yaw = car.Heading * Mathf.Rad2Deg;      // so the outside camera starts behind the car again
            _hasFocus = false;
        }
    }
}
