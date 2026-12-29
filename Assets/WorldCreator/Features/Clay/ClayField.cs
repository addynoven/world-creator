using System;
using System.Collections.Generic;
using WorldCreator.Core;

namespace WorldCreator.Clay
{
    public readonly struct CellBounds
    {
        public readonly int I0, J0, K0, I1, J1, K1;

        public CellBounds(int i0, int j0, int k0, int i1, int j1, int k1)
        {
            I0 = i0;
            J0 = j0;
            K0 = k0;
            I1 = i1;
            J1 = j1;
            K1 = k1;
        }
    }

    /// <summary>
    /// The clay: a signed distance field on a grid of 1x1x1 cells, negative = inside. Strokes are
    /// stamped as flattened capsules, melted together with a smooth-min; erasing carves with a
    /// smooth-max. Each stroke remembers the cells it changed, so undo restores them exactly.
    /// Grid index (i,j,k) is also the town cell coordinate.
    /// </summary>
    public sealed class ClayField
    {
        private const float Far = 9f;
        private const float Reach = 2.6f; // how far past the surface we still write (smooth-min margin)
        private const int Nx = Config.Nx, Ny = Config.Ny, Nz = Config.Nz;

        private sealed class Edit
        {
            public Stroke Stroke;
            /// <summary>Value of every changed cell as it was before this stroke.</summary>
            public readonly Dictionary<int, float> Before = new Dictionary<int, float>();
            public CellBounds? BoundsBefore;
        }

        private readonly float[] d = new float[Nx * Ny * Nz];
        /// <summary>Best distance written by the current stroke, so it never melts into itself.</summary>
        private readonly float[] acc = new float[Nx * Ny * Nz];
        private readonly List<Edit> done = new List<Edit>();
        private readonly Stack<Stroke> undone = new Stack<Stroke>();
        private Edit current;

        public ClayField()
        {
            for (int i = 0; i < d.Length; i++)
            {
                d[i] = Far;
                acc[i] = Far;
            }
        }

        /// <summary>Cells changed since <see cref="TakeDirty"/> was last asked.</summary>
        private CellBounds? dirty;

        public CellBounds? TakeDirty()
        {
            CellBounds? was = dirty;
            dirty = null;
            return was;
        }

        /// <summary>Bumped whenever the field changes.</summary>
        public int Version { get; private set; }

        /// <summary>Box around everything ever drawn (and not undone); null while nothing is drawn.</summary>
        public CellBounds? Bounds { get; private set; }

        public int StrokeCount => done.Count;
        public bool CanRedo => undone.Count > 0;
        public bool IsStroking => current != null;

        /// <summary>Distance at cell (i,j,k); far outside the grid.</summary>
        public float Sd(int i, int j, int k) =>
            i < 0 || j < 0 || k < 0 || i >= Nx || j >= Ny || k >= Nz ? Far : d[(k * Ny + j) * Nx + i];

        public void Begin(Stroke stroke)
        {
            End();
            undone.Clear();
            Apply(stroke);
        }

        /// <summary>
        /// Give the stroke being drawn a new line and new heights (pulling up a tower, a straight street):
        /// what it had stamped is taken back and it is stamped afresh.
        /// </summary>
        public bool Reshape(IReadOnlyList<Point3> points, IReadOnlyList<float> heights)
        {
            if (current == null || !current.Stroke.IsSlab) return false;
            Stroke s = current.Stroke;
            if (Same(s, points, heights)) return false;
            Restore(current);
            current.Before.Clear();
            s.Points.Clear();
            s.Points.AddRange(points);
            s.Heights.Clear();
            s.Heights.AddRange(heights);
            for (int i = 0; i < s.Points.Count; i++) Stamp(current, i);
            Version++;
            return true;
        }

        private static bool Same(Stroke s, IReadOnlyList<Point3> points, IReadOnlyList<float> heights)
        {
            if (s.Points.Count != points.Count) return false;
            for (int i = 0; i < points.Count; i++)
                if (!s.Points[i].Equals(points[i]) || s.Heights[i] != heights[i])
                    return false;
            return true;
        }

        private void Restore(Edit edit)
        {
            int i0 = Nx, j0 = Ny, k0 = Nz, i1 = -1, j1 = -1, k1 = -1;
            foreach (KeyValuePair<int, float> cell in edit.Before)
            {
                d[cell.Key] = cell.Value;
                acc[cell.Key] = Far;
                int i = cell.Key % Nx, j = cell.Key / Nx % Ny, k = cell.Key / Nx / Ny;
                i0 = Math.Min(i0, i);
                j0 = Math.Min(j0, j);
                k0 = Math.Min(k0, k);
                i1 = Math.Max(i1, i);
                j1 = Math.Max(j1, j);
                k1 = Math.Max(k1, k);
            }
            Bounds = edit.BoundsBefore;
            if (i1 >= 0) Touch(i0, j0, k0, i1, j1, k1);
        }

