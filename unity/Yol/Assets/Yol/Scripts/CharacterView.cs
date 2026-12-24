using System.Collections.Generic;
using UnityEngine;

namespace Yol.Game
{
    // Draws one person (player or villager) with the Quaternius model and its Idle / Walk / Run clips.
    public sealed class CharacterView : MonoBehaviour
    {
        public System.Func<(System.Numerics.Vector2 pos, float y, float heading, float speed, bool hidden)> Source;
        public System.Func<int> Act;       // 0 nothing, 1 punch, 2 kick, 3 knocked down
        Animation _anim;
        Transform _legR, _kneeR, _torso; float _kickT = -1f;
        string _current;
        GameObject _model;
        static readonly Dictionary<string, GameObject> Templates = new Dictionary<string, GameObject>();

        // resource: "man" or "woman" (Assets/Resources/<name>.bytes, a GLB file).
        public static CharacterView Create(string resource, Transform parent, float height = 1.75f, int look = 0, bool school = false)
        {
            var go = new GameObject("Person (" + resource + ")");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<CharacterView>();
            GameObject template = Template(resource);
            if (template != null)
            {
                v._model = Instantiate(template, go.transform, false);
                v._model.name = resource;
                v._model.SetActive(true);
                v._model.transform.localScale = Vector3.one * (height / Mathf.Max(0.1f, TemplateHeight[resource]));
                v._anim = v._model.GetComponent<Animation>();
                Outfit.Dress(v._model, resource == "woman", look, height, school);
            }
            else
            {
                // The model could not be loaded: a plain capsule, so the game still runs.
                var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(cap.GetComponent<Collider>());
                cap.transform.SetParent(go.transform, false);
                cap.transform.localPosition = new Vector3(0, height * 0.5f, 0);
                cap.transform.localScale = new Vector3(0.5f, height * 0.5f, 0.5f);
                cap.GetComponent<MeshRenderer>().sharedMaterial = Mats.Lit(new Color(0.7f, 0.3f, 0.2f));
                v._model = cap;
            }
            return v;
        }

        static readonly Dictionary<string, float> TemplateHeight = new Dictionary<string, float>();

        static GameObject Template(string resource)
        {
            if (Templates.TryGetValue(resource, out GameObject t)) return t;
            try
            {
                var asset = Resources.Load<TextAsset>(resource);
                if (asset == null) throw new System.Exception("Resources/" + resource + ".bytes not found — run MapBuilder");
                t = GlbLoader.Load(asset.bytes, resource);
                // Measure the standing height from the bind pose.
                float top = 0.1f;
                foreach (var smr in t.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var baked = new Mesh();
                    smr.BakeMesh(baked);
                    Matrix4x4 m = smr.transform.localToWorldMatrix;
                    foreach (Vector3 p in baked.vertices) top = Mathf.Max(top, m.MultiplyPoint3x4(p).y);
                    Destroy(baked);
                }
                TemplateHeight[resource] = top;
                t.SetActive(false);
                DontDestroyOnLoad(t);
            }
            catch (System.Exception e)
            {
                Debug.LogError("Yol: character '" + resource + "' failed to load: " + e);
                t = null;
            }
            return Templates[resource] = t;
        }

        Transform FindBone(string n) { foreach (Transform t in _model.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }

        void Play(string clip, float speed)
        {
            if (_anim == null) return;
            AnimationState st = _anim[clip];
            if (st == null) return;
            st.speed = speed;
            if (_current == clip) return;
            _current = clip;
            _anim.CrossFade(clip, 0.2f);
        }

        void LateUpdate()
        {
            if (Source == null) return;
            var s = Source();
            if (_model.activeSelf == s.hidden) _model.SetActive(!s.hidden);
            if (s.hidden) { _current = null; return; }
            transform.SetPositionAndRotation(YolSpace.ToUnity(s.pos, s.y), YolSpace.Rot(s.heading));
            int act = Act != null ? Act() : 0;
            if (act != 2) _kickT = -1f;
            if (act != 0)
            {
                bool woman = _model.name == "woman";
                if (act == 3) { Play("Death", 1f); return; }
                if (act == 1) { Play(woman ? "Punch_Right" : "Punch", 1.3f); return; }
                if (woman) { Play("Kick_Right", 1.2f); return; }
                if (_anim != null && _anim["Kick"] != null) { Play("Kick", 1.1f); return; }
                Play("Punch", 0.75f); return;       // the old Quaternius man has no kick clip
            }
            if (s.speed > 3.6f) Play("Run", Mathf.Clamp(s.speed / 5.2f, 0.7f, 1.4f));
            else if (s.speed > 0.25f) Play("Walk", Mathf.Clamp(s.speed / 1.5f, 0.6f, 1.9f));
            else Play("Idle", 1f);
        }
    }
}
