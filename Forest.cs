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
    internal static class Forest
    {
        private const string Key = "dgForest";
        private const float CellSize = 160f;
        private enum Kind { House, Refill, Tree, Grove }
        private sealed class Shape { internal string Name; internal int Vn, Tn, Bn, Glow, Raw; internal float Step; internal byte[] Packed; internal float[] Box; internal Mesh Mesh, Lamps; }      // each building is packed on its own, and there is only one of each
        private sealed class Thing { internal Kind Kind; internal int What, State, Boxes; internal bool Felled; internal Cell Cell; internal Vector3 At; internal float Yaw; internal GameObject Go; }      // State: 0 not there, 1 being built, 2 there
        private sealed class Cell { internal int X, Z, Trees, Here; internal GameObject Go; internal Mesh Mesh; internal bool Shown; }
        private struct Swap { internal Material Mat; internal Texture Old; }
        private struct Stretch { internal Transform T; internal Vector3 Was; }
        private sealed class Guide { internal Transform T; internal Vector3 At; internal int Goal; }

        private static readonly string[] Types = { "ThickTree1", "ThickTree2", "ThickTree3", "ThickTree4", "SkinnyTree1", "SkinnyTree2", "SkinnyTree3", "SkinnyTree4" };
        private const int Highs = 6, Guides = 16;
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
        private sealed class Tint { internal Material Mat; internal Color Was; }
        private static readonly List<Tint> tints = new List<Tint>();
        private static readonly List<Terrain> floors = new List<Terrain>();
        private static readonly List<GameObject> floorGo = new List<GameObject>();
        private static readonly List<Mesh> floorMesh = new List<Mesh>();
        private static Material floorMat, lampMat, layerMat, roadMat;
        private static Texture2D floorTex, roadTex;
        private static int tried;
        private static float nextTry, busyUntil, nextPush, nextAsk;
        private static int roomSays = -1;                      // 1 on, 0 off, -1 nothing yet
        private static string where = "", why = "";
        private static Texture2D barkTex, leafTex, houseTex;
        private static Material barkMat, leafMat, houseMat;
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
        private static FieldInfo fMax, fDelay, fSeconds, fMax1, fNow1;
        private static MethodInfo mMore1;
        private static NetworkSceneController counter;         // what makes the titans in a server
        private static Scoring counter1;                       // and alone
        private static int maxWas, maxWas1, outsideShare;
        private static float delayWas, nextCount, nextBring, nextLook;
        private static readonly List<Vector3> heads = new List<Vector3>();

        internal static void Init()
        {
            wantIt = Plugin.Cfg.Bind("Maps", "BetterTitanForest", false, "Better Titan Forest: the map goes on behind its old edge. In a server the host decides.");
            wantLook = Plugin.Cfg.Bind("Maps", "BetterTitanForestLook", false, "Titan Forest: only the better trees, leaves and floor, for you alone, while the Better Titan Forest itself is off. Works on every server.");
            Limit = Plugin.Cfg.Bind("Maps", "BetterTitanForestTitans", 24, new ConfigDescription("Better Titan Forest: how many titans there are at once. The game's own limit is 12.", new AcceptableValueRange<int>(12, 40)));
            fRespawning = Safe.Field(typeof(LoadCurrentScene), "respawning");
            fMax = Safe.Field(typeof(NetworkSceneController), "maxTitans");
            fDelay = Safe.Field(typeof(NetworkSceneController), "spawnDelay");
            fSeconds = Safe.Field(typeof(WaitForSeconds), "m_Seconds");
            fMax1 = Safe.Field(typeof(Scoring), "maxTitans");
            fNow1 = Safe.Field(typeof(Scoring), "currentTitans");
            mMore1 = Safe.Method(typeof(Scoring), "SpawnNewTitan");
        }

        private static bool Map => Plugin.Map.Contains("TitanForest");
        internal static bool Wanted() => PhotonNetwork.InRoom ? roomSays == 1 : wantIt != null && wantIt.Value;
        /// <summary>May I switch it: the host, or alone.</summary>
        internal static bool Mine => !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;
        internal static bool Whole => up == 2;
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

        private static byte[] Bytes(string name)
        {
            using (var s = typeof(Forest).Assembly.GetManifestResourceStream(name))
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
                    s.Vn = r.ReadInt32(); s.Tn = r.ReadInt32(); s.Bn = r.ReadInt32(); s.Glow = r.ReadInt32(); s.Step = r.ReadSingle(); s.Raw = r.ReadInt32();
                    int size = r.ReadInt32();
                    s.Packed = r.ReadBytes(size);
                    r.ReadBytes((4 - size % 4) % 4);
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
            var b = Bytes(name);
            if (b == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "DoggoLeveling_" + name, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave, anisoLevel = 4 };
            return t.LoadImage(b, true) ? t : null;
        }

        /// <summary>The light on new things in this map is flat, about half, from every side. The numbers here are what is left to set.</summary>
        private static void Stronger(Material m, Color by)
        {
            if (m == null || tints.Exists(t => t.Mat == m)) return;
            tints.Add(new Tint { Mat = m, Was = m.color });
            m.color = by;
        }

        /// <summary>The material of the houses in another colour.</summary>
        internal static Material Tinted(Color c) => houseMat != null ? new Material(houseMat) { color = c } : null;

        /// <summary>The new floor of the forest: one flat shape over the old one, with roots, moss and leaves in its picture.</summary>
        private static void NewFloor()
        {
            const int side = 60;
            const float big = 48f;
            if (floorMat == null) floorMat = new Material(barkMat) { name = "DoggoLeveling_Floor", mainTexture = floorTex, color = new Color(1.15f, 1.15f, 1.15f) };
            var v = new Vector3[side * side * 4];
            var n = new Vector3[v.Length];
            var uv = new Vector2[v.Length];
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
                    n[a] = new Vector3(Mathf.Sqrt(1f - ny * ny), ny, 0f);
                    uv[a] = new Vector2(k > 1 ? 5f : 0f, k == 1 || k == 2 ? 5f : 0f);
                }
            }
            FloorPart(new Mesh { name = "DoggoLeveling_Floor", vertices = v, normals = n, uv = uv, triangles = t }, floorMat, 0.04f);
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

        private static void LookHeads()
        {
            heads.Clear();
            var pm = PlayerManager.instance;
            if (pm != null && pm.player != null) heads.Add(pm.player.transform.position);
            if (!PhotonNetwork.InRoom) return;
            foreach (var na in Object.FindObjectsOfType<NetworkAssign>())
                if (na.photonView != null && !na.photonView.IsMine && Link.Head(na, out var p) && Mathf.Abs(p.y) < 350f) heads.Add(p);
        }

        private static float Flat(Vector3 a, float x, float z) => new Vector2(a.x - x, a.z - z).magnitude;
        private static float Nearest(float x, float z) { float best = 1e9f; foreach (var h in heads) best = Mathf.Min(best, Flat(h, x, z)); return best; }
        private static bool Outside(Vector3 p) => new Vector2(p.x, p.z).magnitude > 430f;

        /// <summary>One of the places outside the old part.</summary>
        private static int OuterPlace()
        {
            int w = 0;
            for (int k = 0; k < 160; k++) { w = UnityEngine.Random.Range(0, walk.Length / 2); if (new Vector2(walk[w * 2], walk[w * 2 + 1]).magnitude > 430f) break; }
            return w;
        }

        /// <summary>One of the places between these distances of somebody, and not next to anybody. -1 = there is none.</summary>
        private static int PlaceNear(Vector3 who, float from, float to)
        {
            for (int k = 0; k < 160; k++)
            {
                int w = UnityEngine.Random.Range(0, walk.Length / 2);
                float x = walk[w * 2], z = walk[w * 2 + 1], d = Flat(who, x, z);
                if (d >= from && d <= to && Nearest(x, z) > 90f) return w;
            }
            return -1;
        }

        private static Vector3 Walk(int w) => new Vector3(walk[w * 2], 0f, walk[w * 2 + 1]);

        private static void TitansFar(PlayerManager pm)        // the host's titans begin at these places and walk towards them
        {
            var now = oldFollow ?? pm.pathFollower;
            if (now == null || now.Length == 0 || now.Length > 40) return;
            oldFollow = now;
            int twice = outsideShare == 2 ? 1 : outsideShare == 1 ? 2 : 3;      // the more players are outside, the more begin there
            var all = new Transform[now.Length * twice + Guides];
            for (int i = 0; i < now.Length * twice; i++) all[i] = now[i % now.Length];
            for (int i = 0; i < Guides; i++)
            {
                if (guides.Count <= i) guides.Add(new Guide());
                var g = guides[i];
                if (g.T == null) { g.At = Walk(OuterPlace()); g.Goal = OuterPlace(); g.T = new GameObject("DoggoLeveling_Path").transform; g.T.position = g.At; }
                all[now.Length * twice + i] = g.T;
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
            if (leafTex == null) { leafTex = Picture("forest_leaves.png"); if (leafTex != null) leafTex.mipMapBias = -0.7f; }
            if (houseTex == null) houseTex = Picture("forest_atlas.jpg");
            if (floorTex == null) { floorTex = Picture("forest_ground.jpg"); if (floorTex != null) floorTex.anisoLevel = 9; }
            if (roadTex == null) roadTex = Picture("forest_path.png");
            if (barkTex == null || leafTex == null || houseTex == null || floorTex == null || roadTex == null) { why = "The pictures of the forest are missing from the mod"; return -1; }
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
            houseMat = new Material(barkMat) { name = "DoggoLeveling_House", mainTexture = houseTex, color = new Color(1.6f, 1.53f, 1.4f) };
            lampMat = new Material(barkMat) { name = "DoggoLeveling_Lamps", mainTexture = houseTex, color = new Color(2.6f, 2.5f, 2.3f), renderQueue = 3700 };      // after the dark of the night: lamps and windows shine
            NewFloor();
            Detail.Pictures();
            Stronger(barkMat, new Color(0.9f, 0.83f, 0.74f));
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
            if (lodge != null && lodge.State == 2 && old != null) { cabin = old; old.SetActive(false); }
            if (refill != null)                                // the old station still works; the new one shows where it is
            {
                var r = refill.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
                foreach (Transform k in refill.transform) if (k.gameObject.activeSelf) { refillLooks.Add(k.gameObject); k.gameObject.SetActive(false); }
            }
            if (!PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient) { LookHeads(); TitansFar(pm); }
            why = "";
            Plugin.Show("Better Titan Forest: the forest goes on behind the old edge");
            return 1;
        }

        internal static void Clear()                           // another level was loaded
        {
            if (up > 0 || swaps.Count > 0) Down(false);
            Air.Clear();
            tried = 0; nextTry = Time.unscaledTime + 1f; why = "";
        }

        private static void Down(bool sameLevel)
        {
            foreach (var s in swaps) if (s.Mat != null && s.Old != null) s.Mat.mainTexture = s.Old;
            swaps.Clear();
            foreach (var t in tints) if (t.Mat != null) t.Mat.color = t.Was;
            tints.Clear();
            foreach (var f in floors) if (f != null) f.enabled = true;
            floors.Clear();
            NoFloor();
            if (layerMat != null) Object.Destroy(layerMat);
            if (roadMat != null) Object.Destroy(roadMat);
            if (floorMat != null) Object.Destroy(floorMat);
            if (lampMat != null) Object.Destroy(lampMat);
            floorMat = lampMat = layerMat = roadMat = null;
            if (sameLevel) Sky.Down(); else Sky.Forget();
            Air.InForest = false;
            if (sameLevel && up == 2)
            {
                foreach (var s in stretched) if (s.T != null) s.T.localScale = s.Was;      // whoever stands outside is sent back by the game itself
                if (cabin != null) cabin.SetActive(true);
                CountBack();
                foreach (var g in refillLooks) if (g != null) g.SetActive(true);
                var r = refill != null ? refill.GetComponent<Renderer>() : null;
                if (r != null) r.enabled = true;
                if (PlayerManager.instance != null && oldFollow != null) PlayerManager.instance.pathFollower = oldFollow;
            }
            stretched.Clear(); refillLooks.Clear();
            FreeEdge();
            TreesBack();
            foreach (var t in things) Lose(t);
            foreach (var c in cells) { if (c.Go != null) Object.Destroy(c.Go); if (c.Mesh != null) Object.Destroy(c.Mesh); c.Go = null; c.Mesh = null; c.Shown = false; }
            if (shapes != null) foreach (var s in shapes) { if (s != null && s.Mesh != null) Object.Destroy(s.Mesh); if (s != null && s.Lamps != null) Object.Destroy(s.Lamps); if (s != null) s.Mesh = s.Lamps = null; }
            guides.Clear();                                    // titans that still walk towards them keep them: they stay where they are until the level ends
            for (int i = 0; i < 8; i++) { bark[i] = null; barkMesh[i] = leafMesh[i] = null; }
            if (houseMat != null) Object.Destroy(houseMat);
            houseMat = barkMat = leafMat = null;
            grove = refill = cabin = null;
            oldFollow = null;
            counter = null; counter1 = null; delayWas = 0f; outsideShare = 0; nextCount = 0f;
            stuck.Clear();
            up = 0;
        }

        // ---- one thing after the other, the nearest first ----

        private static void Lose(Thing t)
        {
            if (t.Go != null) Object.Destroy(t.Go);
            t.Go = null; t.State = t.Boxes = 0;
            if (t.Kind != Kind.House || shapes == null) return;
            var s = shapes[t.What];                            // nobody else uses it
            if (s.Mesh != null) Object.Destroy(s.Mesh);
            if (s.Lamps != null) Object.Destroy(s.Lamps);
            s.Mesh = s.Lamps = null; s.Box = null;
        }

        internal static GameObject Look(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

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
            var solidPart = new int[body];
            Array.Copy(t, solidPart, body);
            m.triangles = solidPart;
            m.RecalculateBounds();
            if (s.Glow > 0)                                    // its lamps and windows are a shape of their own
            {
                var lv = new Vector3[s.Glow]; var ln = new Vector3[s.Glow]; var lu = new Vector2[s.Glow]; var lt = new int[s.Glow];
                for (int i = 0; i < s.Glow; i++) { int o = t[body + i]; lv[i] = v[o]; ln[i] = normals[o]; lu[i] = uv[o]; lt[i] = i; }
                s.Lamps = new Mesh { name = "DoggoLeveling_Lamps", vertices = lv, normals = ln, uv = lu, triangles = lt };
                s.Lamps.RecalculateBounds();
            }
            return s.Mesh = m;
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
                Look("trunk", t.Go.transform, barkMesh[t.What], barkMat);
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
                return;
            }
            var s = shapes[t.What];
            if (t.State == 0)
            {
                t.Go = Look("DoggoLeveling_House", null, MeshOf(s), houseMat);
                if (s.Lamps != null) Look("lamps", t.Go.transform, s.Lamps, lampMat);
                t.Go.transform.SetPositionAndRotation(t.At, turn);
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
            c.Go = Look("DoggoLeveling_Far", null, c.Mesh, barkMat);
            c.Go.transform.position = mid;
            c.Shown = true;
        }

        private static readonly float[] Reaches = { 640f, 300f, 400f, 340f };
        private static readonly float[] ByLevel = { 0.55f, 0.7f, 0.85f, 1f, 1.25f, 1.6f };

        private static void Stream(Vector3 me)
        {
            float f = ByLevel[Mathf.Clamp(Detail.Level, 0, 5)];
            foreach (var c in cells) c.Here = 0;
            for (int round = 0; round < 3; round++)
            {
                Thing best = null;
                float near = 1f;
                int lost = 0;
                for (int i = 0; i < things.Count; i++)
                {
                    var t = things[i];
                    if (t.Kind == Kind.Grove && Detail.Level == 0) { if (t.State == 2) Lose(t); continue; }
                    float dx = t.At.x - me.x, dz = t.At.z - me.z, r = Reaches[(int)t.Kind] * f * (t.Kind == Kind.House && shapes[t.What] == giantShape ? 1.6f : 1f), d = Mathf.Sqrt(dx * dx + dz * dz) / r;
                    if (t.State == 2) { if (round == 0 && i > 0 && d > 1f + 60f / r && lost < 3) { Lose(t); lost++; } else if (round == 0 && t.Cell != null && (t.Go != null || t.Felled)) t.Cell.Here++; }
                    else if (d < near) { near = d; best = t; }
                }
                if (best == null) break;
                Make(best);
            }
            bool made = false;
            foreach (var c in cells)
            {
                float dx = (c.X + 0.5f) * CellSize - me.x, dz = (c.Z + 0.5f) * CellSize - me.z;
                float see = new[] { 450f, 600f, 750f, 900f, 1100f, 1400f }[Detail.Level];
                bool want = dx * dx + dz * dz < see * see && c.Here < c.Trees;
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
            if (barkMesh[w] != null) Look("trunk", g.transform, barkMesh[w], barkMat).transform.localPosition = off;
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
        private static bool Past(float[] list, ref Vector3 p, Vector3 goal, float wide, float step)
        {
            bool hit = false;
            for (int i = 0; i < list.Length; i += 4)
            {
                float dx = p.x - list[i], dz = p.z - list[i + 1], r = list[i + 2] + wide, d2 = dx * dx + dz * dz;
                if (d2 >= r * r || p.y > list[i + 3]) continue;
                float a = d2 > 0.0001f ? Mathf.Atan2(dz, dx) : 0f, side = (goal.x - list[i]) * dz - (goal.z - list[i + 1]) * dx;      // on which side the way is shorter
                a += (side > 0f ? -1f : 1f) * step / r;
                p.x = list[i] + Mathf.Cos(a) * r;
                p.z = list[i + 1] + Mathf.Sin(a) * r;
                hit = true;
            }
            return hit;
        }

        private static Vector3 AroundNew(Vector3 p, Vector3 goal, float wide, float step)
        {
            for (int k = 0; k < 3 && Past(circles, ref p, goal, wide, k > 0 ? 0f : step); k++) { }      // again: out of one it may be in the next
            return p;
        }

        /// <summary>Out of trunks and houses, around them towards the goal: for bosses and birds, with the trees of the map itself. The same place if nothing is there.</summary>
        internal static Vector3 Around(Vector3 p, Vector3 goal, float wide, float step)
        {
            if (up != 2 || p.y < -5f) return p;
            for (int k = 0; k < 4; k++)
            {
                bool one = Past(circles, ref p, goal, wide, k > 0 ? 0f : step), two = Past(solid, ref p, goal, wide, k > 0 ? 0f : step);
                if (!one && !two) break;
            }
            return p;
        }

        internal static Vector3 Free(Vector3 p, float wide) => Around(p, p, wide, 0f);
        internal static bool Touches(Vector3 p, float wide) => Free(p, wide) != p;

        /// <summary>A titan that wants to go on but has not moved for a while is led to the side. If that does not help it begins again somewhere else.</summary>
        private sealed class Still { internal Vector3 At; internal float Since; internal int Tries; }
        private static readonly Dictionary<int, Still> stuck = new Dictionary<int, Still>();

        private static Vector3 Unstick(Component t, NavMeshAgent agent, Vector3 at, Vector3 goal)
        {
            float now = Time.time;
            int id = t.GetInstanceID();
            if (!stuck.TryGetValue(id, out var s)) { if (stuck.Count > 200) stuck.Clear(); stuck[id] = s = new Still { At = at, Since = now }; }
            var d = new Vector3(goal.x - at.x, 0f, goal.z - at.z);
            if (Flat(at, s.At.x, s.At.z) > 2f) { if (now - s.Since < 3f) s.Tries = 0; s.At = at; s.Since = now; return at; }
            if (now - s.Since < 4.5f || d.magnitude < 9f || Nearest(at.x, at.z) < 22f) return at;      // arrived, or it has found somebody
            if (!Outside(at) && !Touches(at, 5f)) return at;   // not because of us
            s.Since = now;
            s.At = at;
            d.Normalize();
            if (s.Tries++ < 2) return Free(at + new Vector3(-d.z, 0f, d.x) * ((s.Tries % 2 == 1 ? 6f : -6f) * s.Tries) + d * 2f, 2.5f);      // to the side, a bit further each time
            s.Tries = 0;
            if (!Outside(at) || Nearest(at.x, at.z) < 90f) return at;      // never in front of somebody's eyes
            for (int k = 0; k < 12; k++)
            {
                var w = Walk(OuterPlace());
                if (Nearest(w.x, w.z) < 90f || Flat(at, w.x, w.z) > 320f) continue;
                agent.enabled = false;
                t.transform.position = w;
                agent.enabled = true;
                return w;
            }
            return at;
        }

        private static void GuideTick(float dt)
        {
            var outs = heads.FindAll(Outside);
            for (int i = 0; i < guides.Count; i++)
            {
                var g = guides[i];
                if (g.T == null) continue;
                if (outs.Count > 0 && Flat(outs[i % outs.Count], g.At.x, g.At.z) > 380f)      // stay near those who are out here
                {
                    int w = PlaceNear(outs[i % outs.Count], 110f, 300f), next = PlaceNear(outs[i % outs.Count], 60f, 320f);
                    if (w >= 0) { g.At = Walk(w); g.Goal = next >= 0 ? next : w; }
                }
                var to = Walk(g.Goal);
                var d = to - g.At;
                if (d.magnitude < 8f)
                {
                    int w = outs.Count > 0 ? PlaceNear(outs[i % outs.Count], 30f, 300f) : OuterPlace();
                    if (w >= 0) g.Goal = w;
                    continue;
                }
                g.At = AroundNew(g.At + d.normalized * (2.6f * dt), to, 4f, 2.6f * dt);
                g.T.position = g.At;
            }
        }

        // ---- more titans at once, and where the players are ----

        private static void CountBack()
        {
            if (counter != null)
            {
                Safe.Set(counter, fMax, maxWas);
                var w = Safe.Get<WaitForSeconds>(counter, fDelay);
                if (w != null && delayWas > 0f) Safe.Set(w, fSeconds, delayWas);
            }
            if (counter1 != null) Safe.Set(counter1, fMax1, maxWas1);
            counter = null; counter1 = null; delayWas = 0f;
        }

        private static void CountTick()
        {
            if (counter == null && fMax != null)
            {
                counter = Object.FindObjectOfType<NetworkSceneController>();
                if (counter != null) { maxWas = Safe.Get(counter, fMax, 12); delayWas = 0f; }
            }
            if (counter != null)
            {
                Safe.Set(counter, fMax, Mathf.Max(maxWas, Limit.Value));
                var w = fDelay != null && fSeconds != null ? Safe.Get<WaitForSeconds>(counter, fDelay) : null;
                if (w != null && delayWas <= 0f) { delayWas = Safe.Get(w, fSeconds, 5f); if (delayWas > 2f) Safe.Set(w, fSeconds, 2f); }
            }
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

        /// <summary>The limit is full of titans that are nowhere near anybody. Those are brought to whoever has the fewest around them, out of sight.</summary>
        private static void BringTitans()
        {
            if (Games.Running || heads.Count == 0) return;
            var all = Plugin.Alive();
            all.RemoveAll(t => t is TitanAI_Multi m && Mountain.Is(m));
            var count = new int[heads.Count];
            foreach (var t in all) for (int k = 0; k < count.Length; k++) if (Flat(heads[k], t.transform.position.x, t.transform.position.z) < 320f) count[k]++;
            int who = 0;
            for (int k = 1; k < count.Length; k++) if (count[k] < count[who]) who = k;
            var far = Farthest(all, 400f);
            if (far == null && count[who] < 2) far = Farthest(all, 230f);      // somebody has none, and all of them are around the others: one from the edge of those
            if (far == null || count[who] >= Mathf.Clamp(Limit.Value * 7 / 10 / heads.Count, 3, 12)) return;
            var agent = AgentOf(far);
            int w = PlaceNear(heads[who], 110f, 280f);
            if (w < 0 || agent == null || !agent.enabled) return;
            agent.enabled = false;                             // the way the game itself puts a new one in its place
            far.transform.position = Walk(w);
            agent.enabled = true;
            Guide near = null;                                 // and it walks on to something near there
            foreach (var g in guides) if (g.T != null && Flat(heads[who], g.At.x, g.At.z) < 380f && (near == null || UnityEngine.Random.Range(0, 3) == 0)) near = g;
            if (near == null) return;
            foreach (var name in new[] { "path", "target" }) { var f = Safe.Field(far.GetType(), name); if (f != null) Safe.Set(far, f, near.T); }
        }

        private static Component Farthest(List<Component> all, float most)
        {
            Component far = null;
            foreach (var t in all) { float d = Nearest(t.transform.position.x, t.transform.position.z); if (d > most) { most = d; far = t; } }
            return far;
        }

        private static NavMeshAgent AgentOf(Component t)
        {
            var type = t.GetType();
            if (!agents.TryGetValue(type, out var f)) agents[type] = f = Safe.Field(type, "agent");
            return f != null ? Safe.Get<NavMeshAgent>(t, f) : null;
        }

        private static void LeadTitans()
        {
            foreach (var t in Plugin.Alive())
            {
                var agent = AgentOf(t);
                if (agent == null || !agent.enabled || !agent.isOnNavMesh) continue;
                var at = agent.nextPosition;
                var goal = agent.destination;
                var to = AroundNew(Unstick(t, agent, at, goal), goal, t is TitanAI_Multi m && Mountain.Is(m) ? 7f : 1.6f, 0.3f);
                if (!agent.enabled || !agent.isOnNavMesh) continue;
                if (to != at) agent.nextPosition = to;
            }
        }

        internal static void Tick()
        {
            if (wantIt == null) return;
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
            Stream(pm.player.transform.position);
            try { Sky.Tick(); } catch (Exception e) { Safe.WarnOnce("sky", "day, night and birds: " + e); }
            if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient) return;
            if (Time.time >= nextLook) { nextLook = Time.time + 0.4f; LookHeads(); }
            int outs = 0;
            foreach (var h in heads) if (Outside(h)) outs++;
            int share = outs == 0 ? 0 : outs == heads.Count ? 2 : 1;
            if (oldFollow == null || share != outsideShare) { outsideShare = share; TitansFar(pm); }      // also when the host has left and now it is me
            if (Time.time >= nextCount) { nextCount = Time.time + 4f; CountTick(); }
            if (Time.time >= nextBring) { nextBring = Time.time + 1.2f; BringTitans(); }
            GuideTick(Time.deltaTime);
            if (Time.time >= nextPush) { nextPush = Time.time + 0.08f; LeadTitans(); }
        }
    }
}
