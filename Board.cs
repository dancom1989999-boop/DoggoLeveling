// A flat board in the world that the mod draws itself: boxes, pictures and letters, all in one shape with one picture (art/board.bin). The Quest menu and
// the window for updates are made with it. The same as board.c of the Quest version. Everything is in millimetres from the top left corner of the board,
// and colours are 0xRRGGBBAA.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AoQShared;
using UnityEngine;
using UnityEngine.Rendering;

namespace DoggoLeveling
{
    internal sealed class Board
    {
        internal const int Text_ = 0, Bold = 1, Head = 2, Tiny = 3;         // letters to read, thick ones, titles, and small ones for small text

        // ---- the picture ----

        private struct Glyph { internal float X, Y, W, H, Ox, Oy, Go; }     // where it is on the picture, where it starts from the pen, and how far the pen goes
        private sealed class Font { internal float Em; internal Glyph[] G; internal ushort[] At = new ushort[65536]; internal sbyte[] Pairs; }      // At: the place of a letter in G, + 1
        private struct Pic { internal string Name; internal float X, Y, W, H; }
        private const int Pairs = 95;                                        // letters 32 to 126: how much closer two of them stand
        private static Font[] fonts;
        private static Pic[] pics;
        private static float wide, high;
        private static byte[] png;
        private static bool read;
        private static Texture2D picture;
        internal const float Blur = -0.9f;                       // the graphics card likes to take a copy that is too small, and then the letters are blurred
        private static readonly Material[] paint = new Material[2];

        private static bool Read()
        {
            if (read) return pics != null;
            read = true;
            using (var stream = typeof(Board).Assembly.GetManifestResourceStream("board.bin"))
            {
                if (stream == null) { Safe.Log?.LogWarning("board.bin is missing from the mod: there is no Quest menu"); return false; }
                using (var r = new BinaryReader(stream))
                {
                    if (r.ReadInt32() != 0x44524231) return false;
                    wide = r.ReadInt32(); high = r.ReadInt32();
                    int f = r.ReadInt32(), p = r.ReadInt32();
                    var all = new Font[f];
                    for (int i = 0; i < f; i++)
                    {
                        all[i] = new Font { Em = r.ReadSingle() };
                        r.ReadSingle(); r.ReadSingle();
                        all[i].G = new Glyph[r.ReadInt32()];
                        for (int n = 0; n < all[i].G.Length; n++)
                        {
                            int code = r.ReadUInt16();
                            var g = new Glyph { X = r.ReadUInt16(), Y = r.ReadUInt16(), W = r.ReadUInt16(), H = r.ReadUInt16() };
                            r.ReadUInt16();
                            g.Ox = r.ReadSingle(); g.Oy = r.ReadSingle(); g.Go = r.ReadSingle();
                            all[i].G[n] = g;
                            all[i].At[code] = (ushort)(n + 1);
                        }
                        all[i].Pairs = (sbyte[])(Array)r.ReadBytes(Pairs * Pairs);
                        r.ReadBytes(3);
                    }
                    var list = new Pic[p];
                    for (int i = 0; i < p; i++) list[i] = new Pic { Name = Encoding.ASCII.GetString(r.ReadBytes(24)).TrimEnd('\0'), X = r.ReadUInt16(), Y = r.ReadUInt16(), W = r.ReadUInt16(), H = r.ReadUInt16() };
                    r.ReadInt32();
                    png = r.ReadBytes(r.ReadInt32());
                    if (p != P.COUNT || f != 4) { Safe.Log?.LogWarning("board.bin does not fit this version"); return false; }
                    fonts = all;
                    pics = list;
                }
            }
            return true;
        }

