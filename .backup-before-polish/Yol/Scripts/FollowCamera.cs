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

        void LateUpdate()
        {
            if (World == null) return;
            bool driving = World.PlayerCar >= 0;
            float dt = Time.deltaTime;
            Vector2 look = Input != null ? Input.LookDelta : Vector2.zero;
            if (look.sqrMagnitude > 0.0001f) { Yaw += look.x; _pitch = Mathf.Clamp(_pitch - look.y, -8f, 65f); _sinceLook = 0; }
            else _sinceLook += dt;

            Vector3 target; float wantDist;
            if (driving)
            {
                CarSim c = World.Cars[World.PlayerCar];
                target = YolSpace.ToUnity(c.Pos, c.Y) + Vector3.up * 1.5f;
                wantDist = 7.2f + Mathf.Min(3f, c.Vel.Length() * 0.09f);
                if (_sinceLook > 1.2f)
                {
                    float behind = c.Heading * Mathf.Rad2Deg + (c.ForwardSpeed < -1.5f ? 180f : 0f);
                    Yaw = Mathf.LerpAngle(Yaw, behind, 1f - Mathf.Exp(-2.6f * dt));
                    _pitch = Mathf.Lerp(_pitch, 13f, 1f - Mathf.Exp(-1.5f * dt));
                }
            }
            else
            {
                target = YolSpace.ToUnity(World.Player.Pos, World.Player.Y) + Vector3.up * 1.55f;
                wantDist = 4.2f;
            }
            _distance = Mathf.Lerp(_distance, wantDist, 1f - Mathf.Exp(-4f * dt));
            _focus = _hasFocus ? Vector3.Lerp(_focus, target, 1f - Mathf.Exp(-16f * dt)) : target;
            _hasFocus = true;

            Quaternion rot = Quaternion.Euler(_pitch, Yaw, 0);
            Vector3 pos = _focus - rot * Vector3.forward * _distance;
            // Never dip under the ground.
            System.Numerics.Vector2 m = YolSpace.ToMap(pos);
            float ground = World.Heights.Sample(m.X, m.Y) - YolSpace.BaseH + 0.6f;
            if (pos.y < ground) pos.y = ground;
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(_focus - pos, Vector3.up));
        }
    }
}
