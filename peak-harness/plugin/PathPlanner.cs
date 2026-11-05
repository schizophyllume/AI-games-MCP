using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClaubePeak
{
    // Routes on a heightfield grid we probe with raycasts around the scout. The level has no baked
    // navmesh (it's assembled at runtime), and the game's own zombie just walks straight at you, so
    // this is our own: flood-fill the ground outward from where we stand, blocking cells that are
    // too steep, too cramped or next to hazards. Where the fill runs into a wall, probe up its face
    // (WallProbe) for a standable top within one stamina bar; such a wall becomes a climb edge and
    // the fill carries on from the top. Then Dijkstra to the target (or to the reachable cell
    // closest to it). Climbing uses CharacterClimbing's rules: faces 50-170° from up are grabbable.
    public static class PathPlanner
    {
        public class Plan
        {
            public List<Vector3> Points = new List<Vector3>();
            public List<bool> ClimbTo = new List<bool>();   // true: reach Points[i] from Points[i-1] by climbing
            public int Climbs;
            public bool ReachesGoal;
            public float GoalGap;   // horizontal metres left between the path's end and the goal
            public int Cells;       // walkable cells found (for debugging)
            public float Ms;
        }

        private const float Cell = 1f;
        // Per 1 m cell. Walkable is 50° (CharacterMovement.maxAngle) going up; going down we stay
        // under ~45°, because a run of steep downhill cells turns into a slide off the edge.
        private const float MaxUp = 1.1f, MaxDown = 1.0f;
        private const float MaxSlopeDeg = 48f;
        private const float ProbeAbove = 1.8f, ProbeBelow = 2.2f;

        private static float[] height;
        private static float[] cost;
        private static int[] parent;
        private static byte[] state;   // 0 unknown, 1 walkable, 2 hazard
        private static bool[] viaClimb;
        private static int size;

        // Roughly what a metre of steep climbing costs (fraction of a full bar). Measured on the
        // beach: an ~7 m near-vertical boulder took 0.26, so ~0.037/m; a little margin on top.
        public const float ClimbStaminaPerMeter = 0.045f;
        // Metres one last-sliver lunge adds at the top of a climb (guess; measure in play).
        public const float LungeMeters = 2f;
        // Stamina to start a climb of this height with: the climb itself, minus the free lunge at the end.
        public static float StaminaFor(float height) => Mathf.Max(0.1f, (height - LungeMeters) * ClimbStaminaPerMeter + 0.05f);
        public static float ClimbCapacity(float maxStamina) => Mathf.Clamp((maxStamina - 0.05f) / ClimbStaminaPerMeter + LungeMeters, 0f, 22f);

        public static Plan Find(Vector3 from, Vector3 goal, float radius = 50f, float maxClimb = 0f)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var plan = new Plan();
            var mask = HelperFunctions.AllPhysicalExceptCharacter;

            if (!Physics.Raycast(from + Vector3.up * 0.5f, Vector3.down, out var groundHit, 4f, mask, QueryTriggerInteraction.Ignore))
                return Done(plan, sw);

            int half = Mathf.CeilToInt(radius / Cell);
            size = half * 2 + 1;
            int n = size * size;
            if (height == null || height.Length < n)
            {
                height = new float[n]; cost = new float[n]; parent = new int[n]; state = new byte[n]; viaClimb = new bool[n];
            }
            Array.Clear(state, 0, n);
            var origin = new Vector3(Mathf.Round(from.x / Cell) * Cell - half * Cell, 0f, Mathf.Round(from.z / Cell) * Cell - half * Cell);
            Vector3 World(int i) => new Vector3(origin.x + (i % size) * Cell, height[i], origin.z + (i / size) * Cell);
            int Index(Vector3 p)
            {
                int x = Mathf.RoundToInt((p.x - origin.x) / Cell), z = Mathf.RoundToInt((p.z - origin.z) / Cell);
                return x < 0 || z < 0 || x >= size || z >= size ? -1 : z * size + x;
            }

            var hazards = HazardBoxes(from, radius + 2f);
            var climbEdges = new Dictionary<int, List<(int to, float cost)>>();
            int probes = 0;

            // Flood-fill the ground. A cell's height comes from a ray cast down from just above its
            // neighbour, so we follow the surface we're on rather than tree tops or overhangs.
            int start = Index(from);
            height[start] = groundHit.point.y;
            state[start] = 1;
            var queue = new Queue<int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % size, z = i / size;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), nz = z + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || nz < 0 || nx >= size || nz >= size) continue;
                    int j = nz * size + nx;
                    if (state[j] != 0) continue;
                    var top = new Vector3(origin.x + nx * Cell, height[i] + ProbeAbove, origin.z + nz * Cell);
                    bool hitGround = Physics.Raycast(top, Vector3.down, out var hit, ProbeAbove + ProbeBelow, mask, QueryTriggerInteraction.Ignore);
                    float dh = hitGround ? hit.point.y - height[i] : 0f;
                    if (!hitGround || dh > MaxUp || dh < -MaxDown || Vector3.Angle(hit.normal, Vector3.up) > MaxSlopeDeg)
                    {
                        // A wall going up (not a drop): maybe it's a climb to somewhere standable.
                        bool upward = !hitGround || dh > 0.3f;
                        if (maxClimb > 0f && upward && probes < 300)
                        {
                            probes++;
                            var basePt = new Vector3(origin.x + x * Cell, height[i], origin.z + z * Cell);
                            var w = WallProbe(basePt, new Vector3(nx - x, 0f, nz - z), maxClimb, hazards);
                            if (w.Landing.HasValue && w.MaxAngle <= 140f && !w.Hazard && !w.SlideOnly)
                            {
                                var L = w.Landing.Value;
                                int lj = Index(L);
                                if (lj >= 0 && lj != i && (state[lj] == 0 || (state[lj] == 1 && Mathf.Abs(height[lj] - L.y) < 1f)))
                                {
                                    if (state[lj] == 0)
                                    {
                                        height[lj] = L.y;
                                        state[lj] = InHazard(hazards, L) ? (byte)2 : (byte)1;
                                        plan.Cells++;
                                        if (state[lj] == 1) queue.Enqueue(lj);
                                    }
                                    if (state[lj] == 1)
                                    {
                                        if (!climbEdges.TryGetValue(i, out var list)) climbEdges[i] = list = new List<(int, float)>();
                                        // Climbing is slow and tiring: a metre up costs like ~8 m of walking.
                                        list.Add((lj, 4f + w.Height * 8f + (w.MaxAngle > 105f ? w.Height * 3f : 0f)));
                                    }
                                }
                            }
                        }
                        continue;
                    }
                    var p = hit.point;
                    // Room to stand: trunks, pillars and luggage don't show up in a downward ray.
                    if (Physics.CheckCapsule(p + Vector3.up * 0.75f, p + Vector3.up * 1.6f, 0.3f, mask, QueryTriggerInteraction.Ignore)) continue;
                    height[j] = p.y;
                    state[j] = InHazard(hazards, p) ? (byte)2 : (byte)1;
                    plan.Cells++;
                    if (state[j] == 1) queue.Enqueue(j);
                }
            }

            // Dijkstra over walkable cells, 8-connected, no corner cutting. Steps up cost extra.
            for (int i = 0; i < n; i++) { cost[i] = float.PositiveInfinity; parent[i] = -1; viaClimb[i] = false; }
            cost[start] = 0f;
            var heap = new MinHeap();
            heap.Push(0f, start);
            while (heap.Count > 0)
            {
                heap.Pop(out float c, out int i);
                if (c > cost[i]) continue;
                int x = i % size, z = i / size;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= size || nz >= size) continue;
                    int j = nz * size + nx;
                    if (state[j] != 1) continue;
                    if (dx != 0 && dz != 0 && (state[z * size + nx] != 1 || state[nz * size + x] != 1)) continue;
                    float dh = height[j] - height[i];
                    float run = dx != 0 && dz != 0 ? 1.4142f * Cell : Cell;
                    if (dh > MaxUp * run || dh < -MaxDown * run) continue;
                    float nc = c + run + Mathf.Max(0f, dh) * 1.5f;
                    if (nc < cost[j]) { cost[j] = nc; parent[j] = i; viaClimb[j] = false; heap.Push(nc, j); }
                }
                if (climbEdges.TryGetValue(i, out var edges))
                    foreach (var (to, ec) in edges)
                    {
                        float nc = c + ec;
                        if (nc < cost[to]) { cost[to] = nc; parent[to] = i; viaClimb[to] = true; heap.Push(nc, to); }
                    }
            }

            // Target: the goal cell if we reached it, else the reachable cell nearest the goal
            // (horizontally), with a small nudge toward cheaper paths.
            int best = -1;
            int goalIdx = Index(goal);
            if (goalIdx >= 0 && !float.IsInfinity(cost[goalIdx]) && Mathf.Abs(height[goalIdx] - goal.y) < 2.5f)
            {
                best = goalIdx;
                plan.ReachesGoal = true;
            }
            else
            {
                float bestScore = float.PositiveInfinity;
                var g = new Vector2(goal.x, goal.z);
                for (int i = 0; i < n; i++)
                {
                    if (float.IsInfinity(cost[i])) continue;
                    var w = World(i);
                    float score = Vector2.Distance(new Vector2(w.x, w.z), g) + cost[i] * 0.02f;
                    if (score < bestScore) { bestScore = score; best = i; }
                }
            }
            if (best < 0) return Done(plan, sw);

            var raw = new List<Vector3>();
            var rawClimb = new List<bool>();
            for (int i = best; i >= 0; i = parent[i]) { raw.Add(World(i)); rawClimb.Add(viaClimb[i]); }
            raw.Reverse();
            rawClimb.Reverse();
            Smooth(raw, rawClimb, Index, plan);
            var end = plan.Points[plan.Points.Count - 1];
            plan.GoalGap = Vector2.Distance(new Vector2(end.x, end.z), new Vector2(goal.x, goal.z));
            return Done(plan, sw);
        }

        private static Plan Done(Plan p, System.Diagnostics.Stopwatch sw)
        {
            p.Ms = (float)sw.Elapsed.TotalMilliseconds;
            return p;
        }

        // String-pull the cell path: skip ahead while the straight line stays on walkable cells
        // with no big height jumps between samples. Climb edges are kept as they are.
        private static void Smooth(List<Vector3> raw, List<bool> climb, Func<Vector3, int> index, Plan plan)
        {
            plan.Points.Add(raw[0]);
            plan.ClimbTo.Add(false);
            int a = 0;
            while (a < raw.Count - 1)
            {
                if (climb[a + 1])
                {
                    plan.Points.Add(raw[a + 1]);
                    plan.ClimbTo.Add(true);
                    plan.Climbs++;
                    a++;
                    continue;
                }
                int b = a + 1;
                // Extend the straight walk as far as it goes, but never across a climb.
                for (int c = raw.Count - 1; c > a + 1; c--)
                {
                    bool crossesClimb = false;
                    for (int k = a + 1; k <= c; k++) if (climb[k]) { crossesClimb = true; break; }
                    if (!crossesClimb && StraightWalkable(raw[a], raw[c], index)) { b = c; break; }
                }
                plan.Points.Add(raw[b]);
                plan.ClimbTo.Add(false);
                a = b;
            }
        }

        private static bool StraightWalkable(Vector3 a, Vector3 b, Func<Vector3, int> index)
        {
            float len = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            int steps = Mathf.CeilToInt(len / (Cell * 0.5f));
            float prevH = a.y;
            for (int s = 1; s <= steps; s++)
            {
                var p = Vector3.Lerp(a, b, s / (float)steps);
                int i = index(p);
                if (i < 0 || state[i] != 1 || float.IsInfinity(cost[i])) return false;
                if (Mathf.Abs(height[i] - prevH) > MaxUp * 0.6f) return false;
                prevH = height[i];
            }
            return true;
        }

        public struct Wall
        {
            public bool Found;          // a grabbable face right ahead
            public float Distance;      // horizontal metres to it
            public float Height;        // metres from our feet to the standable top (if any)
            public float MaxAngle;      // steepest face angle from up seen (90 = sheer, >90 = overhang)
            public bool Overhang;       // leans out over us somewhere on the way up (>105°)
            public Vector3? Landing;    // where we'd stand on top, null if nothing standable within reach
            public float TopSlope;      // slope of the first surface found above the face
            public float CostFactor;    // surface climb modifiers: stamina use / speed (1 = normal)
            public bool Hazard;         // urchin, thorns, poison... somewhere along the way up
            public bool Thin;           // a trunk or pillar, not a wall
            public bool SlideOnly;      // a surface you can only slide down
        }

        // Look up a wall face from its foot along dir: march horizontal rays upwards until they stop
        // hitting the face, then drop rays just past the edge to find somewhere standable. Slopes
        // too steep to stand on (50-90°) count as more wall, since that's where scouts slide back off.
        public static Wall WallProbe(Vector3 feet, Vector3 dir, float maxClimb, List<Bounds> hazards = null)
        {
            if (hazards == null) hazards = HazardBoxes(feet, maxClimb + 8f);
            var w = new Wall { MaxAngle = 0f };
            var mask = HelperFunctions.AllPhysicalExceptCharacter;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return w;
            dir.Normalize();
            if (!Physics.Raycast(feet + Vector3.up * 0.8f, dir, out var face, 3f, mask, QueryTriggerInteraction.Ignore)) return w;
            float faceAngle = Vector3.Angle(face.normal, Vector3.up);
            if (faceAngle < 50f) return w;   // a slope we can walk, not a wall
            // Trunks and thin pillars aren't walls worth climbing: the face has to be there a
            // body-width to either side too.
            var sideways = Vector3.Cross(Vector3.up, dir).normalized;
            int wide = 0;
            foreach (float off in new[] { -0.8f, 0.8f })
                if (Physics.Raycast(feet + Vector3.up * 0.8f + sideways * off, dir, face.distance + 0.9f, mask, QueryTriggerInteraction.Ignore)) wide++;
            if (wide < 2) { w.Thin = true; return w; }
            w.Found = true;
            w.Distance = face.distance;
            w.MaxAngle = faceAngle;
            w.CostFactor = 1f;
            // Some faces carry ClimbModifierSurface (stamina and speed multipliers, slide-only).
            void Surface(Collider c)
            {
                var mod = c != null ? c.GetComponent<ClimbModifierSurface>() : null;
                if (mod == null) return;
                if (mod.onlySlideDown) w.SlideOnly = true;
                w.CostFactor = Mathf.Max(w.CostFactor, mod.staminaUsageMultiplier / Mathf.Max(0.2f, mod.speedMultiplier));
            }
            Surface(face.collider);
            // Follow the same face upward: a hit only continues the wall if it's about where the
            // face was one step down. Something much further back (the next slope behind the lip)
            // means this wall has ended; treating that as more wall hid real tops.
            float faceDist = face.distance;
            for (float h = 1.4f; h <= maxClimb + 0.6f; h += 0.7f)
            {
                var origin = feet + Vector3.up * h;
                if (Physics.Raycast(origin, dir, out var hit, faceDist + 1.2f, mask, QueryTriggerInteraction.Ignore))
                {
                    float ang = Vector3.Angle(hit.normal, Vector3.up);
                    // Anything nasty right where our body would pass on the way up?
                    var body = hit.point - dir * 0.45f;
                    foreach (var hb in hazards) if (hb.SqrDistance(body) < 0.5f * 0.5f) { w.Hazard = true; break; }
                    if (ang >= 50f)
                    {
                        Surface(hit.collider);
                        w.MaxAngle = Mathf.Max(w.MaxAngle, ang);
                        if (ang > 165f) return w;   // a ceiling: not climbable
                        faceDist = hit.distance;
                        continue;
                    }
                }
                // The face stopped (or turned into floor) at this height: look for a place to stand
                // just past the edge, a little below where the rays went clear.
                foreach (float past in new[] { 0.7f, 1.5f, 2.5f, 3.5f, 5f })
                {
                    var down = feet + dir * (faceDist + past) + Vector3.up * (h + 0.6f);
                    if (!Physics.Raycast(down, Vector3.down, out var top, h + 0.4f, mask, QueryTriggerInteraction.Ignore)) continue;
                    float slope = Vector3.Angle(top.normal, Vector3.up);
                    w.TopSlope = slope;
                    float rise = top.point.y - feet.y;
                    if (rise <= MaxUp) continue;   // that's just the ground at the foot
                    if (slope > MaxSlopeDeg) break;   // still too steep to stand: keep climbing
                    if (Physics.CheckCapsule(top.point + Vector3.up * 0.75f, top.point + Vector3.up * 1.6f, 0.3f, mask, QueryTriggerInteraction.Ignore)) continue;
                    w.Height = rise;
                    w.Landing = top.point;
                    w.Overhang = w.MaxAngle > 105f;
                    return w;
                }
            }
            w.Height = maxClimb;
            w.Overhang = w.MaxAngle > 105f;
            return w;
        }

        internal static List<Bounds> HazardBoxes(Vector3 center, float radius)
        {
            var boxes = new List<Bounds>();
            void Add(Component c)
            {
                foreach (var col in c.GetComponentsInChildren<Collider>())
                {
                    var b = col.bounds;
                    if ((b.center - center).sqrMagnitude > radius * radius) continue;
                    b.Expand(new Vector3(1.4f, 2f, 1.4f));   // keep our 0.3 m body well clear
                    boxes.Add(b);
                }
            }
            foreach (var m in UnityEngine.Object.FindObjectsByType<CollisionModifier>(FindObjectsSortMode.None))
                if (m.applyEffects && m.damage > 0f) Add(m);
            foreach (var t in UnityEngine.Object.FindObjectsByType<StatusTrigger>(FindObjectsSortMode.None))
                if (t.addStatus && t.statusAmount > 0f) Add(t);
            foreach (var j in UnityEngine.Object.FindObjectsByType<SlipperyJellyfish>(FindObjectsSortMode.None)) Add(j);
            foreach (var k in UnityEngine.Object.FindObjectsByType<Peak.SpikeTrap>(FindObjectsSortMode.None)) Add(k);
            // Heat, spores...: emitters hurt by distance (no collider), so block their radius.
            foreach (var e in UnityEngine.Object.FindObjectsByType<StatusEmitter>(FindObjectsSortMode.None))
            {
                if (e.amount <= 0f || !e.isActiveAndEnabled) continue;
                var c = e.transform.position;
                if ((c - center).sqrMagnitude > radius * radius) continue;
                float r = e.radius + e.outerFade * 0.5f + 0.6f;
                boxes.Add(new Bounds(c, new Vector3(r * 2f, r * 2f + 2f, r * 2f)));
            }
            return boxes;
        }

        private static bool InHazard(List<Bounds> boxes, Vector3 p)
        {
            var q = p + Vector3.up * 0.9f;
            foreach (var b in boxes) if (b.Contains(q)) return true;
            return false;
        }

        private class MinHeap
        {
            private readonly List<(float c, int i)> a = new List<(float, int)>();
            public int Count => a.Count;

            public void Push(float c, int i)
            {
                a.Add((c, i));
                int k = a.Count - 1;
                while (k > 0)
                {
                    int p = (k - 1) / 2;
                    if (a[p].c <= a[k].c) break;
                    (a[p], a[k]) = (a[k], a[p]);
                    k = p;
                }
            }

            public void Pop(out float c, out int i)
            {
                (c, i) = a[0];
                var last = a[a.Count - 1];
                a.RemoveAt(a.Count - 1);
                if (a.Count == 0) return;
                a[0] = last;
                int k = 0;
                while (true)
                {
                    int l = k * 2 + 1, r = l + 1, m = k;
                    if (l < a.Count && a[l].c < a[m].c) m = l;
                    if (r < a.Count && a[r].c < a[m].c) m = r;
                    if (m == k) break;
                    (a[m], a[k]) = (a[k], a[m]);
                    k = m;
                }
            }
        }
    }
}
