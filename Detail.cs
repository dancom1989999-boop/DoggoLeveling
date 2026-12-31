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
            "For a slow PC: rough shapes, blurry pictures, a plain floor, near trees only, almost no dust or birds, no shadows.",
            "Rough shapes, softer pictures, a plain floor, few small parts and little dust.",
            "A bit simpler than normal.",
            "The normal look.",
            "Rounder shapes with soft edges, fur, leaves and spikes, stone and wood on the walls, sharper pictures, more birds and dust, and you see further.",
            "As much as there can be: thick fur and scales, moss and cracks in the walls, banners, candles and torches that light up the room, the sharpest pictures and the furthest view. For a fast PC."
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
            QuestMenu.Sharp(false);
            level.Value = Names[i];
            parts.Clear();
            Pets.Redo();
            Extra.Redo();
            Beasts.Redo();
            Frost.Redo();
            Dungeon.Rebuild();
            Arms.Rebuild(); Spears.Rebuild();
            Gym.Redo();
            Forest.Again();
            Pictures();
            Game();
            if (QuestMenu.Here) QuestMenu.Sharp(true);
            Plugin.Say("Graphics: " + Names[i]);
        }

        // ---- the game's own graphics ----

        private static bool kept;
        private static int aa, textures, lights, cascades;
        private static float lod, far, eyes;
        private static ShadowQuality shadows;
        private static ShadowResolution sharp;
        private static AnisotropicFiltering slanted;

        private static float nextPictures;
        /// <summary>How fine all pictures of this mod are: capes, blades, handles, pets, bosses, the forest.</summary>
        internal static void Pictures()
        {
            float bias = new[] { 2.2f, 1.2f, 0.5f, 0f, -0.3f, -0.6f }[Level];
            int slant = new[] { 1, 1, 2, 4, 9, 16 }[Level];
            foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (t == null || t.name == null || !t.name.StartsWith("DoggoLeveling", StringComparison.Ordinal) || t.mipmapCount < 2) continue;
                if (t.name == "DoggoLeveling_Board") { t.anisoLevel = Mathf.Max(slant, 4); t.mipMapBias = Board.Blur; continue; }      // letters: always sharp
                t.anisoLevel = slant;
                t.mipMapBias = bias - (t.name.EndsWith("leaves.png", StringComparison.Ordinal) ? 0.7f : 0f);
            }
        }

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

        /// <summary>The part that is made now is a small one: it needs fewer sides.</summary>
        internal static bool Small;
        private static readonly Dictionary<string, float> sizes = new Dictionary<string, float>();

        /// <summary>How big a model is.</summary>
        private static float SizeOf(Pet pet)
        {
            if (sizes.TryGetValue(pet.Id, out float size)) return size;
            size = 0.01f;
            foreach (var p in pet.Parts) size = Mathf.Max(size, Mathf.Max(Mathf.Abs(p.At.x) + p.Size.x, Mathf.Max(Mathf.Abs(p.At.y) + p.Size.y, Mathf.Abs(p.At.z) + p.Size.z)));
            return sizes[pet.Id] = size;
        }
        private static float Widest(Pet.Part p) => Mathf.Max(p.Size.x, Mathf.Max(p.Size.y, p.Size.z));
        internal static void Now(Pet pet, Pet.Part p) { Small = Level == 5 && Widest(p) < SizeOf(pet) * 0.05f; }

        /// <summary>How many sides a ball or a cone has.</summary>
        internal static int Around(bool cone, bool fine)
        {
            int i = Level;
            if (i == Good) return fine ? 16 : 14;
            if (Small) return 14;
            return cone ? new[] { 4, 6, 9, 0, 20, 32 }[i] : new[] { 5, 7, 10, 0, 20, 40 }[i];
        }

        /// <summary>And from top to bottom, for a ball.</summary>
        internal static int Rings(bool fine)
        {
            int i = Level;
            return i == Good ? fine ? 12 : 10 : Small ? 10 : new[] { 4, 5, 7, 0, 14, 26 }[i];
        }

        internal static int MostBits => new[] { 15, 30, 50, 70, 110, 260 }[Level];
        /// <summary>So many pieces fly around instead of n.</summary>
        internal static int Much(int n) => Mathf.Max(1, Mathf.RoundToInt(n * new[] { 0.3f, 0.5f, 0.8f, 1f, 1.4f, 2.6f }[Level]));

        internal static void Dress(Renderer r) { if (Level < 2) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }

        private static readonly Dictionary<string, List<Pet.Part>> parts = new Dictionary<string, List<Pet.Part>>();

        private static readonly Dictionary<string, string> skins = new Dictionary<string, string>
        {
            { "monkey", "fur" }, { "spider", "hair" }, { "jtree", "leaf" }, { "trunk", "leaf" }, { "roc", "feather" }, { "goblin", "wart" }, { "chief", "wart" },
            { "wyrmseg", "spike" }, { "wyrmarm", "spike" }, { "wyrmtail", "spike" }, { "wyrmhead", "spike" }, { "slime", "drop" },
            { "dragon", "scale" }, { "knight", "chip" }, { "skeleton", "chip" }, { "mage", "star" }, { "king", "drop" }, { "mountain", "leaf" }, { "fern", "leaf" }, { "merchant", "star" }, { "lavarock", "chip" }
        };

        /// <summary>What a model is made of at this level: without its smallest parts, or with more of them.</summary>
        internal static List<Pet.Part> Parts(Pet pet)
        {
            if (Level == Good) return pet.Parts;
            if (parts.TryGetValue(pet.Id, out var l)) return l;
            float size = SizeOf(pet);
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

        /// <summary>One of three shades of a colour, so that fur and scales are not all the same.</summary>
        private static int Shade(int c, float roll)
        {
            float k = roll < 0.33f ? 0.78f : roll < 0.67f ? 1f : 1.2f;
            int One(int v) => Mathf.Min(255, Mathf.RoundToInt(v * k));
            return One(c >> 16 & 255) << 16 | One(c >> 8 & 255) << 8 | One(c & 255);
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
            bool best = Level == 5, boss = pet.Parts.Count > 90;
            bool Bare(Pet.Part p)                        // too small or too thin, or not a part that has any
            {
                float big = Widest(p), thin = Mathf.Min(p.Size.x, Mathf.Min(p.Size.y, p.Size.z));
                bool green = ((p.Colour >> 8) & 255) > ((p.Colour >> 16) & 255) + 20;
                return p.Shape != 's' || big < size * (best ? 0.05f : 0.09f) || (skin == "leaf" || skin == "wart") && !green || skin == "leaf" && p.Size.y > p.Size.x
                    || skin == "fur" && (p.Colour >> 16 & 255) > 150 || skin == "scale" && ((p.Colour >> 8 & 255) > 90 || thin < big * 0.12f);
            }
            float Skin(Pet.Part p) => p.Size.x * p.Size.y + p.Size.y * p.Size.z + p.Size.z * p.Size.x;
            float total = 0f;
            foreach (var p in pet.Parts) if (!Bare(p)) total += Skin(p);
            int all = best ? skin == "fur" ? 9000 : skin == "leaf" ? 2800 : boss ? 5000 : 700 : boss ? 700 : 170;       // spread over everything, so it is as thick everywhere
            foreach (var p in pet.Parts)
            {
                if (Bare(p)) continue;
                int n = Mathf.CeilToInt(all * Skin(p) / total);
                var turn = Quaternion.Euler(p.Turn);
                for (int i = 0; i < n; i++)
                {
                    float a = R() * Mathf.PI * 2f, up = R() * 1.7f - 0.7f, flat = Mathf.Sqrt(Mathf.Max(0f, 1f - up * up));
                    var u = new Vector3(Mathf.Cos(a) * flat, up, Mathf.Sin(a) * flat);
                    Vector3 way = (turn * new Vector3(u.x / p.Size.x, u.y / p.Size.y, u.z / p.Size.z)).normalized, at = p.At + turn * Vector3.Scale(u, p.Size) * 0.98f;
                    float k = 0.75f + R() * 0.5f;
                    var one = new Pet.Part { Group = p.Group, Colour = best ? Shade(p.Colour, R()) : p.Colour, Coarse = true, At = at, Shape = 'c' };
                    if (skin == "fur") { way = (way + Vector3.down * (best ? 1.3f : 0.8f) + Vector3.back * 0.3f).normalized; one.Size = (best ? new Vector3(0.0085f, 0.036f, 0.0045f) : new Vector3(0.011f, 0.03f, 0.011f)) * (size * k); }
                    else if (skin == "hair") { way = (way + Vector3.back * 0.3f).normalized; one.Size = new Vector3(0.004f, 0.028f, 0.004f) * (size * k); }
                    else if (skin == "spike") one.Size = new Vector3(0.018f, 0.045f, 0.018f) * (size * k);
                    else if (skin == "scale") { one.Shape = 's'; one.Size = (best ? new Vector3(0.013f, 0.0035f, 0.017f) : new Vector3(0.026f, 0.006f, 0.034f)) * (size * k); way = (way + Vector3.forward * 0.25f + Vector3.up * 0.1f).normalized; }
                    else if (skin == "chip") { one.Shape = 'b'; one.Colour = Shade(p.Colour, 0.1f); one.Size = new Vector3(0.004f, 0.002f, 0.016f) * (size * k); }
                    else if (skin == "star") { one.Shape = 's'; one.Colour = 0xD9A6FF; one.Size = Vector3.one * (size * 0.005f * k); }
                    else if (skin == "wart") { one.Shape = 's'; one.Size = Vector3.one * (size * 0.014f * k); }
                    else if (skin == "drop") { one.Shape = 's'; one.Size = Vector3.one * (size * 0.05f * k); }
                    else if (skin == "leaf") { one.Shape = 'b'; one.Size = new Vector3(0.022f, 0.002f, 0.034f) * (size * k); way = (way + Vector3.up * 0.6f).normalized; }
                    else { one.Shape = 'b'; one.Size = new Vector3(0.014f, 0.002f, 0.03f) * (size * k); }
                    one.Turn = (skin == "leaf" || skin == "chip" ? Quaternion.AngleAxis(R() * 360f, way) * Quaternion.FromToRotation(Vector3.up, way) : Quaternion.FromToRotation(Vector3.up, way)).eulerAngles;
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

        // Noise that goes on without a seam, worked out once: slow and fast.
        private const int NoiseSize = 256;
        private static float[] slow, fast;
        private static void MakeNoise()
        {
            if (slow != null) return;
            slow = new float[NoiseSize * NoiseSize];
            fast = new float[NoiseSize * NoiseSize];
            for (int x = 0; x < NoiseSize; x++)
                for (int y = 0; y < NoiseSize; y++)
                {
                    float u = x / (float)NoiseSize, v = y / (float)NoiseSize;
                    slow[y * NoiseSize + x] = Smooth(u, v, 6f, 1f) * 0.6f + Smooth(u, v, 15f, 3f) * 0.4f;
                    fast[y * NoiseSize + x] = Smooth(u, v, 42f, 7f) * 0.6f + Smooth(u, v, 97f, 9f) * 0.4f;
                }
        }
        private static float At(float[] noise, float u, float v)
        {
            int x = (int)(Mathf.Repeat(u, 1f) * NoiseSize) & (NoiseSize - 1), y = (int)(Mathf.Repeat(v, 1f) * NoiseSize) & (NoiseSize - 1);
            return noise[y * NoiseSize + x];
        }

        /// <summary>One picture with a field for each colour: darker at the bottom, with a grain in it. At The best the grain fits what it is:
        /// strands of fur, scales, the barbs of feathers, or scratched metal.</summary>
        internal static Texture2D Strips(List<int> colours, bool glows, string id)
        {
            MakeNoise();
            bool best = Level == 5;
            int one = best ? Mathf.Clamp(4096 / Mathf.Max(1, colours.Count), 24, 96) : 24, high = best ? 192 : 48, w = colours.Count * one;
            skins.TryGetValue(id, out string skin);
            var t = new Texture2D(w, high, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, anisoLevel = best ? 8 : 1, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[w * high];
            for (int k = 0; k < colours.Count; k++)
            {
                var c = Skins.Rgb(colours[k]);
                Color.RGBToHSV(c, out float hue, out float sat, out float val);
                bool metal = sat < 0.22f && val > 0.4f && val < 0.92f || hue > 0.1f && hue < 0.15f && sat > 0.6f && val > 0.8f;       // steel and gold
                for (int x = 0; x < one; x++)
                    for (int y = 0; y < high; y++)
                    {
                        float u = x / (float)one, v = y / (high - 1f), grain = At(slow, u + k * 0.37f, v * 0.7f) - 0.5f + (At(fast, u * 0.8f + k * 0.21f, v) - 0.5f) * 0.5f, light = Mathf.Lerp(glows ? 0.88f : 0.62f, 1.05f, v);
                        if (best && !glows)
                        {
                            if (metal) { light *= 0.88f + 0.3f * Mathf.Exp(-Mathf.Pow((v - 0.8f) * 9f, 2f)) + (At(fast, u * 0.05f, v * 3f) - 0.5f) * 0.2f; grain *= 0.4f; }       // a shine, and scratches along it
                            else if (skin == "fur" || skin == "hair") grain = grain * 0.6f + (At(fast, u * 2.5f + At(slow, u, v) * 0.1f, v * 0.12f) - 0.5f) * 1.5f;
                            else if (skin == "scale" || skin == "spike")
                            {
                                float row = v * 22f, col = u * 12f + ((int)row % 2) * 0.5f, inX = col - Mathf.Floor(col) - 0.5f, inY = row - Mathf.Floor(row);
                                grain = grain * 0.5f + (0.55f - Mathf.Sqrt(inX * inX * 2f + (inY - 0.9f) * (inY - 0.9f) * 0.6f)) * 1.2f;
                            }
                            else if (skin == "feather") grain = grain * 0.5f + Mathf.Sin((v * 40f + Mathf.Abs(u - 0.5f) * 30f) * 2f) * 0.22f;
                            else if (skin == "chip") grain = grain * 1.4f - (At(slow, u * 1.7f, v * 1.3f) > 0.48f && At(slow, u * 1.7f, v * 1.3f) < 0.5f ? 0.9f : 0f);        // cracks
                        }
                        var p = c * (light * (1f + grain * (glows ? 0.1f : 0.26f)));
                        p.r = Mathf.Clamp01(p.r); p.g = Mathf.Clamp01(p.g); p.b = Mathf.Clamp01(p.b);
                        p.a = !glows ? 1f : c.r > 0.6f && c.b < 0.72f ? 0.9f : c.b > 0.75f ? 0.6f : 0.04f;
                        px[y * w + k * one + x] = p;
                    }
            }
            t.SetPixels(px);
            t.Apply(false);
            return t;
        }

        /// <summary>The wall of an arena in this colour, 2 x 2 metres: blocks of stone, planks of wood, or just a grain. At The best also
        /// worn edges, cracks and moss in the joints.</summary>
        internal static Texture2D Wall(int rgb)
        {
            MakeNoise();
            bool best = Level == 5;
            int n = best ? 512 : 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = best ? 9 : 4, hideFlags = HideFlags.HideAndDontSave };
            var c = Skins.Rgb(rgb);
            Color.RGBToHSV(c, out float hue, out float sat, out float val);
            bool wood = sat > 0.4f && hue > 0.04f && hue < 0.13f && val < 0.75f, stone = !wood && sat < 0.42f && val < 0.92f, cold = c.b > c.r * 1.15f && val > 0.45f;
            var px = new Color[n * n];
            for (int x = 0; x < n; x++)
                for (int y = 0; y < n; y++)
                {
                    float u = x / (float)n, v = y / (float)n, big = At(slow, u, v), small = At(fast, u, v), k = 1f + (big - 0.5f) * 0.22f + (small - 0.5f) * 0.18f, moss = 0f;
                    if (stone)
                    {
                        float bend = best ? (At(fast, v, u) - 0.5f) * 0.02f : 0f;
                        float height = Mathf.Repeat(v + bend, 1f) * 4f;
                        int row = (int)height;
                        float along = Mathf.Repeat(u + bend, 1f) * 2f + (row % 2) * 0.5f, inX = along - Mathf.Floor(along), inY = height - row;
                        int block = (int)Mathf.Floor(along) % 2 + row * 2;
                        float side = Mathf.Min(Mathf.Min(inX, 1f - inX), Mathf.Min(inY, 1f - inY) * 0.5f) + (best ? (small - 0.5f) * 0.03f : 0f);
                        k *= 1f + ((block * 37 + 11) % 10 / 10f - 0.45f) * 0.18f;
                        if (best)
                        {
                            k *= side < 0.012f ? 0.5f : side < 0.022f ? 0.72f : side < 0.045f ? inY > 0.5f ? 1.14f : 0.86f : 1f;       // the joint, light on the upper edge, shade on the lower one
                            float crack = Mathf.Abs(At(slow, u * 1.0f + block * 0.13f, v + block * 0.29f) - 0.5f);
                            if (crack < 0.006f && (block * 7 + 3) % 3 == 0) k *= 0.6f;
                            moss = cold ? 0f : Mathf.Clamp01((big - 0.52f) * 5f) * Mathf.Clamp01((0.09f - side) * 14f);
                        }
                        else k *= side < 0.018f ? 0.62f : side < 0.04f ? 1.08f : 1f;
                    }
                    else if (wood)
                    {
                        float board = u * 6f, inX = board - Mathf.Floor(board);
                        int b = (int)board;
                        float ring = Mathf.Sin((inX * 5f + At(slow, u, v * 0.5f + b * 0.17f) * 5f) * 6.283f);
                        k *= 1f + ((b * 53 + 7) % 10 / 10f - 0.45f) * 0.2f + ring * (best ? 0.09f : 0.05f);
                        if (best) k *= 1f + (At(fast, u * 3f, v * 0.1f) - 0.5f) * 0.4f;
                        if (inX < 0.05f) k *= 0.5f; else if (best && inX > 0.94f) k *= 1.12f;
                        float end = Mathf.Repeat(v + b * 0.31f, 1f);
                        if (best && end < 0.008f) k *= 0.5f;
                        if (best && Mathf.Abs(end - 0.03f) < 0.006f && (Mathf.Abs(inX - 0.2f) < 0.035f || Mathf.Abs(inX - 0.8f) < 0.035f)) k *= 0.4f;       // nails
                    }
                    var p = new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);
                    if (moss > 0f) p = Color.Lerp(p, new Color(0.2f, 0.32f, 0.13f) * (0.7f + small * 0.6f), moss * 0.7f);
                    p.a = 1f;
                    px[y * n + x] = p;
                }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        /// <summary>Noise that goes on without a seam at the edge of the picture.</summary>
        private static float Smooth(float u, float v, float often, float other)
        {
            float a = Mathf.PerlinNoise(u * often + other * 13f, v * often), b = Mathf.PerlinNoise((u - 1f) * often + other * 13f, v * often), side = Mathf.Lerp(a, b, u);
            float c = Mathf.PerlinNoise(u * often + other * 13f, (v - 1f) * often), d = Mathf.PerlinNoise((u - 1f) * often + other * 13f, (v - 1f) * often);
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
            int n = Level == 5 ? 900 : 110;
            bool grass = kind == "paint" || kind == "fort" || kind == "village" || kind == "flags";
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
                if (Level == 5) Furnish(Add, R);
                for (int i = 0; i < (Level == 5 ? 16 : 5); i++)  // chains from the ceiling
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

        /// <summary>The best: banners, barrels, candles, cobwebs and bones along the walls.</summary>
        private static void Furnish(Action<char, Vector3, Vector3, Vector3, int> add, Func<float, float, float> r)
        {
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 6; i++)              // banners, with a gold edge
                {
                    float x = -20f + i * 8f, z = 23.85f * s;
                    if (s > 0 && Mathf.Abs(x) < 15f && Mathf.Abs(Mathf.Abs(x) - 6f) > 2.5f) continue;
                    int cloth = i % 2 == 0 ? 0x8E2430 : 0x2A3F7A;
                    add('b', new Vector3(x, 8.6f, z), new Vector3(1.1f, 0.06f, 0.06f), Vector3.zero, 0x6B4A2E);
                    for (int k = 0; k < 5; k++) add('b', new Vector3(x, 8.1f - k * 0.75f, z - s * 0.03f * Mathf.Sin(k * 1.3f)), new Vector3(0.95f, 0.39f, 0.02f), new Vector3(4f * Mathf.Cos(k * 1.3f), 0f, 0f), cloth);
                    add('b', new Vector3(x, 6.6f, z - s * 0.05f), new Vector3(0.34f, 0.34f, 0.02f), new Vector3(0f, 0f, 45f), 0xFFC83D);
                    add('b', new Vector3(x, 4.7f, z - s * 0.02f), new Vector3(0.95f, 0.06f, 0.03f), Vector3.zero, 0xFFC83D);
                }
            for (int i = 0; i < 14; i++)                 // barrels and pots in the corners
            {
                float sx = i % 2 == 0 ? 1f : -1f, sz = i % 4 < 2 ? 1f : -1f, near = r(0f, 3.2f), side = r(0f, 1.2f);
                var at = new Vector3(sx * (23.2f - (i % 3 == 0 ? near : side)), 0f, sz * (23.2f - (i % 3 == 0 ? side : near)));
                float h = r(0.42f, 0.6f);
                if (i % 5 == 4) { add('s', at + Vector3.up * 0.3f, new Vector3(0.3f, 0.32f, 0.3f), Vector3.zero, 0x9A5A3A); add('s', at + Vector3.up * 0.62f, new Vector3(0.16f, 0.05f, 0.16f), Vector3.zero, 0x7A4228); continue; }
                add('s', at + Vector3.up * h, new Vector3(0.42f, h * 1.25f, 0.42f), Vector3.zero, 0x7A5230);
                for (int k = -1; k <= 1; k++) add('s', at + Vector3.up * (h + k * h * 0.55f), new Vector3(k == 0 ? 0.435f : 0.385f, 0.035f, k == 0 ? 0.435f : 0.385f), Vector3.zero, 0x4A4E5A);
                add('s', at + Vector3.up * (h * 1.93f), new Vector3(0.27f, 0.02f, 0.27f), Vector3.zero, 0x59391F);
            }
            for (int i = 0; i < 26; i++)                 // candles in small groups
            {
                float along = -21f + (i / 3) * 5f + r(-0.3f, 0.3f), h = r(0.06f, 0.2f), x = i % 2 == 0 ? 23.4f : -23.4f;
                if (Mathf.Abs(along - 6f) < 2.6f) continue;
                var at = new Vector3(x + r(-0.25f, 0.1f), 0f, along);
                add('s', at + Vector3.up * h, new Vector3(0.04f, h, 0.04f), Vector3.zero, 0xF0E6CC);
                add('s', at + Vector3.up * 0.01f, new Vector3(0.09f, 0.015f, 0.08f), Vector3.zero, 0xE0D4B4);
                add('c', at + Vector3.up * (h * 2f + 0.05f), new Vector3(0.018f, 0.045f, 0.018f), Vector3.zero, 0xFFD23D);
            }
            for (int s = 0; s < 4; s++)                  // cobwebs under the ceiling
            {
                float sx = s < 2 ? 1f : -1f, sz = s % 2 == 0 ? 1f : -1f;
                var corner = new Vector3(23.9f * sx, 10.9f, 23.9f * sz);
                for (int k = 0; k < 7; k++)
                {
                    float a = k * 15f * Mathf.Deg2Rad, l = 1.5f + 0.4f * Mathf.Sin(k * 2f);
                    var way = new Vector3(-sx * Mathf.Cos(a), -0.35f, -sz * Mathf.Sin(a)).normalized;
                    add('b', corner + way * l, new Vector3(0.006f, 0.006f, l), Quaternion.LookRotation(way).eulerAngles, 0xC6CDD8);
                    if (k > 0) for (int q = 1; q < 5; q++) add('b', corner + way * (l * q * 0.4f), new Vector3(0.005f, 0.005f, 0.13f * q), new Vector3(0f, Quaternion.LookRotation(way).eulerAngles.y + 90f, 0f), 0xC6CDD8);
                }
            }
            for (int i = 0; i < 10; i++)                 // skulls and bones
            {
                var at = new Vector3((i % 2 == 0 ? 1f : -1f) * r(19f, 23f), 0.1f, r(-22f, 0f));
                float yaw = r(0f, 360f);
                add('s', at, new Vector3(0.1f, 0.11f, 0.12f), new Vector3(0f, yaw, 0f), 0xE4DCC4);
                var front = Quaternion.Euler(0f, yaw, 0f);
                for (int k = -1; k <= 1; k += 2) add('s', at + front * new Vector3(0.04f * k, 0.01f, 0.1f), new Vector3(0.026f, 0.03f, 0.02f), new Vector3(0f, yaw, 0f), 0x1A1420);
                add('b', at + front * new Vector3(0f, -0.07f, 0.06f), new Vector3(0.05f, 0.025f, 0.05f), new Vector3(0f, yaw, 0f), 0xD6CDB4);
            }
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

        private static float nextMote;

        internal static void Tick()
        {
            if (Level != Good && Time.unscaledTime > nextPictures) { nextPictures = Time.unscaledTime + 20f; Pictures(); }      // also those that were made since
            for (int i = 0; i < torches.Count; i++)
                if (torches[i] != null) torches[i].intensity = 1.3f + 0.45f * Mathf.PerlinNoise(Time.time * 5f, i * 9.7f);
            if (Level != 5 || Time.time < nextMote || !Gym.Inside) return;
            nextMote = Time.time + 0.12f;                // dust that hangs in the light
            var pm = PlayerManager.instance;
            if (pm != null && pm.centerEyeAnchor != null) Beasts.AddBit("bfluff", pm.centerEyeAnchor.transform.position + UnityEngine.Random.insideUnitSphere * 7f, UnityEngine.Random.insideUnitSphere * 0.15f, 4f, 0.012f, 0f, false);
        }
    }
}
