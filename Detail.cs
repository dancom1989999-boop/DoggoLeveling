// The graphics levels, from Worse to The best. Good is how everything looked before there were levels.
// Lower: fewer sides, small parts left out, fewer pieces of dust. Higher: rounder shapes, soft edges, fur, leaves and spikes on the bosses and
// monsters, stone and wood on the walls of the arenas, things lying around, and torches that give light. If you want, the game's own
// graphics (shadows, sharpness, how far away things are shown well) go along.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Detail
    {
        internal static readonly string[] Names = { "Worse", "Bad", "Fair", "Good", "Very good", "The best" };
        internal static readonly string[] About =
        {
            "For a slow PC: rough shapes, no small parts, almost no dust, no shadows.",
            "Rough shapes, few small parts and little dust.",
            "A bit simpler than normal.",
            "How it always looked.",
            "Rounder shapes with soft edges, fur, leaves and spikes, stone and wood on the walls.",
            "Everything on, twice as much of it, and torches that light up the room. For a fast PC."
        };
        internal const int Good = 3;

        private static ConfigEntry<string> level;
        internal static ConfigEntry<bool> GameToo;

        internal static int Level { get { int i = level != null ? Array.IndexOf(Names, level.Value) : Good; return i < 0 ? Good : i; } }
        internal static bool Fancy => Level > Good;

        internal static void Init()
        {
            level = Plugin.Cfg.Bind("Graphics", "Level", Names[Good], new ConfigDescription("How good this mod's maps, bosses and monsters look.", new AcceptableValueList<string>(Names)));
            GameToo = Plugin.Cfg.Bind("Graphics", "GameToo", true, "The graphics level also changes the game's own shadows, sharpness and distance.");
            GameToo.SettingChanged += (s, e) => Game();
            Game();
        }

        internal static void Set(int i)
        {
            if (level == null || i < 0 || i >= Names.Length || i == Level) return;
            level.Value = Names[i];
            parts.Clear();
            Pets.Redo();
            Beasts.Redo();
            Frost.Redo();
            Dungeon.Rebuild();
            Arms.Rebuild();
            Gym.Redo();
            Game();
            Plugin.Say("Graphics: " + Names[i]);
        }

        // ---- the game's own graphics ----

        private static bool kept;
        private static int aa, textures, lights, cascades;
        private static float lod, far, eyes;
        private static ShadowQuality shadows;
        private static ShadowResolution sharp;
        private static AnisotropicFiltering slanted;

        /// <summary>Also after each new level.</summary>
        internal static void Game()
        {
            int i = GameToo != null && GameToo.Value ? Level : Good;
            if (!kept)
            {
                if (i == Good) return;                   // nothing was ever changed
                kept = true;
                aa = QualitySettings.antiAliasing; textures = QualitySettings.masterTextureLimit; lights = QualitySettings.pixelLightCount; cascades = QualitySettings.shadowCascades;
                lod = QualitySettings.lodBias; far = QualitySettings.shadowDistance; shadows = QualitySettings.shadows; sharp = QualitySettings.shadowResolution; slanted = QualitySettings.anisotropicFiltering;
                eyes = UnityEngine.XR.XRSettings.eyeTextureResolutionScale;
            }
            QualitySettings.antiAliasing = i == Good ? aa : new[] { 0, 0, 2, 0, Mathf.Max(aa, 4), 8 }[i];
            QualitySettings.masterTextureLimit = i == Good ? textures : new[] { 2, 1, textures, 0, 0, 0 }[i];
            QualitySettings.pixelLightCount = i == Good ? lights : new[] { 0, 1, lights, 0, lights + 1, lights + 3 }[i];
            QualitySettings.lodBias = lod * new[] { 0.5f, 0.7f, 0.85f, 1f, 1.5f, 2.5f }[i];
            QualitySettings.shadowDistance = far * new[] { 0.3f, 0.5f, 0.75f, 1f, 1.5f, 2.2f }[i];
            QualitySettings.shadows = i == 0 ? ShadowQuality.Disable : i == 1 && shadows != ShadowQuality.Disable ? ShadowQuality.HardOnly : i == 5 ? ShadowQuality.All : shadows;
            QualitySettings.shadowResolution = i == 5 ? ShadowResolution.VeryHigh : i == 4 ? ShadowResolution.High : i < 2 ? ShadowResolution.Low : sharp;
            QualitySettings.shadowCascades = i == 5 ? 4 : i < 2 ? 1 : cascades;
            QualitySettings.anisotropicFiltering = i > Good ? AnisotropicFiltering.ForceEnable : i < 2 ? AnisotropicFiltering.Disable : slanted;
            UnityEngine.XR.XRSettings.eyeTextureResolutionScale = eyes * new[] { 0.65f, 0.8f, 0.9f, 1f, 1.1f, 1.25f }[i];
            if (i == Good) kept = false;                 // from here on the game's own settings count again
        }

        // ---- shapes ----

        /// <summary>How many sides a ball or a cone has.</summary>
        internal static int Around(bool cone, bool fine)
        {
            int i = Level;
            if (i == Good) return fine ? 16 : 14;
            return cone ? new[] { 4, 6, 9, 0, 20, 28 }[i] : new[] { 5, 7, 10, 0, 20, 30 }[i];
        }

        /// <summary>And from top to bottom, for a ball.</summary>
        internal static int Rings(bool fine)
        {
            int i = Level;
            return i == Good ? fine ? 12 : 10 : new[] { 4, 5, 7, 0, 14, 20 }[i];
        }

        internal static int MostBits => new[] { 15, 30, 50, 70, 110, 170 }[Level];
        /// <summary>So many pieces fly around instead of n.</summary>
        internal static int Much(int n) => Mathf.Max(1, Mathf.RoundToInt(n * new[] { 0.3f, 0.5f, 0.8f, 1f, 1.4f, 2f }[Level]));

        internal static void Dress(Renderer r) { if (Level < 2) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }

        private static readonly Dictionary<string, List<Pet.Part>> parts = new Dictionary<string, List<Pet.Part>>();

        private static readonly Dictionary<string, string> skins = new Dictionary<string, string>
        {
            { "monkey", "fur" }, { "spider", "hair" }, { "jtree", "leaf" }, { "trunk", "leaf" }, { "roc", "feather" }, { "goblin", "wart" }, { "chief", "wart" },
            { "wyrmseg", "spike" }, { "wyrmarm", "spike" }, { "wyrmtail", "spike" }, { "wyrmhead", "spike" }, { "slime", "drop" }
        };

        /// <summary>What a model is made of at this level: without its smallest parts, or with more of them.</summary>
        internal static List<Pet.Part> Parts(Pet pet)
        {
            if (Level == Good) return pet.Parts;
            if (parts.TryGetValue(pet.Id, out var l)) return l;
            float size = 0.01f;
            foreach (var p in pet.Parts) size = Mathf.Max(size, Mathf.Max(Mathf.Abs(p.At.x) + p.Size.x, Mathf.Max(Mathf.Abs(p.At.y) + p.Size.y, Mathf.Abs(p.At.z) + p.Size.z)));
            l = new List<Pet.Part>(pet.Parts);
            if (Level < Good)
            {
                float least = size * new[] { 0.035f, 0.022f, 0.012f }[Level];
                l.RemoveAll(p => Mathf.Max(p.Size.x, Mathf.Max(p.Size.y, p.Size.z)) < (Bright(p.Colour) ? least * 0.35f : least));      // weak spots and eyes have bright colours and stay
                if (l.Count == 0) l = pet.Parts;
            }
            else if (skins.TryGetValue(pet.Id, out string skin)) Grow(pet, l, size, skin);
            return parts[pet.Id] = l;
        }

        private static bool Bright(int c)
        {
            int r = c >> 16 & 255, g = c >> 8 & 255, b = c & 255;
            return Mathf.Max(r, Mathf.Max(g, b)) - Mathf.Min(r, Mathf.Min(g, b)) > 110;
        }

        /// <summary>Fur, hairs, leaves, spikes... all over the big round parts. The same ones each time.</summary>
        private static void Grow(Pet pet, List<Pet.Part> l, float size, string skin)
        {
            var dice = new System.Random(pet.Id.Length * 7919 + pet.Id[0]);
            float R() => (float)dice.NextDouble();
            int left = Level == 5 ? 460 : 170;
            foreach (var p in pet.Parts)
            {
                float big = Mathf.Max(p.Size.x, Mathf.Max(p.Size.y, p.Size.z));
                bool green = ((p.Colour >> 8) & 255) > ((p.Colour >> 16) & 255) + 20;
                if (p.Shape != 's' || big < size * 0.09f || (skin == "leaf" || skin == "wart") && !green || skin == "leaf" && p.Size.y > p.Size.x || skin == "fur" && (p.Colour >> 16 & 255) > 150) continue;
                int n = Mathf.RoundToInt((Level == 5 ? 26 : 10) * Mathf.Clamp(big / size * 4f, 0.4f, 2f));
                var turn = Quaternion.Euler(p.Turn);
                for (int i = 0; i < n && left > 0; i++, left--)
                {
                    float a = R() * Mathf.PI * 2f, up = R() * 1.7f - 0.7f, flat = Mathf.Sqrt(Mathf.Max(0f, 1f - up * up));
                    var u = new Vector3(Mathf.Cos(a) * flat, up, Mathf.Sin(a) * flat);
                    Vector3 way = (turn * new Vector3(u.x / p.Size.x, u.y / p.Size.y, u.z / p.Size.z)).normalized, at = p.At + turn * Vector3.Scale(u, p.Size) * 0.98f;
                    float k = 0.75f + R() * 0.5f;
                    var one = new Pet.Part { Group = p.Group, Colour = p.Colour, Coarse = true, At = at, Shape = 'c' };
                    if (skin == "fur") { way = (way + Vector3.down * 0.8f + Vector3.back * 0.2f).normalized; one.Size = new Vector3(0.011f, 0.03f, 0.011f) * (size * k); }
                    else if (skin == "hair") { way = (way + Vector3.back * 0.3f).normalized; one.Size = new Vector3(0.004f, 0.028f, 0.004f) * (size * k); }
                    else if (skin == "spike") one.Size = new Vector3(0.018f, 0.045f, 0.018f) * (size * k);
                    else if (skin == "wart") { one.Shape = 's'; one.Size = Vector3.one * (size * 0.014f * k); }
                    else if (skin == "drop") { one.Shape = 's'; one.Size = Vector3.one * (size * 0.05f * k); }
                    else if (skin == "leaf") { one.Shape = 'b'; one.Size = new Vector3(0.022f, 0.002f, 0.034f) * (size * k); way = (way + Vector3.up * 0.6f).normalized; }
                    else { one.Shape = 'b'; one.Size = new Vector3(0.014f, 0.002f, 0.03f) * (size * k); }
                    one.Turn = (skin == "leaf" ? Quaternion.AngleAxis(R() * 360f, way) * Quaternion.FromToRotation(Vector3.up, way) : Quaternion.FromToRotation(Vector3.up, way)).eulerAngles;
                    l.Add(one);
                }
            }
        }

        /// <summary>A box with soft edges: its sides are a bit smaller, and narrow strips join them.</summary>
        internal static void SoftBox(Action<Vector3, Vector3, Vector2> add, List<int> tri, int at, Vector3 size)
        {
            float edge = Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.25f;
            var t = new Vector3(1f - edge / size.x, 1f - edge / size.y, 1f - edge / size.z);
            var place = new List<Vector3>();
            for (int axis = 0; axis < 3; axis++)
                for (int side = -1; side <= 1; side += 2)
                    for (int s1 = -1; s1 <= 1; s1 += 2)
                        for (int s2 = -1; s2 <= 1; s2 += 2)
                        {
                            Vector3 c = Vector3.zero, normal = Vector3.zero;
                            c[axis] = normal[axis] = side;
                            c[(axis + 1) % 3] = s1 * t[(axis + 1) % 3];
                            c[(axis + 2) % 3] = s2 * t[(axis + 2) % 3];
                            place.Add(Vector3.Scale(c, size));
                            add(c, normal, new Vector2((axis == 0 ? c.z : c.x) * 0.5f + 0.5f, (axis == 1 ? c.z : c.y) * 0.5f + 0.5f));
                        }
            int V(int axis, int[] s) => (axis * 2 + (s[axis] > 0 ? 1 : 0)) * 4 + (s[(axis + 1) % 3] > 0 ? 2 : 0) + (s[(axis + 2) % 3] > 0 ? 1 : 0);
            void Tri(int a, int b, int c)                // always seen from outside
            {
                bool inside = Vector3.Dot(Vector3.Cross(place[b] - place[a], place[c] - place[a]), place[a] + place[b] + place[c]) < 0f;
                tri.Add(at + a); tri.Add(at + (inside ? c : b)); tri.Add(at + (inside ? b : c));
            }
            void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }
            for (int f = 0; f < 6; f++) Quad(f * 4, f * 4 + 1, f * 4 + 3, f * 4 + 2);
            for (int k = 0; k < 3; k++)                  // the strips: k = the way they run
            {
                int i = (k + 1) % 3, j = (k + 2) % 3;
                for (int si = -1; si <= 1; si += 2)
                    for (int sj = -1; sj <= 1; sj += 2)
                    {
                        var low = new int[3];
                        var high = new int[3];
                        low[i] = high[i] = si; low[j] = high[j] = sj; low[k] = -1; high[k] = 1;
                        Quad(V(i, low), V(i, high), V(j, high), V(j, low));
                    }
            }
            for (int c = 0; c < 8; c++) { var s = new[] { (c & 1) != 0 ? 1 : -1, (c & 2) != 0 ? 1 : -1, (c & 4) != 0 ? 1 : -1 }; Tri(V(0, s), V(1, s), V(2, s)); }
        }

        // ---- colours ----

        /// <summary>One picture with a field for each colour: darker at the bottom, with a grain in it.</summary>
        internal static Texture2D Strips(List<int> colours, bool glows)
        {
            int one = Level == 5 ? 48 : 24, high = Level == 5 ? 96 : 48, w = colours.Count * one;
            var t = new Texture2D(w, high, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[w * high];
            for (int x = 0; x < w; x++)
                for (int y = 0; y < high; y++)
                {
                    int k = x / one;
                    float grain = Mathf.PerlinNoise(k * 17.3f + x % one * 0.45f, y * 0.13f) - 0.5f + (Mathf.PerlinNoise(k * 5.1f + x % one * 1.3f, 40f + y * 0.9f) - 0.5f) * 0.5f;
                    var c = Skins.Rgb(colours[k]) * (Mathf.Lerp(glows ? 0.88f : 0.64f, 1.04f, y / (high - 1f)) * (1f + grain * (glows ? 0.1f : 0.24f)));
                    c.a = !glows ? 1f : c.r > 0.6f && c.b < 0.72f ? 0.9f : c.b > 0.75f ? 0.6f : 0.04f;
                    px[y * w + x] = c;
                }
            t.SetPixels(px);
            t.Apply(false);
            return t;
        }

        /// <summary>The wall of an arena in this colour, 2 x 2 metres: blocks of stone, planks of wood, or just a grain.</summary>
        internal static Texture2D Wall(int rgb)
        {
            int n = Level == 5 ? 256 : 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave };
            var c = Skins.Rgb(rgb);
            Color.RGBToHSV(c, out float hue, out float sat, out float val);
            bool wood = sat > 0.4f && hue > 0.04f && hue < 0.13f && val < 0.75f, stone = !wood && sat < 0.42f && val < 0.92f;
            var px = new Color[n * n];
            for (int x = 0; x < n; x++)
                for (int y = 0; y < n; y++)
                {
                    float u = x / (float)n, v = y / (float)n, k = 1f + (Smooth(u, v, 9f, 1f) - 0.5f) * 0.12f + (Smooth(u, v, 40f, 7f) - 0.5f) * 0.1f;
                    if (stone)
                    {
                        int row = (int)(v * 4f);
                        float along = u * 2f + (row % 2) * 0.5f, inX = along - Mathf.Floor(along), inY = v * 4f - row;
                        int block = (int)Mathf.Floor(along) % 2 + row * 2;
                        float side = Mathf.Min(Mathf.Min(inX, 1f - inX) * 1f, Mathf.Min(inY, 1f - inY) * 0.5f);
                        k *= 1f + ((block * 37 + 11) % 10 / 10f - 0.45f) * 0.16f;
                        k *= side < 0.018f ? 0.62f : side < 0.04f ? 1.08f : 1f;          // the joint, and the light on the edge
                    }
                    else if (wood)
                    {
                        float board = u * 6f, inX = board - Mathf.Floor(board);
                        int b = (int)board;
                        k *= 1f + ((b * 53 + 7) % 10 / 10f - 0.45f) * 0.2f + Mathf.Sin((inX * 5f + Smooth(u, v, 5f, b) * 3f) * 6.283f) * 0.05f;
                        if (inX < 0.05f) k *= 0.55f;
                    }
                    px[y * n + x] = new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);
                }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        /// <summary>Noise that goes on without a seam at the edge of the picture.</summary>
        private static float Smooth(float u, float v, float often, float other)
        {
            float a = Mathf.PerlinNoise(u * often + other * 13f, v * often), b = Mathf.PerlinNoise((u - 1f) * often + other * 13f + 100f, v * often), side = Mathf.Lerp(a, b, u);
            float c = Mathf.PerlinNoise(u * often + other * 13f, (v - 1f) * often + 100f), d = Mathf.PerlinNoise((u - 1f) * often + other * 13f + 100f, (v - 1f) * often + 100f);
            return Mathf.Lerp(side, Mathf.Lerp(c, d, u), v);
        }

        // ---- what lies around in the arenas ----

        private static readonly List<Light> torches = new List<Light>();

        internal static void Fill(GameObject root, string kind, int room, float halfX, float halfZ, List<Vector3> around)
        {
            torches.Clear();
            if (!Fancy) return;
            var dice = new System.Random(room * 101 + kind.Length);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            var pet = new Pet { Id = "around_" + kind + room, Name = "", Moves = "walk" };
            void Add(char shape, Vector3 at, Vector3 size, Vector3 turn, int colour) => pet.Parts.Add(new Pet.Part { Shape = shape, Group = 'b', At = at, Size = size, Turn = turn, Colour = colour, Coarse = true });
            int n = Level == 5 ? 300 : 110;
            bool grass = kind == "paint" || kind == "fort" || kind == "flags";
            if (kind == "gym") n = 0;
            for (int i = 0; i < n; i++)
            {
                var at = new Vector3(R(-halfX + 0.4f, halfX - 0.4f), 0f, R(-halfZ + 0.4f, halfZ - 0.4f));
                if (!grass && i % 3 != 0) { if (i % 2 == 0) at.x = Mathf.Sign(at.x) * (halfX - R(0.3f, 2.2f)); else at.z = Mathf.Sign(at.z) * (halfZ - R(0.3f, 2.2f)); }        // most of it lies along the walls
                if (kind == "colosseum" && at.magnitude > halfX - 2f) at *= 0.8f;
                float k = R(0.6f, 1.4f);
                if (grass && i % 6 != 0)
                    for (int b = 0; b < 3; b++) Add('c', at + new Vector3(R(-0.08f, 0.08f), 0.09f * k, R(-0.08f, 0.08f)), new Vector3(0.012f, 0.11f * k, 0.012f), new Vector3(R(-22f, 22f), 0f, R(-22f, 22f)), b == 0 ? 0x4C8A3A : b == 1 ? 0x5DA046 : 0x3E7530);
                else if (kind == "dungeon" && i % 5 == 0) Add('b', at + Vector3.up * 0.03f, new Vector3(0.02f, 0.02f, 0.14f) * k, new Vector3(0f, R(0f, 360f), 0f), 0xDCD5C0);
                else Add('s', at + Vector3.up * 0.03f, new Vector3(0.1f, 0.06f, 0.08f) * k, new Vector3(0f, R(0f, 360f), 0f), kind == "colosseum" ? 0xB59C70 : grass ? 0x8A8E96 : i % 2 == 0 ? 0x5A5E6A : 0x474A56);
            }
            if (kind == "dungeon")
            {
                for (int i = 0; i < (Level == 5 ? 10 : 5); i++)  // chains from the ceiling
                {
                    var at = new Vector3(R(-20f, 20f), 11f, R(-16f, 20f));
                    int links = 5 + i % 4 * 2;
                    for (int k = 0; k < links; k++) Add('s', at + Vector3.down * (0.12f + k * 0.2f), k % 2 == 0 ? new Vector3(0.03f, 0.13f, 0.07f) : new Vector3(0.07f, 0.13f, 0.03f), Vector3.zero, 0x5C6679);
                }
                foreach (float x in new[] { -18f, -6f, 6f, 18f })
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Torch(root, Add, new Vector3(x, 4.1f, 23.7f * s), Level == 5 || Mathf.Abs(x) > 10f);
                        if (Level == 5) Torch(root, Add, new Vector3(23.7f * s, 4.1f, x), false);
                    }
            }
            if (pet.Parts.Count == 0) return;
            var mat = Pets.Paint(pet);
            if (mat == null) return;
            var g = new GameObject("around");
            g.transform.SetParent(root.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = Pets.Shape(pet, 'b');
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void Torch(GameObject root, Action<char, Vector3, Vector3, Vector3, int> add, Vector3 at, bool light)
        {
            add('c', at + Vector3.up * 0.2f, new Vector3(0.13f, 0.32f, 0.13f), Vector3.zero, 0xFF9A2E);
            add('c', at + Vector3.up * 0.15f, new Vector3(0.08f, 0.22f, 0.08f), Vector3.zero, 0xFFE27A);
            if (!light || torches.Count >= 8) return;
            var g = new GameObject("torch");
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = at + new Vector3(-Mathf.Sign(at.x) * (Mathf.Abs(at.x) > 23f ? 0.8f : 0f), 0.3f, -Mathf.Sign(at.z) * (Mathf.Abs(at.z) > 23f ? 0.8f : 0f));
            var l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.62f, 0.28f);
            l.range = 14f;
            l.intensity = 1.5f;
            l.renderMode = LightRenderMode.ForceVertex;
            torches.Add(l);
        }

        internal static void Tick()
        {
            for (int i = 0; i < torches.Count; i++)
                if (torches[i] != null) torches[i].intensity = 1.3f + 0.45f * Mathf.PerlinNoise(Time.time * 5f, i * 9.7f);
        }
    }
}
