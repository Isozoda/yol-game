using System.Collections.Generic;
using UnityEngine;

namespace Yol.Game
{
    // Button pictures: Material Design Icons (Apache-2.0, Pictogrammers) turned into white PNGs by
    // tools/blender/svg_to_png.py and kept in Resources/Icons. The controls need no words.
    public static class Icons
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string name)
        {
            if (Cache.TryGetValue(name, out Sprite s)) return s;
            var tex = Resources.Load<Texture2D>("Icons/" + name);
            if (tex != null) { tex.wrapMode = TextureWrapMode.Clamp; tex.filterMode = FilterMode.Bilinear; s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width); }
            else Debug.LogWarning("Icon missing: " + name);
            Cache[name] = s;
            return s;
        }

        public static Sprite Handbrake => Get("car-brake-parking");
        public static Sprite DoorIn => Get("login-variant");
        public static Sprite DoorOut => Get("logout-variant");
        public static Sprite Target => Get("crosshairs-gps");
        // 0 behind the car, 1 in the cabin, 2 flying round it: the picture shows the view you are in.
        public static Sprite Camera(int mode) => Get(mode == 1 ? "steering" : mode == 2 ? "rotate-3d-variant" : "car-side");
    }
}
