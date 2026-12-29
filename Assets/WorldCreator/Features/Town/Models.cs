using System.Collections.Generic;

namespace WorldCreator.Town
{
    /// <summary>Primitive shapes the renderer knows how to draw.</summary>
    public enum Shape
    {
        Box,
        Gable,
        Pyramid,
        Cylinder,
        Cone,
        Rock,
        Ball
    }

    /// <summary>One coloured, scaled, y-rotated primitive. Positions are in cell space.</summary>
    public readonly struct Prim
    {
        public readonly Shape Shape;
        public readonly float X, Y, Z, Sx, Sy, Sz, Ry;
        /// <summary>0xRRGGBB.</summary>
        public readonly int Color;
        /// <summary>Lit windows and lamps ignore shading.</summary>
        public readonly bool Glow;

        public Prim(Shape shape, float x, float y, float z, float sx, float sy, float sz, int color,
            float ry = 0f, bool glow = false)
        {
            Shape = shape;
            X = x;
            Y = y;
            Z = z;
            Sx = sx;
            Sy = sy;
            Sz = sz;
            Ry = ry;
            Color = color;
            Glow = glow;
        }
    }

    public enum PartKind
    {
        Wall,
        Window,
        Door,
        Trim,
        Roof,
        Chimney,
        Balcony,
        Stair,
        Bridge,
        Tree,
        Rock,
        Lantern,
        Paving,
        Bench,
        Well
    }

    /// <summary>A named group of primitives, e.g. a balcony = slab + railing + pot.</summary>
    public sealed class Part
    {
        public readonly string Id;
        public readonly PartKind Kind;
        public readonly List<Prim> Prims;

        public Part(string id, PartKind kind, List<Prim> prims)
        {
            Id = id;
            Kind = kind;
            Prims = prims;
        }

        /// <summary>Changes whenever any primitive changes.</summary>
        public int ContentHash() => hashed ?? (hashed = Sum()).Value;

        private int? hashed;

        private int Sum()
        {
            unchecked
            {
                int h = 17;
                foreach (Prim p in Prims)
                {
                    h = h * 31 + (int)p.Shape;
                    h = h * 31 + p.X.GetHashCode();
                    h = h * 31 + p.Y.GetHashCode();
                    h = h * 31 + p.Z.GetHashCode();
                    h = h * 31 + p.Sx.GetHashCode();
                    h = h * 31 + p.Sy.GetHashCode();
                    h = h * 31 + p.Sz.GetHashCode();
                    h = h * 31 + p.Ry.GetHashCode();
                    h = h * 31 + p.Color;
                    h = h * 31 + (p.Glow ? 1 : 0);
                }
                return h;
            }
        }
    }

    /// <summary>A house body: an axis-aligned box of cells.</summary>
    public readonly struct Box
    {
        public readonly string Id;
        public readonly int I, J, K, W, H, D;

        public Box(string id, int i, int j, int k, int w, int h, int d)
        {
            Id = id;
            I = i;
            J = j;
            K = k;
            W = w;
            H = h;
            D = d;
        }
    }
}
