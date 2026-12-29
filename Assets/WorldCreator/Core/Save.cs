using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace WorldCreator.Core
{
    /// <summary>Where the walker last was, as plain numbers.</summary>
    public struct SavedSpot
    {
        public float X, Y, Z, Yaw, Pitch, Facing;
        public bool Flying;
    }

    /// <summary>
    /// Everything that makes a town again: the seed and the strokes, plus the walker's spot. One small
    /// text file. A new one is written beside the old and then put in its place; one that cannot be read
    /// is moved aside, never deleted.
    /// </summary>
    public sealed class Save
    {
        private const string Head = "worldcreator 1";
        private static readonly CultureInfo Plain = CultureInfo.InvariantCulture;

        public int Seed;
        /// <summary>Saves from before there was ground say nothing: those towns float.</summary>
        public bool Ground;
        public List<Stroke> Strokes = new List<Stroke>();
        public SavedSpot? Spot;

        public string Write()
        {
            var text = new StringBuilder(Head).Append('\n');
            text.Append("seed ").Append(Seed.ToString(Plain)).Append('\n');
            text.Append("ground ").Append(Ground ? '1' : '0').Append('\n');
            foreach (Stroke s in Strokes)
            {
                text.Append(s.IsSlab ? "slab " : "stroke ").Append(s.Mode == StrokeMode.Erase ? 'E' : 'D');
                if (!s.IsSlab) text.Append(' ').Append(s.Axis);
                text.Append(' ').Append(Number(s.Radius));
                for (int i = 0; i < s.Points.Count; i++)
                {
                    Point3 p = s.Points[i];
                    text.Append(' ').Append(Number(p.X)).Append(' ').Append(Number(p.Y)).Append(' ').Append(Number(p.Z));
                    if (s.IsSlab) text.Append(' ').Append(Number(s.Heights[i]));
                }
                text.Append('\n');
            }
            if (Spot is SavedSpot at)
                text.Append("spot ").Append(string.Join(" ", Number(at.X), Number(at.Y), Number(at.Z), Number(at.Yaw),
                    Number(at.Pitch), Number(at.Facing), at.Flying ? "1" : "0")).Append('\n');
            return text.Append("end\n").ToString();
        }

        /// <summary>Throws <see cref="FormatException"/> on anything that is not a whole save.</summary>
        public static Save Read(string text)
        {
            string[] lines = text.Split('\n');
            if (lines[0] != Head) throw new FormatException("not a save");
            var save = new Save();
            bool seeded = false;
            for (int n = 1; n < lines.Length; n++)
            {
                string[] w = lines[n].Split(' ');
                switch (w[0])
                {
                    case "end":
                        return seeded ? save : throw new FormatException("no seed");
                    case "seed" when w.Length == 2:
                        save.Seed = int.Parse(w[1], Plain);
                        seeded = true;
                        break;
                    case "stroke" when w.Length >= 7 && (w.Length - 4) % 3 == 0 && (w[1] == "D" || w[1] == "E"):
                        int axis = int.Parse(w[2], Plain);
                        if (axis < 0 || axis > 2) throw new FormatException("axis");
                        float radius = Value(w[3]);
                        if (radius <= 0f || radius > 20f) throw new FormatException("radius");
                        var stroke = new Stroke(w[1] == "E" ? StrokeMode.Erase : StrokeMode.Draw, axis, radius);
                        for (int i = 4; i < w.Length; i += 3)
                            stroke.Points.Add(new Point3(Value(w[i]), Value(w[i + 1]), Value(w[i + 2])));
                        save.Strokes.Add(stroke);
                        break;
                    case "ground" when w.Length == 2 && (w[1] == "0" || w[1] == "1"):
                        save.Ground = w[1] == "1";
                        break;
                    case "slab" when w.Length >= 7 && (w.Length - 3) % 4 == 0 && (w[1] == "D" || w[1] == "E"):
                        float wide = Value(w[2]);
                        if (wide <= 0f || wide > 20f) throw new FormatException("radius");
                        var slab = new Stroke(w[1] == "E" ? StrokeMode.Erase : StrokeMode.Draw, 1, wide)
                        {
                            Heights = new List<float>()
                        };
                        for (int i = 3; i < w.Length; i += 4)
                        {
                            slab.Points.Add(new Point3(Value(w[i]), Value(w[i + 1]), Value(w[i + 2])));
                            slab.Heights.Add(Value(w[i + 3]));
                        }
                        save.Strokes.Add(slab);
                        break;
                    case "spot" when w.Length == 8:
                        save.Spot = new SavedSpot
                        {
                            X = Value(w[1]), Y = Value(w[2]), Z = Value(w[3]), Yaw = Value(w[4]), Pitch = Value(w[5]),
                            Facing = Value(w[6]), Flying = w[7] == "1"
                        };
                        break;
                    default:
                        throw new FormatException("unknown line " + n);
                }
            }
            throw new FormatException("cut short");
        }

        public void ToFile(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string fresh = path + ".new";
            File.WriteAllText(fresh, Write());
            if (File.Exists(path)) File.Replace(fresh, path, null);
            else File.Move(fresh, path);
        }

        /// <summary>Null when there is no file, or a bad one (which is then kept aside as .broken).</summary>
        public static Save FromFile(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                return Read(File.ReadAllText(path));
            }
            catch (Exception e) when (e is FormatException || e is OverflowException || e is IOException ||
                                      e is UnauthorizedAccessException)
            {
                SetAside(path);
                return null;
            }
        }

        private static void SetAside(string path)
        {
            try
            {
                string aside = path + ".broken";
                for (int n = 2; File.Exists(aside); n++) aside = path + ".broken" + n;
                File.Move(path, aside);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // It stays where it is; the next save replaces it.
            }
        }

        private static string Number(float v) => v.ToString("R", Plain);

        private static float Value(string s)
        {
            float v = float.Parse(s, NumberStyles.Float, Plain);
            // Far outside anything that can be drawn or walked means the file is damaged.
            if (!(v > -10000f && v < 10000f)) throw new FormatException("number out of range");
            return v;
        }
    }
}
