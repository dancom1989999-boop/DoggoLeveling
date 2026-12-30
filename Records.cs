// The clock for our bosses, on the handle of the sword where the game shows its own: 5 minutes for each boss, 7 for the Attack Titan. Every death of a player with this mod costs 30 seconds, with the
// Beast Titan a whole minute. When the time is over the boss goes away. The host decides, the others hear the time from him. And how long you needed, with your best time for each boss.
// Alone, with others and the hard version each have their own best time. A time only counts from the beginning, with all of its health: not in the boss rush, not with two at once,
// not when the host took health from it, and not when you came in the middle. Guests hear from the host whether it counts. The same as records.c of the Quest version.
using System;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Records
    {
        internal static readonly string[] Stats = { "frost", "mountain", "monkey", "roc", "wyrm", "widow", "kraken", "ember", "golem", "samurai", "ripper", "jack", "rusk", "ape", "eren", "jaw", "colossal" };
        internal const int Limit = 300;
        internal static int LimitOf(int boss) => boss == Frost.AttackTitan || boss == Frost.ColossalTitan ? 420 : Limit;       // three parts, and 60 metres to climb
        internal static int Cost(int boss) => boss == Frost.BeastTitan ? 60 : 30;
        internal static readonly string[] Colours = { "As in the game", "White", "Red", "Orange", "Yellow", "Green", "Cyan", "Blue", "Purple", "Pink" };
        private static readonly Color[] tints = { Color.white, Color.white, new Color(1f, 0.25f, 0.2f), new Color(1f, 0.55f, 0.1f), new Color(1f, 0.87f, 0.2f), new Color(0.35f, 0.95f, 0.35f), new Color(0.3f, 0.95f, 1f), new Color(0.35f, 0.55f, 1f), new Color(0.72f, 0.42f, 1f), new Color(1f, 0.5f, 0.8f) };
        private static ConfigEntry<int> timerColour, killsColour;
        private static readonly System.Reflection.FieldInfo counterField = HarmonyLib.AccessTools.Field(typeof(Timer), "counterText"), killsField = HarmonyLib.AccessTools.Field(typeof(Scoring), "killsText");
        private sealed class Ink { internal TMPro.TMP_Text On; internal Color Was; internal int Now; }
        private static readonly Ink timerInk = new Ink(), killsInk = new Ink();
        private static float end, nextTell, nextInk, lastDeath, frozen, frozenUntil;
        private static int now = -1, deaths, told = -1;
        private static bool counts, late, whole = true;
        private static float left = 1f, lostAt = -100f;
        /// <summary>How much of the reward for this boss is mine: all of it, or half when he did not have all of his health (boss rush, two at once, or the host took some from him).
        /// Less when I was here for his last seconds only. Stays what it was when he is gone.</summary>
        internal static float Share { get; private set; } = 1f;
        private static float from, cameIn;
        private static string room = "", map = "";

        internal static void Init()
        {
            timerColour = Plugin.Cfg.Bind("Handles", "TimerColour", 0, "The colour of the timer on your handle: " + string.Join(", ", Colours) + " (0 to 9).");
            killsColour = Plugin.Cfg.Bind("Handles", "KillsColour", 0, "The colour of the kills on your handle: " + string.Join(", ", Colours) + " (0 to 9).");
        }
        internal static int TimerColour() => Mathf.Clamp(timerColour.Value, 0, 9);
        internal static int KillsColour() => Mathf.Clamp(killsColour.Value, 0, 9);
        internal static void SetTimerColour(int i) { timerColour.Value = i; nextInk = 0f; }
        internal static void SetKillsColour(int i) { killsColour.Value = i; nextInk = 0f; }
        private static void Dye(Ink k, TMPro.TMP_Text t, int want)
        {
            if (t == null) return;
            if (k.On != t) { k.On = t; k.Was = t.color; k.Now = 0; }
            if (want == 0) { if (k.Now != 0) t.color = k.Was; }
            else if (t.color != tints[want]) t.color = tints[want];
            k.Now = want;
        }

        /// <summary>After the game has written its own time on the handle.</summary>
        private static void TimerPostfix(Timer __instance)
        {
            var t = counterField?.GetValue(__instance) as TMPro.TMP_Text;
            if (t == null) return;
            if (Time.unscaledTime >= nextInk)
            {
                nextInk = Time.unscaledTime + 0.5f;
                Dye(timerInk, t, TimerColour());
                var pm = PlayerManager.instance;
                if (pm != null && pm.scoring != null) Dye(killsInk, killsField?.GetValue(pm.scoring) as TMPro.TMP_Text, KillsColour());
            }
            if (StaticVariables.countDown) return;           // one of the game's own bosses: its time stays there
            if (now >= 0) t.text = OnHandle(end - Time.time); else if (Time.time < frozenUntil) t.text = OnHandle(frozen);
        }
        private static string OnHandle(float left) { int h = Mathf.Max(0, Mathf.FloorToInt(left * 100f)); return $"{h / 6000}:{h / 100 % 60:00}:{h % 100:00}"; }
        internal static void Hook(HarmonyLib.Harmony h) => Safe.Patch(h, Safe.Method(typeof(Timer), "Update"), postfix: Safe.Hook(typeof(Records), nameof(TimerPostfix)));

        /// <summary>The host: how much time is left, for everyone.</summary>
        private static void TellTime() { nextTell = Time.time + 4f; Link.SendOwn("bossclock", now, Mathf.Max(0, Mathf.RoundToInt((end - Time.time) * 100f))); }
        internal static void HeardTime(int boss, int left) { if (Games.Host || left < 0 || left > LimitOf(boss) * 100 || boss != now) return; end = Time.time + left / 100f; }
        internal static void HeardDeath(string who) { if (Games.Host && now >= 0) Lose(who); }
        private static void Lose(string who)
        {
            int cost = Cost(now);
            end -= cost;
            TellTime();
            Plugin.Show($"{who} died: {(cost == 60 ? "1 minute" : cost + " seconds")} less");
        }

        private static string Key(int boss, bool hard, bool group) => Stats[boss] + (hard ? "_h" : "") + (group ? "_g" : "_s");
        internal static int Best(int boss, bool hard, bool group) => Progress.Get("bt_" + Key(boss, hard, group));
        internal static bool NoDeaths(int boss, bool hard, bool group) => Progress.Get("bn_" + Key(boss, hard, group)) == 1;
        internal static string Time_(int hundredths) => $"{hundredths / 6000}:{hundredths / 100 % 60:00}.{hundredths % 100:00}";
        private static bool Group => PhotonNetwork.InRoom && Players() > 1;
        private static int Players() { int n = 0; foreach (var p in PhotonNetwork.PlayerList) if (Frost.Sees(p)) n++; return n; }

        /// <summary>For the menu: "2:31.40 alone, 1:58.02 with others".</summary>
        internal static string Line(int boss)
        {
            string s = "";
            for (int k = 0; k < 4; k++)
            {
                bool hard = k > 1, group = k % 2 == 1;
                int b = Best(boss, hard, group);
                if (b > 0) s += (s.Length > 0 ? "   " : "") + (hard ? "hard " : "") + (group ? "together " : "alone ") + Time_(b) + (NoDeaths(boss, hard, group) ? " <color=#FFC83D>*</color>" : "");
            }
            return s;
        }

        /// <summary>The host has changed its health, or something else that makes the time worthless.</summary>
        internal static void Spoil() { if (now < 0 || !counts) return; counts = whole = false; if (Games.Host) Tell(); }
        private static float byBoss = -100f;
        /// <summary>The boss himself is about to kill me. Only such a death costs time: not titans, falls or anything else.</summary>
        internal static void ByBoss() => byBoss = Time.time;
        internal static void Died()
        {
            if (Time.time - byBoss > 3f) return;
            if (now < 0 || Time.time - lastDeath < 4f || Time.time - cameIn < 5f) return;      // the game reports one death twice at times
            lastDeath = Time.time;
            deaths++;
            if (Games.Host) Lose("You"); else { Link.SendOwn("bossdeath"); Plugin.Show(Cost(now) == 60 ? "1 minute less" : "30 seconds less"); }
        }
        private static void Tell() { told = counts ? 1 : 0; Link.SendOwn("bosstime", told); }
        /// <summary>From the host: whether this one counts.</summary>
        internal static void Heard(int yes) { if (now >= 0 && !Games.Host) { counts = yes == 1 && !late; whole = yes == 1; } else told = yes; }

        internal static void Won(string stat)
        {
            int boss = Array.IndexOf(Stats, stat);
            if (boss < 0 || boss != now) return;
            int t = Mathf.Clamp(Mathf.RoundToInt((Time.time - from) * 100f), 1, 5999999);
            bool hard = Frost.Hard, group = Group;
            string key = Key(boss, hard, group);
            int best = Progress.Get("bt_" + key);
            now = -1;
            frozen = end - Time.time; frozenUntil = Time.time + 8f;
            if (!counts || t < 300) return;
            Progress.Put("bl_" + key, t);
            if (deaths == 0) Progress.Put("bn_" + key, 1);
            bool better = best == 0 || t < best;
            if (better) Progress.Put("bt_" + key, t);
            Plugin.Show($"Time {Time_(t)}. " + (better ? best > 0 ? $"New best! It was {Time_(best)}" : "Your first time for this one!" : $"Your best is {Time_(best)}"));
        }

        internal static void Tick()
        {
            string where = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (where != room || Plugin.Map != map) { room = where; map = Plugin.Map; cameIn = Time.time; now = told = -1; frozenUntil = 0f; }
            int here = Frost.Which();
            if (here != now)
            {
                now = here;
                if (here >= 0)
                {
                    from = Time.time; deaths = 0; end = Time.time + LimitOf(here);
                    late = !Games.Host && Time.time - cameIn < 8f;        // it was there before me
                    counts = !late && (Games.Host ? Frost.Whole : told == 1);
                    whole = Games.Host ? Frost.Whole : told != 0;
                    Frost.Left = 1f;
                    if (Games.Host) { Tell(); TellTime(); }
                }
                else told = -1;
            }
            if (now >= 0 && Games.Host && counts && !Frost.Whole) Spoil();
            if (now >= 0)
            {
                Share = (whole ? 1f : 0.5f) * Mathf.Clamp01((Time.time - from) / 40f);
                left = Colossal.Here ? Colossal.Left01 : Jaw.Here ? Jaw.Left01 : Eren.Here ? Eren.Left01 : Ape.Here ? Ape.Left01 : Frost.Left;
            }
            if (now < 0 || !Games.Host) return;
            if (Time.time > nextTell) TellTime();
            if (Time.time < end) return;
            string name = Name(now);
            Plugin.Show($"The time is over. {name} is escaping!");
            Link.SendOwn("bossover", now);
            Away();
            end = Time.time + 5f;                            // if it takes a moment
            Frost.Dismiss();
        }
        private static string Name(int boss) => boss == Frost.ColossalTitan ? "The Colossal Titan" : boss == Frost.JawTitan ? "The Jaw Titan" : boss == Frost.AttackTitan ? "The Attack Titan" : boss == Frost.BeastTitan ? "The Beast Titan" : boss == Frost.Commander ? "Captain Rusk" : "The boss";
        internal static void HeardOver(int boss)
        {
            if (Games.Host || boss < 0 || boss >= Stats.Length) return;
            Plugin.Show($"The time is over. {Name(boss)} is escaping!");
            if (boss == now) Away();
        }
        /// <summary>He got away: something for what was done to him, once.</summary>
        private static void Away() { if (Time.time - lostAt < 30f) return; lostAt = Time.time; Progress.LostBoss(now, left); }
    }
}
