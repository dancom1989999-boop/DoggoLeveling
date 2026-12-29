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
        private sealed class Form { internal Vector3[] V, Solid; internal Vector2[] Uv; internal float Size; }
        private struct Put { internal int Form; internal Vector3 At; internal float Turn, Size; }
        private sealed class Piece { internal Vector3 At; internal float Far, Wide; internal int First, Count; internal GameObject Go; internal Mesh Mesh, Solid; }
        private sealed class Plan { internal Vector2[] Gone; internal Form[] Forms; internal Piece[] Pieces; internal Put[] Puts; }
        private sealed class Old { internal Renderer R; internal Collider C; }

        private static ConfigEntry<bool> wanted;
        private static Plan plan;                            // read once, kept for the next time
        private static Task<Plan> reading;
        private static readonly List<Old> olds = new List<Old>();
        private static Material skin;
        private static Texture2D sheet;
        private static bool up, hid;
        private static int says = -1, turn;
        private static float next, nextRoom, low;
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
                }
            }
            foreach (var q in p.Pieces)
                for (int i = q.First; i < q.First + q.Count; i++) { var u = p.Puts[i]; q.Wide = Mathf.Max(q.Wide, (q.Count == 1 ? 0f : (u.At - q.At).magnitude) + p.Forms[u.Form].Size * u.Size); }
            return p;
        }

        private static void Build(Piece q)
        {
            int n = 0, sn = 0;
            for (int i = q.First; i < q.First + q.Count; i++) { n += plan.Forms[plan.Puts[i].Form].V.Length; sn += plan.Forms[plan.Puts[i].Form].Solid.Length; }
            Vector3[] v = new Vector3[n], nn = new Vector3[n], s = new Vector3[sn];
            var uv = new Vector2[n];
            int a = 0, b = 0;
            for (int i = q.First; i < q.First + q.Count; i++)
            {
                var u = plan.Puts[i];
                var f = plan.Forms[u.Form];
                float c = Mathf.Cos(u.Turn) * u.Size, d = Mathf.Sin(u.Turn) * u.Size;
                Vector3 off = u.At - q.At;
                foreach (var w in f.V) v[a++] = new Vector3(w.x * c - w.z * d, w.y * u.Size, w.x * d + w.z * c) + off;
                f.Uv.CopyTo(uv, a - f.V.Length);
                foreach (var w in f.Solid) s[b++] = new Vector3(w.x * c - w.z * d, w.y * u.Size, w.x * d + w.z * c) + off;
            }
            for (int i = 0; i + 2 < n; i += 3) nn[i] = nn[i + 1] = nn[i + 2] = Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]).normalized;
            q.Go = new GameObject("DoggoLeveling_Town") { hideFlags = HideFlags.DontSave };
            q.Go.transform.position = q.At + Vector3.down * low;
            q.Mesh = new Mesh { name = "DoggoLeveling_Town", vertices = v, normals = nn, uv = uv, triangles = Count(n) };
            q.Mesh.RecalculateBounds();
            q.Mesh.UploadMeshData(true);
            q.Go.AddComponent<MeshFilter>().sharedMesh = q.Mesh;
            q.Go.AddComponent<MeshRenderer>().sharedMaterial = skin;
            if (sn == 0) return;
            q.Solid = new Mesh { name = "DoggoLeveling_TownSolid", vertices = s, triangles = Count(sn) };
            q.Go.AddComponent<MeshCollider>().sharedMesh = q.Solid;
        }
        private static int[] Count(int n) { var t = new int[n]; for (int i = 0; i < n; i++) t[i] = i; return t; }
        private static void Drop(Piece q)
        {
            if (q.Go != null) Object.Destroy(q.Go);
            if (q.Mesh != null) Object.Destroy(q.Mesh);
            if (q.Solid != null) Object.Destroy(q.Solid);
            q.Go = null; q.Mesh = q.Solid = null;
        }

        private static void Hide(bool yes)
        {
            hid = yes;
            foreach (var o in olds) { if (o.R != null) o.R.enabled = !yes; if (o.C != null) o.C.enabled = !yes; }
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
                if (castle && skin == null && c.GetComponent<Renderer>() is Renderer r && r.sharedMaterial != null)
                {
                    skin = new Material(r.sharedMaterial) { name = "DoggoLeveling_Town", mainTexture = sheet, mainTextureScale = Vector2.one, color = Color.white };
                    if (skin.HasProperty("_BumpMap")) { skin.SetTexture("_BumpMap", null); skin.DisableKeyword("_NORMALMAP"); }
                    if (skin.HasProperty("_Glossiness")) skin.SetFloat("_Glossiness", 0.05f);
                }
            }
        }

        private static void Down()
        {
            if (plan != null) foreach (var q in plan.Pieces) Drop(q);
            if (hid) Hide(false);
            olds.Clear();
            if (skin != null) Object.Destroy(skin);
            if (sheet != null) Object.Destroy(sheet);
            skin = null; sheet = null; up = hid = false; low = 0f;
        }

        internal static void Tick()
        {
            Ask();
            if (level != Plugin.Map) { level = Plugin.Map; Down(); problem = ""; next = Time.unscaledTime + 1.5f; }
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
            if (!Here) { if (up) Down(); next = Time.unscaledTime + 0.5f; return; }
            if (problem != "" || pm == null || pm.player == null) return;
            if (plan == null)
            {
                if (reading == null) { var b = Forest.Bytes("shig_map.pak"); if (b == null) { problem = "The file of the new map is missing."; return; } reading = Task.Run(() => Read(b)); }
                if (!reading.IsCompleted) return;
                if (reading.IsFaulted) { problem = "The new map could not be read."; Safe.WarnOnce("townmap", "the new Shiganshina: " + reading.Exception.InnerException); return; }
                plan = reading.Result;
            }
            if (!up)
            {
                if (Rip.Open) return;
                var b = Forest.Bytes("shig_sheet.jpg");
                sheet = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = "DoggoLeveling_TownSheet", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
                if (b == null || !sheet.LoadImage(b, false)) { problem = "The picture of the new map is missing."; return; }
                sheet.Compress(true);
                sheet.Apply(true, true);
                Find();
                if (skin == null) { Down(); problem = "This version of the map has no castle, so the new map cannot be built."; return; }
                up = true;
                Hide(true);
                return;
            }
            Vector3 me = pm.player.transform.position;
            Piece best = null;
            float least = 1e9f;
            for (int i = 0; i < plan.Pieces.Length; i++)
            {
                var q = plan.Pieces[i];
                float d = Mathf.Max(0f, new Vector2(q.At.x - me.x, q.At.z - me.z).magnitude - q.Wide);
                if (q.Go != null) { if (d > q.Far + 40f) Drop(q); continue; }
                if (d < q.Far && d < least) { least = d; best = q; }
            }
            if (best != null) Build(best);                   // the closest first, one at a time
            else next = Time.unscaledTime + 0.3f;
            turn++;
        }
    }
}
