// More custom handles and grips. Each one is a line: its name and how to draw it, for x and y from 0 to 1.
// Everything repeats without a seam. Only add at the end: players' choices are saved by place in the list.
using System;
using UnityEngine;
using static DoggoLeveling.Skins;

namespace DoggoLeveling
{
    internal static class Art
    {
        internal static readonly Skin[] More =
        {
            H("dragon_green", "Dragon scales", 0x3FA34D, (x, y) => Mix(0x0B2A14, 0x6BE07A, Scale(x, y, 6f))),
            H("dragon_red", "Fire dragon", 0xD4381F, (x, y) => Over(Mix(0x2A0606, 0xE8401F, Scale(x, y, 6f)), 0xFFC24A, Scale(x, y, 6f) * 1.6f - 1.05f)),
            H("mermaid", "Mermaid", 0x2FC6C0, (x, y) => Over(Mix(0x0B4F6C, 0x36E0C8, Scale(x, y, 6f)), 0xB06BFF, Cloud(x, y, 3f) * 1.4f - 0.4f)),
            H("magma", "Magma cracks", 0xFF5A14, (x, y) => Over(Mix(0x14100F, 0x2C211D, Cloud(x, y, 8f)), 0xFF6A14, 1f - Crack(x, y, 5f) * 7f)),
            H("icecrack", "Frozen lake", 0xA8E4FF, (x, y) => Over(Mix(0x4FA9DC, 0xBFEBFF, Cloud(x, y, 4f)), 0xFFFFFF, 1f - Crack(x, y, 4f) * 9f)),
            H("void", "Void cracks", 0x8A2BE2, (x, y) => Over(Mix(0x05030A, 0x150A24, Cloud(x, y, 6f)), 0xB64CFF, 1f - Crack(x, y, 5f) * 7f)),
            H("glass", "Stained glass", 0x5AA0E0, (x, y) => Over(Hue(Cell(x, y, 5f), 0.75f, 0.95f), 0x101010, 1f - Crack(x, y, 5f) * 12f)),
            H("marble_white", "White marble", 0xE6E6E8, (x, y) => Mix(0x7E828C, 0xF6F6F4, 3f * Abs(Turn(y * 2f + Cloud(x, y, 4f) * 2f)))),
            H("marble_black", "Black marble", 0x2A2A30, (x, y) => Mix(0xE0B040, 0x101014, 7f * Abs(Turn(x + y * 2f + Cloud(x, y, 4f) * 2f)))),
            H("jade", "Jade", 0x2FAF7A, (x, y) => Mix(0x0F6B45, 0x8CF0BE, 0.5f * Abs(Turn(y * 2f + Cloud(x, y, 3f) * 2f)) + 0.6f * Cloud(x, y, 6f))),
            H("amethyst", "Amethyst", 0x9A4FE0, (x, y) => Mix(0x3A1266, 0xD9A6FF, Cell(x, y, 6f) * 0.7f + Crack(x, y, 6f) * 0.6f)),
            H("oak", "Oak", 0x9C6B3A, (x, y) => Mix(0x5E3A1B, 0xC08A4E, Wave(x * 5f + Cloud(x, y, 2f) * 2.5f) * 0.7f + Cloud(x, y, 24f) * 0.3f)),
            H("darkwood", "Dark wood", 0x4A2E1C, (x, y) => Mix(0x1E110A, 0x6B432A, Wave(x * 5f + Cloud(x, y, 2f) * 2.5f) * 0.7f + Cloud(x, y, 24f) * 0.3f)),
            H("camo_arctic", "Arctic camo", 0xD6DEE6, (x, y) => Over(Over(Mix(0xF2F5F8, 0xF2F5F8, 0f), 0xB4C0CC, Edge(Cloud(x, y, 4f) - 0.5f)), 0x6E7C8C, Edge(Cloud(y, x, 5f) - 0.62f))),
            H("camo_desert", "Desert camo", 0xC8A66E, (x, y) => Over(Over(Mix(0xDCC08A, 0xDCC08A, 0f), 0xA67C48, Edge(Cloud(x, y, 4f) - 0.5f)), 0x5E4426, Edge(Cloud(y, x, 5f) - 0.62f))),
            H("camo_pink", "Pink camo", 0xF07AB0, (x, y) => Over(Over(Mix(0xFFB8D8, 0xFFB8D8, 0f), 0xF0589C, Edge(Cloud(x, y, 4f) - 0.5f)), 0x8C1F56, Edge(Cloud(y, x, 5f) - 0.62f))),
            H("leopard", "Leopard", 0xD99A3C, (x, y) => Over(Mix(0xE8B45A, 0xD08C34, Cloud(x, y, 4f)), 0x2A1808, Edge(0.09f - Abs(Seed(x, y, 6f) - 0.27f)))),
            H("snowleopard", "Snow leopard", 0xD8DCE2, (x, y) => Over(Mix(0xF4F6F8, 0xC4CAD2, Cloud(x, y, 4f)), 0x2A2E36, Edge(0.09f - Abs(Seed(x, y, 6f) - 0.27f)))),
            H("zebra", "Zebra", 0xFFFFFF, (x, y) => Mix(0xFFFFFF, 0x101012, Edge(Turn(y * 4f + 0.35f * Turn(x) + 0.12f * Turn(x * 3f + y * 2f))))),
            H("racing", "Racing", 0xFFFFFF, (x, y) => Mix(0x101012, 0xFAFAFA, Check(x, y, 8f))),
            H("honey", "Honeycomb", 0xF2A81D, (x, y) => Over(Mix(0xF9B52A, 0xD9820F, Cloud(x, y, 5f)), 0x4A2606, Edge(0.09f - Hex(x, y)))),
            H("plaid_red", "Red plaid", 0xB3202A, (x, y) => Over(Mix(0xC4242E, 0x3A0A0E, 0.45f * Edge(Turn(x * 3f)) + 0.45f * Edge(Turn(y * 3f))), 0xF4D35E, Edge(Turn(x * 3f + 0.25f) - 0.97f) + Edge(Turn(y * 3f + 0.25f) - 0.97f))),
            H("plaid_blue", "Blue plaid", 0x24569C, (x, y) => Over(Mix(0x2E6BC0, 0x0A1C38, 0.45f * Edge(Turn(x * 3f)) + 0.45f * Edge(Turn(y * 3f))), 0xFFFFFF, Edge(Turn(x * 3f + 0.25f) - 0.97f) + Edge(Turn(y * 3f + 0.25f) - 0.97f))),
            H("blossom", "Cherry blossom", 0xF7A8C4, (x, y) => Over(Over(Mix(0x3B2A4A, 0x5A3A5E, Cloud(x, y, 3f)), 0xFFC0D8, Edge(Flower(x, y, 4f))), 0xFFE27A, Edge(0.07f - Middle(x, y, 4f)))),
            H("daisy", "Daisies", 0x6CC04A, (x, y) => Over(Over(Mix(0x3F8F35, 0x76C95A, Cloud(x, y, 5f)), 0xFFFFFF, Edge(Flower(x, y, 4f))), 0xFFC61A, Edge(0.1f - Middle(x, y, 4f)))),
            H("hearts", "Hearts", 0xFF5C8A, (x, y) => Over(Mix(0xFFD9E6, 0xFFC2D6, y), 0xF0265E, Edge(Heart(x, y, 4f)))),
            H("confetti", "Confetti", 0xFFFFFF, (x, y) => Blend(Rgb(0xF7F7FA), Hue(Cell(x, y, 9f), 0.8f, 1f), Edge(0.24f - Seed(x, y, 9f)))),
            H("circuit", "Circuit", 0x19D37A, (x, y) => Over(Mix(0x04140E, 0x0A2A1C, Cloud(x, y, 6f)), 0x2BFF9A, Wire(x, y, 8f))),
            H("circuit_red", "Overload", 0xFF3B3B, (x, y) => Over(Mix(0x160406, 0x2C080C, Cloud(x, y, 6f)), 0xFF4A3A, Wire(x, y, 8f))),
            H("grid", "Neon grid", 0xFF3DF0, (x, y) => Over(Mix(0x0A0420, 0x2A0A4A, y), 0xFF4DF0, 1f - 9f * Min(Abs(Rep(x * 6f) - 0.5f), Abs(Rep(y * 6f) - 0.5f)))),
            H("aurora", "Aurora", 0x3CF0B0, (x, y) => Over(Mix(0x04102A, 0x23F0A0, Wave(y * 2f + 0.3f * Turn(x) + 0.12f * Turn(x * 3f)) * 1.2f - 0.25f), 0x9A5CFF, Wave(y * 2f + 0.3f * Turn(x) + 0.3f) - 0.45f)),
            H("sunset", "Sunset", 0xFF7A4D, (x, y) => Over(Mix(0x3A1C71, 0xFF6A5A, Wave(y) * 1.3f), 0xFFD27A, Wave(y) * 3f - 2.2f + 0.3f * Turn(x * 2f + y))),
            H("cotton", "Cotton candy", 0xFFA8E0, (x, y) => Mix(0x8FD8FF, 0xFFA0DC, Cloud(x, y, 3f) * 2f - 0.5f)),
            H("oil", "Oil slick", 0x7A5CC0, (x, y) => Hue(Rep(Cloud(x, y, 3f) * 2f + y), 0.65f, 0.75f)),
            H("steel", "Brushed steel", 0x9AA2AC, (x, y) => Mix(0x6E7680, 0xD2D8DE, Cloud(x, y * 0.05f, 40f) * 0.5f + 0.5f * Wave(y))),
            H("copper", "Copper", 0xC87545, (x, y) => Mix(0x7A3A1C, 0xF2A878, Wave(x + y * 2f) * 0.8f + Cloud(x, y, 20f) * 0.2f)),
            H("rust", "Rust", 0xA04A1E, (x, y) => Over(Mix(0x6A2C12, 0xC8662A, Cloud(x, y, 8f)), 0x5C646C, Edge(Cloud(y, x, 4f) - 0.58f))),
            H("obsidian", "Obsidian", 0x24202E, (x, y) => Mix(0x08070C, 0x4A4460, Cell(x, y, 5f) * 0.6f + 0.25f - Crack(x, y, 5f) * 0.4f)),
            H("emerald", "Emerald", 0x12B866, (x, y) => Mix(0x03502A, 0x6CFFB4, Cell(x, y, 6f) * 0.7f + Crack(x, y, 6f) * 0.6f)),
            H("ruby", "Ruby", 0xD81E3C, (x, y) => Mix(0x52040F, 0xFF7088, Cell(x, y, 6f) * 0.7f + Crack(x, y, 6f) * 0.6f)),
            H("snowfall", "Snowfall", 0x6FA0D0, (x, y) => Over(Mix(0x16305A, 0x5F92CC, Wave(y)), 0xFFFFFF, Edge(0.2f * Cell(x, y, 8f) - Seed(x, y, 8f)))),
            H("bricks", "Bricks", 0xA2452F, (x, y) => Over(Mix(0x8A3524, 0xC05A40, Cloud(x, y, 12f)), 0xD8D0C4, Edge(0.05f - Brick(x, y)))),
            G("wrap_teal", "Teal wrap", (x, y) => Wrap(x, y, 0x0A4644, 0x2FD0C4)),
            G("wrap_orange", "Orange wrap", (x, y) => Wrap(x, y, 0x7A3206, 0xFF8C2A)),
            G("wrap_pink", "Pink wrap", (x, y) => Wrap(x, y, 0x8C2458, 0xFF7AB8)),
            G("wrap_silver", "Silver wrap", (x, y) => Wrap(x, y, 0x5C646E, 0xDCE2E8)),
            G("wrap_lime", "Lime wrap", (x, y) => Wrap(x, y, 0x3A5C08, 0xB4F03A)),
            G("wrap_brown", "Leather wrap", (x, y) => Wrap(x, y, 0x3A2010, 0x9A6236)),
            G("braid_black", "Black braid", (x, y) => Braid(x, y, 0x101013, 0x55555E)),
            G("braid_brown", "Leather braid", (x, y) => Braid(x, y, 0x2E180A, 0xA66C3C)),
            G("braid_red", "Red braid", (x, y) => Braid(x, y, 0x3C060A, 0xE23A40)),
            G("braid_blue", "Blue braid", (x, y) => Braid(x, y, 0x08183C, 0x3C86EA)),
            G("grip_snake", "Snake skin", (x, y) => Mix(0x2A3012, 0xB8B060, Scale(x, y, 8f))),
            G("grip_dragon", "Black dragon", (x, y) => Mix(0x050507, 0x5A5A68, Scale(x, y, 8f))),
            G("grip_honey", "Honeycomb grip", (x, y) => Over(Mix(0x24262A, 0x34383E, y), 0xF2A81D, Edge(0.07f - Hex(x, y)))),
            G("grip_magma", "Magma grip", (x, y) => Over(Mix(0x14100F, 0x2C211D, Cloud(x, y, 8f)), 0xFF6A14, 1f - Crack(x, y, 6f) * 7f)),
            G("grip_marble", "Marble grip", (x, y) => Mix(0x7E828C, 0xF6F6F4, 3f * Abs(Turn(y * 2f + Cloud(x, y, 4f) * 2f)))),
            G("grip_oak", "Oak grip", (x, y) => Mix(0x5E3A1B, 0xC08A4E, Wave(x * 5f + Cloud(x, y, 2f) * 2.5f) * 0.7f + Cloud(x, y, 24f) * 0.3f)),
            G("grip_leopard", "Leopard grip", (x, y) => Over(Mix(0xE8B45A, 0xD08C34, Cloud(x, y, 4f)), 0x2A1808, Edge(0.09f - Abs(Seed(x, y, 6f) - 0.27f)))),
            G("grip_racing", "Racing grip", (x, y) => Mix(0x101012, 0xFAFAFA, Check(x, y, 8f))),
            G("grip_circuit", "Circuit grip", (x, y) => Over(Mix(0x04140E, 0x0A2A1C, Cloud(x, y, 6f)), 0x2BFF9A, Wire(x, y, 8f))),
            G("grip_blossom", "Blossom grip", (x, y) => Over(Over(Mix(0x3B2A4A, 0x5A3A5E, Cloud(x, y, 3f)), 0xFFC0D8, Edge(Flower(x, y, 4f))), 0xFFE27A, Edge(0.07f - Middle(x, y, 4f)))),
            // Painted pictures, made to fit the shape of the handle and grip. They are in the art folder: only put art there that you
            // made or are allowed to give away.
            Painted("fox_both", "Forest and beach fox", 0x8A8A90),
            Painted("philosopher", "The philosopher", 0x4A3D2C),         // from a picture posted on TikTok by @goku_d_meat
            Reward(Painted("million", "1,000,000", 0xD9A83A)),           // only given by the maker of the mod
            Reward(Painted("cat", "Santa cat", 0x8E0F1E))            // only given by the maker of the mod
        };