        private void Touch(int i0, int j0, int k0, int i1, int j1, int k1) =>
            dirty = Union(dirty, i0, j0, k0, i1, j1, k1);

        private static CellBounds Union(CellBounds? with, int i0, int j0, int k0, int i1, int j1, int k1) =>
            with is CellBounds n
                ? new CellBounds(Math.Min(i0, n.I0), Math.Min(j0, n.J0), Math.Min(k0, n.K0),
                    Math.Max(i1, n.I1), Math.Max(j1, n.J1), Math.Max(k1, n.K1))
                : new CellBounds(i0, j0, k0, i1, j1, k1);

        /// <summary>Add a point to the stroke being drawn. Points too close to the last one are ignored.</summary>
        /// <param name="height">For a slab stroke: how high from here; by default as before.</param>
        public bool Extend(Point3 p, float? height = null)
        {
            if (current == null) return false;
            Stroke s = current.Stroke;
            Point3 last = s.Points[s.Points.Count - 1];
            float dx = p.X - last.X, dy = p.Y - last.Y, dz = p.Z - last.Z;
            if (Math.Sqrt(dx * dx + dy * dy + dz * dz) < s.Radius * 0.16) return false;
            s.Points.Add(p);
            s.Heights?.Add(height ?? s.Heights[s.Heights.Count - 1]);
            Stamp(current, s.Points.Count - 1);
            Version++;
            return true;
        }

        public void End()
        {
            if (current == null) return;
            foreach (int idx in current.Before.Keys) acc[idx] = Far;
            current = null;
        }

        /// <summary>The strokes that are standing, oldest first: all it takes to make this clay again.</summary>
        public List<Stroke> Strokes()
        {
            var strokes = new List<Stroke>(done.Count);
            foreach (Edit edit in done) strokes.Add(edit.Stroke);
            return strokes;
        }

        /// <summary>Lay saved strokes onto the clay, in order.</summary>
        public void Load(IEnumerable<Stroke> strokes)
        {
            foreach (Stroke stroke in strokes)
            {
                if (stroke.Points.Count == 0) continue;
                Begin(stroke);
                End();
            }
        }

        public bool Undo()
        {
            End();
            if (done.Count == 0) return false;
            Edit edit = done[done.Count - 1];
            done.RemoveAt(done.Count - 1);
            Restore(edit);
            undone.Push(edit.Stroke);
            Version++;
            return true;
        }

        public bool Redo()
        {
            End();
            if (undone.Count == 0) return false;
            Apply(undone.Pop());
            End();
            return true;
        }

        private void Apply(Stroke stroke)
        {
            current = new Edit { Stroke = stroke, BoundsBefore = Bounds };
            done.Add(current);
            for (int i = 0; i < stroke.Points.Count; i++) Stamp(current, i);
            Version++;
        }

        /// <summary>Stamp segment (points[i-1] to points[i]) of a stroke into the field.</summary>
        private void Stamp(Edit edit, int index)
        {
            Stroke s = edit.Stroke;
            Point3 a = ToCell(s.Points[Math.Max(0, index - 1)]);
            Point3 b = ToCell(s.Points[index]);
            bool erase = s.Mode == StrokeMode.Erase;

            if (s.IsSlab)
            {
                StampSlab(edit, a, b, s.Heights[index], erase);
                return;
            }

            // Round brush, squashed to a slab along the drawing axis.
            float across = erase ? s.Radius * 0.95f : Math.Min(s.Radius, Config.BrushDepthHalf);
            float rx = s.Axis == 0 ? across : s.Radius;
            float ry = s.Axis == 1 ? across : s.Radius;
            float rz = s.Axis == 2 ? across : s.Radius;
            float unit = Math.Min(rx, Math.Min(ry, rz));

            int i0 = Math.Max(0, Floor(Math.Min(a.X, b.X) - rx - Reach));
            int j0 = Math.Max(0, Floor(Math.Min(a.Y, b.Y) - ry - Reach));
            int k0 = Math.Max(0, Floor(Math.Min(a.Z, b.Z) - rz - Reach));
            int i1 = Math.Min(Nx - 1, Ceil(Math.Max(a.X, b.X) + rx + Reach));
            int j1 = Math.Min(Ny - 1, Ceil(Math.Max(a.Y, b.Y) + ry + Reach));
            int k1 = Math.Min(Nz - 1, Ceil(Math.Max(a.Z, b.Z) + rz + Reach));

            float abx = b.X - a.X, aby = b.Y - a.Y, abz = b.Z - a.Z;
            float len2 = abx * abx + aby * aby + abz * abz;
            if (len2 <= 0f) len2 = 1e-9f;

            for (int k = k0; k <= k1; k++)
            for (int j = j0; j <= j1; j++)
            {
                int idx = (k * Ny + j) * Nx + i0;
                for (int i = i0; i <= i1; i++, idx++)
                {
                    float px = i + 0.5f - a.X, py = j + 0.5f - a.Y, pz = k + 0.5f - a.Z;
                    float t = (px * abx + py * aby + pz * abz) / len2;
                    t = t < 0f ? 0f : t > 1f ? 1f : t;
                    // Distance to the segment measured in "brush space" (ellipsoid to unit sphere).
                    float ex = (px - abx * t) / rx, ey = (py - aby * t) / ry, ez = (pz - abz * t) / rz;
                    float v = ((float)Math.Sqrt(ex * ex + ey * ey + ez * ez) - 1f) * unit;
                    Write(edit, idx, v, erase);
                }
            }

            Touch(i0, j0, k0, i1, j1, k1);
            if (!erase) Grow(i0, j0, k0, i1, j1, k1);
        }

