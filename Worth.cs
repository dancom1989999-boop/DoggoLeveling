// What everything pays and costs, in one place, so it stays in balance. The same numbers as worth.h of the Quest version: change both.
//
// The rule: a minute of play is worth about 150 coins and 150 XP, whatever you do. Harder things pay up to twice that, easy ones less.
// Coins and XP always come together, the same number of both. Only level-ups, treasure chests and gifts are coins alone.
//   normal titans, 4 or 5 a minute       about 130 a minute      a game of five minutes, won    about 170, lost 80
//   a boss of the game, or a big one     about 170 to 220        the dungeon, 30 rooms          about 190
//   a big boss on hard                   about 270               the castle, 12 waves           about 190
// Prices go by the same clock: 500 to 1,500 is a few minutes, 4,000 to 6,000 about half an hour, 10,000 and more an hour.
using UnityEngine;

namespace DoggoLeveling
{
    internal static class Worth
    {
        // kills
        internal const int Titan = 20, Crawler = 25, Abnormal = 30, Hard = 10, Row = 10, Lucky = 40;
        // bosses: the game's own, the ten big ones, and those with a fight in several parts (Wall Ripper, Giant Lumberjack, Captain Rusk, Beast Titan, Attack Titan)
        internal const int GameBoss = 500, Boss = 800, BigBoss = 1200, Rush = 1000;
        internal static int BossOf(int i) => i >= 10 ? BigBoss : Boss;
        // the dungeon, waves, courses
        internal const int Dragon = 1500, Castle = 800, Course = 100, Range = 200;
        internal static int Room(int n) => 80 + 5 * Mathf.Clamp(n, 1, 30);
        internal static int Wave(int n) => 100 + 10 * Mathf.Clamp(n, 1, 20);
        /// <summary>Easy pays less, nightmare more.</summary>
        internal static int For(int pay, int hard) => hard == 0 ? pay * 3 / 4 : hard == 2 ? pay * 3 / 2 : pay;
        internal static readonly int[] ChestFrom = { 30, 50, 100 }, ChestTo = { 60, 100, 200 };
        // games: by the minute, twice as much if you win
        internal const int Minute = 100, LongestGame = 10;
        internal static int Game(float seconds, bool won) => seconds < 30f && !won ? 0 : Tens(Minute * Mathf.Clamp(seconds / 60f, 0.5f, LongestGame) * (won ? 2f : 1f));
        // challenges, quests, clans, prestige
        internal const int Sweep = 300, Quest = 500, Weekly = 3000, Prestige = 10000, Swap = 200;
        internal static readonly int[] Clan = { 1000, 2500, 6000 };
        /// <summary>A challenge pays by how hard its goal is: 250 for the first of its goals, 650 for the last.</summary>
        internal static int Challenge(int step, int steps) => 250 + Mathf.RoundToInt(steps < 2 ? 4f : 8f * step / (steps - 1)) * 50;
        /// <summary>For reaching this level. Every fifth one is a big one.</summary>
        internal static int Level(int l) => l % 5 == 0 ? 50 * l : 10 * l;

        // perks: what each level costs, and the level you need for it
        private static readonly int[] perkCost = { 250, 500, 1000, 1500, 2500 }, perkNeeds = { 1, 5, 10, 20, 30 };
        internal static int PerkCost(int level) => perkCost[Mathf.Clamp(level, 1, 5) - 1];
        internal static int PerkNeeds(int level) => perkNeeds[Mathf.Clamp(level, 1, 5) - 1];
        internal static int PerksOpen(int level) { for (int i = 1; i < perkNeeds.Length; i++) if (perkNeeds[i] == level) return i + 1; return 0; }

        internal const int Boomerang = 6000, Spears = 10000;

        internal static int Tens(float v) => Mathf.RoundToInt(v / 10f) * 10;
    }
}
