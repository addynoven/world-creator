using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using WorldCreator.Clay;
using WorldCreator.Core;
using WorldCreator.Town;

namespace WorldCreator.Tests
{
    public class TownTests
    {
        private static Stroke Line(StrokeMode mode, float from, float to, float z = 0f) =>
            new Stroke(mode, 2, 2.6f, new Point3(from, 0, z), new Point3(to, 0, z));

        private static ClayField Clay(params Stroke[] strokes)
        {
            var clay = new ClayField();
            foreach (Stroke s in strokes)
            {
                clay.Begin(s);
                clay.End();
            }
            return clay;
        }

        /// <summary>Every part as text, so towns can be compared exactly.</summary>
        private static Dictionary<string, string> Snapshot(ClayField clay, int seed)
        {
            var map = new Dictionary<string, string>();
            foreach (Part part in TownGenerator.Generate(clay, seed))
            {
                var text = new StringBuilder(part.Kind.ToString());
                foreach (Prim p in part.Prims)
                    text.Append($"|{p.Shape},{p.X:R},{p.Y:R},{p.Z:R},{p.Sx:R},{p.Sy:R},{p.Sz:R},{p.Ry:R},{p.Color},{p.Glow}");
                map.Add(part.Id, text.ToString()); // Add throws on a duplicate id
            }
            return map;
        }

        private static int BuiltCells(ClayField clay, int seed) =>
            TownGenerator.FindBoxes(clay, seed).Sum(b => b.W * b.H * b.D);

        [Test]
        public void HashMatchesCloudTown()
        {
            // Printed by Cloud Town's core/hash.ts (hash32) for the same arguments.
            Assert.AreEqual(4064903719u, Hash.Seeded(9).Add("abc").Value);
            Assert.AreEqual(3720468248u, Hash.Start().Add("x").Add(-3.5).Value);
            Assert.AreEqual(624324259u, Hash.Seeded(1234567).Add("0,0,0,4x2x4").Add("bias").Value);
        }

        [Test]
        public void StrokeGrowsHousesWithDetails()
        {
            var kinds = new HashSet<PartKind>(
                TownGenerator.Generate(Clay(Line(StrokeMode.Draw, -14, 14)), 9).Select(p => p.Kind));
            foreach (PartKind kind in new[]
                     { PartKind.Wall, PartKind.Roof, PartKind.Window, PartKind.Door, PartKind.Balcony,
                       PartKind.Stair, PartKind.Tree, PartKind.Rock })
                Assert.Contains(kind, kinds.ToList());
        }

        [Test]
        public void SameStrokesAndSeedGiveTheSameTown()
        {
            var a = Snapshot(Clay(Line(StrokeMode.Draw, -8, 8)), 9);
            var b = Snapshot(Clay(Line(StrokeMode.Draw, -8, 8)), 9);
            CollectionAssert.AreEquivalent(a, b);
            CollectionAssert.AreNotEquivalent(a, Snapshot(Clay(Line(StrokeMode.Draw, -8, 8)), 10));
        }

