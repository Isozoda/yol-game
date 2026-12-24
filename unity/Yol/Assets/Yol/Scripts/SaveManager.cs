using System.IO;
using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Keeps money, finished parking levels and where the cars stand between runs.
    public sealed class SaveManager : MonoBehaviour
    {
        World _w; string _path; float _t;
        static bool Disabled => !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("YOL_CAPTURE_DIR"));
        static string Path_ => System.IO.Path.Combine(Application.persistentDataPath, "yol_save.json");

        public static SaveData Load()
        {
            if (Disabled) return null;
            try { return File.Exists(Path_) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(Path_)) : null; }
            catch (System.Exception e) { Debug.LogWarning("Yol: save file not read: " + e.Message); return null; }
        }

        public static SaveManager Create(World w, Transform parent)
        {
            var go = new GameObject("Save");
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<SaveManager>(); s._w = w; s._path = Path_;
            return s;
        }

        public void Save()
        {
            if (Disabled || _w == null) return;
            try
            {
                string tmp = _path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(_w.Export()));
                if (File.Exists(_path)) File.Delete(_path);
                File.Move(tmp, _path);
            }
            catch (System.Exception e) { Debug.LogWarning("Yol: could not save: " + e.Message); }
        }

        void Update() { _t += Time.unscaledDeltaTime; if (_t > 5f) { _t = 0; Save(); } }
        void OnApplicationPause(bool pause) { if (pause) Save(); }
        void OnApplicationQuit() => Save();
    }
}
