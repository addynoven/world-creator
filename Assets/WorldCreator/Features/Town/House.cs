using System;
using System.Collections.Generic;
using WorldCreator.Core;

namespace WorldCreator.Town
{
    /// <summary>Walls of one house box, then one decision per visible wall cell.</summary>
    internal static class House
    {
        private struct Style
        {
            public int Wall, Trim, Accent;
            public bool Shop;
        }

        // The four walls of a box. 0=+x 1=-x 2=+z 3=-z. Ry turns a prim so its local +z points out
        // of the wall and local +x runs along it.
        private static readonly float[] FaceRy =
            { (float)(Math.PI / 2), (float)(-Math.PI / 2), 0f, (float)Math.PI };

        private static int FaceLength(in Box b, int f) => f < 2 ? b.D : b.W;

        /// <summary>The cell t steps out from wall cell (column c, row y).</summary>
        private static (int, int, int) Outside(in Box b, int f, int c, int y, int t)
        {
            switch (f)
            {
                case 0: return (b.I + b.W - 1 + t, y, b.K + c);
                case 1: return (b.I - t, y, b.K + c);
                case 2: return (b.I + c, y, b.K + b.D - 1 + t);
                default: return (b.I + c, y, b.K - t);
            }
        }

        /// <summary>Free cells in front of a wall cell, 0..4. 0 means a neighbour touches the wall.</summary>
        private static int AirDepth(Context ctx, in Box b, int f, int c, int y)
        {
            int t = 0;
            while (t < 4)
            {
                (int i, int j, int k) = Outside(b, f, c, y, t + 1);
                if (ctx.Occ.Solid(i, j, k)) break;
                t++;
            }
            return t;
        }

        /// <summary>A primitive attached to a wall: u = sideways from column centre, out = from the wall.</summary>
        private static Prim OnFace(in Box b, int f, int c, float u, float outward, float y,
            Shape shape, float sx, float sy, float sz, int color, bool glow = false)
        {
            float ry = FaceRy[f];
            float cx = f == 0 ? b.I + b.W : f == 1 ? b.I : b.I + c + 0.5f;
            float cz = f == 2 ? b.K + b.D : f == 3 ? b.K : b.K + c + 0.5f;
            float cos = (float)Math.Cos(ry), sin = (float)Math.Sin(ry);
            return new Prim(shape, cx + u * cos + outward * sin, y, cz - u * sin + outward * cos,
                sx, sy, sz, color, ry, glow);
        }

        public static void Build(Context ctx, in Box b)
        {
            Look look = ctx.Look;
            var st = new Style
            {
                Wall = Hash.Pick(look.Walls, ctx.Rnd(b.Id, "wall")),
                Trim = Hash.Pick(look.Trims, ctx.Rnd(b.Id, "trim")),
                Accent = Hash.Pick(look.Accents, ctx.Rnd(b.Id, "accent")),
                Shop = ctx.Rnd(b.Id, "shop") < 0.4
            };
            float cx = b.I + b.W / 2f, cz = b.K + b.D / 2f;
            ctx.Add(b.Id, PartKind.Wall, new List<Prim>
            {
                new Prim(Shape.Box, cx, b.J + b.H / 2f, cz, b.W, b.H, b.D, st.Wall)
            });
            // A thin band under upper floors and a cornice at the top.
            var bands = new List<Prim>();
            for (int y = 1; y <= b.H; y++)
            {
                if (y < b.H && ctx.Rnd(b.Id, "band") < 0.5) continue;
                bands.Add(new Prim(Shape.Box, cx, b.J + y - 0.04f, cz, b.W + 0.1f, 0.08f, b.D + 0.1f, st.Trim));
            }
            ctx.Add(b.Id + ":trim", PartKind.Trim, bands);

            var used = new HashSet<(int, int)>();
            for (int f = 0; f < 4; f++)
            {
                int n = FaceLength(b, f);
                used.Clear(); // cells already taken on this wall, so features never overlap
                AddStair(ctx, b, st, f, used);
                for (int y = b.J; y < b.J + b.H; y++)
                for (int c = 0; c < n; c++)
                {
                    if (used.Contains((c, y))) continue;
                    int air = AirDepth(ctx, b, f, c, y);
                    if (air > 0) Decorate(ctx, b, st, f, c, y, air);
                }
            }
        }

