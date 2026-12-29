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
        private const int Houses = 1000;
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
            Camera camera = studio.Orbit.Camera;
            camera.enabled = false;
            var shot = new Snapshot(1920, 1080);
            // Waiting for one pixel back makes the frame time hold the drawing on the graphics card too.
            var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
            void Render()
            {
                var target = RenderTexture.GetTemporary(1920, 1080, 24);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                RenderTexture.active = null;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
            }

            studio.Orbit.Place(-24f, 32f, 120f, Vector3.zero);
            yield return new WaitForSeconds(1f);
            // Rows of streets until the city is big enough.
            float started = Time.realtimeSinceStartup;
            for (int n = 0; studio.HouseCount < Houses && n < 60; n++)
            {
                float z = -54f + n / 4 * 9f, x = -60f + n % 4 * 31f;
                Lay(studio.Clay, new Point3(x, 0, z), new Point3(x + 26f, 0, z), 3.5f, n % 7 == 3 ? 5 : 2);
                studio.Rebuild();
            }
            // Towers in the middle, so the city has a skyline.
            foreach (var (tx, tz, tall) in new[] { (-6, -30, 14), (10, -24, 10), (2, -40, 18), (24, -38, 9), (-24, -18, 8) })
            {
                Lay(studio.Clay, new Point3(tx, 0, tz), new Point3(tx + 2, 0, tz), 2.6f, tall);
                studio.Rebuild();
            }
            string result = $"picture 1920x1080, {SystemInfo.graphicsDeviceName}\n" +
                            $"town: {studio.HouseCount} houses, {studio.PartCount} parts, built in " +
                            $"{Time.realtimeSinceStartup - started:F1} s\n";
            for (int i = 0; i < 60; i++)
            {
                Render();
                yield return null;
            }

            var frames = new List<float>();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 600; i++)
            {
                studio.Orbit.Turn(new Vector2(Mathf.Sin(i * 0.02f) * 3f, 0));
                clock.Restart();
                Render();
                yield return null;
                frames.Add((float)clock.Elapsed.TotalMilliseconds);
            }
            result += "looking around: " + Summary(frames) + "\n";

            frames.Clear();
            var at = new Point3(-50, 0, -62);
            studio.Clay.Begin(Stroke.Slab(StrokeMode.Draw, Config.BrushRadius, at, 2));
            var rebuilds = new List<float>();
            for (int i = 1; i <= 240; i++)
            {
                clock.Restart();
                if (i % 5 == 0)
                {
                    studio.Clay.Extend(new Point3(at.X + i * 0.4f, 0, at.Z + Mathf.Sin(i * 0.03f) * 30f), 2);
                    studio.Rebuild();
                    rebuilds.Add(studio.LastRebuildMs);
                }
                Render();
                yield return null;
                frames.Add((float)clock.Elapsed.TotalMilliseconds);
            }
            studio.Clay.End();
            rebuilds.Sort();
            result += $"while drawing: {Summary(frames)}\nrebuild while drawing: median " +
                      $"{rebuilds[rebuilds.Count / 2]:F1} ms, slowest {rebuilds[rebuilds.Count - 1]:F1} ms\n";
            studio.Rebuild();
            for (int i = 0; i < 60; i++) yield return null;

            // Pictures: a district from above, a street at eye height, the city from the side, the sky round.
            void Take(string name, float yaw, float pitch, float distance, Vector3 target)
            {
                studio.Orbit.Place(yaw, pitch, distance, target);
                shot.Save(camera, Path.Combine(folder, name + ".png"));
            }

            Take("city-above", -24f, 55f, 120f, Vector3.zero);
            Take("city-side", 8f, 7f, 130f, new Vector3(0, 6, 0));
            Take("district", -30f, 48f, 42f, new Vector3(-14, 0, -22));
            Take("street", 90f, 3f, 9f, new Vector3(-20, 1.1f, -40.5f));
            for (int way = 0; way < 8; way++) Take("sky" + way, way * 45f, -6f, 90f, new Vector3(0, 6, 0));
            File.WriteAllText(Path.Combine(folder, "benchmark.txt"), result);
            Debug.Log(result);
            Application.Quit();
        }

        private static void Lay(Clay.ClayField clay, Point3 from, Point3 to, float radius, float height)
        {
            Stroke stroke = Stroke.Slab(StrokeMode.Draw, radius, from, height);
            stroke.Points.Add(to);
            stroke.Heights.Add(height);
            clay.Begin(stroke);
            clay.End();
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
