using System.Collections.Generic;
using UnityEngine;
using WorldCreator.Explore;

namespace WorldCreator.Studio
{
    /// <summary>
    /// Finds somewhere good to walk for the film: a long way, or one that climbs.
    /// </summary>
    internal static class Route
    {
        private const float Step = 0.08f;
        private static readonly Vector2Int[] Near =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1)
        };

        /// <param name="climbing">How much a unit of height is worth against a unit of length.</param>
        public static List<Vector3> Find(IEnumerable<Vector3> starts, float length, float climbing,
            bool openAbove)
        {
            var best = new List<Vector3>();
            float bestScore = float.MinValue;
            var seen = new HashSet<Vector3Int>();
            foreach (Vector3 near in starts)
            {
                if (!Physics.Raycast(near + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 2f)) continue;
                Vector3 start = hit.point + Vector3.up * 0.02f;
                if (!Return.Stands(start) || seen.Contains(Key(start, Vector2Int.zero, start))) continue;
                Search(start, length, climbing, openAbove, seen, ref best, ref bestScore);
            }
            return best;
        }

        private static Vector3Int Key(Vector3 origin, Vector2Int cell, Vector3 p) =>
            new Vector3Int(Mathf.RoundToInt(p.x / Step), Mathf.RoundToInt(p.y / 0.3f), Mathf.RoundToInt(p.z / Step));

        private static void Search(Vector3 start, float length, float climbing, bool openAbove, HashSet<Vector3Int> seen,
            ref List<Vector3> best, ref float bestScore)
        {
            var nodes = new List<(Vector3 at, int from, float walked, float low, float high)>
                { (start, -1, 0f, start.y, start.y) };
            var cells = new List<Vector2Int> { Vector2Int.zero };
            var taken = new HashSet<Vector3Int> { Key(start, Vector2Int.zero, start) };
            int end = -1;
            float score = float.MinValue;
            for (int i = 0; i < nodes.Count && nodes.Count < 40000; i++)
            {
                var node = nodes[i];
                if (node.walked > length) continue;
                // Longer is better, climbing better still; to leap from the end there must be room above.
                float value = Mathf.Min(node.walked, length) + climbing * Mathf.Min(node.at.y - start.y, 3f); // upwards
                if (value > score && (!openAbove || !Physics.Raycast(node.at + Vector3.up * 0.7f, Vector3.up, 8f)))
                {
                    score = value;
                    end = i;
                }
                foreach (Vector2Int way in Near)
                {
                    Vector2Int cell = cells[i] + way;
                    var from = new Vector3(start.x + cell.x * Step, node.at.y + 0.3f, start.z + cell.y * Step);
                    // A thick probe: the gaps between bridge planks are no holes to a walker.
                    if (!Physics.SphereCast(from, 0.04f, Vector3.down, out RaycastHit hit, 0.5f) || hit.normal.y < 0.6f)
                        continue;
                    Vector3 p = new Vector3(from.x, from.y - hit.distance - 0.02f, from.z);
                    if (Mathf.Abs(p.y - node.at.y) > 0.18f) continue;
                    Vector3Int key = Key(start, cell, p);
                    if (taken.Contains(key) || !Return.Free(p) || !Roomy(p) || !Firm(p)) continue;
                    taken.Add(key);
                    seen.Add(key);
                    nodes.Add((p, i, node.walked + Vector3.Distance(p, node.at), Mathf.Min(node.low, p.y),
                        Mathf.Max(node.high, p.y)));
                    cells.Add(cell);
                }
            }
            if (end < 0 || score <= bestScore) return;
            bestScore = score;
            best = new List<Vector3>();
            for (int i = end; i >= 0; i = nodes[i].from) best.Add(nodes[i].at);
            best.Reverse();
        }

        /// <summary>As wide as the walker really is, so the path never squeezes where it would stick.</summary>
        private static bool Roomy(Vector3 p) =>
            !Physics.CheckCapsule(p + Vector3.up * 0.25f, p + Vector3.up * 0.5f, 0.128f);

        /// <summary>Ground on both sides too, so the path does not run along an edge.</summary>
        private static bool Firm(Vector3 p)
        {
            for (int i = 0; i < 4; i++)
                if (!Physics.SphereCast(p + Quaternion.Euler(0, i * 90f, 0) * Vector3.forward * 0.08f + Vector3.up * 0.25f,
                        0.04f, Vector3.down, out _, 0.6f))
                    return false;
            return true;
        }
    }
}
