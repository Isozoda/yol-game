using System.Collections.Generic;
using UnityEngine;

namespace Yol.Game
{
    // Cars made in Blender (tools/blender/*.py), kept as Resources/Cars/<name>.bytes. Same rules as the built-in
    // shapes: nose on +Z, wheels are separate nodes named wheel_*, tail lamps are nodes named tail*.
    public static class CarGlb
    {
        static readonly Dictionary<string, GameObject> Templates = new Dictionary<string, GameObject>();

        public static bool Exists(string name) => Resources.Load<TextAsset>("Cars/" + name) != null;

        // The scanned driver (tools/blender/prep_person.py): origin at the hip, already seated, facing +Z.
        public static GameObject TryPerson(Transform parent, Vector3 localPos)
        {
            if (!Templates.TryGetValue("person", out GameObject tpl))
            {
                var asset = Resources.Load<TextAsset>("Cars/person");
                if (asset == null) return null;
                try { tpl = GlbLoader.Load(asset.bytes, "person"); }
                catch (System.Exception e) { Debug.LogWarning("Person: " + e.Message); return null; }
                tpl.SetActive(false); Object.DontDestroyOnLoad(tpl); Templates["person"] = tpl;
            }
            GameObject p = Object.Instantiate(tpl, parent, false);
            p.name = "person"; p.SetActive(true);
            p.transform.localPosition = localPos; p.transform.localRotation = Quaternion.identity;
            return p;
        }

        // The detailed, textured cabin of a car (name + "_cabin"): only built when you sit inside.
        public static GameObject TryCabin(string name, Transform parent)
        {
            string key = name + "_cabin";
            if (!Templates.TryGetValue(key, out GameObject tpl))
            {
                var asset = Resources.Load<TextAsset>("Cars/" + key);
                if (asset == null) return null;
                try { tpl = GlbLoader.Load(asset.bytes, key); }
                catch (System.Exception e) { Debug.LogWarning("Cabin " + name + ": " + e.Message); return null; }
                tpl.SetActive(false); Object.DontDestroyOnLoad(tpl); Templates[key] = tpl;
            }
            GameObject p = Object.Instantiate(tpl, parent, false);
            p.name = key; p.SetActive(true);
            p.transform.localPosition = Vector3.zero; p.transform.localRotation = Quaternion.identity;
            return p;
        }

        // The photo-textured motorcycle (Honda CB750, CC BY by Alex.Ka.; wheels split off in Blender): body plus two wheel nodes.
        public static bool TryMoto(Transform parent, out Transform front, out Transform rear)
        {
            front = rear = null;
            if (!Templates.TryGetValue("moto_honda", out GameObject tpl))
            {
                var asset = Resources.Load<TextAsset>("Cars/moto_honda");
                if (asset == null) return false;
                try { tpl = GlbLoader.Load(asset.bytes, "moto_honda"); }
                catch (System.Exception e) { Debug.LogWarning("Moto: " + e.Message); return false; }
                tpl.SetActive(false); Object.DontDestroyOnLoad(tpl); Templates["moto_honda"] = tpl;
            }
            GameObject m = Object.Instantiate(tpl, parent, false);
            m.name = "moto_honda"; m.SetActive(true); m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.identity;
            foreach (Transform t in m.GetComponentsInChildren<Transform>(true)) { if (t.name == "wheel_front") front = t; else if (t.name == "wheel_rear") rear = t; }
            if (front == null || rear == null) { Object.Destroy(m); return false; }
            return true;
        }

        // Builds the car under 'parent'; 'wheels' come back detached in the order FL, FR, RL, RR (positions kept).
        public static bool TryBuild(string name, Transform parent, Color paint, out Transform[] wheels, out List<MeshRenderer> tails)
        {
            wheels = null; tails = new List<MeshRenderer>();
            if (!Templates.TryGetValue(name, out GameObject tpl))
            {
                var asset = Resources.Load<TextAsset>("Cars/" + name);
                if (asset == null) return false;
                try { tpl = GlbLoader.Load(asset.bytes, name); }
                catch (System.Exception e) { Debug.LogWarning("Car " + name + ": " + e.Message); return false; }
                tpl.SetActive(false);
                Object.DontDestroyOnLoad(tpl);
                Templates[name] = tpl;
            }
            GameObject car = Object.Instantiate(tpl, parent, false);
            car.name = name; car.SetActive(true);
            car.transform.localPosition = Vector3.zero; car.transform.localRotation = Quaternion.identity;

            var shared = new Dictionary<string, Material>();
            Material Pick(string n)
            {
                if (shared.TryGetValue(n, out Material m)) return m;
                switch (n)
                {
                    case "paint": m = CarParts.Paint(paint); break;
                    case "glass": m = CarParts.Glass; break;
                    case "chrome": m = CarParts.Chrome; break;
                    case "black": m = CarParts.Black; break;
                    case "rubber": m = Mats.Lit(new Color(0.05f, 0.05f, 0.05f), 0.15f); break;
                    case "plate": m = CarParts.White; break;
                    case "interior": m = Mats.Lit(new Color(0.36f, 0.33f, 0.30f), 0.25f); break;       // the cabin is seen from inside: lighter than the dark body-in-the-dark of the sources
                    case "seat": m = Mats.Lit(new Color(0.62f, 0.50f, 0.38f), 0.3f); break;
                    case "lamp": m = Mats.Unlit(new Color(1f, 0.96f, 0.82f)); break;
                    case "tail": m = Mats.Unlit(new Color(0.55f, 0.03f, 0.03f)); break;
                    default: m = null; break;
                }
                shared[n] = m;
                return m;
            }
            foreach (var r in car.GetComponentsInChildren<MeshRenderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) { Material m = ms[i] != null ? Pick(ms[i].name) : null; if (m != null) ms[i] = m; }
                r.sharedMaterials = ms;
                if (r.name.StartsWith("tail")) tails.Add(r);
            }

            var found = new Transform[4];
            foreach (Transform t in car.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("wheel_") || t.name.Contains("_rim") || t.name.Contains("_sp")) continue;
                int i = (t.localPosition.z > 0 ? 0 : 2) + (t.localPosition.x < 0 ? 0 : 1);       // FL, FR, RL, RR
                found[i] = t;
            }
            for (int i = 0; i < 4; i++) if (found[i] == null) { Object.Destroy(car); return false; }
            wheels = found;
            return true;
        }
    }
}
