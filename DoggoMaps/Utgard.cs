// The better Utgard map, two of them. "The old keep": the game's own castle with new pictures, furniture and better surroundings. "Greywatch": a bigger
// fortress of our own in its place. What stands where is in art/utgard.pak (made by tools/keep.py of the Quest version). Part of Forest: it shares the refill
// stations, the way around things and the pictures of the trees. The host switches it for everyone with the mod. The same as utgard.inc of the Quest version.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static partial class Forest
    {
        internal static class Utgard
        {
            private const string RoomKey = "dgUtgard";
            private const double Budget = 6.0;                    // ms for one picture of the game, until everything stands
            private sealed class Way { internal float X, Z; internal Vector3[] V; internal Vector2[] Uv; internal Color[] C, Now; internal Vector3 Last = Vector3.one * 1e6f; internal int[] T; internal GameObject Go; internal Mesh Mesh; }
            private sealed class Layout { internal readonly List<Item> Items = new List<Item>(); internal readonly List<Way> Ways = new List<Way>(); internal float[] Circles, Trees; }
            private sealed class Item { internal int What; internal Vector3 At; internal float Yaw, Far; internal int State, Turn, Box; internal GameObject Go; internal Renderer[] Looks; internal bool Hidden, One, Bare; internal Renderer Main, Few; }      // What: -1 a refill station. State: 0 not there, 1 its walls are being made, 2 there
            private sealed class Turned { internal Quaternion Q; internal readonly List<Vector3> At = new List<Vector3>(), Size = new List<Vector3>(); }      // all boxes of a shape that are turned the same way
            private sealed class Model
            {
                internal Shape S; internal float Reach, Wide; internal bool Leaves, Redo;
                internal volatile int State;                      // 0 nothing yet, 1 unpacked and ready, -1 broken
                internal Vector3[] V; internal Vector2[] Uv; internal Color[] C; internal int[] T, Lit, Few; internal int Tiny; internal float Low, High, X0, X1, Z0, Z1; internal List<Turned> Boxes;
                internal Mesh Mesh, Lamps, Small;                  // Small: mugs, books, legs of chairs. Only drawn when you are near
            }
            private struct Pic { internal Material Mat; internal Texture Old; }

            private static readonly Layout[] layouts = { new Layout(), new Layout() };      // around the game's castle, Greywatch
            private const float Top = 65.08f;                      // the floor of the tower where everyone begins
            private static readonly Vector3 usual = new Vector3(38.2f, 66.2f, 176.8f);
            private static ConfigEntry<int> size;                 // 0 off, 1 the old keep, 2 Greywatch
            private static ConfigEntry<bool> looks;
            private static Model[] models;
            private static Model station;
            private static Way hills;
            private static Layout now;
            private static List<Item> order;
            private static int done, upSize, lastWant, tries, lookTries, says = -1, told, turn;
            private static volatile int run;
            private static bool lookUp, castleUp, standing, bring, all;
            private static float next, lookNext, nextRoom, push, nextSee, nextBring, bringEnds;
            private static string at = "", problem = "", lookProblem = "";
            private static GameObject root, castle, farGo;        // everything of ours hangs on root; castle is the game's own
            private static Vector3 start;
            private static readonly List<Pic> swapped = new List<Pic>();
            private static readonly List<Object> trash = new List<Object>(), lookTrash = new List<Object>();      // meshes and materials to throw away again
            private static readonly List<Renderer> hidden = new List<Renderer>();
            private static readonly List<GameObject> dressed = new List<GameObject>();      // our look of the castle
            private static readonly Dictionary<Texture2D, Material> dress = new Dictionary<Texture2D, Material>();
            private static readonly List<Terrain> hiddenGround = new List<Terrain>();
            private static readonly Dictionary<string, Texture2D> pics = new Dictionary<string, Texture2D>();
            private static readonly Collider[] touch = new Collider[24];
            private static readonly RaycastHit[] below = new RaycastHit[24];
            // a dark blue night with a moon, and warm lamps
            private static readonly Daylight Light = new Daylight { Deep = new Color(0.125f, 0.13f, 0.145f), Sky = new Color(0.45f, 0.46f, 0.51f), Sun = new Color(0.21f, 0.22f, 0.25f), Lamp = new Color(0.95f, 0.61f, 0.29f) };
            private static readonly Color Night = new Color(0.46f, 0.46f, 0.50f);      // as dark as the old castle. By day the sky makes everything brighter
            private static Material stone, shine, leaves, ways;
            private static GameObject lookRoot;

            // the parts of the game's castle, and our picture for each
            private static readonly string[,] Parts = { { "Tower1", "utgard_tower1.jpg" }, { "Tower2", "utgard_tower2.jpg" }, { "Tower2_Floors", "utgard_tower2.jpg" }, { "CastleRuinsBottom", "utgard_ruinsbottom.jpg" }, { "CastleRuinsTop", "utgard_ruinstop.jpg" }, { "Barn", "utgard_barn.jpg" }, { "Bridge", "utgard_bridge.jpg" }, { "Stairs", "utgard_stairs.jpg" }, { "Staricase", "utgard_staircase.jpg" }, { "Door", "utgard_door.jpg" }, { "Door (1)", "utgard_door.jpg" } };

            internal static bool Up => upSize > 0;
            internal static bool Grey => upSize == 2;
            internal static bool Stands => upSize > 0 && standing && root != null;      // the old castle is gone, or it stays: what titans walk around is there (Floor.cs)
            internal static float[] Circles => now.Circles;
            internal static float[] Trees => now.Trees;

            internal static void Init()
            {
                size = Plugin.Cfg.Bind("Maps", "UtgardSize", 0, new ConfigDescription("The better Utgard map: 0 off, 1 the old keep (the game's castle, much better), 2 Greywatch (a bigger fortress in its place). In a server the host decides.", new AcceptableValueRange<int>(0, 2)));
                looks = Plugin.Cfg.Bind("Maps", "UtgardLook", false, "Utgard: only the better pictures for the castle, the trees and the ground, for you alone. Works on every server.");
            }

            private static bool Map => Plugin.Map.Contains("UtgardKeep");
            private static int Size(int v) => v == 1 || v == 2 ? v : 0;
            internal static int Wanted() => Size(PhotonNetwork.InRoom ? says : size != null ? size.Value : 0);
            private static string NameOf(int w) => w == 2 ? "Greywatch" : "The old keep";

            // in the menu
            internal static readonly string[] Sizes = { "Off", "The old keep", "Greywatch" };
            internal static int Choice() => Wanted();
            internal static void Choose(int i)
            {
                if (!Mine) { Plugin.Say("Only the host can switch this map. You can use the better look", true); return; }
                size.Value = Size(i);
                if (PhotonNetwork.InRoom) { Tell(Size(i)); says = Size(i); }
                next = 0f; tries = 0;
                Plugin.Say(Size(i) == 0 ? "The better Utgard: off" : NameOf(i) + (Map ? ": on" : ": on. Go to the Utgard map to see it"));
            }
            internal static string Status()
            {
                int w = Wanted();
                return w == 0 ? Mine ? "The map is as it always was." : "The map is as it always was. Only the host of this server can switch it." : problem != "" ? problem : upSize == w ? NameOf(w) + (all ? " is on." : " is being built.") : NameOf(w) + " is on. You see it on the Utgard map.";
            }
            internal static bool LookOnly() => looks != null && looks.Value;
            internal static void SetLook(bool yes) { looks.Value = yes; lookNext = 0f; lookTries = 0; Plugin.Say(yes ? "Utgard: only the better look, for you alone" : "The better look on its own: off"); }
            internal static string LookStatus() => Up ? NameOf(upSize) + " is on, so this is not needed now." : lookUp ? "You see the better look now." : !LookOnly() ? "" : Map && lookProblem != "" ? lookProblem : "You see it on the Utgard map.";

            private static void Tell(int v) => PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { RoomKey, v } });
            private static void Ask()
            {
                if (Time.unscaledTime < nextRoom) return;
                nextRoom = Time.unscaledTime + 0.5f;
                says = PhotonNetwork.InRoom && Link.Room(RoomKey) is int n ? Size(n) : -1;
                if (says < 0 && PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient && Size(size.Value) > 0) { says = Size(size.Value); Tell(says); }      // a new server, and the host has it on
            }

            // ---- the file ----

            private static Way Ground(BinaryReader r, float x, float z, bool colours)
            {
                int vn = r.ReadInt32(), tn = r.ReadInt32();
                var w = new Way { X = x, Z = z, V = new Vector3[vn], Uv = new Vector2[vn], C = new Color[vn], T = new int[tn] };
                for (int i = 0; i < vn; i++)
                {
                    var f = Floats(r, 6);
                    w.V[i] = new Vector3(f[0] - x, f[1], f[2] - z);
                    if (colours) w.C[i] = new Color(f[3], f[4], f[5]); else { w.Uv[i] = new Vector2(f[3], f[4]); w.C[i] = new Color(1f, 1f, 1f, f[5]); }
                }
                for (int i = 0; i < tn; i++) w.T[i] = r.ReadInt32();
                return w;
            }

            private static bool ReadPak()
            {
                if (models != null) return true;
                var bytes = Bytes("utgard.pak");
                if (bytes == null) return false;
                using (var r = new BinaryReader(new MemoryStream(bytes)))
                {
                    r.ReadInt32();
                    var list = new Model[r.ReadInt32()];
                    for (int i = 0; i < list.Length; i++)
                    {
                        var s = new Shape { Name = Encoding.ASCII.GetString(r.ReadBytes(12)).TrimEnd('\0') };
                        s.Vn = r.ReadInt32(); s.Tn = r.ReadInt32(); s.Bn = r.ReadInt32(); s.Glow = r.ReadInt32(); s.Step = r.ReadSingle(); s.Raw = r.ReadInt32();
                        int many = r.ReadInt32();
                        s.Packed = r.ReadBytes(many);
                        r.ReadBytes((4 - many % 4) % 4);
                        int tiny = (s.Glow >> 16) * 3; s.Glow &= 0xFFFF;
                        list[i] = new Model { S = s, Tiny = tiny, Leaves = s.Name.StartsWith("leaves") };
                    }
                    foreach (var m in list) m.Reach = r.ReadSingle();
                    foreach (var l in layouts)
                    {
                        l.Items.Clear(); l.Ways.Clear();
                        for (int left = r.ReadInt32(); left > 0; left--) { int what = r.ReadInt32(); var f = Floats(r, 4); l.Items.Add(new Item { What = what, At = new Vector3(f[0], f[1], f[2]), Yaw = f[3] }); }
                        for (int left = r.ReadInt32(); left > 0; left--) { var f = Floats(r, 4); l.Items.Add(new Item { What = -1, At = new Vector3(f[0], f[1], f[2]), Yaw = f[3] }); }
                        l.Circles = Floats(r, r.ReadInt32() * 4);
                        l.Trees = Floats(r, r.ReadInt32() * 4);
                        for (int left = r.ReadInt32(); left > 0; left--) { float x = r.ReadSingle(), z = r.ReadSingle(); l.Ways.Add(Ground(r, x, z, false)); }
                    }
                    hills = Ground(r, 0f, 0f, true);
                    models = list;
                }
                return true;
            }

            // ---- shapes: unpacked, and their light worked out, beside the game ----

            private static void Unpack(Model m, float yaw, bool spun, Vector3 moon, int rays)
            {
                var s = m.S;
                var raw = Inflater.All(s.Packed, s.Raw);
                var v = new Vector3[s.Vn]; var n = new Vector3[s.Vn]; var uv = new Vector2[s.Vn]; var t = new int[s.Tn];
                int p = 0;
                for (int c = 0; c < 6; c++)                    // the same as Forest.MeshOf, but it needs nothing of the game
                {
                    int many = c < 5 ? s.Vn : s.Tn, a = 0;
                    for (int i = 0; i < many; i++)
                    {
                        a = (a + (raw[p + i] | raw[p + many + i] << 8)) & 65535;
                        if (c < 3) v[i][c] = (a > 32767 ? a - 65536 : a) * s.Step;
                        else if (c < 5) uv[i][c - 3] = a / 65535f;
                        else t[i] = a;
                    }
                    p += many * 2;
                }
                for (int i = 0; i < s.Vn; i++) n[i] = new Vector3(Signed(raw[p + i]), Signed(raw[p + s.Vn + i]), Signed(raw[p + s.Vn * 2 + i]));
                p += s.Vn * 3;
                var b = new float[s.Bn * 10];
                Buffer.BlockCopy(raw, p, b, 0, s.Bn * 40);
                if (m.Redo)                                    // the shape of the forest: its normals hold something else
                {
                    Array.Clear(n, 0, n.Length);
                    for (int i = 0; i < t.Length; i += 3) { var c = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]); n[t[i]] += c; n[t[i + 1]] += c; n[t[i + 2]] += c; }
                    for (int i = 0; i < n.Length; i++) n[i] = n[i].normalized;
                }
                var groups = new List<Turned>();
                for (int i = 0; i < b.Length; i += 10)
                {
                    var q = new Quaternion(b[i + 6], b[i + 7], b[i + 8], b[i + 9]);
                    Turned g = null;
                    foreach (var o in groups) if (o.At.Count < 40 && Mathf.Abs(Quaternion.Dot(o.Q, q)) > 0.9999995f) { g = o; break; }
                    if (g == null) groups.Add(g = new Turned { Q = q });
                    g.At.Add(new Quaternion(-g.Q.x, -g.Q.y, -g.Q.z, g.Q.w) * new Vector3(b[i], b[i + 1], b[i + 2]));
                    g.Size.Add(new Vector3(b[i + 3], b[i + 4], b[i + 5]) * 2f);
                }
                m.Low = m.X0 = m.Z0 = 1e9f; m.High = m.X1 = m.Z1 = -1e9f;
                foreach (var o in v) { if (o.x < m.X0) m.X0 = o.x; if (o.x > m.X1) m.X1 = o.x; if (o.z < m.Z0) m.Z0 = o.z; if (o.z > m.Z1) m.Z1 = o.z; }
                foreach (var o in v) { m.Wide = Mathf.Max(m.Wide, new Vector2(o.x, o.z).magnitude); if (o.y < m.Low) m.Low = o.y; if (o.y > m.High) m.High = o.y; }
                int body = s.Tn - s.Glow;
                float co = Mathf.Cos(yaw * Mathf.Deg2Rad), si = Mathf.Sin(yaw * Mathf.Deg2Rad);      // the moon as this shape sees it
                m.C = m.Leaves ? null : Shade(v, n, uv, t, body, b, Light, new Vector3(moon.x * co - moon.z * si, moon.y, moon.x * si + moon.z * co), spun, rays);
                m.V = v; m.Uv = uv; m.Boxes = groups;
                int big = body - m.Tiny;
                m.T = new int[big]; m.Few = new int[m.Tiny]; m.Lit = new int[s.Glow];
                Array.Copy(t, m.T, big); Array.Copy(t, big, m.Few, 0, m.Tiny); Array.Copy(t, body, m.Lit, 0, s.Glow);
                m.State = 1;
            }

            /// <summary>One shape after the other, in the order in which they are needed.</summary>
            private static void Unpacking(List<Item> list, Vector3 moon)
            {
                int me = ++run, rays = new[] { 8, 12, 18, 26, 32, 40 }[Mathf.Clamp(Detail.Level, 0, 5)];
                var todo = new List<Model>();
                var yaws = new List<float>();
                var spun = new List<bool>();
                foreach (var i in list) { var m = i.What < 0 ? station : models[i.What]; if (m.State != 1 && !todo.Contains(m)) { m.State = 0; todo.Add(m); yaws.Add(i.Yaw); spun.Add(list.Exists(o => o.What == i.What && Mathf.Abs(Mathf.DeltaAngle(o.Yaw, i.Yaw)) > 20f)); } }
                int turn = -1;
                for (int k = Mathf.Clamp(SystemInfo.processorCount - 2, 1, 4); k > 0; k--)
                    Task.Run(() =>
                    {
                        for (int i; run == me && (i = System.Threading.Interlocked.Increment(ref turn)) < todo.Count;)
                        {
                            try { Unpack(todo[i], yaws[i], spun[i], moon, rays); }
                            catch (Exception) { todo[i].State = -1; }
                        }
                    });
            }

            // ---- pictures and materials ----

            /// <summary>Small in memory: packed for the graphics card right away. Only this map needs them, so they go when you leave it.</summary>
            private static bool Pic1(string name)      // true: one was read now, that is enough for this moment
            {
                if (pics.ContainsKey(name)) return false;
                if (Preload.Busy(name)) return true;
                var t = Preload.Take(name, false);
                if (t != null) { t.wrapMode = name == "utgard_ground.jpg" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp; t.hideFlags = HideFlags.HideAndDontSave; t.anisoLevel = 6; pics[name] = t; return true; }
                var b = Bytes(name);
                if (b != null)
                {
                    t = new Texture2D(2, 2, TextureFormat.DXT1, true) { name = "DoggoLeveling_" + name, wrapMode = name == "utgard_ground.jpg" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave, anisoLevel = 6 };
                    if (!t.LoadImage(b, false)) { Object.Destroy(t); t = null; }
                    else { Preload.Keep(name, t, false); t.Apply(false, true); }
                }
                pics[name] = t;
                return true;
            }
            internal static IEnumerable<string> Needs()
            {
                yield return "utgard_ground.jpg";
                for (int i = 0; i < Parts.GetLength(0); i++) yield return Parts[i, 1];
                yield return "utgard_atlas.jpg"; yield return "forest_leaves.png"; yield return "forest_path.png";
            }
            private static Texture2D PicOf(string name) => pics.TryGetValue(name, out var t) ? t : null;

            private static Material MatAt(string name) { var g = GameObject.Find(name); var r = g != null ? g.GetComponent<Renderer>() : null; return r != null ? r.sharedMaterial : null; }

            private static void Trash(List<Object> bin) { foreach (var o in bin) if (o is Material m) Drop(m); else if (o != null) Object.Destroy(o); bin.Clear(); }

            private static GameObject Flat(string name, Mesh m, Material mat, Transform on, Vector3 where, List<Object> bin)
            {
                m.RecalculateBounds();
                bin.Add(m);
                var g = Look(name, on, m, mat);
                var r = g.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                g.transform.position = where;
                return g;
            }

            // ---- the better look ----

            private static void Give(Material m, Texture2D better)
            {
                if (m == null || better == null || m.mainTexture == better || swapped.Exists(p => p.Mat == m)) return;
                swapped.Add(new Pic { Mat = m, Old = m.mainTexture });
                m.mainTexture = better;
            }

            /// <summary>This part of the castle gets a look of its own over its old one: the game's material has no colour, and its shapes are joined with those of the whole map. What you bump into is the same shape, alone and with the places of the picture.</summary>
            private static void Dress(Transform t, Texture2D better)
            {
                var old = t.GetComponent<Renderer>();
                var solid = t.GetComponent<MeshCollider>();
                var shape = solid != null ? solid.sharedMesh : null;
                if (old == null || !old.enabled || shape == null || better == null) return;
                if (!dress.TryGetValue(better, out var m) || m == null) { dress[better] = m = Solid("Castle", better, Night, false, 2000, old.sharedMaterial); lookTrash.Add(m); }
                if (shape.subMeshCount == 1) dressed.Add(Look("DoggoLeveling_Castle", t, shape, m));
                else                                             // more than one piece: the black below and the picture are two things then
                    for (int k = under.TryGetValue(m, out var low) && low != null ? 0 : 1; k < 2; k++)
                    {
                        var go = Look("DoggoLeveling_Castle", t, shape, null);
                        var all = new Material[shape.subMeshCount];
                        for (int i = 0; i < all.Length; i++) all[i] = k == 0 ? low : m;
                        go.GetComponent<Renderer>().sharedMaterials = all;
                        dressed.Add(go);
                    }
                hidden.Add(old);
                old.enabled = false;
            }

            private static void GiveCastle()
            {
                var c = castle != null ? castle : castle = GameObject.Find("UtgardTower_Baked");
                castleUp = true;                                // also without one: it is not looked for again and again
                if (c == null) return;
                for (int i = 0; i < Parts.GetLength(0); i++)
                {
                    var t = c.transform.Find(Parts[i, 0]);
                    if (t != null) Dress(t, PicOf(Parts[i, 1]));
                }
            }

            /// <summary>1 done, 0 not yet, -1 it can't be done. The castle only gets its pictures where it stands.</summary>
            private static int BuildLook(bool withCastle)
            {
                var pm = PlayerManager.instance;
                if (pm == null || pm.player == null || pm.loadCurrentScene == null) return 0;
                Material trunk = MatAt("TallTreeTrunk"), leaf = MatAt("TallTreeLeaves");
                if (trunk == null || leaf == null) { lookProblem = "Waiting for the trees of this map."; return 0; }
                if (!pics.ContainsKey("bark")) { pics["bark"] = PictureLit("forest_bark.jpg", x => 1f - Mathf.Pow(1f - x, 1.5f)); return 2; }      // as bright as the old one: the light of the map is painted over it
                if (leafTex == null) { leafTex = Picture("forest_leaves.png"); if (leafTex != null) leafTex.mipMapBias = -0.7f; return 2; }
                if (Pic1("utgard_ground.jpg")) return 2;
                if (withCastle) for (int i = 0; i < Parts.GetLength(0); i++) if (Pic1(Parts[i, 1])) return 2;
                if (PicOf("bark") == null || leafTex == null || PicOf("utgard_ground.jpg") == null) { lookProblem = "The pictures of the better look are missing from the mod"; return -1; }
                if (withCastle) GiveCastle();
                if (lookUp) return 1;
                Give(trunk, PicOf("bark"));
                Give(leaf, leafTex);
                lookRoot = new GameObject("DoggoLeveling_Look");
                Moor();
                Detail.Pictures();
                lookUp = true;
                lookProblem = "";
                return 1;
            }

            /// <summary>The new ground, as high as the old one, a little below it. Its picture is pushed here and there, so you can't see where it begins again.</summary>
            private static void Moor()
            {
                const float cell = 12f, mx = 72f, mz = 120f;
                const int side = 164, row = side + 1;
                float N(float x, float z) => Mathf.Clamp01(Mathf.PerlinNoise(x + 170.3f, z + 170.7f));
                var olds = Terrain.activeTerrains;
                var v = new Vector3[row * row]; var uv = new Vector2[v.Length]; var c = new Color[v.Length]; var t = new int[side * side * 6];
                for (int i = 0; i < v.Length; i++)
                {
                    float x = (i % row - side / 2) * cell, z = (i / row - side / 2) * cell, y = 0f;
                    foreach (var o in olds)
                    {
                        if (o == null || o.terrainData == null) continue;
                        Vector3 p = new Vector3(x + mx, 0f, z + mz), q = p - o.transform.position, s = o.terrainData.size;
                        if (q.x >= 0f && q.z >= 0f && q.x <= s.x && q.z <= s.z) y = o.SampleHeight(p) + o.transform.position.y;
                    }
                    float light = 0.76f + 0.24f * (0.6f * N(x / 67f, z / 67f) + 0.4f * N(x / 21f, z / 21f)), warm = N(x / 41f + 7f, z / 41f), heath = Mathf.Clamp01(N(x / 95f + 3f, z / 95f + 50f) * 2.4f - 1.1f);      // heath: long patches of heather, a little more red and less green
                    v[i] = new Vector3(x, y, z);
                    uv[i] = new Vector2(x / 24f + 0.6f * N(x / 53f, z / 53f + 9f) + 0.5f * N(x / 131f + 5f, z / 131f + 77f), z / 24f + 0.6f * N(x / 53f + 21f, z / 53f) + 0.5f * N(x / 131f + 40f, z / 131f + 12f));
                    c[i] = new Color(light * (0.90f + 0.16f * warm) * (1f + 0.10f * heath), light * (1f - 0.09f * heath), light * (1f - 0.14f * warm) * (1f + 0.05f * heath));
                }
                for (int i = 0, b = 0; i < side * side; i++, b += 6) { int o = i / side * row + i % side, u = o + row; t[b] = o; t[b + 1] = u; t[b + 2] = u + 1; t[b + 3] = o; t[b + 4] = u + 1; t[b + 5] = o + 1; }
                var mat = Solid("Moor", PicOf("utgard_ground.jpg"), new Color(0.56f, 0.64f, 0.50f), false, 2000, MatAt("TallTreeTrunk"));
                lookTrash.Add(mat);
                Flat("DoggoLeveling_Moor", new Mesh { name = "DoggoLeveling_Moor", vertices = v, uv = uv, colors = c, triangles = t }, mat, lookRoot.transform, new Vector3(mx, -0.03f, mz), lookTrash);
                foreach (var o in olds) if (o != null && o.enabled) { hiddenGround.Add(o); o.enabled = false; }      // what you stand on stays, only its look goes
                var outer = GameObject.Find("OuterGrass");
                var r = outer != null ? outer.GetComponent<Renderer>() : null;
                if (r != null && r.enabled) { hidden.Add(r); r.enabled = false; }
            }

            private static void LookDown()
            {
                foreach (var p in swapped) if (p.Mat != null) p.Mat.mainTexture = p.Old;
                swapped.Clear();
                foreach (var o in hiddenGround) if (o != null) o.enabled = true;
                foreach (var r in hidden) if (r != null) r.enabled = true;
                hiddenGround.Clear(); hidden.Clear();
                foreach (var g in dressed) if (g != null) Object.Destroy(g);
                dressed.Clear(); dress.Clear();
                if (lookRoot != null) Object.Destroy(lookRoot);
                Trash(lookTrash);
                lookRoot = null;
                lookUp = castleUp = false;
            }

            private static void NoPictures() { foreach (var t in pics.Values) if (t != null) Object.Destroy(t); pics.Clear(); }

            // ---- the way around the walls of Greywatch ----

            private const int W = 58, H = 72, X0 = -34, Z0 = -14, Wall = 40;
            private static readonly float[] wides = { 2.2f, 5f, 7f };
            private static readonly byte[][] cost = { new byte[W * H], new byte[W * H], new byte[W * H] };      // for three widths: 1 free, 4 close to a wall, Wall in one
            private static readonly int[] goalOf = { -1, -1, -1, -1 };
            private static readonly ushort[][] farOf = { new ushort[W * H], new ushort[W * H], new ushort[W * H], new ushort[W * H] };
            private static float[] costOf;
            private static int lastMap;

            /// <summary>Its wall is a ring with one gate: turning to the shorter side at every stone would never lead around it. So whoever has a wall in its way is told the next place
            /// on the real way, from a coarse map of squares that knows how far each one is from the goal, and its last step is turned that way. The same as ut_through of the Quest version.
            /// touch: only when it stands against something, for titans, who mostly find their own way.</summary>
            internal static Vector3 Through(ref Vector3 p, Vector3 goal, float wide, float step, bool touch)
            {
                if (p.y > 25f) return goal;
                var c = now.Circles;
                if (costOf != c)
                {
                    costOf = c;
                    for (int i = 0; i < goalOf.Length; i++) goalOf[i] = -1;
                    for (int j = 0; j < 3; j++)
                    {
                        for (int i = 0; i < W * H; i++) cost[j][i] = 1;
                        for (int i = 0; i + 3 < c.Length; i += 4)
                        {
                            float r = c[i + 2] + wides[j] + 2f;
                            for (int zz = (int)((c[i + 1] - r - Z0) / 4f); zz <= (int)((c[i + 1] + r - Z0) / 4f) + 1; zz++)
                                for (int xx = (int)((c[i] - r - X0) / 4f); xx <= (int)((c[i] + r - X0) / 4f) + 1; xx++)
                                {
                                    if (xx < 0 || zz < 0 || xx >= W || zz >= H) continue;
                                    float d = new Vector2(X0 + xx * 4 + 2 - c[i], Z0 + zz * 4 + 2 - c[i + 1]).magnitude - r;
                                    byte v = (byte)(d < -2f ? Wall : d < 0f ? 4 : 1);
                                    if (v > cost[j][zz * W + xx]) cost[j][zz * W + xx] = v;
                                }
                        }
                    }
                }
                int w = wide < 3f ? 0 : wide < 5.5f ? 1 : 2, x = Mathf.FloorToInt((p.x - X0) / 4f), z = Mathf.FloorToInt((p.z - Z0) / 4f);
                if (x < 0 || z < 0 || x >= W || z >= H) return goal;
                var much = cost[w];
                bool stop = false;
                if (touch) { for (int i = 0; i + 3 < c.Length && !stop; i += 4) stop = p.y <= c[i + 3] && Forest.Flat(p, c[i], c[i + 1]) < c[i + 2] + wide + 0.5f; }
                else                                             // is there a wall between it and the goal?
                {
                    float far = Forest.Flat(p, goal.x, goal.z);
                    for (float s = 0f; s < far && !stop; s += 2f)
                    {
                        int a = Mathf.FloorToInt((Mathf.Lerp(p.x, goal.x, s / far) - X0) / 4f), b = Mathf.FloorToInt((Mathf.Lerp(p.z, goal.z, s / far) - Z0) / 4f);
                        stop = a >= 0 && b >= 0 && a < W && b < H && much[b * W + a] > 1;
                    }
                }
                if (!stop) return goal;
                int g = (int)Mathf.Clamp((goal.z - Z0) / 4f, 0f, H - 1) * W + (int)Mathf.Clamp((goal.x - X0) / 4f, 0f, W - 1), k = Array.IndexOf(goalOf, w * W * H + g);
                if (k < 0)
                {
                    k = lastMap = (lastMap + 1) % goalOf.Length;
                    goalOf[k] = w * W * H + g;
                    var f = farOf[k];
                    for (int i = 0; i < f.Length; i++) f[i] = 65535;
                    var next = new Queue<int>();
                    var waits = new bool[W * H];
                    f[g] = 0; next.Enqueue(g); waits[g] = true;
                    while (next.Count > 0)
                    {
                        int o = next.Dequeue(), cx = o % W, cz = o / W;
                        waits[o] = false;
                        for (int dz = -1; dz < 2; dz++)
                            for (int dx = -1; dx < 2; dx++)
                            {
                                if (dx == 0 && dz == 0 || cx + dx < 0 || cz + dz < 0 || cx + dx >= W || cz + dz >= H) continue;
                                int q = o + dz * W + dx, v = f[o] + much[q] * (dx != 0 && dz != 0 ? 7 : 5);
                                if (v >= f[q] || v > 65000) continue;
                                f[q] = (ushort)v;
                                if (!waits[q]) { waits[q] = true; next.Enqueue(q); }
                            }
                    }
                }
                var fars = farOf[k];
                int at1 = z * W + x;
                for (int i = 0; i < 2; i++)                      // two squares further on
                {
                    int best = at1;
                    for (int dz = -1; dz < 2; dz++)
                        for (int dx = -1; dx < 2; dx++) { int nx = at1 % W + dx, o = at1 + dz * W + dx; if (nx >= 0 && nx < W && o >= 0 && o < W * H && fars[o] < fars[best]) best = o; }
                    at1 = best;
                }
                if (at1 == g) return goal;
                Vector3 to = new Vector3(X0 + at1 % W * 4 + 2, p.y, Z0 + at1 / W * 4 + 2), old = goal - p, way = to - p;
                old.y = 0f;
                if (old.magnitude > 0.1f && way.magnitude > 0.1f) p += (way.normalized - old.normalized) * step;
                return to;
            }

            // ---- the map itself ----

            private static int Build(int which)      // 1 it is being built, 2 a picture was read, 0 not yet, -1 it can't be done
            {
                var pm = PlayerManager.instance;
                if (pm == null || pm.player == null || pm.loadCurrentScene == null) return 0;
                if (!readTried) Read();                        // the refill stations are in the file of the forest
                if (!ReadPak() || refillShape == null) { problem = NameOf(which) + " is missing from the mod"; return -1; }
                if (Pic1("utgard_atlas.jpg")) return 2;
                if (roadTex == null) { roadTex = Picture("forest_path.png"); return 2; }
                var tex = PicOf("utgard_atlas.jpg");
                var flat = Shader.Find("Sprites/Default");
                Material leaf = MatAt("TallTreeLeaves"), trunk = MatAt("TallTreeTrunk");
                if (tex == null || roadTex == null) { problem = "The pictures of this map are missing from the mod"; return -1; }
                if (castle == null) castle = GameObject.Find("UtgardTower_Baked");
                if (castle == null || leaf == null || trunk == null || flat == null) { problem = "Waiting for the castle of this map."; return 0; }
                if (station == null) station = new Model { S = refillShape, Reach = 330f, Redo = true };
                var spawn = GameObject.Find("PlayerSpawn");
                start = spawn != null ? spawn.transform.position : usual;
                now = layouts[which - 1];
                root = new GameObject("DoggoLeveling_Keep");
                houseMat = stone = Solid("Keep", tex, Color.white, true, 2000, trunk);
                lampMat = shine = Solid("Lamps", tex, LampDay, false, 3700, trunk);      // after the dark of the night
                leaves = new Material(leaf) { name = "DoggoLeveling_Leaves", mainTexture = leafTex };
                ways = new Material(flat) { name = "DoggoLeveling_Way", mainTexture = roadTex, color = new Color(0.40f, 0.41f, 0.44f), renderQueue = 2606 };      // after everything solid and after the sky
                var far = new Material(flat) { name = "DoggoLeveling_Mountains", renderQueue = 2550 };
                trash.Add(stone); trash.Add(shine); trash.Add(leaves); trash.Add(ways); trash.Add(far);
                refill = GameObject.Find("Refills/Box-Refill");
                foreach (var w in now.Ways)                    // they come with Dim
                {
                    w.Go = Flat("DoggoLeveling_Way", w.Mesh = new Mesh { name = "DoggoLeveling_Way", vertices = w.V, uv = w.Uv, colors = w.C, triangles = w.T }, ways, root.transform, new Vector3(w.X, 0.04f, w.Z), trash);
                    w.Go.SetActive(false);
                }
                farGo = Flat("DoggoLeveling_Mountains", new Mesh { name = "DoggoLeveling_Mountains", vertices = hills.V, colors = hills.C, triangles = hills.T }, far, root.transform, Vector3.zero, trash);
                farGo.transform.position = new Vector3(68f, 0f, 124f);      // around the middle of the map, and there they stay: Camp.SeeFar lets the eyes reach them from every corner
                Sky.Place = 3;
                Sky.Far(farGo, far);
                // the nearest first. For Greywatch that is what stands under the place where everyone begins, wherever I am now
                var me = which == 2 ? start : pm.player.transform.position;
                foreach (var i in now.Items) { i.State = i.Turn = i.Box = 0; i.Go = null; i.Looks = null; i.Hidden = false; i.Far = Forest.Flat(me, i.At.x, i.At.z); }
                order = new List<Item>(now.Items);
                order.Sort((a, b) => a.Far.CompareTo(b.Far));
                var moon = GameObject.Find("Directional Light");
                Unpacking(order, moon != null && moon.transform.forward.y < -0.2f ? -moon.transform.forward : new Vector3(0.42f, 0.8f, 0.43f).normalized);
                done = 0; all = false; standing = which == 1;
                upSize = which;
                problem = "";
                Detail.Pictures();
                return 1;
            }

            private static Mesh Part(Model m, int[] of, bool white)
            {
                if (of == null || of.Length == 0) return null;
                var place = new Dictionary<int, int>();
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new int[of.Length];
                for (int i = 0; i < of.Length; i++)
                {
                    if (!place.TryGetValue(of[i], out int k))
                    {
                        place[of[i]] = k = v.Count;
                        v.Add(m.V[of[i]]); uv.Add(m.Uv[of[i]]); c.Add(white || m.C == null ? Color.white : m.C[of[i]]);
                    }
                    t[i] = k;
                }
                var part = new Mesh { name = "DoggoLeveling_Part" };
                part.SetVertices(v); part.SetUVs(0, uv); part.SetColors(c); part.SetTriangles(t, 0);
                part.RecalculateBounds();
                return part;
            }

            private static void MeshOf(Model m)
            {
                if (m.Mesh != null) return;
                var white = m.C;
                m.Mesh = new Mesh { name = "DoggoLeveling_" + m.S.Name, vertices = m.V, uv = m.Uv };
                if (white != null) m.Mesh.colors = white;
                m.Mesh.triangles = m.T;
                m.Mesh.RecalculateBounds();
                if (m.Leaves) m.Mesh.RecalculateNormals();
                m.Lamps = Part(m, m.Lit, true);                 // lamps and windows are a shape of their own, and so are the small things
                m.Small = Part(m, m.Few, false);
            }

            /// <summary>No mist reaches the ways, so they get thinner the way the ground gets misty: they are never suddenly there.</summary>
            private static void Dim(Way w, Vector3 me)
            {
                float from = RenderSettings.fogStartDistance, to = Mathf.Max(from + 1f, RenderSettings.fogEndDistance);
                bool here = Forest.Flat(me, w.X, w.Z) < to + 70f;
                if (w.Go == null || !here && !w.Go.activeSelf) return;
                if (here && w.Go.activeSelf && (me - w.Last).sqrMagnitude < 4f) return;      // nearly the same place as last time
                w.Last = me;
                if (here)
                {
                    if (w.Now == null) w.Now = (Color[])w.C.Clone();
                    for (int i = 0; i < w.Now.Length; i++)
                    {
                        float dx = w.X + w.V[i].x - me.x, dz = w.Z + w.V[i].z - me.z;
                        w.Now[i].a = w.C[i].a * Mathf.Clamp01((to - Mathf.Sqrt(dx * dx + dz * dz + me.y * me.y)) / (to - from));
                    }
                    w.Mesh.colors = w.Now;
                }
                if (w.Go.activeSelf != here) w.Go.SetActive(here);
            }

            private static Model Of(Item i) => i.What < 0 ? station : models[i.What];

            /// <summary>A little more of this one. true: it stands.</summary>
            private static bool Put(Item i)
            {
                var m = Of(i);
                if (m.State < 0) { i.State = 2; return true; }
                if (i.State == 0)
                {
                    MeshOf(m);
                    i.Go = Look("DoggoLeveling_Keep", root.transform, m.Mesh, m.Leaves ? leaves : stone);
                    if (m.Lamps != null) Look("lamps", i.Go.transform, m.Lamps, shine);
                    i.One = i.Bare = false;
                    i.Main = m.Leaves ? null : i.Go.GetComponent<Renderer>();
                    i.Few = m.Small != null ? Look("small", i.Go.transform, m.Small, stone).GetComponent<Renderer>() : null;
                    if (i.What < 0 && refill != null)          // the game's own station, unseen, does the work
                    {
                        var o = Object.Instantiate(refill, Vector3.up * 0.8f, refill.transform.rotation);
                        var r = o.GetComponent<Renderer>();
                        if (r != null) r.enabled = false;
                        foreach (Transform k in o.transform) k.gameObject.SetActive(false);
                        o.transform.localScale = Vector3.one * 16f;
                        o.transform.SetParent(i.Go.transform, true);
                    }
                    i.Looks = i.What < 0 ? i.Go.GetComponents<Renderer>() : i.Go.GetComponentsInChildren<Renderer>();
                    i.Go.transform.SetPositionAndRotation(i.At, Quaternion.Euler(0f, i.Yaw, 0f));
                    Sky.Lamps(i.Go.transform, m.Lamps);
                    i.State = 1;
                    return false;
                }
                if (i.Turn < m.Boxes.Count)                    // one group of walls
                {
                    var g = m.Boxes[i.Turn++];
                    var c = new GameObject("wall");
                    c.transform.SetParent(i.Go.transform, false);
                    c.transform.localRotation = g.Q;
                    for (int k = 0; k < g.At.Count; k++) { var b = c.AddComponent<BoxCollider>(); b.center = g.At[k]; b.size = g.Size[k]; }
                }
                if (i.Turn < m.Boxes.Count) return false;
                i.State = 2;
                return true;
            }

            private static bool Ours(Collider c) => c != null && root != null && c.transform.IsChildOf(root.transform);

            /// <summary>Is there a floor of ours under the place where everyone begins?</summary>
            private static bool FloorAt(Vector3 p, out float y)
            {
                y = p.y;
                Physics.SyncTransforms();
                int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.6f, Vector3.down, below, 6f, ~0, QueryTriggerInteraction.Ignore);
                bool yes = false;
                for (int i = 0; i < n; i++) if (Ours(below[i].collider) && (!yes || below[i].point.y > y)) { y = below[i].point.y; yes = true; }
                return yes;
            }

            /// <summary>Everyone's own game brings its own player to the start when the floor under them goes, so nobody falls or stands in a wall.</summary>
            private static void Bring() { bring = true; nextBring = 0f; bringEnds = Time.unscaledTime + 20f; BringTick(); }
            private static void BringTick()
            {
                if (!bring || Time.unscaledTime < nextBring) return;
                nextBring = Time.unscaledTime + 0.3f;
                if (Gym.Inside || Time.unscaledTime > bringEnds) { bring = false; return; }
                Vector3 to = start == Vector3.zero ? usual : start;
                if (PhotonNetwork.InRoom)                      // everybody a step apart
                {
                    float a = PhotonNetwork.LocalPlayer.ActorNumber * 2.4f;
                    var by = to + new Vector3(Mathf.Cos(a) * 1.3f, 0f, Mathf.Sin(a) * 1.3f);
                    Physics.SyncTransforms();
                    if (Physics.Raycast(by + Vector3.up * 0.6f, Vector3.down, out var floor, 6f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(floor.point.y - Top) < 0.6f) to = by;
                }
                Physics.SyncTransforms();
                int n = Physics.RaycastNonAlloc(to + Vector3.up * 0.6f, Vector3.down, below, 6f, ~0, QueryTriggerInteraction.Ignore);
                float y = -1f;
                for (int i = 0; i < n; i++) if (below[i].collider.attachedRigidbody == null && !(below[i].collider is CharacterController)) y = Mathf.Max(y, below[i].point.y);
                if (y >= 0f && Admin.Place(new Vector3(to.x, y, to.z), true) == null) bring = false;      // not while you are dead or grabbed: a little later
            }

            /// <summary>On, in or over the castle: that is where floors come and go.</summary>
            private static bool AtCastle(Vector3 p) => p.x > 8f && p.x < 132f && p.z > 12f && p.z < 232f && p.y < 140f;

            private static bool InWall(Vector3 p)
            {
                int n = Physics.OverlapSphereNonAlloc(p, 0.22f, touch, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) if (Ours(touch[i])) return true;
                return false;
            }

            private static void Swap2(bool old)      // the game's castle comes back, or goes
            {
                if (castle != null && castle.activeSelf != old) castle.SetActive(old);
                Physics.SyncTransforms();
            }

            private static void Building(Vector3 me)
            {
                var clock = Stopwatch.StartNew();
                bool more = false;
                while (done < order.Count && clock.Elapsed.TotalMilliseconds < Budget)
                {
                    var i = order[done];
                    if (Of(i).State == 0) { more = true; break; }      // its shape is still being unpacked
                    if (!Put(i)) continue;
                    done++; more = true;
                    if (standing) continue;
                    if (FloorAt(start, out _))                  // now the old castle can go
                    {
                        standing = true;
                        Swap2(false);
                        if (AtCastle(me)) { Bring(); return; }
                        LetGo(me);
                    }
                }
                if (more && standing && !bring && InWall(me)) Bring();
                if (done < order.Count) return;
                if (!standing)                                  // no floor there in the file: a plain one of stone, before the old castle goes
                {
                    Slab();
                    standing = true;
                    Swap2(false);
                    if (AtCastle(me)) Bring(); else LetGo(me);
                }
                all = true;
                if (told != upSize) { told = upSize; Plugin.Show(upSize == 2 ? "Welcome to Greywatch" : "Welcome to the old keep"); }
                nextSee = 0f;
                foreach (var m in models) Empty(m);
                if (station != null) Empty(station);
            }
            /// <summary>Its top is where the floor of the old tower was.</summary>
            private static void Slab()
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);      // only for its shape
                var m = Object.Instantiate(box.GetComponent<MeshFilter>().sharedMesh);
                box.SetActive(false); Object.Destroy(box);
                var uv = m.uv; var c = new Color[uv.Length];
                for (int i = 0; i < uv.Length; i++) { uv[i] = new Vector2(0.015f + uv[i].x * 0.22f, 0.515f + uv[i].y * 0.22f); c[i] = new Color(0.28f, 0.29f, 0.32f); }
                m.uv = uv; m.colors = c;
                trash.Add(m);
                var g = Look("DoggoLeveling_Keep", root.transform, m, stone);
                g.AddComponent<BoxCollider>().size = Vector3.one;
                g.transform.localScale = new Vector3(18f, 1f, 18f);
                g.transform.position = new Vector3(start.x, Top - 0.5f, start.z);
            }
            private static void Empty(Model m) { if (m.Mesh == null) return; m.V = null; m.Uv = null; m.C = null; m.T = m.Lit = m.Few = null; m.State = 0; }      // the mesh has them; the boxes stay small

            private static readonly float[] Smalls = { 10f, 16f, 24f, 32f, 42f, 55f };      // from how far away small things are drawn
            /// <summary>The whole map is always there, also what stands deep in the mist. Only what you cannot see is not drawn: in Greywatch the rooms behind walls and glass until you are 12 m from the building (nobody sees them from more than 9 m outside), in the old keep the small things.</summary>
            private static void See(Vector3 me)
            {
                if (Time.time < nextSee) return;
                nextSee = Time.time + 0.25f;
                float clear = RenderSettings.fog && RenderSettings.fogMode == FogMode.Linear ? RenderSettings.fogStartDistance + 5f : 1e9f, few = Grey ? 12f : Smalls[Mathf.Clamp(Detail.Level, 0, 5)];
                foreach (var i in now.Items)
                {
                    if (i.Looks == null) continue;
                    var m = Of(i);
                    float d = Forest.Flat(me, i.At.x, i.At.z);
                    bool hide = false;
                    if (i.Main != null)
                    {
                        // all of it nearer than the mist: one layer is enough
                        float up = Mathf.Max(Mathf.Abs(i.At.y + m.High - me.y), Mathf.Abs(i.At.y + m.Low - me.y)), last = Mathf.Sqrt((d + m.Wide) * (d + m.Wide) + up * up);
                        bool one = last < clear + (i.One ? 12f : 0f);
                        if (one != i.One) { i.One = one; Layers(i.Main, stone, one); if (i.Few != null) Layers(i.Few, stone, one); }
                    }
                    if (i.Few != null)
                    {
                        float dy = Mathf.Max(0f, Mathf.Max(me.y - i.At.y - m.High, i.At.y + m.Low - me.y)), turn = i.Yaw * Mathf.Deg2Rad, ex = me.x - i.At.x, ez = me.z - i.At.z, lx = ex * Mathf.Cos(turn) - ez * Mathf.Sin(turn), lz = ex * Mathf.Sin(turn) + ez * Mathf.Cos(turn);
                        float bx = Mathf.Max(0f, Mathf.Max(m.X0 - lx, lx - m.X1)), bz = Mathf.Max(0f, Mathf.Max(m.Z0 - lz, lz - m.Z1)), by = Mathf.Sqrt(bx * bx + bz * bz);      // from its outline: a long hall is no big circle
                        bool bare = by * by + dy * dy > (i.Bare ? few * few : (few + 4f) * (few + 4f));
                        if (bare != i.Bare || hide != i.Hidden) { i.Bare = bare; i.Few.enabled = !hide && !bare; }
                    }
                    if (hide == i.Hidden) continue;
                    i.Hidden = hide;
                    foreach (var r in i.Looks) if (r != null && r != i.Few) r.enabled = !hide;
                }
            }

            /// <summary>sameLevel: the old castle first, then ours goes, then whoever was up there stands at the start.</summary>
            private static void Down(bool sameLevel)
            {
                run++;                                         // nobody needs what is still being unpacked
                bool changed = sameLevel && upSize == 2 && standing;
                if (sameLevel) Swap2(true);
                var pm = PlayerManager.instance;
                bool here = sameLevel && root != null && pm != null && pm.player != null;
                var me = here ? pm.player.transform.position : Vector3.zero;
                float was = here ? Below(me) : 0f;
                if (root != null) { root.SetActive(false); Object.Destroy(root); }
                if (here) Physics.SyncTransforms();
                bool mine = here && (changed && AtCastle(me) || Below(me) < was - 1f);      // the old walls come back around me, or I stood on a roof of ours
                if (here && !mine) LetGo(me);
                root = farGo = null;
                Camp.NearAgain();
                Trash(trash);
                if (models != null) foreach (var m in models) Lose(m);
                if (station != null) Lose(station);
                station = null;
                if (houseMat == stone) houseMat = null;
                if (lampMat == shine) lampMat = null;
                stone = shine = leaves = ways = null;
                refill = null;
                if (now != null) foreach (var i in now.Items) { i.Go = null; i.Looks = null; i.Main = i.Few = null; i.State = 0; }
                if (upSize > 0) Sky.Place = 0;
                order = null; done = 0; standing = all = false;
                upSize = 0;
                if (mine) Bring();
            }
            private static void Lose(Model m) { if (m.Mesh != null) Object.Destroy(m.Mesh); if (m.Lamps != null) Object.Destroy(m.Lamps); if (m.Small != null) Object.Destroy(m.Small); m.Mesh = m.Lamps = m.Small = null; m.State = 0; }

            /// <summary>How high the floor under this place is.</summary>
            private static float Below(Vector3 p)
            {
                int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.3f, Vector3.down, below, 200f, ~0, QueryTriggerInteraction.Ignore);
                float y = 0f;
                for (int i = 0; i < n; i++) if (below[i].collider.attachedRigidbody == null && !(below[i].collider is CharacterController)) y = Mathf.Max(y, below[i].point.y);
                return y;
            }

            /// <summary>A hook may hang on what is gone now: it comes back.</summary>
            private static void LetGo(Vector3 me) { if (StaticVariables.leftHooked || StaticVariables.rightHooked) Admin.Place(me, false); }

            /// <summary>Another level, or the same one once more: the game has thrown everything away already.</summary>
            private static void Forget()
            {
                Down(false);
                LookDown();
                castle = null; bring = false;
                tries = lookTries = told = 0; next = lookNext = Time.unscaledTime + 0.6f; problem = lookProblem = "";
            }

            internal static void Tick()
            {
                if (size == null) return;
                Ask();
                string map = Plugin.Map;
                if (map != at) { at = map; Forget(); if (!Map) NoPictures(); }
                if (Up && root == null || lookUp && lookRoot == null) Forget();      // the same map once more
                if (!Map) return;
                int want = Wanted();
                bool look = want > 0 || LookOnly();
                BringTick();
                if (want != lastWant) { lastWant = want; tries = lookTries = 0; problem = ""; }      // the host has changed it: try again
                if (Up && upSize != want) { Down(true); if (want == 0) Plugin.Show("The better Utgard is off"); next = Time.unscaledTime + 0.2f; return; }
                // Greywatch first: its floor has to be there soon, or you look at the old castle for long
                if (!Up && want > 0 && tries <= 5 && Time.unscaledTime >= next && (want == 2 || castleUp || lookTries > 5))
                {
                    int r = -1;
                    try { r = Build(want); }
                    catch (Exception e) { problem = NameOf(want) + " could not be built: " + e.Message; Safe.WarnOnce("utgard", "better Utgard: " + e); }
                    next = r == 2 ? 0f : Time.unscaledTime + 1.5f;
                    if (r < 0) { tries++; Down(true); if (tries > 5) Plugin.Say(problem, true); }
                    if (r != 0) return;
                }
                if (lookUp && !look) LookDown();
                if (look && (!lookUp || !castleUp && want != 2) && lookTries <= 5 && Time.unscaledTime >= lookNext)
                {
                    int r = -1;
                    try { r = BuildLook(want != 2); }
                    catch (Exception e) { lookProblem = "The better look could not be made: " + e.Message; Safe.WarnOnce("utgardlook", "Utgard look: " + e); }
                    lookNext = r == 1 ? 0f : Time.unscaledTime + (r == 2 ? 0.12f : 1.5f);      // big pictures: a moment to look around between them
                    if (r < 0) { lookTries++; LookDown(); if (lookTries > 5 && want == 0) Plugin.Say(lookProblem, true); }
                    if (r == 2) return;                          // a picture was read: enough for now
                }
                var pm = PlayerManager.instance;
                if (!Up || pm == null || pm.player == null) return;
                var me = pm.player.transform.position;
                if (all) me = Tour.From(me);
                Camp.SeeFar();
                if (leaves != null && leaves.mainTexture == null) leaves.mainTexture = leafTex;
                if (!all) { Building(me); if (!Up) return; }
                if (shine != null) shine.color = Color.Lerp(LampDay, LampNight, Sky.Dark);
                See(me);
                for (int i = 0; i < 2 && i < now.Ways.Count; i++) Dim(now.Ways[turn++ % now.Ways.Count], me);
                if (Mine && Time.time >= push) { push = Time.time + 0.08f; LeadTitans(); }      // walls are solid for titans, too
            }
        }
    }
}
