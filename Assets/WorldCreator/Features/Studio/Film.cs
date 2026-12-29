using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using WorldCreator.Core;
using WorldCreator.Explore;
using WorldCreator.Scenery;

namespace WorldCreator.Studio
{
    /// <summary>Started only by <c>-film out.mp4</c>: plays a scripted tour, records it and quits.</summary>
    internal sealed class Film : MonoBehaviour
    {
        private const float Dt = 1f / 60f;

        private struct Line
        {
            public float X0, Z0, X1, Z1, Floor, Height, Radius, Seconds;

            public Line(float x0, float z0, float x1, float z1, float floor, float height, float radius,
                float seconds)
            {
                X0 = x0;
                Z0 = z0;
                X1 = x1;
                Z1 = z1;
                Floor = floor;
                Height = height;
                Radius = radius;
                Seconds = seconds;
            }
        }

        // Two rows with a street between them, then a row behind each.
        private static readonly Line[] District =
        {
            new Line(-21, -6, 21, -6, 0, 2, 3f, 2.2f),
            new Line(21, 6, -21, 6, 0, 2, 3f, 2.2f),
            new Line(-17, -15, 15, -15, 0, 2, 3.5f, 1.7f),
            new Line(16, 15, -15, 15, 0, 3, 3.5f, 1.7f)
        };
        private static readonly Line[] Towers =
        {
            new Line(-8, 12, -8, 12, 0, 13, 3f, 2.4f),
            new Line(10, -12, 10, -12, 0, 17, 3f, 2.6f)
        };
        private static readonly Line Out = new Line(12.5f, -12, 19, -12, 8, 2, 2.2f, 2.2f);
        private static readonly Line Last = new Line(-27, -4, -27, 6, 0, 3, 2.8f, 2.2f);
        private static readonly Vector3 Middle = new Vector3(0, 3, 0);

        private StudioScreen studio;
        private Recorder record;
        private BrushMark mark;
        private Controls command;
        private float veil;
        private int inWall;

        public static void StartIfAsked(StudioScreen studio)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-film");
            if (at < 0 || at + 1 >= args.Length) return;
            var run = studio.gameObject.AddComponent<Film>();
            run.studio = studio;
            run.StartCoroutine(run.Play(args[at + 1]));
        }

        private IEnumerator Play(string path)
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            studio.Orbit.Camera.enabled = false; // rendered by hand, once a frame
            mark = new BrushMark();
            studio.Scripted = true;
            Time.captureFramerate = 60;

            // The finished city first, so the best picture is at the start.
            foreach (Line line in District) Lay(line);
            foreach (Line line in Towers) Lay(line);
            Lay(Out);
            studio.Rebuild();
            Orbit(-38, 17, 74);
            for (int i = 0; i < 150; i++) yield return null;
            record = new Recorder(path);
            yield return Frames(3.2f, t => Orbit(Mathf.Lerp(-38, -24, t), Mathf.Lerp(17, 20, t), Mathf.Lerp(74, 64, t)));
            yield return FadeOut();

            // Bare land; a district painted onto it.
            while (studio.Clay.Undo()) { }
            studio.Rebuild();
            Orbit(-20, 42, 66);
            yield return FadeIn(t => { });
            for (int n = 0; n < District.Length; n++)
            {
                float yaw = -20 + n * 5;
                yield return Draw(District[n], t => Orbit(yaw + 5 * t, 42, 66));
            }
            // Towers pulled up, a room built out from a wall.
            for (int n = 0; n < Towers.Length; n++)
            {
                float yaw = n * 6;
                yield return Pull(Towers[n], t => Orbit(yaw + 6 * t, Mathf.Lerp(32, 26, t), 66));
            }
            yield return Draw(Out, t => Orbit(12 + 4 * t, 24, 58));
            // Turn round it, so the depth is plain.
            yield return Frames(4f, t => Orbit(Mathf.Lerp(16, 80, t), Mathf.Lerp(24, 18, t), Mathf.Lerp(58, 56, t)));

            // Into the street.
            var way = new List<Vector3>();
            for (float x = -19f; x <= -3f; x += 0.08f) way.Add(new Vector3(x, 0.03f, 0f));
            yield return FadeOut();
            studio.DropAt(new Spot { Position = way[0], Yaw = 90, Facing = 90, Pitch = 8 });
            Steer();
            yield return FadeIn(t => { });
            yield return Walk(way);
            yield return Frames(0.6f, t => command = default);

