using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using WorldCreator.Core;
using WorldCreator.Town;

namespace WorldCreator.Scenery
{
    /// <summary>
    /// A wide, soft land under the town: flat grass with a few paths where one can build, low hills and
    /// water beyond, fading into the mist so there is no edge to see.
    /// </summary>
    public sealed class Ground
    {
        private const float Cell = 2f;
        private const float Edge = 178f;
        /// <summary>The building area reaches this far from the middle; the land is flat within it.</summary>
        private const float Flat = 81f;
        private const float Water = -0.9f;

        private readonly GameObject root;
        private readonly Mesh woods = new Mesh { indexFormat = IndexFormat.UInt32 };
        private readonly List<(Vector3 at, float size, int leaf)> trees = new List<(Vector3, float, int)>();
        private readonly PrimMesh builder = new PrimMesh();

        /// <summary>For walking and landing on.</summary>
        public readonly MeshFilter Land;

        public bool Shown
        {
            get => root.activeSelf;
            set => root.SetActive(value);
        }

        public Ground()
        {
            root = new GameObject("Ground");
            Material material = PrimMesh.NewMaterial();
            MeshFilter Piece(string name, Mesh mesh)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                return filter;
            }

            Land = Piece("Land", Terrain());
            Piece("Water", Sheet());
            Plant();
            Piece("Trees", woods);
            Clear(null);
        }

        private static float Height(float x, float z)
        {
            float out_ = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) - Flat;
            if (out_ <= 0f) return 0f;
            float hill = (Mathf.PerlinNoise(x * 0.035f + 11f, z * 0.035f + 5f) - 0.42f) * 22f;
            float h = hill * Mathf.SmoothStep(0f, 1f, out_ / 30f);
            float away = new Vector2(x, z).magnitude;
            return Mathf.Lerp(h, -14f, Mathf.SmoothStep(0f, 1f, (away - 135f) / (Edge - 135f)));
        }

        private static Color Paint(float x, float z, float height)
        {
            float broad = Mathf.PerlinNoise(x * 0.06f + 3f, z * 0.06f + 9f);
            float fine = Mathf.PerlinNoise(x * 0.31f, z * 0.31f);
            Color grass = Color.Lerp(Rgb(0x6f7f45), Rgb(0x93924f), broad);
            grass = Color.Lerp(grass, Rgb(0xa88f55), Mathf.Clamp01((fine - 0.55f) * 2.5f));
            // Two winding paths across the land.
            float a = Mathf.Abs(z - 13f * Mathf.Sin(x * 0.045f) - 17f);
            float b = Mathf.Abs(x - 11f * Mathf.Sin(z * 0.052f + 2f) + 29f);
            float path = 1f - Mathf.Clamp01((Mathf.Min(a, b) - 1.1f) / 1.6f);
            grass = Color.Lerp(grass, Rgb(0xc4a07a), path);
            if (height < Water + 0.5f) grass = Color.Lerp(grass, Rgb(0xb89a80), Mathf.Clamp01((Water + 0.5f - height) * 2f));
            float away = new Vector2(x, z).magnitude;
            return Color.Lerp(grass, Rgb(0xae829a), Mathf.SmoothStep(0f, 1f, (away - 100f) / 55f));
        }

        private static Color Rgb(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

        private static Mesh Grid(Func<float, float, float> height, Func<float, float, float, Color> paint)
        {
            int n = Mathf.RoundToInt(2 * Edge / Cell);
            var points = new List<Vector3>((n + 1) * (n + 1));
            var colors = new List<Color>(points.Capacity);
            var indices = new List<int>(n * n * 6);
            for (int k = 0; k <= n; k++)
            for (int i = 0; i <= n; i++)
            {
                float x = -Edge + i * Cell, z = -Edge + k * Cell, h = height(x, z);
                points.Add(new Vector3(x, h, z));
                Color c = paint(x, z, h).linear;
                c.a = 0f; // alpha means "glows"
                colors.Add(c);
            }
            for (int k = 0; k < n; k++)
            for (int i = 0; i < n; i++)
            {
                if (new Vector2(-Edge + (i + 0.5f) * Cell, -Edge + (k + 0.5f) * Cell).magnitude > Edge) continue;
                int at = k * (n + 1) + i;
                indices.AddRange(new[] { at, at + n + 1, at + 1, at + 1, at + n + 1, at + n + 2 });
            }
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            var grown = new List<Vector4>(points.Count);
            for (int i = 0; i < points.Count; i++) grown.Add(new Vector4(0, 0, 0, -10f));
            mesh.SetUVs(0, grown);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // The building floor is at height 0; the grass lies a hair below so paving shows on top.
        private static Mesh Terrain() => Grid((x, z) => Height(x, z) - 0.005f, Paint);

        private static Mesh Sheet() => Grid(
            (x, z) => Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < Flat + 4f ? -3f : Water,
            (x, z, h) => Color.Lerp(Rgb(0x6a6f9c), Rgb(0xae829a),
                Mathf.SmoothStep(0f, 1f, (new Vector2(x, z).magnitude - 100f) / 55f)));

        private void Plant()
        {
            var random = new System.Random(7);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int n = 0; n < 900; n++)
            {
                // Sparse where one builds, thicker in the country around.
                bool inside = n < 130;
                float reach = inside ? Flat - 4f : 130f;
                float x = R(-reach, reach), z = R(-reach, reach);
                if (!inside && Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < Flat) continue;
                if (!inside && Mathf.PerlinNoise(x * 0.05f, z * 0.05f) < 0.47f) continue;
                float h = Height(x, z);
                if (h < Water + 0.2f) continue;
                trees.Add((new Vector3(x, h - 0.05f, z), R(1.6f, inside ? 3f : 4.2f), random.Next(4)));
            }
        }

        /// <summary>Take away the trees where houses now stand (null: show them all).</summary>
        public void Clear(Func<int, int, int, bool> solid)
        {
            builder.Clear();
            var grown = new Vector4(0, 0, 0, -10f);
            foreach ((Vector3 at, float size, int leaf) in trees)
            {
                if (solid != null && Built(solid, at)) continue;
                int colour = Look.Ember.Leaves[leaf];
                builder.Add(new Prim(Shape.Cylinder, at.x, at.y + 0.15f * size, at.z, 0.09f * size, 0.3f * size,
                    0.09f * size, Look.Ember.Wood), grown);
                for (int tier = 0; tier < 3; tier++)
                    builder.Add(new Prim(Shape.Cone, at.x, at.y + (0.52f + 0.22f * tier) * size, at.z,
                        (0.5f - 0.11f * tier) * size, 0.5f * size, (0.5f - 0.11f * tier) * size, colour), grown);
            }
            builder.Apply(woods);
        }

        private static bool Built(Func<int, int, int, bool> solid, Vector3 at)
        {
            int i = Mathf.FloorToInt(at.x) - Config.OriginX, k = Mathf.FloorToInt(at.z) - Config.OriginZ;
            if (Streets.Between(solid, i, k)) return true;
            for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
                if (solid(i + dx, Streets.Level, k + dz))
                    return true;
            return false;
        }
    }
}
