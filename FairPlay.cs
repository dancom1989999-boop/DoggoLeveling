// Keeps unfair kills off the leaderboard.
//
// A kill does not count there while your perks are on, when the boomerang or the thunder spears made it (or were just
// fired), while the host runs a game, or with infinite gas from the host. All other kills count as normal.
// The leaderboard gets kills in two ways: the number of kills this session (LeaderboardRedirector), and your lifetime total
// (the game). A kill that doesn't count never gets into the game's own numbers: not into the saved lifetime total, the rank,
// the streaks or the achievements. Up to 1.61 they were in the saved total and only taken off before it was sent: those are
// still remembered (HeldKey) and still taken off. With a cheat mod loaded, kills without any of the above do go into the saved
// total, but are remembered the same way.
// Clear times and kill streaks are never sent: they can't be split into fair and unfair.
//
// The perks, the boomerang and the spears only work while this works, and each of them asks for itself: take it out, switch it
// off or change its answers, and they stop. It also watches the game's own total: if that goes up when it must not, somebody got
// past it, and then all of them and every score upload are off until the game is started again (Whole, Watch).
//
// If something here can't do its work, all score uploads are blocked instead (ScoreGuard). Doggo mods that are cheats do
// that too, whatever is set here.
using System;
using System.Reflection;
using AoQShared;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace DoggoLeveling
{
    internal static class FairPlay
    {
        internal const string HeldKey = "lb_held";           // kills that must never be on the leaderboard
        internal const string GameKey = "dgGame";
        private const float After = 30f, AfterShot = 10f;    // seconds. What a perk gave you does not end the moment you switch it off

        private static BaseUnityPlugin owner;
        private static FieldInfo session;                    // the leaderboard mod's count
        private static float until;
        private static string reason;
        private static bool looked, skipping, broken;
        private static float nextWhole;
        private static Scoring board;
        private static float total = -1f;

        internal static void Init(Harmony h, BaseUnityPlugin plugin)
        {
            owner = plugin;
            var me = typeof(FairPlay);
            var first = Safe.Hook(me, nameof(BeforeKill));
            var total = Safe.Hook(me, nameof(BeforeTotal));
            if (first != null) first.priority = Priority.First;
            if (total != null) total.priority = Priority.First;
            bool ok = Safe.Patch(h, Safe.Method(typeof(Scoring), "UpdateKills"), prefix: first, finalizer: Safe.Hook(me, nameof(AfterKill)));
            ok &= Safe.Patch(h, Safe.Method(typeof(LeaderboardMongoDB), "UpdatePlayer"), prefix: total);
            foreach (var t in new[] { typeof(Highscores), typeof(TitanClearLB), typeof(DummyClearLB) })
                ok &= Safe.Patch(h, Safe.Method(t, "AddNewHighscore"), prefix: Safe.Hook(me, nameof(NeverSend)));
            ok &= Safe.Patch(h, Safe.Method(typeof(HardcoreKillstreakLBFetch), "AddNewHardcoreKillstreak"), prefix: Safe.Hook(me, nameof(NeverSend)));
            if (!ok) BlockAll("the game's score code could not be reached");
        }

        internal static void BlockAll(string why)
        {
            Safe.Log?.LogWarning("All score uploads are blocked: " + why);
            ScoreGuard.Engage(owner);
        }

        /// <summary>Once every mod is loaded: the leaderboard mod's own count.</summary>
        private static void Look()
        {
            looked = true;
            foreach (var kv in Chainloader.PluginInfos)
            {
                var info = kv.Value;
                string name = info != null && info.Metadata != null ? info.Metadata.Name ?? "" : "";
                if (info == null || info.Instance == null || kv.Key.StartsWith("doggo.", StringComparison.OrdinalIgnoreCase)) continue;
                if (kv.Key.IndexOf("leaderboard", StringComparison.OrdinalIgnoreCase) < 0 && name.IndexOf("leaderboard", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var f = info.Instance.GetType().GetField("SessionKills", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (f == null || f.FieldType != typeof(int) || session != null) { BlockAll("this version of " + name + " counts kills in another way"); return; }
                session = f;
                Safe.Log?.LogInfo("Leaderboard: unfair kills are kept out of " + name);
            }
        }

        // ---- what is unfair right now ----

        private static string Now()
        {
            if (Progress.UsePerks == null || (Progress.UsePerks.Value && Progress.PerkLevels > 0 && !Link.Locked)) return "perks are on";
            if (Games.Running || (PhotonNetwork.InRoom && Link.Room(GameKey) is bool on && on)) return "a game is on";
            if (PhotonNetwork.InRoom && Link.Is(Link.Help) && Link.Room(Link.RoomGas) is bool gas && gas) return "the host gives infinite gas";
            return null;
        }

        /// <summary>Is it all still in place, and does it still say no when it has to?</summary>
        internal static bool Whole => !broken;

        private static void Broken(string why)
        {
            if (broken) return;
            broken = true;
            BlockAll(why);
            Plugin.Show("The leaderboard protection was changed. Perks, boomerang and spears are off until you start the game again");
        }

        private static bool Mine(MethodBase m, string name)
        {
            var info = m != null ? Harmony.GetPatchInfo(m) : null;
            if (info != null) foreach (var p in info.Prefixes) if (p.PatchMethod != null && p.PatchMethod.DeclaringType == typeof(FairPlay) && p.PatchMethod.Name == name) return true;
            return false;
        }

        private static readonly MethodInfo mKills = Safe.Method(typeof(Scoring), "UpdateKills"), mTotal = Safe.Method(typeof(LeaderboardMongoDB), "UpdatePlayer");
        private static readonly FieldInfo fTotal = Safe.Field(typeof(Scoring), "totalKills");

        private static void Watch(string now)
        {
            if (broken || !looked || mKills == null || mTotal == null) return;      // with those two gone, everything is blocked already
            if (!Mine(mKills, nameof(BeforeKill)) || !Mine(mTotal, nameof(BeforeTotal))) { Broken("the hooks on the score were taken off"); return; }
            if (now != null && Fair) { Broken("unfair kills would count"); return; }
            if (fTotal == null || fKills == null || fCurrent == null || mMore == null) return;        // another version of the game: those kills are held back in another way
            if (board == null) { board = UnityEngine.Object.FindObjectOfType<Scoring>(); total = -1f; }
            if (board == null) return;
            float t = Safe.Get(board, fTotal, 0f);
            if (now != null && until > Time.unscaledTime + After - 1f && total > 0f && t > total && t < total + 50f && unfairFor > 3f)
            {
                Progress.Put(HeldKey, Progress.Get(HeldKey) + Mathf.RoundToInt(t - total));                 // those never get there either
                Broken("the game counted kills that don't count");
            }
            total = t;
        }
        private static float unfairFor;                      // seconds in a row

        internal static void Tick()
        {
            if (!looked) Look();
            string now = Now();
            if (now != null) Mark(now, After);
            unfairFor = now != null ? unfairFor + Time.unscaledDeltaTime : 0f;
            if (Time.unscaledTime > nextWhole) { nextWhole = Time.unscaledTime + 1f; Watch(now); }
            // Some seconds into the first level, after the game's own messages.
            if (Progress.UsePerks.Value && Progress.PerkLevels > 0 && !Link.Locked && Time.timeSinceLevelLoad > 14f && PlayerManager.instance != null && PlayerManager.instance.scorePopup != null)
                Warn("perks", PerkWarning);
        }

        /// <summary>The host tells the others that a game is on, so it doesn't count for them either.</summary>
        internal static void SlowTick()
        {
            if (!Games.Host) return;
            bool told = Link.Room(GameKey) is bool on && on;
            if (told != Games.Running) PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { GameKey, Games.Running } });
        }

        private static void Mark(string why, float seconds)
        {
            float end = Time.unscaledTime + seconds;
            if (end < until) return;
            until = end;
            reason = why;
        }

        /// <summary>A weapon from the shop was fired.</summary>
        internal static void Shot(string what)
        {
            Mark(what + " was used", AfterShot);
            Warn(what, $"Careful: kills with {what} don't count for the leaderboard");
        }

        internal const string PerkWarning = "Careful: with perks on, your kills don't count for the leaderboard";
        private static readonly System.Collections.Generic.HashSet<string> warned = new System.Collections.Generic.HashSet<string>();

        /// <summary>Each warning once every time you start the game. Not a pop-up you can switch off.</summary>
        private static void Warn(string key, string text) { if (warned.Add(key)) Plugin.Show(text); }

        /// <summary>Another player filled my gas or blades.</summary>
        internal static void Helped() => Mark("you got a refill from a player", After);

        /// <summary>No perks, no boomerang, no spear, no game. A cheat mod may still be loaded.</summary>
        private static bool Clean => looked && Now() == null && Time.unscaledTime >= until && !Plugin.Throwing;
        private static bool Fair => Clean && !ScoreGuard.Engaged;

        internal static bool Counts => Fair;

        internal static string Status()
        {
            if (broken) return "off, the protection was changed";
            if (ScoreGuard.Engaged) return Clean ? "off (cheat mod). Lifetime kills count" : "off, blocked by a cheat mod";
            string now = Now();
            if (now != null) return "off, " + now;
            float left = until - Time.unscaledTime;
            return left > 0f ? $"off for {Mathf.CeilToInt(left)} s, {reason}" : "your kills count";
        }

        // ---- the hooks ----

        private static readonly FieldInfo fKills = Safe.Field(typeof(Scoring), "kills"), fKillsText = Safe.Field(typeof(Scoring), "killsText"), fCurrent = Safe.Field(typeof(Scoring), "currentTitans");
        private static readonly MethodInfo mMore = Safe.Method(typeof(Scoring), "SpawnNewTitan", Type.EmptyTypes);

        /// <summary>False = the game doesn't count this kill at all.</summary>
        private static bool BeforeKill(Scoring __instance, out int __state)
        {
            __state = -1;
            if (Fair) return true;
            if (session != null) __state = (int)session.GetValue(null);
            // Only a cheat mod is in the way: the kill goes into your own lifetime total as always, but it is remembered as one
            // the leaderboard must never get. The same in another version of the game, where the rest below can't be done.
            if (Clean || fKills == null || fCurrent == null || mMore == null)
            {
                skipping = true;
                Progress.Put(HeldKey, Progress.Get(HeldKey) + 1);
                return true;
            }
            try                                              // what is left of it: the number on the screen of this level, and the next titan
            {
                float now = Safe.Get(__instance, fKills, 0f) + 1f;
                Safe.Set(__instance, fKills, now);
                var text = Safe.Get<TMPro.TextMeshProUGUI>(__instance, fKillsText);
                if (text != null) text.text = "Kills: " + now;
                Safe.Set(__instance, fCurrent, Safe.Get(__instance, fCurrent, 1) - 1);
                mMore.Invoke(__instance, null);
            }
            catch (Exception e) { Safe.WarnOnce("uncounted", "a kill that doesn't count: " + e.Message); }
            return false;
        }

        private static Exception AfterKill(int __state, Exception __exception)
        {
            skipping = false;
            if (session != null && __state >= 0 && (int)session.GetValue(null) > __state) session.SetValue(null, __state);
            return __exception;
        }

        /// <summary>The lifetime total, on its way to the leaderboard.</summary>
        private static bool BeforeTotal(ref int __0)
        {
            if (skipping || !looked) return false;
            __0 = Mathf.Max(0, __0 - Progress.Get(HeldKey));
            return true;
        }

        private static bool NeverSend(MethodBase __originalMethod)
        {
            var type = __originalMethod.DeclaringType;
            var board = UnityEngine.Object.FindObjectOfType(type) as MonoBehaviour;
            if (board != null && AccessTools.Method(type, "DownloadHighscores") != null) board.Invoke("DownloadHighscores", 0f);     // still show it
            return false;
        }
    }
}
