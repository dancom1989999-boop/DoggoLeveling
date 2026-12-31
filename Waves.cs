// How hard each wave is, in one place: the graveyard, the castle, the rooms of the dungeon, wave survival and the horde. The same numbers as waves.h of the Quest version.
// Each wave is a step harder than the one before. How many are there at once has a limit, so that Quest keeps up. After that they have more health, are quicker and of tougher kinds.
// how: 0 = a room of the dungeon, 1 = zombies, 2 = the castle. n = the wave, from 1. crowd = how many players.
using UnityEngine;

namespace DoggoLeveling
{
    internal static class Waves
    {
        internal const int Zombies = 1, Castle = 2;

        // ---- on foot ----
        internal static int Count(int how, int n, int crowd, bool boss) =>
            how == 0 ? Mathf.Min(boss ? 1 + crowd + n / 5 : 4 + n + 2 * (crowd - 1), 24) : Mathf.Min(5 + 2 * n + n / 4 + (how == Zombies ? 3 : 2) * (crowd - 1), 56);
        /// <summary>So many at once, the boss too. 16 is the most that a message can hold, and slimes fall into two.</summary>
        internal static int AtOnce(int how, int n, int crowd, bool boss) =>
            how == 0 ? Mathf.Min((boss ? 3 : 4) + crowd + n / 6, 11) : Mathf.Min((boss ? 5 : 6) + crowd + n / (how == Zombies ? 2 : 3), 14);
        internal static float Gap(int how, int n) => how == 0 ? Mathf.Max(1.1f - 0.015f * (n - 1), 0.7f) : Mathf.Max(1.1f - 0.045f * (n - 1), 0.45f);
        /// <summary>How many times its health of the first wave.</summary>
        internal static float Health(int how, int n, int crowd, bool boss)
        {
            if (boss) return Mathf.Clamp((1f + 0.6f * (crowd - 1)) * (1f + (how == 0 ? 0.1f : 0.13f) * (n - 3)), 0.8f, 14f);
            float more = 1f + (how == 0 ? 0.1f : how == Zombies ? 0.17f : 0.16f) * (n - 1);
            return Mathf.Min(more, how == 0 ? 4f : 8f) * (1f + 0.06f * Mathf.Min(crowd - 1, 6));
        }
        /// <summary>The small ones that do not run anyway.</summary>
        internal static float Quick(int how, int n) => 1f + Mathf.Min((how == 0 ? 0.01f : 0.02f) * (n - 1), 0.35f);
        internal static float ZombieSpeed(int n, int id) => Mathf.Min(1.5f + 0.17f * (n - 1) + (id % Mathf.Max(2, 6 - n / 3) == 0 ? 1.6f : 0f) + id % 3 * 0.25f, 5.3f);
        /// <summary>The time between two attacks, against the first wave.</summary>
        internal static float Rest(int how, int n) => Mathf.Max(1f - (how == 0 ? 0.01f : 0.025f) * (n - 1), how == 0 ? 0.75f : 0.55f);
        /// <summary>So many of the small ones attack at the same moment.</summary>
        internal static int Together(int how, int n, int crowd) => 1 + crowd + Mathf.Min(n / (how == 0 ? 8 : 5), 3);
        /// <summary>From here on a hit costs one health more. Not on easy, and two waves sooner on nightmare.</summary>
        internal static int Hurts(int how, int n, int hard) => how == 0 || hard == 0 ? 0 : n >= (how == Zombies ? 12 : 9) - (hard == 2 ? 2 : 0) ? 1 : 0;
        internal static int GemLoss(int n, bool boss) => (boss ? 3 : 1) + (n >= 9 ? 1 : 0);
        /// <summary>Which kind comes next. r = any number from 0 to 1.</summary>
        internal static int Kind(int how, int n, float r, int goblin, int skeleton, int slime, int mage, int zombie)
        {
            if (how == Zombies)
            {
                float m = n >= 11 ? Mathf.Min(0.06f + 0.01f * (n - 11), 0.14f) : 0f, g = m + (n >= 7 ? Mathf.Min(0.1f + 0.02f * (n - 7), 0.24f) : 0f), s = g + (n >= 4 ? Mathf.Min(0.08f + 0.02f * (n - 4), 0.18f) : 0f);
                return r < m ? mage : r < g ? goblin : r < s ? skeleton : zombie;
            }
            float a = n >= 4 ? how == 0 ? 0.14f : Mathf.Min(0.1f + 0.015f * (n - 4), 0.24f) : 0f, b = n >= 2 ? Mathf.Max(a, 0.14f) + 0.2f : 0f, c = n >= 2 ? b + 0.26f : 0f;
            return r < a ? mage : r < b ? slime : r < c ? skeleton : goblin;
        }
        /// <summary>What is new in this wave.</summary>
        internal static string News(int how, int n)
        {
            if (how == Zombies) return n < 2 ? "" : n < 15 ? zombieNews[n - 2] : n > 24 ? "tougher" : cycle[n % 3];
            return n < 2 || n > 11 ? "" : castleNews[n - 2];
        }
        private static readonly string[] zombieNews = { "more of them", "faster", "skeletons come too", "tougher", "more at once", "goblins come too", "more runners", "they attack together", "tougher", "mages come too", "they hit harder", "faster", "more of them" };
        private static readonly string[] castleNews = { "skeletons and slimes", "faster", "mages come too", "tougher", "more at once", "more mages", "faster", "they hit harder", "they attack together", "many more" };
        private static readonly string[] cycle = { "tougher", "faster", "more of them" };

        // ---- the game's own titans: wave survival and the horde ----
        internal const int MostTitans = 20;
        internal static int Titans(int n, int crowd) => Mathf.Min(4 + 2 * n + 2 * (crowd - 1), 50);
        internal static int TitansAtOnce(int n, int crowd) => Mathf.Min(6 + n + 2 * (crowd - 1), MostTitans);
        /// <summary>They are from so big to 1.5 more.</summary>
        internal static float Size(int n) => Mathf.Min(1.5f + 0.18f * n, 5.5f);
        internal static float Abnormal(int n) => Mathf.Min(0.08f + 0.045f * n, 0.8f);
        internal static float Speed(int n) => Mathf.Min(1f + 0.05f * (n - 1), 1.75f);
        internal static float Time(int titans) => 240f + 8f * titans;
        internal static int Bosses(int n) => n >= 15 ? 2 : 1;
        internal static string TitanNews(int n) => n < 2 ? "" : n > 23 ? "even more of everything" : titanNews[n % 4];
        private static readonly string[] titanNews = { "faster", "more abnormals", "more of them", "bigger" };
        /// <summary>The horde: a new wave after so many seconds.</summary>
        internal const float HordeStep = 75f;
        internal static int HordeAtOnce(int n, int crowd, int most) => Mathf.Min(Mathf.Max(8, Mathf.RoundToInt(most * (0.3f + 0.1f * n))) + 2 * (crowd - 1), most);
    }
}
