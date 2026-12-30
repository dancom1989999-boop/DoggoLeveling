// The new Shiganshina: tall gates with a crowned sun, the headquarters of the Garrison with its clock tower, six churches, watch towers, stone bridges, boats on
// the canal, a home with a garden near the inner gate, houses you can walk into, stalls, carts, barrels, lamps, trees, and a wood on the hills outside.
// Made from our Blender map by tools/town/townmap.py of the Quest version. The host switches it, and everybody with the mod sees it. The game's houses stay where they
// are, but for the few that ours replace, and the streets stay free, so titans walk as before. While the Wall Ripper is there it all sinks into the ground, and
// the game's own houses stand in their places again, so he has all of them. The same as townmap.inc of the Quest version.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class TownMap
    {
        private const string RoomKey = "dgTown";
        private sealed class Form { internal Vector3[] V, Solid; internal Vector2[] Uv; internal int[] T; internal byte[] Light; internal float Size; }
        private struct Put { internal int Form; internal Vector3 At; internal float Turn, Size; }
        private sealed class Piece { internal Vector3 At; internal float Far, Wide; internal int First, Count; internal GameObject Go; internal Mesh Mesh, Solid; internal Task<Made> Making; internal Task Baking; internal Piece Under; internal bool Over; internal Renderer Draw; }
        private sealed class Made { internal Vector3[] V, N, Solid; internal Vector2[] Uv; internal Color32[] C; internal int[] T, St; }
        private sealed class Plan { internal Vector2[] Gone; internal Form[] Forms; internal Piece[] Pieces; internal Put[] Puts; internal Vector4[] Fills = new Vector4[0]; internal Vector4 Start; internal Vector2[] Titans, Earth; internal float[][] Blocks; }
        private sealed class Old { internal Renderer R; internal Collider C; }

        private static ConfigEntry<bool> wanted, wantOld, wantOldTitans;
        private static readonly Plan[] plans = new Plan[3];  // read once, kept for the next time. 1: the new map, 2: the one of the old game
        private static readonly Task<Plan>[] readings = new Task<Plan>[3];
        private static Plan plan;                            // the one that stands here
        private static int cur;
        private static readonly List<Old> olds = new List<Old>();
        private static Material sum, near;                   // the light on the corners (Forest.Solid), and the one that is drawn
        private static Texture2D sheet;
        private static bool up, hid;
        private static int says = -1;
        private static float next, nextRoom, low, began;
        private static string level = "", problem = "";

        internal static void Init()
        {
            wanted = Plugin.Cfg.Bind("Maps", "NewShiganshina", false, "The new Shiganshina: gates, headquarters, churches, towers, houses to walk into, stalls and trees. In a server the host decides.");
            wantOldTitans = Plugin.Cfg.Bind("Maps", "OldTitansOnly", false, "On the old Shiganshina, when you are the host: only the old titans come. It does nothing on other maps.");
            wantOld = Plugin.Cfg.Bind("Maps", "OldShiganshina", false, "The Shiganshina of the old game (0.3) instead of the one of today. In a server the host decides.");
        }
        private static bool Map => Plugin.Map.Contains("Shiganshina");
        private static int Mine => wantOld != null && wantOld.Value ? 2 : wanted != null && wanted.Value ? 1 : 0;
        internal static int Which => PhotonNetwork.InRoom ? Mathf.Clamp(says, 0, 2) : Mine;
        internal static bool Wanted => Which == 1;
        internal static bool OldWanted => Which == 2;
        internal static bool Here => Wanted && Map;
        internal static bool OldHere => OldWanted && Map;
        internal static string Status() => !Wanted ? Forest.Mine ? "The new Shiganshina is off." : "The new Shiganshina is off. Only the host of this server can switch it." : problem != "" ? problem : up ? Rip.Open ? "It is under the ground while the Wall Ripper is here." : "The new Shiganshina is on." : "The new Shiganshina is on. You see it on the map Shiganshina.";
        internal static string OldStatus() => !OldWanted ? Forest.Mine ? "The old Shiganshina is off." : "The old Shiganshina is off. Only the host of this server can switch it." : problem != "" ? problem : up && cur == 2 ? hid ? "The old Shiganshina stands." : "Being built.." : Map ? "Being built.." : "You see it on the map Shiganshina.";
        internal static void Set(bool yes) => Choose(yes ? 1 : 0);
        internal static void SetOld(bool yes) => Choose(yes ? 2 : 0);
        private static void Choose(int to)
        {
            if (!Forest.Mine) { Plugin.Say("Only the host can switch the map. You can use the new look", true); return; }
            if (to == 2 && Rip.Open) { Plugin.Say("Not while the Wall Ripper is here", true); return; }
            int was = Which;
            wanted.Value = to == 1; wantOld.Value = to == 2;
            if (PhotonNetwork.InRoom) { Tell(to); says = to; }
            next = 0f; problem = "";
            string name = (to == 0 ? was : to) == 2 ? "The old Shiganshina" : "The new Shiganshina";
            Plugin.Say(to > 0 ? name + ": on" + (Map ? "" : ". Go to the map Shiganshina to see it") : name + ": off");
        }
        private static void Tell(int yes) => PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { RoomKey, yes } });
        private static void Ask()
        {
            if (Time.unscaledTime < nextRoom) return;
            nextRoom = Time.unscaledTime + 0.5f;
            says = PhotonNetwork.InRoom && Link.Room(RoomKey) is int n ? n : -1;
            if (says < 0 && PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient && Mine > 0) { says = Mine; Tell(says); }      // a new server, and the host has it on
        }

        /// <summary>The file: how many of each; the houses that go; the forms; the pieces; what stands in each piece; then the corners, all low halves and then all high halves.</summary>
        private static Plan Read(byte[] pak)
        {
            var packed = new byte[pak.Length - 4];
            Buffer.BlockCopy(pak, 4, packed, 0, packed.Length);
            var raw = Inflater.All(packed, BitConverter.ToInt32(pak, 0));
            int at = 0;
            int I() { at += 4; return BitConverter.ToInt32(raw, at - 4); }
            float F() { at += 4; return BitConverter.ToSingle(raw, at - 4); }
            var p = new Plan { Gone = new Vector2[I()], Forms = new Form[I()], Pieces = new Piece[I()], Puts = new Put[I()] };
            for (int i = 0; i < p.Gone.Length; i++) p.Gone[i] = new Vector2(F(), F());
            var mid = new Vector4[p.Forms.Length];
            for (int i = 0; i < p.Forms.Length; i++) { mid[i] = new Vector4(F(), F(), F(), F()); p.Forms[i] = new Form { V = new Vector3[I()], T = new int[I()], Solid = new Vector3[I()] }; }
            for (int i = 0; i < p.Pieces.Length; i++) { p.Pieces[i] = new Piece { At = new Vector3(F(), F(), F()), Far = F() }; int u = I(); if (u > 0) p.Pieces[i].Under = p.Pieces[u - 1]; p.Pieces[i].First = I(); p.Pieces[i].Count = I(); }
            for (int i = 0; i < p.Puts.Length; i++) p.Puts[i] = new Put { Form = I(), At = new Vector3(F(), F(), F()), Turn = F(), Size = F() };
            for (int f = 0; f < p.Forms.Length; f++)
            {
                var o = p.Forms[f];
                Vector3 c = mid[f];
                for (int part = 0; part < 2; part++)
                {
                    var v = part == 0 ? o.V : o.Solid;
                    int n = v.Length, rows = part == 0 ? 5 : 3, half = n * rows, start = at;
                    float Get(int row, int i) => (short)(raw[start + row * n + i] | raw[start + half + row * n + i] << 8);
                    for (int i = 0; i < n; i++) v[i] = new Vector3(Get(0, i), Get(1, i), Get(2, i)) / mid[f].w + c;
                    if (part == 0)
                    {
                        o.Uv = new Vector2[n];
                        for (int i = 0; i < n; i++) { o.Uv[i] = new Vector2(Get(3, i), Get(4, i)) / 32767f; o.Size = Mathf.Max(o.Size, (v[i] - c).magnitude); }
                    }
                    at += half * 2;
                    if (part == 0) { o.Light = new byte[n]; Buffer.BlockCopy(raw, at, o.Light, 0, n); at += n;
                        int tn = o.T.Length, newest = 0;     // which corners make a triangle: how far each is behind the newest one
                        for (int i = 0; i < tn; i++) { int id = newest - (raw[at + i] | raw[at + tn + i] << 8); if (id == newest) newest++; o.T[i] = id; }
                        at += tn * 2;
                    }
                }
            }
            if (at + 4 <= raw.Length)                        // where gas and blades are
            {
                p.Fills = new Vector4[I()];
                for (int i = 0; i < p.Fills.Length; i++) p.Fills[i] = new Vector4(F(), F(), F(), F());
            }
            if (at + 24 <= raw.Length)                       // the old map: where you arrive, where titans begin, what they go round, and the earth of the streets
            {
                p.Start = new Vector4(F(), F(), F(), F());
                p.Titans = new Vector2[I()];
                for (int i = 0; i < p.Titans.Length; i++) p.Titans[i] = new Vector2(F(), F());
                p.Blocks = new float[I()][];
                for (int i = 0; i < p.Blocks.Length; i++) p.Blocks[i] = new[] { F(), F(), F(), F(), F() };
                p.Earth = new Vector2[I()];
                for (int i = 0; i < p.Earth.Length; i++) p.Earth[i] = new Vector2(F(), F());
            }
            foreach (var q in p.Pieces)
                for (int i = q.First; i < q.First + q.Count; i++) { var u = p.Puts[i]; q.Wide = Mathf.Max(q.Wide, (q.Count == 1 ? 0f : (u.At - q.At).magnitude) + p.Forms[u.Form].Size * u.Size); }
            return p;
        }

        /// <summary>All the numbers of a piece. Runs beside the game.</summary>
        private static Made Make(Plan plan, Piece q)
        {
            int n = 0, sn = 0, tn = 0;
            for (int i = q.First; i < q.First + q.Count; i++) { n += plan.Forms[plan.Puts[i].Form].V.Length; tn += plan.Forms[plan.Puts[i].Form].T.Length; sn += plan.Forms[plan.Puts[i].Form].Solid.Length; }
            var o = new Made { V = new Vector3[n], N = new Vector3[n], Solid = new Vector3[sn], Uv = new Vector2[n], C = new Color32[n], T = new int[tn], St = Count(sn) };
            int a = 0, b = 0, e = 0;
            for (int i = q.First; i < q.First + q.Count; i++)
            {
                var u = plan.Puts[i];
                var f = plan.Forms[u.Form];
                float c = Mathf.Cos(u.Turn) * u.Size, d = Mathf.Sin(u.Turn) * u.Size;
                Vector3 off = u.At - q.At;
                foreach (int t in f.T) o.T[e++] = a + t;
                for (int k = 0; k < f.V.Length; k++)
                {
                    var w = f.V[k];
                    float l = f.Light[k] * 0.6f;             // up to 1.2 times the picture, and half as bright as meant (Forest.Solid)
                    o.C[a] = new Color32((byte)l, (byte)(l * 0.98f), (byte)(l * 0.95f), 255);
                    o.Uv[a] = f.Uv[k];
                    o.V[a++] = new Vector3(w.x * c - w.z * d, w.y * u.Size, w.x * d + w.z * c) + off;
                }
                foreach (var w in f.Solid) o.Solid[b++] = new Vector3(w.x * c - w.z * d, w.y * u.Size, w.x * d + w.z * c) + off;
            }
            for (int i = 0; i + 2 < tn; i += 3) o.N[o.T[i]] = o.N[o.T[i + 1]] = o.N[o.T[i + 2]] = Vector3.Cross(o.V[o.T[i + 1]] - o.V[o.T[i]], o.V[o.T[i + 2]] - o.V[o.T[i]]).normalized;      // only corners of the same flat side are shared
            return o;
        }

        private static void Build(Piece q, Made o)
        {
            q.Go = new GameObject("DoggoLeveling_Town") { hideFlags = HideFlags.DontSave };
            q.Go.transform.position = q.At + Vector3.down * low;
            q.Mesh = new Mesh { name = "DoggoLeveling_Town", vertices = o.V, normals = o.N, uv = o.Uv, colors32 = o.C, triangles = o.T };
            q.Mesh.RecalculateBounds();
            q.Mesh.UploadMeshData(true);
            q.Go.AddComponent<MeshFilter>().sharedMesh = q.Mesh;
            var draw = q.Go.AddComponent<MeshRenderer>();
            if (near == null && sum != null) { Forest.Layers(draw, sum, true); near = draw.sharedMaterial; }
            draw.sharedMaterial = near;
            q.Draw = draw;
            draw.enabled = !q.Over;
            Cover(q, true);
            if (o.Solid.Length < 3) return;
            q.Solid = new Mesh { name = "DoggoLeveling_TownSolid", vertices = o.Solid, triangles = o.St };
            int id = q.Solid.GetInstanceID();
            q.Baking = Task.Run(() => Physics.BakeMesh(id, false));       // the slow part of something to stand on, also beside the game
        }
        /// <summary>What you bump into sits on a thing of its own: on the same one, the engine first tries the shape that is drawn, and complains.</summary>
        /// <summary>Every building is there up to three times (quest/tools/lodpack.py): the simplest one always, a better one over it when you come closer. The one under it is not drawn meanwhile, but you stand on it.</summary>
        private static void Cover(Piece q, bool over)
        {
            if (q.Under == null) return;
            q.Under.Over = over;
            if (q.Under.Draw != null) q.Under.Draw.enabled = !over;
        }
        private static void Harden(Piece q)
        {
            q.Baking = null;
            var go = new GameObject("DoggoLeveling_TownSolid") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(q.Go.transform, false);
            go.AddComponent<MeshCollider>().sharedMesh = q.Solid;
        }
        private static int[] Count(int n) { var t = new int[n]; for (int i = 0; i < n; i++) t[i] = i; return t; }
        private static void Drop(Piece q)
        {
            if (q.Go != null) { Object.Destroy(q.Go); Cover(q, false); }
            q.Draw = null;
            if (q.Mesh != null) Object.Destroy(q.Mesh);
            if (q.Solid != null) Object.Destroy(q.Solid);
            q.Go = null; q.Mesh = q.Solid = null; q.Making = null; q.Baking = null;
        }

        /// <summary>Reads the file beside the game: already in the menu, when the new map is wanted, so it is there when the level opens.</summary>
        private static void Get(int which) => readings[which] = Task.Run(() => { string f = which == 2 ? "old_map.pak" : "shig_map.pak"; var b = Forest.Bytes(f); if (b == null) throw new Exception(f + " is missing"); return Read(b); });

        private static void Hide(bool yes)
        {
            hid = yes;
            foreach (var o in olds) { if (o.R != null) o.R.enabled = !yes; if (o.C != null) o.C.enabled = !yes; }
            Refills(yes);
            if (cur == 2 || oldRoot != null) Swap(yes);
        }

        private static GameObject oldFills;                  // the game's own refill boxes: they would stand in the walls of our churches
        private static readonly List<GameObject> fills = new List<GameObject>();
        private static void Refills(bool ours)
        {
            if (oldFills == null) oldFills = GameObject.Find("Refills");
            if (oldFills == null || plan == null || plan.Fills.Length == 0) return;
            if (ours && fills.Count == 0 && oldFills.transform.childCount > 0)
            {
                var from = oldFills.transform.GetChild(0).gameObject;
                foreach (var f in plan.Fills)                // the same box as the game's, unseen: what you see is a stand of ours
                {
                    var o = Object.Instantiate(from, new Vector3(f.x, f.y + 0.9f, f.z), from.transform.rotation);
                    foreach (var r in o.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                    foreach (Transform k in o.transform) k.gameObject.SetActive(false);
                    o.transform.localScale = Vector3.one * 18f;
                    fills.Add(o);
                }
            }
            foreach (var o in fills) if (o != null) o.SetActive(ours);
            oldFills.SetActive(!ours);
        }

        private static void Find()
        {
            olds.Clear();
            foreach (var c in Object.FindObjectsOfType<MeshCollider>())
            {
                var t = c.transform;
                bool castle = c.gameObject.name == "Castle";
                if (!castle && !c.gameObject.name.StartsWith("House", StringComparison.Ordinal)) continue;
                bool gone = castle;
                foreach (var g in plan.Gone) gone |= Mathf.Abs(g.x - t.position.x) < 0.4f && Mathf.Abs(g.y - t.position.z) < 0.4f;
                if (!gone) continue;
                olds.Add(new Old { C = c, R = c.GetComponent<Renderer>() });
            }
        }

        // ---- the old titans (NetworkTitan): only on the old map, and only the host's game makes them ----

        internal static bool OldTitansWanted => wantOldTitans != null && wantOldTitans.Value;
        internal static bool OldTitansNow => OldTitansWanted && OldHere && up && cur == 2 && hid && PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient;
        internal static void SetOldTitans(bool yes) { wantOldTitans.Value = yes; Plugin.Say(yes ? "Only old titans: on" + (OldHere ? "" : ". They come on the old Shiganshina") : "Only old titans: off"); }
        internal static string OldTitansStatus() => !OldTitansWanted ? "Today's titans come." : OldTitansNow ? "Only old titans come now. Those of today that are here already stay until they fall." : !OldHere ? "It waits for the old Shiganshina. On every other map it does nothing." : !PhotonNetwork.InRoom ? "Old titans need a server: alone, today's titans come." : PhotonNetwork.IsMasterClient ? "It begins when the map stands." : "Only the host of this server decides which titans come.";
        private static readonly FieldInfo fMost = Safe.Field(typeof(NetworkSceneController), "maxTitans");
        /// <summary>A free place in the streets for one more. False: there are enough.</summary>
        internal static bool OldTitan(out Vector3 at)
        {
            at = Vector3.zero;
            if (plan == null || plan.Titans == null || plan.Titans.Length == 0) return false;
            var all = Object.FindObjectsOfType<NetworkEnemyController>();
            var by = Object.FindObjectOfType<NetworkSceneController>();
            int most = by != null ? Safe.Get(by, fMost, 12) : 12, here = 0;
            foreach (var t in all) if (!t.dying) here++;
            if (here + Object.FindObjectsOfType<TitanAI_Multi>().Length >= most) return false;
            float best = -1f;
            for (int k = 0; k < 4; k++)                      // of a few places the one that is farthest from other titans
            {
                var q = plan.Titans[UnityEngine.Random.Range(0, plan.Titans.Length)];
                var p = new Vector3(q.x, 0f, q.y);
                float near = 1e9f;
                foreach (var t in all) near = Mathf.Min(near, (t.transform.position - p).sqrMagnitude);
                if (near > best) { best = near; at = p; }
            }
            if (NavMesh.SamplePosition(at, out var on, 60f, NavMesh.AllAreas)) at = on.position;
            return true;
        }

        // ---- the map of the old game: everything of today's goes, and you, the titans and their ways come along ----

        private static GameObject oldRoot, spawn, begins;
        private static Terrain field;
        private static Vector3 spawnWas;
        private static readonly List<KeyValuePair<Transform, Vector3>> beginsWas = new List<KeyValuePair<Transform, Vector3>>();
        private static readonly List<GameObject> floors = new List<GameObject>();
        private static readonly List<Object> floorThings = new List<Object>();
        private static NavMeshData[] waysWas;
        private static readonly List<NavMeshData> ways = new List<NavMeshData>();
        private static readonly List<NavMeshDataInstance> laid = new List<NavMeshDataInstance>();
        private static AsyncOperation digging;
        private static bool hadRoot;
        private static int dug;
        private static bool arrive, away;
        private static float nextMove, moveEnds;

        private static bool AllThere()
        {
            foreach (var q in plan.Pieces) if (q.Far > 800f && (q.Go == null || q.Making != null || q.Baking != null)) return false;
            return true;
        }

        private static void Swap(bool ours)
        {
            if (ours)
            {
                if (oldRoot == null) oldRoot = GameObject.Find("New Shiganshina");
                hadRoot = oldRoot != null;
                if (hadRoot) oldRoot.SetActive(false);
                if (field == null) field = Terrain.activeTerrain;
                if (field != null) field.enabled = false;    // still there to stand on
                if (floors.Count == 0) Floor();
                foreach (var f in floors) if (f != null) f.SetActive(true);
                if (spawn == null) { spawn = GameObject.Find("PlayerSpawn"); if (spawn != null) spawnWas = spawn.transform.position; }
                if (spawn != null) spawn.transform.position = plan.Start;
                if (begins == null)
                {
                    begins = GameObject.Find("TitanTransforms");
                    beginsWas.Clear();
                    if (begins != null) foreach (Transform t in begins.transform) beginsWas.Add(new KeyValuePair<Transform, Vector3>(t, t.position));
                }
                foreach (var b in beginsWas)
                {
                    int k;
                    if (b.Key != null && b.Key.name.StartsWith("Titan", StringComparison.Ordinal) && int.TryParse(b.Key.name.Substring(5), out k) && k > 0 && k <= plan.Titans.Length) b.Key.position = new Vector3(plan.Titans[k - 1].x, b.Value.y, plan.Titans[k - 1].y);
                }
                Dig();
                arrive = true; away = false;
            }
            else
            {
                if (oldRoot != null) oldRoot.SetActive(true);
                if (field != null) field.enabled = true;
                foreach (var f in floors) if (f != null) f.SetActive(false);
                foreach (var b in beginsWas) if (b.Key != null) b.Key.position = b.Value;
                Fill();
                if (spawn != null) { spawn.transform.position = spawnWas; arrive = away = true; }
            }
            nextMove = 0f; moveEnds = Time.unscaledTime + 20f;
        }

        /// <summary>Everybody to where this map begins, a step apart.</summary>
        private static void Move()
        {
            if (!arrive || Time.unscaledTime < nextMove) return;
            nextMove = Time.unscaledTime + 0.3f;
            if (Time.unscaledTime > moveEnds || !Map || Gym.Inside) { arrive = false; return; }
            Vector3 to = away ? spawnWas : (Vector3)plan.Start;
            if (PhotonNetwork.InRoom) to.x += (PhotonNetwork.LocalPlayer.ActorNumber % 9 - 4) * 1.2f;
            Physics.SyncTransforms();
            if (!Physics.Raycast(to + Vector3.up * 2f, Vector3.down, out var on, 8f, ~0, QueryTriggerInteraction.Ignore)) return;
            if (Admin.Place(on.point, true) == null) arrive = false;       // not while you are dead or grabbed: a little later
        }

        private static Texture2D Ground(string name)
        {
            var b = Forest.Bytes(name + ".jpg");
            if (b == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = "DoggoLeveling_" + name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            if (!t.LoadImage(b, true)) { Object.Destroy(t); return null; }
            floorThings.Add(t);
            return t;
        }
        private static void Floor()
        {
            var grass = new[] { new Vector2(-500f, -500f), new Vector2(-500f, 500f), new Vector2(500f, 500f), new Vector2(-500f, -500f), new Vector2(500f, 500f), new Vector2(500f, -500f) };
            for (int k = 0; k < 2; k++)
            {
                var pic = Ground(k == 0 ? "old_grass" : "old_dirt");
                var e = k == 0 ? grass : plan.Earth;
                if (pic == null) continue;
                var v = new Vector3[e.Length]; var uv = new Vector2[e.Length]; var n = new Vector3[e.Length]; var c = new Color32[e.Length];
                for (int i = 0; i < e.Length; i++) { v[i] = new Vector3(e[i].x, k * 0.05f + 0.03f, e[i].y); uv[i] = e[i] / 2f; n[i] = Vector3.up; c[i] = new Color32(127, 127, 127, 255); }
                var m = new Mesh { name = "DoggoLeveling_OldGround", vertices = v, uv = uv, normals = n, colors32 = c, triangles = Count(e.Length) };
                m.RecalculateBounds();
                var go = new GameObject("DoggoLeveling_OldGround") { hideFlags = HideFlags.DontSave };
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var draw = go.AddComponent<MeshRenderer>();
                var mat = Forest.Solid("OldGround", pic, Color.white, true, 2000 + k * 2, null);
                if (mat != null) { Forest.Layers(draw, mat, true); grounds.Add(mat); }
                else { var plain = Shader.Find("Unlit/Texture"); if (plain != null) { draw.sharedMaterial = new Material(plain) { mainTexture = pic }; floorThings.Add(draw.sharedMaterial); } }
                floors.Add(go); floorThings.Add(m);
            }
        }
        private static readonly List<Material> grounds = new List<Material>();

        /// <summary>The ways of titans belong to the streets of today. For the old streets new ones are worked out, beside the game.</summary>
        private static void Dig()
        {
            if (ways.Count > 0) { if (digging == null) Open(); return; }
            var from = new List<NavMeshBuildSource> { new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(660f, 0.2f, 700f), transform = Matrix4x4.TRS(new Vector3(0f, -0.1f, -17f), Quaternion.identity, Vector3.one), area = 0 } };
            foreach (var b in plan.Blocks) from.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(b[2], 30f, b[3]), transform = Matrix4x4.TRS(new Vector3(b[0], 14f, b[1]), Quaternion.Euler(0f, -b[4] * Mathf.Rad2Deg, 0f), Vector3.one), area = 1 });
            sources = from;
            for (int i = 0; i < NavMesh.GetSettingsCount(); i++) ways.Add(new NavMeshData(NavMesh.GetSettingsByIndex(i).agentTypeID));
            dug = 0;
            DigNext();
        }
        private static List<NavMeshBuildSource> sources;
        private static void DigNext()
        {
            if (dug >= ways.Count) { digging = null; sources = null; Open(); return; }
            var how = NavMesh.GetSettingsByIndex(dug);
            how.agentRadius = Mathf.Max(how.agentRadius, 1.5f);
            digging = NavMeshBuilder.UpdateNavMeshDataAsync(ways[dug], how, sources, new Bounds(new Vector3(0f, 5f, -17f), new Vector3(662f, 40f, 702f)));
            dug++;
        }
        private static void Open()
        {
            if (waysWas == null) waysWas = Array.FindAll(Resources.FindObjectsOfTypeAll<NavMeshData>(), w => !ways.Contains(w));
            foreach (var i in laid) i.Remove();
            laid.Clear();
            NavMesh.RemoveAllNavMeshData();
            foreach (var w in ways) laid.Add(NavMesh.AddNavMeshData(w));
            Settle();
        }
        private static void Fill()                               // back to the ways of today
        {
            foreach (var i in laid) i.Remove();              // only ours: after another level was loaded, its own are there already
            laid.Clear();
            if (waysWas == null) return;
            if (oldRoot == null) { waysWas = null; return; }
            foreach (var w in waysWas) if (w != null) NavMesh.AddNavMeshData(w);
            waysWas = null;
            Settle();
        }
        /// <summary>Whoever is walking already gets a place on the new ways.</summary>
        private static void Settle()
        {
            foreach (var a in Object.FindObjectsOfType<NavMeshAgent>())
            {
                if (!a.enabled) continue;
                Vector3 at = a.transform.position;
                if (!NavMesh.SamplePosition(at, out var on, 90f, NavMesh.AllAreas)) continue;
                a.enabled = false;
                a.transform.position = on.position;
                a.enabled = true;
            }
        }

        private static void Down()
        {
            if (digging != null) { foreach (var w in ways) if (w != null) NavMeshBuilder.Cancel(w); digging = null; }
            if (plan != null) foreach (var q in plan.Pieces) Drop(q);
            if (hid) Hide(false); else Fill();
            foreach (var o in fills) if (o != null) Object.Destroy(o);
            fills.Clear(); oldFills = null;
            foreach (var f in floors) if (f != null) Object.Destroy(f);
            foreach (var g in grounds) Forest.Drop(g);
            foreach (var t in floorThings) if (t != null) Object.Destroy(t);
            foreach (var w in ways) if (w != null) Object.Destroy(w);
            floors.Clear(); grounds.Clear(); floorThings.Clear(); ways.Clear(); beginsWas.Clear();
            oldRoot = spawn = begins = null; field = null; waysWas = null; sources = null;
            olds.Clear();
            if (sum != null) Forest.Drop(sum); else if (near != null) Object.Destroy(near);
            if (sheet != null) Object.Destroy(sheet);
            sum = near = null; sheet = null; up = hid = false; low = 0f;
        }

        internal static void Tick()
        {
            Ask();
            if (level != Plugin.Map) { level = Plugin.Map; Down(); arrive = false; problem = ""; next = Time.unscaledTime + 0.2f; began = Time.unscaledTime; }
            if (digging != null && digging.isDone) DigNext();
            Move();
            if (up && (cur != Which || hid && (cur == 2 ? hadRoot && oldRoot == null : olds.Count > 0 && olds[0].C == null))) { Down(); next = Time.unscaledTime + 0.5f; began = Time.unscaledTime; }      // another one is wanted, or the same level was loaded once more
            if (up)                                          // the Wall Ripper: everything of ours goes into the ground, and the game's own houses are his
            {
                bool open = Rip.Open;
                float to = open ? 130f : 0f;
                if (open && hid) Hide(false);
                if (low != to)
                {
                    low = open ? Mathf.Min(130f, low + Time.deltaTime * (12f + low * 0.6f)) : 0f;
                    foreach (var q in plan.Pieces) if (q.Go != null) { q.Go.transform.position = q.At + Vector3.down * low; if (q.Go.activeSelf != low < 130f) q.Go.SetActive(low < 130f); }
                }
                if (open) return;
                if (!hid && (cur != 2 || AllThere())) Hide(true);
            }
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.05f;
            var pm = PlayerManager.instance;
            int which = Which;
            if (which == 0 || !Map) { if (which > 0 && plans[which] == null && readings[which] == null) Get(which); if (up) Down(); next = Time.unscaledTime + 0.5f; return; }
            if (problem != "" || pm == null || pm.player == null) return;
            if (plans[which] == null)
            {
                if (readings[which] == null) Get(which);
                if (!readings[which].IsCompleted) return;
                if (readings[which].IsFaulted) { problem = "The map could not be read."; Safe.WarnOnce("townmap" + which, "the map of Shiganshina: " + readings[which].Exception.InnerException); return; }
                plans[which] = readings[which].Result;
            }
            if (!up)
            {
                if (Rip.Open) return;
                plan = plans[which]; cur = which;
                string pic = which == 2 ? "old_sheet" : "shig_sheet";
                if (sheet == null) Preload.Ask(new[] { pic });
                if (Preload.Busy(pic)) { next = 0f; return; }
                sheet = Preload.Take(pic, false);
                if (sheet == null)
                {
                    var b = Forest.Bytes(pic + ".jpg");
                    sheet = new Texture2D(2, 2, TextureFormat.RGB24, true);
                    if (b == null || !sheet.LoadImage(b, false)) { problem = "The picture of the new map is missing."; return; }
                    sheet.Compress(true);
                    Preload.Keep(pic, sheet, false);
                    sheet.Apply(false, true);
                }
                sheet.name = "DoggoLeveling_TownSheet"; sheet.wrapMode = TextureWrapMode.Clamp; sheet.anisoLevel = 4;
                if (which == 1) Find();
                var plain = Shader.Find("Unlit/Texture");
                sum = Forest.Solid("Town", sheet, Color.white, true, 2000, null);
                if (sum == null && plain != null) near = new Material(plain) { name = "DoggoLeveling_Town", mainTexture = sheet };
                if (sum == null && near == null) { Down(); problem = "This version of the game has no material for the new map."; return; }
                up = true;
                if (which == 1) Hide(true);
                return;
            }
            if (sum != null && near != null) { var c = Town.Dim; if (near.color != c) near.color = c; }
            foreach (var f in floors) { var m = f != null ? f.GetComponent<Renderer>().sharedMaterial : null; if (m != null && near != null && m.HasProperty("_Color") && m.color != near.color) m.color = near.color; }
            Vector3 me = pm.player.transform.position;
            bool early = Time.unscaledTime - began < 12f;
            next = early ? 0f : Time.unscaledTime + 0.05f;
            // first what is ready: a little each time, more while the map is just opening
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int busy = 0;
            foreach (var q in plan.Pieces)
            {
                if (q.Baking != null && q.Baking.IsCompleted && q.Go != null && clock.ElapsedMilliseconds < (early ? 12 : 4)) Harden(q);
                if (q.Making == null) continue;
                if (!q.Making.IsCompleted) { busy++; continue; }
                if (clock.ElapsedMilliseconds >= (early ? 12 : 4)) { busy++; continue; }
                var made = q.Making;
                q.Making = null;
                if (made.IsFaulted) { Safe.WarnOnce("townpiece", "a piece of the new Shiganshina: " + made.Exception.InnerException.Message); continue; }
                Build(q, made.Result);
            }
            // then the closest ones that are missing, some at the same time
            for (int left = (early ? 10 : 3) - busy; left > 0; left--)
            {
                Piece best = null;
                float least = 1e9f;
                foreach (var q in plan.Pieces)
                {
                    if (q.Making != null) continue;
                    float d = Mathf.Max(0f, new Vector2(q.At.x - me.x, q.At.z - me.z).magnitude - q.Wide);
                    if (q.Go != null) { if ((d > q.Far + (q.Under != null ? 10f : 40f) || q.Under != null && q.Under.Go == null) && q.Baking == null) Drop(q); continue; }
                    if (q.Under != null && q.Under.Go == null) continue;       // first the simple one, then the better one over it
                    if (d < q.Far && d < least) { least = d; best = q; }
                }
                if (best == null) { if (busy == 0) { began = Mathf.Min(began, Time.unscaledTime - 12f); next = Time.unscaledTime + 0.3f; } break; }
                Plan p = plan;
                Piece b = best;
                best.Making = Task.Run(() => Make(p, b));
            }
        }
    }
}
