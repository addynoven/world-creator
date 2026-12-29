using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using WorldCreator.Clay;
using WorldCreator.Core;
using WorldCreator.Town;

namespace WorldCreator.Tests
{
    /// <summary>Pointer, levels, pulling up, brush sizes, streets and the tile by tile rebuild.</summary>
    public class BuildingTests
    {
        private static Stroke Slab(float x0, float z0, float x1, float z1, float floor = 0, float height = 2,
            float radius = 2.6f, StrokeMode mode = StrokeMode.Draw)
        {
            Stroke s = Stroke.Slab(mode, radius, new Point3(x0, floor, z0), height);
            s.Points.Add(new Point3(x1, floor, z1));
            s.Heights.Add(height);
            return s;
        }

        private static ClayField Laid(params Stroke[] strokes)
        {
            var clay = new ClayField();
            clay.Load(strokes);
            return clay;
        }

        private static Dictionary<string, string> Text(IEnumerable<Part> parts)
        {
            var map = new Dictionary<string, string>();
            foreach (Part part in parts)
            {
                var text = new StringBuilder(part.Kind.ToString());
                foreach (Prim p in part.Prims)
                    text.Append($"|{p.Shape},{p.X:R},{p.Y:R},{p.Z:R},{p.Sx:R},{p.Sy:R},{p.Sz:R},{p.Ry:R},{p.Color},{p.Glow}");
                map.Add(part.Id, text.ToString()); // a duplicate id throws
            }
            return map;
        }

        private static List<Box> Boxes(ClayField clay, bool ground = true) =>
            TownGenerator.FindBoxes(clay, 9, ground);

        private static int Lowest(List<Box> b) => b.Min(x => x.J) + Config.OriginY;
        private static int Highest(List<Box> b) => b.Max(x => x.J + x.H) + Config.OriginY;

        [Test]
        public void PaintingAnAreaBuildsADistrictInXAndZ()
        {
            var boxes = Boxes(Laid(Slab(-10, -10, 10, -10), Slab(-10, 10, 10, 10), Slab(-10, 0, 10, 0)));
            Assert.Greater(boxes.Max(b => b.I + b.W) - boxes.Min(b => b.I), 18);
            Assert.Greater(boxes.Max(b => b.K + b.D) - boxes.Min(b => b.K), 18);
            Assert.AreEqual(0, Lowest(boxes), "houses stand on the land");
            Assert.AreEqual(2, Highest(boxes), "two storeys, no more");
        }

        [Test]
        public void ARoofStrokeAddsOneLevel()
        {
            var boxes = Boxes(Laid(Slab(-6, 0, 6, 0), Slab(-6, 0, 6, 0, 2, 1)));
            Assert.AreEqual(3, Highest(boxes));
        }

        [Test]
        public void PullingUpMakesATowerAndPullingDownTakesItBack()
        {
            var clay = new ClayField();
            clay.Begin(Stroke.Slab(StrokeMode.Draw, 2.6f, new Point3(0, 0, 0), 2));
            var at = new[] { new Point3(0, 0, 0) };
            clay.Reshape(at, new[] { 9f });
            Assert.AreEqual(9, Highest(Boxes(clay)));
            clay.Reshape(at, new[] { 3f });
            Assert.AreEqual(3, Highest(Boxes(clay)));
            clay.End();
            Assert.IsTrue(clay.Undo());
            Assert.IsNull(clay.Bounds);
            Assert.IsEmpty(Boxes(clay));
            Assert.IsTrue(clay.Redo());
            Assert.AreEqual(3, Highest(Boxes(clay)));
        }

        [Test]
        public void ABiggerBrushBuildsMoreAndKeepsToItsLimits()
        {
            int Cells(float r) => Boxes(Laid(Slab(0, 0, 8, 0, radius: r))).Sum(b => b.W * b.H * b.D);
            Assert.Greater(Cells(Aim.MaxRadius), 2 * Cells(Aim.MinRadius));
            Assert.AreEqual(Aim.MinRadius, Aim.Resize(Aim.MinRadius, -1));
            Assert.AreEqual(Aim.MaxRadius, Aim.Resize(Aim.MaxRadius, 1));
            Assert.AreEqual(3.1f, Aim.Resize(2.6f, 1), 1e-4f);
        }

