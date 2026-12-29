// The new Shiganshina: tall gates with a crowned sun, the headquarters of the Garrison with its clock tower, six churches, watch towers, stone bridges, boats on
// the canal, a home with a garden near the inner gate, houses you can walk into, stalls, carts, barrels, lamps, trees, and a wood on the hills outside.
// Made from our Blender map by tools/town/townmap.py of the Quest version. The host switches it, and everybody with the mod sees it. The game's houses stay where they
// are, but for the few that ours replace, and the streets stay free, so titans walk as before. While the Wall Ripper is there it all sinks into the ground, and
// the game's own houses stand in their places again, so he has all of them. The same as townmap.inc of the Quest version.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class TownMap
    {
        private const string RoomKey = "dgTown";
        private sealed class Form { internal Vector3[] V, Solid; internal Vector2[] Uv; internal byte[] Light; internal float Size; }
        private struct Put { internal int Form; internal Vector3 At; internal float Turn, Size; }
        private sealed class Piece { internal Vector3 At; internal float Far, Wide; internal int First, Count; internal GameObject Go; internal Mesh Mesh, Solid; internal Task<Made> Making; internal Task Baking; }
        private sealed class Made { internal Vector3[] V, N, Solid; internal Vector2[] Uv; internal Color32[] C; internal int[] T, St; }
        private sealed class Plan { internal Vector2[] Gone; internal Form[] Forms; internal Piece[] Pieces; internal Put[] Puts; internal Vector4[] Fills = new Vector4[0]; }
        private sealed class Old { internal Renderer R; internal Collider C; }

        private static ConfigEntry<bool> wanted;
        private static Plan plan;                            // read once, kept for the next time
        private static Task<Plan> reading;
        private static readonly List<Old> olds = new List<Old>();
        private static Material sum, near;                   // the light on the corners (Forest.Solid), and the one that is drawn
        private static Texture2D sheet;
        private static bool up, hid;
        private static int says = -1;
        private static float next, nextRoom, low, began;
        private static string level = "", problem = "";

        internal static void Init() => wanted = Plugin.Cfg.Bind("Maps", "NewShiganshina", false, "The new Shiganshina: gates, headquarters, churches, towers, houses to walk into, stalls and trees. In a server the host decides.");
        private static bool Map => Plugin.Map.Contains("Shiganshina");
        internal static bool Wanted => PhotonNetwork.InRoom ? says == 1 : wanted != null && wanted.Value;
        internal static bool Here => Wanted && Map;
        internal static string Status() => !Wanted ? Forest.Mine ? "The new Shiganshina is off." : "The new Shiganshina is off. Only the host of this server can switch it." : problem != "" ? problem : up ? Rip.Open ? "It is under the ground while the Wall Ripper is here." : "The new Shiganshina is on." : "The new Shiganshina is on. You see it on the map Shiganshina.";
        internal static void Set(bool yes)
        {
            if (!Forest.Mine) { Plugin.Say("Only the host can switch the new Shiganshina. You can use the new look", true); return; }
            wanted.Value = yes;
            if (PhotonNetwork.InRoom) { Tell(yes); says = yes ? 1 : 0; }
            next = 0f; problem = "";
            Plugin.Say(yes ? "The new Shiganshina: on" + (Map ? "" : ". Go to that map to see it") : "The new Shiganshina: off");
        }
        private static void Tell(bool yes) => PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { RoomKey, yes ? 1 : 0 } });
        private static void Ask()
        {
            if (Time.unscaledTime < nextRoom) return;
            nextRoom = Time.unscaledTime + 0.5f;
            says = PhotonNetwork.InRoom && Link.Room(RoomKey) is int n ? n == 1 ? 1 : 0 : -1;
            if (says < 0 && PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient && wanted.Value) { says = 1; Tell(true); }      // a new server, and the host has it on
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
            for (int i = 0; i < p.Forms.Length; i++) { mid[i] = new Vector4(F(), F(), F(), F()); p.Forms[i] = new Form { V = new Vector3[I()], Solid = new Vector3[I()] }; }
            for (int i = 0; i < p.Pieces.Length; i++) { p.Pieces[i] = new Piece { At = new Vector3(F(), F(), F()), Far = F() }; I(); p.Pieces[i].First = I(); p.Pieces[i].Count = I(); }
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
                    if (part == 0) { o.Light = new byte[n]; Buffer.BlockCopy(raw, at, o.Light, 0, n); at += n; }
                }
            }
            if (at + 4 <= raw.Length)                        // where gas and blades are
            {
                p.Fills = new Vector4[I()];
                for (int i = 0; i < p.Fills.Length; i++) p.Fills[i] = new Vector4(F(), F(), F(), F());
            }
            foreach (var q in p.Pieces)
                for (int i = q.First; i < q.First + q.Count; i++) { var u = p.Puts[i]; q.Wide = Mathf.Max(q.Wide, (q.Count == 1 ? 0f : (u.At - q.At).magnitude) + p.Forms[u.Form].Size * u.Size); }
            return p;
        }

        /// <summary>All the numbers of a piece. Runs beside the game.</summary>
        private static Made Make(Plan plan, Piece q)
        {
            int n = 0, sn = 0;
            for (int i = q.First; i < q.First + q.Count; i++) { n += plan.Forms[plan.Puts[i].Form].V.Length; sn += plan.Forms[plan.Puts[i].Form].Solid.Length; }
            var o = new Made { V = new Vector3[n], N = new Vector3[n], Solid = new Vector3[sn], Uv = new Vector2[n], C = new Color32[n], T = Count(n), St = Count(sn) };
            int a = 0, b = 0;
            for (int i = q.First; i < q.First + q.Count; i++)
            {
                var u = plan.Puts[i];
                var f = plan.Forms[u.Form];
                float c = Mathf.Cos(u.Turn) * u.Size, d = Mathf.Sin(u.Turn) * u.Size;
                Vector3 off = u.At - q.At;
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
            for (int i = 0; i + 2 < n; i += 3) o.N[i] = o.N[i + 1] = o.N[i + 2] = Vector3.Cross(o.V[i + 1] - o.V[i], o.V[i + 2] - o.V[i]).normalized;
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
            if (o.Solid.Length < 3) return;
            q.Solid = new Mesh { name = "DoggoLeveling_TownSolid", vertices = o.Solid, triangles = o.St };
            int id = q.Solid.GetInstanceID();
            q.Baking = Task.Run(() => Physics.BakeMesh(id, false));       // the slow part of something to stand on, also beside the game
        }
        /// <summary>What you bump into sits on a thing of its own: on the same one, the engine first tries the shape that is drawn, and complains.</summary>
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
            if (q.Go != null) Object.Destroy(q.Go);
            if (q.Mesh != null) Object.Destroy(q.Mesh);
            if (q.Solid != null) Object.Destroy(q.Solid);
            q.Go = null; q.Mesh = q.Solid = null; q.Making = null; q.Baking = null;
        }

        /// <summary>Reads the file beside the game: already in the menu, when the new map is wanted, so it is there when the level opens.</summary>
        private static void Get() => reading = Task.Run(() => { var b = Forest.Bytes("shig_map.pak"); if (b == null) throw new Exception("shig_map.pak is missing"); return Read(b); });

        private static void Hide(bool yes)
        {
            hid = yes;
            foreach (var o in olds) { if (o.R != null) o.R.enabled = !yes; if (o.C != null) o.C.enabled = !yes; }
            Refills(yes);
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

        private static void Down()
        {
            if (plan != null) foreach (var q in plan.Pieces) Drop(q);
            if (hid) Hide(false);
            foreach (var o in fills) if (o != null) Object.Destroy(o);
            fills.Clear(); oldFills = null;
            olds.Clear();
            if (sum != null) Forest.Drop(sum); else if (near != null) Object.Destroy(near);
            if (sheet != null) Object.Destroy(sheet);
            sum = near = null; sheet = null; up = hid = false; low = 0f;
        }

        internal static void Tick()
        {
            Ask();
            if (level != Plugin.Map) { level = Plugin.Map; Down(); problem = ""; next = Time.unscaledTime + 0.2f; began = Time.unscaledTime; }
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
                if (!hid) Hide(true);
            }
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.05f;
            var pm = PlayerManager.instance;
            if (!Here) { if (Wanted && plan == null && reading == null) Get(); if (up) Down(); next = Time.unscaledTime + 0.5f; return; }
            if (problem != "" || pm == null || pm.player == null) return;
            if (plan == null)
            {
                if (reading == null) Get();
                if (!reading.IsCompleted) return;
                if (reading.IsFaulted) { problem = "The new map could not be read."; Safe.WarnOnce("townmap", "the new Shiganshina: " + reading.Exception.InnerException); return; }
                plan = reading.Result;
            }
            if (!up)
            {
                if (Rip.Open) return;
                if (sheet == null) Preload.Ask(new[] { "shig_sheet" });
                if (Preload.Busy("shig_sheet")) { next = 0f; return; }
                sheet = Preload.Take("shig_sheet", false);
                if (sheet == null)
                {
                    var b = Forest.Bytes("shig_sheet.jpg");
                    sheet = new Texture2D(2, 2, TextureFormat.RGB24, true);
                    if (b == null || !sheet.LoadImage(b, false)) { problem = "The picture of the new map is missing."; return; }
                    sheet.Compress(true);
                    Preload.Keep("shig_sheet", sheet, false);
                    sheet.Apply(false, true);
                }
                sheet.name = "DoggoLeveling_TownSheet"; sheet.wrapMode = TextureWrapMode.Clamp; sheet.anisoLevel = 4;
                Find();
                var plain = Shader.Find("Unlit/Texture");
                sum = Forest.Solid("Town", sheet, Color.white, true, 2000, null);
                if (sum == null && plain != null) near = new Material(plain) { name = "DoggoLeveling_Town", mainTexture = sheet };
                if (sum == null && near == null) { Down(); problem = "This version of the game has no material for the new map."; return; }
                up = true;
                Hide(true);
                return;
            }
            if (sum != null && near != null) { var c = Town.Dim; if (near.color != c) near.color = c; }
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
                    if (q.Go != null) { if (d > q.Far + 40f && q.Baking == null) Drop(q); continue; }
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
