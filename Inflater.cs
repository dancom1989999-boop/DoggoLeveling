// Unpacks what zlib packed (without its own head). The game's own runtime needs an extra file on the PC for that, so the mod does it by itself.
// The same as unpack() in forest.c of the Quest version.
using System;

namespace DoggoLeveling
{
    internal sealed class Inflater
    {
        private sealed class Codes { internal readonly int[] Count = new int[16]; internal readonly int[] Symbol = new int[288]; }

        private static readonly int[] LengthFrom = { 3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258 };
        private static readonly int[] LengthBits = { 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0 };
        private static readonly int[] BackFrom = { 1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193, 257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577 };
        private static readonly int[] BackBits = { 0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13 };
        private static readonly int[] Order = { 16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15 };

        private readonly byte[] data;
        private int at, count;
        private uint bits;

        private Inflater(byte[] packed) => data = packed;

        /// <summary>The bytes, or an error if they are not whole.</summary>
        internal static byte[] All(byte[] packed, int size)
        {
            var o = new byte[size];
            if (!new Inflater(packed).Run(o)) throw new Exception("the forest in the mod is damaged");
            return o;
        }

        private int Take(int n)
        {
            while (count < n) { bits |= (uint)(at < data.Length ? data[at] : 0) << count; at++; count += 8; }
            int v = (int)(bits & ((1u << n) - 1u));
            bits >>= n;
            count -= n;
            return v;
        }

        private static void Make(Codes c, int[] len, int from, int n)
        {
            var next = new int[16];
            Array.Clear(c.Count, 0, 16);
            for (int i = 0; i < n; i++) c.Count[len[from + i]]++;
            c.Count[0] = 0;
            for (int i = 1; i < 15; i++) next[i + 1] = next[i] + c.Count[i];
            for (int i = 0; i < n; i++) if (len[from + i] != 0) c.Symbol[next[len[from + i]]++] = i;
        }

        private int Symbol(Codes c)
        {
            int code = 0, first = 0, index = 0;
            for (int l = 1; l < 16; l++)
            {
                code |= Take(1);
                int n = c.Count[l];
                if (code - n < first) return c.Symbol[index + code - first];
                index += n;
                first = (first + n) << 1;
                code <<= 1;
            }
            return -1;
        }

        private bool Run(byte[] o)
        {
            Codes letters = new Codes(), backs = new Codes();
            int done = 0;
            bool last;
            do
            {
                last = Take(1) == 1;
                int type = Take(2);
                var len = new int[320];
                if (type == 0)
                {
                    at -= count / 8; bits = 0; count = 0;      // whole bytes that were read too early go back
                    int n = data[at] | data[at + 1] << 8;
                    at += 4;
                    if (done + n > o.Length || at + n > data.Length) return false;
                    Buffer.BlockCopy(data, at, o, done, n);
                    done += n; at += n;
                    continue;
                }
                if (type == 1)
                {
                    for (int i = 0; i < 288; i++) len[i] = i < 144 ? 8 : i < 256 ? 9 : i < 280 ? 7 : 8;
                    Make(letters, len, 0, 288);
                    for (int i = 0; i < 30; i++) len[i] = 5;
                    Make(backs, len, 0, 30);
                }
                else if (type == 2)
                {
                    int nl = Take(5) + 257, nd = Take(5) + 1, nc = Take(4) + 4, i = 0;
                    for (int k = 0; k < nc; k++) len[Order[k]] = Take(3);
                    Make(letters, len, 0, 19);
                    len = new int[320];
                    while (i < nl + nd)
                    {
                        int v = Symbol(letters), n = 1, was = 0;
                        if (v < 0) return false;
                        if (v < 16) was = v;
                        else if (v == 16) { if (i == 0) return false; was = len[i - 1]; n = 3 + Take(2); }
                        else n = v == 17 ? 3 + Take(3) : 11 + Take(7);
                        if (i + n > nl + nd) return false;
                        while (n-- > 0) len[i++] = was;
                    }
                    Make(backs, len, nl, nd);
                    Make(letters, len, 0, nl);
                }
                else return false;
                while (true)
                {
                    int v = Symbol(letters);
                    if (v < 0 || at > data.Length + 4) return false;
                    if (v == 256) break;
                    if (v < 256) { if (done >= o.Length) return false; o[done++] = (byte)v; continue; }
                    v -= 257;
                    if (v >= 29) return false;
                    int n = LengthFrom[v] + Take(LengthBits[v]), d = Symbol(backs);
                    if (d < 0 || d >= 30) return false;
                    d = BackFrom[d] + Take(BackBits[d]);
                    if (d > done || done + n > o.Length) return false;
                    while (n-- > 0) { o[done] = o[done - d]; done++; }
                }
            } while (!last);
            return done == o.Length;
        }
    }
}
