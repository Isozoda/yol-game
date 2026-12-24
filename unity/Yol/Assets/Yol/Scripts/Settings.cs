using UnityEngine;

namespace Yol.Game
{
    // The player's choices, kept on the phone.
    public static class Settings
    {
        public static event System.Action Changed;
        static int Get(string k, int d) => PlayerPrefs.GetInt(k, d);
        static void Set(string k, bool v) { PlayerPrefs.SetInt(k, v ? 1 : 0); Changed?.Invoke(); }

        public static bool Vibrate { get => Get("vibrate", 1) == 1; set => Set("vibrate", value); }
        // Steering by turning the phone like a wheel. Off by default: some people prefer the wheel on the screen.
        public static bool Sound { get => Get("sound", 1) == 1; set { Set("sound", value); Apply(); } }
        // Physics: sport (grips the road) or drift (the tail steps out easily).
        public static bool Drift { get => Get("drift", 0) == 1; set { Set("drift", value); Apply(); } }
        public static void Apply() { AudioListener.volume = Sound ? 1f : 0f; Yol.Core.CarSim.GripScale = Drift ? 0.32f : 1f; }
        public static bool Tilt { get => Get("tilt", 0) == 1; set => Set("tilt", value); }
    }

    // A short buzz from the phone (nothing happens on a computer).
    public static class Haptics
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject _vibrator; static bool _tried; static int _sdk;
#endif
        public static void Pulse(int ms, int strength = 160)
        {
            if (!Settings.Vibrate) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!_tried)
                {
                    _tried = true;
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    using (var v = new AndroidJavaClass("android.os.Build$VERSION")) _sdk = v.GetStatic<int>("SDK_INT");
                }
                if (_vibrator == null) return;
                if (_sdk >= 26)
                    using (var cls = new AndroidJavaClass("android.os.VibrationEffect"))
                    using (var fx = cls.CallStatic<AndroidJavaObject>("createOneShot", (long)ms, Mathf.Clamp(strength, 1, 255))) _vibrator.Call("vibrate", fx);
                else _vibrator.Call("vibrate", (long)ms);
            }
            catch (System.Exception e) { Debug.LogWarning("Yol: vibration failed: " + e.Message); }
#endif
        }

        // Never called. Unity looks for this call and adds the VIBRATE permission to the app because of it.
        static void PermissionMarker() { Handheld.Vibrate(); }
    }
}
