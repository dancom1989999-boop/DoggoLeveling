// The boards with the best of the three regiments, in the Titan Forest of single player.
//
// The game still asks its own old server for them, and that one is gone. The mod LeaderboardRedirector sends the question to the new one. But a mod that
// blocks scores (ScoreGuard, in the mods that are cheats) switches all of LeaderboardRedirector off, also this, and then the boards stay empty.
// Here only the question goes the right way again. It reads and nothing else: no score is sent, and what blocks scores goes on blocking them.
using System;
using System.Reflection;
using AoQShared;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;

namespace DoggoLeveling
{
    internal static class RegimentBoard
    {
        private const string Gone = "mongodb-api.com";
        private static Type other;
        private static MethodInfo mWall, mClean;
        private static bool looked;

        internal static void Init(Harmony h)
        {
            var last = Safe.Hook(typeof(RegimentBoard), nameof(Ask)); last.priority = Priority.Last;      // after LeaderboardRedirector: where that works, there is nothing to do
            Safe.Patch(h, Safe.Method(typeof(Regiments), "DisplayTopTen"), prefix: last);
            Safe.Patch(h, Safe.Method(typeof(LeaderboardMongoDB), "MessageDatabase_CR"), prefix: Safe.Hook(typeof(RegimentBoard), nameof(Answer)));
        }

        private static bool Look()
        {
            if (looked) return mWall != null;
            looked = true;
            foreach (var kv in Chainloader.PluginInfos)
                if (kv.Key.EndsWith("leaderboardredirector", StringComparison.OrdinalIgnoreCase) && kv.Value.Instance != null) other = kv.Value.Instance.GetType();
            if (other == null) return false;
            const BindingFlags any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            mWall = other.GetMethod("MakeManagedWallUrl", any, null, new[] { typeof(int), typeof(string).MakeByRefType() }, null);
            mClean = other.GetMethod("SanitizeWallJson", any, null, new[] { typeof(string) }, null);
            return mWall != null;
        }
        /// <summary>What the player has chosen in the settings of that mod, not what another mod made of it.</summary>
        private static bool Wanted() => !(other.GetField("CfgEnabled", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(null) is ConfigEntry<bool> c) || c.Value;

        /// <summary>1 Scouts, 2 Military Police, 3 Garrison.</summary>
        private static void Ask(int __0, ref string __1)
        {
            try
            {
                if (__1 == null || !__1.Contains(Gone) || !Look() || !Wanted()) return;
                if (mWall.Invoke(null, new object[] { __0, null }) is string to && to.Contains("/wall?")) { __1 = to; Safe.Log?.LogInfo("Leaderboard: the board of regiment " + __0 + " is asked for at the new server"); }
            }
            catch (Exception e) { Safe.WarnOnce("board", "the boards of the regiments: " + (e.InnerException ?? e).Message); }
        }
        /// <summary>Names come from other players: that mod cleans them before they are shown, and so it is here.</summary>
        private static void Answer(string __0, ref Action<string> __2)
        {
            if (__0 == null || __2 == null || !__0.Contains("/wall?") || !Look() || mClean == null) return;
            var show = __2;
            __2 = value => { try { value = (string)mClean.Invoke(null, new object[] { value }); } catch { value = "[]"; } show(value); };
        }
    }
}
