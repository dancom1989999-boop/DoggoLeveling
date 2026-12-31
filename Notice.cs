// The messages you see while you play, and the chat.
//
// Messages: a dark card a little above the middle of your view, with a coloured edge: gold = coins, levels and wins, red = careful, blue = the rest.
// The first sentence is large, what comes after it is small below it. At most three at once, and one that only has a new number takes the
// place of the old one. Small ones (every hit, "is on", and so on) are left out unless you switch them on in the settings.
//
// Chat: goes only to players with this mod in the same server, over the same event as the rest of the mod (Link.cs). Nothing is saved or sent
// anywhere else. You can switch it off, and mute one player until you leave the server. The same as notice.inc of the Quest mod.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using Photon.Realtime;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Notice
    {
        internal static ConfigEntry<bool> All, Tutorial;
        internal static void Init()
        {
            All = Plugin.Cfg.Bind("Progress", "ShowSmallMessages", false, "Also show the small messages: the number of every hit, what you switched on or off, and so on.");
            Tutorial = Plugin.Cfg.Bind("Progress", "TutorialTips", false, "Cards in front of you that say what to do: in a boss fight, with the flares and with the weapons. Off = they are only in the menu, under Tutorial.");
            Chat.Init();
        }

        // Without the tips only results come: levels, rewards, who won, that something is locked, and in a game what its players have to know.
        private static readonly string[] results = { "Level ", "level ", "beaten", " won", "won ", "cleared", "Your best", "New best", "best time", "award", "STRIKE", "gave you", "coins", "You are out", "You got ", "got you", "locked", "don't count", "admin", "Welcome back", "The time is over", "has left", "are off until", "work again", "quest done", "brought you here", "could not", "Wave ", "The horde" };
        private static bool InGame => Games.Running || Games.On != null || Gym.Inside || Races.Racing;
        internal static bool Wanted(string s) => Tutorial == null || Tutorial.Value || digits.Replace(s, "").Length == 0 || InGame && !Frost.Here || Any(s, results);

        // And a sentence that says which button to press or where to go is left out of those too, also in a game: "Your turn! Take the ball with a grip button" is only "Your turn!" then.
        private static readonly string[] how = { "rigger", " grip", "thumbstick", " flare", "Menu: ", "menu, Play", "Stand at", "Stand on", "Cut ", "Buy ", "Bring ", "Jump from", "Gold = ", "Don't fall", "run into the ball", "hit the ball", "Touch it", "pistol" };
        internal static string Rest(string s)
        {
            if (Tutorial == null || Tutorial.Value || !Any(s, how)) return s;
            var left = new StringBuilder();
            for (int from = 0, i = 0; i < s.Length; i++)
            {
                if (i < s.Length - 1 && !(s[i + 1] == ' ' && (s[i] == '.' || s[i] == '!' || s[i] == '?'))) continue;
                string one = s.Substring(from, i + 1 - from).Trim();
                from = i + 1;
                if (!Any(one, how)) left.Append(left.Length > 0 ? " " : "").Append(one);
            }
            return left.ToString();
        }

        // ---- which ones are needed ----

        private static readonly string[] small =
        {
            "In his eyes!", "Its eyes! It", "Reloaded: ", "Lucky! +", "the forest goes on behind", "Welcome to ", " died: ", "does not see the wall torn", "night sky can't be shown",
            "The wall can't be torn open on", " is in your clan too", "Checkpoint ", " finished the ", "heart in the pot", "You are healthy already", "You now use", "Back to your own",
            " follows you now", "Your pet went home", "You wear the ", "only the better look", "The better look on its own", "Graphics: ", "you fight with: ", "Your paint gun is ", "The shield is ",
            "is being loaded in the background", "Better bosses: ", "Bosses come out of the ground here", "Back to the game's place", "Normal bosses", "Hard bosses: ", "Three new challenges", "Only old titans: "
        };
        private static readonly Regex hit = new Regex(@"(!|^Rune) [0-9,]+$");

        internal static bool Small(string s)
        {
            if (s.IndexOf("Go to ", StringComparison.Ordinal) >= 0) return false;         // it says what to do
            if (hit.IsMatch(s) || s.StartsWith("+", StringComparison.Ordinal) || s.EndsWith(": on", StringComparison.Ordinal) || s.EndsWith(": off", StringComparison.Ordinal)) return true;
            if (s.IndexOf(" knocked out ", StringComparison.Ordinal) >= 0 && !s.StartsWith("You ", StringComparison.Ordinal)) return true;
            foreach (var t in small) if (s.IndexOf(t, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        // ---- the cards ----

        private sealed class Line { internal string Text, Same; internal float Until; }
        private static readonly List<Line> lines = new List<Line>();
        private static readonly Regex digits = new Regex("[0-9.,:]+"), tags = new Regex("<[^>]*>");
        private static readonly string[] good = { "coins", "Level ", "beaten", "won", "cleared", "Your best", "New best", "award", "STRIKE", "gave you" };
        private static readonly string[] bad = { "Careful", "don't count", "You are out", "are off until", "stuck", "slow", "got you", "less", "lose", "Empty", "Outside", "outside", "escaping", "Roots! ", "Get off", "You are down", "can't", "Back to the door", "locked" };

        internal static void Add(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            string same = digits.Replace(s, "#");
            var l = lines.Find(x => x.Same == same);
            if (l == null) lines.Add(l = new Line { Same = same });
            l.Text = s;
            l.Until = Time.unscaledTime + (digits.Replace(s, "").Length == 0 ? 1.1f : Mathf.Clamp(1.8f + s.Length * 0.05f, 2.5f, 7f));
            if (lines.Count > 3) lines.RemoveAt(0);
        }

        private static bool Any(string s, string[] of) { foreach (var t in of) if (s.IndexOf(t, StringComparison.Ordinal) >= 0) return true; return false; }

        /// <summary>The first sentence large and in colour, the rest small below it.</summary>
        internal static string Card(string s)
        {
            string colour = Any(s, bad) ? "#FF7A6B" : Any(s, good) ? "#FFC83D" : "#6BC5FF";
            if (digits.Replace(s, "").Length == 0) return $"<size=220%><b><color={colour}>{s}</color></b></size>";
            int cut = -1;
            for (int i = 4; i < s.Length - 4 && i < 70; i++) if ((s[i] == '!' || s[i] == '.' || s[i] == '?') && s[i + 1] == ' ') { cut = i; break; }
            return cut < 0 ? $"<b><color={colour}>{s}</color></b>" : $"<b><color={colour}>{s.Substring(0, cut + 1)}</color></b>\n<size=78%><color=#E6EAF0>{s.Substring(cut + 2)}</color></size>";
        }

        // ---- a panel in front of your eyes ----

        private sealed class Panel
        {
            internal Vector3 At;                             // from your eyes; the middle of its top edge
            internal float Wide, Size;
            internal bool Left;
            private GameObject root;
            private TextMeshPro text, back, edge;
            private string shown = "";
            private int wait;
            private Vector3 mid, half;

            internal void Put(string s, float alpha)
            {
                if (root == null) { if (s == "") return; if (!Make()) return; shown = ""; }
                if (root.activeSelf != (s != "")) root.SetActive(s != "");
                if (s == "") { shown = ""; return; }
                if (s != shown) { shown = s; text.text = s; text.ForceMeshUpdate(); Fit(); }
                text.color = new Color(1f, 1f, 1f, alpha);
                back.color = new Color(0.04f, 0.06f, 0.10f, 0.86f * alpha);
                edge.color = new Color(1f, 0.78f, 0.24f, alpha);
            }

            private bool Make()
            {
                var cam = Camera.main;
                if (cam == null) return false;
                text = Extra.NewSign(); if (text == null) return false;
                back = Extra.NewSign(); edge = Extra.NewSign();
                root = new GameObject("DoggoLeveling_Messages");
                root.transform.SetParent(cam.transform, false);
                root.transform.localPosition = At;
                root.transform.localRotation = Quaternion.LookRotation(At);
                foreach (var t in new[] { text, back, edge }) { t.transform.SetParent(root.transform, false); t.transform.localPosition = Vector3.zero; t.transform.localRotation = Quaternion.identity; t.gameObject.layer = root.layer; }
                text.fontSize = Size;
                text.alignment = Left ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Top;
                text.enableWordWrapping = true;
                text.rectTransform.sizeDelta = new Vector2(Wide, 0.5f);
                text.transform.localPosition = new Vector3(0f, -0.25f, 0f);
                back.fontSize = edge.fontSize = 1f;
                back.text = edge.text = "|";                 // one very wide stroke: the game's own text always shows right in both eyes
                back.ForceMeshUpdate(); edge.ForceMeshUpdate();
                mid = back.textBounds.center; half = back.textBounds.extents;
                Over(text, 3); Over(edge, 2); Over(back, 1);
                return half.x > 0.00001f && half.y > 0.00001f;
            }

            /// <summary>Drawn after everything else, so no wall or titan hides it.</summary>
            private static void Over(TextMeshPro t, int order)
            {
                t.sortingOrder = 30 + order;
                var m = t.fontMaterial;
                m.renderQueue = 4000 + order;
                m.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
                t.fontMaterial = m;
            }

            private void Fit()
            {
                var b = text.textBounds;
                float w = Mathf.Clamp(b.extents.x, 0.02f, Wide) + 0.022f, h = Mathf.Clamp(b.extents.y, 0.005f, 0.3f) + 0.014f, x = b.center.x, y = b.center.y - 0.25f;
                Box(back, x, y, w, h, 0.012f);
                if (Left) Box(edge, x - w - 0.003f, y, 0.003f, h, 0.011f); else Box(edge, x, y - h - 0.002f, w, 0.002f, 0.011f);
            }

            private void Box(TextMeshPro t, float x, float y, float w, float h, float z)
            {
                var s = new Vector3(w / half.x, h / half.y, 1f);
                t.transform.localScale = s;
                t.transform.localPosition = new Vector3(x - mid.x * s.x, y - mid.y * s.y, z);
            }
        }

        private static readonly Panel cards = new Panel { At = new Vector3(0f, 0.25f, 1.15f), Wide = 0.72f, Size = 0.36f }, chat = new Panel { At = new Vector3(-0.34f, -0.17f, 1.1f), Wide = 0.5f, Size = 0.27f, Left = true };
        private static readonly StringBuilder build = new StringBuilder();

        internal static void Tick()
        {
            float now = Time.unscaledTime, left = 0f;
            lines.RemoveAll(l => l.Until <= now);
            bool hidden = Menus.Open || QuestMenu.News.Shown || PlayerManager.instance == null;
            build.Length = 0;
            if (!hidden) foreach (var l in lines) { if (build.Length > 0) build.Append("\n<size=30%> </size>\n"); build.Append(Card(l.Text)); left = Mathf.Max(left, l.Until - now); }
            cards.Put(build.ToString(), Mathf.Clamp01(left / 0.4f));
            if (hidden) Chat.Wait(now);                      // what came while a menu was open is still there when it closes
            string c = hidden ? "" : Chat.Now(now, out left);
            chat.Put(c, Mathf.Clamp01(left / 0.6f));
        }
    }

    internal static class Chat
    {
        internal const int Longest = 100;
        internal static readonly string[] Quick =
        {
            "Hello!", "Yes", "No", "Thanks!", "Help me!", "Follow me", "Wait for me", "Let's fight a boss", "Let's play a game", "Behind you!", "Good job!", "I have to go, bye!"
        };
        private sealed class Said { internal string Who, Text; internal float At; }
        private static readonly List<Said> all = new List<Said>();
        private static readonly HashSet<int> muted = new HashSet<int>();
        internal static ConfigEntry<bool> On;
        internal static string Draft = "";
        private static string room;
        private static float nextSend;

        internal static void Init() => On = Plugin.Cfg.Bind("Chat", "On", true, "Read and write messages with other players who have DoggoLeveling. Off = you see none and send none.");

        /// <summary>One line of plain text: no tags, no line breaks, nothing the game would read as an order.</summary>
        internal static string Plain(string s, int most)
        {
            var b = new StringBuilder();
            foreach (char c in s ?? "")
            {
                if (b.Length >= most) break;
                if (c == '<' || c == '>' || c == '\\' || char.IsControl(c) || char.IsSurrogate(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                if (char.IsWhiteSpace(c) && (b.Length == 0 || b[b.Length - 1] == ' ')) continue;
                b.Append(char.IsWhiteSpace(c) ? ' ' : c);
            }
            return b.ToString().Trim();
        }

        internal static bool Reads(PunPlayer p) => p != null && !p.IsLocal && Link.Has(p);
        internal static int Readers() { int n = 0; if (PhotonNetwork.InRoom) foreach (var p in PhotonNetwork.PlayerListOthers) if (Reads(p)) n++; return n; }
        internal static bool Muted(PunPlayer p) => muted.Contains(p.ActorNumber);
        internal static void Mute(PunPlayer p) { if (!muted.Remove(p.ActorNumber)) muted.Add(p.ActorNumber); }

        internal static void Write(string s)
        {
            s = Plain(s, Longest);
            if (s == "") { Plugin.Say("Write something first", true); return; }
            if (!On.Value) { Plugin.Say("The chat is off", true); return; }
            if (!PhotonNetwork.InRoom) { Plugin.Say("You are in no server, so nobody can read it", true); return; }
            if (Time.unscaledTime < nextSend) { Plugin.Say("Not so fast", true); return; }
            nextSend = Time.unscaledTime + 1.5f;
            Sent++;
            mine.Add(new KeyValuePair<int, string>(Sent, s));
            if (mine.Count > Kept) mine.RemoveAt(0);
            Link.SendOwn("chat", s, Sent);
            if (Readers() == 0) Plugin.Say("Nobody here has DoggoLeveling yet. Who joins with it still gets your message", true);
            Keep("You", s);
            Draft = "";
        }

        // Every message has a number, and "hi", which everybody says every few seconds, tells how many I have written. Whoever is missing one asks for it:
        // so nobody misses a message, also not somebody who came in later, or whose game was still loading the level.
        private const int Kept = 8;
        internal static int Sent;
        private static readonly List<KeyValuePair<int, string>> mine = new List<KeyValuePair<int, string>>();
        private static readonly HashSet<long> got = new HashSet<long>();
        /// <summary>The first one I can still send again.</summary>
        internal static int Tail() => mine.Count == 0 ? 0 : mine[0].Key;
        internal static void Hi(PunPlayer from, object[] d)
        {
            if (!On.Value || d.Length < 4 || !(d[2] is int n) || !(d[3] is int tail) || n <= 0 || tail <= 0 || muted.Contains(from.ActorNumber) || !Link.Ready(from, "chathi", 2f)) return;
            for (int i = Mathf.Max(tail, n - Kept + 1); i <= n; i++) if (!got.Contains(((long)from.ActorNumber << 32) + i)) { Link.SendOwnTo(from.ActorNumber, "chatmiss", i); return; }
        }
        /// <summary>He misses my messages from this one on.</summary>
        internal static void Asked(PunPlayer from, object[] d)
        {
            if (!On.Value || d.Length < 2 || !(d[1] is int first) || !Link.Ready(from, "chatmiss", 3f)) return;
            foreach (var m in mine) if (m.Key >= first) Link.SendOwnTo(from.ActorNumber, "chat", m.Value, m.Key);
        }

        internal static void Heard(PunPlayer from, object[] d)
        {
            if (!On.Value || d.Length < 2 || !(d[1] is string s) || muted.Contains(from.ActorNumber)) return;
            if (d.Length > 2 && d[2] is int k && !got.Add(((long)from.ActorNumber << 32) + k)) return;      // I have that one
            if (s.Length > 400 || !Link.Few(from, "chat", 10, 8f)) return;
            s = Plain(s, Longest);
            if (s == "") return;
            string who = Plain(Plugin.Clean(from.NickName), 20);
            Keep(who == "" ? "Player " + from.ActorNumber : who, s);
            if (Menus.Open) Menus.Say(who + ": " + s);
        }

        /// <summary>The newest so many, for the pages of the Quest menu: who, what, and if it was you.</summary>
        internal static void Last(int most, Action<string, string, bool> show)
        {
            if (all.Count == 0) show("", "No messages yet.", false);
            for (int i = Mathf.Max(0, all.Count - most); i < all.Count; i++) show(all[i].Who, all[i].Text, all[i].Who == "You");
        }

        private static void Keep(string who, string s)
        {
            all.Add(new Said { Who = who, Text = s, At = Time.unscaledTime });
            if (all.Count > 30) all.RemoveAt(0);
        }

        private static string Line(Said s) => $"<b><color={(s.Who == "You" ? "#7CE38B" : "#6BC5FF")}>{s.Who}</color></b>  {s.Text}";

        /// <summary>The last ones, for the page of the menu.</summary>
        internal static string History()
        {
            if (all.Count == 0) return "<color=#9AA4B2>No messages yet</color>";
            var b = new StringBuilder();
            for (int i = Mathf.Max(0, all.Count - 8); i < all.Count; i++) b.Append(i > Mathf.Max(0, all.Count - 8) ? "\n" : "").Append(Line(all[i]));
            return b.ToString();
        }

        /// <summary>The newest four of the last seconds, for while you play.</summary>
        internal static string Now(float now, out float left)
        {
            left = 0f;
            var b = new StringBuilder();
            if (On.Value)
                for (int i = Mathf.Max(0, all.Count - 4); i < all.Count; i++)
                {
                    float l = all[i].At + 9f - now;
                    if (l <= 0f) continue;
                    left = Mathf.Max(left, l);
                    b.Append(b.Length > 0 ? "\n" : "").Append(Line(all[i]));
                }
            return b.ToString();
        }

        internal static void Wait(float now) { for (int i = Mathf.Max(0, all.Count - 4); i < all.Count; i++) if (all[i].At + 9f > now) all[i].At = now; }
        internal static void SlowTick()
        {
            string now = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : null;
            if (now != room) { room = now; muted.Clear(); all.Clear(); got.Clear(); mine.Clear(); Sent = 0; }
        }
    }
}
