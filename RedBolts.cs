// The kill effect "Red lightning", a reward from the maker of the mod: for five seconds a wave of red lightning runs out from the titan to 20 metres, and bolts
// shoot out of him on all sides. Everyone with the mod sees and hears it. It only looks: it hurts nobody. The same as in extra.c of the Quest version.
using UnityEngine;

namespace DoggoLeveling
{
    internal static class RedBolts
    {
        internal const float Lasts = 5f, Reach = 20f;
        private const int Most = 3;
        private static readonly Vector3[] from = new Vector3[Most];
        private static readonly float[] began = { -100f, -100f, -100f }, ground = new float[Most], reach = new float[Most];
        private static float next;
        private static float Rnd(float a, float b) => Random.Range(a, b);

        /// <summary>at: his nape, there it all begins. high: how far that is over his feet. Out of a giant it goes further, or it would stay inside him.</summary>
        internal static void Start(Vector3 at, float high)
        {
            int i = 0;
            for (int k = 1; k < Most; k++) if (began[k] < began[i]) i = k;       // the oldest one makes room
            from[i] = at; began[i] = Time.time; ground[i] = at.y - high; reach[i] = Mathf.Max(Reach, high * 0.9f);
            Sfx.Play("redbolt", at, 1f, 9f);
            Air.Add(Air.Glow, true, at, Vector3.zero, 0.5f, 6f, 26f, 0f, 0f, 0f, new Color32(0xFF, 0x30, 0x20, 0xA0));
            Air.Add(Air.Glow, true, at, Vector3.zero, 0.25f, 4f, 10f, 0f, 0f, 0f, new Color32(0xFF, 0xD8, 0xD0, 0xFF));
        }

        /// <summary>How far the wave has come: fast first, and at 20 metres when the time is over.</summary>
        internal static float Wide(float age, float far = Reach) { float u = 1f - Mathf.Clamp01(age / Lasts); return far * (1f - u * u); }
        internal static int Going { get { int n = 0; foreach (float b in began) if (Time.time - b < Lasts) n++; return n; } }

        internal static void Tick()
        {
            if (Going == 0 || Time.time < next) return;
            int level = Detail.Level, n = Going;
            next = Time.time + (level < 2 ? 0.15f : 0.1f);
            for (int i = 0; i < Most; i++)
            {
                float age = Time.time - began[i];
                if (age >= Lasts) continue;
                float wide = Wide(age, reach[i]), big = reach[i] / Reach, strong = Mathf.Clamp01((Lasts - age) / 1.2f);
                // the wave: a ring of lightning that runs out over the ground
                int parts = Mathf.Max(10, new[] { 14, 18, 24, 30, 36, 40 }[level] / n);
                Vector3 On(int k) { float q = k * 6.2832f / parts, r = wide + Rnd(-0.09f, 0.09f) * wide; return new Vector3(from[i].x + Mathf.Cos(q) * r, ground[i] + Rnd(0.2f, 2.6f), from[i].z + Mathf.Sin(q) * r); }
                Vector3 first = On(0), a = first;
                for (int k = 1; k <= parts; k++) { var b = k == parts ? first : On(k); Piece(a, b, 1.5f * big, 0.17f, strong); a = b; }
                // from his nape down to the wave
                for (int k = 0; k < (level > 1 ? 2 : 1); k++) Bolt(from[i], On(Random.Range(0, parts)), 1.2f * big, strong, level > 1);
                // and bolts out of his nape, on all sides and a bit up or down, as far as the wave is
                int bolts = Mathf.Max(2, Mathf.RoundToInt(new[] { 3, 4, 6, 8, 9, 10 }[level] * (0.4f + 0.6f * strong) / n));
                float turn = Rnd(0f, 6.283f);
                for (int k = 0; k < bolts; k++)
                {
                    float q = turn + (k + Rnd(-0.35f, 0.35f)) * 6.2832f / bolts;
                    var way = new Vector3(Mathf.Cos(q), Rnd(-0.3f, 0.8f), Mathf.Sin(q)).normalized;
                    var start = from[i];
                    var end = start + way * Mathf.Max(4f, wide * Rnd(0.7f, 1f));
                    end.y = Mathf.Max(end.y, ground[i] + 0.2f);
                    Bolt(start, end, 1.2f * big, strong, level > 1);
                }
                Air.Add(Air.Glow, true, from[i], Vector3.zero, 0.3f, 9f, 7f, 0f, 0f, 0f, new Color32(0xFF, 0x18, 0x10, (byte)(0x58 * strong)));
            }
        }

        /// <summary>One bolt: a crooked line of light, red outside and nearly white inside, for a moment. Some have a branch.</summary>
        private static void Bolt(Vector3 a, Vector3 b, float size, float strong, bool branch)
        {
            float l = Vector3.Distance(a, b), live = Rnd(0.12f, 0.22f);
            int parts = Mathf.Clamp(Mathf.RoundToInt(l / 2f), 2, 8), fork = branch && l > 5f ? Random.Range(1, parts) : -1;
            var p = a;
            for (int i = 1; i <= parts; i++)
            {
                var q = Vector3.Lerp(a, b, i / (float)parts) + (i < parts ? Random.insideUnitSphere * Mathf.Min(1.6f, l * 0.11f) : Vector3.zero);
                Piece(p, q, size * (1.15f - 0.5f * i / parts), live, strong);
                if (i == fork) { var w = q; var go = (b - a) / parts * 0.7f; for (int k = 0; k < 2; k++) { var to = w + go + Random.insideUnitSphere * 1.3f; Piece(w, to, size * 0.5f, live, strong); w = to; } }
                p = q;
            }
            if (Random.Range(0, 3) == 0) Air.Add(Air.Star, true, b, Random.insideUnitSphere * 5f, 0.5f, 0.7f, 0.05f, Rnd(-9f, 9f), 0.5f, 6f, new Color32(0xFF, 0x60, 0x50, 0xFF));
        }
        private static void Piece(Vector3 a, Vector3 b, float wide, float live, float strong)
        {
            Air.Strip(a, b, wide, live, new Color32(0xFF, 0x12, 0x0C, (byte)(0xD0 * strong)));
            Air.Strip(a, b, wide * 0.26f, live, new Color32(0xFF, 0xC8, 0xC0, (byte)(0xFF * strong)));
        }
    }
}
