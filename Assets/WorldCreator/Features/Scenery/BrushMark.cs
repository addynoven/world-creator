using System.Collections.Generic;
using UnityEngine;

namespace WorldCreator.Scenery
{
    /// <summary>
    /// The outline of what the brush will build: its round foot on the surface and its height, a ring
    /// turned onto a wall, and a faint grid on the land around.
    /// </summary>
    public sealed class BrushMark
    {
        private const int Sides = 40;
        private readonly GameObject root;
        private readonly Mesh mesh = new Mesh();
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> indices = new List<int>();

        public BrushMark()
        {
            root = new GameObject("Brush mark");
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = new Material(Resources.Load<Shader>("Outline"));
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            root.SetActive(false);
        }

        public void Hide() => root.SetActive(false);

        /// <param name="centre">The middle of the foot, at the floor it builds from.</param>
        /// <param name="wall">Out of the wall touched, or zero; then <paramref name="touched"/> is where.</param>
        public void Show(Vector3 centre, float radius, float height, bool erase, Vector3 wall, Vector3 touched,
            bool grid, float width)
        {
            points.Clear();
            colors.Clear();
            indices.Clear();
            Color ink = erase ? new Color(1f, 0.35f, 0.3f, 0.75f) : new Color(1f, 0.93f, 0.75f, 0.75f);
            Color soft = ink;
            soft.a = 0.35f;

            Vector3 foot = centre + Vector3.up * 0.06f, top = centre + Vector3.up * height;
            Ring(foot, Vector3.right, Vector3.forward, radius, width, ink);
            Ring(top, Vector3.right, Vector3.forward, radius, width * 0.6f, soft);
            for (int i = 0; i < 4; i++)
            {
                Vector3 side = Quaternion.Euler(0, i * 90f, 0) * Vector3.forward * radius;
                Line(foot + side, top + side, Vector3.Cross(Vector3.up, side).normalized * width * 0.6f, soft);
            }
            if (wall != Vector3.zero)
            {
                Vector3 along = Vector3.Cross(Vector3.up, wall);
                Ring(touched + wall * 0.08f, along, Vector3.up, Mathf.Min(radius, 1f), width, ink);
            }
            if (grid)
            {
                int reach = Mathf.CeilToInt(radius) + 3;
                float cx = Mathf.Round(centre.x), cz = Mathf.Round(centre.z);
                for (int i = -reach; i <= reach; i++)
                for (int j = -reach; j < reach; j++)
                {
                    // Fading away from the middle.
                    float fade = 1f - Mathf.Sqrt(i * i + (j + 0.5f) * (j + 0.5f)) / reach;
                    if (fade <= 0f) continue;
                    var faint = new Color(1f, 0.93f, 0.8f, 0.3f * fade);
                    Line(new Vector3(cx + i, 0.04f, cz + j), new Vector3(cx + i, 0.04f, cz + j + 1),
                        Vector3.right * width * 0.3f, faint);
                    Line(new Vector3(cx + j, 0.04f, cz + i), new Vector3(cx + j + 1, 0.04f, cz + i),
                        Vector3.forward * width * 0.3f, faint);
                }
            }
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            root.SetActive(true);
        }

        private void Ring(Vector3 centre, Vector3 u, Vector3 v, float radius, float width, Color color)
        {
            Vector3 At(int i, float r)
            {
                float a = i * Mathf.PI * 2f / Sides;
                return centre + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * r;
            }

            for (int i = 0; i < Sides; i++)
                Quad(At(i, radius - width / 2), At(i, radius + width / 2), At(i + 1, radius + width / 2),
                    At(i + 1, radius - width / 2), color);
        }

        private void Line(Vector3 from, Vector3 to, Vector3 half, Color color) =>
            Quad(from - half, from + half, to + half, to - half, color);

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            int at = points.Count;
            points.Add(a);
            points.Add(b);
            points.Add(c);
            points.Add(d);
            for (int i = 0; i < 4; i++) colors.Add(color.linear);
            indices.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
        }
    }
}