        /// <summary>What it is painted with. over: drawn after everything else, so no wall hides it.</summary>
        internal static Material Paint(bool over)
        {
            int k = over ? 1 : 0;
            if (paint[k] != null && picture != null) return paint[k];
            if (!Read()) return null;
            if (picture == null)
            {
                picture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "DoggoLeveling_Board", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
                picture.LoadImage(png, true);
                picture.mipMapBias = Blur;
            }
            var ui = over ? Shader.Find("UI/Default") : null;
            var shader = ui != null ? ui : Shader.Find("Sprites/Default");
            if (shader == null) return null;
            var m = new Material(shader) { name = "DoggoLeveling_Board", hideFlags = HideFlags.HideAndDontSave, mainTexture = picture };
            if (over) { m.renderQueue = 4000; if (ui != null) m.SetFloat("unity_GUIZTestMode", 8f); }
            return paint[k] = m;
        }

        internal static bool Ready => Paint(false) != null;
        /// <summary>A plain white dot of the picture, for something in one colour.</summary>
        internal static Vector2 White { get { if (pics == null) return Vector2.zero; var p = pics[P.FULL]; return new Vector2((p.X + 6f) / wide, 1f - (p.Y + 6f) / high); } }

        /// <summary>The picture with this name, or -1.</summary>
        internal static int Named(string name)
        {
            if (!Read()) return -1;
            if (byName == null) { byName = new Dictionary<string, int>(); for (int i = 0; i < pics.Length; i++) byName[pics[i].Name] = i; }
            return byName.TryGetValue(name, out int at) ? at : -1;
        }
        private static Dictionary<string, int> byName;

        // ---- the sheet ----

        private static Vector3[] places = new Vector3[16384];
        private static Vector2[] spots = new Vector2[16384];
        private static Color32[] tints = new Color32[16384];
        private static int n;                                                // corners so far, four to a piece
        private static float clipTop = float.MinValue, clipLow = float.MaxValue;
        /// <summary>Text in one colour: its color tags count for nothing.</summary>
        internal static bool Plain;

        internal static void Start() { Read(); n = 0; Clip(); Plain = false; }
        /// <summary>From now on only what is between these two is drawn.</summary>
        internal static void Clip(float top = float.MinValue, float bottom = float.MaxValue) { clipTop = top; clipLow = bottom; }

