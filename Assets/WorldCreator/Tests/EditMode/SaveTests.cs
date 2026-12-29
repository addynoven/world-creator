using System.IO;
using NUnit.Framework;
using WorldCreator.Clay;
using WorldCreator.Core;
using WorldCreator.Town;

namespace WorldCreator.Tests
{
    public class SaveTests
    {
        private string folder, path;

        [SetUp]
        public void Folder()
        {
            folder = Path.Combine(Path.GetTempPath(), "wc-save-" + Path.GetRandomFileName());
            path = Path.Combine(folder, "town.txt");
        }

        [TearDown]
        public void Clear()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private static ClayField Drawn()
        {
            var clay = new ClayField();
            clay.Begin(new Stroke(StrokeMode.Draw, 2, Config.BrushRadius, new Point3(-6, 0, 0)));
            for (int i = 1; i <= 10; i++) clay.Extend(new Point3(-6 + i * 1.3f, i * 0.21f, 0));
            clay.Begin(new Stroke(StrokeMode.Erase, 2, Config.BrushRadius, new Point3(0, 1, 0)));
            clay.End();
            return clay;
        }

        [Test]
        public void TheSameTownAndSpotComeBack()
        {
            ClayField clay = Drawn();
            var spot = new SavedSpot { X = 1.25f, Y = 3.0151f, Z = -0.5f, Yaw = 123.4f, Pitch = -12f, Facing = 90f, Flying = true };
            new Save { Seed = 41, Strokes = clay.Strokes(), Spot = spot }.ToFile(path);
            Save back = Save.FromFile(path);

            Assert.AreEqual(41, back.Seed);
            Assert.AreEqual(spot, back.Spot.Value);
            var again = new ClayField();
            again.Load(back.Strokes);
            var before = TownGenerator.Generate(clay, 41);
            var after = TownGenerator.Generate(again, back.Seed);
            Assert.Greater(before.Count, 0);
            Assert.AreEqual(before.Count, after.Count);
            for (int i = 0; i < before.Count; i++) Assert.AreEqual(before[i].ContentHash(), after[i].ContentHash());
            Assert.IsFalse(File.Exists(path + ".new"));
        }

        [Test]
        public void SavingAgainReplacesTheOldOne()
        {
            new Save { Seed = 1 }.ToFile(path);
            new Save { Seed = 2 }.ToFile(path);
            Assert.AreEqual(2, Save.FromFile(path).Seed);
        }

        [Test]
        public void NoFileIsAnEmptySky() => Assert.IsNull(Save.FromFile(path));

        [TestCase("")]
        [TestCase("something else")]
        [TestCase("worldcreator 1\nseed 9\nstroke D 2 2.6 0 0 0\n")] // cut short
        [TestCase("worldcreator 1\nseed x\nend\n")]
        [TestCase("worldcreator 1\nseed 9\nstroke D 7 2.6 0 0 0\nend\n")]
        [TestCase("worldcreator 1\nseed 9\nstroke D 2 2.6 NaN 0 0\nend\n")]
        public void ABrokenFileIsKeptAsideAndNothingCrashes(string content)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(path, content);
            Assert.IsNull(Save.FromFile(path));
            Assert.IsFalse(File.Exists(path));
            Assert.AreEqual(content, File.ReadAllText(path + ".broken"));
        }
    }
}