        [Test]
        public void StraightLinesFollowXOrZ()
        {
            var start = new Point3(1, 0, 1);
            Assert.AreEqual(new Point3(9, 0, 1), Aim.Straight(start, new Point3(9, 0, 4)));
            Assert.AreEqual(new Point3(1, 0, -7), Aim.Straight(start, new Point3(3, 0, -7)));
        }

        [Test]
        public void PullingStaysBetweenOneStoreyAndTheMost()
        {
            Assert.AreEqual(5f, Aim.Pulled(2, 3.2f));
            Assert.AreEqual(1f, Aim.Pulled(2, -9));
            Assert.AreEqual(Aim.MaxHeight, Aim.Pulled(2, 99));
        }

        // One house block: grid cells that are world x 0..3, y 0..1, z 0..3.
        private static bool Block(int i, int j, int k) => i >= 80 && i < 84 && j >= 20 && j < 22 && k >= 80 && k < 84;

        private static Target Look(Point3 from, Point3 to, bool ground = true, float air = 0)
        {
            var way = new Point3(to.X - from.X, to.Y - from.Y, to.Z - from.Z);
            Assert.IsTrue(Aim.Cast(from, way, Block, ground, air, out Target t));
            return t;
        }

        [Test]
        public void ThePointerTellsGroundRoofWallAndAirApart()
        {
            Target land = Look(new Point3(20, 10, 20), new Point3(12, 0, 12));
            Assert.AreEqual((Face.Ground, 0), (land.Face, land.Level));
            Assert.AreEqual(12f, land.Point.X, 0.01f);

            Target roof = Look(new Point3(2, 12, 2.1f), new Point3(2, 2, 2));
            Assert.AreEqual((Face.Roof, 2), (roof.Face, roof.Level));

            Target wall = Look(new Point3(14, 1.6f, 2), new Point3(4, 1.4f, 2));
            Assert.AreEqual((Face.Wall, 1), (wall.Face, wall.Level));
            Assert.AreEqual((1f, 0f), (wall.Nx, wall.Nz));

            Target front = Look(new Point3(2, 0.6f, -9), new Point3(2, 0.5f, 0));
            Assert.AreEqual((Face.Wall, 0, -1f), (front.Face, front.Level, front.Nz));

            Target air = Look(new Point3(30, 20, 30), new Point3(22, 5, 22), false, 5.4f);
            Assert.AreEqual((Face.Air, 5), (air.Face, air.Level));
            Assert.AreEqual(5f, air.Point.Y, 0.01f);
        }

        [Test]
        public void APlanBuildsUpFromRoofsAndOutFromWalls()
        {
            var roof = new Target { Face = Face.Roof, Level = 3 };
            Assert.AreEqual((3f, 1f), (Aim.PlanFor(roof, false, 2).Floor, Aim.PlanFor(roof, false, 2).Height));
            Assert.AreEqual(2f, Aim.PlanFor(roof, true, 2).Floor, "erasing takes the storey under the roof");
            var wall = new Target { Face = Face.Wall, Level = 1, Point = new Point3(4, 1.4f, 2), Nx = 1 };
            Plan plan = Aim.PlanFor(wall, false, 2);
            Assert.AreEqual((1f, 1.4f), (plan.Floor, plan.Sheet));
            Assert.Greater(plan.OffsetX, 0f);
            Assert.AreEqual(0f, plan.OffsetZ);
            var land = new Target { Face = Face.Ground };
            Assert.AreEqual(2f, Aim.PlanFor(land, false, 2).Height);
            Assert.Greater(Aim.PlanFor(land, true, 2).Height, Aim.MaxHeight);
        }