        private static Skin H(string id, string name, int main, Func<float, float, Color> paint) => new Skin { Id = id, Name = name, Main = Rgb(main), Paint = paint };
        private static Skin Painted(string id, string name, int main) => new Skin { Id = id, Name = name, Main = Rgb(main), Painted = true };
        private static Skin Reward(Skin s) { s.Reward = true; return s; }
        private static Skin G(string id, string name, Func<float, float, Color> paint) => new Skin { Id = id, Name = name, Grip = true, Paint = paint };

        // ---- colours ----

        private static Color Blend(Color a, Color b, float t) => Color.Lerp(a, b, t);
        private static Color Mix(int a, int b, float t) => Color.Lerp(Rgb(a), Rgb(b), t);
        private static Color Over(Color under, int b, float t) => Color.Lerp(under, Rgb(b), t);
        private static Color Hue(float h, float s, float v) => Color.HSVToRGB(Rep(h), s, v);
        private static float Rep(float v) => Mathf.Repeat(v, 1f);
        private static float Abs(float v) => Mathf.Abs(v);
        private static float Min(float a, float b) => Mathf.Min(a, b);

        // ---- shapes ----

        /// <summary>Random points, n by n: how far to the nearest, to the next, and a random number for the nearest.</summary>
        private static Vector3 Points(float x, float y, float n)
        {
            float px = x * n, py = y * n, one = 9f, two = 9f, number = 0f;
            int count = Mathf.RoundToInt(n), cx = Mathf.FloorToInt(px), cy = Mathf.FloorToInt(py);
            for (int i = cx - 1; i <= cx + 1; i++)
                for (int j = cy - 1; j <= cy + 1; j++)
                {
                    int a = (i + count) % count, b = (j + count) % count;       // the same points on opposite edges
                    float dx = i + 0.15f + 0.7f * Hash(a * 0.13f + 0.1f, b * 0.17f + 0.2f) - px, dy = j + 0.15f + 0.7f * Hash(a * 0.19f + 0.3f, b * 0.11f + 0.4f) - py;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < one) { two = one; one = d; number = Hash(a * 0.23f + 0.5f, b * 0.29f + 0.6f); }
                    else if (d < two) two = d;
                }
            return new Vector3(one, two, number);
        }
        private static float Seed(float x, float y, float n) => Points(x, y, n).x;
        private static float Crack(float x, float y, float n) { var p = Points(x, y, n); return p.y - p.x; }
        private static float Cell(float x, float y, float n) => Points(x, y, n).z;

