// The maker of this mod can be the admin of its players without asking, so that points made by cheating can be taken away and rewards given.
// Nobody else can: the other side has to sign a number that is new every time, together with the name of the server and both players, and only
// the maker has the secret half of this key (RSA 2048, SHA-256, PKCS#1 1.5). Admin.cs says what an admin can do. You always see who it is and
// what they change, and your save from before is kept as progress-before-admin.txt.
using System;
using System.Security.Cryptography;
using System.Text;

namespace DoggoLeveling
{
    internal static class Owner
    {
        private const int L = 64;
        private const uint N0 = 0x00f9acc1;                    // -1 / N, for Montgomery's way of multiplying
        private static readonly uint[] N =
        {
            0xc4931cbf, 0xb8bb0d39, 0xb925290c, 0x0c8fb01b, 0xa241158e, 0xbb4146e8, 0xbee386c6, 0x622b5847,
            0xce3c61c6, 0x9fedcd91, 0x808be45e, 0x10428592, 0x8a0252b4, 0x4f96cf7d, 0x13749ad8, 0xec015d21,
            0xf66611be, 0x85690e57, 0x138075ef, 0x7024ef14, 0x26fbe6b9, 0x79459bc4, 0x2041c845, 0xe53595c8,
            0x87325758, 0xbb1bde9d, 0x9f18cc94, 0x83274a0e, 0xe7559dd8, 0x75437f2c, 0xdc0654ea, 0x6fb3966c,
            0xb9353b6a, 0x966fb53f, 0xe2fc50aa, 0x4cc24f33, 0xabe2f86c, 0xd4d4df70, 0xd9ce0ea1, 0xe5e589d7,
            0x17bfd55b, 0x02bec01e, 0xbe51a225, 0x564f0c59, 0xa8ba35cd, 0xe9bb416e, 0xd2288e0a, 0x9bd62a77,
            0x2296a272, 0x36472d50, 0x9032c470, 0x9b49bde6, 0x291809d0, 0x3a237239, 0x3b9e14eb, 0x515ef2db,
            0xb08ac099, 0xd54b27cb, 0x60e60b5b, 0xcad596cf, 0xa19838fd, 0x096ef2fe, 0x77beddd4, 0xbee59d4c,
        };
        private static readonly uint[] R2 =
        {
            0xc53fc490, 0x0a97fd3c, 0xf87df0fa, 0x313a8fc2, 0x10d70d8f, 0xdc54de4e, 0xc7e3b86c, 0x8932b224,
            0xd7d54940, 0x83ba283b, 0x383b53eb, 0xf4bc456a, 0x298b673e, 0xb8e4ab56, 0x3e9fcbdf, 0x57654429,
            0x672a9d9f, 0xf6238043, 0xd1d8e776, 0x32b831c4, 0xb81c59c1, 0x605b3618, 0x2643fa3f, 0xd4c42642,
            0x13322682, 0x829f9943, 0xcfa932cb, 0xf604fddf, 0xf161b6a0, 0x6937a677, 0xc6e82b03, 0x426772cd,
            0x2b44ca8b, 0x3dd0e369, 0x3a57843f, 0x97b11ad6, 0xea192300, 0x2a634db4, 0x02266da7, 0xceec93bd,
            0x382835ad, 0x70b0cb2b, 0x02d24785, 0x92447ee9, 0xcb767a74, 0x960569af, 0x3ad18e46, 0xa57babe3,
            0x19dabe96, 0xac3cb505, 0xa1fff2c5, 0xffcee6ea, 0x262aeddb, 0x48180371, 0xfa961845, 0x48a7c179,
            0xa6abb250, 0x1e238cc4, 0xd095fd28, 0x9bb87952, 0x1960a196, 0x099a0b65, 0x3b8ae951, 0x301fae88,
        };
        private static readonly byte[] Kind = { 0x30, 0x31, 0x30, 0x0d, 0x06, 0x09, 0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x01, 0x05, 0x00, 0x04, 0x20 };      // "this is SHA-256"

        /// <summary>A number nobody can know before, as 32 letters.</summary>
        internal static string Fresh()
        {
            var b = new byte[16];
            using (var r = new RNGCryptoServiceProvider()) r.GetBytes(b);
            return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>What has to be signed. Only plain letters, so that PC and Quest have the same.</summary>
        internal static byte[] Text(string room, int player, int admin, string fresh)
        {
            var s = new StringBuilder("DoggoLeveling admin 1|");
            for (int i = 0; i < room.Length && i < 100; i++) s.Append(room[i] < 127 ? room[i] : '?');
            return Encoding.ASCII.GetBytes(s.Append('|').Append(player).Append('|').Append(admin).Append('|').Append(fresh).ToString());
        }

        /// <summary>Is this signature, 512 letters, the maker's for this text?</summary>
        internal static bool Signed(byte[] text, string hex)
        {
            if (hex == null || hex.Length != L * 8) return false;
            var s = new uint[L];
            for (int i = 0; i < L; i++) if (!uint.TryParse(hex.Substring((L - 1 - i) * 8, 8), System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out s[i])) return false;
            if (!Less(s, N)) return false;
            uint[] one = new uint[L], x = new uint[L], y = new uint[L];
            one[0] = 1;
            Times(s, R2, x);
            Array.Copy(x, y, L);
            for (int i = 0; i < 16; i++) Times(y, y, y);      // to the power of 65537
            Times(y, x, y);
            Times(y, one, y);

            byte[] hash;
            using (var h = SHA256.Create()) hash = h.ComputeHash(text);
            var want = new byte[L * 4];
            want[1] = 1;
            int at = want.Length - hash.Length - Kind.Length;
            for (int i = 2; i < at - 1; i++) want[i] = 0xff;
            Kind.CopyTo(want, at);
            hash.CopyTo(want, at + Kind.Length);
            int wrong = 0;
            for (int i = 0; i < want.Length; i++) wrong |= want[i] ^ (byte)(y[L - 1 - i / 4] >> (24 - i % 4 * 8));
            return wrong == 0;
        }

        private static bool Less(uint[] a, uint[] b)
        {
            for (int i = L - 1; i >= 0; i--) if (a[i] != b[i]) return a[i] < b[i];
            return false;
        }

        /// <summary>o = a * b / 2^2048, modulo N.</summary>
        private static void Times(uint[] a, uint[] b, uint[] o)
        {
            var t = new uint[L + 2];
            for (int i = 0; i < L; i++)
            {
                ulong c = 0;
                for (int k = 0; k < L; k++) { c += (ulong)a[i] * b[k] + t[k]; t[k] = (uint)c; c >>= 32; }
                c += t[L]; t[L] = (uint)c; t[L + 1] = (uint)(c >> 32);
                uint m = unchecked(t[0] * N0);
                c = ((ulong)m * N[0] + t[0]) >> 32;
                for (int k = 1; k < L; k++) { c += (ulong)m * N[k] + t[k]; t[k - 1] = (uint)c; c >>= 32; }
                c += t[L]; t[L - 1] = (uint)c; t[L] = t[L + 1] + (uint)(c >> 32);
            }
            bool big = t[L] != 0;
            if (!big) { big = true; for (int i = L - 1; i >= 0; i--) if (t[i] != N[i]) { big = t[i] > N[i]; break; } }
            long low = 0;
            for (int i = 0; i < L; i++) { low += t[i]; if (big) low -= N[i]; o[i] = (uint)low; low >>= 32; }
        }
    }
}
