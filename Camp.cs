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
            private sealed class Layout { internal readonly List<Thing> Stands = new List<Thing>(); internal readonly List<Way> Ways = new List<Way>(); internal float[] Camps, Trees; }
            private static readonly Layout[] layouts = { new Layout(), new Layout() };      // the whole one, the small one
            private static ConfigEntry<int> size;                 // 0 off, 1 the whole one, 2 the small one
            private static ConfigEntry<bool> looks;
            private static bool lookUp;
            private static int lookTries, upSize, lastWant;
            private static float lookNext;
            private static string lookProblem = "";
            private static Texture2D grassTex;
            private static Material grass;
            private static Shape[] own;
            private static float[] reach, camps, trees;
            private static List<Thing> stands = layouts[0].Stands;
            private static List<Way> ways = layouts[0].Ways;
            private static Way hills;
            private static Material leaves, ground, far;
            private static int says = -1, tries;
            private static float next, nextRoom, push;
            private static string at = "", problem = "";
            internal static bool Up => upSize > 0;
            internal static float[] Circles => camps;
            internal static float[] Trees => trees;

            internal static void Init()
            {
                size = Plugin.Cfg.Bind("Maps", "FoxwoodCampSize", 0, new ConfigDescription("Foxwood Camp, the better Training map: 0 off, 1 the whole one, 2 the small one. In a server the host decides.", new AcceptableValueRange<int>(0, 2)));
                looks = Plugin.Cfg.Bind("Maps", "FoxwoodCampLook", false, "Training: only the better trees, leaves and meadow, for you alone, while Foxwood Camp itself is off. Works on every server.");
            }
            private static bool Map => Plugin.Map.Contains("Training");
            private static int Size(int v) => v == 1 || v == 2 ? v : 0;
            internal static int Wanted() => Size(PhotonNetwork.InRoom ? says : size != null ? size.Value : 0);
            internal static string Status()
            {
                int w = Wanted();
                string name = w == 2 ? "The small Foxwood Camp" : "The whole Foxwood Camp";
                return w == 0 ? Mine ? "Foxwood Camp is off." : "Foxwood Camp is off. Only the host of this server can switch it." : upSize == w ? name + " is on." : problem != "" ? problem : name + " is on. You see it on the Training map.";
            }

            // in the menu: off, small, whole
            internal static readonly string[] Sizes = { "Off", "Small", "Whole" };
            internal static int Choice() => Wanted() == 0 ? 0 : Wanted() == 2 ? 1 : 2;
            internal static void Choose(int i)
            {
                if (!Mine) { Plugin.Say("Only the host can switch Foxwood Camp. You can use the better look", true); return; }
                int to = i == 1 ? 2 : i == 2 ? 1 : 0;
                size.Value = to;
                if (PhotonNetwork.InRoom) { Tell(to); says = to; }
                next = 0f; tries = 0;
                Plugin.Say(to == 0 ? "Foxwood Camp: off" : (to == 2 ? "Foxwood Camp: the small one" : "Foxwood Camp: the whole one") + (Map ? "" : ". Go to the Training map to see it"));
            }

            internal static bool LookOnly() => looks != null && looks.Value;
            internal static void SetLook(bool yes) { looks.Value = yes; lookNext = 0f; lookTries = 0; Plugin.Say(yes ? "Training: only the better look, for you alone" : "The better look on its own: off"); }
            internal static string LookStatus() => Up ? "Foxwood Camp is on, so this is not needed now." : lookUp ? "You see the better look now." : !LookOnly() ? "" : Map && lookProblem != "" ? lookProblem : "You see it on the Training map.";

            private static void Tell(int v) => PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { RoomKey, v } });

            private static void Ask()
            {
                if (Time.unscaledTime < nextRoom) return;
                nextRoom = Time.unscaledTime + 0.5f;
                says = PhotonNetwork.InRoom && Link.Room(RoomKey) is int n ? Size(n) : -1;
                if (says < 0 && PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient && Size(size.Value) > 0) { says = Size(size.Value); Tell(says); }      // a new server, and the host has it on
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
                    foreach (var l in layouts)
                    {
                        l.Stands.Clear(); l.Ways.Clear();
                        for (int left = r.ReadInt32(); left > 0; left--) { int what = r.ReadInt32(); var f = Floats(r, 4); l.Stands.Add(new Thing { Kind = Kind.House, What = what, At = new Vector3(f[0], f[1], f[2]), Yaw = f[3] }); }
                        for (int left = r.ReadInt32(); left > 0; left--) { var f = Floats(r, 4); l.Stands.Add(new Thing { Kind = Kind.Refill, At = new Vector3(f[0], f[1], f[2]), Yaw = f[3] }); }
                        l.Camps = Floats(r, r.ReadInt32() * 4);
                        l.Trees = Floats(r, r.ReadInt32() * 4);
                        for (int left = r.ReadInt32(); left > 0; left--) { float x = r.ReadSingle(), z = r.ReadSingle(); l.Ways.Add(Flat(r, x, z, false)); }
                    }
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

            /// <summary>The better look: other pictures for the trees of the map and a new meadow over the old ground. It needs nobody else.</summary>
            private static int BuildLook()
            {
                var pm = PlayerManager.instance;
                if (pm == null || pm.player == null || pm.loadCurrentScene == null) return 0;
                if (barkTex == null) barkTex = Picture("forest_bark.jpg");
                if (leafTex == null) { leafTex = Picture("forest_leaves.png"); if (leafTex != null) leafTex.mipMapBias = -0.7f; }
                if (grassTex == null) { grassTex = Picture("camp_grass.jpg"); if (grassTex != null) grassTex.anisoLevel = 9; }
                if (barkTex == null || leafTex == null || grassTex == null) { lookProblem = "The pictures of the better look are missing from the mod"; return -1; }
                Material plain = MatNamed("TallTreeTrunk"), leaf = MatNamed("TallTreeLeaves");
                if (plain == null || leaf == null) { lookProblem = "Waiting for the trees of this map."; return 0; }
                Better("TallTreeTrunk", plain.mainTexture, barkTex);
                Better("TallTreeLeaves", leaf.mainTexture, leafTex);
                grass = new Material(plain) { name = "DoggoLeveling_Meadow", mainTexture = grassTex, color = new Color(1.22f, 1.18f, 1.24f) };      // about as bright as the old ground
                Meadow();
                Stronger(plain, new Color(0.80f, 0.78f, 0.70f));      // the game's own colour is a strong brown
                Detail.Pictures();
                lookUp = true;
                lookProblem = "";
                return 1;
            }

            /// <summary>The picture is pushed a little here and there, so you can't see where it begins again.</summary>
            private static void Meadow()
            {
                const int side = 110;
                const float big = 24f;
                var v = new Vector3[side * side * 4];
                var n = new Vector3[v.Length];
                var uv = new Vector2[v.Length];
                var t = new int[side * side * 6];
                float N(float x, float z) => Mathf.Clamp01(Mathf.PerlinNoise(x, z));
                for (int i = 0, a = 0; i < side * side; i++)
                {
                    int q = i * 6;
                    t[q] = a; t[q + 1] = a + 1; t[q + 2] = a + 2; t[q + 3] = a; t[q + 4] = a + 2; t[q + 5] = a + 3;
                    for (int k = 0; k < 4; k++, a++)
                    {
                        int right = k > 1 ? 1 : 0, up = k == 1 || k == 2 ? 1 : 0, x = i % side + right, z = i / side + up;
                        float ny = 0.80f + 0.20f * (0.6f * N(x * 0.33f, z * 0.33f) + 0.4f * N(x * 0.9f + 9f, z * 0.9f + 4f));
                        v[a] = new Vector3((x - side / 2) * big, 0f, (z - side / 2) * big);
                        n[a] = new Vector3(0f, ny, Mathf.Sqrt(1f - ny * ny));
                        uv[a] = new Vector2(right + 0.42f * N(x * 0.47f + 3f, z * 0.47f), up + 0.42f * N(x * 0.47f, z * 0.47f + 21f));
                    }
                }
                FloorPart(new Mesh { name = "DoggoLeveling_Floor", vertices = v, normals = n, uv = uv, triangles = t }, grass, 0f);
                foreach (var old in Terrain.activeTerrains) if (old != null && old.enabled) { floors.Add(old); old.enabled = false; }      // what you stand on stays, only its look goes
            }

            private static void LookDown()
            {
                UndoLook();
                if (grass != null) Object.Destroy(grass);
                grass = null;
                lookUp = false;
            }

            private static int BuildCamp(int which)
            {
                var pm = PlayerManager.instance;
                if (pm == null || pm.player == null || pm.loadCurrentScene == null) return 0;
                if (!readTried) Read();                        // the refill stations are in the file of the forest
                if (!ReadCamp() || refillShape == null) { problem = "Foxwood Camp is missing from the mod"; return -1; }
                var l = layouts[which == 2 ? 1 : 0];
                stands = l.Stands; ways = l.Ways; camps = l.Camps; trees = l.Trees;
                if (leafTex == null) { leafTex = Picture("forest_leaves.png"); if (leafTex != null) leafTex.mipMapBias = -0.7f; }
                if (houseTex == null) houseTex = Picture("forest_atlas.jpg");
                if (roadTex == null) roadTex = Picture("forest_path.png");
                if (leafTex == null || houseTex == null || roadTex == null) { problem = "The pictures of Foxwood Camp are missing from the mod"; return -1; }
                Material plain = MatNamed("TallTreeTrunk"), leaf = MatNamed("TallTreeLeaves");
                var flat = Shader.Find("Sprites/Default");
                if (plain == null || leaf == null || flat == null) { problem = "Waiting for the trees of this map."; return 0; }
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
                Detail.Pictures();
                upSize = which;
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
                upSize = 0;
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
                if (size == null) return;
                Ask();
                string map = Plugin.Map;
                if (map != at)
                {
                    at = map;
                    if (Up) Down();
                    if (lookUp) LookDown();
                    tries = lookTries = 0; next = lookNext = Time.unscaledTime + 1f; problem = lookProblem = "";
                }
                if (Up && hills.Go == null) { Down(); next = Time.unscaledTime + 1f; tries = 0; }      // the same map once more
                if (lookUp && (floorGo.Count == 0 || floorGo[0] == null)) { LookDown(); lookNext = Time.unscaledTime + 0.8f; lookTries = 0; }
                int want = Map ? Wanted() : 0;
                bool look = Map && (want > 0 || LookOnly());
                if (want != lastWant) { lastWant = want; tries = lookTries = 0; }      // the host has changed it: try again
                if (Up && upSize != want) { Down(); if (want == 0) Plugin.Show("Foxwood Camp is off"); next = Time.unscaledTime + 0.2f; return; }
                if (lookUp && !look) LookDown();
                if (look && !lookUp && up == 0 && lookTries <= 5 && Time.unscaledTime >= lookNext)
                {
                    lookNext = Time.unscaledTime + 1.5f;
                    int r = -1;
                    try { r = BuildLook(); }
                    catch (Exception e) { lookProblem = "The better look could not be made: " + e.Message; Safe.WarnOnce("camplook", "Training look: " + e); }
                    if (r <= 0) { if (r < 0) lookTries++; LookDown(); if (lookTries > 5 && want == 0) Plugin.Say(lookProblem, true); }
                    return;                                      // the camp comes after it
                }
                if (!Up)
                {
                    if (want == 0 || up != 0 || Time.unscaledTime < next || tries > 5 || !lookUp && lookTries == 0) return;
                    next = Time.unscaledTime + 1.5f;
                    int r = -1;
                    try { r = BuildCamp(want); }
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