        [Test]
        public void DrawingElsewhereChangesNothingAlreadyThere()
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                ClayField clay = Clay(Line(StrokeMode.Draw, -30, -16), Line(StrokeMode.Draw, -11, -6));
                var before = Snapshot(clay, seed);
                clay.Begin(Line(StrokeMode.Draw, 20, 34, 25));
                clay.End();
                var after = Snapshot(clay, seed);
                foreach (var part in before)
                {
                    Assert.IsTrue(after.ContainsKey(part.Key), $"seed {seed}: lost {part.Key}");
                    Assert.AreEqual(part.Value, after[part.Key], $"seed {seed}: changed {part.Key}");
                }
                Assert.Greater(after.Count, before.Count);
            }
        }

        [Test]
        public void UndoAndRedoGiveBackExactlyTheSameTown()
        {
            ClayField clay = Clay(Line(StrokeMode.Draw, -12, 4));
            var first = Snapshot(clay, 9);
            clay.Begin(Line(StrokeMode.Draw, 0, 12)); // overlaps, so the clay melts together
            clay.Extend(new Point3(12, 6, 0));
            clay.End();
            var second = Snapshot(clay, 9);

            Assert.IsTrue(clay.Undo());
            CollectionAssert.AreEquivalent(first, Snapshot(clay, 9));
            Assert.IsTrue(clay.Redo());
            CollectionAssert.AreEquivalent(second, Snapshot(clay, 9));
            clay.Undo();
            clay.Undo();
            Assert.IsNull(clay.Bounds);
            Assert.IsEmpty(TownGenerator.Generate(clay, 9));
            Assert.IsFalse(clay.Undo());
        }

        [Test]
        public void EraseCarvesAndUndoRestores()
        {
            ClayField clay = Clay(Line(StrokeMode.Draw, -12, 12));
            int before = BuiltCells(clay, 9);
            var town = Snapshot(clay, 9);
            clay.Begin(Line(StrokeMode.Erase, -4, 4));
            clay.End();
            Assert.Less(BuiltCells(clay, 9), before);
            Assert.IsEmpty(TownGenerator.FindBoxes(clay, 9)
                .Where(b => b.I - 80 < 1 && b.I + b.W - 80 > -1 && b.J - 20 <= 0 && b.J + b.H - 20 > 0
                            && b.K - 80 <= 0 && b.K + b.D - 80 > 0), "the middle of the eraser is empty");
            clay.Undo();
            CollectionAssert.AreEquivalent(town, Snapshot(clay, 9));
        }

        [Test]
        public void NewStrokeForgetsRedo()
        {
            ClayField clay = Clay(Line(StrokeMode.Draw, -5, 5));
            clay.Undo();
            Assert.IsTrue(clay.CanRedo);
            clay.Begin(Line(StrokeMode.Draw, 8, 12));
            Assert.IsFalse(clay.CanRedo);
        }

        [Test]
        public void HouseBodiesNeverOverlap()
        {
            var cells = new HashSet<(int, int, int)>();
            foreach (Box b in TownGenerator.FindBoxes(Clay(Line(StrokeMode.Draw, -10, 10)), 3))
                for (int x = 0; x < b.W; x++)
                for (int y = 0; y < b.H; y++)
                for (int z = 0; z < b.D; z++)
                    Assert.IsTrue(cells.Add((b.I + x, b.J + y, b.K + z)));
            Assert.IsNotEmpty(cells);
        }

        [Test]
        public void BridgesJoinNearbyTowns()
        {
            ClayField clay = Clay(Line(StrokeMode.Draw, -12, -7), Line(StrokeMode.Draw, 2, 7));
            Assert.IsTrue(Enumerable.Range(1, 8).Any(seed =>
                TownGenerator.Generate(clay, seed).Any(p => p.Kind == PartKind.Bridge)));
        }

        [Test]
        public void OnlyChangedChunksAreRebuilt()
        {
            var layout = new TownLayout();
            ClayField clay = Clay(Line(StrokeMode.Draw, -30, -16));
            var first = layout.Update(TownGenerator.Generate(clay, 9), 0f);
            Assert.IsNotEmpty(first);
            Assert.IsEmpty(layout.Update(TownGenerator.Generate(clay, 9), 1f));
            clay.Begin(Line(StrokeMode.Draw, 20, 34, 25));
            clay.End();
            var third = layout.Update(TownGenerator.Generate(clay, 9), 2f);
            Assert.IsNotEmpty(third);
            CollectionAssert.IsEmpty(third.Keys.Intersect(first.Keys));
            // Old parts keep their birth time, so they do not grow again.
            Assert.IsTrue(third.Values.SelectMany(v => v).All(g => g.Birth >= 2f));
        }
    }
}
