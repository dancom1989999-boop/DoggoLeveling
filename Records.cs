// How long you need for each boss, and your best time. The clock starts when the boss is there and stops when it is beaten; it goes on when you die, but the deaths are counted.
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
        internal static readonly string[] Stats = { "frost", "mountain", "monkey", "roc", "wyrm", "widow", "kraken", "ember", "golem", "samurai", "ripper", "jack", "rusk", "ape" };
        internal static ConfigEntry<bool> Shown;
        private static int now = -1, deaths, told = -1;
        private static bool counts, late;
        private static float from, shownUntil, nextText, cameIn;
        private static string room = "", last = "";
        private static TMPro.TextMeshPro sign;

        internal static void Init() => Shown = Plugin.Cfg.Bind("Bosses", "Clock", true, "A small clock while a boss is here, with your best time.");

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
        internal static void Spoil() { if (now < 0 || !counts) return; counts = false; if (Games.Host) Tell(); }
        internal static void Died() { if (now >= 0) deaths++; }
        private static void Tell() { told = counts ? 1 : 0; Link.SendOwn("bosstime", told); }
        /// <summary>From the host: whether this one counts.</summary>
        internal static void Heard(int yes) { if (now >= 0 && !Games.Host) counts = yes == 1 && !late; else told = yes; }

        internal static void Won(string stat)
        {
            int boss = Array.IndexOf(Stats, stat);
            if (boss < 0 || boss != now) return;
            int t = Mathf.Clamp(Mathf.RoundToInt((Time.time - from) * 100f), 1, 5999999);
            bool hard = Frost.Hard, group = Group;
            string key = Key(boss, hard, group);
            int best = Progress.Get("bt_" + key);
            now = -1;
            shownUntil = Time.time + 12f;
            if (!counts || t < 300) { last = Time_(t) + "\n<size=70%><color=#9AA4B2>doesn't count" + (late ? ": you came later" : ""); Paint(); return; }
            Progress.Put("bl_" + key, t);
            if (deaths == 0) Progress.Put("bn_" + key, 1);
            bool better = best == 0 || t < best;
            if (better) Progress.Put("bt_" + key, t);
            last = Time_(t) + "\n<size=70%>" + (better ? "<color=#FFC83D>new best!" : "<color=#9AA4B2>best " + Time_(best)) + (deaths > 0 ? $"  {deaths} death" + (deaths > 1 ? "s" : "") : "  no deaths");
            Paint();
            Plugin.Show($"Time {Time_(t)}. " + (better ? best > 0 ? $"New best! It was {Time_(best)}" : "Your first time for this one!" : $"Your best is {Time_(best)}"));
        }

        private static void Paint() { if (sign != null) sign.text = last; }

        internal static void Tick()
        {
            string where = Plugin.Map + (PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : "");
            if (where != room) { room = where; cameIn = Time.time; now = told = -1; shownUntil = 0f; }
            int here = Frost.Which();
            if (here != now)
            {
                now = here;
                if (here >= 0)
                {
                    from = Time.time; deaths = 0;
                    late = !Games.Host && Time.time - cameIn < 8f;        // it was there before me
                    counts = !late && (Games.Host ? Frost.Whole : told == 1);
                    if (Games.Host) Tell();
                }
                else { told = -1; if (shownUntil < Time.time) shownUntil = 0f; }
            }
            if (now >= 0 && Games.Host && counts && !Frost.Whole) Spoil();
            Show();
        }

        private static void Show()
        {
            bool want = Shown != null && Shown.Value && (now >= 0 || Time.time < shownUntil);
            if (!want) { if (sign != null && sign.gameObject.activeSelf) sign.gameObject.SetActive(false); return; }
            var pm = PlayerManager.instance;
            if (pm == null || pm.centerEyeAnchor == null) return;
            if (sign == null)
            {
                sign = Extra.NewSign();
                if (sign == null) return;
                sign.name = "DoggoLeveling_Clock";
                sign.fontSize = 0.34f;
                sign.alignment = TMPro.TextAlignmentOptions.Left;
                nextText = 0f;
                if (now < 0) Paint();
            }
            if (!sign.gameObject.activeSelf) sign.gameObject.SetActive(true);
            var eye = pm.centerEyeAnchor.transform;
            sign.transform.SetPositionAndRotation(eye.position + eye.forward * 0.9f + eye.up * -0.30f + eye.right * -0.02f, eye.rotation);
            sign.rectTransform.sizeDelta = new Vector2(0.6f, 0.12f);
            if (now < 0 || Time.time < nextText) return;
            nextText = Time.time + 0.1f;
            int t = Mathf.RoundToInt((Time.time - from) * 100f), best = Best(now, Frost.Hard, Group);
            string c = !counts ? "#9AA4B2" : best == 0 || t < best ? "#FFFFFF" : "#FF7A6B";
            sign.text = $"<color={c}>{t / 6000}:{t / 100 % 60:00}.{t / 10 % 10}</color>" + (counts && best > 0 ? $"  <size=70%><color=#FFC83D>best {Time_(best)}</color></size>" : !counts ? "  <size=70%><color=#9AA4B2>no record</color></size>" : "");
        }
    }
}