        /// <summary>From x0, y0 to x1, y1, with this part of the picture: u and v in its dots.</summary>
        private static bool Piece(float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, uint c)
        {
            if (y1 <= clipTop || y0 >= clipLow || x1 <= x0 || y1 <= y0 || (c & 255) == 0 || n > 64000) return false;
            if (y0 < clipTop) { v0 += (v1 - v0) * (clipTop - y0) / (y1 - y0); y0 = clipTop; }
            if (y1 > clipLow) { v1 -= (v1 - v0) * (y1 - clipLow) / (y1 - y0); y1 = clipLow; }
            if (n + 4 > places.Length) { Array.Resize(ref places, n * 2); Array.Resize(ref spots, n * 2); Array.Resize(ref tints, n * 2); }
            u0 /= wide; u1 /= wide; v0 = 1f - v0 / high; v1 = 1f - v1 / high;
            var t = new Color32((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c);
            places[n] = new Vector3(x0, y0); spots[n] = new Vector2(u0, v0); tints[n++] = t;
            places[n] = new Vector3(x1, y0); spots[n] = new Vector2(u1, v0); tints[n++] = t;
            places[n] = new Vector3(x1, y1); spots[n] = new Vector2(u1, v1); tints[n++] = t;
            places[n] = new Vector3(x0, y1); spots[n] = new Vector2(u0, v1); tints[n++] = t;
            return true;
        }

        private static readonly float[] xs = new float[4], ys = new float[4], us = new float[4], vs = new float[4];
        /// <summary>Nine pieces of a round picture: its corners stay round, and what is between them is made longer.</summary>
        private static void Nine(int pic, float x, float y, float w, float h, float r, float over, uint c)
        {
            var p = pics[pic];
            float half = p.W / 2f;
            xs[0] = x - over; xs[1] = x + r; xs[2] = x + w - r; xs[3] = x + w + over;
            ys[0] = y - over; ys[1] = y + r; ys[2] = y + h - r; ys[3] = y + h + over;
            us[0] = p.X; us[1] = us[2] = p.X + half; us[3] = p.X + p.W;
            vs[0] = p.Y; vs[1] = vs[2] = p.Y + half; vs[3] = p.Y + p.H;
            for (int i = 0; i < 3; i++) for (int k = 0; k < 3; k++) Piece(xs[k], ys[i], xs[k + 1], ys[i + 1], us[k], vs[i], us[k + 1], vs[i + 1], c);
        }

        internal static void Box(float x, float y, float w, float h, float round, uint c)
        {
            if (pics == null) return;
            round = Mathf.Min(round, Mathf.Min(w, h) / 2f);
            if (round > 0.5f) { Nine(P.DISC, x, y, w, h, round, round * 2f / 48f, c); return; }
            var p = pics[P.FULL];
            Piece(x, y, x + w, y + h, p.X + 5, p.Y + 5, p.X + 7, p.Y + 7, c);
        }
        /// <summary>Soft all around, for a shadow.</summary>
        internal static void Shade(float x, float y, float w, float h, float far, uint c) { if (pics != null) Nine(P.SOFT, x - far / 2f, y - far / 2f, w + far, h + far, Mathf.Min(far, Mathf.Min(w + far, h + far) / 2f), 0f, c); }
        /// <summary>Brightest in its middle.</summary>
        internal static void Glow(float x, float y, float w, float h, uint c) { if (pics == null) return; var p = pics[P.SOFT]; Piece(x, y, x + w, y + h, p.X, p.Y, p.X + p.W, p.Y + p.H, c); }

        private static bool Has(int pic) => pics != null && pic >= 0 && pic < pics.Length;
        /// <summary>Whole, as large as fits, in the middle.</summary>
        internal static void Picture(int pic, float x, float y, float w, float h, uint c = 0xFFFFFFFF)
        {
            if (!Has(pic)) return;
            var p = pics[pic];
            float k = Mathf.Min(w / p.W, h / p.H), pw = p.W * k, ph = p.H * k;
            x += (w - pw) / 2f; y += (h - ph) / 2f;
            Piece(x, y, x + pw, y + ph, p.X, p.Y, p.X + p.W, p.Y + p.H, c);
        }
        /// <summary>Fills the place; what is too much is cut off.</summary>
        internal static void Fill(int pic, float x, float y, float w, float h, uint c = 0xFFFFFFFF)
        {
            if (!Has(pic)) return;
            var p = pics[pic];
            float k = Mathf.Max(w / p.W, h / p.H), uw = w / k, vh = h / k, u = p.X + (p.W - uw) / 2f, v = p.Y + (p.H - vh) / 2f;
            Piece(x, y, x + w, y + h, u, v, u + uw, v + vh, c);
        }
        /// <summary>Turned around its middle.</summary>
        internal static void Turned(int pic, float mx, float my, float w, float degrees, uint c = 0xFFFFFFFF)
        {
            if (!Has(pic)) return;
            var p = pics[pic];
            float a = degrees * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a), hw = w / 2f, hh = w * p.H / p.W / 2f, tall = Mathf.Abs(hw * sn) + Mathf.Abs(hh * cs);
            if (my - tall < clipTop || my + tall > clipLow) return;          // it can't be cut: it is there when all of it is
            int k = n;
            if (!Piece(mx - hw, my - hh, mx + hw, my + hh, p.X, p.Y, p.X + p.W, p.Y + p.H, c)) return;
            for (int i = 0; i < 4; i++) { float x = places[k + i].x - mx, y = places[k + i].y - my; places[k + i] = new Vector3(mx + x * cs + y * sn, my - x * sn + y * cs); }
        }

        // ---- letters ----

        private struct Pen { internal int Base, Font, Was; internal float Size, Times; internal uint BaseC, C; }
        private static Pen PenOf(float size, int font, uint c) => new Pen { Base = font, Font = font, Size = size, Times = 1f, BaseC = c, C = c };

