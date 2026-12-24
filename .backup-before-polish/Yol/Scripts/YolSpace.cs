using UnityEngine;

namespace Yol.Game
{
    // Map coordinates (+X east, +Z south, metres above sea level) <-> Unity (+X east, +Z north, Y up from BaseH).
    public static class YolSpace
    {
        public static float BaseH;

        public static Vector3 ToUnity(float x, float z, float h) => new Vector3(x, h - BaseH, -z);
        public static Vector3 ToUnity(System.Numerics.Vector2 p, float h) => new Vector3(p.X, h - BaseH, -p.Y);
        public static System.Numerics.Vector2 ToMap(Vector3 u) => new System.Numerics.Vector2(u.x, -u.z);
        // Compass bearing (0 = north, clockwise) is exactly a rotation about Unity's Y axis.
        public static Quaternion Rot(float heading) => Quaternion.Euler(0f, heading * Mathf.Rad2Deg, 0f);
    }
}