        private static float Scale(float x, float y, float n)
        {
            float row = Mathf.Floor(y * n);
            for (int k = 1; k >= 0; k--)
            {
                float dx = Rep(x * n + Mathf.Repeat(row - k, 2f) * 0.5f) - 0.5f, dy = (Rep(y * n) + k - 0.5f) * 0.8f, d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < 0.62f) return Mathf.Clamp01(1.15f - d * 1.7f);
            }
            return 0f;
        }

        private static float Check(float x, float y, float n) => ((int)(x * n) + (int)(y * n)) % 2;

        /// <summary>How far to the edge of a honeycomb cell.</summary>
        private static float Hex(float x, float y)
        {
            const float tall = 1.7320508f;
            float a = x * 6f, b = y * 4f * tall;
            return Mathf.Max(HexEdge(a, b / tall, tall), HexEdge(a + 0.5f, b / tall + 0.5f, tall));
        }
        private static float HexEdge(float a, float b, float tall)
        {
            float px = Mathf.Abs(Rep(a) - 0.5f), py = Mathf.Abs(Rep(b) - 0.5f) * tall;
            return 0.5f - Mathf.Max(px, px * 0.5f + py * 0.8660254f);
        }

        /// <summary>From the middle of the nearest spot, every other row half a spot over.</summary>
        private static Vector2 Spot(float x, float y, float n) => new Vector2(Rep(x * n + Mathf.Repeat(Mathf.Floor(y * n), 2f) * 0.5f) - 0.5f, Rep(y * n) - 0.5f);
        private static float Middle(float x, float y, float n) => Spot(x, y, n).magnitude;
        private static float Flower(float x, float y, float n) { var p = Spot(x, y, n); return 0.24f + 0.12f * Mathf.Abs(Mathf.Cos(2.5f * Mathf.Atan2(p.y, p.x))) - p.magnitude; }
        private static float Heart(float x, float y, float n)
        {
            var p = Spot(x, y, n) * 3.2f;
            p.y += 0.15f;
            float k = p.x * p.x + p.y * p.y - 1f;
            return p.x * p.x * p.y * p.y * p.y - k * k * k;
        }

        private static float Wire(float x, float y, float n)
        {
            float cx = Mathf.Floor(x * n), cy = Mathf.Floor(y * n), h = Hash(cx * 0.13f + 0.1f, cy * 0.17f + 0.2f), a = Rep(x * n) - 0.5f, b = Rep(y * n) - 0.5f;
            float line = h < 0.45f ? Mathf.Abs(a) : h < 0.9f ? Mathf.Abs(b) : 9f, pad = h > 0.7f ? Mathf.Abs(Mathf.Sqrt(a * a + b * b) - 0.2f) : 9f;
            return 1.3f - Mathf.Min(line, pad) * 14f;
        }

        private static float Brick(float x, float y)
        {
            float a = Rep(x * 4f + Mathf.Repeat(Mathf.Floor(y * 8f), 2f) * 0.5f), b = Rep(y * 8f);
            return Mathf.Min(Mathf.Min(a, 1f - a) * 2f, Mathf.Min(b, 1f - b));
        }

        private static Color Wrap(float x, float y, int dark, int light)
        {
            float t = Rep((x + y) * 4f);
            return Color.Lerp(Rgb(dark) * 0.5f, Mix(dark, light, Mathf.Sin(t * Mathf.PI)), Mathf.Min(t, 1f - t) * 10f);
        }

        private static Color Braid(float x, float y, int dark, int light)
        {
            float u = Rep(x * 4f), t = Rep(y * 6f + ((int)(x * 4f) % 2 == 0 ? u : -u));
            return Mix(dark, light, Mathf.Sin(t * Mathf.PI) * Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(u * Mathf.PI))));
        }
    }
}