            command = new Controls { Space = true, SpacePressed = true, Shift = true };
            yield return Frames(1.15f, t => { });
            command = new Controls { FlyPressed = true };
            yield return Frames(Dt, t => { });
            Bounds town = studio.TownBounds.Value;
            yield return Frames(14f, t => Hover(town, 0.85f));
            yield return Frames(0.8f, t => Hover(town, 0f));

            // One more house.
            yield return FadeOut();
            studio.BackToDrawing();
            Orbit(58, 34, 62);
            yield return FadeIn(t => { });
            yield return Draw(Last, t => Orbit(58 + 6 * t, 34, 62));
            yield return Frames(0.8f, t => { });

            // Back at the same spot.
            yield return FadeOut();
            studio.DropIn(false);
            Steer();
            yield return FadeIn(t => Hover(town, 0f));
            yield return Frames(2.6f, t => Hover(town, 0.3f * t));

            // The last wide view.
            yield return FadeOut();
            studio.BackToDrawing();
            Orbit(-44, 14, 66);
            yield return FadeIn(t => { });
            yield return Frames(5.5f, t =>
                Orbit(Mathf.Lerp(-44, -18, t), Mathf.Lerp(14, 21, t), Mathf.Lerp(66, 92, t)));
            yield return Frames(1f, t => veil = t);

