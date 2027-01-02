// The clock for our bosses, on the handle of the sword where the game shows its own: 5 minutes for each boss, 7 for the Attack Titan. Every death of a player with this mod costs 30 seconds, with the
// Beast Titan and the Jaw Titan a whole minute. When the time is over the boss goes away. The host decides, the others hear the time from him. And how long you needed, with your best time for each boss.
// Bosses that come with a flare can be here together: each has its own clock, and the handle shows the one that ends first.
// Alone, with others and the hard version each have their own best time. The time is that of the fight, from the host: whoever was there for at least half of it gets it, also when he came
// later. It does not count in the boss rush, with two at once, or when the host took health from the boss, and then you are told why. The same as records.c of the Quest version.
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
        internal static readonly string[] Stats = { "frost", "mountain", "monkey", "roc", "wyrm", "widow", "kraken", "ember", "golem", "samurai", "ripper", "jack", "rusk", "ape", "eren", "jaw", "colossal", "rod", "ymir", "founder" };
        internal const int Limit = 300;
        internal static int LimitOf(int boss) => boss == Frost.AttackTitan ? 420 : boss >= Frost.ColossalTitan ? 720 : Limit;       // three parts, and 84 metres to climb
        internal static int Cost(int boss) => boss == Frost.BeastTitan || boss == Frost.JawTitan ? 60 : 30;
        internal static readonly string[] Colours = { "As in the game", "White", "Red", "Orange", "Yellow", "Green", "Cyan", "Blue", "Purple", "Pink" };
        private static readonly Color[] tints = { Color.white, Color.white, new Color(1f, 0.25f, 0.2f), new Color(1f, 0.55f, 0.1f), new Color(1f, 0.87f, 0.2f), new Color(0.35f, 0.95f, 0.35f), new Color(0.3f, 0.95f, 1f), new Color(0.35f, 0.55f, 1f), new Color(0.72f, 0.42f, 1f), new Color(1f, 0.5f, 0.8f) };
        private static ConfigEntry<int> timerColour, killsColour;
        private static readonly System.Reflection.FieldInfo counterField = HarmonyLib.AccessTools.Field(typeof(Timer), "counterText"), killsField = HarmonyLib.AccessTools.Field(typeof(Scoring), "killsText");
        private sealed class Ink { internal TMPro.TMP_Text On; internal Color Was; internal int Now; }
        private static readonly Ink timerInk = new Ink(), killsInk = new Ink();
        private static float nextInk, lastDeath, frozen, frozenUntil, cameIn;
        /// <summary>One boss and his clock.</summary>
        private sealed class Run { internal bool On, Counts, Whole = true, Synced, Group; internal int Deaths, Told = -1, Why, People = 1; internal float From, Seen, End, NextTell, Left = 1f, LostAt = -100f, Share = 1f, GoneAt; }
        private const int Fine = 1, InRush = 2, InPair = 3, Weakened = 4;      // why a time does not count
        private static readonly string[] because = { "the host did not say that it counts", "", "not in the boss rush", "not with two at once", "the host took health from him" };
        private static int WhyNow => Frost.Whole ? Fine : Frost.Rushing ? InRush : InPair;
        /// <summary>What came of the last fight, for the menu.</summary>
        internal static string Last = "";
        private static readonly Run[] runs = Array.ConvertAll(Stats, x => new Run());
        /// <summary>The one whose time ends first. -1 none.</summary>
        private static int First() { int b = -1; for (int i = 0; i < runs.Length; i++) if (runs[i].On && (b < 0 || runs[i].End < runs[b].End)) b = i; return b; }
        /// <summary>How much of the reward for this boss is mine: all of it, or half when he did not have all of his health (boss rush, two at once, or the host took some from him).
        /// Less when I was here for his last seconds only. Stays what it was when he is gone.</summary>
        internal static float ShareOf(int boss) => boss < 0 || boss >= runs.Length ? 1f : runs[boss].Share;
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
            int now = First();
            if (now >= 0) t.text = OnHandle(runs[now].End - Time.time); else if (Time.time < frozenUntil) t.text = OnHandle(frozen);
        }
        private static string OnHandle(float left) { int h = Mathf.Max(0, Mathf.FloorToInt(left * 100f)); return $"{h / 6000}:{h / 100 % 60:00}:{h % 100:00}"; }
        internal static void Hook(HarmonyLib.Harmony h) => Safe.Patch(h, Safe.Method(typeof(Timer), "Update"), postfix: Safe.Hook(typeof(Records), nameof(TimerPostfix)));

        /// <summary>The host: how much time is left, for everyone.</summary>
        private static void TellTime(int b) { runs[b].NextTell = Time.time + 4f; Link.SendOwn("bossclock", b, Mathf.Max(0, Mathf.RoundToInt((runs[b].End - Time.time) * 100f)), Mathf.RoundToInt((Time.time - runs[b].From) * 100f), runs[b].Why); }
        /// <summary>gone: for how long he is here already, and why: whether it counts. -1: from a host with an older version.</summary>
        internal static void HeardTime(int boss, int left, int gone = -1, int why = -1)
        {
            if (Games.Host || boss < 0 || boss >= runs.Length || left < 0 || left > LimitOf(boss) * 100 || !runs[boss].On) return;
            var r = runs[boss];
            r.End = Time.time + left / 100f;
            if (gone < 0 || gone > 6000000 || why < 0 || why > Weakened) return;
            r.From = Time.time - gone / 100f; r.Synced = true;       // the same clock for everyone, also for those who came later or missed a message
            r.Why = why; r.Counts = why == Fine; r.Whole = why == Fine;
        }
        internal static void HeardDeath(string who, int boss) { if (boss < 0 || boss >= runs.Length || !runs[boss].On) boss = First(); if (Games.Host && boss >= 0) Lose(who, boss); }
        private static void Lose(string who, int boss)
        {
            int cost = Cost(boss);
            runs[boss].End -= cost;
            TellTime(boss);
            Plugin.Show($"{who} died: {(cost == 60 ? "1 minute" : cost + " seconds")} less");
        }

        private static string Key(int boss, bool hard, bool group) => Stats[boss] + (hard ? "_h" : "") + (group ? "_g" : "_s");
        internal static int Best(int boss, bool hard, bool group) => Progress.Get("bt_" + Key(boss, hard, group));
        internal static bool NoDeaths(int boss, bool hard, bool group) => Progress.Get("bn_" + Key(boss, hard, group)) == 1;
        internal static string Time_(int hundredths) => $"{hundredths / 6000}:{hundredths / 100 % 60:00}.{hundredths % 100:00}";
        private static bool Group => PhotonNetwork.InRoom && Players() > 1;
        private static int Players() { int n = 0; foreach (var p in PhotonNetwork.PlayerList) if (Frost.Sees(p)) n++; return n; }

        /// <summary>For the menu: "2:31.40 alone, 1:58.02 with others".</summary>
        /// <summary>For the page with the times: what you have and what the world has, one line for each way.</summary>
        internal static string Table(int boss)
        {
            string s = "";
            for (int k = 0; k < 4; k++)
            {
                bool hard = k > 1, group = k % 2 == 1;
                int b = Best(boss, hard, group), w = WorldTimes.Time_(WorldTimes.At(boss, hard, group)); string who = WorldTimes.Name(WorldTimes.At(boss, hard, group));
                s += (k > 0 ? "\n" : "") + $"<color=#FFC83D><b>{(hard ? "Hard" : "Normal")}, {(group ? "together" : "alone")}</b></color>\nYou  " + (b > 0 ? $"<b>{Time_(b)}</b>{(NoDeaths(boss, hard, group) ? " <color=#FFC83D>*</color>" : "")}" : "<color=#8C94A6>none yet</color>")
                    + "\nWorld  " + (w > 0 ? $"<color={(b > 0 && b <= w + 10 ? "#7CE36A" : "#6BC5FF")}><b>{Time_(w)}</b></color>  {who}" : "<color=#8C94A6>none yet</color>") + "\n";
            }
            return s;
        }
        /// <summary>The best of the four, in hundredths. 0: none.</summary>
        internal static int BestOf(int boss) { int m = 0; for (int k = 0; k < 4; k++) { int b = Best(boss, k > 1, k % 2 == 1); if (b > 0 && (m == 0 || b < m)) m = b; } return m; }
        /// <summary>For how many of the four ways the world record is mine.</summary>
        internal static int WorldOf(int boss) { int n = 0; for (int k = 0; k < 4; k++) { int b = Best(boss, k > 1, k % 2 == 1), w = WorldTimes.Time_(boss * 4 + k); if (b > 0 && w > 0 && b <= w + 10) n++; } return n; }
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
        internal static void Spoil() { for (int i = 0; i < runs.Length; i++) Spoil(i, Weakened); }
        private static void Spoil(int b, int why) { var r = runs[b]; if (!r.On || !r.Counts) return; r.Counts = r.Whole = false; r.Why = why; if (Games.Host) { Tell(b); TellTime(b); } }
        /// <summary>He was called again: a new clock.</summary>
        internal static void Fresh(int b) { if (b >= 0 && b < runs.Length && runs[b].GoneAt > 0f) { runs[b].On = false; runs[b].GoneAt = 0f; runs[b].Told = -1; } }
        private static float byBoss = -100f; private static int byWhich = -1;
        /// <summary>The boss himself is about to kill me. Only such a death costs time: not titans, falls or anything else.</summary>
        internal static void ByBoss(int which = -1) { byBoss = Time.time; byWhich = which; }
        internal static void Died()
        {
            if (Time.time - byBoss > 3f) return;
            int b = byWhich >= 0 && runs[byWhich].On ? byWhich : First();
            if (b < 0 || Time.time - lastDeath < 4f || Time.time - cameIn < 5f) return;      // the game reports one death twice at times
            lastDeath = Time.time;
            foreach (var r in runs) if (r.On) r.Deaths++;
            if (Games.Host) Lose("You", b); else { Link.SendOwn("bossdeath", b); Plugin.Show(Cost(b) == 60 ? "1 minute less" : "30 seconds less"); }
        }
        private static void Tell(int b) { runs[b].Told = runs[b].Counts ? 1 : 0; Link.SendOwn("bosstime", runs[b].Told, b); }
        /// <summary>From the host: whether this one counts. -1: an older version, there is only one boss then.</summary>
        internal static void Heard(int yes, int boss)
        {
            if (boss < 0) { boss = First(); if (boss < 0) { foreach (var x in runs) x.Told = yes; return; } }
            if (boss >= runs.Length) return;
            var r = runs[boss];
            if (r.On && !Games.Host) { r.Counts = r.Whole = yes == 1; if (r.Counts) r.Why = Fine; else if (r.Why == Fine) r.Why = 0; } else r.Told = yes;
        }

        internal static void Won(string stat)
        {
            int boss = Array.IndexOf(Stats, stat);
            if (boss < 0 || !runs[boss].On) return;
            var r = runs[boss];
            int t = Mathf.Clamp(Mathf.RoundToInt((Time.time - r.From) * 100f), 1, 5999999);
            bool hard = Frost.HardOf(boss), group = r.Group || Group;
            string key = Key(boss, hard, group);
            int best = Progress.Get("bt_" + key);
            r.On = false; r.Told = -1; done[boss] = true;
            frozen = r.End - Time.time; frozenUntil = Time.time + 8f;
            string what = OwnMenu.BossName(boss) + (hard ? ", hard: " : ": ") + Time_(t);
            string not = !r.Counts ? because[Mathf.Clamp(r.Why, 0, Weakened)] : !r.Synced && r.Seen - cameIn < 8f && !Games.Host ? "you came later, and the host has an older version" : (r.Seen - r.From) * 200f > t ? "you were not there for half of the fight" : t < 300 ? "too fast to be true" : null;
            if (not != null) { Last = what + ". It did not count: " + not + "."; Plugin.Show($"Time {Time_(t)}. It does not count: {not}"); return; }
            Progress.Put("bl_" + key, t);
            if (r.Deaths == 0) Progress.Put("bn_" + key, 1);
            bool better = best == 0 || t < best;
            if (better) Progress.Put("bt_" + key, t);
            bool world = WorldTimes.Mine(WorldTimes.At(boss, hard, group), t, group, Mathf.Max(r.People, Players()));
            Last = what + (group ? ", together" : ", alone") + (world ? ". A world record!" : better ? ". Your new best!" : $". Your best is {Time_(best)}.");
            if (world) { Plugin.Show($"<color=#FFC83D>WORLD RECORD!</color> {Time_(t)}", true); Sfx.Me("flagwin", 0.8f); return; }
            Plugin.Show($"Time {Time_(t)}. " + (better ? best > 0 ? $"New best! It was {Time_(best)}" : "Your first time for this one!" : $"Your best is {Time_(best)}"));
        }

        private static readonly bool[] here = new bool[Stats.Length], done = new bool[Stats.Length];      // done: beaten, but he still lies there
        internal static void Tick()
        {
            string where = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (where != room || Plugin.Map != map) { room = where; map = Plugin.Map; cameIn = Time.time; frozenUntil = 0f; for (int i = 0; i < runs.Length; i++) { runs[i].On = done[i] = false; runs[i].Told = -1; runs[i].GoneAt = 0f; } }
            Frost.WhoIsHere(here);
            for (int b = 0; b < runs.Length; b++)
            {
                var r = runs[b];
                if (!here[b])
                {
                    done[b] = false;
                    if (r.On && r.GoneAt <= 0f) r.GoneAt = Time.time;
                    if (r.On && Time.time - r.GoneAt > 4f) { r.On = false; r.Told = -1; r.GoneAt = 0f; }      // not at once: he can be away for a moment, and the message that he is beaten can come after it
                    continue;
                }
                r.GoneAt = 0f;
                if (done[b]) continue;
                if (!r.On)
                {
                    r.On = true; r.From = r.Seen = Time.time; r.Synced = Games.Host; r.Group = false; r.People = 1; r.Deaths = 0; r.End = Time.time + LimitOf(b);
                    r.Counts = Games.Host ? Frost.Whole : r.Told == 1;
                    r.Why = Games.Host ? WhyNow : r.Counts ? Fine : 0;
                    r.Whole = Games.Host ? Frost.Whole : r.Told != 0;
                    r.Left = 1f; if (b < Frost.BeastTitan) Frost.Left = 1f;
                    if (Games.Host) { Tell(b); TellTime(b); }
                }
                if (Games.Host && r.Counts && !Frost.Whole) Spoil(b, WhyNow);
                if (Group) { r.Group = true; r.People = Mathf.Max(r.People, Players()); }
                r.Share = (r.Whole ? 1f : 0.5f) * Mathf.Clamp01((Time.time - r.From) / 40f);
                r.Left = b == Frost.FounderTitan ? Founder.Left01 : b == Frost.YmirTitan ? Ymir.Left01 : b == Frost.RodTitan ? Rod.Left01 : b == Frost.ColossalTitan ? Colossal.Left01 : b == Frost.JawTitan ? Jaw.Left01 : b == Frost.AttackTitan ? Eren.Left01 : b == Frost.BeastTitan ? Ape.Left01 : Frost.Left;
                if (!Games.Host) continue;
                if (Time.time > r.NextTell) TellTime(b);
                if (Time.time < r.End) continue;
                Plugin.Show($"The time is over. {Name(b)} is escaping!");
                Link.SendOwn("bossover", b);
                Away(b);
                r.End = Time.time + 5f;                      // if it takes a moment
                if (b < Frost.BeastTitan) Frost.Dismiss(); else Frost.DismissOne(b);
            }
        }
        private static string Name(int boss) => boss == Frost.FounderTitan ? "The Eren Founding Titan" : boss == Frost.YmirTitan ? "The Ymir Founding Titan" : boss == Frost.RodTitan ? "The Rod Reiss Titan" : boss == Frost.ColossalTitan ? "The Colossal Titan" : boss == Frost.JawTitan ? "The Jaw Titan" : boss == Frost.AttackTitan ? "The Attack Titan" : boss == Frost.BeastTitan ? "The Beast Titan" : boss == Frost.Commander ? "Captain Rusk" : "The boss";
        internal static void HeardOver(int boss)
        {
            if (Games.Host || boss < 0 || boss >= Stats.Length) return;
            Plugin.Show($"The time is over. {Name(boss)} is escaping!");
            if (runs[boss].On) Away(boss);
        }
        /// <summary>He got away: something for what was done to him, once.</summary>
        private static void Away(int b) { var r = runs[b]; if (Time.time - r.LostAt < 30f) return; r.LostAt = Time.time; Progress.LostBoss(b, r.Left); }
    }
}