        /// <summary>An outside staircase climbing one floor per cell along the wall.</summary>
        private static void AddStair(Context ctx, in Box b, in Style st, int f, HashSet<(int, int)> used)
        {
            string id = $"{b.Id}:stair{f}";
            int n = FaceLength(b, f);
            if (b.H < 2 || n < 2 || ctx.Rnd(id) > 0.28) return;
            int c = (int)Math.Floor(ctx.Rnd(id, "col") * (n - 1));
            int flights = Math.Min(b.H - 1, 3);
            for (int y = b.J; y < b.J + flights; y++)
                for (int col = c; col <= c + 1; col++)
                    if (AirDepth(ctx, b, f, col, y) == 0) return;

            var prims = new List<Prim>();
            const int steps = 7;
            for (int flight = 0; flight < flights; flight++)
            {
                int y = b.J + flight;
                int dir = flight % 2 == 0 ? 1 : -1;
                for (int s = 0; s < steps; s++)
                {
                    float u = (-0.45f + 1.4f * s / steps) * dir + (dir < 0 ? 1 : 0);
                    float top = y + (s + 1) / (float)steps;
                    prims.Add(OnFace(b, f, c, u, 0.18f, top - 0.05f, Shape.Box, 0.22f, 0.1f, 0.34f, ctx.Look.Wood));
                    if (s % 3 == 0)
                        prims.Add(OnFace(b, f, c, u, 0.34f, top + 0.18f, Shape.Box, 0.04f, 0.4f, 0.04f, st.Trim));
                }
                used.Add((c, y));
                used.Add((c + 1, y));
            }
            ctx.Add(id, PartKind.Stair, prims);
        }

        /// <summary>What goes on one visible wall cell: door, balcony, window, awning, lantern.</summary>
        private static void Decorate(Context ctx, in Box b, in Style st, int f, int c, int y, int air)
        {
            string id = $"{b.Id}:{f},{c},{y}";
            double r = ctx.Rnd(id);
            (int ui, int uj, int uk) = Outside(b, f, c, y - 1, 1);
            bool standing = ctx.Occ.Solid(ui, uj, uk); // something to stand on in front of this cell
            bool floor = y > b.J;

            if (!floor && (standing || y == 0 || ctx.Ground && y == Streets.Level) && r < 0.45)
            {
                AddDoor(ctx, id, b, st, f, c, y);
                return;
            }
            if (floor && air >= 2 && r < 0.2)
            {
                AddBalcony(ctx, id, b, st, f, c, y);
                return;
            }
            if (r > 0.93) return;

            bool lit = ctx.Rnd(id, "lit") < 0.18;
            int glass = lit ? ctx.Look.WindowLit : ctx.Look.Window;
            float wide = st.Shop && !floor ? 0.66f : 0.4f;
            var prims = new List<Prim>
            {
                OnFace(b, f, c, 0, 0.015f, y + 0.52f, Shape.Box, wide + 0.1f, 0.56f, 0.03f, st.Trim),
                OnFace(b, f, c, 0, 0.035f, y + 0.52f, Shape.Box, wide, 0.46f, 0.03f, glass, lit),
                OnFace(b, f, c, 0, 0.055f, y + 0.52f, Shape.Box, 0.035f, 0.46f, 0.02f, st.Trim),
                OnFace(b, f, c, 0, 0.08f, y + 0.22f, Shape.Box, wide + 0.16f, 0.06f, 0.12f, st.Trim)
            };
            double extra = ctx.Rnd(id, "extra");
            if (extra < 0.16)
            {
                for (int side = -1; side <= 1; side += 2)
                    prims.Add(OnFace(b, f, c, side * (wide / 2 + 0.1f), 0.05f, y + 0.52f,
                        Shape.Box, 0.14f, 0.52f, 0.05f, st.Accent));
            }
            else if (extra < 0.3)
            {
                prims.Add(OnFace(b, f, c, 0, 0.19f, y + 0.86f, Shape.Box, wide + 0.24f, 0.07f, 0.38f, st.Accent));
            }
            else if (extra < 0.36)
            {
                prims.Add(OnFace(b, f, c, 0, 0.13f, y + 0.17f, Shape.Box, wide, 0.11f, 0.14f, ctx.Look.Wood));
                int bloom = Hash.Pick(ctx.Look.Leaves, ctx.Rnd(id, "bloom"));
                for (int n = 0; n < 3; n++)
                    prims.Add(OnFace(b, f, c, -0.12f + n * 0.13f, 0.14f, y + 0.27f,
                        Shape.Ball, 0.16f, 0.14f, 0.14f, bloom));
            }
            else if (extra < 0.41)
            {
                ctx.Add(id + ":lamp", PartKind.Lantern, new List<Prim>
                {
                    OnFace(b, f, c, 0.36f, 0.14f, y + 0.62f, Shape.Ball, 0.17f, 0.22f, 0.17f, ctx.Look.Lamp, true)
                });
            }
            ctx.Add(id, PartKind.Window, prims);
        }

