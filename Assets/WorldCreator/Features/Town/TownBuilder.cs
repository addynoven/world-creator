using System;
using System.Collections.Generic;
using WorldCreator.Clay;
using WorldCreator.Core;

namespace WorldCreator.Town
{
    /// <summary>
    /// The same town as <see cref="TownGenerator.Generate"/>, kept up to date: only the tiles of lots a
    /// change touched are looked at again, and only the houses near a changed one are dressed again.
    /// </summary>
    public sealed class TownBuilder
    {
        private const int Tx = Config.TileX, Ty = Config.TileY, Tz = Config.TileZ;

        private sealed class Tile
        {
            public readonly List<int> Slots = new List<int>();
            public List<Part> Parts = new List<Part>();
        }

        private readonly Dictionary<(int, int, int), Tile> tiles = new Dictionary<(int, int, int), Tile>();
        private readonly Dictionary<(int, int), List<Part>> streets = new Dictionary<(int, int), List<Part>>();
        /// <summary>Every house, by the number it has in <see cref="occupied"/> (less one).</summary>
        private readonly List<Box> boxes = new List<Box>();
        private readonly Stack<int> free = new Stack<int>();
        private readonly Occupancy occupied = new Occupancy(0, 0, 0, Config.Nx, Config.Ny, Config.Nz);
        private int seed;
        private bool ground, started;

        /// <summary>How many houses stand.</summary>
        public int Houses => boxes.Count - free.Count;

        /// <summary>The number of the house in a cell plus one, or 0.</summary>
        public bool Solid(int i, int j, int k) => occupied.Solid(i, j, k);

        /// <param name="dirty">The cells changed since the last call (<see cref="ClayField.TakeDirty"/>).</param>
        public List<Part> Update(ClayField clay, int newSeed, bool onGround, CellBounds? dirty)
        {
            if (!started || newSeed != seed || onGround != ground)
            {
                Clear();
                seed = newSeed;
                ground = onGround;
                started = true;
                dirty = clay.Bounds;
            }

            var redress = new HashSet<(int, int, int)>();
            var repave = new HashSet<(int, int)>();
            if (dirty is CellBounds d)
                for (int ty = d.J0 / Ty; ty <= d.J1 / Ty; ty++)
                for (int tz = d.K0 / Tz; tz <= d.K1 / Tz; tz++)
                for (int tx = d.I0 / Tx; tx <= d.I1 / Tx; tx++)
                    Refill(clay, (tx, ty, tz), redress, repave);

            var ctx = new Context { Seed = seed, Look = Look.Ember, Occ = occupied, Ground = ground };
            var gardens = new HashSet<(int, int, int)>();
            foreach (var key in redress)
            {
                if (!tiles.TryGetValue(key, out Tile tile)) continue;
                ctx.Parts.Clear();
                gardens.Clear();
                foreach (int slot in tile.Slots)
                {
                    Box box = boxes[slot];
                    House.Build(ctx, box);
                    Roofs.Build(ctx, box);
                    Underside.Build(ctx, box);
                    if (!ground) Gardens.Build(ctx, box, gardens);
                }
                tile.Parts = new List<Part>(ctx.Parts);
            }
            if (ground)
                foreach ((int tx, int tz) in repave)
                {
                    ctx.Parts.Clear();
                    Streets.BuildTile(ctx, tx, tz);
                    if (ctx.Parts.Count == 0) streets.Remove((tx, tz));
                    else streets[(tx, tz)] = new List<Part>(ctx.Parts);
                }

            return Gather(ctx);
        }

        private void Clear()
        {
            foreach (Box b in boxes) Mark(b, 0);
            boxes.Clear();
            free.Clear();
            tiles.Clear();
            streets.Clear();
        }

        private void Mark(in Box b, int number) => occupied.Fill(b, number);

        private readonly List<Box> found = new List<Box>();

        private void Refill(ClayField clay, (int x, int y, int z) key, HashSet<(int, int, int)> redress,
            HashSet<(int, int)> repave)
        {
            found.Clear();
            TownGenerator.TileBoxes(clay, seed, key.x, key.y, key.z, ground, found);
            tiles.TryGetValue(key, out Tile tile);
            if (Same(tile, found)) return;

            if (tile == null) tiles[key] = tile = new Tile();
            foreach (int slot in tile.Slots)
            {
                Mark(boxes[slot], 0);
                boxes[slot] = default;
                free.Push(slot);
            }
            tile.Slots.Clear();
            foreach (Box box in found)
            {
                int slot = free.Count > 0 ? free.Pop() : boxes.Count;
                if (slot == boxes.Count) boxes.Add(box);
                else boxes[slot] = box;
                Mark(box, slot + 1);
                tile.Slots.Add(slot);
            }
            if (found.Count == 0) tiles.Remove(key);

            // A house looks at most a tile away: walls four cells out, rock and ledges six cells down.
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                redress.Add((key.x + dx, key.y + dy, key.z + dz));
            if (!ground) return;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                if (key.x + dx >= 0 && key.z + dz >= 0)
                    repave.Add((key.x + dx, key.z + dz));
        }

        private bool Same(Tile tile, List<Box> now)
        {
            if (tile == null) return now.Count == 0;
            if (tile.Slots.Count != now.Count) return false;
            for (int n = 0; n < now.Count; n++)
                if (boxes[tile.Slots[n]].Id != now[n].Id)
                    return false;
            // The same id may be a different shape.
            for (int n = 0; n < now.Count; n++)
            {
                Box a = boxes[tile.Slots[n]], b = now[n];
                if (a.I != b.I || a.J != b.J || a.K != b.K || a.W != b.W || a.H != b.H || a.D != b.D) return false;
            }
            return true;
        }

        private List<Part> Gather(Context ctx)
        {
            var parts = new List<Part>();
            // Two houses may both ask for the ledge between them.
            var ledges = new HashSet<string>();
            int i0 = int.MaxValue, j0 = int.MaxValue, k0 = int.MaxValue, i1 = 0, j1 = 0, k1 = 0;
            foreach (Tile tile in tiles.Values)
            {
                foreach (Part part in tile.Parts)
                    if (!part.Id.StartsWith("garden:", StringComparison.Ordinal) || ledges.Add(part.Id))
                        parts.Add(part);
                foreach (int slot in tile.Slots)
                {
                    Box b = boxes[slot];
                    i0 = Math.Min(i0, b.I);
                    j0 = Math.Min(j0, b.J);
                    k0 = Math.Min(k0, b.K);
                    i1 = Math.Max(i1, b.I + b.W);
                    j1 = Math.Max(j1, b.J + b.H);
                    k1 = Math.Max(k1, b.K + b.D);
                }
            }
            if (i0 == int.MaxValue) return parts;
            ctx.Parts.Clear();
            Bridges.Build(ctx, boxes, i0, j0, k0, i1 - i0, j1 - j0, k1 - k0);
            parts.AddRange(ctx.Parts);
            if (ground)
                foreach (List<Part> tile in streets.Values)
                    parts.AddRange(tile);
            return parts;
        }
    }
}
