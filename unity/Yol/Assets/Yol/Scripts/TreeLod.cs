using System.Collections.Generic;
using UnityEngine;

namespace Yol.Game
{
    // Shows the detailed tree mesh of a tile near the camera and the cheap one far away.
    public sealed class TreeLod : MonoBehaviour
    {
        const float NearDistance = 130f;

        struct Tile { public GameObject Near, Far; public Bounds Bounds; public bool IsNear; }
        readonly List<Tile> _tiles = new List<Tile>();
        Camera _camera;

        public void Add(GameObject near, GameObject far)
        {
            var tile = new Tile { Near = near, Far = far, Bounds = near.GetComponent<MeshRenderer>().bounds };
            near.SetActive(false);
            _tiles.Add(tile);
        }

        void LateUpdate()
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;
            Vector3 p = _camera.transform.position;
            for (int i = 0; i < _tiles.Count; i++)
            {
                Tile t = _tiles[i];
                bool near = t.Bounds.SqrDistance(p) < NearDistance * NearDistance;
                if (near == t.IsNear) continue;
                t.IsNear = near; _tiles[i] = t;
                t.Near.SetActive(near); t.Far.SetActive(!near);
            }
        }
    }
}
