// A hole in the outer wall of Shiganshina: 0 where the gate is, 1 a wider one to the right of it, where Rod Reiss comes through.
// The game's wall is one piece that can't be read back, so its shape comes from the game's own files, as for the Wall Ripper (Rip.cs). The hole is cut out of a copy of it: you see it,
// you walk and fly through it, and its broken edges and the rubble are solid. Closed again, the game's own wall is back. It is for this machine alone: who opens it tells the others himself.
// The same numbers as in breach.c of the Quest version.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AoQShared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Breach
    {
        internal const int Gate = 0, Side = 1, Holes = 2;
        internal const float Wide = 56f /* the one at the gate: free from side to side */, WideSide = 94f /* the other one */, High = 90.1f;
        private const float MidZ = 55f, Round = 400f, Walk = 404.6f /* the middle of what you can stand on up there, on every side of it */, Deep = 45f /* so far from its middle line the wall is cut */, Far = 78f /* nothing is cut further along the wall than this */, Grain = 0.00095f, GrainBrick = 0.0061f;      // the front of the wall is half a circle round (0, MidZ)
        private static readonly float[] turn = { 0f, 18.1f };        // where they are on it, in degrees from the gate
        private const int Rows = 10;
        private static readonly float[] edgeY = { -2f, 5f, 13f, 22f, 32f, 43f, 55f, 66f, 78f, 96f };
        private static readonly float[,] edgeL = { { 30f, 32f, 29f, 33f, 30f, 35f, 32f, 38f, 35f, 42f }, { 48f, 52f, 49f, 55f, 51f, 58f, 54f, 61f, 57f, 64f } };      // between two pillars of the wall, never through one
        private static readonly float[,] edgeR = { { 31f, 29f, 33f, 30f, 36f, 32f, 39f, 34f, 41f, 37f }, { 50f, 47f, 53f, 49f, 56f, 52f, 60f, 55f, 63f, 59f } };
        private static readonly int[] rocks = { 30, 40 };

        private struct Corner { internal Vector3 P, N; internal Vector2 Uv; }
        private static Task<Rip.Shape[]> reading;
        private static Rip.Shape[] shapes;
        private static readonly GameObject[] mine = new GameObject[2];     // the wall, the gate
        private static readonly Mesh[] meshes = new Mesh[2];
        private static GameObject walls, brick, town;
        private static int want, made; private static bool dressed, failed, told;
        private static float next, nextLook;
        private static uint dice;

        /// <summary>This level has the wall.</summary>
        internal static bool Map => Rip.Map;
        internal static bool Is(int which) => which >= 0 && which < Holes && (want >> which & 1) != 0;
        /// <summary>It is really open on this machine, not only wanted.</summary>
        internal static bool Made(int which) => which >= 0 && which < Holes && (made >> which & 1) != 0;
        internal static Vector3 Out(int which) { float a = turn[Mathf.Clamp(which, 0, Holes - 1)] * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); }
        /// <summary>To the right, for who looks out.</summary>
        internal static Vector3 Along(int which) { var o = Out(which); return new Vector3(o.z, 0f, -o.x); }
        internal static Vector3 At(int which) => new Vector3(0f, 0f, MidZ) + Out(which) * Round;

        /// <summary>This place on the top of the wall: so many metres along it to the right of the middle of the hole.</summary>
        internal static Vector3 Top(int which, float along) { float a = turn[which] * Mathf.Deg2Rad + along / Round; return new Vector3(Mathf.Sin(a) * Walk, High, MidZ + Mathf.Cos(a) * Walk); }
        internal const float Comes = 160f;                           // so far outside of it Rod Reiss appears
        internal static Vector3 Outside => At(Side) + Out(Side) * Comes;

        /// <summary>Reads the wall's shape beside the game, so that the hole is there at once when it is needed.</summary>
        internal static void Ready()
        {
            if (shapes != null || reading != null || failed || !Map) return;
            string data = Application.dataPath;
            reading = Task.Run(() =>
            {
                var w = Rip.Find(data, "Walls", Rip.WallsMost);
                return new[] { w, w == null ? null : Rip.Find(data, "Brick", Rip.BrickMost) };
            });
        }

        internal static void Open(int which, bool sudden)
        {
            if (which < 0 || which >= Holes || !Map || Is(which)) return;
            want |= 1 << which; next = 0f;
            Ready(); Tick();
            if (sudden) Falls(which);
        }
        internal static void Close(int which) { if (Is(which)) { want &= ~(1 << which); next = 0f; } }
        /// <summary>Another level: the objects went with it. The shape stays.</summary>
        internal static void Clear()
        {
            Mine(); gate.Clear(); want = made = 0; walls = brick = town = null; told = failed = false; nextLook = 0f;
        }

        // ---- the copy of the wall with the holes in it ----

        private static float Edge(int which, bool right, float y)
        {
            var e = right ? edgeR : edgeL;
            int i = 0; while (i < Rows - 2 && y > edgeY[i + 1]) i++;
            return Mathf.LerpUnclamped(e[which, i], e[which, i + 1], (y - edgeY[i]) / (edgeY[i + 1] - edgeY[i]));
        }
        private static float Roll(float a, float b) { dice = unchecked(dice * 1103515245u + 12345u); return a + (b - a) * ((dice >> 16 & 0x7fff) / 32768f); }

        private static readonly Corner[][] poly = { new Corner[16], new Corner[16], new Corner[16], new Corner[16] };
        /// <summary>What of this piece lies where s*ks + y*ky is at most c.</summary>
        private static int Cut(Corner[] a, int n, Corner[] to, Vector3 along, Vector3 at, float ks, float ky, float c)
        {
            int o = 0;
            for (int i = 0; i < n; i++)
            {
                Corner p = a[i], q = a[(i + 1) % n];
                float dp = Vector3.Dot(p.P - at, along) * ks + p.P.y * ky - c, dq = Vector3.Dot(q.P - at, along) * ks + q.P.y * ky - c;
                if (dp <= 0f && o < 16) to[o++] = p;
                if (dp < 0f && dq > 0f || dp > 0f && dq < 0f)
                {
                    float k = dp / (dp - dq);
                    if (o < 16) to[o++] = new Corner { P = Vector3.Lerp(p.P, q.P, k), N = Vector3.Lerp(p.N, q.N, k), Uv = Vector2.Lerp(p.Uv, q.Uv, k) };
                }
            }
            return o;
        }
        private static void Fan(List<Corner> to, Corner[] a, int n)
        {
            for (int i = 1; i + 1 < n; i++)
                if (Vector3.Cross(a[i].P - a[0].P, a[i + 1].P - a[0].P).sqrMagnitude > 1e-4f) { to.Add(a[0]); to.Add(a[i]); to.Add(a[i + 1]); }
        }
        /// <summary>One triangle of the wall, without what is in this hole.</summary>
        private static void Hole(int which, Corner a, Corner b, Corner c, List<Corner> to)
        {
            Vector3 at = At(which), along = Along(which), way = Out(which);
            float sa = Vector3.Dot(a.P - at, along), sb = Vector3.Dot(b.P - at, along), sc = Vector3.Dot(c.P - at, along), lo = Mathf.Min(sa, Mathf.Min(sb, sc)), hi = Mathf.Max(sa, Mathf.Max(sb, sc));
            float da = Mathf.Abs(Vector3.Dot(a.P - at, way)), db = Mathf.Abs(Vector3.Dot(b.P - at, way)), dc = Mathf.Abs(Vector3.Dot(c.P - at, way));
            if (lo > Far || hi < -Far || Mathf.Max(da, Mathf.Max(db, dc)) > Deep) { to.Add(a); to.Add(b); to.Add(c); return; }
            var t = poly[0]; t[0] = a; t[1] = b; t[2] = c;
            for (int i = 0; i + 1 < Rows; i++)
            {
                float y0 = edgeY[i], y1 = edgeY[i + 1];
                int n = Cut(t, 3, poly[1], along, at, 0f, -1f, -y0); n = Cut(poly[1], n, poly[2], along, at, 0f, 1f, y1);
                if (n < 3) continue;
                float kl = (edgeL[which, i + 1] - edgeL[which, i]) / (y1 - y0), kr = (edgeR[which, i + 1] - edgeR[which, i]) / (y1 - y0);
                Fan(to, poly[3], Cut(poly[2], n, poly[3], along, at, 1f, kl, -(edgeL[which, i] - kl * y0)));      // left of it: s <= -edge(y)
                Fan(to, poly[3], Cut(poly[2], n, poly[3], along, at, -1f, kr, -(edgeR[which, i] - kr * y0)));     // right of it: s >= edge(y)
            }
        }
        private static List<Corner> Whole(Rip.Shape m, int open)
        {
            var n = new Vector3[m.Pos.Length];
            for (int i = 0; i + 2 < m.Tri.Length; i += 3)
            {
                int a = m.Tri[i], b = m.Tri[i + 1], c = m.Tri[i + 2]; var f = Vector3.Cross(m.Pos[b] - m.Pos[a], m.Pos[c] - m.Pos[a]);
                n[a] += f; n[b] += f; n[c] += f;
            }
            var all = new List<Corner>(m.Tri.Length);
            for (int i = 0; i < m.Tri.Length; i++) { int k = m.Tri[i]; all.Add(new Corner { P = m.Pos[k], N = n[k].normalized, Uv = m.Uv[k] }); }
            for (int w = 0; w < Holes; w++)
            {
                if ((open >> w & 1) == 0) continue;
                var cut = new List<Corner>(all.Count + 600);
                for (int i = 0; i + 2 < all.Count; i += 3) Hole(w, all[i], all[i + 1], all[i + 2], cut);
                all = cut;
            }
            return all;
        }
        /// <summary>From where to where the wall goes here, straight through it.</summary>
        private static bool Through(Rip.Shape m, int which, float s, float y, ref float from, ref float to)
        {
            Vector3 at = At(which), along = Along(which), way = Out(which); float lo = 1e9f, hi = -1e9f;
            for (int i = 0; i + 2 < m.Tri.Length; i += 3)
            {
                Vector3 a = m.Pos[m.Tri[i]] - at, b = m.Pos[m.Tri[i + 1]] - at, c = m.Pos[m.Tri[i + 2]] - at;
                float ax = Vector3.Dot(a, along) - s, ay = a.y - y, bx = Vector3.Dot(b, along) - s, by = b.y - y, cx = Vector3.Dot(c, along) - s, cy = c.y - y;
                float u = bx * cy - by * cx, v = cx * ay - cy * ax, w = ax * by - ay * bx, all = u + v + w;
                if (Mathf.Abs(all) < 1e-6f || u * all < 0f || v * all < 0f || w * all < 0f) continue;
                float d = (Vector3.Dot(a, way) * u + Vector3.Dot(b, way) * v + Vector3.Dot(c, way) * w) / all;
                if (Mathf.Abs(d) < 30f) { lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d); }
            }
            if (hi - lo < 1f) return false;
            from = lo; to = hi; return true;
        }
        private static void Face(List<Corner> to, Vector3 a, Vector3 b, Vector3 c, Vector3 front, float grain)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-6f) return;
            if (Vector3.Dot(n, front) < 0f) { var x = b; b = c; c = x; n = -n; }
            n.Normalize();
            foreach (var p in new[] { a, b, c })
                to.Add(new Corner { P = p, N = n, Uv = (Mathf.Abs(n.y) > 0.7f ? new Vector2(p.x, p.z) : Mathf.Abs(n.x) > Mathf.Abs(n.z) ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) * grain });
        }
        private const int Steps = 19, Across = 5;
        /// <summary>The broken inside of the wall on both sides of the hole, and the rubble.</summary>
        private static void Broken(Rip.Shape m, int which, List<Corner> to)
        {
            Vector3 at = At(which), along = Along(which), way = Out(which);
            dice = 845u + (uint)which * 77u;
            var grid = new Vector3[Steps, Across];
            for (int side = -1; side <= 1; side += 2)
            {
                float from = -6f, till = 6f;
                for (int r = 0; r < Steps; r++)
                {
                    int i = r / 2 + 1; float y = r == 0 ? 0f : r == Steps - 1 ? High : r % 2 == 1 ? Mathf.Lerp(r == 1 ? 0f : edgeY[i - 1], edgeY[i], 0.5f) : edgeY[r / 2];
                    float e = Edge(which, side > 0, y);
                    Through(m, which, side * e, Mathf.Clamp(y, 0.4f, High - 0.4f), ref from, ref till);
                    for (int c = 0; c < Across; c++)
                    {
                        float deep = 0f, up = 0f, k = c / (Across - 1f);
                        if (c > 0 && c < Across - 1 && r > 0 && r < Steps - 1) { deep = Roll(-0.6f, 4f); up = Roll(-1.1f, 1.1f); k += Roll(-0.07f, 0.07f); }      // its edges fit the wall, what lies between is rough
                        grid[r, c] = at + along * (side * (e + deep)) + way * Mathf.Lerp(from, till, k) + Vector3.up * (r == 0 ? -1f : y + up);
                    }
                }
                for (int r = 0; r + 1 < Steps; r++)
                    for (int c = 0; c + 1 < Across; c++)
                    {
                        Vector3 a = grid[r, c], b = grid[r, c + 1], d = grid[r + 1, c], e = grid[r + 1, c + 1];
                        if ((r + c) % 2 == 0) { Face(to, a, b, e, along * -side, Grain); Face(to, a, e, d, along * -side, Grain); } else { Face(to, a, b, d, along * -side, Grain); Face(to, b, e, d, along * -side, Grain); }
                    }
            }
            int big = rocks[which];
            for (int i = 0; i < big + 12; i++)                       // big ones at the edges, a few small ones in the middle
            {
                int side = i % 2 == 0 ? 1 : -1; bool small = i >= big; float e = Edge(which, side > 0, 0f), off = small ? Roll(6f, e) : Roll(-2f, 17f);
                float size = small ? Roll(0.7f, 1.7f) : Mathf.Max(1.6f, 8f - off * 0.34f) * Roll(0.6f, 1.1f);
                Rock(to, at + along * (side * (e - off)) + way * Roll(-24f, 20f) + Vector3.up * (size * 0.22f), size);
            }
        }
        private static readonly int[] box = { 0, 1, 3, 2, 4, 6, 7, 5, 0, 4, 5, 1, 2, 3, 7, 6, 0, 2, 6, 4, 1, 5, 7, 3 };
        private static void Rock(List<Corner> to, Vector3 at, float size)
        {
            var q = Quaternion.Euler(Roll(-25f, 25f), Roll(0f, 360f), Roll(-25f, 25f)); var c = new Vector3[8];
            for (int i = 0; i < 8; i++) { float x = Roll(0.32f, 0.62f), y = Roll(0.26f, 0.5f), z = Roll(0.32f, 0.62f); c[i] = at + q * new Vector3((i & 1) != 0 ? x : -x, (i & 2) != 0 ? y : -y, (i & 4) != 0 ? z : -z) * size; }
            for (int f = 0; f < 24; f += 4)
            {
                Vector3 a = c[box[f]], b = c[box[f + 1]], d = c[box[f + 2]], e = c[box[f + 3]], front = (a + b + d + e) * 0.25f - at;
                Face(to, a, b, d, front, Grain); Face(to, a, d, e, front, Grain);
            }
        }
        private static Mesh Shaped(List<Corner> l)
        {
            bool look = Town.HasWall; int n = l.Count;
            var v = new List<Vector3>(n); var no = new List<Vector3>(n); var uv = new List<Vector2>(n); var t = new int[n]; var way = new List<Vector4>(); var col = new List<Color>();
            for (int i = 0; i < n; i++)
            {
                var c = l[i]; t[i] = i; var f = c.N.sqrMagnitude > 1e-6f ? c.N.normalized : Vector3.up;
                if (look)                                            // the new look lies on it in its own way, and has its light on the corners
                {
                    int k = i - i % 3; f = Vector3.Cross(l[k + 1].P - l[k].P, l[k + 2].P - l[k].P).normalized;
                    Town.Lay(c.P, f, out var on, out var w); c.Uv = on; way.Add(w); col.Add(Town.Tint(c.P, f));
                }
                v.Add(c.P); no.Add(f); uv.Add(c.Uv);
            }
            var m = new Mesh { name = "DoggoLeveling_Breach" };
            m.SetVertices(v); m.SetNormals(no); m.SetUVs(0, uv);
            if (look) { m.SetColors(col); m.SetTangents(way); }
            m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        private static void Mine()
        {
            for (int i = 0; i < 2; i++)
            {
                if (mine[i] != null) Object.Destroy(mine[i]);
                if (meshes[i] != null) Object.Destroy(meshes[i]);
                mine[i] = null; meshes[i] = null;
            }
        }
        private static void Draws(GameObject go, bool on) { var r = go != null ? go.GetComponent<Renderer>() : null; if (r != null && r.enabled != on) r.enabled = on; }
        /// <summary>The game's own wall, or the one of the new look: shown or not.</summary>
        private static void Theirs(bool on)
        {
            bool look = Town.HasWall;
            if (look && town == null) town = GameObject.Find("DoggoLeveling_TownWall");
            Draws(town, on);
            Draws(walls, on && !look); Draws(brick, on && !look);
        }
        private static readonly List<GameObject> gate = new List<GameObject>();      // the better map has a gatehouse of its own there
        private static void GateHouse(bool stands)
        {
            if (stands) { foreach (var g in gate) if (g != null) g.SetActive(true); gate.Clear(); return; }
            if (Maps.Here) foreach (var r in Object.FindObjectsOfType<MeshRenderer>())
            {
                if (r.gameObject.name != "DoggoLeveling_Town") continue;
                var c = r.bounds.center - At(Gate);
                if (Mathf.Abs(c.x) < 20f && Mathf.Abs(c.z) < 20f && r.bounds.extents.x < 40f) { gate.Add(r.gameObject); r.gameObject.SetActive(false); }
            }
        }
        private static void Solid(GameObject go, bool on) { var c = go != null ? go.GetComponent<MeshCollider>() : null; if (c != null) c.enabled = on; }

        private static void Build()
        {
            GateHouse(!Is(Gate));
            if (want == 0) { Mine(); made = 0; Theirs(true); Solid(walls, true); Solid(brick, true); return; }
            if (walls == null || brick == null) { walls = GameObject.Find("Walls"); brick = GameObject.Find("Brick"); }
            if (walls == null || brick == null) { Fails("the wall of this map was not found"); return; }
            var l = Whole(shapes[0], want);
            for (int w = 0; w < Holes; w++) if (Is(w)) Broken(shapes[0], w, l);
            Mine();
            dressed = Town.HasWall;
            meshes[0] = Shaped(l); meshes[1] = Shaped(Whole(shapes[1], want));
            mine[0] = Rip.PieceGo(meshes[0], walls, Vector3.zero); mine[1] = Rip.PieceGo(meshes[1], brick, Vector3.zero);
            if (mine[0] == null || mine[1] == null) { Mine(); made = 0; Theirs(true); Solid(walls, true); Solid(brick, true); Fails("the pieces could not be made"); return; }
            for (int i = 0; i < 2; i++) { mine[i].name = i == 0 ? "DoggoLeveling_BreachWall" : "DoggoLeveling_BreachGate"; Rip.Show(mine[i], true); }
            Theirs(false); Solid(walls, false); Solid(brick, false);
            made = want;
        }
        private static void Fails(string why)
        {
            failed = true;
            if (told) return;
            told = true;
            Safe.Log.LogWarning("The wall can't be opened here: " + why);
            Plugin.Show("The wall can't be opened on this computer: " + why + ". The fight is the same");
        }
        /// <summary>I am in the wall right now: it does not shut on me.</summary>
        private static bool InIt()
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.centerEyeAnchor == null) return false;
            var p = pm.centerEyeAnchor.transform.position;
            for (int w = 0; w < Holes; w++) if (Made(w) && !Is(w) && p.y < High + 1f) { var d = p - At(w); if (Mathf.Abs(Vector3.Dot(d, Out(w))) < 16f && Mathf.Abs(Vector3.Dot(d, Along(w))) < Far) return true; }
            return false;
        }

        internal static void Tick()
        {
            if (want == 0 && made == 0) return;
            if (!Map) { Clear(); return; }
            if (Rip.Open) { if (made != 0) { Mine(); made = 0; } return; }      // the Wall Ripper has the wall in his hands
            if (made != 0 && mine[0] == null) { made = 0; next = 0f; }
            if (made != 0 && Time.time > nextLook) { nextLook = Time.time + 0.5f; if (Made(Gate)) GateHouse(false); if (dressed != Town.HasWall) { made = 0; next = 0f; } else Theirs(false); }      // the look of the town came, or went
            if (want == made || failed || Time.time < next) return;
            next = Time.time + 0.1f;
            if (shapes == null)
            {
                Ready();
                if (reading == null || !reading.IsCompleted) return;
                if (reading.IsFaulted || reading.Result[0] == null || reading.Result[1] == null) { string why = reading.IsFaulted ? reading.Exception.InnerException.Message : "the wall was not found in the game's files"; reading = null; Fails(why); return; }
                shapes = reading.Result; reading = null;
            }
            if (InIt()) return;
            Build();
        }

        /// <summary>It breaks: dust, and pieces that fly into the town.</summary>
        private static void Falls(int which)
        {
            Vector3 at = At(which), along = Along(which), way = -Out(which); float wide = which == Gate ? Wide : WideSide;
            Sfx.Play("crash", at + Vector3.up * 20f, 1f, 380f, 0.5f); Sfx.Play("blast", at + Vector3.up * 30f, 1f, 420f, 0.45f); Sfx.Play("rumble", at, 1f, 420f, 0.6f);
            int n = Detail.Much(30);
            for (int i = 0; i < n; i++)
            {
                var p = at + along * (UnityEngine.Random.Range(-0.5f, 0.5f) * wide) + Vector3.up * UnityEngine.Random.Range(3f, 84f);
                Air.Smoke(p, way * UnityEngine.Random.Range(6f, 26f) + Vector3.up * UnityEngine.Random.Range(-4f, 5f), UnityEngine.Random.Range(22f, 40f), UnityEngine.Random.Range(3.5f, 6f), i % 3 == 0 ? new Color32(0x5A, 0x52, 0x4A, 0xB0) : new Color32(0x9A, 0x8E, 0x80, 0xC8));
            }
            n = Detail.Much(22);
            for (int i = 0; i < n; i++)
                Bits.AddBit("brock", at + along * (UnityEngine.Random.Range(-0.5f, 0.5f) * wide) + Vector3.up * UnityEngine.Random.Range(10f, 80f), way * UnityEngine.Random.Range(14f, 48f) + along * UnityEngine.Random.Range(-8f, 8f) + Vector3.up * UnityEngine.Random.Range(0f, 14f), UnityEngine.Random.Range(2.5f, 4f), UnityEngine.Random.Range(2f, 6f), 0.05f, true);
        }
    }
}
