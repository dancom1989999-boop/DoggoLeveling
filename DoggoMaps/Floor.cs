// The ground that titans walk on, for every better map. The game's own is made for its own buildings, so on our maps titans ran into towers, houses and walls.
// Ours is worked out ahead from everything solid that stands there (tools/ways/bake.py of the Quest version, art/ways.pak): flat shapes, 2.4 m and more from every wall.
// The game's own engine makes its walking map from them while the level runs, beside the game. When our map goes, the game's own ground comes back.
// Only whoever moves the titans needs it: the host, or you when you play alone. On the headset the engine can't do this; there trails.c leads them over the same shapes.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using AoQShared;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Floor
    {
        internal const int Slim = 3, Outside = 4;            // the kinds of ground for the engine: 0 wide, Slim only for small titans, Outside behind the wall of Shiganshina
        private const float Dear = 2.5f;                     // a metre of narrow ground counts like this much. The same as FL_NARROW
        private const float SlimMost = 2f;                   // a titan bigger than this does not go through narrow places (the game makes them 1.5 to 3)
        private const float Slide = 9f;                      // m/s: whoever stands in a wall when the ground changes walks out of it

        private sealed class Plan { internal Vector3[][] V = new Vector3[3][]; internal int[][] T = new int[3][]; internal Bounds Box; }
        private sealed class Shadow { internal Transform Real, Wide, Slim; internal float Until, Far; }
        private sealed class Walker { internal NavMeshAgent Agent; internal Transform T; internal Vector3 To; internal float Fast; }

        private static readonly Dictionary<string, Task<Plan>> plans = new Dictionary<string, Task<Plan>>();
        private static string have = "", making = "", level = "";
        private static Task<Plan> reading;
        private static readonly Mesh[] meshes = new Mesh[3];
        private static NavMeshData data;
        private static AsyncOperation digging;
        private static NavMeshDataInstance laid;
        private static NavMeshData[] theirs;
        private static float[] costs;
        private static float next, again;

        private static bool Leads => !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;
        /// <summary>Titans walk on ours now.</summary>
        internal static bool On => have != "";

        /// <summary>Which one belongs to what stands here. "": the game's own.</summary>
        private static string Needed()
        {
            string map = Plugin.Map;
            if (map.Contains("Shiganshina") && TownMap.Stands == 2) return "oldtown";      // for everybody: the old titans follow the place on the ground that each player's own game says
            if (!Leads) return "";
            if (map.Contains("UtgardKeep")) return !Forest.Utgard.Stands ? "" : Forest.Utgard.Grey ? "grey" : "keep";
            if (map.Contains("Training")) return !Forest.Camp.Up ? "" : Forest.Camp.Small ? "campsmall" : "camp";
            if (map.Contains("TitanForest")) return Forest.Here ? "forest" : "";
            if (map.Contains("Shiganshina")) return TownMap.Stands == 1 ? "town" : "";
            return "";
        }

        /// <summary>The file: "DGFL", how many; for each one its name (12), where it lies, how long it is packed and unpacked. Unpacked: how many corners and shapes, the corners in steps
        /// of 5 cm (all x, all y, all z), how many corners each shape has, its kind, and their numbers.</summary>
        private static Plan Read(string name)
        {
            var b = Forest.Bytes("ways.pak");
            if (b == null || b.Length < 8 || BitConverter.ToInt32(b, 0) != 0x4C464744) throw new Exception("ways.pak is missing");
            for (int i = 0, n = BitConverter.ToInt32(b, 4); i < n; i++)
            {
                int h = 8 + i * 24;
                if (System.Text.Encoding.ASCII.GetString(b, h, 12).TrimEnd('\0') != name) continue;
                var packed = new byte[BitConverter.ToInt32(b, h + 16)];
                Buffer.BlockCopy(b, BitConverter.ToInt32(b, h + 12), packed, 0, packed.Length);
                var r = Inflater.All(packed, BitConverter.ToInt32(b, h + 20));
                int vn = BitConverter.ToInt32(r, 0), sn = BitConverter.ToInt32(r, 4), many = 8 + vn * 6, at = many + sn * 2;
                var v = new Vector3[vn];
                for (int k = 0; k < vn; k++) v[k] = new Vector3(BitConverter.ToInt16(r, 8 + k * 2), BitConverter.ToInt16(r, 8 + (vn + k) * 2), BitConverter.ToInt16(r, 8 + (vn * 2 + k) * 2)) * 0.05f;
                var p = new Plan { Box = new Bounds(v[0], Vector3.zero) };
                var t = new[] { new List<int>(), new List<int>(), new List<int>() };
                for (int k = 0; k < sn; k++)
                {
                    int c = r[many + k], a = BitConverter.ToUInt16(r, at);
                    var to = t[r[many + sn + k]];
                    for (int e = 2; e < c; e++)
                    {
                        int q = BitConverter.ToUInt16(r, at + e * 2 - 2), w = BitConverter.ToUInt16(r, at + e * 2);
                        if (Vector3.Cross(v[q] - v[a], v[w] - v[a]).y < 0f) { int x = q; q = w; w = x; }      // the engine only walks on what looks up
                        to.Add(a); to.Add(q); to.Add(w);
                    }
                    at += c * 2;
                }
                foreach (var o in v) p.Box.Encapsulate(o);
                for (int k = 0; k < 3; k++)                      // each kind with its own corners
                {
                    var place = new Dictionary<int, int>();
                    var own = new List<Vector3>();
                    p.T[k] = t[k].ToArray();
                    for (int e = 0; e < p.T[k].Length; e++) { int c = p.T[k][e]; if (!place.TryGetValue(c, out int q)) { place[c] = q = own.Count; own.Add(v[c] + Vector3.down * 0.1f); } p.T[k][e] = q; }
                    p.V[k] = own.ToArray();
                }
                return p;
            }
            throw new Exception("no ground for " + name);
        }

        private static void Begin(string name)
        {
            making = name;
            if (!plans.TryGetValue(name, out reading)) plans[name] = reading = Task.Run(() => Read(name));
        }
        private static void Dig(Plan p)
        {
            var from = new List<NavMeshBuildSource>();
            for (int k = 0; k < 3; k++)
            {
                if (p.T[k].Length == 0) continue;
                meshes[k] = new Mesh { name = "DoggoLeveling_Floor", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = p.V[k], triangles = p.T[k] };
                meshes[k].RecalculateBounds();
                from.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = meshes[k], transform = Matrix4x4.identity, area = k == 0 ? 0 : k == 1 ? Slim : Outside });
            }
            var how = NavMesh.GetSettingsByIndex(0);              // every titan of the game is of this kind
            how.agentRadius = 0.01f;                             // the shapes end as far from the walls as they should already
            how.agentHeight = 2f; how.agentClimb = 1f; how.agentSlope = 45f; how.minRegionArea = 0.5f;
            how.overrideVoxelSize = true; how.voxelSize = p.Box.size.x > 1500f ? 0.7f : 0.5f;      // the forest is four times as big
            how.overrideTileSize = true; how.tileSize = 128;
            data = new NavMeshData(how.agentTypeID) { name = "DoggoLeveling_Floor", hideFlags = HideFlags.DontSave };
            var box = p.Box;
            box.Expand(new Vector3(4f, 10f, 4f));
            digging = NavMeshBuilder.UpdateNavMeshDataAsync(data, how, from, box);
        }

        // the middle and half the size of the game's own ground on each level, so that nothing of another one is taken for it
        private static readonly string[] Levels = { "TitanForest", "Training", "Shiganshina", "UtgardKeep" };
        private static readonly float[,] Boxes = { { 0f, 45.59f, 0f, 5000f }, { 80.4f, 17.36f, 119.5f, 250f }, { 0f, 26.59f, 0f, 600f }, { 80.4f, 8.45f, 119.5f, 250f } };
        private static NavMeshData[] Theirs()
        {
            var all = Array.FindAll(Resources.FindObjectsOfTypeAll<NavMeshData>(), w => w != data && w.name != "DoggoLeveling_Floor");
            int k = Array.FindIndex(Levels, l => Plugin.Map.Contains(l));
            var mine = k < 0 ? all : Array.FindAll(all, w => { var b = w.sourceBounds; return Mathf.Abs(b.center.x - Boxes[k, 0]) < 1f && Mathf.Abs(b.center.y - Boxes[k, 1]) < 1f && Mathf.Abs(b.center.z - Boxes[k, 2]) < 1f && Mathf.Abs(b.extents.x - Boxes[k, 3]) < 1f; });
            return mine.Length > 0 ? mine : all;
        }
        private static void Lay()
        {
            digging = null;
            theirs = Theirs();
            if (theirs.Length == 0) { Scrap(); making = ""; again = Time.unscaledTime + 1e6f; Safe.WarnOnce("floor", "the game's own ground was not found, so it stays"); return; }      // never without a way back
            costs = new[] { NavMesh.GetAreaCost(Slim), NavMesh.GetAreaCost(Outside) };
            NavMesh.RemoveAllNavMeshData();
            NavMesh.SetAreaCost(Slim, Dear); NavMesh.SetAreaCost(Outside, 1f);
            laid = NavMesh.AddNavMeshData(data);
            have = making; making = "";
            foreach (var m in meshes) if (m != null) Object.Destroy(m);
            Array.Clear(meshes, 0, 3);
            Settle();
            next = 0f;
        }
        private static void Scrap()
        {
            if (digging != null && data != null) NavMeshBuilder.Cancel(data);
            digging = null; reading = null;
            foreach (var m in meshes) if (m != null) Object.Destroy(m);
            Array.Clear(meshes, 0, 3);
            if (data != null) Object.Destroy(data);
            data = null;
        }
        /// <summary>sameLevel: the game's own ground is laid again, as it was. After another level was loaded, its own is there already.</summary>
        private static void Back(bool sameLevel)
        {
            if (have != "")
            {
                laid.Remove();
                if (costs != null) { NavMesh.SetAreaCost(Slim, costs[0]); NavMesh.SetAreaCost(Outside, costs[1]); }
                if (sameLevel) foreach (var w in theirs) if (w != null) NavMesh.AddNavMeshData(w);
                if (sameLevel) { Real(); Settle(); }
            }
            Scrap();
            foreach (var s in shadows.Values) { if (s.Wide != null) Object.Destroy(s.Wide.gameObject, 2f); if (s.Slim != null) Object.Destroy(s.Slim.gameObject, 2f); }
            shadows.Clear(); mine.Clear(); follow = ours = null;
            have = making = ""; theirs = null;
            if (!sameLevel) walkers.Clear();
        }

        // ---- whoever walks already ----

        private static readonly List<Walker> walkers = new List<Walker>();
        /// <summary>Everybody gets a place on the new ground. Who stands in a wall walks out of it, nobody jumps.</summary>
        private static void Settle()
        {
            foreach (var w in walkers) if (w.Agent != null) w.Agent.enabled = true;
            walkers.Clear();
            foreach (var a in Object.FindObjectsOfType<NavMeshAgent>())
            {
                if (!a.enabled) continue;
                Vector3 at = a.transform.position;
                if (!NavMesh.SamplePosition(new Vector3(at.x, 0f, at.z), out var on, 90f, Inside)) continue;
                a.enabled = false;
                float far = Flat(at, on.position);
                if (far < 1.5f) { a.enabled = true; continue; }
                walkers.Add(new Walker { Agent = a, T = a.transform, To = on.position, Fast = Mathf.Max(Slide, far / 2.5f) });
            }
        }
        private static void Walk(float dt)
        {
            for (int i = walkers.Count - 1; i >= 0; i--)
            {
                var w = walkers[i];
                if (w.Agent == null || w.Agent.enabled) { walkers.RemoveAt(i); continue; }
                var p = w.T.position;
                w.T.position = Vector3.MoveTowards(p, new Vector3(w.To.x, p.y, w.To.z), w.Fast * dt);
                if (Flat(w.T.position, w.To) > 0.1f) continue;
                if (!Dying(w.T)) w.Agent.enabled = true;
                walkers.RemoveAt(i);
            }
        }
        private static bool Dying(Transform t) { foreach (var c in Plugin.Alive()) if (c != null && c.transform == t) return false; return t.GetComponent<TitanAI_Multi>() != null || t.GetComponent<CrawlerAIMulti>() != null || t.GetComponent<TitanAI>() != null || t.GetComponent<CrawlerAI>() != null; }
        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ---- where they want to go: never into a house. A player on a roof leads them to the closest place below ----

        private static int Inside => On ? 1 | 1 << Slim | (Hole() ? 1 << Outside : 0) : NavMesh.AllAreas;
        private static readonly MethodInfo made = typeof(MapsApi).Assembly.GetType("DoggoLeveling.Breach")?.GetMethod("Made", BindingFlags.Static | BindingFlags.NonPublic);      // an older DoggoLeveling has no holes in the wall
        private static bool Hole() { try { return made != null && ((bool)made.Invoke(null, new object[] { 0 }) || (bool)made.Invoke(null, new object[] { 1 })); } catch (Exception) { return false; } }

        private static readonly Dictionary<Transform, Shadow> shadows = new Dictionary<Transform, Shadow>();
        private static readonly HashSet<Transform> mine = new HashSet<Transform>();
        private static readonly Dictionary<Type, FieldInfo[]> known = new Dictionary<Type, FieldInfo[]>();
        private static Transform[] follow, ours;             // the places the game sends titans to, and mine instead
        private static readonly List<Transform> old = new List<Transform>();

        private static Transform Make(Vector3 at) { var t = new GameObject("DoggoLeveling_Goal").transform; t.position = at; mine.Add(t); return t; }
        private static Shadow Of(Transform real)
        {
            if (!shadows.TryGetValue(real, out var s))
            {
                shadows[real] = s = new Shadow { Real = real, Wide = Make(real.position), Slim = Make(real.position) };
                Put(s, Inside);
            }
            s.Until = Time.time + 30f;
            return s;
        }
        private static void Put(Shadow s, int may)
        {
            var p = s.Real.position;
            if (float.IsInfinity(p.x) || float.IsNaN(p.x)) return;
            p.y = Mathf.Min(p.y, 4f);                         // from far up the closest place is the one below
            float reach = 60f;
            if (!NavMesh.SamplePosition(p, out var on, reach, may))
            {
                if (Time.time < s.Far) return;               // a path of today's town far outside of the old one: looking that far takes time
                s.Far = Time.time + 2f; reach = 400f;
                if (!NavMesh.SamplePosition(p, out on, reach, may)) return;
            }
            s.Slim.position = on.position;
            if (NavMesh.SamplePosition(p, out on, reach, may & ~(1 << Slim))) s.Wide.position = on.position;
        }
        /// <summary>agent, target, path, the ground under the quarry, the quarry itself</summary>
        private static FieldInfo[] Fields(Component t)
        {
            var k = t.GetType();
            if (!known.TryGetValue(k, out var f))
            {
                bool many = Safe.Field(k, "groundPosTarget") != null;
                known[k] = f = new[] { Safe.Field(k, "agent"), Safe.Field(k, "target"), Safe.Field(k, "path"), Safe.Field(k, many ? "groundPosTarget" : "playerGroundPos"), Safe.Field(k, many ? "playerPosTarget" : "playerPos") };
            }
            return f;
        }
        private static Transform Get(Component t, FieldInfo f) => f != null ? Safe.Get<Transform>(t, f) : null;

        private static void Lead()
        {
            int may = Inside;
            old.Clear();
            foreach (var p in shadows) { if (p.Key == null || Time.time > p.Value.Until) old.Add(p.Key); else Put(p.Value, may); }
            foreach (var k in old) { var s = shadows[k]; shadows.Remove(k); mine.Remove(s.Wide); mine.Remove(s.Slim); if (s.Wide != null) Object.Destroy(s.Wide.gameObject, 5f); if (s.Slim != null) Object.Destroy(s.Slim.gameObject, 5f); }
            var pm = PlayerManager.instance;
            if (pm != null && pm.pathFollower != null && pm.pathFollower.Length > 0 && pm.pathFollower != ours)      // new ones begin there, too
            {
                follow = pm.pathFollower;
                ours = Array.ConvertAll(follow, f => f != null ? Of(f).Wide : null);
                pm.pathFollower = ours;
            }
            if (follow != null) foreach (var f in follow) if (f != null) Of(f);
            foreach (var t in Plugin.Alive())
            {
                if (t == null) continue;
                var f = Fields(t);
                var a = f[0] != null ? Safe.Get<NavMeshAgent>(t, f[0]) : null;
                bool big = t.transform.lossyScale.y > SlimMost;
                if (a != null && a.isActiveAndEnabled && a.isOnNavMesh)
                {
                    int want = NavMesh.AllAreas & ~(big && NavMesh.SamplePosition(a.nextPosition, out var on, 1f, NavMesh.AllAreas) && (on.mask & 1 << Slim) == 0 ? 1 << Slim : 0);      // a big one that stands on narrow ground may walk out of it
                    if (a.areaMask != want) a.areaMask = want;
                    a.SetAreaCost(Slim, Dear);
                }
                Transform target = Get(t, f[1]), path = Get(t, f[2]), low = Get(t, f[3]), quarry = Get(t, f[4]);
                if (path != null && !mine.Contains(path)) { var s = Of(path); Safe.Set(t, f[2], big ? s.Wide : s.Slim); if (target == path) Safe.Set(t, f[1], big ? s.Wide : s.Slim); }
                if (low != null && (quarry != null || !mine.Contains(low)))
                {
                    var s = Of(quarry != null ? quarry : low);
                    var to = big ? s.Wide : s.Slim;
                    if (low != to) { Safe.Set(t, f[3], to); grounds[to] = low; if (target == low) Safe.Set(t, f[1], to); }
                }
            }
        }
        private static readonly Dictionary<Transform, Transform> grounds = new Dictionary<Transform, Transform>();      // which place of the game's each of mine stands for

        /// <summary>Everybody goes where the game sends him again.</summary>
        private static void Real()
        {
            var back = new Dictionary<Transform, Transform>();
            foreach (var s in shadows.Values) { if (s.Wide != null) back[s.Wide] = s.Real; if (s.Slim != null) back[s.Slim] = s.Real; }
            foreach (var g in grounds) if (g.Key != null && g.Value != null && !mine.Contains(g.Value)) back[g.Key] = g.Value;
            grounds.Clear();
            var pm = PlayerManager.instance;
            if (pm != null && ours != null && pm.pathFollower == ours) pm.pathFollower = follow;
            foreach (var t in Plugin.Alive())
            {
                if (t == null) continue;
                var f = Fields(t);
                for (int i = 1; i < 4; i++) { var is_ = Get(t, f[i]); if (is_ != null && back.TryGetValue(is_, out var real) && real != null) Safe.Set(t, f[i], real); }
                var a = f[0] != null ? Safe.Get<NavMeshAgent>(t, f[0]) : null;
                if (a != null) a.areaMask = NavMesh.AllAreas;
            }
        }

        internal static void Tick()
        {
            if (level != Plugin.Map) { level = Plugin.Map; Back(false); again = 0f; }
            if (have != "" && !laid.valid) Back(false);          // the same level once more: the engine threw ours away with the rest
            string want = Needed();
            if (have != "" && have != want) Back(true);
            if (making != "" && making != want) { Scrap(); making = ""; }
            if (have == "" && making == "" && want != "" && Time.unscaledTime >= again) Begin(want);
            if (making != "" && digging == null && reading != null && reading.IsCompleted)
            {
                if (reading.IsFaulted) { Safe.WarnOnce("floorread", "the ground for titans: " + reading.Exception.InnerException?.Message); Scrap(); making = ""; again = Time.unscaledTime + 1e6f; return; }
                Dig(reading.Result);
            }
            if (digging != null && digging.isDone) Lay();
            if (walkers.Count > 0) Walk(Time.deltaTime);
            if (have == "" || Time.time < next) return;
            next = Time.time + 0.2f;
            if (Leads) Lead();
        }
    }
}