        private void Write(Edit edit, int idx, float v, bool erase)
        {
            if (v >= acc[idx]) return;
            if (!edit.Before.TryGetValue(idx, out float old))
            {
                old = d[idx];
                edit.Before.Add(idx, old);
            }
            acc[idx] = v;
            d[idx] = erase ? -SmoothMin(-old, v) : SmoothMin(old, v);
        }

        /// <summary>A level stroke: round seen from above, from its floor up to its height.</summary>
        private void StampSlab(Edit edit, Point3 a, Point3 b, float height, bool erase)
        {
            float r = edit.Stroke.Radius, floor = b.Y, top = floor + height;
            int i0 = Math.Max(0, Floor(Math.Min(a.X, b.X) - r - Reach));
            int j0 = Math.Max(0, Floor(floor - Reach));
            int k0 = Math.Max(0, Floor(Math.Min(a.Z, b.Z) - r - Reach));
            int i1 = Math.Min(Nx - 1, Ceil(Math.Max(a.X, b.X) + r + Reach));
            int j1 = Math.Min(Ny - 1, Ceil(top + Reach));
            int k1 = Math.Min(Nz - 1, Ceil(Math.Max(a.Z, b.Z) + r + Reach));
            if (i1 < i0 || j1 < j0 || k1 < k0) return;

            float abx = b.X - a.X, abz = b.Z - a.Z, len2 = Math.Max(abx * abx + abz * abz, 1e-9f);
            for (int k = k0; k <= k1; k++)
            for (int i = i0; i <= i1; i++)
            {
                float px = i + 0.5f - a.X, pz = k + 0.5f - a.Z;
                float t = (px * abx + pz * abz) / len2;
                t = t < 0f ? 0f : t > 1f ? 1f : t;
                float ex = px - abx * t, ez = pz - abz * t;
                float side = (float)Math.Sqrt(ex * ex + ez * ez) - r;
                if (side > Reach) continue;
                for (int j = j0; j <= j1; j++)
                {
                    float v = Math.Max(side, Math.Max(floor - (j + 0.5f), j + 0.5f - top));
                    Write(edit, (k * Ny + j) * Nx + i, v, erase);
                }
            }

            Touch(i0, j0, k0, i1, j1, k1);
            if (!erase) Grow(i0, j0, k0, i1, j1, k1);
        }

        private void Grow(int i0, int j0, int k0, int i1, int j1, int k1)
        {
            if (Bounds is CellBounds n)
            {
                i0 = Math.Min(i0, n.I0);
                j0 = Math.Min(j0, n.J0);
                k0 = Math.Min(k0, n.K0);
                i1 = Math.Max(i1, n.I1);
                j1 = Math.Max(j1, n.J1);
                k1 = Math.Max(k1, n.K1);
            }
            Bounds = new CellBounds(i0, j0, k0, i1, j1, k1);
        }

        private static Point3 ToCell(Point3 p) =>
            new Point3(p.X - Config.OriginX, p.Y - Config.OriginY, p.Z - Config.OriginZ);

        private static int Floor(float v) => (int)Math.Floor(v);
        private static int Ceil(float v) => (int)Math.Ceiling(v);

        /// <summary>Polynomial smooth-min: like min(a, b) but the join is rounded.</summary>
        private static float SmoothMin(float a, float b)
        {
            const float k = Config.BrushSmooth;
            float h = Math.Max(k - Math.Abs(a - b), 0f) / k;
            return Math.Min(a, b) - h * h * k * 0.25f;
        }
    }
}
