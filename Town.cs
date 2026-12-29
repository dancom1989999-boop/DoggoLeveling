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
        private sealed class Map { internal string Level, Name; internal Swap[] Swaps; internal string[] Ground; internal float[] Tile; internal string Shape, Crystals; internal string[] Hidden; internal Color Fog, Light; }
        private sealed class Was { internal Renderer R; internal Material Old, New; }
        private struct Floor { internal TerrainLayer L; internal Texture2D Pic, Bump; internal Vector2 Size; internal float Shine; }

        private static readonly Map[] maps =
        {
            new Map { Level = "Shiganshina", Name = "Shiganshina", Swaps = Houses(), Shape = "shig_wall.pak",
                Ground = new[] { "Dirt04", "shig_dirt", "grass01", "shig_grass", "cobblestone_floor_03_diff_2k", "shig_cobble", "coast_sand_rocks_02_diff_2k", "shig_dirt", "GrassShigOuter", "shig_grass" }, Tile = new[] { 7f, 6f, 6f, 8f, 7f } },
            new Map { Level = "CrystalCaves", Name = "Crystal Caverns", Crystals = "cave_crystals.pak", Hidden = new[] { "Columns1", "Columns2" }, Fog = new Color(0.20f, 0.36f, 0.52f), Light = new Color(0.50f, 0.60f, 0.75f), Swaps = new[]
                {
                    new Swap { Mat = "Wall", Pic = "cave_rock", Repeat = 23f, Bumps = true }, new Swap { Mat = "Floor", Pic = "cave_floor", Repeat = 6f }, new Swap { Mat = "Brick", Pic = "cave_brick", Repeat = 9f },
                    new Swap { Mat = "Trapdoor", Pic = "cave_planks", Repeat = 5f }, new Swap { Mat = "Wood", Pic = "cave_planks", Repeat = 6f },
                },
                Ground = new[] { "Floor", "cave_floor", "ColumnFloor001", "cave_floor" }, Tile = new[] { 15f, 15f } },
        };
        private static ConfigEntry<bool> look, caveLook;
        private static readonly List<Was> was = new List<Was>();
        private static readonly List<Floor> floors = new List<Floor>();
        private static readonly List<Object> mine = new List<Object>();      // pictures, materials and shapes to throw away again
        private static readonly Dictionary<string, Texture2D> pics = new Dictionary<string, Texture2D>();
        private static Dictionary<string, List<Renderer>> found;
        private static Map on;
        private static int step, tries;
        private static bool done;
        private static float next, began;
        private static string wait;
        private static string level = "", problem = "";
        private static Material wallMat, wallSum;
        private static GameObject wallGo;
        private static readonly List<GameObject> crystals = new List<GameObject>();
        private static readonly List<Renderer> hidden = new List<Renderer>();
        private sealed class Set { internal Renderer R; internal Material[] Old, New; }
        private static readonly List<Set> sets = new List<Set>();            // things with more than one material
        private static Task<List<Mesh4>> crystalTask;
        private static bool lit;
        private static Color oldFog, oldLight;
        private static Renderer oldWall, oldGate;
        private static Task<Mesh4> wallTask;
        private sealed class Mesh4 { internal Vector3 At; internal Vector3[] V, N; internal Vector2[] Uv; internal Vector4[] T; internal Color[] C; internal int[] I; }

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

        internal static void Init()
        {
            look = Plugin.Cfg.Bind("Maps", "NewLook", true, "Shiganshina: our own look for everything that stands there, for you alone. Works on every server.");
            caveLook = Plugin.Cfg.Bind("Maps", "NewCavern", true, "Crystal Caverns: every pillar is a crystal of its own, for you alone. Works on every server.");
        }
        internal static bool Look() => look != null && look.Value;
        internal static bool CaveLook() => caveLook != null && caveLook.Value;
        internal static void SetLook(bool yes) { look.Value = yes; Changed("Shiganshina", yes); }
        internal static void SetCaveLook(bool yes) { caveLook.Value = yes; Changed("Crystal Caverns", yes); }
        private static void Changed(string name, bool yes) { next = 0f; tries = 0; problem = ""; Plugin.Say("The new look of " + name + (yes ? ": on, for you alone" : ": off")); }
        private static string Say(Map m, bool wanted) => on == m ? done ? "You see it now." : "Being painted.." : wanted && problem != "" && Here() == m ? problem : wanted ? "You see it on that map." : "The map is as it always was.";
        internal static string Status() => Say(maps[0], Look());
        internal static string CaveStatus() => Say(maps[1], CaveLook());
        private static bool Wanted(Map m) => m == maps[1] ? CaveLook() : !TownMap.OldHere && (Look() || TownMap.Here);
        internal static bool Up => on != null;

        /// <summary>Asks for all pictures of this map at once.</summary>
        private static void Ready(Map m)
        {
            if (m == null) return;
            var l = new List<string>();
            foreach (var s in m.Swaps) if (s.Repeat > 0f) { l.Add(s.Pic); if (s.Bumps) l.Add(s.Pic + "_n"); } else for (int k = 0; k < s.Kinds; k++) l.Add(s.Pic + k);
            for (int i = 1; i < m.Ground.Length; i += 2) l.Add(m.Ground[i]);
            if (m.Shape != null) { l.Add("shig_wall"); if (TownMap.Here) l.Add("shig_sheet"); }
            if (m.Crystals != null) { l.Add("cave_crystal"); l.Add("cave_glow"); }
            Preload.Ask(l);
        }

        private static Map Here()
        {
            string l = Plugin.Map;
            foreach (var m in maps) if (l.Contains(m.Level)) return m;
            return null;
        }

        private static Texture2D Pic(string name, bool bumps)
        {
            if (pics.TryGetValue(name, out var t)) return t;
            t = Preload.Take(name, bumps);
            if (t != null)
            {
                t.name = "DoggoLeveling_" + name; t.wrapMode = TextureWrapMode.Repeat; t.anisoLevel = 4;
                mine.Add(t);
                return pics[name] = t;
            }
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
            Preload.Keep(name, t, bumps);
            t.Apply(false, true);
            mine.Add(t);
            return pics[name] = t;
        }

        private static string Clean(string n) { int i = n.IndexOf(" (Instance)", StringComparison.Ordinal); return i > 0 ? n.Substring(0, i) : n; }

        /// <summary>Which of two pictures a house gets: always the same one at the same place.</summary>
        private static int Kind(Vector3 p, int kinds) => kinds < 2 ? 0 : (Mathf.FloorToInt(p.x * 0.37f + 0.5f) * 7 + Mathf.FloorToInt(p.z * 0.41f + 0.5f) * 13 & 1023) % kinds;

        /// <summary>One thing at a time, so nothing stutters. True: there is nothing left to do.</summary>
        private static bool Paint()
        {
            if (on.Crystals != null) return Cavern();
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
                    if (Preload.Busy(s.Pic + k)) { wait = s.Pic + k; return false; }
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

        // ---- Crystal Caverns: many things there share one shape with several materials, and every pillar becomes a crystal of its own round the same trunk ----

        private static bool Cavern()
        {
            int k = step++;
            if (k < on.Swaps.Length)
            {
                var s = on.Swaps[k];
                Texture2D t = Pic(s.Pic, false), n = s.Bumps ? Pic(s.Pic + "_n", true) : null;
                if (t == null) return false;
                Material mine_ = null;
                foreach (var r in Object.FindObjectsOfType<MeshRenderer>())
                {
                    var l = r.sharedMaterials;
                    bool any = false;
                    for (int i = 0; i < l.Length; i++)
                    {
                        if (l[i] == null || Clean(l[i].name) != s.Mat) continue;
                        if (mine_ == null)
                        {
                            mine_ = Coat(l[i], s.Mat, t, n);
                            mine_.mainTextureScale = new Vector2(s.Repeat, s.Repeat);
                        }
                        l[i] = mine_;
                        any = true;
                    }
                    if (!any) continue;
                    var set = sets.Find(x => x.R == r);
                    if (set == null) sets.Add(set = new Set { R = r, Old = r.sharedMaterials });
                    r.sharedMaterials = set.New = l;
                }
                return false;
            }
            k -= on.Swaps.Length;
            if (k < on.Ground.Length / 2) { Ground(on.Ground[k * 2], on.Ground[k * 2 + 1], on.Tile[k]); return false; }
            if (crystalTask == null)
            {
                var b = Forest.Bytes(on.Crystals);
                if (b == null || Pic("cave_crystal", false) == null) return true;
                crystalTask = Task.Run(() => ReadCrystals(b));
                return false;
            }
            if (!crystalTask.IsCompleted) return false;
            if (crystalTask.IsFaulted) { Safe.WarnOnce("towncrystals", "the new crystals: " + crystalTask.Exception.InnerException.Message); return true; }
            if (wallMat == null)
            {
                var go = GameObject.Find(on.Hidden[0]);
                var r = go != null ? go.GetComponent<Renderer>() : null;
                var l = r != null ? r.sharedMaterials : null;
                if (l == null || l.Length == 0 || l[l.Length - 1] == null) return true;
                wallMat = Coat(l[l.Length - 1], "Crystal", Pic("cave_crystal", false), null);
                wallMat.mainTextureScale = Vector2.one;
                var glow = Pic("cave_glow", false);
                if (glow != null && wallMat.HasProperty("_EmissionMap")) { wallMat.SetTexture("_EmissionMap", glow); wallMat.SetColor("_EmissionColor", new Color(0.55f, 0.55f, 0.55f)); wallMat.EnableKeyword("_EMISSION"); }
                if (wallMat.HasProperty("_Glossiness")) wallMat.SetFloat("_Glossiness", 0.7f);
                return false;
            }
            var all = crystalTask.Result;
            for (int i = 0; i < 4 && crystals.Count < all.Count; i++)
            {
                var m = all[crystals.Count];
                var mesh = new Mesh { name = "DoggoLeveling_Crystals", vertices = m.V, normals = m.N, uv = m.Uv, triangles = m.I };
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                mine.Add(mesh);
                var go = new GameObject("DoggoLeveling_Crystals") { hideFlags = HideFlags.DontSave };
                go.transform.position = m.At;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = wallMat;
                r.enabled = false;                           // all of them at once, when the last one is there
                crystals.Add(go);
            }
            if (crystals.Count < all.Count) return false;
            foreach (var g in crystals) g.GetComponent<Renderer>().enabled = true;
            foreach (var h in on.Hidden)
            {
                var go = GameObject.Find(h);
                var r = go != null ? go.GetComponent<Renderer>() : null;
                if (r != null) { hidden.Add(r); r.enabled = false; }
            }
            oldFog = RenderSettings.fogColor; oldLight = RenderSettings.ambientLight; lit = true;
            RenderSettings.fogColor = on.Fog; RenderSettings.ambientLight = on.Light;
            return true;
        }

        /// <summary>A copy of a material of the game with our picture and our bumps (or none).</summary>
        private static Material Coat(Material like, string name, Texture2D pic, Texture2D bumps)
        {
            var m = new Material(like) { name = "DoggoLeveling_" + name, mainTexture = pic };
            if (m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", bumps);
                if (bumps != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            }
            if (bumps == null && name != "Crystal" && m.HasProperty("_Glossiness")) { m.SetFloat("_Glossiness", 0.05f); if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 0.05f); m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A"); }
            mine.Add(m);
            return m;
        }

        /// <summary>The pieces: how many, then place and corners of each, then for each x, y, z and the picture, first all low halves and then all high halves.</summary>
        private static List<Mesh4> ReadCrystals(byte[] pak)
        {
            var packed = new byte[pak.Length - 4];
            Buffer.BlockCopy(pak, 4, packed, 0, packed.Length);
            var raw = Inflater.All(packed, BitConverter.ToInt32(pak, 0));
            int many = BitConverter.ToInt32(raw, 0), at = 4 + many * 16;
            var all = new List<Mesh4>();
            for (int g = 0; g < many; g++)
            {
                int h = 4 + g * 16, n = BitConverter.ToInt32(raw, h + 12), half = n * 5;
                var m = new Mesh4 { At = new Vector3(BitConverter.ToSingle(raw, h), BitConverter.ToSingle(raw, h + 4), BitConverter.ToSingle(raw, h + 8)), V = new Vector3[n], N = new Vector3[n], Uv = new Vector2[n], I = new int[n] };
                int start = at;
                float Get(int part, int i) => (short)(raw[start + part * n + i] | raw[start + half + part * n + i] << 8);
                for (int i = 0; i < n; i++)
                {
                    m.V[i] = new Vector3(Get(0, i), Get(1, i), Get(2, i)) / 256f;
                    m.Uv[i] = new Vector2(Get(3, i), Get(4, i)) / 2048f;
                    m.I[i] = i;
                }
                for (int i = 0; i + 2 < n; i += 3) m.N[i] = m.N[i + 1] = m.N[i + 2] = Vector3.Cross(m.V[i + 1] - m.V[i], m.V[i + 2] - m.V[i]).normalized;
                all.Add(m);
                at += n * 10;
            }
            return all;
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

        /// <summary>The game paints its light on its own things only. So ours have it on their corners: the sun stands nearly above, and what looks to the side gets less. Half as bright as meant (Forest.Solid).</summary>
        internal static Color Tint(Vector3 p, Vector3 n)
        {
            float v = 0.68f + 0.10f * n.y + 0.07f * n.x + 0.05f * n.z + 0.27f * Mathf.Max(0f, n.y * 0.985f - n.x * 0.11f - n.z * 0.13f) - 0.16f * Mathf.Clamp01(1f - p.y / 26f);
            // stains of rain and moss, never twice the same
            float w = Mathf.Sin(p.x * 0.071f + p.z * 0.043f + 1.3f * Mathf.Sin(p.z * 0.031f)) + Mathf.Sin(p.z * 0.089f - p.x * 0.037f + 1.7f * Mathf.Sin(p.x * 0.023f)), q = Mathf.Sin(p.x * 0.19f + p.z * 0.23f + p.y * 0.11f);
            v *= 1f + 0.055f * w + 0.045f * q;
            float g = Mathf.Clamp01(0.35f * Mathf.Sin(p.x * 0.047f - p.z * 0.059f + 2f) + 0.25f * q + 0.35f - p.y / 60f) * 0.30f;
            return new Color(v * 0.5f * (1f - 0.24f * g), v * 0.495f, v * 0.485f * (1f - 0.30f * g), 1f);
        }

        private static Mesh4 ReadWall(byte[] pak)
        {
            var packed = new byte[pak.Length - 4];
            Buffer.BlockCopy(pak, 4, packed, 0, packed.Length);
            var raw = Inflater.All(packed, BitConverter.ToInt32(pak, 0));
            int n = raw.Length / 6;
            var m = new Mesh4 { V = new Vector3[n], N = new Vector3[n], Uv = new Vector2[n], T = new Vector4[n], C = new Color[n], I = new int[n] };
            for (int i = 0; i < n; i++)
            {
                m.V[i] = new Vector3(BitConverter.ToInt16(raw, i * 6), BitConverter.ToInt16(raw, i * 6 + 2), BitConverter.ToInt16(raw, i * 6 + 4)) / 64f;
                m.I[i] = i;
            }
            for (int i = 0; i + 2 < n; i += 3)
            {
                var f = Vector3.Cross(m.V[i + 1] - m.V[i], m.V[i + 2] - m.V[i]).normalized;
                for (int k = i; k < i + 3; k++) { m.N[k] = f; Lay(m.V[k], f, out m.Uv[k], out m.T[k]); m.C[k] = Tint(m.V[k], f); }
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
            wallSum = Forest.Solid("TownWall", Pic("shig_wall", false), Color.white, true, 2000, null);
            if (wallSum != null) mesh.colors = m.C;
            else wallMat = new Material(oldGate.sharedMaterial) { name = "DoggoLeveling_TownWall", mainTexture = Pic("shig_wall", false), mainTextureScale = Vector2.one, color = new Color(0.66f, 0.65f, 0.62f) };
            mesh.UploadMeshData(true);
            mine.Add(mesh);
            if (wallMat != null) mine.Add(wallMat);
            wallGo = new GameObject("DoggoLeveling_TownWall") { hideFlags = HideFlags.DontSave };
            wallGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var draw = wallGo.AddComponent<MeshRenderer>();
            if (wallSum != null) { Forest.Layers(draw, wallSum, true); wallMat = draw.sharedMaterial; } else draw.sharedMaterial = wallMat;
            Watch();
            return true;
        }

        /// <summary>The game's wall is not drawn while ours is. While the Wall Ripper has it in pieces, his pieces are drawn instead (Dress).</summary>
        internal static void Watch()
        {
            if (wallGo == null) return;
            if (wallSum != null && wallMat != null) { var c = Dim; if (wallMat.color != c) wallMat.color = c; }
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
        /// <summary>The light of the day, or of the night of the Wall Ripper, for what has its light on its corners.</summary>
        internal static Color Dim => Night.Up ? new Color(0.62f, 0.68f, 0.92f, 1f) : new Color(2f, 2f, 2f, 1f);

        private static void Down()
        {
            foreach (var w in was) if (w.R != null && w.R.sharedMaterial == w.New) w.R.sharedMaterial = w.Old;
            foreach (var f in floors) if (f.L != null) { f.L.diffuseTexture = f.Pic; f.L.normalMapTexture = f.Bump; f.L.tileSize = f.Size; f.L.smoothness = f.Shine; }
            foreach (var x in sets) if (x.R != null && x.New != null && x.R.sharedMaterials.Length == x.Old.Length) x.R.sharedMaterials = x.Old;
            foreach (var g in crystals) if (g != null) Object.Destroy(g);
            foreach (var h in hidden) if (h != null) { h.enabled = true; }
            if (lit && hidden.Count > 0 && hidden[0] != null) { if (RenderSettings.fogColor == on.Fog) RenderSettings.fogColor = oldFog; if (RenderSettings.ambientLight == on.Light) RenderSettings.ambientLight = oldLight; }      // a new map has its own light already
            sets.Clear(); crystals.Clear(); hidden.Clear(); crystalTask = null; lit = false;
            if (wallGo != null) Object.Destroy(wallGo);
            if (wallSum != null) Forest.Drop(wallSum);
            wallSum = null;
            if (oldWall != null) oldWall.enabled = true;
            if (oldGate != null) oldGate.enabled = true;
            foreach (var o in mine) if (o != null) Object.Destroy(o);
            was.Clear(); floors.Clear(); mine.Clear(); pics.Clear();
            wallGo = null; wallMat = null; oldWall = oldGate = null; wallTask = null; found = null; on = null; step = 0; done = false;
        }

        internal static void Tick()
        {
            if (level != Plugin.Map) { level = Plugin.Map; Down(); tries = 0; problem = ""; next = Time.unscaledTime + 0.2f; began = Time.unscaledTime; var m = Here(); if (m != null && Wanted(m)) Ready(m); }
            if (Time.unscaledTime < next) return;
            var want = Here();
            if (want != null && !Wanted(want)) want = null;
            if (want != null && on == null && tries == 0) Ready(want);
            if (on != null && want != on) { if (Rip.Open) return; Down(); }          // not while the wall is in pieces
            if (want == null) { next = Time.unscaledTime + 0.5f; return; }
            if (done) { next = Time.unscaledTime + 0.3f; Watch(); return; }
            var pm = PlayerManager.instance;
            if (tries > 2 || Rip.Open || pm == null || pm.player == null) { next = Time.unscaledTime + 1f; return; }
            next = 0f;
            try
            {
                on = want;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                float most = Time.unscaledTime - began < 6f ? 14f : 5f;      // while the map is just there nobody minds, later nothing may stutter
                do
                {
                    if (wait != null && Preload.Busy(wait)) return;
                    if (Paint()) { done = true; found = null; pics.Clear(); Preload.Forget(); break; }
                }
                while (clock.ElapsedMilliseconds < most);
            }
            catch (Exception e) { Safe.WarnOnce("town", "the new look of the map: " + e); Down(); tries++; problem = "It could not be painted here: " + e.Message; next = Time.unscaledTime + 3f; }
        }
    }
}