        private static bool Starts(string s, int at, string what) => string.CompareOrdinal(s, at, what, 0, what.Length) == 0;
        /// <summary>A tag at this place: the pen changes, and the text goes on behind it.</summary>
        private static bool Tag(string s, ref int at, ref Pen p)
        {
            if (s[at] != '<' || at + 1 >= s.Length || !(s[at + 1] == '/' || s[at + 1] >= 'a' && s[at + 1] <= 'z')) return false;
            int end = s.IndexOf('>', at, Mathf.Min(40, s.Length - at));
            if (end < 0) return false;
            if (Starts(s, at, "<b>")) { if (p.Base != Head) p.Font = Bold; }
            else if (Starts(s, at, "</b>")) p.Font = p.Base;
            else if (Starts(s, at, "<color=#")) { if (!Plain && uint.TryParse(s.Substring(at + 8, end - at - 8), System.Globalization.NumberStyles.HexNumber, null, out uint v)) p.C = end - at - 8 > 6 ? v : v << 8 | p.BaseC & 255; }
            else if (Starts(s, at, "</color>")) p.C = p.BaseC;
            else if (Starts(s, at, "<size=")) { if (float.TryParse(s.Substring(at + 6, end - at - 6).TrimEnd('%'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float part)) p.Times = part / 100f; }
            else if (Starts(s, at, "</size>")) p.Times = 1f;
            at = end + 1;
            return true;
        }
        private static bool Find(ref int font, int code, out Glyph g)
        {
            int at = fonts[font].At[code];
            if (at == 0 && fonts[Bold].At[code] != 0) { font = Bold; at = fonts[Bold].At[code]; }
            if (at == 0) at = fonts[font].At['?'];
            g = at > 0 ? fonts[font].G[at - 1] : default;
            return at > 0;
        }
        /// <summary>One letter at x. Returns how far the pen goes.</summary>
        private static float Letter(ref Pen p, int code, float x, float y, bool draw)
        {
            float size = p.Size * p.Times;
            int f = p.Font == Text_ && size < 31f && fonts[Tiny].At[code] != 0 ? Tiny : p.Font;
            if (!Find(ref f, code, out var g)) return 0f;
            float k = size / fonts[f].Em, close = p.Was >= 32 && p.Was < 127 && code >= 32 && code < 127 ? fonts[f].Pairs[(p.Was - 32) * Pairs + code - 32] * size / 256f : 0f;
            p.Was = code;
            if (draw && g.W > 0) Piece(x + close + g.Ox * k, y + g.Oy * k, x + close + (g.Ox + g.W) * k, y + (g.Oy + g.H) * k, g.X, g.Y, g.X + g.W, g.Y + g.H, p.C);
            return g.Go * k + close;
        }
        private static float Line(float x, float y, float size, int font, uint c, string s, bool draw)
        {
            if (fonts == null || s == null) return x;
            var p = PenOf(size, font, c);
            for (int i = 0; i < s.Length && s[i] != '\n';) if (!Tag(s, ref i, ref p)) x += Letter(ref p, s[i++], x, y, draw);
            return x;
        }

        /// <summary>One line. y: the line that the letters stand on. b, color and size tags work. Returns where it ends.</summary>
        internal static float Text(float x, float y, float size, int font, uint c, string s) => Line(x, y, size, font, c, s, true);
        internal static float Wide(string s, float size, int font) => Line(0f, 0f, size, font, 0, s, false);
        /// <summary>It ends there. Returns where it starts.</summary>
        internal static float Right(float right, float y, float size, int font, uint c, string s) { float x = right - Wide(s, size, font); Text(x, y, size, font, c, s); return x; }
        internal static void Middle(float middle, float y, float size, int font, uint c, string s) => Text(middle - Wide(s, size, font) / 2f, y, size, font, c, s);
        /// <summary>This size, or a smaller one with which it fits.</summary>
        internal static float Fit(string s, float size, int font, float w) { float l = Wide(s, size, font); return l <= w || l <= 0f ? size : size * w / l; }

        /// <summary>Text over several lines, cut where it has to be. y: the top. A line break is a space, two are a new paragraph, and "- " starts a point. Returns how high it is.</summary>
        internal static float Words(float x, float y, float w, float size, float line, int font, uint c, string s, bool draw = true)
        {
            if (fonts == null || string.IsNullOrEmpty(s)) return 0f;
            var p = PenOf(size, font, c);
            float at = 0f, down = y + size * 0.82f, into = 0f;               // into: how far a point's other lines stand to the right
            bool first = true, any = false;
            for (int i = 0; i < s.Length;)
            {
                if (s[i] == '\n' || s[i] == ' ')
                {
                    int breaks = 0;
                    while (i < s.Length && (s[i] == '\n' || s[i] == ' ')) if (s[i++] == '\n') breaks++;
                    if (breaks > 1 && any) { down += line * 1.45f; at = into = 0f; first = true; }
                    else if (breaks > 0 && any && Starts(s, i, "- ")) { down += line * 1.1f; at = into = 0f; first = true; }
                }
                if (i >= s.Length) break;
                if (first && Starts(s, i, "- ")) { if (draw) Box(x + size * 0.12f, down - size * 0.38f, size * 0.2f, size * 0.2f, size * 0.1f, c); at = into = size * 0.62f; i += 2; if (i >= s.Length) break; }
                var q = p;                                                   // how long the next word is, with the tags in it
                q.Was = 0;
                int t = i;
                float far = 0f;
                while (t < s.Length && s[t] != ' ' && s[t] != '\n') if (!Tag(s, ref t, ref q)) far += Letter(ref q, s[t++], 0f, 0f, false);
                var z = p;
                z.Was = 0;
                float space = first || at <= into ? 0f : Letter(ref z, ' ', 0f, 0f, false);
                if (far > 0f && at + space + far > w && at > into) { down += line; at = into; space = 0f; }
                at += space;
                p.Was = 0;
                while (i < t) if (!Tag(s, ref i, ref p)) at += Letter(ref p, s[i++], x + at, down, draw);
                if (far > 0f) { first = false; any = true; }
            }
            return any ? down - y + line - size * 0.82f : 0f;
        }

        // ---- in the world ----

        internal GameObject Go { get; private set; }
        internal float W { get; private set; }
        internal float H { get; private set; }
        private Mesh mesh;
        private static int[] corners = new int[0];

        internal bool There => Go != null && mesh != null;
        internal void Gone()
        {
            if (Go != null) UnityEngine.Object.Destroy(Go);
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
            Go = null; mesh = null;
        }

        /// <summary>What was drawn since Start goes on this board; it is made if it is not there. over: nothing hides it.</summary>
        internal GameObject Show(string name, float w, float h, int order, bool over = false)
        {
            var mat = Paint(over);
            if (mat == null) return null;
            if (!There)
            {
                Gone();
                mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                Go = new GameObject(name);
                Go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = Go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat; r.sortingOrder = order; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            }
            W = w; H = h;
            for (int i = 0; i < n; i++) places[i] = new Vector3((places[i].x - w / 2f) / 1000f, (h / 2f - places[i].y) / 1000f, 0f);
            int most = n / 4 * 6;
            if (corners.Length < most)
            {
                corners = new int[places.Length / 4 * 6];
                for (int i = 0, k = 0; i < corners.Length; k += 4) { corners[i++] = k; corners[i++] = k + 1; corners[i++] = k + 2; corners[i++] = k; corners[i++] = k + 2; corners[i++] = k + 3; }
            }
            mesh.Clear();
            mesh.SetVertices(places, 0, n);
            mesh.SetUVs(0, spots, 0, n);
            mesh.SetColors(tints, 0, n);
            mesh.SetTriangles(corners, 0, most, 0);
            n = 0;                                                           // they are in metres now: nobody may draw on
            return Go;
        }
    }
}
