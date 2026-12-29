using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using WorldCreator.Core;
using WorldCreator.Explore;
using WorldCreator.Scenery;
using WorldCreator.Town;

namespace WorldCreator.Studio
{
    /// <summary>Started only by <c>-film out.mp4</c>: plays a scripted tour, records it and quits.</summary>
    internal sealed class Film : MonoBehaviour
    {
        private const float Dt = 1f / 60f;
        /// <summary>A seed whose town has a long bridge and a good flight of stairs for these strokes.</summary>
        private const int Seed = 19;
        /// <summary>The middle of what gets drawn.</summary>
        private static readonly Vector3 Middle = new Vector3(-6, 0, 0);
        private static readonly float[][] First =
        {
            new float[] { -17, -2, -14, -1.5f, -11, -2 },
            new float[] { 0, -2, 3, -1, 5, -2 },
            new float[] { -16, -1, -16, 3 },
            new float[] { -6, -9, -2, -8, 1, -9 }
        };
        private static readonly float[] Last = { -5, 4, -3, 5, -1, 4 };

        private StudioScreen studio;
        private Recorder record;
        private Transform brush;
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
            record = new Recorder(path);
            var dot = new GameObject("Brush");
            dot.AddComponent<MeshFilter>().sharedMesh =
                PrimMesh.Make(new Prim(Shape.Ball, 0, 0, 0, 0.55f, 0.55f, 0.55f, 0xffe0b0, 0, true));
            dot.AddComponent<MeshRenderer>().sharedMaterial = PrimMesh.NewMaterial();
            brush = dot.transform;
            brush.localScale = Vector3.zero;

            studio.Reseed(Seed);
            // An empty sky.
            yield return Frames(4.5f, t => Orbit(Mathf.Lerp(-36, -24, t), Mathf.Lerp(1, 13, t), 40));
            // A town in a few strokes.
            for (int n = 0; n < First.Length; n++)
            {
                float yaw = -24 + n * 4;
                yield return Draw(First[n], 2.1f, t => Orbit(yaw + 4 * t, 13, 40));
                yield return Frames(0.5f, t => { });
            }
            yield return Frames(3f, t => Orbit(-8 + 6 * t, Mathf.Lerp(13, 10, t), Mathf.Lerp(40, 32, t)));

            // Down into it: up some stairs, then along the longest street to where the sky is open.
            List<Vector3> stairs = Plan(7f, 20f, false), street = Plan(18f, 0f, true);
            // Its first steps are behind a tree.
            street.RemoveRange(0, Mathf.Min(18, street.Count / 4));
            Debug.Log($"film: stairs {Length(stairs):F1} units, {stairs[stairs.Count - 1].y - stairs[0].y:F1} up, " +
                      $"street {Length(street):F1} units");
            yield return FadeOut();
            Start(stairs);
            yield return FadeIn(t => { });
            yield return Frames(0.8f, t => { });
            yield return Walk(stairs);
            yield return Frames(1.2f, t => command = default);
            yield return FadeOut();
            studio.BackToDrawing();
            Start(street);
            yield return FadeIn(t => { });
            yield return Frames(0.6f, t => { });
            yield return Walk(street);
            yield return Frames(0.8f, t => command = default);

            // A super jump, and at the top of it, flight.
            command = new Controls { Space = true, SpacePressed = true, Shift = true };
            yield return Frames(1.15f, t => { });
            command = new Controls { FlyPressed = true };
            yield return Frames(Dt, t => { });
            Bounds town = studio.TownBounds.Value;
            yield return Fly(town, 15f);
            yield return Frames(1.5f, t => Hover(town, 0f));

            // Back to drawing for one more house.
            yield return FadeOut();
            studio.BackToDrawing();
            Orbit(-6, 12, 38);
            yield return FadeIn(t => { });
            yield return Draw(Last, 2.2f, t => Orbit(-6 + 3 * t, 12, 38));
            yield return Frames(1.8f, t => Orbit(-3 + 2 * t, 12, 38));

