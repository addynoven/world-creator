using UnityEngine;
using WorldCreator.Town;

namespace WorldCreator.Scenery
{
    /// <summary>A few birds gliding in slow, wide circles above the town.</summary>
    public sealed class Birds
    {
        private const int Count = 5;

        private readonly Transform[] birds = new Transform[Count];
        private readonly Transform[] left = new Transform[Count], right = new Transform[Count];
        private readonly float[] turn = new float[Count];
        private readonly Transform root;
        private Vector3 centre;
        private float radius = 14f, size;
        private Bounds town;
        private bool here;

        public Birds()
        {
            root = new GameObject("Birds").transform;
            Material material = PrimMesh.NewMaterial();
            Mesh body = PrimMesh.Make(new[] { new Prim(Shape.Box, 0, 0, 0, 0.09f, 0.08f, 0.4f, 0x4a3550) });
            Mesh wing = PrimMesh.Make(new[] { new Prim(Shape.Box, 0.3f, 0, 0, 0.6f, 0.018f, 0.17f, 0xf4e2dc) });

            Transform Piece(string name, Transform under, Mesh mesh)
            {
                var go = new GameObject(name);
                go.transform.SetParent(under, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                return go.transform;
            }

            for (int i = 0; i < Count; i++)
            {
                birds[i] = Piece("Bird", root, body);
                right[i] = Piece("Right wing", birds[i], wing);
                left[i] = Piece("Left wing", birds[i], wing);
                turn[i] = i * 2f * Mathf.PI / Count + i * 0.37f;
            }
            root.gameObject.SetActive(false);
        }

        /// <summary>Where the town is now; null while there is none.</summary>
        public void Around(Bounds? houses)
        {
            if (houses is Bounds b)
            {
                town = b;
                if (!here) centre = b.center;
            }
            here = houses.HasValue;
        }

        public void Tick(float dt)
        {
            size = Mathf.MoveTowards(size, here ? 1f : 0f, dt * 0.25f);
            root.gameObject.SetActive(size > 0f);
            if (size <= 0f) return;
            float ease = 1f - Mathf.Exp(-0.4f * dt);
            centre = Vector3.Lerp(centre, town.center, ease);
            float wide = Mathf.Clamp(new Vector2(town.extents.x, town.extents.z).magnitude * 0.75f, 7f, 40f);
            radius = Mathf.Lerp(radius, wide, ease);
            float time = Time.time;
            for (int i = 0; i < Count; i++)
            {
                float r = radius * (0.75f + 0.11f * i);
                turn[i] += dt * (1.5f + 0.12f * i) / r;
                float height = town.max.y + 1.5f + 0.9f * i + Mathf.Sin(time * 0.17f + i * 2.1f);
                var at = new Vector3(centre.x + Mathf.Cos(turn[i]) * r, height, centre.z + Mathf.Sin(turn[i]) * r);
                var ahead = new Vector3(-Mathf.Sin(turn[i]), 0f, Mathf.Cos(turn[i]));
                // Banked into the circle.
                birds[i].SetPositionAndRotation(at, Quaternion.LookRotation(ahead) * Quaternion.Euler(0, 0, 14f));
                birds[i].localScale = Vector3.one * size;
                // Mostly gliding, now and then a few beats.
                float beating = Mathf.Clamp01(Mathf.Sin(time * 0.45f + i * 1.9f) * 3f - 2f);
                float wing = 9f + Mathf.Sin(time * 9f + i) * 32f * beating;
                right[i].localRotation = Quaternion.Euler(0, 0, wing);
                left[i].localRotation = Quaternion.Euler(0, 180f, wing);
            }
        }
    }
}
