using System.Collections.Generic;
using UnityEngine;
using WorldCreator.Clay;
using WorldCreator.Core;
using WorldCreator.Scenery;
using WorldCreator.Town;

namespace WorldCreator.Studio
{
    /// <summary>
    /// The drawing hand: what is under the pointer decides where it builds. The level is fixed when a
    /// drag begins; Shift pulls the place up or down, Alt keeps the line straight.
    /// </summary>
    internal sealed class Brush
    {
        private readonly StudioScreen studio;
        private readonly BrushMark mark = new BrushMark();
        private readonly List<Point3> points = new List<Point3>();
        private readonly List<float> heights = new List<float>();
        private Plan plan;
        private bool pulling;
        private float pullFrom, pullHeight, lastHeight;

        public float Radius { get; private set; } = Config.BrushRadius;

        public Brush(StudioScreen studio) => this.studio = studio;

        public void Resize(int steps) => Radius = Aim.Resize(Radius, steps);

        private static Point3 P(Vector3 v) => new Point3(v.x, v.y, v.z);
        private static Vector3 V(Point3 p) => new Vector3(p.X, p.Y, p.Z);

        private bool Look(Vector2 screen, out Target target)
        {
            Ray ray = studio.Orbit.Camera.ScreenPointToRay(screen);
            return Aim.Cast(P(ray.origin), P(ray.direction), studio.Builder.Solid, studio.OnGround,
                studio.Orbit.Target.y, out target);
        }

        private bool OnSheet(Vector2 screen, out Point3 point)
        {
            Ray ray = studio.Orbit.Camera.ScreenPointToRay(screen);
            return Aim.OnSheet(P(ray.origin), P(ray.direction), plan.Sheet, out point, out _);
        }

        /// <summary>Screen pixels that one storey covers at a place.</summary>
        private float Storey(Point3 at)
        {
            Camera camera = studio.Orbit.Camera;
            Vector3 foot = V(at);
            float pixels = Vector3.Distance(camera.WorldToScreenPoint(foot),
                camera.WorldToScreenPoint(foot + camera.transform.up));
            return Mathf.Max(pixels, 6f);
        }

        public void Press(Vector2 screen, bool erase)
        {
            if (!Look(screen, out Target target)) return;
            plan = Aim.PlanFor(target, erase, Radius);
            var first = new Point3(target.Point.X + plan.OffsetX, plan.Floor, target.Point.Z + plan.OffsetZ);
            points.Clear();
            heights.Clear();
            points.Add(first);
            heights.Add(plan.Height);
            pulling = false;
            lastHeight = plan.Height;
            Stroke stroke = Stroke.Slab(erase ? StrokeMode.Erase : StrokeMode.Draw, Radius, first, plan.Height);
            studio.Clay.Begin(stroke);
            studio.Changed();
        }

        public void Drag(Vector2 screen, bool pull, bool straight)
        {
            if (!studio.Clay.IsStroking || points.Count == 0) return;
            if (pull)
            {
                if (!pulling)
                {
                    pulling = true;
                    pullFrom = screen.y;
                    pullHeight = lastHeight;
                }
                float height = Aim.Pulled(pullHeight, (screen.y - pullFrom) / Storey(points[points.Count - 1]));
                lastHeight = height;
                heights[heights.Count - 1] = height;
                if (studio.Clay.Reshape(points, heights)) studio.Changed();
                return;
            }
            pulling = false;
            if (!OnSheet(screen, out Point3 at)) return;
            // Keep the offset that made the stroke grow out of a wall only for its start.
            var next = new Point3(at.X, plan.Floor, at.Z);
            if (straight)
            {
                var line = new[] { points[0], Aim.Straight(points[0], next) };
                var tall = new[] { heights[0], heights[0] };
                if (!studio.Clay.Reshape(line, tall)) return;
                points.Clear();
                points.AddRange(line);
                heights.Clear();
                heights.AddRange(tall);
                studio.Changed();
                return;
            }
            if (!studio.Clay.Extend(next, plan.Height)) return;
            points.Add(next);
            heights.Add(plan.Height);
            lastHeight = plan.Height;
            studio.Changed();
        }

        public void Release()
        {
            studio.Clay.End();
            points.Clear();
            heights.Clear();
            studio.Changed();
        }

        /// <summary>Draw the outline under the pointer (or at the end of the stroke being drawn).</summary>
        public void Show(Vector2 screen, bool erase)
        {
            Vector3 eye = studio.Orbit.Camera.transform.position;
            Vector3 centre, wall = Vector3.zero, touched = Vector3.zero;
            float height;
            bool grid;
            if (studio.Clay.IsStroking && points.Count > 0)
            {
                centre = V(points[points.Count - 1]);
                height = heights[heights.Count - 1];
                grid = studio.OnGround && plan.Floor == 0f;
            }
            else
            {
                if (!Look(screen, out Target target))
                {
                    mark.Hide();
                    return;
                }
                Plan next = Aim.PlanFor(target, erase, Radius);
                centre = new Vector3(target.Point.X + next.OffsetX, next.Floor, target.Point.Z + next.OffsetZ);
                height = next.Height;
                if (target.Face == Face.Wall)
                {
                    wall = new Vector3(target.Nx, 0, target.Nz);
                    touched = V(target.Point);
                }
                grid = target.Face == Face.Ground;
            }
            // Erasing on the land takes everything above; the outline need not reach the sky.
            height = Mathf.Min(height, Aim.MaxHeight);
            if (erase) height = Mathf.Min(height, 4f);
            float width = Mathf.Clamp(Vector3.Distance(eye, centre) * 0.0035f, 0.04f, 0.5f);
            mark.Show(centre, Radius, height, erase, wall, touched, grid, width);
        }

        public void Hide() => mark.Hide();
    }
}
