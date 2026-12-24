#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;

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

        static IEnumerator Tour(string dir)
        {
            for (float t = 0; t < 8f; t += Time.unscaledDeltaTime) yield return null;
            var g = YolGame.Instance;
            Debug.Log("Yol capture: loadError=" + g.LoadError + " frame=" + Time.frameCount);
            if (g.World == null) { UnityEditor.EditorApplication.Exit(2); yield break; }
            var w = g.World; var car = w.Cars[0];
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
            UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