            // And back at the same spot.
            yield return FadeOut();
            studio.DropIn(false);
            Steer();
            yield return FadeIn(t => Hover(town, 0f));
            yield return Frames(3.5f, t => Hover(studio.TownBounds.Value, 0.25f * Mathf.SmoothStep(0, 1, t)));

            // The last wide view.
            yield return FadeOut();
            studio.BackToDrawing();
            Orbit(-26, 8, 38);
            yield return FadeIn(t => { });
            yield return Frames(5.5f, t =>
                Orbit(Mathf.Lerp(-26, -10, t), Mathf.Lerp(8, 17, t), Mathf.Lerp(38, 62, t)));
            yield return Frames(1.2f, t => veil = t);

            record.Finish();
            Debug.Log($"film: {record.Frames} frames, {record.Frames / 60f:F1} s, camera near a surface in {inWall}");
            Application.Quit();
        }

        /// <summary>Stand at the start of a way, looking along it.</summary>
        private void Start(List<Vector3> way)
        {
            Vector3 ahead = way[Mathf.Min(14, way.Count - 1)] - way[0];
            float heading = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
            command = default;
            studio.DropAt(new Spot { Position = way[0], Yaw = heading, Facing = heading, Pitch = 18 });
            Steer();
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

        private IEnumerator FadeOut() => Frames(0.6f, t => veil = t);

        private IEnumerator FadeIn(Action<float> each) => Frames(0.7f, t =>
        {
            veil = 1 - t;
            each(t);
        });

        private void Orbit(float yaw, float pitch, float distance) =>
            studio.Orbit.Place(yaw, pitch, distance, Middle);

        /// <summary>One stroke, drawn as a hand would, with a small light where the brush is.</summary>
        private IEnumerator Draw(float[] xy, float seconds, Action<float> camera)
        {
            Vector2 At(float t)
            {
                int parts = xy.Length / 2 - 1;
                int i = Mathf.Min((int)(t * parts), parts - 1);
                float f = t * parts - i;
                return Vector2.Lerp(new Vector2(xy[i * 2], xy[i * 2 + 1]), new Vector2(xy[i * 2 + 2], xy[i * 2 + 3]), f);
            }

            studio.Clay.Begin(new Stroke(StrokeMode.Draw, 2, Config.BrushRadius, new Point3(xy[0], xy[1], 0)));
            studio.Rebuild();
            int frame = 0;
            yield return Frames(seconds, t =>
            {
                Vector2 p = At(t);
                studio.Clay.Extend(new Point3(p.x, p.y, 0));
                if (++frame % 6 == 0) studio.Rebuild();
                camera(t);
                brush.position = new Vector3(p.x, p.y, -3.4f);
                brush.localScale = Vector3.one * Mathf.Sin(Mathf.PI * t);
            });
            studio.Clay.End();
            studio.Rebuild();
            brush.localScale = Vector3.zero;
        }

        /// <summary>Colliders for a moment, to find the way; the walker makes its own.</summary>
        private List<Vector3> Plan(float length, float climbing, bool openAbove)
        {
            var colliders = new List<MeshCollider>();
            foreach (MeshFilter chunk in studio.View.Chunks)
            {
                var collider = chunk.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = chunk.sharedMesh;
                colliders.Add(collider);
            }
            Physics.SyncTransforms();
            var origin = new Vector3(Config.OriginX, Config.OriginY, Config.OriginZ);
            var starts = new List<Vector3>();
            foreach (Part part in studio.Parts)
            {
                if (part.Kind != PartKind.Stair && part.Kind != PartKind.Bridge && part.Kind != PartKind.Tree) continue;
                Prim p = part.Prims[0];
                var at = new Vector3(p.X, p.Y, p.Z) + origin;
                starts.Add(at);
                if (part.Kind == PartKind.Tree)
                    for (int i = 0; i < 4; i++)
                        starts.Add(at + Quaternion.Euler(0, i * 90, 0) * Vector3.forward * 0.6f);
            }
            List<Vector3> way = Route.Find(starts, length, climbing, openAbove);
            foreach (MeshCollider collider in colliders) DestroyImmediate(collider);
            return way;
        }

        private static float Length(List<Vector3> way)
        {
            float sum = 0;
            for (int i = 1; i < way.Count; i++) sum += Vector3.Distance(way[i - 1], way[i]);
            return sum;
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
            while (next < way.Count && skips < 3 && frames < 60 * 12)
            {
                yield return null;
                frames++;
                Explorer walker = studio.Walker;
                Vector3 at = walker.Position;
                int before = next;
                while (next < way.Count && Flat(way[next] - at).magnitude < 0.16f) next++;
                stuck = next == before ? stuck + 1 : 0;
                if (stuck > 45)
                {
                    next += 4;
                    stuck = 0;
                    skips++;
                }
                if (next < way.Count)
                {
                    Spot here = walker.Here;
                    Vector3 to = Flat(way[next] - at).normalized;
                    Vector3 far = Flat(way[Mathf.Min(next + 24, way.Count - 1)] - at);
                    float wanted = far.sqrMagnitude > 0.04f ? Mathf.Atan2(far.x, far.z) * Mathf.Rad2Deg : here.Yaw;
                    float yaw = Mathf.SmoothDampAngle(here.Yaw, wanted, ref turning, 0.7f, 80f, Dt);
                    Vector3 local = Quaternion.Euler(0, -yaw, 0) * to;
                    command.Stick = new Vector2(local.x, local.z);
                    command.Turn = new Vector2(Mathf.DeltaAngle(here.Yaw, yaw), (20f - here.Pitch) * 0.03f);
                }
                Take();
            }
            command = default;
            Debug.Log($"film: walked {frames / 60f:F1} s, {next} of {way.Count} points, skipped {skips}, " +
                      $"{Vector3.Distance(studio.Walker.Position, way[way.Count - 1]):F1} from the end");
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// <summary>Round the town on a wide oval, looking in at it.</summary>
        private IEnumerator Fly(Bounds town, float seconds) => Frames(seconds, t => Hover(town, 0.8f));

        private void Hover(Bounds town, float pace)
        {
            Explorer walker = studio.Walker;
            Spot here = walker.Here;
            Vector3 at = walker.Position;
            float a = town.extents.x + 7f, b = town.extents.z + 13f;
            Vector3 from = at - town.center;
            float angle = Mathf.Atan2(from.z / b, from.x / a);
            var on = new Vector3(Mathf.Cos(angle) * a, 0, Mathf.Sin(angle) * b);
            var along = new Vector3(-Mathf.Sin(angle) * a, 0, Mathf.Cos(angle) * b);
            float height = town.max.y + 1.5f;
            // Climb clear of the roofs before going anywhere.
            bool clear = at.y > town.max.y + 0.5f;
            Vector3 wish = clear ? along.normalized * pace + Vector3.ClampMagnitude(on - Flat(from), 6f) * (pace * 0.15f)
                : Vector3.zero;

            Vector3 look = town.center - at;
            float yaw = Mathf.MoveTowardsAngle(here.Yaw, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg,
                Mathf.Min(55f, Mathf.Abs(Mathf.DeltaAngle(here.Yaw, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg)) * 1.2f) * Dt);
            float pitch = Mathf.Clamp(Mathf.Atan2(-look.y, Flat(look).magnitude) * Mathf.Rad2Deg, 4f, 24f);
            Vector3 local = Quaternion.Euler(0, -yaw, 0) * Vector3.ClampMagnitude(wish, 1f);
            command.Stick = new Vector2(local.x, local.z);
            command.Turn = new Vector2(Mathf.DeltaAngle(here.Yaw, yaw), (pitch - here.Pitch) * 0.02f);
            command.Space = at.y < height - 0.6f;
            command.Sink = at.y > height + 1.2f;
        }
    }
}
