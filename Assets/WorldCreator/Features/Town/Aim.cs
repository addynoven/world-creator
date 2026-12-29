using System;
using WorldCreator.Core;

namespace WorldCreator.Town
{
    public enum Face
    {
        Ground,
        Roof,
        Wall,
        Air
    }

    /// <summary>What the pointer is on.</summary>
    public struct Target
    {
        public Face Face;
        /// <summary>The floor of the storey there, in world height.</summary>
        public int Level;
        public Point3 Point;
        /// <summary>Out of the wall, for a wall.</summary>
        public float Nx, Nz;
        public float Distance;
    }

    /// <summary>Where the brush builds: fixed when a drag begins, so a stroke never jumps between heights.</summary>
    public struct Plan
    {
        /// <summary>The height of the level sheet the pointer then moves on.</summary>
        public float Sheet;
        public float Floor, Height;
        /// <summary>Added to the first point, so that a stroke from a wall grows out of it.</summary>
        public float OffsetX, OffsetZ;
    }

    /// <summary>The rules of the pointer and the brush. No scene access.</summary>
    public static class Aim
    {
        public const float MinRadius = 1.5f, MaxRadius = 6f, RadiusStep = 0.5f;
        public const int MaxHeight = 30;
        private const float Far = 400f;

        public static float Resize(float radius, int steps) =>
            Math.Max(MinRadius, Math.Min(MaxRadius, radius + steps * RadiusStep));

        /// <summary>
        /// The first house, roof or ground along a ray. With nothing there: the level sheet at
        /// <paramref name="air"/>. False when the ray meets none of them.
        /// </summary>
        /// <param name="solid">Is there house in grid cell (i,j,k)?</param>
        public static bool Cast(Point3 from, Point3 way, Func<int, int, int, bool> solid, bool ground, float air,
            out Target target)
        {
            float length = (float)Math.Sqrt(way.X * way.X + way.Y * way.Y + way.Z * way.Z);
            float dx = way.X / length, dy = way.Y / length, dz = way.Z / length;
            float ox = from.X - Config.OriginX, oy = from.Y - Config.OriginY, oz = from.Z - Config.OriginZ;
            float land = ground && dy < -1e-5f && from.Y > 0f ? -from.Y / dy : float.MaxValue;

            // Walk the grid cell by cell.
            int i = (int)Math.Floor(ox), j = (int)Math.Floor(oy), k = (int)Math.Floor(oz);
            int si = Math.Sign(dx), sj = Math.Sign(dy), sk = Math.Sign(dz);
            float nextX = Edge(ox, dx, i), nextY = Edge(oy, dy, j), nextZ = Edge(oz, dz, k);
            float at = 0f;
            int came = -1;
            float limit = Math.Min(Far, land);
            while (at < limit)
            {
                // A roof is the open cell on top of a house.
                bool house = solid(i, j, k), roof = !house && solid(i, j - 1, k);
                if (house || roof)
                {
                    var point = new Point3(from.X + dx * at, from.Y + dy * at, from.Z + dz * at);
                    target = new Target { Point = point, Distance = at, Level = j + Config.OriginY, Face = Face.Roof };
                    if (house && came == 1 && sj < 0) target.Level++;
                    else if (house && came != 1)
                    {
                        target.Face = Face.Wall;
                        if (came == 0) target.Nx = -si;
                        else target.Nz = -sk;
                    }
                    return true;
                }
                if (nextX <= nextY && nextX <= nextZ)
                {
                    at = nextX;
                    nextX += Math.Abs(1f / dx);
                    i += si;
                    came = 0;
                }
                else if (nextY <= nextZ)
                {
                    at = nextY;
                    nextY += Math.Abs(1f / dy);
                    j += sj;
                    came = 1;
                }
                else
                {
                    at = nextZ;
                    nextZ += Math.Abs(1f / dz);
                    k += sk;
                    came = 2;
                }
            }

            target = new Target { Face = ground ? Face.Ground : Face.Air, Level = ground ? 0 : (int)Math.Floor(air) };
            if (!OnSheet(from, way, target.Level, out Point3 p, out float distance)) return false;
            target.Point = p;
            target.Distance = distance;
            return true;
        }

        private static float Edge(float origin, float way, int cell) =>
            way > 1e-7f ? (cell + 1 - origin) / way : way < -1e-7f ? (cell - origin) / way : float.MaxValue;

        /// <summary>Where a ray meets the level sheet at a height.</summary>
        public static bool OnSheet(Point3 from, Point3 way, float height, out Point3 point, out float distance)
        {
            point = default;
            distance = 0f;
            float length = (float)Math.Sqrt(way.X * way.X + way.Y * way.Y + way.Z * way.Z);
            float dy = way.Y / length;
            if (Math.Abs(dy) < 1e-4f) return false;
            distance = (height - from.Y) / dy;
            if (distance <= 0f || distance > Far) return false;
            point = new Point3(from.X + way.X / length * distance, height, from.Z + way.Z / length * distance);
            return true;
        }

        public static Plan PlanFor(in Target t, bool erase, float radius)
        {
            var plan = new Plan { Sheet = t.Level, Floor = t.Level, Height = 1f };
            switch (t.Face)
            {
                case Face.Ground:
                case Face.Air:
                    // A district is two storeys; erasing on the land clears all that stands there.
                    plan.Height = erase ? MaxHeight + 10 : 2f;
                    break;
                case Face.Roof:
                    if (erase) plan.Floor = t.Level - 1;
                    break;
                case Face.Wall:
                    // Stay at the height the wall was touched, so the brush stays under the pointer.
                    plan.Sheet = t.Point.Y;
                    float out_ = (erase ? -0.3f : 0.6f) * radius;
                    plan.OffsetX = t.Nx * out_;
                    plan.OffsetZ = t.Nz * out_;
                    break;
            }
            return plan;
        }

        /// <summary>A street: from where the drag began, straight along x or along z, whichever is nearer.</summary>
        public static Point3 Straight(Point3 start, Point3 to) =>
            Math.Abs(to.X - start.X) >= Math.Abs(to.Z - start.Z)
                ? new Point3(to.X, start.Y, start.Z)
                : new Point3(start.X, start.Y, to.Z);

        /// <summary>The height after the pointer has been pulled up (or down) by some storeys.</summary>
        public static float Pulled(float height, float storeys) =>
            Math.Max(1f, Math.Min(MaxHeight, height + (float)Math.Round(storeys)));
    }
}
