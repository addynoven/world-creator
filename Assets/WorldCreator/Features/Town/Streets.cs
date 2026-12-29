using System;
using System.Collections.Generic;
using WorldCreator.Core;

namespace WorldCreator.Town
{
    /// <summary>
    /// The free ground between houses reads as streets and little squares: paving near the walls, lamps,
    /// now and then a bench or a well. Each cell is decided by what is close by, never by scan order.
    /// </summary>
    public static class Streets
    {
        /// <summary>The cell layer that stands on the land: its floor is at height 0 in the world.</summary>
        public const int Level = -Config.OriginY;
        private const int Near = 2;
        private const int Tile = Config.TileX;

        internal static void Build(Context ctx, IReadOnlyList<Box> boxes)
        {
            var tiles = new HashSet<(int, int)>();
            foreach (Box b in boxes)
            {
                if (b.J != Level) continue;
                for (int tz = Math.Max(0, b.K - Near) / Tile; tz <= (b.K + b.D + Near) / Tile; tz++)
                for (int tx = Math.Max(0, b.I - Near) / Tile; tx <= (b.I + b.W + Near) / Tile; tx++)
                    tiles.Add((tx, tz));
            }
            foreach ((int tx, int tz) in tiles) BuildTile(ctx, tx, tz);
        }

        internal static void BuildTile(Context ctx, int tx, int tz)
        {
            var paving = new List<Prim>();
            for (int k = tz * Tile; k < Math.Min(Config.Nz, (tz + 1) * Tile); k++)
            for (int i = tx * Tile; i < Math.Min(Config.Nx, (tx + 1) * Tile); i++)
            {
                if (ctx.Occ.Solid(i, Level, k)) continue;
                int near = Closest(ctx, i, k);
                if (near > Near) continue;
                Hash hash = Hash.Seeded(ctx.Seed).Add(i).Add(k);
                double shade = hash.Add("shade").Unit;
                int stone = shade < 0.4 ? 0xc9a58c : shade < 0.75 ? 0xbd9884 : 0xd3b296;
                paving.Add(new Prim(Shape.Box, i + 0.5f, Level + 0.005f, k + 0.5f, 0.96f, 0.03f, 0.96f, stone));
                double roll = hash.Add("thing").Unit;
                string id = $"street:{i},{k}";
                if (roll < 0.006 && Open(ctx, i, k) && !Between(ctx.Occ.Solid, i, k)) Well(ctx, id, i + 0.5f, k + 0.5f);
                else if (roll < 0.035 && near == 1 && !Alley(ctx, i, k)) Lamp(ctx, id, i + 0.5f, k + 0.5f);
                else if (roll < 0.055 && near == 1 && !Alley(ctx, i, k)) Bench(ctx, id, i, k);
                else if (roll < 0.075 && near == 2 && !Between(ctx.Occ.Solid, i, k))
                    Trees.Add(ctx, id + ":tree", i + 0.5f, Level, k + 0.5f, (float)(1.1 + shade));
            }
            ctx.Add($"paving:{tx},{tz}", PartKind.Paving, paving);
        }

        /// <summary>Cells to the nearest house at street level, or more than <see cref="Near"/>.</summary>
        private static int Closest(Context ctx, int i, int k)
        {
            for (int ring = 1; ring <= Near; ring++)
            for (int dz = -ring; dz <= ring; dz++)
            for (int dx = -ring; dx <= ring; dx++)
                if (ctx.Occ.Solid(i + dx, Level, k + dz))
                    return ring;
            return Near + 1;
        }

        /// <summary>One cell wide: nothing may stand in it.</summary>
        private static bool Alley(Context ctx, int i, int k) =>
            ctx.Occ.Solid(i - 1, Level, k) && ctx.Occ.Solid(i + 1, Level, k) ||
            ctx.Occ.Solid(i, Level, k - 1) && ctx.Occ.Solid(i, Level, k + 1);

        /// <summary>
        /// Houses on two opposite sides make this a street: its middle stays free to walk. Looks no further
        /// than <see cref="Across"/> cells.
        /// </summary>
        public static bool Between(Func<int, int, int, bool> solid, int i, int k)
        {
            bool Some(int di, int dk)
            {
                // A little to each side too: house fronts are ragged.
                for (int n = 1; n <= Across; n++)
                for (int aside = -2; aside <= 2; aside++)
                    if (solid(i + di * n + dk * aside, Level, k + dk * n + di * aside))
                        return true;
                return false;
            }

            return Some(1, 0) && Some(-1, 0) || Some(0, 1) && Some(0, -1);
        }

        private const int Across = 6;

        private static bool Open(Context ctx, int i, int k)
        {
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                if (ctx.Occ.Solid(i + dx, Level, k + dz))
                    return false;
            return true;
        }

        private static void Lamp(Context ctx, string id, float x, float z) => ctx.Add(id, PartKind.Lantern,
            new List<Prim>
            {
                new Prim(Shape.Cylinder, x, Level + 0.45f, z, 0.07f, 0.9f, 0.07f, ctx.Look.Wood),
                new Prim(Shape.Ball, x, Level + 0.96f, z, 0.17f, 0.2f, 0.17f, ctx.Look.Lamp, 0, true)
            });

        /// <summary>Its back to the house beside it.</summary>
        private static void Bench(Context ctx, string id, int i, int k)
        {
            bool west = ctx.Occ.Solid(i - 1, Level, k), east = ctx.Occ.Solid(i + 1, Level, k);
            bool alongZ = west || east;
            float back = west || ctx.Occ.Solid(i, Level, k - 1) ? -0.3f : 0.3f;
            float x = i + 0.5f + (alongZ ? back : 0f), z = k + 0.5f + (alongZ ? 0f : back);
            float ry = alongZ ? (float)(Math.PI / 2) : 0f;
            float bx = x + (alongZ ? Math.Sign(back) * 0.09f : 0f), bz = z + (alongZ ? 0f : Math.Sign(back) * 0.09f);
            ctx.Add(id, PartKind.Bench, new List<Prim>
            {
                new Prim(Shape.Box, x, Level + 0.15f, z, 0.56f, 0.05f, 0.2f, ctx.Look.Wood, ry),
                new Prim(Shape.Box, bx, Level + 0.28f, bz, 0.56f, 0.13f, 0.04f, ctx.Look.Wood, ry),
                new Prim(Shape.Box, x, Level + 0.07f, z, 0.46f, 0.13f, 0.06f, 0x4a3550, ry)
            });
        }

        private static void Well(Context ctx, string id, float x, float z) => ctx.Add(id, PartKind.Well,
            new List<Prim>
            {
                new Prim(Shape.Cylinder, x, Level + 0.18f, z, 0.62f, 0.36f, 0.62f, ctx.Look.Rock[0]),
                new Prim(Shape.Cylinder, x, Level + 0.37f, z, 0.44f, 0.02f, 0.44f, ctx.Look.Window),
                new Prim(Shape.Box, x - 0.27f, Level + 0.55f, z, 0.05f, 0.5f, 0.05f, ctx.Look.Wood),
                new Prim(Shape.Box, x + 0.27f, Level + 0.55f, z, 0.05f, 0.5f, 0.05f, ctx.Look.Wood),
                new Prim(Shape.Pyramid, x, Level + 0.93f, z, 0.76f, 0.28f, 0.76f, ctx.Look.Roofs[0])
            });
    }
}