            record.Finish();
            Debug.Log($"film: {record.Frames} frames, {record.Frames / 60f:F1} s, camera near a surface in {inWall}");
            Application.Quit();
        }

        private static Stroke Slab(Line line, float height) => Stroke.Slab(StrokeMode.Draw, line.Radius,
            new Point3(line.X0, line.Floor, line.Z0), height);

        private void Lay(Line line)
        {
            Stroke stroke = Slab(line, line.Height);
            stroke.Points.Add(new Point3(line.X1, line.Floor, line.Z1));
            stroke.Heights.Add(line.Height);
            studio.Clay.Begin(stroke);
            studio.Clay.End();
        }

        /// <summary>Run for some seconds, recording; <paramref name="each"/> gets the eased progress, 0 to 1.</summary>
        private IEnumerator Frames(float seconds, Action<float> each)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(seconds * 60));
            for (int i = 1; i <= count; i++)
            {
                yield return null;
                each(Mathf.SmoothStep(0, 1, i / (float)count));
                Take();
            }
        }

        private void Take()
        {
            Camera camera = studio.Orbit.Camera;
            if (studio.Walker != null && Physics.CheckSphere(camera.transform.position, 0.06f)) inWall++;
            record.Take(camera, veil);
        }

        private IEnumerator FadeOut() => Frames(0.5f, t => veil = t);

        private IEnumerator FadeIn(Action<float> each) => Frames(0.5f, t =>
        {
            veil = 1 - t;
            each(t);
        });

        private void Orbit(float yaw, float pitch, float distance) =>
            studio.Orbit.Place(yaw, pitch, distance, Middle);

        private void Mark(Vector3 at, float radius, float height) =>
            mark.Show(at, radius, height, false, Vector3.zero, Vector3.zero, at.y < 0.5f,
                Vector3.Distance(studio.Orbit.Camera.transform.position, at) * 0.0035f);

        /// <summary>One stroke painted as a hand would, the brush outline going with it.</summary>
        private IEnumerator Draw(Line line, Action<float> camera)
        {
            studio.Clay.Begin(Slab(line, line.Height));
            studio.Rebuild();
            int frame = 0;
            yield return Frames(line.Seconds, t =>
            {
                float x = Mathf.Lerp(line.X0, line.X1, t), z = Mathf.Lerp(line.Z0, line.Z1, t);
                studio.Clay.Extend(new Point3(x, line.Floor, z), line.Height);
                if (++frame % 6 == 0) studio.Rebuild();
                camera(t);
                Mark(new Vector3(x, line.Floor, z), line.Radius, line.Height);
            });
            studio.Clay.End();
            studio.Rebuild();
            mark.Hide();
        }

        /// <summary>A tower pulled up out of the ground.</summary>
        private IEnumerator Pull(Line line, Action<float> camera)
        {
            studio.Clay.Begin(Slab(line, 1));
            studio.Rebuild();
            var at = new[] { new Point3(line.X0, line.Floor, line.Z0) };
            yield return Frames(line.Seconds, t =>
            {
                float height = Mathf.Round(Mathf.Lerp(1, line.Height, t));
                if (studio.Clay.Reshape(at, new[] { height })) studio.Rebuild();
                camera(t);
                Mark(new Vector3(line.X0, line.Floor, line.Z0), line.Radius, height);
            });
            studio.Clay.End();
            studio.Rebuild();
            mark.Hide();
        }

        private void Steer() => studio.Walker.Drive = () =>
        {
            Controls now = command;
            command.SpacePressed = false;
            command.FlyPressed = false;
            return now;
        };

        /// <summary>Follow the way; the view swings round slowly after the walker.</summary>
        private IEnumerator Walk(List<Vector3> way)
        {
            int next = 1, stuck = 0, skips = 0, frames = 0;
            float turning = 0f;
            while (next < way.Count && skips < 3 && frames < 60 * 9)
            {
                yield return null;
                frames++;
                Explorer walker = studio.Walker;
                Vector3 at = walker.Position;
                int before = next;
                while (next < way.Count && Flat(way[next] - at).magnitude < 0.16f) next++;
                stuck = next == before ? stuck + 1 : 0;
                if (stuck > 30)
                {
                    next += 12;
                    stuck = 0;
                    skips++;
                }
                if (next < way.Count)
                {
                    Spot here = walker.Here;
                    Vector3 to = Flat(way[next] - at).normalized;
                    // A gentle look from side to side, as someone strolling.
                    float wanted = 90f + Mathf.Sin(frames * Dt * 0.9f) * 14f;
                    float yaw = Mathf.SmoothDampAngle(here.Yaw, wanted, ref turning, 0.6f, 60f, Dt);
                    Vector3 local = Quaternion.Euler(0, -yaw, 0) * to;
                    command.Stick = new Vector2(local.x, local.z);
                    command.Turn = new Vector2(Mathf.DeltaAngle(here.Yaw, yaw), (8f - here.Pitch) * 0.03f);
                }
                Take();
            }
            command = default;
            Debug.Log($"film: walked {frames / 60f:F1} s, skipped {skips}");
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// <summary>Round the town on a wide oval, looking in at it.</summary>
        private void Hover(Bounds town, float pace)
        {
            Explorer walker = studio.Walker;
            Spot here = walker.Here;
            Vector3 at = walker.Position;
            float a = town.extents.x + 6f, b = town.extents.z + 10f;
            Vector3 from = at - town.center;
            float angle = Mathf.Atan2(from.z / b, from.x / a);
            var on = new Vector3(Mathf.Cos(angle) * a, 0, Mathf.Sin(angle) * b);
            var along = new Vector3(-Mathf.Sin(angle) * a, 0, Mathf.Cos(angle) * b);
            float height = town.max.y + 1.5f;
            // Climb clear of the roofs before going anywhere.
            bool clear = at.y > town.max.y;
            Vector3 wish = clear
                ? along.normalized * pace + Vector3.ClampMagnitude(on - Flat(from), 6f) * (pace * 0.15f)
                : Vector3.zero;

            Vector3 look = town.center - at;
            float wanted = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
            float yaw = Mathf.MoveTowardsAngle(here.Yaw, wanted,
                Mathf.Min(55f, Mathf.Abs(Mathf.DeltaAngle(here.Yaw, wanted)) * 1.2f) * Dt);
            float pitch = Mathf.Clamp(Mathf.Atan2(-look.y, Flat(look).magnitude) * Mathf.Rad2Deg, 4f, 26f);
            Vector3 local = Quaternion.Euler(0, -yaw, 0) * Vector3.ClampMagnitude(wish, 1f);
            command.Stick = new Vector2(local.x, local.z);
            command.Turn = new Vector2(Mathf.DeltaAngle(here.Yaw, yaw), (pitch - here.Pitch) * 0.02f);
            command.Space = at.y < height - 0.6f;
            command.Sink = at.y > height + 1.2f;
        }
    }
}
