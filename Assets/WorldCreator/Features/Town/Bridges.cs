using System;
using System.Collections.Generic;

namespace WorldCreator.Town
{
    /// <summary>"House, some empty cells, house" in a row at a floor level is a bridge candidate.</summary>
    internal static class Bridges
    {
        private const int MinGap = 2;
        private const int MaxGap = 12;
        private const double Crowd = 4.5;

        private struct Candidate
        {
            public string Id;
            public float X, Y, Z;
            public int Gap;
            public bool AlongX;
            public double Rank;
        }

        public static void Build(Context ctx, IReadOnlyList<Box> boxes) => Build(ctx, boxes, ctx.Occ.I0, ctx.Occ.J0,
            ctx.Occ.K0, ctx.Occ.Ni, ctx.Occ.Nj, ctx.Occ.Nk);

        /// <summary>Looking only within the given cells, which hold every house.</summary>
        public static void Build(Context ctx, IReadOnlyList<Box> boxes, int i0, int j0, int k0, int ni, int nj, int nk)
        {
            List<Candidate> found = Find(ctx, boxes, i0, j0, k0, ni, nj, nk);
            // A candidate is built unless a higher ranked one is close by. Ranks come from the hash,
            // so the answer does not depend on scan order or on anything far away.
            foreach (Candidate c in found)
            {
                bool beaten = false;
                foreach (Candidate o in found)
                {
                    float dx = o.X - c.X, dy = (o.Y - c.Y) * 1.5f, dz = o.Z - c.Z;
                    if (o.Id != c.Id && Math.Sqrt(dx * dx + dy * dy + dz * dz) < Crowd &&
                        (o.Rank > c.Rank || o.Rank == c.Rank && string.CompareOrdinal(o.Id, c.Id) > 0))
                    {
                        beaten = true;
                        break;
                    }
                }
                if (!beaten) Deck(ctx, c);
            }
        }

        private static List<Candidate> Find(Context ctx, IReadOnlyList<Box> boxes, int i0, int j0, int k0, int ni, int nj,
            int nk)
        {
            Occupancy occ = ctx.Occ;
            var found = new List<Candidate>();
            for (int pass = 0; pass < 2; pass++)
            {
                bool alongX = pass == 0;
                int a0 = alongX ? i0 : k0, an = alongX ? ni : nk;
                int b0 = alongX ? k0 : i0, bn = alongX ? nk : ni;
                int At(int a, int y, int row) => alongX ? occ.At(a, y, row) : occ.At(row, y, a);
                for (int y = j0; y < j0 + nj; y++)
                for (int row = b0; row < b0 + bn; row++)
                {
                    int last = int.MinValue;
                    for (int a = a0; a < a0 + an; a++)
                    {
                        int here = At(a, y, row);
                        if (here == 0) continue;
                        int gap = last == int.MinValue ? 0 : a - last - 1;
                        // Only at a floor level of one of the two houses it joins.
                        if (gap >= MinGap && gap <= MaxGap &&
                            (boxes[here - 1].J == y || boxes[At(last, y, row) - 1].J == y))
                        {
                            float x = alongX ? last + 1 + gap / 2f : row + 0.5f;
                            float z = alongX ? row + 0.5f : last + 1 + gap / 2f;
                            int beside = 0;
                            for (int t = last + 1; t < a; t++)
                                if (At(t, y, row - 1) > 0 || At(t, y, row + 1) > 0 || At(t, y - 1, row) > 0)
                                    beside++;
                            string id = $"bridge:{(alongX ? 'x' : 'z')}{last},{y},{row}";
                            if (beside <= gap / 2 && ctx.Rnd(id) < 0.6)
                                found.Add(new Candidate
                                {
                                    Id = id, X = x, Y = y, Z = z, Gap = gap, AlongX = alongX,
                                    Rank = ctx.Rnd(id, "rank")
                                });
                        }
                        last = a;
                    }
                }
            }
            return found;
        }

        /// <summary>An arched plank deck with posts and hand rails, sometimes with lanterns below.</summary>
        private static void Deck(Context ctx, in Candidate c)
        {
            var prims = new List<Prim>();
            int len = c.Gap;
            int planks = len * 4;
            float rise = 0.06f * len;
            float ry = c.AlongX ? 0f : (float)(Math.PI / 2);
            bool stone = ctx.Rnd(c.Id, "kind") < 0.4;
            int deck = stone ? ctx.Look.Trims[0] : ctx.Look.Wood;
            for (int p = 0; p < planks; p++)
            {
                float u = -len / 2f + (p + 0.5f) * ((float)len / planks);
                float h = c.Y + rise * (1 - (2 * u / len) * (2 * u / len));
                (float px, float pz) = At(c, u, 0);
                prims.Add(new Prim(Shape.Box, px, h, pz, (float)len / planks - 0.02f, stone ? 0.2f : 0.09f, 0.66f, deck, ry));
                for (int side = -1; side <= 1; side += 2)
                {
                    (float rx, float rz) = At(c, u, side * 0.31f);
                    prims.Add(new Prim(Shape.Box, rx, h + 0.36f, rz, (float)len / planks + 0.02f, 0.045f, 0.045f, ctx.Look.Wood, ry));
                    if (p % 3 == 0)
                        prims.Add(new Prim(Shape.Box, rx, h + 0.19f, rz, 0.05f, 0.36f, 0.05f, ctx.Look.Wood, ry));
                }
            }
            if (ctx.Rnd(c.Id, "lamps") < 0.5)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float u = side * len / 4f;
                    float h = c.Y + rise * (1 - (2 * u / len) * (2 * u / len));
                    (float px, float pz) = At(c, u, 0);
                    prims.Add(new Prim(Shape.Box, px, h - 0.18f, pz, 0.02f, 0.3f, 0.02f, ctx.Look.Wood));
                    prims.Add(new Prim(Shape.Ball, px, h - 0.42f, pz, 0.2f, 0.26f, 0.2f, ctx.Look.Lamp, 0, true));
                }
            }
            ctx.Add(c.Id, PartKind.Bridge, prims);
        }

        private static (float, float) At(in Candidate c, float u, float v) =>
            c.AlongX ? (c.X + u, c.Z + v) : (c.X + v, c.Z - u);
    }
}
