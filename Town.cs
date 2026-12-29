// The new look of the maps Shiganshina and Crystal Caverns: new pictures for everything that stands there, made by us (tools/map of the Quest version).
// Only what you see changes, and only for you: every shape you walk on, hook or break stays the game's own. So it works on every server and with every boss,
// also while the Wall Ripper tears the wall and throws the houses: he takes them as they are. The same as town.c of the Quest version.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AoQShared;
using BepInEx.Configuration;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Town
    {
        /// <summary>A material of the game, our picture for it, and how often it repeats (0 = as before). Kinds: more than one picture, a house gets one by its place.</summary>
        private sealed class Swap { internal string Mat, Pic; internal float Repeat; internal int Kinds = 1; internal bool Bumps; }
        private sealed class Map { internal string Level, Name; internal Swap[] Swaps; internal string[] Ground; internal float[] Tile; internal string Shape; }
        private sealed class Was { internal Renderer R; internal Material Old, New; }
        private struct Floor { internal TerrainLayer L; internal Texture2D Pic, Bump; internal Vector2 Size; internal float Shine; }

        private static readonly Map[] maps =
        {
            new Map { Level = "Shiganshina", Name = "Shiganshina", Swaps = Houses(), Shape = "shig_wall.pak",
                Ground = new[] { "Dirt04", "shig_dirt", "grass01", "shig_grass", "cobblestone_floor_03_diff_2k", "shig_cobble", "coast_sand_rocks_02_diff_2k", "shig_dirt", "GrassShigOuter", "shig_grass" }, Tile = new[] { 7f, 6f, 6f, 8f, 7f } },
        };
        private static ConfigEntry<bool> look;
        private static readonly List<Was> was = new List<Was>();
        private static readonly List<Floor> floors = new List<Floor>();
        private static readonly List<Object> mine = new List<Object>();      // pictures, materials and shapes to throw away again
        private static readonly Dictionary<string, Texture2D> pics = new Dictionary<string, Texture2D>();
        private static Dictionary<string, List<Renderer>> found;
        private static Map on;
        private static int step, tries;
        private static bool done;
        private static float next;
        private static string level = "", problem = "";
        private static Material wallMat;
        private static GameObject wallGo;
        private static Renderer oldWall, oldGate;
        private static Task<Mesh4> wallTask;
        private sealed class Mesh4 { internal Vector3[] V, N; internal Vector2[] Uv; internal Vector4[] T; internal int[] I; }

        private static Swap[] Houses()
        {
            var l = new List<Swap>();
            foreach (var n in new[] { "01", "02", "03", "05", "06", "07", "09", "10", "11" }) l.Add(new Swap { Mat = "House_" + n + "_LOD1", Pic = "shig_house" + n + "_", Kinds = 2 });
            foreach (var n in new[] { "04", "08", "13" }) l.Add(new Swap { Mat = "House_" + n + "_LOD1", Pic = "shig_house" + n + "_" });
            l.Add(new Swap { Mat = "Castle", Pic = "shig_castle_" });
            l.Add(new Swap { Mat = "Bridge", Pic = "shig_bridge_" });
            l.Add(new Swap { Mat = "Tower2", Pic = "shig_tower_" });
            return l.ToArray();
        }

        internal static void Init() => look = Plugin.Cfg.Bind("Maps", "NewLook", true, "Shiganshina: our own pictures for the houses, the wall, the castle, the bridges and the ground, for you alone. Works on every server.");
        internal static bool Look() => look != null && look.Value;
        internal static void SetLook(bool yes) { look.Value = yes; next = 0f; tries = 0; problem = ""; Plugin.Say(yes ? "The new look of Shiganshina: on, for you alone" : "The new look of Shiganshina: off"); }
        internal static string Status() => on != null ? done ? "You see it now." : "Being painted.." : problem != "" ? problem : Look() ? "You see it in Shiganshina." : "The map is as it always was.";
        internal static bool Up => on != null;

        private static Map Here()
        {
            string l = Plugin.Map;
            foreach (var m in maps) if (l.Contains(m.Level)) return m;
            return null;
        }

        private static Texture2D Pic(string name, bool bumps)
        {
            if (pics.TryGetValue(name, out var t)) return t;
            var b = Forest.Bytes(name + ".jpg");
            if (b == null) { pics[name] = null; return null; }
            t = new Texture2D(2, 2, bumps ? TextureFormat.RGBA32 : TextureFormat.RGB24, true, bumps) { name = "DoggoLeveling_" + name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            if (!t.LoadImage(b, false)) { Object.Destroy(t); pics[name] = null; return null; }
            if (bumps)                                       // the way the game's shader wants bumps on a PC: left and right in the alpha
            {
                var p = t.GetPixels32();
                for (int i = 0; i < p.Length; i++) { var c = p[i]; p[i] = new Color32(255, c.g, 255, c.r); }
                var u = new Texture2D(t.width, t.height, TextureFormat.RGBA32, true, true) { name = t.name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
                u.SetPixels32(p);
                Object.Destroy(t);
                t = u;
            }
            t.Compress(false);
            t.Apply(true, true);
            mine.Add(t);
            return pics[name] = t;
        }

        private static string Clean(string n) { int i = n.IndexOf(" (Instance)", StringComparison.Ordinal); return i > 0 ? n.Substring(0, i) : n; }

        /// <summary>Which of two pictures a house gets: always the same one at the same place.</summary>
        private static int Kind(Vector3 p, int kinds) => kinds < 2 ? 0 : (Mathf.FloorToInt(p.x * 0.37f + 0.5f) * 7 + Mathf.FloorToInt(p.z * 0.41f + 0.5f) * 13 & 1023) % kinds;

        /// <summary>One thing at a time, so nothing stutters. True: there is nothing left to do.</summary>
        private static bool Paint()
        {
            if (found == null)
            {
                found = new Dictionary<string, List<Renderer>>();
                foreach (var r in Object.FindObjectsOfType<MeshRenderer>())
                {
                    var m = r.sharedMaterial;
                    if (m == null) continue;
                    string n = Clean(m.name);
                    if (n.StartsWith("DoggoLeveling", StringComparison.Ordinal)) continue;
                    if (!found.TryGetValue(n, out var l)) found[n] = l = new List<Renderer>();
                    l.Add(r);
                }
                return false;
            }
            int all = 0;
            foreach (var s in on.Swaps)
                for (int k = 0; k < s.Kinds; k++)
                {
                    if (all++ != step) continue;
                    step++;
                    if (!found.TryGetValue(s.Mat, out var l) || l.Count == 0) return false;
                    var t = Pic(s.Pic + k, false);
                    if (t == null) { Safe.WarnOnce("town" + s.Pic + k, "the new look: the picture " + s.Pic + k + " is missing"); return false; }
                    Material old = l[0] != null ? l[0].sharedMaterial : null, m = null;
                    foreach (var r in l)
                    {
                        if (r == null || Kind(r.transform.position, s.Kinds) != k) continue;
                        if (m == null)
                        {
                            foreach (var w in was) if (w.R == r) old = w.Old;
                            m = new Material(r.sharedMaterial) { name = "DoggoLeveling_" + s.Mat + k, mainTexture = t };
                            mine.Add(m);
                        }
                        was.Add(new Was { R = r, Old = r.sharedMaterial, New = m });
                        r.sharedMaterial = m;
                    }
                    return false;
                }
            int g = step - all;
            if (g < on.Ground.Length / 2)
            {
                step++;
                Ground(on.Ground[g * 2], on.Ground[g * 2 + 1], on.Tile[g]);
                return false;
            }
            return g > on.Ground.Length / 2 || Wall();
        }

        private static void Ground(string old, string name, float size)
        {
            foreach (var t in Object.FindObjectsOfType<Terrain>())
            {
                var layers = t.terrainData != null ? t.terrainData.terrainLayers : null;
                if (layers == null) continue;
                foreach (var l in layers)
                {
                    if (l == null || l.diffuseTexture == null || l.diffuseTexture.name != old) continue;
                    var p = Pic(name, false);
                    if (p == null) return;
                    floors.Add(new Floor { L = l, Pic = l.diffuseTexture, Bump = l.normalMapTexture, Size = l.tileSize, Shine = l.smoothness });
                    l.diffuseTexture = p;
                    l.normalMapTexture = null;
                    l.smoothness = 0f;
                    l.tileSize = new Vector2(size, size);
                }
            }
        }

        // ---- the wall: the game's picture lies on it in all directions, ours has stones, so it gets a new way to lie on it ----

        private const float Across = 28f, Turn = 55f, Round = 392f;      // how much wall one picture covers; the wall is straight up to there, then a half circle this wide

        /// <summary>The same shape, but every corner knows where it is in the picture of the wall: along the wall, and up.</summary>
        internal static void Lay(Vector3 p, Vector3 n, out Vector2 uv, out Vector4 along)
        {
            if (Mathf.Abs(n.y) > 0.7f) { uv = new Vector2(p.x / Across, p.z / Across); along = new Vector4(1f, 0f, 0f, 1f); return; }
            var t = new Vector3(-n.z, 0f, n.x).normalized;
            float s;
            Vector3 way;
            if (p.z <= Turn) { way = Mathf.Abs(n.x) > 0.7f ? Vector3.forward : Vector3.right; s = way.x > 0f ? p.x : p.z; }
            else
            {
                float a = Mathf.Atan2(p.x, p.z - Turn);
                way = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a));
                if (Mathf.Abs(Vector3.Dot(way, t)) > 0.6f) s = a * Round; else { way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); s = new Vector2(p.x, p.z - Turn).magnitude; }
            }
            uv = new Vector2(s / Across, p.y / Across);
            along = new Vector4(way.x, 0f, way.z, Vector3.Dot(Vector3.Cross(n, way), Vector3.up) >= 0f ? 1f : -1f);
        }

        private static Mesh4 ReadWall(byte[] pak)
        {
            var packed = new byte[pak.Length - 4];
            Buffer.BlockCopy(pak, 4, packed, 0, packed.Length);
            var raw = Inflater.All(packed, BitConverter.ToInt32(pak, 0));
            int n = raw.Length / 6;
            var m = new Mesh4 { V = new Vector3[n], N = new Vector3[n], Uv = new Vector2[n], T = new Vector4[n], I = new int[n] };
            for (int i = 0; i < n; i++)
            {
                m.V[i] = new Vector3(BitConverter.ToInt16(raw, i * 6), BitConverter.ToInt16(raw, i * 6 + 2), BitConverter.ToInt16(raw, i * 6 + 4)) / 64f;
                m.I[i] = i;
            }
            for (int i = 0; i + 2 < n; i += 3)
            {
                var f = Vector3.Cross(m.V[i + 1] - m.V[i], m.V[i + 2] - m.V[i]).normalized;
                for (int k = i; k < i + 3; k++) { m.N[k] = f; Lay(m.V[k], f, out m.Uv[k], out m.T[k]); }
            }
            return m;
        }

        private static bool Wall()
        {
            if (on.Shape == null) return true;
            if (wallTask == null)
            {
                var b = Forest.Bytes(on.Shape);
                if (b == null || Pic("shig_wall", false) == null) return true;
                wallTask = Task.Run(() => ReadWall(b));
                return false;
            }
            if (!wallTask.IsCompleted) return false;
            if (wallTask.IsFaulted) { Safe.WarnOnce("townwall", "the new wall: " + wallTask.Exception.InnerException.Message); return true; }
            GameObject w = GameObject.Find("Walls"), g = GameObject.Find("Brick");
            oldWall = w != null ? w.GetComponent<Renderer>() : null; oldGate = g != null ? g.GetComponent<Renderer>() : null;
            if (oldWall == null || oldGate == null) return true;
            var m = wallTask.Result;
            var mesh = new Mesh { name = "DoggoLeveling_TownWall", vertices = m.V, normals = m.N, uv = m.Uv, tangents = m.T, triangles = m.I };
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            wallMat = new Material(oldGate.sharedMaterial) { name = "DoggoLeveling_TownWall", mainTexture = Pic("shig_wall", false), mainTextureScale = Vector2.one, color = new Color(0.86f, 0.85f, 0.83f) };      // the gate's material is the one that knows bumps
            var bumps = Pic("shig_wall_n", true);
            if (bumps != null && wallMat.HasProperty("_BumpMap")) { wallMat.SetTexture("_BumpMap", bumps); wallMat.SetTextureScale("_BumpMap", Vector2.one); wallMat.SetFloat("_BumpScale", 1f); wallMat.EnableKeyword("_NORMALMAP"); }
            if (wallMat.HasProperty("_Glossiness")) wallMat.SetFloat("_Glossiness", 0.05f);
            mine.Add(mesh); mine.Add(wallMat);
            wallGo = new GameObject("DoggoLeveling_TownWall") { hideFlags = HideFlags.DontSave };
            wallGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            wallGo.AddComponent<MeshRenderer>().sharedMaterial = wallMat;
            Watch();
            return true;
        }

        /// <summary>The game's wall is not drawn while ours is. While the Wall Ripper has it in pieces, his pieces are drawn instead (Dress).</summary>
        internal static void Watch()
        {
            if (wallGo == null) return;
            bool torn = Rip.Open;
            if (wallGo.activeSelf == torn) wallGo.SetActive(!torn);
            if (oldWall != null && oldWall.enabled) oldWall.enabled = false;
            if (oldGate != null && oldGate.enabled) oldGate.enabled = false;
        }

        /// <summary>A piece of the wall for the Wall Ripper. False: the look is off, it stays as it is.</summary>
        internal static bool Dress(GameObject piece)
        {
            var r = wallGo != null && piece != null ? piece.GetComponent<Renderer>() : null;
            if (r == null) return false;
            r.sharedMaterial = wallMat;
            r.enabled = true;
            return true;
        }
        internal static bool HasWall => wallGo != null;

        private static void Down()
        {
            foreach (var w in was) if (w.R != null && w.R.sharedMaterial == w.New) w.R.sharedMaterial = w.Old;
            foreach (var f in floors) if (f.L != null) { f.L.diffuseTexture = f.Pic; f.L.normalMapTexture = f.Bump; f.L.tileSize = f.Size; f.L.smoothness = f.Shine; }
            if (wallGo != null) Object.Destroy(wallGo);
            if (oldWall != null) oldWall.enabled = true;
            if (oldGate != null) oldGate.enabled = true;
            foreach (var o in mine) if (o != null) Object.Destroy(o);
            was.Clear(); floors.Clear(); mine.Clear(); pics.Clear();
            wallGo = null; wallMat = null; oldWall = oldGate = null; wallTask = null; found = null; on = null; step = 0; done = false;
        }

        internal static void Tick()
        {
            if (level != Plugin.Map) { level = Plugin.Map; Down(); tries = 0; problem = ""; next = Time.unscaledTime + 1.5f; }
            if (Time.unscaledTime < next) return;
            var want = Look() ? Here() : null;
            if (on != null && want != on) { if (Rip.Open) return; Down(); }          // not while the wall is in pieces
            if (want == null) { next = Time.unscaledTime + 0.5f; return; }
            if (done) { next = Time.unscaledTime + 0.3f; Watch(); return; }
            var pm = PlayerManager.instance;
            if (tries > 2 || Rip.Open || pm == null || pm.player == null) { next = Time.unscaledTime + 1f; return; }
            next = Time.unscaledTime + 0.06f;
            try { on = want; if (Paint()) { done = true; found = null; pics.Clear(); } }
            catch (Exception e) { Safe.WarnOnce("town", "the new look of the map: " + e); Down(); tries++; problem = "It could not be painted here: " + e.Message; next = Time.unscaledTime + 3f; }
        }
    }
}