        private static void AddDoor(Context ctx, string id, in Box b, in Style st, int f, int c, int y)
        {
            ctx.Add(id, PartKind.Door, new List<Prim>
            {
                OnFace(b, f, c, 0, 0.02f, y + 0.37f, Shape.Box, 0.5f, 0.74f, 0.04f, st.Trim),
                OnFace(b, f, c, 0, 0.045f, y + 0.33f, Shape.Box, 0.38f, 0.66f, 0.03f, st.Accent),
                OnFace(b, f, c, 0, 0.17f, y + 0.84f, Shape.Box, 0.62f, 0.07f, 0.32f, ctx.Look.Wood)
            });
        }

        private static void AddBalcony(Context ctx, string id, in Box b, in Style st, int f, int c, int y)
        {
            int rail = ctx.Rnd(id, "rail") < 0.5 ? st.Accent : ctx.Look.Wood;
            var prims = new List<Prim>
            {
                OnFace(b, f, c, 0, 0.02f, y + 0.42f, Shape.Box, 0.42f, 0.78f, 0.03f, ctx.Look.Window),
                OnFace(b, f, c, 0, 0.22f, y + 0.03f, Shape.Box, 0.94f, 0.09f, 0.44f, st.Trim),
                OnFace(b, f, c, 0, 0.42f, y + 0.36f, Shape.Box, 0.94f, 0.05f, 0.05f, rail)
            };
            for (int i = 0; i <= 5; i++)
                prims.Add(OnFace(b, f, c, -0.44f + i * 0.176f, 0.42f, y + 0.2f, Shape.Box, 0.035f, 0.3f, 0.035f, rail));
            for (int side = -1; side <= 1; side += 2)
                prims.Add(OnFace(b, f, c, side * 0.3f, 0.1f, y - 0.11f, Shape.Box, 0.08f, 0.2f, 0.2f, ctx.Look.Wood));
            if (ctx.Rnd(id, "pot") < 0.5)
            {
                prims.Add(OnFace(b, f, c, 0.3f, 0.26f, y + 0.14f, Shape.Cylinder, 0.16f, 0.14f, 0.16f, st.Accent));
                prims.Add(OnFace(b, f, c, 0.3f, 0.26f, y + 0.32f, Shape.Ball, 0.24f, 0.24f, 0.24f,
                    Hash.Pick(ctx.Look.Leaves, ctx.Rnd(id, "leaf"))));
            }
            ctx.Add(id, PartKind.Balcony, prims);
        }
    }
}
