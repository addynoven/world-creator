using System.Collections.Generic;
using WorldCreator.Core;

namespace WorldCreator.Town
{
    internal static class Trees
    {
        /// <summary>A small tree standing at (x,y,z): round, tall round, or pine.</summary>
        public static void Add(Context ctx, string id, float x, float y, float z, float size)
        {
            int leaf = Hash.Pick(ctx.Look.Leaves, ctx.Rnd(id, "leaf"));
            double kind = ctx.Rnd(id, "kind");
            float h = 0.3f * size;
            var prims = new List<Prim>
            {
                new Prim(Shape.Cylinder, x, y + h / 2, z, 0.07f * size, h, 0.07f * size, ctx.Look.Wood)
            };
            if (kind < 0.3)
            {
                prims.Add(new Prim(Shape.Ball, x, y + h + 0.22f * size, z, 0.34f * size, 0.3f * size, 0.34f * size, leaf));
            }
            else if (kind < 0.45)
            {
                prims.Add(new Prim(Shape.Ball, x, y + h + 0.28f * size, z, 0.26f * size, 0.38f * size, 0.26f * size, leaf));
            }
            else
            {
                leaf = ctx.Look.Leaves[kind < 0.75 ? 0 : 1]; // pines stay dark green
                prims.Add(new Prim(Shape.Cone, x, y + h + 0.24f * size, z, 0.44f * size, 0.52f * size, 0.44f * size, leaf));
                prims.Add(new Prim(Shape.Cone, x, y + h + 0.48f * size, z, 0.34f * size, 0.46f * size, 0.34f * size, leaf));
                prims.Add(new Prim(Shape.Cone, x, y + h + 0.70f * size, z, 0.23f * size, 0.40f * size, 0.23f * size, leaf));
            }
            ctx.Add(id, PartKind.Tree, prims);
        }
    }

    /// <summary>The town floats, so every house with open air below it gets a hanging rock root.</summary>
    internal static class Underside
    {
        public static void Build(Context ctx, in Box b)
        {
            var prims = new List<Prim>();
            int open = 0;
            for (int z = 0; z < b.D; z++)
            for (int x = 0; x < b.W; x++)
            {
                int i = b.I + x, k = b.K + z;
                bool clear = true;
                for (int j = b.J - 1; j >= b.J - 6; j--)
                    if (ctx.Occ.Solid(i, j, k))
                    {
                        clear = false;
                        break;
                    }
                if (!clear) continue;
                open++;
                string id = $"{b.Id}:rock{x},{z}";
                // Cells further from the box edge hang deeper.
                int inner = System.Math.Min(System.Math.Min(x, b.W - 1 - x), System.Math.Min(z, b.D - 1 - z));
                float h = (float)(0.5 + 1.6 * ctx.Rnd(id) + inner * 1.2);
                float wide = (float)(1.15 + 0.3 * ctx.Rnd(id, "w"));
                prims.Add(new Prim(Shape.Rock, i + 0.5f, b.J - h / 2, k + 0.5f, wide, h, wide,
                    Hash.Pick(ctx.Look.Rock, ctx.Rnd(id, "c")), (float)(ctx.Rnd(id, "r") * 6.3)));
                if (ctx.Rnd(id, "vine") < 0.18)
                    prims.Add(new Prim(Shape.Box, i + 0.1f, b.J - 0.5f, k + 0.1f, 0.06f, 1f, 0.06f, ctx.Look.Leaves[0]));
            }
            if (open == 0) return;
            // Over the land nothing hangs: only the floor boards, and none at street level.
            if (ctx.Ground)
            {
                if (b.J <= Streets.Level) return;
                prims.Clear();
            }
            prims.Add(new Prim(Shape.Box, b.I + b.W / 2f, b.J - 0.05f, b.K + b.D / 2f,
                b.W + 0.2f, 0.12f, b.D + 0.2f, ctx.Look.Wood));
            ctx.Add(b.Id + ":under", PartKind.Rock, prims);
        }
    }

    /// <summary>Little mossy ledges with a tree, joined to the rock base beside some houses.</summary>
    internal static class Gardens
    {
        public static void Build(Context ctx, in Box b, HashSet<(int, int, int)> seen)
        {
            for (int x = -1; x <= b.W; x++)
            for (int z = -1; z <= b.D; z++)
            {
                bool insideX = x >= 0 && x < b.W, insideZ = z >= 0 && z < b.D;
                if (insideX == insideZ) continue; // not the house itself, and no corners
                // Only beside a house that stands on rock, so the ledge is part of the base.
                int wallI = b.I + System.Math.Max(0, System.Math.Min(b.W - 1, x));
                int wallK = b.K + System.Math.Max(0, System.Math.Min(b.D - 1, z));
                bool onRock = true;
                for (int down = 1; down <= 6 && onRock; down++) onRock = !ctx.Occ.Solid(wallI, b.J - down, wallK);
                if (!onRock) continue;
                int i = b.I + x, j = b.J, k = b.K + z;
                if (!seen.Add((i, j, k))) continue;
                string id = $"garden:{i},{j},{k}";
                if (ctx.Rnd(id) >= 0.12) continue;
                bool free = true;
                for (int up = -4; up <= 3 && free; up++) free = !ctx.Occ.Solid(i, j + up, k);
                if (!free) continue;
                float h = (float)(0.6 + 1.1 * ctx.Rnd(id, "h"));
                ctx.Add(id, PartKind.Rock, new List<Prim>
                {
                    new Prim(Shape.Rock, i + 0.5f, j - h / 2, k + 0.5f, 1.1f, h, 1.1f,
                        Hash.Pick(ctx.Look.Rock, ctx.Rnd(id, "c")), (float)(ctx.Rnd(id, "r") * 6.3)),
                    new Prim(Shape.Cylinder, i + 0.5f, j + 0.02f, k + 0.5f, 1.05f, 0.1f, 1.05f, ctx.Look.Moss)
                });
                Trees.Add(ctx, id + ":tree", i + 0.5f, j + 0.05f, k + 0.5f, (float)(1.1 + ctx.Rnd(id, "size")));
            }
        }
    }
}
