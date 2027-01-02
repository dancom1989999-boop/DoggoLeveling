// The better Titan Forest: the map goes on far behind its old edge, with new trees, houses, refill stations and titans, and a big lodge instead of the cabin.
// What stands where is in art/forest.pak (made by tools/forest.py of the Quest version). The trees are the game's own, taken from the level you are in; the pictures are this mod's own.
// The host of a server switches it for everyone with the mod. The same as forest.c of the Quest version.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static partial class Forest
    {
        private const string Key = "dgForest";
        private const float CellSize = 160f;
        private enum Kind { House, Refill, Tree, Grove }
        private sealed class Shape { internal string Name; internal int Vn, Tn, Bn, Glow, Raw, Tiny; internal Mesh Small; internal int[] From; internal float Wide, Low, High; internal float Step; internal byte[] Packed; internal float[] Box; internal Mesh Mesh, Lamps; internal bool Known, Leaves; internal int Stand; internal float Yaw; }      // each building is packed on its own, and there is only one of each
        private sealed class Thing { internal bool One; internal Kind Kind; internal int What, State, Boxes; internal bool Felled; internal Cell Cell; internal Vector3 At; internal float Yaw; internal GameObject Go; internal Renderer[] Skins; internal GameObject Few; internal bool Bare; internal bool Hid; }      // State: 0 not there, 1 being built, 2 there
        private sealed class Cell { internal int X, Z, Trees, Here; internal GameObject Go; internal Mesh Mesh; internal bool Shown, Far; }
        private struct Swap { internal Material Mat; internal Texture Old; }
        private struct Stretch { internal Transform T; internal Vector3 Was; }
        private sealed class Guide { internal Transform T; internal Vector3 At, Home; internal int Goal; }

        private static readonly string[] Types = { "ThickTree1", "ThickTree2", "ThickTree3", "ThickTree4", "SkinnyTree1", "SkinnyTree2", "SkinnyTree3", "SkinnyTree4" };
        private const int Highs = 6, Guides = 30;
        private static Shape[] shapes;
        private static Shape refillShape, giantShape;
        private static readonly List<Thing> things = new List<Thing>();
        private static readonly List<Cell> cells = new List<Cell>();
        private static float[] road;                            // 96 points around the path of the map: x, z
        private static float[] circles, solid, walk, trunk;    // x, z, how wide, how high: the new things, and the trees of the map itself; x, z; for 8 kinds at 6 heights: height, x, z, how thick

        private static ConfigEntry<bool> wantIt;
        private static FieldInfo fRespawning;
        private static readonly Dictionary<Type, FieldInfo> agents = new Dictionary<Type, FieldInfo>();
        private static int up;                                 // 1 only looks better, 2 the whole forest stands
        private static bool readTried;
        private static ConfigEntry<bool> wantLook;
        private static readonly List<Terrain> floors = new List<Terrain>();
        private static readonly List<GameObject> floorGo = new List<GameObject>();
        private static readonly List<Mesh> floorMesh = new List<Mesh>();
        private static Material floorMat, lampMat, layerMat, roadMat;
        private static Texture2D floorTex, roadTex;
        private static int tried;
        private static float nextTry, busyUntil, nextPush, nextAsk;
        private static int roomSays = -1;                      // 1 on, 0 off, -1 nothing yet
        private static string where = "", why = "";
        private static Texture2D barkTex, dimTex, leafTex, houseTex;
        private static Material barkMat, trunkMat, leafMat, houseMat;
        private static readonly GameObject[] bark = new GameObject[8];
        private static readonly Mesh[] barkMesh = new Mesh[8], leafMesh = new Mesh[8];
        private static GameObject grove, refill, cabin;
        private static readonly List<GameObject> refillLooks = new List<GameObject>();
        private static readonly List<Swap> swaps = new List<Swap>();
        private static readonly List<Stretch> stretched = new List<Stretch>();
        private static readonly List<Guide> guides = new List<Guide>();
        private static Transform[] oldFollow;
        private static LoadCurrentScene held;
        internal static ConfigEntry<int> Limit;                // titans at once
        private static FieldInfo fMax, fMax1, fNow1;
        private static MethodInfo mMore1;
        private static NetworkSceneController counter;         // what makes the titans in a server
        private static Scoring counter1;                       // and alone
        private static int maxWas, maxWas1;
        private static float nextCount;

        internal static void Init()
        {
            Camp.Init();
            Utgard.Init();
            wantIt = Plugin.Cfg.Bind("Maps", "BetterTitanForest", false, "Better Titan Forest: the map goes on behind its old edge. In a server the host decides.");
            wantLook = Plugin.Cfg.Bind("Maps", "BetterTitanForestLook", false, "Titan Forest: only the better trees, leaves and floor, for you alone, while the Better Titan Forest itself is off. Works on every server.");
            Limit = Plugin.Cfg.Bind("Maps", "BetterTitanForestTitans", 24, new ConfigDescription("Better Titan Forest: how many titans there are at once. The game's own limit is 12.", new AcceptableValueRange<int>(12, 40)));
            fRespawning = Safe.Field(typeof(LoadCurrentScene), "respawning");
            fMax = Safe.Field(typeof(NetworkSceneController), "maxTitans");
            fMax1 = Safe.Field(typeof(Scoring), "maxTitans");
            fNow1 = Safe.Field(typeof(Scoring), "currentTitans");
            mMore1 = Safe.Method(typeof(Scoring), "SpawnNewTitan");
        }

        private static bool Map => Plugin.Map.Contains("TitanForest");
        internal static bool Wanted() => PhotonNetwork.InRoom ? roomSays == 1 : wantIt != null && wantIt.Value;
        /// <summary>May I switch it: the host, or alone.</summary>
        internal static bool Mine => !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;
        internal static bool Whole => up == 2 || Camp.Up || Utgard.Up;      // the camp and Utgard have the same rules for bosses: around their houses
        private static float[] News => Camp.Up ? Camp.Circles : Utgard.Up ? Utgard.Circles : circles;
        private static float[] Olds => Camp.Up ? Camp.Trees : Utgard.Up ? Utgard.Trees : solid;
        internal static bool Here => up == 2;                  // only the forest
        internal static bool LookOnly() => wantLook != null && wantLook.Value;
        internal static void SetLook(bool on) { wantLook.Value = on; nextTry = 0f; tried = 0; Plugin.Say(on ? "Titan Forest: only the better look, for you alone" : "The better look on its own: off"); }
        internal static string LookStatus() => up == 1 ? "You see the better look now." : up == 2 ? "The whole forest is on, so this is not needed now." : LookOnly() ? "You see it on the Titan Forest map." : "";
        internal static string Status() => !Wanted() ? Mine ? "Better Titan Forest is off." : "Better Titan Forest is off. Only the host of this server can switch it." : up == 2 ? "Better Titan Forest is on." : why != "" ? why : "Better Titan Forest is on. You see it on the Titan Forest map.";

        internal static void Set(bool on)
        {
            if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient) { Plugin.Say("Only the host can switch the Better Titan Forest. You can use \"Only the better look\"", true); return; }
            wantIt.Value = on;
            if (PhotonNetwork.InRoom) { Tell(on); roomSays = on ? 1 : 0; }
            nextTry = 0f; tried = 0;
            Plugin.Say(!on ? "Better Titan Forest: off" : Map ? "Better Titan Forest: on" : "Better Titan Forest: on. Go to the Titan Forest map to see it");
        }

        private static void Tell(bool on) => PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { Key, on ? 1 : 0 } });

        private static void AskRoom()
        {
            if (Time.unscaledTime < nextAsk) return;
            nextAsk = Time.unscaledTime + 0.5f;
            roomSays = PhotonNetwork.InRoom && Link.Room(Key) is int n ? n : -1;
            if (roomSays < 0 && PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient && wantIt.Value) { Tell(true); roomSays = 1; }      // a new server, and the host has it on
        }

        // ---- the file ----

        internal static byte[] Bytes(string name)
        {
            using (var s = Maps.Open(name))
            {
                if (s == null) return null;
                var b = new byte[s.Length];
                int at = 0;
                while (at < b.Length) { int n = s.Read(b, at, b.Length - at); if (n <= 0) break; at += n; }
                return b;
            }
        }

        private static float[] Floats(BinaryReader r, int n) { var f = new float[n]; for (int i = 0; i < n; i++) f[i] = r.ReadSingle(); return f; }

        private static void Read()
        {
            readTried = true;
            var bytes = Bytes("forest.pak");
            if (bytes == null) { why = "The forest is missing from the mod"; return; }
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                r.ReadInt32();
                shapes = new Shape[r.ReadInt32()];
                for (int i = 0; i < shapes.Length; i++)
                {
                    var s = shapes[i] = new Shape { Name = Encoding.ASCII.GetString(r.ReadBytes(12)).TrimEnd('\0') };
                    s.Vn = r.ReadInt32(); s.Tn = r.ReadInt32(); s.Bn = r.ReadInt32(); s.Glow = r.ReadInt32(); s.Tiny = (s.Glow >> 16) * 3; s.Glow &= 0xFFFF; s.Step = r.ReadSingle(); s.Raw = r.ReadInt32();
                    int size = r.ReadInt32();
                    s.Packed = r.ReadBytes(size);
                    r.ReadBytes((4 - size % 4) % 4);
                    s.Known = true;                            // its light is in the file
                    if (s.Name == "refill") refillShape = s;
                    if (s.Name == "giant") giantShape = s;
                }
                for (int left = r.ReadInt32(); left > 0; left--) { int what = r.ReadInt32(); var f = Floats(r, 4); things.Add(new Thing { Kind = Kind.House, What = what, At = new Vector3(f[0], f[1], f[2]), Yaw = f[3] }); }
                for (int left = r.ReadInt32(); left > 0; left--) { var f = Floats(r, 4); things.Add(new Thing { Kind = Kind.Refill, At = new Vector3(f[0], f[1], f[2]), Yaw = f[3] }); }
                for (int left = r.ReadInt32(); left > 0; left--)
                {
                    int what = r.ReadInt32();
                    var f = Floats(r, 3);
                    int x = Mathf.FloorToInt(f[0] / CellSize), z = Mathf.FloorToInt(f[1] / CellSize);
                    var c = cells.Find(o => o.X == x && o.Z == z);
                    if (c == null) cells.Add(c = new Cell { X = x, Z = z });
                    c.Trees++;
                    things.Add(new Thing { Kind = Kind.Tree, What = what, Cell = c, At = new Vector3(f[0], 0f, f[1]), Yaw = f[2] });
                }
                for (int left = r.ReadInt32(); left > 0; left--) { var f = Floats(r, 3); things.Add(new Thing { Kind = Kind.Grove, At = new Vector3(f[0], 0f, f[1]), Yaw = f[2] }); }
                circles = Floats(r, r.ReadInt32() * 4);
                solid = Floats(r, r.ReadInt32() * 4);
                walk = Floats(r, r.ReadInt32() * 2);
                road = Floats(r, r.ReadInt32() * 2);
                trunk = Floats(r, 8 * Highs * 4);
            }
        }

        internal static Texture2D Picture(string name)
        {
            var t = Preload.Take(name, false);
            if (t != null) { t.wrapMode = TextureWrapMode.Repeat; t.hideFlags = HideFlags.HideAndDontSave; t.anisoLevel = 4; return t; }
            var b = Bytes(name);
            if (b == null) return null;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "DoggoLeveling_" + name, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave, anisoLevel = 4 };
            if (!t.LoadImage(b, false)) return null;
            Preload.Keep(name, t, false);
            t.Apply(false, true);
            return t;
        }
        /// <summary>The pictures that a map needs, for Preload. none: you are in the menu, then those of the maps that are switched on.</summary>
        internal static IEnumerable<string> Pictures(bool wood, bool camp, bool keep, bool none)
        {
            if ((wood || none) && (Wanted() || LookOnly())) foreach (var n in new[] { "forest_bark.jpg", "forest_ground.jpg", "forest_leaves.png", "forest_atlas.jpg", "forest_path.png" }) yield return n;
            if ((camp || none) && (Camp.Wanted() > 0 || Camp.LookOnly())) foreach (var n in new[] { "camp_grass.jpg", "forest_leaves.png", "forest_atlas.jpg", "forest_path.png" }) yield return n;
            if ((keep || none) && (Utgard.Wanted() > 0 || Utgard.LookOnly())) foreach (var n in Utgard.Needs()) yield return n;
        }

        // ---- light on new things ----
        // The game's trunks have a material that knows only its picture: no colour, no light. So new things get their own one, with the light painted on their corners.

        private static readonly Dictionary<Material, Material> under = new Dictionary<Material, Material>();
        private static readonly Dictionary<int, Material> blacks = new Dictionary<int, Material>();

        /// <summary>Picture x the colour of the corner x this colour, with the right mist and without any light. Corners (from Shade) are half as bright as meant, so shaded = twice the colour.
        /// The game's only material that knows corners gets black in the mist, not the colour of the mist: so it is added to a black one below it that has the right mist. Look puts both on.</summary>
        internal static Material Solid(string name, Texture pic, Color c, bool shaded, int queue, Material instead)
        {
            Shader sum = Shader.Find("Particles/Standard Unlit"), black = Shader.Find("Unlit/Texture");
            if (sum == null || black == null) return instead == null ? null : new Material(instead) { name = "DoggoLeveling_" + name, mainTexture = pic, renderQueue = queue };
            if (!blacks.TryGetValue(queue, out var low) || low == null) blacks[queue] = low = new Material(black) { name = "DoggoLeveling_Black", mainTexture = Texture2D.blackTexture, renderQueue = queue, hideFlags = HideFlags.HideAndDontSave };
            var m = new Material(sum) { name = "DoggoLeveling_" + name, mainTexture = pic, color = shaded ? new Color(c.r * 2f, c.g * 2f, c.b * 2f) : c, renderQueue = queue + 1 };
            m.SetShaderPassEnabled("Always", false);           // or it copies the whole screen each time
            m.SetInt("_SrcBlend", 1); m.SetInt("_DstBlend", 1); m.SetInt("_ZWrite", 0); m.SetInt("_Cull", 2);
            under[m] = low;
            var one = new Material(m) { name = m.name + "_near", renderQueue = queue };
            one.SetShaderPassEnabled("Always", false);
            one.SetInt("_DstBlend", 0); one.SetInt("_ZWrite", 1);
            close[m] = one;
            return m;
        }

        // Where no mist reaches, the black layer below is not needed: then a shape is drawn once and not twice
        private static readonly Dictionary<Material, Material> close = new Dictionary<Material, Material>();
        internal static void Layers(Renderer r, Material m, bool near)
        {
            if (r == null || m == null || !under.TryGetValue(m, out var low) || low == null || !close.TryGetValue(m, out var one) || one == null) return;
            if (near) { one.color = m.color; r.sharedMaterials = new[] { one }; }
            else r.sharedMaterials = new[] { low, m };
        }

        private static MaterialPropertyBlock block;
        private static int blocks;
        internal static void Drop(Material m) { if (ReferenceEquals(m, null)) return; under.Remove(m); if (close.TryGetValue(m, out var one)) { close.Remove(m); if (one != null) Object.Destroy(one); } if (m != null) Object.Destroy(m); }

        /// <summary>The colours of the light somewhere: in the deepest corner, from the sky, from the sun or the moon, from lamps.</summary>
        internal sealed class Daylight { internal Color Deep, Sky, Sun, Lamp; }

        /// <summary>How far a line from here gets before it meets one of these boxes.</summary>
        private static float Hit(float[] b, float[] ways, int[] near, int many, Vector3 o, Vector3 d, float far)
        {
            for (int k = 0; k < many; k++)
            {
                int i = near[k] * 10, m = near[k] * 9;
                float px = o.x - b[i], py = o.y - b[i + 1], pz = o.z - b[i + 2], t0 = 0f, t1 = far;
                bool ok = true;
                for (int a = 0; a < 3 && ok; a++)
                {
                    float x = ways[m + a * 3], y = ways[m + a * 3 + 1], z = ways[m + a * 3 + 2], q = x * px + y * py + z * pz, v = x * d.x + y * d.y + z * d.z, h = b[i + 3 + a];
                    if (v < 1e-6f && v > -1e-6f) { ok = q <= h && q >= -h; continue; }
                    float e = (-h - q) / v, f = (h - q) / v;
                    if (e > f) { float w = e; e = f; f = w; }
                    if (e > t0) t0 = e;
                    if (f < t1) t1 = f;
                    ok = t0 <= t1;
                }
                if (ok && t0 > 0.001f) far = t0;
            }
            return far;
        }

        /// <summary>The light on every corner, half as bright as meant: shade where walls are near, the sun from one side, warm light around lamps. body: where the shining triangles begin.
        /// sun: the way to it as this shape sees it. spun: it stands in many places, turned: then the sun comes from all sides. rays 0: at once, without looking for walls. Works on any thread.</summary>
        internal static Color[] Shade(Vector3[] v, Vector3[] n, Vector2[] uv, int[] t, int body, float[] b, Daylight light, Vector3 sun, bool spun, int rays)
        {
            const float far = 7f;
            int boxes = rays > 0 ? b.Length / 10 : 0;
            var ways = new float[boxes * 9];
            var reach = new float[boxes];
            for (int i = 0; i < boxes; i++)
            {
                var q = new Quaternion(b[i * 10 + 6], b[i * 10 + 7], b[i * 10 + 8], b[i * 10 + 9]);
                for (int a = 0; a < 3; a++) { var e = Vector3.zero; e[a] = 1f; e = q * e; ways[i * 9 + a * 3] = e.x; ways[i * 9 + a * 3 + 1] = e.y; ways[i * 9 + a * 3 + 2] = e.z; }
                reach[i] = new Vector3(b[i * 10 + 3], b[i * 10 + 4], b[i * 10 + 5]).magnitude + far;
            }
            var warmth = new List<Vector3>();
            for (int i = body; i < t.Length && warmth.Count < 60; i += 3)      // what glows (tile 11 of the picture) gives light, windows don't
            {
                var w = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3f;
                if ((int)(w.x * 4f) + 4 * (int)((1f - w.y) * 4f) != 11) continue;
                var c = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
                if (!warmth.Exists(l => (l - c).sqrMagnitude < 1.5f)) warmth.Add(c);
            }
            var dir = new Vector3[rays];
            for (int i = 0; i < rays; i++) { float u = (i + 0.5f) / rays, q = Mathf.Sqrt(u), a = i * 2.39996f; dir[i] = new Vector3(q * Mathf.Cos(a), Mathf.Sqrt(1f - u), q * Mathf.Sin(a)); }
            var near = new int[boxes];
            var known = new Dictionary<long, Color>();
            var o = new Color[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = v[i], up = n[i];
                long key = Mathf.RoundToInt(p.x * 10f) + 32768L;      // place and direction in one number: .NET 4.6 knows no tuples
                key = key * 65536L + Mathf.RoundToInt(p.y * 10f) + 32768L;
                key = key * 65536L + Mathf.RoundToInt(p.z * 10f) + 32768L;
                key = key * 5000L + (Mathf.RoundToInt(up.x * 8f) + 8) * 289 + (Mathf.RoundToInt(up.y * 8f) + 8) * 17 + Mathf.RoundToInt(up.z * 8f) + 8;
                if (known.TryGetValue(key, out o[i])) continue;
                var from = p + up * 0.05f;
                int many = 0;
                for (int k = 0; k < boxes; k++) { float dx = b[k * 10] - from.x, dy = b[k * 10 + 1] - from.y, dz = b[k * 10 + 2] - from.z; if (dx * dx + dy * dy + dz * dz < reach[k] * reach[k]) near[many++] = k; }
                float open = rays > 0 ? 0f : 0.55f + 0.32f * up.y - 0.1f * Mathf.Clamp01(1f - p.y / 2f);
                if (rays > 0)
                {
                    Vector3 side = Vector3.Cross(Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right, up).normalized, other = Vector3.Cross(up, side);
                    for (int k = 0; k < rays; k++)
                    {
                        var d = side * dir[k].x + up * dir[k].y + other * dir[k].z;
                        float h = (many == 0 ? far : Hit(b, ways, near, many, from, d, far)) / far;
                        if (d.y < -0.1f && from.y + d.y * 2f < 0f) h *= 0.55f;
                        open += h * (0.62f + 0.38f * d.y);
                    }
                    open /= rays;
                }
                float lit = Vector3.Dot(up, sun), warm = 0f;
                if (spun) lit = 0.32f * Mathf.Sqrt(sun.x * sun.x + sun.z * sun.z) * Mathf.Sqrt(up.x * up.x + up.z * up.z) + sun.y * Mathf.Max(0f, up.y);
                if (lit < 0f || many > 0 && Hit(b, ways, near, many, from, spun ? Vector3.up : sun, far * 3f) < far * 2.9f) lit = 0f;
                foreach (var l in warmth)
                {
                    var d = l - from;
                    float m = d.magnitude;
                    if (m > 8f || m < 0.01f) continue;
                    d /= m;
                    float g = Vector3.Dot(up, d);
                    if (g < -0.2f || many > 0 && Hit(b, ways, near, many, from, d, m) < m - 0.5f) continue;
                    warm += (0.35f + 0.65f * Mathf.Max(0f, g)) / (1f + m * m / 4.4f);
                }
                var c = light.Deep + light.Sky * Mathf.Max(0f, open) + light.Sun * lit + light.Lamp * Mathf.Min(0.95f, warm);
                known[key] = o[i] = new Color(Mathf.Min(1f, 0.5f * c.r), Mathf.Min(1f, 0.5f * c.g), Mathf.Min(1f, 0.5f * c.b));
            }
            return o;
        }

        // The rays take a while, so they run beside the game: a house stands at once with simple light, and gets the better one as soon as it is there.
        private sealed class Job { internal Shape Shape; internal Mesh Mesh; internal Func<Color[]> Work; internal Color[] Done; }
        private static readonly Queue<Job> jobs = new Queue<Job>(), done = new Queue<Job>();
        private static bool working;

        private static void Later(Mesh mesh, Shape shape, Func<Color[]> work)
        {
            lock (jobs)
            {
                jobs.Enqueue(new Job { Mesh = mesh, Shape = shape, Work = work });
                if (working) return;
                working = true;
            }
            System.Threading.Tasks.Task.Run(() =>
            {
                while (true)
                {
                    Job j;
                    lock (jobs) { if (jobs.Count == 0) { working = false; return; } j = jobs.Dequeue(); }
                    try { j.Done = j.Work(); } catch (Exception) { continue; }      // it keeps the simple light
                    lock (jobs) done.Enqueue(j);
                }
            });
        }

        private static void NoJobs() { lock (jobs) { jobs.Clear(); done.Clear(); } }

        /// <summary>One house gets its better light.</summary>
        private static void LightTick()
        {
            Job j = null;
            lock (jobs) if (done.Count > 0) j = done.Dequeue();
            if (j != null && j.Mesh != null && j.Mesh.vertexCount == j.Done.Length) { j.Mesh.colors = j.Done; Tint(j.Shape, j.Done); }
        }

        private static readonly byte[] line = new byte[256];
        /// <summary>One of our pictures, brighter or darker: for the game's own material, which has no colour.</summary>
        private static Texture2D PictureLit(string name, Func<float, float> how)
        {
            var b = Bytes(name);
            if (b == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "DoggoLeveling_" + name, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave, anisoLevel = 4 };
            if (!t.LoadImage(b, false)) return null;
            for (int i = 0; i < 256; i++) line[i] = (byte)(255f * Mathf.Clamp01(how(i / 255f)) + 0.5f);
            var px = t.GetPixels32();
            for (int i = 0; i < px.Length; i++) { var c = px[i]; c.r = line[c.r]; c.g = line[c.g]; c.b = line[c.b]; px[i] = c; }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        /// <summary>One colour of the houses' canvas, for birds and other small things.</summary>
        internal static Material Tinted(Color c)
        {
            var m = Air.Plain("Unlit/Color", null, -1);
            if (m != null) m.color = new Color(c.r * 0.39f, c.g * 0.36f, c.b * 0.27f);
            return m;
        }

        /// <summary>The new floor of the forest: one flat shape over the old one, with roots, moss and leaves in its picture.</summary>
        private static void NewFloor()
        {
            const int side = 60;
            const float big = 48f;
            if (floorMat == null) floorMat = Solid("Floor", floorTex, new Color(0.74f, 0.74f, 0.74f), true, 2000, barkMat);
            var v = new Vector3[side * side * 4];
            var n = new Vector3[v.Length];
            var uv = new Vector2[v.Length];
            var c = new Color[v.Length];
            var t = new int[side * side * 6];
            for (int i = 0, a = 0; i < side * side; i++)
            {
                int q = i * 6;
                t[q] = a; t[q + 1] = a + 1; t[q + 2] = a + 2; t[q + 3] = a; t[q + 4] = a + 2; t[q + 5] = a + 3;
                for (int k = 0; k < 4; k++, a++)
                {
                    int x = i % side + (k > 1 ? 1 : 0), z = i / side + (k == 1 || k == 2 ? 1 : 0);
                    float ny = 0.52f + 0.48f * Mathf.Clamp01(0.6f * Mathf.PerlinNoise(x * 0.43f, z * 0.43f) + 0.4f * Mathf.PerlinNoise(x * 1.1f + 9f, z * 1.1f + 4f));      // soft light and dark places
                    v[a] = new Vector3((x - side / 2) * big, 0f, (z - side / 2) * big);
                    n[a] = Vector3.up;
                    c[a] = new Color(ny * 0.5f, ny * 0.5f, ny * 0.5f);
                    uv[a] = new Vector2(k > 1 ? 5f : 0f, k == 1 || k == 2 ? 5f : 0f);
                }
            }
            FloorPart(new Mesh { name = "DoggoLeveling_Floor", vertices = v, normals = n, uv = uv, colors = c, triangles = t }, floorMat, 0.04f);
            if (Detail.Level > 1) FloorLayer(0.65f, 13.3f, 3f, 0.35f, 0.95f, 0.055f);
            if (Detail.Level >= Detail.Good) FloorLayer(-1.24f, 7.3f, 11f, 0f, 0.7f, 0.065f);
            FloorRoad();
            if (floors.Count > 0) return;                      // only made again
            foreach (var old in Terrain.activeTerrains) if (old != null && old.enabled) { floors.Add(old); old.enabled = false; }      // what you stand on stays, only its look goes
        }

        private static void FloorPart(Mesh m, Material mat, float y)
        {
            m.RecalculateBounds();
            floorMesh.Add(m);
            if (mat == null) return;
            var g = Look("DoggoLeveling_Floor", null, m, mat);
            g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.transform.position = new Vector3(0f, y, 0f);
            floorGo.Add(g);
        }

        private static float Bumps(float x, float z) => Mathf.Clamp01(Mathf.PerlinNoise(x + 200.3f, z + 200.7f) * 1.3f - 0.15f);

        /// <summary>The same picture once more over the floor: turned, in another size, here more and there less, in changing colours. So nothing repeats that you could see.</summary>
        private static void FloorLayer(float turn, float size, float seed, float least, float most, float y)
        {
            const int side = 240;
            const float cell = 8.2f;
            int row = side + 1;
            var v = new Vector3[row * row];
            var uv = new Vector2[v.Length];
            var c = new Color[v.Length];
            var t = new int[side * side * 6];
            float co = Mathf.Cos(turn), si = Mathf.Sin(turn);
            for (int i = 0; i < v.Length; i++)
            {
                float x = (i % row - side / 2) * cell, z = (i / row - side / 2) * cell;
                float a = Mathf.Clamp01((0.6f * Bumps(x / 19f + seed, z / 19f) + 0.4f * Bumps(x / 11f, z / 11f + seed) - 0.5f) * 3f + 0.5f);
                float light = 0.575f * (0.68f + 0.6f * Bumps(x / 47f, z / 47f + seed)), warm = Mathf.Clamp01((Bumps(x / 31f + seed, z / 31f + 7f) - 0.5f) * 2f + 0.5f);
                v[i] = new Vector3(x, 0f, z);
                uv[i] = new Vector2((x * co - z * si) / size, (x * si + z * co) / size);
                c[i] = new Color(light * (0.82f + 0.28f * warm), light * (1.06f - 0.1f * warm), light * (0.8f + 0.02f * warm), Mathf.Lerp(least, most, a));
            }
            for (int i = 0, b = 0; i < side * side; i++, b += 6) { int o = i / side * row + i % side, u = o + row; t[b] = o; t[b + 1] = u; t[b + 2] = u + 1; t[b + 3] = o; t[b + 4] = u + 1; t[b + 5] = o + 1; }
            if (layerMat == null) layerMat = Air.Plain("Sprites/Default", floorTex, 2604);      // right after everything solid, before smoke and glass
            FloorPart(new Mesh { name = "DoggoLeveling_Floor", vertices = v, uv = uv, colors = c, triangles = t }, layerMat, y);
        }

        /// <summary>The round path of the map, where it always was.</summary>
        private static void FloorRoad()
        {
            const float half = 7.5f, tile = 15f;
            int points = road.Length / 2, fine = Detail.Level < 2 ? 2 : Detail.Level > 3 ? 8 : 4, rows = points * fine;
            if (points < 4) return;
            var mid = new Vector3[rows + 1];
            float far = 0f, at = 0f;
            for (int i = 0; i <= rows; i++)                    // a smooth line through the points
            {
                Vector3 P(int k) { int q = (i / fine + k + points) % points * 2; return new Vector3(road[q], 0f, road[q + 1]); }
                Vector3 a = P(-1), b = P(0), c = P(1), d = P(2);
                float w = i % fine / (float)fine;
                mid[i] = (b * 2f + (c - a) * w + (a * 2f - b * 5f + c * 4f - d) * (w * w) + (b * 3f - a - c * 3f + d) * (w * w * w)) * 0.5f;
                if (i > 0) far += Vector3.Distance(mid[i], mid[i - 1]);
            }
            float fit = Mathf.Round(far / tile) / far;
            var v = new Vector3[(rows + 1) * 2];
            var uv = new Vector2[v.Length];
            var col = new Color[v.Length];
            var t = new int[rows * 6];
            for (int i = 0; i <= rows; i++)
            {
                var way = (mid[i < rows ? i + 1 : 1] - mid[i > 0 ? i - 1 : rows - 1]).normalized;
                var side = new Vector3(way.z, 0f, -way.x) * half;
                if (i > 0) at += Vector3.Distance(mid[i], mid[i - 1]);
                int o = i * 2;
                v[o] = mid[i] - side; v[o + 1] = mid[i] + side;
                uv[o] = new Vector2(0f, at * fit); uv[o + 1] = new Vector2(1f, at * fit);
                col[o] = col[o + 1] = new Color(0.5f, 0.5f, 0.5f, 1f);
                if (i < rows) { int b = i * 6; t[b] = o; t[b + 1] = o + 2; t[b + 2] = o + 3; t[b + 3] = o; t[b + 4] = o + 3; t[b + 5] = o + 1; }
            }
            if (roadMat == null) roadMat = Air.Plain("Sprites/Default", roadTex, 2605);
            FloorPart(new Mesh { name = "DoggoLeveling_Path", vertices = v, uv = uv, colors = col, triangles = t }, roadMat, 0.08f);
        }

        private static void NoFloor()
        {
            foreach (var g in floorGo) if (g != null) Object.Destroy(g);
            foreach (var m in floorMesh) if (m != null) Object.Destroy(m);
            floorGo.Clear(); floorMesh.Clear();
        }

        /// <summary>Other graphics: the floor and the far trees are made again.</summary>
        internal static void Again()
        {
            if (up == 0 || barkMat == null) return;
            NoFloor();
            NewFloor();
            foreach (var c in cells) { if (c.Go != null) Object.Destroy(c.Go); if (c.Mesh != null) Object.Destroy(c.Mesh); c.Go = null; c.Mesh = null; c.Shown = false; }      // they come back one square after the other
        }

        // ---- up and down ----

        private static Material MatOf(string path) { var go = GameObject.Find(path); var r = go != null ? go.GetComponent<Renderer>() : null; return r != null ? r.sharedMaterial : null; }

        private static void Better(string path, Texture old, Texture better)      // the game's own material gets the better picture
        {
            var m = MatOf(path);
            if (m == null || old == null || better == null || m.mainTexture != old) return;
            swaps.Add(new Swap { Mat = m, Old = old });
            m.mainTexture = better;
        }

        private static void Wider(string path, float by)
        {
            var go = GameObject.Find(path);
            if (go == null) return;
            var s = go.transform.localScale;
            stretched.Add(new Stretch { T = go.transform, Was = s });
            go.transform.localScale = new Vector3(s.x * by, s.y, s.z * by);
        }

        /// <summary>For a second nobody is sent back: the edge is just being moved.</summary>
        private static void HoldEdge()
        {
            var go = GameObject.Find("ReloadLevel");
            var s = go != null ? go.GetComponent<LoadCurrentScene>() : null;
            if (s != null && fRespawning != null && !Safe.Get(s, fRespawning, false)) { Safe.Set(s, fRespawning, true); held = s; }
            busyUntil = Time.time + 1.2f;
        }

        private static void FreeEdge() { if (held != null) Safe.Set(held, fRespawning, false); held = null; busyUntil = 0f; }

        private static float Flat(Vector3 a, float x, float z) => new Vector2(a.x - x, a.z - z).magnitude;
        private static bool Outside(Vector3 p) => new Vector2(p.x, p.z).magnitude > 430f;

        /// <summary>One of the places at most so far from here.</summary>
        private static int PlaceAround(Vector3 p, float most)
        {
            int best = 0;
            float near = 1e9f;
            for (int k = 0; k < 160; k++)
            {
                int w = UnityEngine.Random.Range(0, walk.Length / 2);
                float d = Flat(p, walk[w * 2], walk[w * 2 + 1]);
                if (d > 40f && d < most) return w;
                if (d < near) { near = d; best = w; }
            }
            return best;
        }

        /// <summary>The place outside the old part that is furthest from all the guides so far: so they cover the whole map.</summary>
        private static int FarPlace(int have)
        {
            int best = 0;
            float most = -1f;
            for (int w = 0; w < walk.Length / 2; w++)
            {
                var p = Walk(w);
                if (!Outside(p)) continue;
                float near = 1e9f;
                for (int i = 0; i < have; i++) near = Mathf.Min(near, Flat(guides[i].Home, p.x, p.z));
                if (have == 0) near = UnityEngine.Random.value;
                if (near > most) { most = near; best = w; }
            }
            return best;
        }

        private static Vector3 Walk(int w) => new Vector3(walk[w * 2], 0f, walk[w * 2 + 1]);

        private static void TitansFar(PlayerManager pm)        // the host's titans begin at these places and walk towards them
        {
            var now = oldFollow ?? pm.pathFollower;
            if (now == null || now.Length == 0 || now.Length > 40) return;
            oldFollow = now;
            var all = new Transform[now.Length + Guides];
            Array.Copy(now, all, now.Length);
            for (int i = 0; i < Guides; i++)
            {
                if (guides.Count <= i) { var home = Walk(FarPlace(i)); guides.Add(new Guide { Home = home, At = home, Goal = PlaceAround(home, 190f) }); }
                var g = guides[i];
                if (g.T == null) { g.T = new GameObject("DoggoLeveling_Path").transform; g.T.position = g.At; }
                all[now.Length + i] = g.T;
            }
            pm.pathFollower = all;
        }

        private static int Build(bool whole)                             // 1 done, 0 not yet, -1 it can't be done
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null || pm.loadCurrentScene == null) return 0;
            if (!readTried) Read();
            if (trunk == null || refillShape == null) { if (why == "") why = "The forest is missing from the mod"; return -1; }
            if (barkTex == null) barkTex = Picture("forest_bark.jpg");
            if (dimTex == null) dimTex = PictureLit("forest_bark.jpg", x => x * 0.46f);      // the light on the game's own trunks is that weak; new ones have none
            if (leafTex == null) { leafTex = Picture("forest_leaves.png"); if (leafTex != null) leafTex.mipMapBias = -0.7f; }
            if (houseTex == null) houseTex = Picture("forest_atlas.jpg");
            if (floorTex == null) { floorTex = Picture("forest_ground.jpg"); if (floorTex != null) floorTex.anisoLevel = 9; }
            if (roadTex == null) roadTex = Picture("forest_path.png");
            if (barkTex == null || dimTex == null || leafTex == null || houseTex == null || floorTex == null || roadTex == null) { why = "The pictures of the forest are missing from the mod"; return -1; }
            int trees = 0;
            for (int i = 0; i < Types.Length; i++)
            {
                var b = GameObject.Find($"CentreGround/{Types[i]}/{Types[i]}/Bark");
                var c = b != null ? b.GetComponent<MeshCollider>() : null;
                var l = GameObject.Find($"CentreGround/{Types[i]}/{Types[i]}/Leaves");
                var f = l != null && i < 7 ? l.GetComponent<MeshFilter>() : null;      // the last kind has no leaves
                if (c != null && c.sharedMesh != null) { bark[i] = b; barkMesh[i] = c.sharedMesh; trees++; }
                var lr = l != null ? l.GetComponent<Renderer>() : null;
                if (f != null && f.sharedMesh != null && lr != null && !lr.isPartOfStaticBatch) { leafMesh[i] = f.sharedMesh; if (leafMat == null) leafMat = lr.sharedMaterial; }
            }
            barkMat = MatOf("MiddleGround/MiddleGroundTrees/MiddleGroundTrunks");
            if (trees < Types.Length || barkMat == null) { why = "The trees of this map were not found: another version of the game?"; return -1; }
            var oldBark = barkMat.mainTexture;
            var oldLeaf = leafMat != null ? leafMat.mainTexture : null;
            Better("CentreGround/ThickTree1/ThickTree1/Bark", oldBark, barkTex);
            Better("MiddleGround/MiddleGroundTrees/MiddleGroundTrunks", oldBark, barkTex);
            Better("CentreGround/ThickTree1/ThickTree1/Leaves", oldLeaf, leafTex);
            Better("CentreGround/SmallTrees/SmallTrees/SmallTreesLeaves", oldLeaf, leafTex);
            Better("OuterGround/OuterGroundTrees/OuterGroundLeaves", oldLeaf, leafTex);
            Better("MiddleGround/MiddleGroundTrees/MiddleGroundLeaves", oldLeaf, leafTex);
            trunkMat = new Material(barkMat) { name = "DoggoLeveling_Trunks", mainTexture = dimTex };
            houseMat = Solid("House", houseTex, new Color(1f, 0.96f, 0.88f), true, 2000, barkMat);
            lampMat = Solid("Lamps", houseTex, LampDay, false, 3700, barkMat);      // after the dark of the night: lamps and windows shine
            NewFloor();
            Detail.Pictures();
            Air.InForest = true;
            up = 1;
            why = "";
            if (!whole) return 1;
            // the edge, the floor that titans stamp on, the roof of leaves
            HoldEdge();
            Wider("ReloadLevel", 2.7f);
            Wider("FloorCollider", 3.2f);
            Wider("FootstepTrigger", 3.2f);
            Wider("OuterGround", 1.55f);
            Wider("TreeRoof/LeavesBottom", 1.35f);
            Wider("TreeRoof/LeavesTop", 1.35f);
            grove = GameObject.Find("CentreGround/SmallTrees/SmallTrees");
            refill = GameObject.Find("Refills/Box-Refill");
            var old = GameObject.Find("WoodCabin");
            foreach (var t in things) { t.State = t.Boxes = 0; t.Go = null; }
            up = 2;
            var lodge = things.Count > 0 && things[0].Kind == Kind.House ? things[0] : null;      // at once, or you would fall through where the cabin was
            for (int i = 0; lodge != null && lodge.State < 2 && i < 200; i++) Make(lodge);
            if (lodge != null && lodge.State == 2 && old != null) { cabin = old; old.SetActive(false); Hang(); }
            if (refill != null)                                // the old station still works; the new one shows where it is
            {
                var r = refill.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
                foreach (Transform k in refill.transform) if (k.gameObject.activeSelf) { refillLooks.Add(k.gameObject); k.gameObject.SetActive(false); }
            }
            if (!PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient) TitansFar(pm);
            why = "";
            Plugin.Show("Better Titan Forest: the forest goes on behind the old edge");
            return 1;
        }

        private static readonly List<(Transform T, Vector3 At, Quaternion Turn)> boards = new List<(Transform, Vector3, Quaternion)>();
        /// <summary>Alone, the kills of the regiments and the mirror where you change how you look hung on walls of the cabin. In the lodge: on the two bare walls of the room behind the hall,
        /// beside its door. Each is moved as a whole, with its buttons, its mirror and the place where it opens.</summary>
        private static void Hang()
        {
            boards.Clear();
            To("Regiments", new Vector3(-32.419f, 0f, -0.204f), 48f, new Vector3(-32.70f, 0f, WallBehind));
            To("Cutomizer", new Vector3(-29.107f, 0f, 1.629f), -42f, new Vector3(-25.30f, 0f, WallBehind));
            void To(string name, Vector3 middle, float turn, Vector3 to)
            {
                var g = GameObject.Find(name);
                if (g == null) return;
                var t = g.transform; var q = Quaternion.Euler(0f, turn, 0f);
                boards.Add((t, t.position, t.rotation));
                var at = to + q * (t.position - middle); at.y = t.position.y;
                t.SetPositionAndRotation(at, q * t.rotation);
            }
        }
        private const float WallBehind = -7.66f;               // the boards lie just in front of the logs

        internal static void Clear()                           // another level was loaded
        {
            if (up > 0 || swaps.Count > 0) Down(false);
            Air.Clear();
            tried = 0; nextTry = Time.unscaledTime + 1f; why = "";
        }

        /// <summary>The game's own pictures, colours and ground again.</summary>
        private static void UndoLook()
        {
            foreach (var s in swaps) if (s.Mat != null && s.Old != null) s.Mat.mainTexture = s.Old;
            swaps.Clear();
            foreach (var f in floors) if (f != null) f.enabled = true;
            floors.Clear();
            NoFloor();
        }

        private static void Down(bool sameLevel)
        {
            UndoLook();
            if (layerMat != null) Object.Destroy(layerMat);
            if (roadMat != null) Object.Destroy(roadMat);
            NoJobs();
            Drop(floorMat); Drop(lampMat); Drop(trunkMat);
            floorMat = lampMat = trunkMat = layerMat = roadMat = null;
            if (Sky.Place == 1 || !sameLevel) Sky.Place = 0;
            Air.InForest = false;
            if (sameLevel && up == 2)
            {
                foreach (var s in stretched) if (s.T != null) s.T.localScale = s.Was;      // whoever stands outside is sent back by the game itself
                if (cabin != null) cabin.SetActive(true);
                foreach (var b in boards) if (b.T != null) b.T.SetPositionAndRotation(b.At, b.Turn);
                CountBack();
                foreach (var g in refillLooks) if (g != null) g.SetActive(true);
                var r = refill != null ? refill.GetComponent<Renderer>() : null;
                if (r != null) r.enabled = true;
                if (PlayerManager.instance != null && oldFollow != null) PlayerManager.instance.pathFollower = oldFollow;
            }
            stretched.Clear(); refillLooks.Clear(); boards.Clear();
            FreeEdge();
            TreesBack();
            foreach (var t in things) Lose(t);
            foreach (var c in cells) { if (c.Go != null) Object.Destroy(c.Go); if (c.Mesh != null) Object.Destroy(c.Mesh); c.Go = null; c.Mesh = null; c.Shown = false; }
            if (shapes != null) foreach (var s in shapes) { if (s != null && s.Mesh != null) Object.Destroy(s.Mesh); if (s != null && s.Lamps != null) Object.Destroy(s.Lamps); if (s != null && s.Small != null) Object.Destroy(s.Small); if (s != null) { s.Mesh = s.Lamps = s.Small = null; s.From = null; } }
            guides.Clear();                                    // titans that still walk towards them keep them: they stay where they are until the level ends
            for (int i = 0; i < 8; i++) { bark[i] = null; barkMesh[i] = leafMesh[i] = null; }
            Drop(houseMat);
            houseMat = barkMat = leafMat = null;
            grove = refill = cabin = null;
            oldFollow = null;
            counter = null; counter1 = null; nextCount = 0f;
            up = 0;
        }

        // ---- one thing after the other, the nearest first ----

        private static void Lose(Thing t)
        {
            if (t.Go != null) Object.Destroy(t.Go);
            t.Go = null; t.State = t.Boxes = 0; t.Skins = null; t.Few = null; t.Hid = t.One = t.Bare = false;
            if (t.Kind != Kind.House || shapes == null) return;
            var s = shapes[t.What];                            // nobody else uses it
            if (s.Mesh != null) Object.Destroy(s.Mesh);
            if (s.Lamps != null) Object.Destroy(s.Lamps);
            if (s.Small != null) Object.Destroy(s.Small);
            s.Small = null; s.From = null; t.Few = null;
            s.Mesh = s.Lamps = null; s.Box = null;
        }

        internal static GameObject Look(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;      // the shade is in their colours: real shadows would only cost time
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            if (!ReferenceEquals(mat, null) && under.TryGetValue(mat, out var low) && low != null)
            {
                r.sharedMaterials = new[] { low, mat };
                block ??= new MaterialPropertyBlock();
                block.SetFloat("_Cutoff", 0.1f + 0.00001f * (blocks++ % 40000));      // each a little different, or small ones are put together in one go and the two no longer lie exactly on each other
                r.SetPropertyBlock(block);
            }
            else r.sharedMaterial = mat;
            return go;
        }

        private static readonly Color LampDay = new Color(1.8f, 1.7f, 1.5f), LampNight = new Color(2.6f, 2.2f, 1.55f);
        private static float Signed(byte b) => (b > 127 ? b - 256 : b) / 127f;

        private static Mesh MeshOf(Shape s)
        {
            if (s.Mesh != null) return s.Mesh;
            var raw = Inflater.All(s.Packed, s.Raw);
            var v = new Vector3[s.Vn];
            var normals = new Vector3[s.Vn];
            var uv = new Vector2[s.Vn];
            var t = new int[s.Tn];
            int p = 0;
            for (int c = 0; c < 6; c++)                        // x of all corners, then y..: each is the step from the one before, first the low bytes, then the high ones
            {
                int many = c < 5 ? s.Vn : s.Tn, at = 0;
                for (int i = 0; i < many; i++)
                {
                    at = (at + (raw[p + i] | raw[p + many + i] << 8)) & 65535;
                    if (c < 3) v[i][c] = (at > 32767 ? at - 65536 : at) * s.Step;
                    else if (c < 5) uv[i][c - 3] = at / 65535f;
                    else t[i] = at;
                }
                p += many * 2;
            }
            for (int i = 0; i < s.Vn; i++) normals[i] = new Vector3(Signed(raw[p + i]), Signed(raw[p + s.Vn + i]), Signed(raw[p + s.Vn * 2 + i]));
            p += s.Vn * 3;
            s.Box = new float[s.Bn * 10];
            Buffer.BlockCopy(raw, p, s.Box, 0, s.Bn * 40);
            var m = new Mesh { name = "DoggoLeveling_" + s.Name, vertices = v, normals = normals, uv = uv };
            int body = s.Tn - s.Glow;
            var solidPart = new int[body - s.Tiny];
            Array.Copy(t, solidPart, body - s.Tiny);
            m.triangles = solidPart;
            m.RecalculateBounds();
            if (s.Known)                                       // how bright a corner is was put into its normal: from 0.04 to 0.92
            {
                var c = new Color[s.Vn];
                for (int i = 0; i < s.Vn; i++) { float light = 0.5f * (0.48f + 0.44f * normals[i].y); c[i] = new Color(light, light, light); }
                m.colors = c;
            }
            else if (!s.Leaves)
            {
                var box = s.Box;
                float turn = s.Yaw * Mathf.Deg2Rad, co = Mathf.Cos(turn), si = Mathf.Sin(turn);
                var sun = new Vector3(Camp.SunWay.x * co - Camp.SunWay.z * si, Camp.SunWay.y, Camp.SunWay.x * si + Camp.SunWay.z * co);      // as this shape sees it
                bool spun = s.Stand > 1;
                int rays = new[] { 8, 10, 14, 20, 28, 40 }[Mathf.Clamp(Detail.Level, 0, 5)];
                m.colors = Shade(v, normals, uv, t, body, box, Camp.Light, sun, spun, 0);
                Later(m, s, () => Shade(v, normals, uv, t, body, box, Camp.Light, sun, spun, rays));
            }
            Few(s, v, normals, uv, t, body, m);
            if (s.Glow > 0)                                    // its lamps and windows are a shape of their own
            {
                var lv = new Vector3[s.Glow]; var ln = new Vector3[s.Glow]; var lu = new Vector2[s.Glow]; var lt = new int[s.Glow];
                for (int i = 0; i < s.Glow; i++) { int o = t[body + i]; lv[i] = v[o]; ln[i] = normals[o]; lu[i] = uv[o]; lt[i] = i; }
                s.Lamps = new Mesh { name = "DoggoLeveling_Lamps", vertices = lv, normals = ln, uv = lu, triangles = lt };
                s.Lamps.RecalculateBounds();
            }
            return s.Mesh = m;
        }

        /// <summary>Beds, books and mugs are a shape of their own: they are only drawn when you are near.</summary>
        private static void Few(Shape s, Vector3[] v, Vector3[] n, Vector2[] uv, int[] t, int body, Mesh whole)
        {
            if (s.Tiny <= 0) return;
            var at = new int[s.Vn]; var from = new List<int>(); var q = new int[s.Tiny];
            for (int i = 0; i < s.Tiny; i++) { int o = t[body - s.Tiny + i]; if (at[o] == 0) { from.Add(o); at[o] = from.Count; } q[i] = at[o] - 1; }
            var sv = new Vector3[from.Count]; var sn = new Vector3[from.Count]; var su = new Vector2[from.Count];
            for (int i = 0; i < sv.Length; i++) { sv[i] = v[from[i]]; sn[i] = n[from[i]]; su[i] = uv[from[i]]; }
            s.From = from.ToArray();
            s.Small = new Mesh { name = "DoggoLeveling_Small", vertices = sv, normals = sn, uv = su, triangles = q };
            s.Small.RecalculateBounds();
            Tint(s, whole.colors);
            s.Low = 1e9f; s.High = -1e9f; s.Wide = 0f;
            foreach (var p in sv) { s.Low = Mathf.Min(s.Low, p.y); s.High = Mathf.Max(s.High, p.y); s.Wide = Mathf.Max(s.Wide, p.x * p.x + p.z * p.z); }
            s.Wide = Mathf.Sqrt(s.Wide);
        }
        private static void Tint(Shape s, Color[] all)
        {
            if (s == null || s.Small == null || s.From == null || all == null || all.Length < s.Vn) return;
            var c = new Color[s.From.Length];
            for (int i = 0; i < c.Length; i++) c[i] = all[s.From[i]];
            s.Small.colors = c;
        }
        private static readonly float[] FewFar = { 10f, 16f, 24f, 34f, 45f, 60f };
        private static void FewSee(Thing t, float d, Vector3 me, Shape s)
        {
            if (t.Few == null || s == null) return;
            float by = Mathf.Max(0f, d - s.Wide), up = me.y - t.At.y, dy = up > s.High ? up - s.High : up < s.Low ? s.Low - up : 0f, most = FewFar[Mathf.Clamp(Detail.Level, 0, 5)] + (t.Bare ? 0f : 4f);
            bool bare = by * by + dy * dy > most * most;
            if (bare == t.Bare) return;
            t.Bare = bare;
            t.Few.SetActive(!bare);
        }

        private static void Make(Thing t)
        {
            var turn = Quaternion.Euler(0f, t.Yaw, 0f);
            if (t.Kind == Kind.Tree)
            {
                t.State = 2;
                if (t.Felled || bark[t.What] == null) return;
                t.Go = Object.Instantiate(bark[t.What], t.At, turn);      // its copy brings what you bump into and hook on to
                t.Go.name = "DoggoLeveling_Tree";
                var r = t.Go.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
                Look("trunk", t.Go.transform, barkMesh[t.What], trunkMat);
                if (leafMesh[t.What] != null) Look("leaves", t.Go.transform, leafMesh[t.What], leafMat);
                return;
            }
            if (t.Kind == Kind.Grove)
            {
                t.State = 2;
                if (grove != null) t.Go = Object.Instantiate(grove, t.At, turn);
                return;
            }
            if (t.Kind == Kind.Refill)
            {
                t.State = 2;
                t.Go = Look("DoggoLeveling_Refill", null, MeshOf(refillShape), houseMat);
                if (refillShape.Lamps != null) Look("lamps", t.Go.transform, refillShape.Lamps, lampMat);
                t.Go.transform.position = t.At;
                if (refill != null)
                {
                    var o = Object.Instantiate(refill, t.At + Vector3.up * 0.8f, refill.transform.rotation);
                    var r = o.GetComponent<Renderer>();
                    if (r != null) r.enabled = false;
                    foreach (Transform k in o.transform) k.gameObject.SetActive(false);
                    o.transform.localScale = Vector3.one * 16f;
                    o.transform.SetParent(t.Go.transform, true);
                }
                t.Go.transform.rotation = turn;
                Sky.Lamps(t.Go.transform, refillShape.Lamps);
                return;
            }
            MakeHouse(t, shapes[t.What]);
        }

        private static void MakeHouse(Thing t, Shape s)
        {
            if (t.State == 0)
            {
                var turn = Quaternion.Euler(0f, t.Yaw, 0f);
                t.Go = Look("DoggoLeveling_House", null, MeshOf(s), houseMat);
                if (up > 0) Layers(t.Go.GetComponent<Renderer>(), houseMat, true);      // the mist of the forest is nearly black: one layer is enough
                if (s.Lamps != null) Look("lamps", t.Go.transform, s.Lamps, lampMat);
                t.Few = s.Small != null ? Look("small", t.Go.transform, s.Small, houseMat) : null; t.Bare = false;
                if (t.Few != null) Layers(t.Few.GetComponent<Renderer>(), houseMat, true);
                t.Go.transform.SetPositionAndRotation(t.At, turn);
                Sky.Lamps(t.Go.transform, s.Lamps);
                t.State = 1;
                return;
            }
            for (int k = 0; k < 20 && t.Boxes * 10 < s.Box.Length && t.Go != null; k++, t.Boxes++)
            {
                int b = t.Boxes * 10;
                var c = new GameObject("wall");
                c.transform.SetParent(t.Go.transform, false);
                c.transform.localPosition = new Vector3(s.Box[b], s.Box[b + 1], s.Box[b + 2]);
                c.transform.localRotation = new Quaternion(s.Box[b + 6], s.Box[b + 7], s.Box[b + 8], s.Box[b + 9]);
                c.AddComponent<BoxCollider>().size = new Vector3(s.Box[b + 3] * 2f, s.Box[b + 4] * 2f, s.Box[b + 5] * 2f);
            }
            if (t.Boxes * 10 >= s.Box.Length || t.Go == null) t.State = 2;
        }

        /// <summary>The trunks of one square of the forest, as plain as from far away, in one shape.</summary>
        private static void FarTrunks(Cell c)
        {
            int sides = new[] { 5, 6, 8, 8, 12, 18 }[Detail.Level];
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            var mid = new Vector3((c.X + 0.5f) * CellSize, 0f, (c.Z + 0.5f) * CellSize);
            foreach (var e in things)
            {
                if (e.Cell != c || e.Felled) continue;
                var q = Quaternion.Euler(0f, e.Yaw, 0f);
                for (int h = 0; h < Highs; h++)
                    for (int k = 0; k <= sides; k++)
                    {
                        int p = (e.What * Highs + h) * 4, o = v.Count;
                        float w = k * 2f * Mathf.PI / sides;
                        var side = q * new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w));
                        v.Add(e.At + q * new Vector3(trunk[p + 1], trunk[p], trunk[p + 2]) + side * trunk[p + 3] - mid);
                        n.Add(side);
                        uv.Add(new Vector2(k * 2f / sides, trunk[p] / 14f));
                        if (h < Highs - 1 && k < sides) { int u = o + sides + 1; t.Add(o); t.Add(u); t.Add(u + 1); t.Add(o); t.Add(u + 1); t.Add(o + 1); }
                    }
            }
            c.Mesh = new Mesh { name = "DoggoLeveling_Far" };
            c.Mesh.SetVertices(v); c.Mesh.SetNormals(n); c.Mesh.SetUVs(0, uv); c.Mesh.SetTriangles(t, 0);
            c.Mesh.RecalculateBounds();
            c.Go = Look("DoggoLeveling_Far", null, c.Mesh, trunkMat);
            c.Go.transform.position = mid;
            c.Shown = true;
        }

        // The whole map is built as soon as it comes up, the nearest first, and all of it stays. What is certainly inside the mist is only not drawn.
        private const double Budget = 6;                       // milliseconds of each picture, until everything is there
        private static readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();

        /// <summary>From here on there is only mist, also at the edge of what you see: it counts straight ahead, not around you.</summary>
        private static float MistEnd => RenderSettings.fog && RenderSettings.fogMode == FogMode.Linear ? RenderSettings.fogEndDistance * 1.6f + 60f : 1e9f;

        /// <summary>Near things reach hardly into the mist: drawn once and not twice.</summary>
        private static void Near(Thing t, float d)
        {
            if (t.Go == null || t.State != 2 || t.Kind != Kind.House) return;
            bool one = d < (t.One ? 48f : 40f);
            if (one == t.One) return;
            t.One = one;
            Layers(t.Go.GetComponent<Renderer>(), houseMat, one);
        }

        private static void Hide(Thing t, bool hide)
        {
            if (t.Go == null || t.State != 2 || t.Hid == hide) return;
            if (t.Skins == null) t.Skins = Array.FindAll(t.Go.GetComponentsInChildren<Renderer>(true), r => r.enabled);
            foreach (var r in t.Skins) if (r != null) r.enabled = !hide;
            t.Hid = hide;
        }

        private static void Stream(Vector3 me)
        {
            int level = Detail.Level, left = 0;
            float plain = level == 0 ? 320f : level == 1 ? 450f : 1e9f, mist = MistEnd;      // for a slow PC the trees far away are plainer
            watch.Restart();
            foreach (var c in cells)
            {
                c.Here = 0;
                c.Far = Flat(me, (c.X + 0.5f) * CellSize, (c.Z + 0.5f) * CellSize) > plain + (c.Far ? -20f : 20f);
            }
            foreach (var t in things)
            {
                if (t.Kind == Kind.Grove && level == 0) { if (t.State == 2) Lose(t); continue; }
                if (t.State != 2) { left++; continue; }
                if (t.Cell != null && (t.Go != null || t.Felled)) t.Cell.Here++;
                Hide(t, t.Cell != null && t.Cell.Far && t.Cell.Shown || Flat(me, t.At.x, t.At.z) > mist);
                if (t.Few != null) FewSee(t, Flat(me, t.At.x, t.At.z), me, shapes[t.What]);
            }
            while (left > 0 && watch.Elapsed.TotalMilliseconds < Budget)
            {
                Thing best = null;
                float near = 1e9f;
                foreach (var t in things)
                {
                    if (t.State == 2 || t.Kind == Kind.Grove && level == 0) continue;
                    float d = Flat(me, t.At.x, t.At.z);
                    if (d < near) { near = d; best = t; }
                }
                if (best == null) break;
                Make(best);
                if (best.State == 2) left--;
            }
            bool made = false;
            foreach (var c in cells)
            {
                bool want = c.Here < c.Trees || c.Far;
                if (want && c.Go == null && !made) { FarTrunks(c); made = true; }
                if (c.Go != null && want != c.Shown) { c.Shown = want; c.Go.SetActive(want); }
            }
        }

        // ---- trees that the lumberjack cuts down. Everybody has the same ones, with the same numbers ----

        internal static bool TreeIs(int i) => up == 2 && i >= 0 && i < things.Count && things[i].Kind == Kind.Tree;
        internal static bool TreeStands(int i) => TreeIs(i) && !things[i].Felled;
        internal static float TreeYaw(int i) => things[i].Yaw;

        /// <summary>The middle of its trunk at the ground, how thick it is there and how high it is.</summary>
        internal static Vector3 Tree(int i, out float thick, out float high)
        {
            int p = things[i].What * Highs * 4;
            thick = trunk[p + 7];
            high = trunk[p + (Highs - 1) * 4];
            return things[i].At + Quaternion.Euler(0f, things[i].Yaw, 0f) * new Vector3(trunk[p + 1], 0f, trunk[p + 2]);
        }

        internal static Vector3 Tree(int i) => Tree(i, out _, out _);

        /// <summary>The closest one that stands, at least and at most so far from here. -1 = there is none.</summary>
        internal static int TreeNear(Vector3 p, float least, float most)
        {
            int best = -1;
            if (up != 2) return -1;
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i].Kind != Kind.Tree || things[i].Felled) continue;
                float d = Flat(p, things[i].At.x, things[i].At.z);
                if (d >= least && d < most) { most = d; best = i; }
            }
            return best;
        }

        /// <summary>Any one that stands within this distance.</summary>
        internal static int TreeAny(Vector3 p, float most)
        {
            int n = 0, pick = -1;
            if (up != 2) return -1;
            for (int i = 0; i < things.Count; i++)
                if (things[i].Kind == Kind.Tree && !things[i].Felled && Flat(p, things[i].At.x, things[i].At.z) < most && UnityEngine.Random.Range(0, ++n) == 0) pick = i;
            return pick;
        }

        /// <summary>It is gone, or it stands again.</summary>
        internal static void TreeFell(int i, bool felled)
        {
            if (!TreeIs(i) || things[i].Felled == felled) return;
            var t = things[i];
            var foot = Tree(i);
            Lose(t);
            t.Felled = felled;
            int k = -1;
            for (int c = 0; c + 3 < circles.Length; c += 4)
            {
                float d = Flat(foot, circles[c], circles[c + 1]);
                if (d < 6f && (k < 0 || d < Flat(foot, circles[k], circles[k + 1]))) k = c;
            }
            if (k >= 0) circles[k + 3] = felled ? -1000f : 95f;      // nobody has to walk around it any more
            var o = t.Cell;
            if (o == null) return;
            if (o.Go != null) Object.Destroy(o.Go);
            if (o.Mesh != null) Object.Destroy(o.Mesh);
            o.Go = null; o.Mesh = null; o.Shown = false;
        }

        internal static void TreesBack() { for (int i = 0; i < things.Count; i++) if (things[i].Kind == Kind.Tree && things[i].Felled) TreeFell(i, false); }
        internal static void TreesFelled(List<int> into, int most) { for (int i = 0; i < things.Count && up == 2; i++) if (things[i].Kind == Kind.Tree && things[i].Felled && into.Count < most) into.Add(i); }

        /// <summary>The look of this tree on its own, turning around the middle of its trunk at the ground.</summary>
        internal static GameObject TreeLook(int i)
        {
            if (!TreeIs(i)) return null;
            int w = things[i].What, p = w * Highs * 4;
            var g = new GameObject("DoggoLeveling_Felled");
            var off = new Vector3(-trunk[p + 1], 0f, -trunk[p + 2]);
            if (barkMesh[w] != null) Look("trunk", g.transform, barkMesh[w], trunkMat).transform.localPosition = off;
            if (leafMesh[w] != null) Look("leaves", g.transform, leafMesh[w], leafMat).transform.localPosition = off;
            g.transform.SetPositionAndRotation(Tree(i), Quaternion.Euler(0f, things[i].Yaw, 0f));
            return g;
        }

        /// <summary>It leans to that side by so many degrees. Its foot stays where it is.</summary>
        internal static void TreeLean(int i, float side, float deg)
        {
            if (!TreeIs(i) || things[i].Go == null) return;
            var tilt = Quaternion.Euler(0f, side, 0f) * Quaternion.Euler(deg, 0f, 0f) * Quaternion.Euler(0f, -side, 0f);
            var foot = Tree(i);
            things[i].Go.transform.SetPositionAndRotation(foot + tilt * (things[i].At - foot), tilt * Quaternion.Euler(0f, things[i].Yaw, 0f));
        }

        /// <summary>All the trees around here shake. 0 = they stand still again.</summary>
        internal static void ShakeTrees(Vector3 p, float much)
        {
            float t = Time.time % 1000f;
            for (int i = 0; i < things.Count && up == 2; i++)
                if (things[i].Kind == Kind.Tree && things[i].Go != null && Flat(p, things[i].At.x, things[i].At.z) < 330f) TreeLean(i, i * 77 % 360 + t * 40f, much * Mathf.Sin(t * 21f + i));
        }

        /// <summary>The giant's house: the middle of its floor, and where its door looks.</summary>
        internal static bool Giant(out Vector3 at, out float yaw)
        {
            at = Vector3.zero; yaw = 0f;
            if (up != 2) return false;
            foreach (var t in things) if (t.Kind == Kind.House && shapes[t.What] == giantShape) { at = t.At; yaw = t.Yaw; return true; }
            return false;
        }

        // ---- titans ----

        /// <summary>The new trunks and houses are not on the map that titans find their way with: they are led around them here. A list: x, z, how wide, how high.</summary>
        private static float[] midOf, mid;
        private static int Root(int[] up, int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }

        /// <summary>In the camp many circles stand so close that nobody passes between them: a house with its porch and corner posts. Each alone would send
        /// a walker its own way around, and between two he would go back and forth for ever. All that hang together have one middle: x, z for each circle.</summary>
        private static float[] Middles(float[] c)
        {
            if (c == midOf) return mid;
            int n = c.Length / 4;
            int[] up = new int[n];
            float[] sum = new float[n * 3], m = new float[n * 2];
            for (int i = 0; i < n; i++) up[i] = i;
            for (int i = 0; i < n; i++)
                for (int k = 0; k < i; k++)
                {
                    float dx = c[i * 4] - c[k * 4], dz = c[i * 4 + 1] - c[k * 4 + 1], r = c[i * 4 + 2] + c[k * 4 + 2] + 6.6f;
                    if (dx * dx + dz * dz < r * r) up[Root(up, i)] = Root(up, k);
                }
            for (int i = 0; i < n; i++) { int s = Root(up, i) * 3; float w = c[i * 4 + 2] * c[i * 4 + 2]; sum[s] += c[i * 4] * w; sum[s + 1] += c[i * 4 + 1] * w; sum[s + 2] += w; }
            for (int i = 0; i < n; i++) { int s = Root(up, i) * 3; m[i * 2] = sum[s] / sum[s + 2]; m[i * 2 + 1] = sum[s + 1] / sum[s + 2]; }
            midOf = c; mid = m;
            return m;
        }

        // The way around all of it, for titans that stand against something: a map of 40 by 40 squares of 4 metres around that one, made from the same list of what is solid,
        // and the cheapest way over it. Out of a corner between two houses it leads back first, which turning to the shorter side never does. The same as route of the Quest version.
        private const int RouteN = 40;
        private static readonly byte[] routeCost = new byte[RouteN * RouteN];
        private static readonly ushort[] routeFar = new ushort[RouteN * RouteN];
        private static readonly short[] routeFrom = new short[RouteN * RouteN];
        private static readonly bool[] routeWaits = new bool[RouteN * RouteN];
        private static readonly Queue<int> routeNext = new Queue<int>();
        private sealed class Lane { internal Vector3 To; internal float Until; }
        private static readonly Dictionary<int, Lane> lanes = new Dictionary<int, Lane>();
        private static int routesNow, routesAt;

        internal static Vector3 Route(float[] c, Vector3 p, Vector3 goal, float wide)
        {
            const int n = RouteN;
            float x0 = Mathf.Floor(p.x / 4f) * 4f - n * 2f, z0 = Mathf.Floor(p.z / 4f) * 4f - n * 2f;
            for (int i = 0; i < n * n; i++) { routeCost[i] = 1; routeFar[i] = 65535; routeFrom[i] = -1; routeWaits[i] = false; }
            for (int i = 0; i + 3 < c.Length; i += 4)
            {
                float r = c[i + 2] + wide;
                if (p.y > c[i + 3] || c[i] + r < x0 || c[i + 1] + r < z0 || c[i] - r > x0 + n * 4 || c[i + 1] - r > z0 + n * 4) continue;
                for (int zz = Mathf.Max(0, (int)((c[i + 1] - r - z0) / 4f) - 1); zz < n && z0 + zz * 4 < c[i + 1] + r + 2f; zz++)
                    for (int xx = Mathf.Max(0, (int)((c[i] - r - x0) / 4f) - 1); xx < n && x0 + xx * 4 < c[i] + r + 2f; xx++)
                    {
                        float d = new Vector2(x0 + xx * 4 + 2 - c[i], z0 + zz * 4 + 2 - c[i + 1]).magnitude - r;
                        byte v = (byte)(d < -0.5f ? 40 : d < 1.5f ? 4 : 1);
                        if (v > routeCost[zz * n + xx]) routeCost[zz * n + xx] = v;
                    }
            }
            int start = n / 2 * n + n / 2, best = start;
            float least = 1e9f;
            routeFar[start] = 0;
            routeNext.Clear();
            routeNext.Enqueue(start);
            while (routeNext.Count > 0)
            {
                int o = routeNext.Dequeue(), cx = o % n, cz = o / n;
                routeWaits[o] = false;
                for (int dz = -1; dz < 2; dz++)
                    for (int dx = -1; dx < 2; dx++)
                    {
                        if (dx == 0 && dz == 0 || cx + dx < 0 || cz + dz < 0 || cx + dx >= n || cz + dz >= n) continue;
                        int q = o + dz * n + dx, v = routeFar[o] + routeCost[q] * (dx != 0 && dz != 0 ? 7 : 5);
                        if (v >= routeFar[q] || v > 65000) continue;
                        routeFar[q] = (ushort)v; routeFrom[q] = (short)o;
                        if (!routeWaits[q]) { routeWaits[q] = true; routeNext.Enqueue(q); }
                    }
            }
            for (int i = 0; i < n * n; i++)              // the goal, or what is closest to it on this map
            {
                if (routeCost[i] >= 40 && i != start) continue;
                float d = routeFar[i] * 0.8f + new Vector2(x0 + i % n * 4 + 2 - goal.x, z0 + i / n * 4 + 2 - goal.z).magnitude * 6f;
                if (d < least) { least = d; best = i; }
            }
            if (best == start) return goal;
            int steps = 0;                               // three squares from here on that way
            for (int k = best; k != start && k >= 0; k = routeFrom[k]) steps++;
            int at = best;
            for (int k = steps; k > 3; k--) at = routeFrom[at];
            return new Vector3(x0 + at % n * 4 + 2f, goal.y, z0 + at / n * 4 + 2f);
        }

        /// <summary>It has just gone a step towards its goal: it goes that step on the way instead.</summary>
        private static Vector3 Instead(Vector3 p, Vector3 goal, Vector3 way, float step)
        {
            Vector3 a = new Vector3(goal.x - p.x, 0f, goal.z - p.z), b = new Vector3(way.x - p.x, 0f, way.z - p.z);
            return a.magnitude < 0.01f || b.magnitude < 0.01f ? p : p + (b.normalized - a.normalized) * step;
        }

        /// <summary>Something solid is where it stands, or on the first metres of the straight way to there.</summary>
        private static bool Against(float[] c, Vector3 p, Vector3 to, float wide, float most)
        {
            float x = to.x - p.x, z = to.z - p.z, l = Mathf.Sqrt(x * x + z * z), far = Mathf.Min(l, most);
            if (l > 0.01f) { x /= l; z /= l; }
            for (int i = 0; i + 3 < c.Length; i += 4) { float k = Mathf.Clamp((c[i] - p.x) * x + (c[i + 1] - p.z) * z, 0f, far), dx = p.x + x * k - c[i], dz = p.z + z * k - c[i + 1], r = c[i + 2] + wide; if (dx * dx + dz * dz < r * r && p.y <= c[i + 3]) return true; }
            return false;
        }

        /// <summary>Where this one should go next. It is asked for again every second, and never for more than two of them in one frame. false = straight on.</summary>
        private static bool Lead(int id, Vector3 p, ref Vector3 goal, float wide, bool boss = false)
        {
            float t = Time.time;
            lanes.TryGetValue(id, out var l);
            if (l == null || t > l.Until || Flat(p, l.To.x, l.To.z) < 3f)
            {
                if (!Against(News, p, goal, wide + 0.3f, l != null && t < l.Until + 3f ? 40f : 0f)) { if (l != null) l.Until = t - 4f; return false; }      // whoever was led just now goes on like that until the way is free
                if (routesAt != Time.frameCount) { routesAt = Time.frameCount; routesNow = 0; }
                if (!boss && routesNow++ >= 2) { if (l == null) return false; }      // a boss never waits
                else
                {
                    if (lanes.Count > 200) lanes.Clear();
                    lanes[id] = l = new Lane { To = Route(News, p, goal, wide), Until = t + 1.2f };
                }
            }
            goal = l.To;
            return true;
        }

        private static bool Past(float[] list, ref Vector3 p, Vector3 goal, float wide, float step, bool led = false)
        {
            bool hit = false;
            float[] m = !led && Camp.Up && step > 0f && list == Camp.Circles ? Middles(list) : null;
            for (int i = 0; i < list.Length; i += 4)
            {
                float dx = p.x - list[i], dz = p.z - list[i + 1], r = list[i + 2] + wide, d2 = dx * dx + dz * dz;
                if (d2 >= r * r || p.y > list[i + 3]) continue;
                float a = d2 > 0.0001f ? Mathf.Atan2(dz, dx) : 0f, side = (goal.x - list[i]) * dz - (goal.z - list[i + 1]) * dx;      // on which side the way is shorter
                if (m != null) side = (goal.x - m[i / 2]) * (p.z - m[i / 2 + 1]) - (goal.z - m[i / 2 + 1]) * (p.x - m[i / 2]);
                a += (side > 0f ? -1f : 1f) * step / r;
                p.x = list[i] + Mathf.Cos(a) * r;
                p.z = list[i + 1] + Mathf.Sin(a) * r;
                hit = true;
            }
            return hit;
        }

        private static Vector3 AroundNew(Vector3 p, Vector3 goal, float wide, float step, int id = 0)
        {
            if (Utgard.Grey) wide = Mathf.Min(wide, 5f);       // the gate is 15 metres wide
            if (Utgard.Grey) goal = Utgard.Through(ref p, goal, wide, step, true);
            var far = goal;
            bool led = !Utgard.Grey && id != 0 && Lead(id, p, ref goal, wide);
            if (led) p = Instead(p, far, goal, step);
            for (int k = 0; k < 3 && Past(News, ref p, goal, wide, k > 0 ? 0f : step, led); k++) { }      // again: out of one it may be in the next
            return p;
        }

        /// <summary>Out of trunks and houses, around them towards the goal: for bosses and birds, with the trees of the map itself. The same place if nothing is there.</summary>
        internal static Vector3 Around(Vector3 p, Vector3 goal, float wide, float step)
        {
            if (!Whole || p.y < -5f) return p;
            if (Utgard.Grey) wide = Mathf.Min(wide, 5f);
            if (Utgard.Grey && step > 0f) goal = Utgard.Through(ref p, goal, wide, step, false);
            float[] a = News, b = Olds;
            var far = goal;
            bool led = !Utgard.Grey && step > 0f && wide >= 3f && Lead(-Mathf.RoundToInt(wide * 10f), p, ref goal, wide, true);
            if (led) p = Instead(p, far, goal, step);
            for (int k = 0; k < 4; k++)
            {
                bool one = Past(a, ref p, goal, wide, k > 0 ? 0f : step, led), two = Past(b, ref p, goal, wide, k > 0 ? 0f : step);
                if (!one && !two) break;
            }
            return p;
        }

        internal static Vector3 Free(Vector3 p, float wide) => Around(p, p, wide, 0f);
        internal static bool Touches(Vector3 p, float wide) => Free(p, wide) != p;

        /// <summary>They walk around in their own part of the forest, all the time, wherever the players are.</summary>
        private static void GuideTick(float dt)
        {
            foreach (var g in guides)
            {
                if (g.T == null) continue;
                var to = Walk(g.Goal);
                var d = to - g.At;
                if (d.magnitude < 8f) { g.Goal = PlaceAround(g.Home, 190f); continue; }
                g.At = AroundNew(g.At + d.normalized * (2.6f * dt), to, 4f, 2.6f * dt);
                g.T.position = g.At;
            }
        }

        // ---- more titans at once, and where the players are ----

        private static void CountBack()
        {
            if (counter != null) Safe.Set(counter, fMax, maxWas);
            if (counter1 != null) Safe.Set(counter1, fMax1, maxWas1);
            counter = null; counter1 = null;
        }

        private static void CountTick()
        {
            if (Titans.Held) return;                           // a boss: no new titans
            if (counter == null && fMax != null)
            {
                counter = Object.FindObjectOfType<NetworkSceneController>();
                if (counter != null) { maxWas = Safe.Get(counter, fMax, 12); }
            }
            if (counter != null) Safe.Set(counter, fMax, Mathf.Max(maxWas, Limit.Value));
            if (counter1 == null && fMax1 != null)
            {
                counter1 = Object.FindObjectOfType<Scoring>();
                if (counter1 != null) maxWas1 = Safe.Get(counter1, fMax1, 12);
            }
            if (counter1 == null) return;
            int max = Mathf.Max(maxWas1, Limit.Value);
            Safe.Set(counter1, fMax1, max);
            // alone the game only makes a new one after a kill: keep it going
            if (!PhotonNetwork.InRoom && mMore1 != null && fNow1 != null && Safe.Get(counter1, fNow1, max) < max && Plugin.Alive().Count > 0) mMore1.Invoke(counter1, null);
        }

        private static NavMeshAgent AgentOf(Component t)
        {
            var type = t.GetType();
            if (!agents.TryGetValue(type, out var f)) agents[type] = f = Safe.Field(type, "agent");
            return f != null ? Safe.Get<NavMeshAgent>(t, f) : null;
        }

        /// <summary>They walk the way the game made them. Only the new trunks and houses are solid for them.</summary>
        private static void LeadTitans()
        {
            if (Floor.On) return;                              // then they walk on ground that knows all of it
            foreach (var t in Plugin.Alive())
            {
                var agent = AgentOf(t);
                if (agent == null || !agent.enabled || !agent.isOnNavMesh) continue;
                var at = agent.nextPosition;
                var goal = agent.destination;
                var to = AroundNew(at, goal, t is TitanAI_Multi m && Mountain.Is(m) ? 7f : 1.6f, 0.3f, t.GetInstanceID());
                if (to != at) agent.nextPosition = to;
            }
        }

        internal static void Tick()
        {
            if (wantIt == null) return;
            Camp.Tick();
            Utgard.Tick();
            AskRoom();
            string map = Plugin.Map;
            if (map != where) { where = map; Clear(); }
            if (up > 0 && bark[0] == null) Clear();                // the same map once more
            int want = !Map ? 0 : Wanted() ? 2 : LookOnly() ? 1 : 0;
            if (up > 0 && want != up) { if (up == 2) Plugin.Show("The Better Titan Forest is off"); Down(true); tried = 0; nextTry = Time.unscaledTime + 0.2f; return; }
            if (up == 0)
            {
                if (want == 0 || Time.unscaledTime < nextTry || tried > 5) return;
                nextTry = Time.unscaledTime + 1.5f;
                int r = -1;
                try { r = Build(want == 2); }
                catch (Exception e) { why = "The forest could not be built: " + e.Message; Safe.WarnOnce("forestbuild", "better Titan Forest: " + e); }
                if (r <= 0) { if (r < 0) tried++; Down(true); if (tried > 5) Plugin.Say(why, true); }
                return;
            }
            if (up != 2) return;
            if (busyUntil > 0f && Time.time > busyUntil) FreeEdge();
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null) return;
            Stream(Tour.From(pm.player.transform.position));
            Sky.Place = 1;
            if (lampMat != null) lampMat.color = Color.Lerp(LampDay, LampNight, Sky.Dark);
            if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient) return;
            if (oldFollow == null) TitansFar(pm);              // also when the host has left and now it is me
            if (Time.time >= nextCount) { nextCount = Time.time + 4f; CountTick(); }
            GuideTick(Time.deltaTime);
            if (Time.time >= nextPush) { nextPush = Time.time + 0.08f; LeadTitans(); }
        }
    }
}
