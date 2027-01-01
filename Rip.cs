// What the Wall Ripper does to Shiganshina: the back wall is torn in two and pulled apart, and every house flies to the walls.
// The wall's shape is read from the game's own files on this PC (version 0.5.0): the mod brings none of it along. When the boss is gone, all of it goes back.
// The same as rip.c and wallfile.c of the Quest version.
using System;
using System.Collections.Generic;
using System.IO;
using AoQShared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Rip
    {
        private const float Flight = 2.2f, HingeX = 400f, HingeZ = -454f;
        private sealed class House { internal Transform T; internal Collider Col; internal Renderer Rend; internal GameObject Copy; internal Vector3 P0, P1; internal Quaternion Q0, Q1; internal float U, Delay, High; internal int Tower = -1; }
        // Some houses do not fly to the walls: they pile up into twenty towers in the town, as high as the Wall Ripper. You hook on to them.
        internal const int Towers = 20;
        private const int TowerHouses = 11;
        private static readonly float[,] TowerAt = { { -110f, -310f }, { 110f, -310f }, { 0f, -225f }, { -205f, -190f }, { 205f, -190f }, { -95f, -105f }, { 95f, -105f }, { 0f, 10f }, { -190f, 40f }, { 190f, 40f }, { -300f, -300f }, { 300f, -300f }, { -310f, -70f }, { 310f, -70f }, { -95f, 130f }, { 95f, 130f }, { -270f, 170f }, { 270f, 170f }, { 0f, 230f }, { 0f, -110f } };
        private static readonly float[] towerY = new float[Towers];
        private static float shakeAt;
        private static bool wasShaking;
        internal sealed class Shape { internal Vector3[] Pos; internal Vector2[] Uv; internal int[] Tri; }

        internal static readonly Vector3 WallsMost = new Vector3(410.94f, 91.23f, 466.91f), BrickMost = new Vector3(16.77f, 87.76f, 464.46f);      // how big the two are
        private static readonly List<House> hs = new List<House>();
        private static readonly GameObject[] wallGo = new GameObject[6];      // mine: the rest, the left half, the right half, each as wall and as bricks
        private static readonly Mesh[] wallMesh = new Mesh[6];
        private static GameObject oldWalls, oldBrick;
        private static bool looked, made, failed;
        private static float wallU, wantWall, thrown, driven;
        private static string where = "";
        private static uint dice;

        internal static bool Open => made;
        internal static bool Map => Plugin.Map.Contains("Shiganshina") && !TownMap.OldHere;      // the old map has another wall
        internal static bool WallOpen => made;

        private static float Roll() { dice = unchecked(dice * 1103515245u + 12345u); return ((dice >> 16) & 0x7fff) / 32768f; }

        // ---- the houses ----

        /// <summary>Where each one ends up: heaped against the wall on its own side of the town, three deep, one on top of the other.</summary>
        private static void Plan()
        {
            var count = new int[2, 400];
            dice = 20261227;
            foreach (var h in hs) h.Tower = -1;
            for (int t = 0; t < Towers && hs.Count > Towers * TowerHouses; t++)
                for (int k = 0; k < TowerHouses; k++)        // the closest houses that are still free
                {
                    House best = null;
                    float near = 1e9f;
                    foreach (var o in hs)
                    {
                        float dx = o.P0.x - TowerAt[t, 0], dz = o.P0.z - TowerAt[t, 1], d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (o.Tower < 0 && d < near) { near = d; best = o; }
                    }
                    if (best == null) break;
                    int level = k < 8 ? k / 2 : k - 4;
                    float turn = level * 1.5708f + Roll() * 0.5f, away = k < 8 ? (k % 2 == 1 ? 6f : -6f) : 0f;
                    best.Tower = t;
                    if (k == 0) towerY[t] = best.P0.y;
                    best.P1 = new Vector3(TowerAt[t, 0] + Mathf.Cos(turn) * away, towerY[t] + level * 12.5f, TowerAt[t, 1] + Mathf.Sin(turn) * away);
                    float ax = (Roll() - 0.5f) * 14f, ay = Roll() * 360f, az = (Roll() - 0.5f) * 14f;
                    best.Q1 = Quaternion.Euler(ax, ay, az);
                    best.Delay = Mathf.Sqrt(best.P0.x * best.P0.x + (best.P0.z + 400f) * (best.P0.z + 400f)) / 170f + level * 0.25f;
                    best.High = 70f + level * 8f;
                }
            foreach (var h in hs)
            {
                if (h.Tower >= 0) continue;
                Vector3 p = h.P0;
                int side = p.x >= 0f ? 1 : 0;
                float s, wx, wz, nx, nz, sg = side == 1 ? 1f : -1f;
                if (p.z <= 55f) { s = p.z + 440f; wx = sg * 392f; wz = p.z; nx = -sg; nz = 0f; }           // the straight walls on both sides
                else                                     // the round wall at the front
                {
                    float a = Mathf.Clamp(Mathf.Atan2(Mathf.Abs(p.x), p.z - 55f), 0.12f, Mathf.PI / 2f);
                    s = 495f + (Mathf.PI / 2f - a) * 392f; wx = sg * Mathf.Sin(a) * 392f; wz = 55f + Mathf.Cos(a) * 392f; nx = -sg * Mathf.Sin(a); nz = -Mathf.Cos(a);
                }
                int b = (int)Mathf.Clamp(s / 16f, 0f, 399f), k = count[side, b]++, row = k % 3, level = k / 3;
                float deep = 10f + row * 13f + Roll() * 4f, along = (Roll() - 0.5f) * 8f;
                h.P1 = new Vector3(wx + nx * deep - nz * along, p.y + level * 12.5f, wz + nz * deep + nx * along);
                float tx = (Roll() - 0.5f) * 50f + (level > 0 ? (Roll() - 0.5f) * 50f : 0f), ty = Roll() * 360f, tz = (Roll() - 0.5f) * 50f;
                h.Q1 = Quaternion.Euler(tx, ty, tz);
                h.Delay = Mathf.Sqrt(p.x * p.x + (p.z + 400f) * (p.z + 400f)) / 170f;                       // the roar runs through the town from the back wall
                h.High = 30f + Roll() * 45f;
            }
        }

        private static void Look()
        {
            looked = true;
            foreach (var c in Object.FindObjectsOfType<MeshCollider>())
            {
                var t = c.transform;
                if (t.parent == null || !c.gameObject.name.StartsWith("House", StringComparison.Ordinal) || !t.parent.name.StartsWith("Houses_", StringComparison.Ordinal)) continue;
                var r = c.GetComponent<MeshRenderer>();
                if (r == null) continue;
                hs.Add(new House { T = t, Col = c, Rend = r, P0 = t.position, Q0 = t.rotation });
            }
            hs.Sort((x, y) =>
            {
                int ax = Mathf.FloorToInt(x.P0.x + 0.5f), bx = Mathf.FloorToInt(y.P0.x + 0.5f);
                return ax != bx ? ax.CompareTo(bx) : Mathf.FloorToInt(x.P0.z + 0.5f).CompareTo(Mathf.FloorToInt(y.P0.z + 0.5f));
            });
            Plan();
            Safe.Log.LogInfo($"{hs.Count} houses for the Wall Ripper to throw");
        }

        private static void Houses(float dt)
        {
            float now = Time.time;
            int fresh = 0;
            if (hs.Count == 0 || hs[0].T == null) return;
            float since = now - shakeAt, shake = shakeAt > 0f && since > 0f && since < 3.2f ? Mathf.Sin(since / 3.2f * Mathf.PI) : 0f;
            bool still = wasShaking;
            var pm = PlayerManager.instance;
            bool haveMe = pm != null && pm.centerEyeAnchor != null;
            Vector3 me = haveMe ? pm.centerEyeAnchor.transform.position : Vector3.zero;
            wasShaking = shake > 0f;
            for (int i = 0; i < hs.Count; i++)
            {
                var h = hs[i];
                float u = thrown > 0f ? Mathf.Clamp01((now - thrown - h.Delay) / Flight) : Mathf.Clamp01(h.U - dt / 1.6f);
                if (h.T == null || (u == h.U && !(u >= 1f && (shake > 0f || still)))) continue;
                if (h.Copy == null)                      // the game draws all houses as one piece that can't move: this one gets its own picture
                {
                    if (fresh++ >= 50) continue;         // not all in the same moment
                    var mesh = (h.Col as MeshCollider)?.sharedMesh;
                    if (mesh == null || h.Rend.sharedMaterial == null) { h.U = u; continue; }
                    h.Copy = new GameObject("DoggoLeveling_House");
                    h.Copy.transform.SetParent(h.T, false);
                    h.Copy.AddComponent<MeshFilter>().sharedMesh = mesh;
                    h.Copy.AddComponent<MeshRenderer>().sharedMaterial = h.Rend.sharedMaterial;
                    h.Rend.enabled = false;
                    h.Col.enabled = false;
                    if (i % 9 == 0) Bits.AddBit("bdust", h.P0 + Vector3.up * 3f, new Vector3(0f, 2f, 0f), 1.6f, 6f, 9f, false);
                    if (i % 40 == 0) Sfx.Play("break", h.P0, 0.8f, 60f, UnityEngine.Random.Range(0.5f, 0.8f));
                }
                float was = h.U, e = Mathf.SmoothStep(0f, 1f, u), air = 4f * u * (1f - u);
                h.U = u;
                if (u <= 0f)                             // home again
                {
                    h.T.SetPositionAndRotation(h.P0, h.Q0);
                    Object.Destroy(h.Copy);
                    h.Copy = null;
                    h.Rend.enabled = true;
                    h.Col.enabled = true;
                    continue;
                }
                if (thrown > 0f && u > 0.1f && u < 0.97f && haveMe)       // a house in flight
                {
                    Vector3 mid = Vector3.Lerp(h.P0, h.P1, e) + Vector3.up * (h.High * air + 5f);
                    if ((mid - me).sqrMagnitude < 8.5f * 8.5f) Beasts.Struck(mid);
                }
                float hop = u >= 1f ? shake * Mathf.Abs(Mathf.Sin(since * 13f + i * 1.7f)) : 0f;       // the quake: everything that lies there hops
                h.T.SetPositionAndRotation(Vector3.Lerp(h.P0, h.P1, e) + Vector3.up * (h.High * air + hop * (h.Tower >= 0 ? 0.7f : 2.2f)),
                    Quaternion.Slerp(h.Q0, h.Q1, e) * Quaternion.Euler(air * 140f + hop * 5f * Mathf.Sin(i * 2.3f), 0f, air * 100f + hop * 5f * Mathf.Cos(i * 1.9f)));
                if (u >= 1f && was < 1f)                 // it lies there now: you can stand on it and hook it
                {
                    h.Col.enabled = true;
                    if (i % 12 == 0) Bits.AddBit("bdust", h.P1 + Vector3.up * 2f, new Vector3(0f, 1.5f, 0f), 1.4f, 7f, 9f, false);
                    if (i % 30 == 0) Sfx.Play("break", h.P1, 0.9f, 70f, UnityEngine.Random.Range(0.4f, 0.7f));
                }
                else if (u < 1f && was >= 1f) h.Col.enabled = false;
            }
        }

        // ---- the wall's shape, from the game's own files ----

        private static float Half(ushort h)
        {
            int e = (h >> 10) & 31, m = h & 1023;
            float v = e == 0 ? m * Mathf.Pow(2f, -24f) : e == 31 ? 65504f : (1f + m / 1024f) * Mathf.Pow(2f, e - 15);
            return (h & 0x8000) != 0 ? -v : v;
        }

        // Where it is in the files of version 0.5.0: 32 bytes for each corner (the place first, the place in the picture last), then the triangles as short numbers.
        /// <summary>Why the wall could not be torn here, for the player and for the host.</summary>
        private static string why = "";
        private static bool told;

        private static uint U32(byte[] d, long p) => BitConverter.ToUInt32(d, (int)p);

        /// <summary>The next shape with this name at or after "from" in one of the game's files. Nothing is known beforehand but how the game's
        /// engine writes a shape down, so it also works with another build of the same version. The same as mesh_find of the Quest version.</summary>
        private static bool FindMesh(byte[] d, string name, int from, out int verts, out int idx, out long iAt, out long vAt, out string res, out int found)
        {
            verts = idx = found = 0; iAt = vAt = 0; res = null;
            int l = name.Length, pad = (l + 3) & ~3;
            long n = d.Length;
            for (int at = from; at + 4 + pad + 400 < n; at++)
            {
                if (d[at] != l || d[at + 1] != 0 || d[at + 2] != 0 || d[at + 3] != 0) continue;
                bool same = true;
                for (int k = 0; k < pad && same; k++) same = d[at + 4 + k] == (k < l ? (byte)name[k] : (byte)0);
                if (!same) continue;
                long p = at + 4 + pad;
                if (p + 4 > n) continue;
                uint sub = U32(d, p);
                if (sub < 1 || sub > 16) continue;
                p += 4 + sub * 48;
                if (p + 48 > n) continue;
                bool plain = true;
                for (int k = 0; k < 9; k++) if (k != 6 && U32(d, p + k * 4) != 0) plain = false;      // no shapes to blend, no bones (the seventh is only a number)
                if (!plain) continue;
                p += 36 + 4;                             // and four small switches
                if (U32(d, p) != 0) continue;            // short numbers for the triangles
                p += 4;
                uint isz = U32(d, p); p += 4;
                if (isz < 6 || isz > 1u << 26 || isz % 6 != 0) continue;
                long indexAt = p;
                p += isz; p = (p + 3) & ~3L;
                if (p + 8 > n) continue;
                uint vc = U32(d, p), ch = U32(d, p + 4); p += 8;
                if (vc < 3 || vc > 400000 || ch > 32) continue;
                p += ch * 4;
                if (p + 4 > n) continue;
                uint ds = U32(d, p); p += 4;
                if (ds > 1u << 26) continue;
                p += ds; p = (p + 3) & ~3L;
                bool bad = false;
                for (int k = 0; k < 10 && !bad; k++)     // the packed way of writing it down: ten lists, all empty here
                {
                    bool floats = k < 4 || k == 7;
                    if (p + 20 > n) { bad = true; break; }
                    p += floats ? 12 : 4;
                    uint c = U32(d, p); p += 4;
                    if (c > 1u << 26) { bad = true; break; }
                    p += c; p = (p + 3) & ~3L;
                    p += 4;
                }
                if (bad) continue;
                p += 4 + 24 + 4;                         // one more number, the box around it, what it is used for
                for (int k = 0; k < 2 && !bad; k++)      // what you bump into, worked out beforehand
                {
                    if (p + 4 > n) { bad = true; break; }
                    uint c = U32(d, p); p += 4;
                    if (c > 1u << 28) { bad = true; break; }
                    p += c; p = (p + 3) & ~3L;
                }
                if (bad) continue;
                p += 8;
                if (p + 12 > n) continue;
                uint off = U32(d, p), size = U32(d, p + 4), pl = U32(d, p + 8); p += 12;
                if (pl < 6 || pl > 60 || p + pl > n || size != vc * 32) continue;      // 32 bytes for each corner: the place first, the place in the picture last
                string path = System.Text.Encoding.ASCII.GetString(d, (int)p, (int)pl);
                if (!path.EndsWith(".resS", StringComparison.Ordinal)) continue;
                verts = (int)vc; idx = (int)(isz / 2); iAt = indexAt; vAt = off; res = path; found = at;
                return true;
            }
            return false;
        }

        /// <summary>Every file of the game that can hold shapes, until the one with this name and this size is found.</summary>
        private static Shape Find(string name, Vector3 most) => Find(Application.dataPath, name, most);
        /// <summary>data: where the game's files are. Breach.cs asks for it on another thread, and only the main one may ask the game.</summary>
        internal static Shape Find(string data, string name, Vector3 most)
        {
            var files = new List<string>(Directory.GetFiles(data, "sharedassets*.assets"));
            string first = Path.Combine(data, "sharedassets2.assets");      // where it is in the build I know
            files.Sort((x, y) => string.Equals(x, first, StringComparison.OrdinalIgnoreCase) ? -1 : string.Equals(y, first, StringComparison.OrdinalIgnoreCase) ? 1 : string.CompareOrdinal(x, y));
            foreach (string file in files)
            {
                long len = new FileInfo(file).Length;
                if (len < 1000 || len > 200L << 20) continue;
                byte[] d = File.ReadAllBytes(file);
                int from = 0;
                while (FindMesh(d, name, from, out int verts, out int idx, out long iAt, out long vAt, out string resName, out int found))
                {
                    from = found + 1;
                    string res = Path.Combine(data, resName);
                    if (!File.Exists(res)) continue;
                    var s = Read(d, res, verts, vAt, idx, iAt, most);
                    if (s != null) return s;
                }
            }
            return null;
        }

        private static Shape Read(byte[] d, string res, int verts, long vAt, int idx, long iAt, Vector3 most)
        {
            var v = new byte[verts * 32];
            var t = new byte[idx * 2];
            using (var f = File.OpenRead(res)) { f.Seek(vAt, SeekOrigin.Begin); if (f.Read(v, 0, v.Length) != v.Length) return null; }
            if (iAt + t.Length > d.Length) return null;
            Buffer.BlockCopy(d, (int)iAt, t, 0, t.Length);
            var s = new Shape { Pos = new Vector3[verts], Uv = new Vector2[verts], Tri = new int[idx] };
            Vector3 top = Vector3.zero;
            for (int i = 0; i < verts; i++)
            {
                var p = new Vector3(BitConverter.ToSingle(v, i * 32), BitConverter.ToSingle(v, i * 32 + 4), BitConverter.ToSingle(v, i * 32 + 8));
                if (!(Mathf.Abs(p.x) < 1000f && Mathf.Abs(p.y) < 1000f && Mathf.Abs(p.z) < 1000f)) return null;
                s.Pos[i] = p;
                top = Vector3.Max(top, p);
                s.Uv[i] = new Vector2(Half(BitConverter.ToUInt16(v, i * 32 + 28)), Half(BitConverter.ToUInt16(v, i * 32 + 30)));
            }
            for (int i = 0; i < idx; i++) { s.Tri[i] = BitConverter.ToUInt16(t, i * 2); if (s.Tri[i] >= verts) return null; }
            // It is really the wall: as wide, as high and as long as it has to be.
            return Mathf.Abs(top.x - most.x) < 0.5f && Mathf.Abs(top.y - most.y) < 0.5f && Mathf.Abs(top.z - most.z) < 0.5f ? s : null;
        }

        /// <summary>Which piece a triangle belongs to: 0 = what stays, 1 = the left half of the back wall (x below 0), 2 = the right half, -1 = it breaks off.</summary>
        private static int Piece(Shape m, int t, bool bricks)
        {
            Vector3 a = m.Pos[m.Tri[t * 3]], b = m.Pos[m.Tri[t * 3 + 1]], c = m.Pos[m.Tri[t * 3 + 2]];
            float back = bricks ? 0f : -440.5f, lo = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), hi = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
            if (a.z >= back || b.z >= back || c.z >= back) return 0;
            if (lo < -0.01f && hi > 0.01f) return -1;    // right where it tears
            return a.x + b.x + c.x < 0f ? 1 : 2;
        }

        private static Mesh PartMesh(Shape m, int which, bool bricks, Vector3 origin)
        {
            bool town = Town.HasWall;                       // the new look: every corner of a triangle has its own place in the picture
            if (town)
            {
                var flat = new Shape { Pos = new Vector3[m.Tri.Length], Uv = new Vector2[m.Tri.Length], Tri = new int[m.Tri.Length] };
                for (int i = 0; i < m.Tri.Length; i++) { flat.Tri[i] = i; flat.Pos[i] = m.Pos[m.Tri[i]]; }
                m = flat;
            }
            var map = new int[m.Pos.Length];
            for (int i = 0; i < map.Length; i++) map[i] = -1;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int i = 0; i < m.Tri.Length / 3; i++)
            {
                if (Piece(m, i, bricks) != which) continue;
                for (int k = 0; k < 3; k++)
                {
                    int o = m.Tri[i * 3 + k];
                    if (map[o] < 0) { map[o] = v.Count; v.Add(m.Pos[o] - origin); uv.Add(m.Uv[o]); }
                    t.Add(map[o]);
                }
            }
            if (t.Count < 3) return null;
            var n = new Vector3[v.Count];
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                for (int k = 0; k < 3; k++) n[t[i + k]] += face;
            }
            for (int i = 0; i < n.Length; i++) n[i] = n[i].sqrMagnitude > 1e-12f ? n[i].normalized : Vector3.up;
            var along = town ? new List<Vector4>(v.Count) : null;
            if (town) for (int i = 0; i < n.Length; i++) { Town.Lay(v[i] + origin, n[i], out var on, out var way); uv[i] = on; along.Add(way); }
            var mesh = new Mesh { name = "DoggoLeveling_Wall" };
            mesh.SetVertices(v);
            mesh.SetNormals(new List<Vector3>(n));
            mesh.SetUVs(0, uv);
            if (town) { var c = new List<Color>(n.Length); for (int i = 0; i < n.Length; i++) c.Add(Town.Tint(v[i] + origin, n[i])); mesh.SetColors(c); mesh.SetTangents(along); }
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>One piece of mine: a copy of the game's own wall with another shape in it, so it has the same stone, the same light and shade,
        /// and you bump into it and can hook it the same way.</summary>
        internal static GameObject PieceGo(Mesh mesh, GameObject like, Vector3 at)
        {
            if (mesh == null || like == null) return null;
            var go = Object.Instantiate(like);
            var f = go.GetComponent<MeshFilter>();
            var c = go.GetComponent<MeshCollider>();
            if (f == null || c == null) { Object.Destroy(go); return null; }
            f.sharedMesh = mesh;
            c.sharedMesh = mesh;
            go.transform.SetPositionAndRotation(at, Quaternion.identity);
            Town.Dress(go);
            return go;
        }

        internal static void Show(GameObject go, bool on)
        {
            if (go == null) return;
            var r = go.GetComponent<MeshRenderer>();
            var c = go.GetComponent<MeshCollider>();
            if (r != null) r.enabled = on;
            if (c != null) c.enabled = on;
        }

        private static void WallGone()
        {
            for (int i = 0; i < 6; i++)
            {
                if (wallGo[i] != null) Object.Destroy(wallGo[i]);
                if (wallMesh[i] != null) Object.Destroy(wallMesh[i]);
                wallGo[i] = null; wallMesh[i] = null;
            }
            Show(oldWalls, true);
            Show(oldBrick, true);
            oldWalls = oldBrick = null;
            made = false;
            Town.Watch();
        }

        private static void WallMake()
        {
            failed = true;                               // once for each level
            GameObject walls = GameObject.Find("Walls"), brick = GameObject.Find("Brick");
            if (walls == null || brick == null || walls.GetComponent<MeshCollider>() == null || brick.GetComponent<MeshCollider>() == null)
            {
                why = "the wall of this map was not found";
                Safe.Log.LogWarning("The wall of this map was not found: the Wall Ripper comes through it without tearing it.");
                return;
            }
            Shape w = null, b = null;
            try
            {
                w = Find("Walls", WallsMost);
                b = w != null ? Find("Brick", BrickMost) : null;
                why = w == null ? "the wall was not found in the game's files" : b == null ? "the gate was not found in the game's files" : "";
            }
            catch (Exception e) { why = "reading the game's files: " + e.Message; Safe.Log.LogWarning("Reading the wall's shape: " + e.Message); }
            if (w == null || b == null) { Safe.Log.LogWarning("The wall's shape could not be read from the game's files (" + why + "). The Wall Ripper comes through the wall without tearing it."); return; }
            bool ok = true;
            for (int i = 0; i < 3; i++)
            {
                Vector3 at = i == 0 ? Vector3.zero : new Vector3(i == 1 ? -HingeX : HingeX, 0f, HingeZ);
                wallMesh[i * 2] = PartMesh(w, i, false, at);
                wallMesh[i * 2 + 1] = PartMesh(b, i, true, at);
                wallGo[i * 2] = PieceGo(wallMesh[i * 2], walls, at);
                wallGo[i * 2 + 1] = PieceGo(wallMesh[i * 2 + 1], brick, at);
                ok &= wallGo[i * 2] != null && wallGo[i * 2 + 1] != null;
            }
            oldWalls = walls;
            oldBrick = brick;
            if (!ok) { why = "the pieces of the wall could not be made"; WallGone(); Safe.Log.LogWarning("The pieces of the wall could not be made."); return; }
            Show(walls, false);
            Show(brick, false);
            made = true;
            failed = false;
        }

        private static void Wall(float dt)
        {
            if (wantWall > 0f && !made && !failed && Map) WallMake();
            if (!made) { wallU = 0f; return; }
            if (wallGo[2] == null) { made = false; return; }
            float before = wallU;
            wallU = driven > 0f ? wantWall : Mathf.Clamp01(wallU - dt / 3f);        // when the boss is gone it shuts by itself
            if (wallU == before && wallU > 0f) return;
            float e = Mathf.SmoothStep(0f, 1f, wallU);
            for (int i = 1; i < 3; i++)
            {
                float s = i == 1 ? -1f : 1f;
                for (int k = 0; k < 2; k++) wallGo[i * 2 + k].transform.SetPositionAndRotation(new Vector3(s * (HingeX + 38f * e), 0f, HingeZ), Quaternion.Euler(0f, -s * 5f * e, 0f));
            }
            if (wallU <= 0f && driven <= 0f) WallGone();
        }

        /// <summary>Every frame while it is here. wall: 0 shut to 1 torn open; thrownAt: when the houses flew, 0 = not yet.</summary>
        internal static void Drive(float wall, float thrownAt)
        {
            if (where != Plugin.Map) { Clear(); where = Plugin.Map; }      // another level: what I knew is gone
            wantWall = Mathf.Clamp01(wall);
            thrown = thrownAt;
            driven = Time.time;
            if (!looked && Map) Look();
        }

        // ---- the three bridges with their towers over the river: the Wall Ripper tears one out and throws it ----

        private static readonly string[] BridgeNames = { "ShigBridge", "ShigBridge (1)", "ShigBridge (2)" };
        private static readonly GameObject[] bridgeGo = new GameObject[3];
        private static readonly Vector3[] bridgeP0 = new Vector3[3];
        private static readonly Quaternion[] bridgeQ0 = new Quaternion[3];
        private static bool bridgeLooked;
        private static int bridgeGone;                   // one bit for each that was thrown

        private static void BridgesLook()
        {
            bridgeLooked = true;
            for (int i = 0; i < 3; i++)
            {
                bridgeGo[i] = GameObject.Find(BridgeNames[i]);
                if (bridgeGo[i] != null) { bridgeP0[i] = bridgeGo[i].transform.position; bridgeQ0[i] = bridgeGo[i].transform.rotation; }
            }
        }

        /// <summary>The bridge closest to this place that still stands, -1 = none.</summary>
        internal static int BridgeNear(Vector3 p)
        {
            if (!Map) return -1;
            if (!bridgeLooked) BridgesLook();
            int best = -1;
            float near = 1e9f;
            for (int i = 0; i < 3; i++)
                if ((bridgeGone >> i & 1) == 0 && bridgeGo[i] != null && Vector3.Distance(p, bridgeP0[i]) < near) { near = Vector3.Distance(p, bridgeP0[i]); best = i; }
            return best;
        }
        internal static Vector3 BridgeAt(int i) => i >= 0 && i < 3 ? bridgeP0[i] : Vector3.zero;
        /// <summary>Where it is right now: in its claws, or in the air.</summary>
        internal static void BridgePut(int i, Vector3 at, Quaternion turn) { if (i >= 0 && i < 3 && bridgeGo[i] != null) bridgeGo[i].transform.SetPositionAndRotation(at, turn); }
        /// <summary>It was thrown and broke: it is not there until the boss is gone.</summary>
        internal static void BridgeBroke(int i)
        {
            if (i < 0 || i >= 3 || bridgeGo[i] == null) return;
            bridgeGone |= 1 << i;
            bridgeGo[i].SetActive(false);
        }
        private static void BridgesBack()
        {
            for (int i = 0; i < 3 && bridgeLooked; i++)
            {
                if (bridgeGo[i] == null) continue;
                bridgeGo[i].SetActive(true);
                bridgeGo[i].transform.SetPositionAndRotation(bridgeP0[i], bridgeQ0[i]);
            }
            bridgeGone = 0;
        }

        /// <summary>Which tower of rubble this point is in or on, -1 = none. Only once they stand.</summary>
        internal static int Tower(Vector3 p)
        {
            if (thrown <= 0f || Time.time - thrown < Flight + 7f || hs.Count <= Towers * TowerHouses) return -1;
            for (int t = 0; t < Towers; t++)
            {
                float dx = p.x - TowerAt[t, 0], dz = p.z - TowerAt[t, 1];
                if (dx * dx + dz * dz < 19f * 19f && p.y < towerY[t] + 96f && p.y > towerY[t] - 2f) return t;
            }
            return -1;
        }
        internal static Vector3 TowerTop(int t) => t >= 0 && t < Towers ? new Vector3(TowerAt[t, 0], towerY[t] + 80f, TowerAt[t, 1]) : Vector3.zero;
        /// <summary>Everything that was thrown hops for a few seconds.</summary>
        internal static void Shake() { shakeAt = Time.time; }

        internal static void Tick()
        {
            if (!looked && !made) return;
            if (hs.Count > 0 && hs[0].T == null || where != Plugin.Map) { Clear(); return; }
            if (driven > 0f && Time.time - driven > 0.6f) { driven = 0f; wantWall = 0f; thrown = 0f; BridgesBack(); }      // it is gone
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            Wall(dt);
            Houses(dt);
            if (failed && !told && wantWall > 0f)        // say it, and tell the host, so it can be mended
            {
                told = true;
                Plugin.Show("The wall can't be torn open on this computer: " + why + ". The fight is the same");
                Link.SendOwn("beastwhy", why);
            }
        }

        /// <summary>Another level: the objects went with it.</summary>
        internal static void Clear()
        {
            hs.Clear();
            for (int i = 0; i < 6; i++) { wallGo[i] = null; wallMesh[i] = null; }
            oldWalls = oldBrick = null;
            looked = made = failed = told = false;
            wallU = wantWall = thrown = driven = 0f;
            shakeAt = 0f; wasShaking = false;
            for (int i = 0; i < 3; i++) bridgeGo[i] = null;
            bridgeLooked = false; bridgeGone = 0;
        }
    }
}
