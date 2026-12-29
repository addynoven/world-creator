using UnityEngine;

namespace WorldCreator.Explore
{
    /// <summary>Where the walker was, and how they were looking, when they left.</summary>
    public struct Spot
    {
        public Vector3 Position;
        public float Yaw, Pitch, Facing;
        public bool Flying;
    }

    /// <summary>
    /// Coming back: the very same place if it is still good, or else the nearest one that is. Never
    /// inside something solid. Works on whatever colliders are there.
    /// </summary>
    public static class Return
    {
        private const float Reach = 40f;
        private const float Top = 100f;

        public static bool Find(Vector3 left, bool flying, out Vector3 spot)
        {
            if (flying ? Free(left) : Stands(left))
            {
                spot = left;
                return true;
            }
            spot = default;
            float best = float.MaxValue;
            // Rings outwards; once a ring is farther than the best find, nothing nearer is left.
            for (float ring = 0f; ring <= Reach && ring < best; ring += ring < 3f ? 0.2f : 0.8f)
            {
                int turns = ring == 0f ? 1 : ring < 3f ? 16 : 32;
                for (int turn = 0; turn < turns; turn++)
                {
                    Vector3 at = left + Quaternion.Euler(0, turn * 360f / turns, 0) * Vector3.forward * ring;
                    if (flying) Air(at, left, ref best, ref spot);
                    else Ground(at, left, ref best, ref spot);
                }
            }
            return best < float.MaxValue;
        }

        /// <summary>Free air at this place, or a little above or below it.</summary>
        private static void Air(Vector3 at, Vector3 left, ref float best, ref Vector3 spot)
        {
            for (float up = 0f; up <= Reach; up += 0.2f)
            for (int side = 1; side >= -1; side -= 2)
            {
                Vector3 p = at + Vector3.up * (up * side);
                float distance = Vector3.Distance(p, left);
                if (distance >= best) return;
                if (!Free(p)) continue;
                best = distance;
                spot = p;
                return;
            }
        }

        /// <summary>Every floor in this column, from the sky down.</summary>
        private static void Ground(Vector3 at, Vector3 left, ref float best, ref Vector3 spot)
        {
            float from = Top;
            for (int i = 0; i < 40; i++)
            {
                if (!Physics.Raycast(new Vector3(at.x, from, at.z), Vector3.down, out RaycastHit hit, 2f * Top)) return;
                from = hit.point.y - 0.02f;
                Vector3 p = hit.point + Vector3.up * 0.02f;
                float distance = Vector3.Distance(p, left);
                if (distance >= best || hit.normal.y < 0.6f || !Free(p)) continue;
                best = distance;
                spot = p;
            }
        }

        /// <summary>Ground right under the feet and room for the body.</summary>
        public static bool Stands(Vector3 feet) =>
            Free(feet) && Physics.SphereCast(feet + Vector3.up * 0.3f, 0.1f, Vector3.down, out _, 0.3f);

        /// <summary>Room for the body here: not touching anything, and not buried in it.</summary>
        public static bool Free(Vector3 feet) =>
            !Physics.CheckCapsule(feet + Vector3.up * 0.22f, feet + Vector3.up * 0.5f, 0.1f) &&
            !Inside(feet + Vector3.up * 0.3f);

        private static readonly Vector3[] Ways =
            { Vector3.up, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };

        /// <summary>
        /// A mesh collider is only a skin, so "inside" means the first surface some way shows its back.
        /// </summary>
        private static bool Inside(Vector3 point)
        {
            bool before = Physics.queriesHitBackfaces;
            bool inside = false;
            foreach (Vector3 way in Ways)
            {
                Physics.queriesHitBackfaces = true;
                if (!Physics.Raycast(point, way, out RaycastHit any, Top)) continue;
                Physics.queriesHitBackfaces = false;
                if (Physics.Raycast(point, way, out RaycastHit front, Top) && front.distance <= any.distance + 1e-3f)
                    continue;
                inside = true;
                break;
            }
            Physics.queriesHitBackfaces = before;
            return inside;
        }
    }
}
