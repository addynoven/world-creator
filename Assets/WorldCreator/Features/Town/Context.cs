using System.Collections.Generic;
using WorldCreator.Core;

namespace WorldCreator.Town
{
    /// <summary>Which house box (if any) fills each cell, so rules can ask "what is next to me?".</summary>
    internal sealed class Occupancy
    {
        public readonly int I0, J0, K0, Ni, Nj, Nk;
        private readonly int[] cells;

        public Occupancy(int i0, int j0, int k0, int ni, int nj, int nk)
        {
            I0 = i0;
            J0 = j0;
            K0 = k0;
            Ni = ni;
            Nj = nj;
            Nk = nk;
            cells = new int[ni * nj * nk];
        }

        private bool Inside(int i, int j, int k) =>
            i >= I0 && j >= J0 && k >= K0 && i < I0 + Ni && j < J0 + Nj && k < K0 + Nk;

        private int Index(int i, int j, int k) => ((j - J0) * Nk + (k - K0)) * Ni + (i - I0);

        /// <summary>Box number + 1 at the cell, or 0 when empty or outside.</summary>
        public int At(int i, int j, int k) => Inside(i, j, k) ? cells[Index(i, j, k)] : 0;

        public bool Solid(int i, int j, int k) => At(i, j, k) > 0;

        public void Fill(in Box b, int number)
        {
            for (int j = b.J; j < b.J + b.H; j++)
            for (int k = b.K; k < b.K + b.D; k++)
            for (int i = b.I; i < b.I + b.W; i++)
                if (Inside(i, j, k)) cells[Index(i, j, k)] = number;
        }
    }

    /// <summary>Everything a rule needs: seed, palette, what is where, and a place to put parts.</summary>
    internal sealed class Context
    {
        public int Seed;
        public Look Look;
        public Occupancy Occ;
        /// <summary>The town stands on the land instead of floating.</summary>
        public bool Ground;
        public readonly List<Part> Parts = new List<Part>();

        /// <summary>Random number for a named decision, stable for a given seed.</summary>
        public double Rnd(string id) => Hash.Seeded(Seed).Add(id).Unit;

        public double Rnd(string id, string name) => Hash.Seeded(Seed).Add(id).Add(name).Unit;

        public void Add(string id, PartKind kind, List<Prim> prims)
        {
            if (prims.Count > 0) Parts.Add(new Part(id, kind, prims));
        }
    }
}