        [Test]
        public void GroundHasNoHangingRockAndHasStreetsWithDoors()
        {
            ClayField clay = Laid(Slab(-12, -6, 12, -6), Slab(-12, 6, 12, 6));
            var parts = TownGenerator.Generate(clay, 9, null, true);
            Assert.IsFalse(parts.Any(p => p.Prims.Any(x => x.Shape == Shape.Rock)));
            Assert.IsTrue(parts.Any(p => p.Kind == PartKind.Paving));
            Assert.IsTrue(parts.Any(p => p.Kind == PartKind.Lantern));
            Assert.IsTrue(parts.Any(p => p.Kind == PartKind.Door && p.Prims[0].Y < -Config.OriginY + 1));
            Assert.IsTrue(TownGenerator.Generate(clay, 9).Any(p => p.Prims.Any(x => x.Shape == Shape.Rock)));
        }

        [Test]
        public void NothingStandsInTheMiddleOfAStreet()
        {
            ClayField clay = Laid(Slab(-20, -5, 20, -5), Slab(-20, 5, 20, 5));
            for (int seed = 1; seed <= 6; seed++)
                foreach (Part part in TownGenerator.Generate(clay, seed, null, true))
                {
                    if (part.Kind != PartKind.Tree && part.Kind != PartKind.Well && part.Kind != PartKind.Bench &&
                        part.Kind != PartKind.Lantern || !part.Id.StartsWith("street:")) continue;
                    Prim p = part.Prims[0];
                    // The street runs along x between the two rows, around z = 0.
                    Assert.IsFalse(p.X > -18 - Config.OriginX && p.X < 18 - Config.OriginX &&
                                   System.Math.Abs(p.Z + Config.OriginZ) < 0.9f, $"seed {seed}: {part.Id}");
                }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TileByTileIsTheSameAsFromScratch(bool ground)
        {
            var clay = new ClayField();
            var builder = new TownBuilder();
            var random = new System.Random(5);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

            void Check(string when)
            {
                var kept = Text(builder.Update(clay, 9, ground, clay.TakeDirty()));
                var fresh = Text(TownGenerator.Generate(clay, 9, null, ground));
                // Key by key: NUnit's collection compare takes minutes on a town.
                Assert.AreEqual(fresh.Count, kept.Count, when);
                foreach (var part in fresh)
                {
                    Assert.IsTrue(kept.TryGetValue(part.Key, out string mine), when + ": lost " + part.Key);
                    if (mine != part.Value) Assert.AreEqual(part.Value, mine, when + ": " + part.Key);
                }
            }

            for (int n = 0; n < 10; n++)
            {
                var mode = n % 5 == 4 ? StrokeMode.Erase : StrokeMode.Draw;
                clay.Begin(Slab(R(-18, 18), R(-18, 18), R(-18, 18), R(-18, 18), random.Next(0, 3), random.Next(1, 5),
                    R(1.5f, 3.5f), mode));
                Check("stroke " + n);
                clay.End();
                if (n % 4 != 3) continue;
                clay.Undo();
                Check("undo " + n);
                clay.Redo();
                Check("redo " + n);
            }
            clay.Begin(new Stroke(StrokeMode.Draw, 2, 2.6f, new Point3(30, 0, 0), new Point3(40, 2, 0)));
            clay.End();
            Check("an upright sheet");
            while (clay.Undo()) { }
            Check("all taken back");
            Assert.AreEqual(0, builder.Houses);
        }

        [Test]
        public void TheGroundAndSlabsAreSavedAndOldSavesFloat()
        {
            var save = new Save { Seed = 4, Ground = true };
            save.Strokes.Add(Slab(-3, 1.25f, 4, 2, 1, 7, 3.5f, StrokeMode.Erase));
            Save back = Save.Read(save.Write());
            Assert.IsTrue(back.Ground);
            Assert.IsTrue(back.Strokes[0].IsSlab);
            Assert.AreEqual(save.Write(), back.Write());

            Save old = Save.Read("worldcreator 1\nseed 9\nstroke D 2 2.6 0 0 0 4 0 0\nend\n");
            Assert.IsFalse(old.Ground);
            Assert.IsFalse(old.Strokes[0].IsSlab);
        }
    }
}
