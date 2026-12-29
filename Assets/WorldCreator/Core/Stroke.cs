using System.Collections.Generic;

namespace WorldCreator.Core
{
    public readonly struct Point3
    {
        public readonly float X, Y, Z;

        public Point3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float this[int axis] => axis == 0 ? X : axis == 1 ? Y : Z;

        public Point3 With(int axis, float value) =>
            new Point3(axis == 0 ? value : X, axis == 1 ? value : Y, axis == 2 ? value : Z);
    }

    public enum StrokeMode
    {
        Draw,
        Erase
    }

    /// <summary>
    /// A polyline drawn on a plane perpendicular to <see cref="Axis"/> (0 = x, 1 = y, 2 = z), stamped as a
    /// flattened round brush. A slab stroke (<see cref="Heights"/> set) lies level instead: each point is
    /// the floor it starts on, and it reaches its height up from there.
    /// </summary>
    public sealed class Stroke
    {
        public readonly StrokeMode Mode;
        public readonly int Axis;
        public readonly float Radius;
        public readonly List<Point3> Points = new List<Point3>();
        /// <summary>One per point for a slab stroke; null for the older upright sheets.</summary>
        public List<float> Heights;

        public bool IsSlab => Heights != null;

        public static Stroke Slab(StrokeMode mode, float radius, Point3 floor, float height)
        {
            var stroke = new Stroke(mode, 1, radius, floor) { Heights = new List<float> { height } };
            return stroke;
        }

        public Stroke(StrokeMode mode, int axis, float radius, params Point3[] points)
        {
            Mode = mode;
            Axis = axis;
            Radius = radius;
            Points.AddRange(points);
        }
    }
}
