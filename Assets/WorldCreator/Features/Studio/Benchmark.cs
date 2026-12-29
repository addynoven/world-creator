using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using WorldCreator.Core;

namespace WorldCreator.Studio
{
    /// <summary>
    /// Started only by <c>-benchmark folder</c>: draws a town, orbits it, keeps drawing, writes the
    /// frame times and two pictures, then quits.
    /// </summary>
    internal sealed class Benchmark : MonoBehaviour
    {
        private const int Houses = 100;
        private StudioScreen studio;
        private string folder;

        public static void StartIfAsked(StudioScreen studio)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-benchmark");
            if (at < 0 || at + 1 >= args.Length) return;
            var run = studio.gameObject.AddComponent<Benchmark>();
            run.studio = studio;
            run.folder = args[at + 1];
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            yield return new WaitForSeconds(1f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "empty.png"));
            yield return new WaitForSeconds(0.5f);

            // Short strokes, one under the other, until the town is big enough.
            for (int n = 0; studio.HouseCount < Houses && n < 24; n++)
            {
                float x = n % 2 == 0 ? -18f : 2f, y = -6f + n / 2 * 4f;
                var stroke = new Stroke(StrokeMode.Draw, 2, Config.BrushRadius, new Point3(x, y, 0));
                studio.Clay.Begin(stroke);
                for (int i = 1; i <= 8; i++) studio.Clay.Extend(new Point3(x + i * 1.2f, y, 0));
                studio.Clay.End();
                studio.Rebuild();
            }
            string result = $"screen {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}\n" +
                            $"town: {studio.HouseCount} houses, {studio.PartCount} parts\n";
            yield return new WaitForSeconds(3f);

            var frames = new List<float>();
            for (float t = 0; t < 6f; t += Time.unscaledDeltaTime)
            {
                studio.Orbit.Turn(new Vector2(Mathf.Sin(t) * 3f, 0));
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
            }
            result += "orbiting: " + Summary(frames) + "\n";

            frames.Clear();
            var drag = new Stroke(StrokeMode.Draw, 2, Config.BrushRadius, new Point3(20, -6, 0));
            studio.Clay.Begin(drag);
            float since = 0f, rebuild = 0f;
            int added = 0;
            while (added < 40)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
                since += Time.unscaledDeltaTime;
                if (since < 0.1f) continue;
                since = 0f;
                added++;
                studio.Clay.Extend(new Point3(20 + added * 0.6f, -6 + added * 0.3f, 0));
                studio.Rebuild();
                rebuild = Mathf.Max(rebuild, studio.LastRebuildMs);
            }
            studio.Clay.End();
            result += $"while drawing: {Summary(frames)}, slowest rebuild {rebuild:F1} ms\n";

            yield return new WaitForSeconds(2f);
            // The sky all round, from among the roofs, looking a little up.
            var shot = new Snapshot(960, 540);
            for (int way = 0; way < 8; way++)
            {
                studio.Orbit.Place(way * 45f, -6f, 46f, Vector3.zero);
                shot.Save(studio.Orbit.Camera, Path.Combine(folder, $"sky{way}.png"));
            }
            studio.Orbit.Place(-24f, 14f, 46f, Vector3.zero);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "benchmark.png"));
            yield return new WaitForSeconds(1f);
            File.WriteAllText(Path.Combine(folder, "benchmark.txt"), result);
            Debug.Log(result);
            Application.Quit();
        }

        private static string Summary(List<float> ms)
        {
            ms.Sort();
            float sum = 0f;
            foreach (float m in ms) sum += m;
            float mean = sum / ms.Count, slow = ms[(int)(ms.Count * 0.99f)];
            return $"{1000f / mean:F0} fps mean, 99th percentile frame {slow:F1} ms, worst {ms[ms.Count - 1]:F1} ms";
        }
    }
}
