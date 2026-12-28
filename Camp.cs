// Foxwood Camp: the better Training map. An own camp in the woods around the game's field: barracks, a mess hall, stables, a smithy, tall frames to swing
// through, a course of beams, walls, nets and ropes. The middle stays open: tools/camp.py of the Quest version keeps everything away from the places of the
// bosses, from where titans begin, and from the line of the female titan. Part of Forest: it uses the same shapes and pictures. The two are never there together.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static partial class Forest
    {
        internal static class Camp
        {
            private const string RoomKey = "dgCamp";
            private sealed class Way { internal float X, Z; internal Vector3[] V; internal Vector2[] Uv; internal Color[] C; internal int[] T; internal GameObject Go; internal Mesh Mesh; }
            private static ConfigEntry<bool> on;
            private static Shape[] own;
            private static float[] reach, camps, trees;
            private static readonly List<Thing> stands = new List<Thing>();
            private static readonly List<Way> ways = new List<Way>();
            private static Way hills;
            private static Material leaves, ground, far;
            private static int says = -1, tries;
            private static float next, nextRoom, push;
            private static string at = "", problem = "";
            internal static bool Up { get; private set; }
            internal static float[] Circles => camps;
            internal static float[] Trees => trees;

            internal static void Init() => on = Plugin.Cfg.Bind("Maps", "FoxwoodCamp", false, "Foxwood Camp: the better Training map. In a server the host decides.");
            private static bool Map => Plugin.Map.Contains("Training");
            internal static bool Wanted() => PhotonNetwork.InRoom ? says == 1 : on != null && on.Value;
            internal static string Status() => !Wanted() ? Mine ? "Foxwood Camp is off." : "Foxwood Camp is off. Only the host of this server can switch it." : Up ? "Foxwood Camp is on." : problem != "" ? problem : "Foxwood Camp is on. You see it on the Training map.";

            internal static void Set(bool yes)
            {
                if (!Mine) { Plugin.Say("Only the host can switch Foxwood Camp", true); return; }
                on.Value = yes;
                if (PhotonNetwork.InRoom) { Tell(yes); says = yes ? 1 : 0; }
                next = 0f; tries = 0;
                Plugin.Say(!yes ? "Foxwood Camp: off" : Map ? "Foxwood Camp: on" : "Foxwood Camp: on. Go to the Training map to see it");
            }

            private static void Tell(bool yes) => PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { RoomKey, yes ? 1 : 0 } });

            private static void Ask()
            {
                if (Time.unscaledTime < nextRoom) return;
                nextRoom = Time.unscaledTime + 0.5f;
                says = PhotonNetwork.InRoom && Link.Room(RoomKey) is int n ? n : -1;
                if (says < 0 && PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient && on.Value) { Tell(true); says = 1; }      // a new server, and the host has it on
            }

            private static Way Flat(BinaryReader r, float x, float z, bool colours)
            {
                int vn = r.ReadInt32(), tn = r.ReadInt32();
                var w = new Way { X = x, Z = z, V = new Vector3[vn], Uv = new Vector2[vn], C = new Color[vn], T = new int[tn] };
                for (int i = 0; i < vn; i++)
                {
                    var f = Floats(r, 6);
                    w.V[i] = new Vector3(f[0] - x, colours ? f[1] : 0f, f[2] - z);
                    if (colours) w.C[i] = new Color(f[3], f[4], f[5]); else { w.Uv[i] = new Vector2(f[3], f[4]); w.C[i] = new Color(0.80f, 0.78f, 0.70f, f[5]); }
                }
                for (int i = 0; i < tn; i++) w.T[i] = r.ReadInt32();
                return w;
            }

            private static bool ReadCamp()
            {
                if (own != null) return true;
                var bytes = Bytes("camp.pak");
                if (bytes == null) return false;
                using (var r = new BinaryReader(new MemoryStream(bytes)))
                {
                    r.ReadInt32();
                    var list = new Shape[r.ReadInt32()];
                    for (int i = 0; i < list.Length; i++)
                    {
                        var s = list[i] = new Shape { Name = Encoding.ASCII.GetString(r.ReadBytes(12)).TrimEnd('\0') };
                        s.Vn = r.ReadInt32(); s.Tn = r.ReadInt32(); s.Bn = r.ReadInt32(); s.Glow = r.ReadInt32(); s.Step = r.ReadSingle(); s.Raw = r.ReadInt32();
                        int size = r.ReadInt32();
                        s.Packed = r.ReadBytes(size);
                        r.ReadBytes((4 - size % 4) % 4);
                    }
                    reach = Floats(r, list.Length);
                    stands.Clear(); ways.Clear();
                    for (int left = r.ReadInt32(); left > 0; left--) { int what = r.ReadInt32(); var f = Floats(r, 4); stands.Add(new Thing { Kind = Kind.House, What = what, At = new Vector3(f[0], f[1], f[2]), Yaw = f[3] }); }
                    for (int left = r.ReadInt32(); left > 0; left--) { var f = Floats(r, 4); stands.Add(new Thing { Kind = Kind.Refill, At = new Vector3(f[0], f[1], f[2]), Yaw = f[3] }); }
                    camps = Floats(r, r.ReadInt32() * 4);
                    trees = Floats(r, r.ReadInt32() * 4);
                    for (int left = r.ReadInt32(); left > 0; left--) { float x = r.ReadSingle(), z = r.ReadSingle(); ways.Add(Flat(r, x, z, false)); }
                    hills = Flat(r, 0f, 0f, true);
                    own = list;
                }
                return true;
            }

            /// <summary>Flat colours that need no light: the ways, and the mountains far away. The mist does not reach them.</summary>
            private static void Lay(Way w, Material mat, float y)
            {
                w.Mesh = new Mesh { name = "DoggoLeveling_Ground", vertices = w.V, uv = w.Uv, colors = w.C, triangles = w.T };
                w.Mesh.RecalculateBounds();
                w.Go = Look("DoggoLeveling_Ground", null, w.Mesh, mat);
                var r = w.Go.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                w.Go.transform.position = new Vector3(w.X, y, w.Z);
            }

            private static Material MatNamed(string name) { var g = GameObject.Find(name); var r = g != null ? g.GetComponent<Renderer>() : null; return r != null ? r.sharedMaterial : null; }

            private static int BuildCamp()
            {
                var pm = PlayerManager.instance;
                if (pm == null || pm.player == null || pm.loadCurrentScene == null) return 0;
                if (!readTried) Read();                        // the refill stations are in the file of the forest
                if (!ReadCamp() || refillShape == null) { problem = "Foxwood Camp is missing from the mod"; return -1; }
                if (leafTex == null) { leafTex = Picture("forest_leaves.png"); if (leafTex != null) leafTex.mipMapBias = -0.7f; }
                if (houseTex == null) houseTex = Picture("forest_atlas.jpg");
                if (roadTex == null) roadTex = Picture("forest_path.png");
                if (leafTex == null || houseTex == null || roadTex == null) { problem = "The pictures of Foxwood Camp are missing from the mod"; return -1; }
                Material plain = MatNamed("TallTreeTrunk"), leaf = MatNamed("TallTreeLeaves");
                var flat = Shader.Find("Sprites/Default");
                if (plain == null || leaf == null || flat == null) { problem = "The trees of this map were not found: another version of the game?"; return -1; }
                houseMat = new Material(plain) { name = "DoggoLeveling_House", mainTexture = houseTex, color = new Color(0.80f, 0.86f, 0.84f) };      // the light here is yellow from the sun and a bit red from the side
                lampMat = new Material(plain) { name = "DoggoLeveling_Lamps", mainTexture = houseTex, color = new Color(1.5f, 1.5f, 1.4f) };
                leaves = new Material(leaf) { name = "DoggoLeveling_Leaves", mainTexture = leafTex };
                ground = new Material(flat) { name = "DoggoLeveling_Way", mainTexture = roadTex, renderQueue = 2606 };      // after everything solid and after the sky
                far = new Material(flat) { name = "DoggoLeveling_Mountains", renderQueue = 2550 };
                refill = GameObject.Find("Refills/Box-Refill");
                if (refill == null) refill = GameObject.Find("Box-Refill");
                foreach (var w in ways) Lay(w, ground, 0.05f);
                Lay(hills, far, 0f);
                foreach (var t in stands) { t.State = t.Boxes = 0; t.Go = null; }
                Up = true;
                problem = "";
                Plugin.Show("Welcome to Foxwood Camp. The road west leads to the houses");
                return 1;
            }

            internal static void Down()
            {
                foreach (var t in stands) Away(t);
                if (own != null) foreach (var s in own) { if (s.Mesh != null) Object.Destroy(s.Mesh); if (s.Lamps != null) Object.Destroy(s.Lamps); s.Mesh = s.Lamps = null; s.Box = null; }
                foreach (var w in ways) Lift(w);
                if (hills != null) Lift(hills);
                foreach (var m in new[] { leaves, ground, far, houseMat, lampMat }) if (m != null) Object.Destroy(m);
                leaves = ground = far = houseMat = lampMat = null;
                refill = null;
                Up = false;
            }

            private static void Lift(Way w) { if (w.Go != null) Object.Destroy(w.Go); if (w.Mesh != null) Object.Destroy(w.Mesh); w.Go = null; w.Mesh = null; }
            private static void Away(Thing t) { if (t.Go != null) Object.Destroy(t.Go); t.Go = null; t.State = t.Boxes = 0; }

            private static void Put(Thing t)
            {
                if (t.Kind != Kind.House) { Make(t); return; }
                var s = own[t.What];
                if (s.Name.StartsWith("leaves"))
                {
                    t.State = 2;
                    t.Go = Look("DoggoLeveling_Leaves", null, MeshOf(s), leaves);
                    t.Go.transform.SetPositionAndRotation(t.At, Quaternion.Euler(0f, t.Yaw, 0f));
                }
                else MakeHouse(t, s);
            }

            private static readonly float[] ByGraphics = { 0.6f, 0.8f, 1f, 1.15f, 1.35f, 1.6f };
            private static void Around(Vector3 me)
            {
                Thing best = null;
                float near = 1e9f, much = ByGraphics[Mathf.Clamp(Detail.Level, 0, 5)];
                int lost = 0;
                foreach (var t in stands)
                {
                    float d = Forest.Flat(me, t.At.x, t.At.z), r = t.Kind == Kind.House ? reach[t.What] : 330f;
                    if (r < 300f) r *= much;
                    if (t.State > 0 && d > r + 40f && lost < 3) { Away(t); lost++; continue; }
                    if (t.State != 2 && d < r && d < near) { near = d; best = t; }
                }
                if (best != null) Put(best);
                foreach (var w in ways)                        // the mist does not dim them, so from far away they are not there
                {
                    bool here = Forest.Flat(me, w.X, w.Z) < 210f;
                    if (w.Go != null && w.Go.activeSelf != here) w.Go.SetActive(here);
                }
                if (hills.Go != null) hills.Go.transform.position = new Vector3(me.x, 0f, me.z);      // always equally far away
            }

            internal static void Tick()
            {
                if (on == null) return;
                Ask();
                string map = Plugin.Map;
                if (map != at) { at = map; if (Up) Down(); tries = 0; next = Time.unscaledTime + 1f; problem = ""; }
                if (Up && hills.Go == null) { Down(); next = Time.unscaledTime + 1f; tries = 0; }      // the same map once more
                bool want = Map && Wanted();
                if (Up && !want) { Down(); Plugin.Show("Foxwood Camp is off"); next = Time.unscaledTime + 0.2f; return; }
                if (!Up)
                {
                    if (!want || up != 0 || Time.unscaledTime < next || tries > 5) return;
                    next = Time.unscaledTime + 1.5f;
                    int r = -1;
                    try { r = BuildCamp(); }
                    catch (Exception e) { problem = "Foxwood Camp could not be built: " + e.Message; Safe.WarnOnce("camp", "Foxwood Camp: " + e); }
                    if (r <= 0) { if (r < 0) tries++; Down(); if (tries > 5) Plugin.Say(problem, true); }
                    return;
                }
                var pm = PlayerManager.instance;
                if (pm == null || pm.player == null) return;
                Around(pm.player.transform.position);
                if ((!PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient) && Time.time >= push) { push = Time.time + 0.08f; LeadTitans(); }      // the houses are solid for titans, too
            }
        }
    }
}
