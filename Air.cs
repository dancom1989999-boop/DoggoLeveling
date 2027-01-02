// Soft things in the air: dust with stones in it, smoke, flames, mist, sparks, and the trails behind players.
// Hundreds of small pictures that always look at you, in two shapes, so the game has little to do. The same as air.c of the Quest version.
using System;
using AoQShared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Air
    {
        internal const int Cloud = 0, Glow = 6, Star = 7, Flame = 8, Flake = 10, Slime = 11, Leaf = 12, BrownLeaf = 13, Gem = 14;      // the pictures of the sheet
        private const int Most = 1100;
        private struct Bit { internal int Pic; internal bool Bright, Strip; internal Vector3 At, Way; internal float Life, From, To, Turn, Slow, Falls, Age, Spin; internal Color32 Colour; }
        private static readonly Bit[][] bits = { new Bit[Most], new Bit[Most] };      // 0: soft ones, 1: those that shine
        private static readonly int[] many = new int[2], was = new int[2];
        private static readonly Mesh[] mesh = new Mesh[2];
        private static readonly GameObject[] go = new GameObject[2];
        private static readonly Material[] mat = new Material[2];
        private static readonly Vector3[][] corners = { new Vector3[Most * 4], new Vector3[Most * 4] };
        private static readonly Vector2[][] uvs = { new Vector2[Most * 4], new Vector2[Most * 4] };
        private static readonly Color32[][] colours = { new Color32[Most * 4], new Color32[Most * 4] };
        private static Texture2D sheet;
        private static int tried, dusts;
        internal static bool InForest;                         // darker, with leaves

        private static int Room => new[] { 90, 150, 230, 340, 480, 700 }[Detail.Level];
        private static float Rnd(float a, float b) => UnityEngine.Random.Range(a, b);
        private static Vector3 Ball => UnityEngine.Random.insideUnitSphere;
        private static int AnyCloud => UnityEngine.Random.Range(0, 6);
        private static Color32 Col(uint c) => new Color32((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c);

        /// <summary>slow: how the air stops it. falls: metres a second, each second. colour: 0xRRGGBBAA.</summary>
        internal static void Add(int pic, bool bright, Vector3 at, Vector3 way, float life, float from, float to, float turn, float slow, float falls, Color32 colour)
        {
            int k = bright ? 1 : 0, i = 0;
            var all = bits[k];
            if (pic < Glow && Detail.Level < 3 && UnityEngine.Random.value < 0.55f - 0.2f * Detail.Level) return;
            if (life <= 0f || float.IsNaN(at.x + at.y + at.z)) return;
            if (many[k] < Room) i = many[k]++;
            else for (int j = 1; j < many[k]; j++) if (all[j].Life - all[j].Age < all[i].Life - all[i].Age) i = j;      // full: the one that was nearly gone
            bool upright = pic == Flame || pic == Flame + 1 || pic == Slime;
            all[i] = new Bit { Pic = pic, Bright = bright, At = at, Way = way, Life = life, From = from, To = to, Turn = turn, Slow = slow, Falls = falls, Colour = colour, Spin = upright ? 0f : Rnd(0f, 6.28f) };
        }

        /// <summary>A straight piece of light from a to b, soft at its sides: lightning is made of them. It stays where it is.</summary>
        internal static void Strip(Vector3 a, Vector3 b, float wide, float life, Color32 colour)
        {
            if (many[1] >= Most || life <= 0f || float.IsNaN(a.x + a.y + a.z + b.x + b.y + b.z)) return;
            bits[1][many[1]++] = new Bit { Pic = Glow, Bright = true, Strip = true, At = a, Way = b, Life = life, From = wide, To = wide, Colour = colour };
        }

        private static Color32 Earth(float light, byte alpha)  // the colour of the ground here
        {
            float f = (InForest ? 0.5f : 0.85f) * light;
            return new Color32((byte)(168f * f), (byte)(146f * f), (byte)(118f * f), alpha);
        }

        internal static void Smoke(Vector3 at, Vector3 way, float size, float life, Color32 colour) => Add(AnyCloud, false, at, way, life, size * 0.45f, size, Rnd(-0.5f, 0.5f), 1.2f, -0.3f, colour);

        internal static void Fire(Vector3 at, Vector3 way, float size, float life)
        {
            Add(Flame + UnityEngine.Random.Range(0, 2), true, at, way, life, size, size * 0.55f, 0f, 1.5f, -2.5f, Col(0xFFD9A0FF));
            Add(Glow, true, at, way, life * 0.7f, size * 2.4f, size * 1.6f, 0f, 1.5f, -2f, Col(0xFF6A1E80));
            if (UnityEngine.Random.Range(0, 4) == 0) Add(AnyCloud, false, at + Vector3.up * (size * 0.5f), way + Vector3.up * 1.7f, life * 1.7f, size * 0.5f, size * 1.5f, Rnd(-0.6f, 0.6f), 1f, -0.8f, Col(0x3A363260));
            if (UnityEngine.Random.Range(0, 2) == 0) Add(Star, true, at, way * 0.6f + Ball * 2.2f + Vector3.up * 1.5f, life * 1.8f, 0.09f + size * 0.05f, 0.01f, 6f, 0.8f, 1.5f, Col(0xFFB050FF));
        }

        /// <summary>What a foot or a fist throws up. Big ones have stones, earth and leaves in them.</summary>
        internal static void Dust(Vector3 p, float size)
        {
            if (++dusts > 4) size = Mathf.Min(size, 4.9f);     // many at once: the first ones have the stones
            int n = size > 20f ? 9 : size > 9f ? 7 : size > 5f ? 4 : 3;
            if (Detail.Level < 2) n = (n + 1) / 2; else if (Detail.Level > 3) n = n * 3 / 2;
            for (int i = 0; i < n; i++)                        // rolls out over the ground, fast first, and then hangs there
            {
                float a = Rnd(0f, 6.28f), away = Rnd(0.25f, 1f) * size, c = Mathf.Cos(a), s = Mathf.Sin(a);
                Add(AnyCloud, false, p + new Vector3(c * size * 0.22f, size * Rnd(0.05f, 0.22f), s * size * 0.22f), new Vector3(c * away * 1.3f, Rnd(0.12f, 0.5f) * size * 0.55f + 0.5f, s * away * 1.3f),
                    Rnd(1.1f, 1.9f) + size * 0.035f, size * Rnd(0.35f, 0.5f), size * Rnd(1f, 1.45f), Rnd(-0.5f, 0.5f), 2.4f, 0.25f, Earth(Rnd(0.75f, 1.05f), (byte)UnityEngine.Random.Range(150, 215)));
            }
            if (size < 5f) return;
            int pieces = Mathf.Min(Mathf.RoundToInt((4f + size * 0.7f) * (Detail.Level > 3 ? 1.6f : 1f)), 36);      // earth and small stones fly out of it
            for (int i = 0; i < pieces; i++)
            {
                var way = Ball * (4f + size * 0.45f) + Vector3.up * (4f + size * 0.3f);
                if (i % 4 == 0 && size > 7f) Bits.AddBit(UnityEngine.Random.Range(0, 3) > 0 ? "brock" : "lump", p + Vector3.up * 0.6f, way, Rnd(1.4f, 2.2f), Rnd(0.12f, 0.3f) * Mathf.Min(2.6f, size * 0.13f), 0.04f, true);
                else Add(AnyCloud, false, p + Vector3.up * 0.4f, way, Rnd(0.7f, 1.3f), Rnd(0.4f, 1.1f) + size * 0.025f, 0.5f, 3f, 0.5f, 15f, Earth(0.32f, 250));
            }
            if (InForest) for (int i = 0; i < pieces / 2; i++) Add(UnityEngine.Random.Range(0, 3) > 0 ? BrownLeaf : Leaf, false, p + Vector3.up + Ball * (size * 0.3f), Ball * (3f + size * 0.3f) + Vector3.up * (3f + size * 0.2f), Rnd(2.2f, 4f), Rnd(0.35f, 0.65f), 0.3f, Rnd(-5f, 5f), 1.6f, 3.2f, Col(0x80786AFF));
        }

        /// <summary>Instead of the old simple shapes. False = this one stays a shape.</summary>
        internal static bool Instead(string model, Vector3 at, Vector3 way, float life, float from, float to)
        {
            if (tried > 6) return false;                       // they can't be drawn here: the old shapes then
            float big = Mathf.Max(from, to);
            switch (model)
            {
                case "bdust":
                    if (way.magnitude < 6f) { Dust(at, big); return true; }
                    Wave(at, way, life, big);
                    return true;
                case "burst": Fire(at, way, Mathf.Max(big, 0.5f) * 1.15f, life); return true;
                case "bfluff" when big < 0.05f: Add(Glow, false, at, way, life, 0.02f, 0.02f, 0f, 0f, 0f, Col(0xFFF4DC90)); return true;      // a speck in the light
                case "bfluff": Smoke(at, way, Mathf.Max(big, 0.6f) * 1.5f, life * 1.2f, Col(InForest ? 0x6C727896u : 0xE4EAF096u)); return true;
                case "bspark":
                    Add(Star, true, at, way, life, Mathf.Max(from, 0.25f) * 1.7f, 0.04f, 5f, 0.6f, 9f, Col(0xFFD070FF));
                    Add(Glow, true, at, way, life * 0.6f, Mathf.Max(from, 0.25f) * 1.6f, 0.05f, 0f, 0.6f, 9f, Col(0xFF9A3070));
                    return true;
                case "bleaf": Add(UnityEngine.Random.Range(0, 2) == 0 ? Leaf : BrownLeaf, false, at, way, life * 1.8f, Mathf.Max(big, 0.3f) * 1.3f, Mathf.Max(big, 0.3f), Rnd(-5f, 5f), 1.5f, 3.4f, Col(InForest ? 0x7A7A6EFFu : 0xFFFFFFFFu)); return true;
            }
            return false;
        }

        /// <summary>A wave of dust over the ground.</summary>
        internal static void Wave(Vector3 at, Vector3 way, float life, float big)
        {
            Smoke(at, way, Mathf.Max(big, 1f) * 1.7f, life * 1.25f, Earth(Rnd(0.75f, 1f), 150));
            if (UnityEngine.Random.Range(0, 3) == 0) Add(AnyCloud, false, at, way * 0.8f + Vector3.up * Rnd(3f, 7f), 1.1f, Rnd(0.2f, 0.5f), 0.1f, 3f, 0.5f, 14f, Earth(0.45f, 235));
        }

        /// <summary>A piece of the trail between two places. which: as in the shop.</summary>
        internal static void Trail(int which, Vector3 a, Vector3 b, ref int dice)
        {
            var d = b - a;
            float l = d.magnitude;
            if (l < 0.05f || l > 30f) return;
            int n = Mathf.Min((int)(l / new[] { 0.8f, 0.6f, 0.42f, 0.3f, 0.24f, 0.18f }[Detail.Level]) + 1, new[] { 6, 9, 14, 20, 26, 36 }[Detail.Level]);
            var drag = d.normalized * 1.2f;
            var bolt = a;
            for (int i = 0; i < n; i++)
            {
                var p = Vector3.Lerp(a, b, (i + 0.5f) / n) + Ball * 0.07f;
                int k = dice++ & 0xffffff;
                switch (which)
                {
                    case 1:                                    // sparks: a thin golden line of light that throws stars
                        Add(Glow, true, p, drag, 1.1f, 1.2f, 0.5f, 0f, 1f, 0.4f, Col(0xFFAE3CC0));
                        if (k % 2 == 0) Add(Star, true, p, drag + Ball * 2.4f + Vector3.up * 0.8f, Rnd(0.7f, 1.3f), Rnd(0.5f, 1f), 0.3f, Rnd(-6f, 6f), 0.8f, 4f, Col(0xFFE9A8FF));
                        break;
                    case 2:                                    // leaves that tumble in the wind
                        if (k % 2 == 0) Add(k % 4 != 0 ? Leaf : BrownLeaf, false, p, drag + Ball * 1.3f, Rnd(1.4f, 2.4f), Rnd(0.16f, 0.3f), 0.14f, Rnd(-6f, 6f), 1.5f, 1.6f, Col(InForest ? 0x8A8A7EFFu : 0xFFFFFFFFu));
                        if (k % 3 == 0) Add(Glow, false, p, drag, 0.6f, 0.4f, 0.8f, 0f, 1.5f, 0f, Col(0x7FB04A30));
                        break;
                    case 3: Add(k % 6, false, p, drag + Ball * 0.3f, Rnd(1f, 1.6f), 0.35f, Rnd(0.9f, 1.3f), Rnd(-0.7f, 0.7f), 1.5f, -0.25f, Col(0xF2F6FF78)); break;      // clouds
                    case 4:                                    // slime: drops that fall out of a green mist
                        if (k % 2 == 0) Add(Slime, false, p, drag + Ball * 0.8f, Rnd(0.8f, 1.3f), Rnd(0.12f, 0.26f), 0.05f, 0f, 0.4f, 6f, Col(0xE8FFE0F0));
                        Add(k % 6, false, p, drag, 0.7f, 0.3f, 0.7f, Rnd(-1f, 1f), 1.5f, 0.4f, Col(0x5FC23C5A));
                        break;
                    case 5: Fire(p, drag + Ball * 0.5f, Rnd(0.9f, 1.4f), Rnd(0.7f, 1.1f)); break;      // fire, with smoke and embers
                    case 6:                                    // ice: cold mist and flakes
                        Add(k % 6, false, p, drag, 1f, 0.3f, 0.95f, Rnd(-0.5f, 0.5f), 1.5f, 0.3f, Col(0xBFE2FF50));
                        if (k % 2 == 0) Add(Flake, false, p, drag + Ball * 0.9f, Rnd(1.1f, 1.9f), Rnd(0.14f, 0.3f), 0.08f, Rnd(-2f, 2f), 1.2f, 0.9f, Col(0xFFFFFFFF));
                        if (k % 5 == 0) Add(Star, true, p, drag, 0.6f, 0.6f, 0.04f, 2f, 1f, 0f, Col(0x9ADCFFFF));
                        break;
                    case 8:                                    // lightning: a bolt that jumps from side to side, with branches and flashes
                    {
                        Vector3 bend = Ball * 0.42f, next = Vector3.Lerp(a, b, (i + 1.5f) / n) + bend;
                        if (i == 0) bolt = p;
                        for (int q = 0; q < 4; q++)
                        {
                            var at = Vector3.Lerp(bolt, next, q / 4f) + Ball * 0.03f;
                            Add(Glow, true, at, Vector3.zero, Rnd(0.22f, 0.4f), 0.42f, 0.2f, 0f, 0f, 0f, Col(0x5C9CFFC0));
                            Add(Glow, true, at, Vector3.zero, Rnd(0.16f, 0.3f), 0.15f, 0.06f, 0f, 0f, 0f, Col(0xF4FAFFFF));
                        }
                        bolt = next;
                        if (k % 6 == 0)                        // a branch
                        {
                            Vector3 w = next, go = Ball * 0.34f + Vector3.down * 0.12f;
                            for (int q = 0; q < 6; q++) { w += go + Ball * 0.13f; Add(Glow, true, w, Vector3.zero, Rnd(0.12f, 0.26f), 0.24f - q * 0.025f, 0.05f, 0f, 0f, 0f, Col(0x9CC8FFE0)); }
                        }
                        if (k % 9 == 0) Add(Glow, true, next, Vector3.zero, 0.14f, 3.4f, 2.2f, 0f, 0f, 0f, Col(0x4C86FF48));
                        if (k % 4 == 0) Add(Star, true, next, Ball * 3.5f, Rnd(0.3f, 0.7f), 0.4f, 0.05f, Rnd(-9f, 9f), 0.5f, 5f, Col(0xC8E2FFFF));
                        break;
                    }
                    case 7:                                    // jewels in every colour
                        if (k % 3 == 0)
                        {
                            Color32 c = Color.HSVToRGB(k * 0.137f % 1f, 0.65f, 1f);
                            Add(Gem, false, p, drag + Ball * 1.4f + Vector3.up * 0.8f, Rnd(1f, 1.6f), Rnd(0.2f, 0.34f), 0.08f, Rnd(-5f, 5f), 0.8f, 5f, c);
                            Add(Glow, true, p, drag, 0.6f, 0.4f, 0.05f, 0f, 1f, 1f, new Color32(c.r, c.g, c.b, 0x70));
                        }
                        if (k % 4 == 1) Add(Star, true, p, Ball * 0.6f, 0.5f, 0.65f, 0.04f, 3f, 1f, 0f, Col(0xFFFFFFFF));
                        break;
                }
            }
        }

        // ---- what draws them ----

        internal static Material Plain(string shader, Texture picture, int queue)
        {
            var s = Shader.Find(shader);
            if (s == null) return null;
            var m = new Material(s) { renderQueue = queue, hideFlags = HideFlags.HideAndDontSave };
            if (picture != null) m.mainTexture = picture;
            return m;
        }

        /// <summary>For what shines: the pictures of the sheet, added to what is behind them.</summary>
        internal static Material Shining(int queue)
        {
            if (sheet == null) sheet = Forest.Picture("forest_sheet.png");
            return sheet == null ? null : Plain("Mobile/Particles/Additive", sheet, queue) ?? Plain("Legacy Shaders/Particles/Additive", sheet, queue) ?? Plain("Sprites/Default", sheet, queue);
        }

        /// <summary>Where one picture of the sheet is, for four corners.</summary>
        internal static void Corners(int pic, Vector2[] u, int o)
        {
            float u0 = pic % 4 * 0.25f + 0.003f, v1 = 1f - pic / 4 * 0.25f - 0.003f, e = 0.244f;
            u[o] = new Vector2(u0, v1 - e); u[o + 1] = new Vector2(u0, v1); u[o + 2] = new Vector2(u0 + e, v1); u[o + 3] = new Vector2(u0 + e, v1 - e);
        }

        private static bool Make(int k)
        {
            if (sheet == null) sheet = Forest.Picture("forest_sheet.png");
            if (sheet == null) return false;
            if (mat[k] == null) mat[k] = k == 0 ? Plain("Sprites/Default", sheet, 3000) : Shining(3700);      // what shines is drawn after the dark of the night
            if (mat[k] == null) return false;
            if (mesh[k] == null)
            {
                var t = new int[Most * 6];
                for (int i = 0; i < Most; i++) { int o = i * 4, q = i * 6; t[q] = o; t[q + 1] = o + 1; t[q + 2] = o + 2; t[q + 3] = o; t[q + 4] = o + 2; t[q + 5] = o + 3; }
                mesh[k] = new Mesh { name = "DoggoLeveling_Air", hideFlags = HideFlags.HideAndDontSave };
                mesh[k].MarkDynamic();
                mesh[k].vertices = corners[k];
                mesh[k].uv = uvs[k];
                mesh[k].colors32 = colours[k];
                mesh[k].triangles = t;
                mesh[k].bounds = new Bounds(Vector3.zero, Vector3.one * 18000f);      // always in sight
            }
            go[k] = new GameObject(k == 0 ? "DoggoLeveling_Air" : "DoggoLeveling_Lights");
            go[k].AddComponent<MeshFilter>().sharedMesh = mesh[k];
            var r = go[k].AddComponent<MeshRenderer>();
            r.sharedMaterial = mat[k];
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return true;
        }

        internal static void Clear() { many[0] = many[1] = 0; tried = 0; }

        internal static void Tick()
        {
            dusts = 0;
            if (many[0] + many[1] + was[0] + was[1] == 0) return;
            var pm = PlayerManager.instance;
            if (pm == null || pm.centerEyeAnchor == null) { many[0] = many[1] = 0; return; }
            Vector3 eye = pm.centerEyeAnchor.transform.position;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            for (int k = 0; k < 2; k++)
            {
                if (many[k] + was[k] == 0) continue;
                if (go[k] == null)
                {
                    if (tried > 6) { many[k] = was[k] = 0; continue; }
                    bool made = false;
                    try { made = Make(k); } catch (Exception e) { Safe.WarnOnce("air", "dust and trails: " + e); }
                    if (!made) { tried++; many[k] = was[k] = 0; continue; }
                }
                var all = bits[k];
                var v = corners[k];
                var u = uvs[k];
                var c = colours[k];
                for (int i = 0; i < many[k];)
                {
                    all[i].Age += dt;
                    if (all[i].Age >= all[i].Life) { all[i] = all[--many[k]]; continue; }
                    var b = all[i];
                    float t = b.Age / b.Life;
                    if (b.Strip)
                    {
                        var side = Vector3.Cross(b.Way - b.At, eye - (b.At + b.Way) * 0.5f).normalized * (b.From * 0.5f);
                        int w = i * 4;
                        v[w] = b.At - side; v[w + 1] = b.Way - side; v[w + 2] = b.Way + side; v[w + 3] = b.At + side;
                        Corners(b.Pic, u, w);
                        float mid = (u[w].y + u[w + 1].y) * 0.5f; for (int j = 0; j < 4; j++) u[w + j].y = mid;      // straight through the middle of the soft light
                        c[w] = c[w + 1] = c[w + 2] = c[w + 3] = new Color32(b.Colour.r, b.Colour.g, b.Colour.b, (byte)(b.Colour.a * (1f - t * t)));
                        i++;
                        continue;
                    }
                    b.Way *= Mathf.Exp(-b.Slow * dt);
                    b.Way.y -= b.Falls * dt;
                    b.At += b.Way * dt;
                    b.Spin += b.Turn * dt;
                    all[i] = b;
                    var to = eye - b.At;
                    float far = to.magnitude, s = Mathf.Lerp(b.From, b.To, 1f - (1f - t) * (1f - t)) * 0.5f, a = b.Colour.a * (t < 0.12f ? t / 0.12f : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.65f));
                    if (far < 1.6f) a *= Mathf.Clamp01((far - 0.5f) / 1.1f);      // never a wall of smoke in your face
                    var z = far > 0.01f ? to / far : Vector3.forward;
                    var x = Vector3.Cross(Vector3.up, z).normalized;
                    var y = Vector3.Cross(z, x);
                    float co = Mathf.Cos(b.Spin) * s, si = Mathf.Sin(b.Spin) * s;
                    Vector3 X = x * co + y * si, Y = y * co - x * si;
                    int o = i * 4;
                    v[o] = b.At - X - Y; v[o + 1] = b.At - X + Y; v[o + 2] = b.At + X + Y; v[o + 3] = b.At + X - Y;
                    Corners(b.Pic, u, o);
                    c[o] = c[o + 1] = c[o + 2] = c[o + 3] = new Color32(b.Colour.r, b.Colour.g, b.Colour.b, (byte)a);
                    i++;
                }
                for (int o = many[k] * 4; o < was[k] * 4; o++) v[o] = new Vector3(0f, -50f, 0f);
                was[k] = many[k];
                mesh[k].vertices = v;
                mesh[k].uv = u;
                mesh[k].colors32 = c;
                if (go[k].activeSelf != many[k] > 0) go[k].SetActive(many[k] > 0);      // nothing in the air: nothing to draw
            }
        }
    }
}
