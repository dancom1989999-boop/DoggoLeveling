// For the pages about the bosses: how much each stage of a fight takes, for the server you are in, on normal and on hard. The numbers are those of the bosses' own files: change them
// in both. The same as healths.inc of the Quest version.
using System.Text;
using Photon.Pun;
using UnityEngine;

namespace DoggoLeveling
{
    internal static class Healths
    {
        private static string N(float v) => Mathf.RoundToInt(v).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
        private static float Crowd => 0.6f + 0.4f * (Frost.Slots - 1);      // see Frost.Size. Hard: twice that
        private static void Line(StringBuilder b, string what, string how) => b.Append("\n- ").Append(what).Append(": <b>").Append(how).Append("</b>");
        /// <summary>More with more places in the server, and twice as much on hard.</summary>
        private static void Grows(StringBuilder b, string what, float all) => Line(b, what, N(all * Crowd) + " / " + N(all * Crowd * 2f));
        /// <summary>For the giants: so much alone and so much for each place more. That is hard, normal is half of it.</summary>
        private static void Giant(StringBuilder b, string what, float one, float more) { float h = one + more * (Frost.Slots - 1); Line(b, what, N(h * 0.5f) + " / " + N(h)); }

        internal static string Of(int boss)
        {
            int places = Frost.Slots;
            var b = new StringBuilder().Append("<color=#FFC83D><b>Health, normal / hard</b></color>  for ").Append(places).Append(places == 1 ? " place" : " places").Append("\n");
            switch (boss)
            {
                case 0: Grows(b, "1. Each of the 7 plates", 1500f); Grows(b, "2. Its core", 10000f); break;
                case 1: Grows(b, "1. Each of the 4 knots", 2000f); Grows(b, "2. Its nape", 10000f); break;
                case 2: Grows(b, "1. Each of the 4 rings", 1500f); Grows(b, "2. The red jewel", 9000f); break;
                case 3: Grows(b, "1. Each wing, tail, crest", 1500f); Grows(b, "2. The storm stone", 9000f); break;
                case 4: Grows(b, "1. Each of the 4 rings", 1500f); Grows(b, "2. The purple stone", 9000f); break;
                case 5: Grows(b, "1. Each of the 4 legs", 1500f); Grows(b, "2. The red mark", 9000f); break;
                case 6: Grows(b, "All of it, by barrels", 9000f); break;
                case 7: Grows(b, "The stone on its back", 9000f); break;
                case 8: Line(b, "No health", "the runes right 3 times"); break;
                case 9: Grows(b, "All of him", 9000f); break;
                case 10: Grows(b, "All of it", 30000f); break;
                case 11: Grows(b, "1. With the axe", 9000f); Grows(b, "2. With the chainsaw", 9000f); Line(b, "3. Burning", "3 / 4 trees"); break;
                case 12: Line(b, "1. Each soldier", "1,000"); Grows(b, "2. Captain Rusk", 9000f); break;
                case 13: Grows(b, "1. At first", 7000f); Grows(b, "2. Up again, at least", 1750f); Line(b, "An arm or a leg", "one cut of 1,000, or 2,500 in all"); break;
                case 14:
                    int people = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.PlayerCount : 1;
                    int One(bool hard) => Mathf.Clamp(Mathf.RoundToInt(5f * Crowd * (hard ? 2f * 0.7f : 1f)), 2, 20);
                    int Two(bool hard) => Mathf.Clamp(Mathf.RoundToInt(4f + Crowd * (hard ? 2f * 1.5f : 1f)), 5, 10);
                    Line(b, "1. His legs", One(false) + " / " + One(true) + " cuts"); Line(b, "2. Each leg", "3 hits of 1,100, then " + Two(false) + " / " + Two(true) + " cuts"); Line(b, "His nape", "one hit of 1,100");
                    Line(b, "3. Normal, his bare nape", N(5000f * Crowd)); Line(b, "3. Hard, his legs each time", N(5000f + 1500f * (people - 1))); Line(b, "Hard, his back", N(12000f * Crowd * 2f)); break;
                case 15: Grows(b, "1. Porco, until he falls", 2500f); Grows(b, "1. Falco, until he falls", 2200f); Grows(b, "2. His nape", 4000f); break;
                case 16: Giant(b, "His nape", 20000f, 20000f); Giant(b, "His ankles, each time", 5000f, 2500f); break;
                case 17: Giant(b, "His nape", 20000f, 20000f); Giant(b, "His belly, each time", 4000f, 2000f); Line(b, "In Shiganshina, all of him", N(20000f + 10000f * places)); Line(b, "1. Outside, by barrels", N((20000f + 10000f * places) * 0.25f)); Line(b, "2. Inside", N((20000f + 10000f * places) * 0.75f)); break;
                case 18: Giant(b, "Her nape", 20000f, 20000f); Giant(b, "Her ankles, each time", 5000f, 2500f); Giant(b, "The plate of bone", 1000f, 1000f); break;
                case 19: Giant(b, "His nape", 24000f, 24000f); Giant(b, "The ribs of one side", 4500f, 2250f); break;
            }
            return b.ToString();
        }
    }
}
