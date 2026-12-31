// The window about a new version. It opens by itself the moment there is one, whatever you are doing, and stays until you have pressed Update now or Not now: what is new, what you can take, what happens then.
// While it is loaded it shows how far it is, and at the end that the game must be started again. It is there with either menu. The same as news.inc of the Quest version.
using System;
using AoQShared;
using UnityEngine;

namespace DoggoLeveling
{
    internal static partial class QuestMenu
    {
        internal static class News
        {
            private const float W = 1260f;
            private static readonly Board window = new Board();
            private struct Hot { internal float X, Y, W, H; internal Action Press; internal int Part; }
            private static readonly Hot[] hot = new Hot[9];
            private static int hotN, at = -1;
            private static bool shown, seenReady, wasReady;
            private static float size = 1f, high, next, calm;

            private enum Is { Nothing, Asks, Loads, Ready, Trouble }
            private static Is Kind => Updater.Asks ? Is.Asks : Updater.AnyLoads ? Is.Loads : Updater.Trouble != "" ? Is.Trouble : Updater.AnyReady || Updater.AnyCame ? Is.Ready : Is.Nothing;
            internal static bool Shown => shown;
            /// <summary>It waits for your answer: nothing else closes it, and no menu opens over it.</summary>
            internal static bool Must => shown && Updater.Asks;

            internal static void Away()
            {
                if (shown) PointerAway();
                shown = false;
                window.Gone();
            }
            internal static int PartPic(int i) => i == Parts.Maps_ ? P.I_MAPS : i == Parts.Bosses ? P.I_BOSS : i == Parts.Games ? P.I_PLAY : i == Parts.Dungeon ? P.I_DUNGEON : P.I_PAW;
            private static void Done() { Updater.Seen(); Away(); }
            private static void Later() { Updater.NotNow(); Away(); }
            private static void Take() { Updater.Get(); next = 0f; }

            private static void Button(float x, float y, float w, float h, string text, int pic, bool strong, Action press)
            {
                bool lit = at == hotN;
                if (hotN >= hot.Length) return;
                hot[hotN++] = new Hot { X = x, Y = y, W = w, H = h, Press = press, Part = -1 };
                Board.Box(x, y, w, h, 16f, lit ? Sheet : strong ? 0x4C8F3BFFu : 0x2F463BFFu);
                float n = Board.Wide(text, 40f, Board.Bold) + 54f, l = x + (w - n) / 2f;
                Board.Picture(pic, l, y + h / 2f - 19f, 38f, 38f, lit ? Ink : strong ? 0xFFFFFFFF : Brass);
                Board.Text(l + 54f, y + h / 2f + 14f, 40f, Board.Bold, lit ? Ink : 0xFFFFFFFF, text);
            }
            /// <summary>One step of what happens next: its number, and what it is.</summary>
            private static float Step(float x, float y, float w, int n, string text)
            {
                Board.Box(x, y, 42f, 42f, 21f, 0x3A5549FF);
                Board.Middle(x + 21f, y + 31f, 28f, Board.Bold, Paper, n.ToString());
                return y + Mathf.Max(Board.Words(x + 60f, y + 2f, w - 60f, 29f, 38f, Board.Text_, Paper, text) + 10f, 52f);
            }

            private static void Paint()
            {
                var kind = Kind;
                bool part = Updater.AnyOffered(true);
                for (int pass = 0; pass < 2; pass++)                          // first how high it is, then for real
                {
                    const float x = 56f, w = W - 112f;
                    float y = 46f, h = high;
                    hotN = 0;
                    Board.Start();
                    if (pass > 0)
                    {
                        Board.Shade(20f, 30f, W - 40f, h - 40f, 120f, 0x00000090);
                        Board.Box(0f, 0f, W, h, 34f, 0x8A6532FF);
                        Board.Box(6f, 6f, W - 12f, h - 12f, 29f, Cloth);
                        Board.Box(6f, 6f, W - 12f, 132f, 29f, Deep);
                        Board.Box(6f, 80f, W - 12f, 58f, 0f, Deep);
                    }
                    Board.Picture(kind == Is.Ready ? P.I_CHECK : kind == Is.Trouble ? P.I_WARN : P.I_GET, x, y, 58f, 58f, kind == Is.Ready ? Green_ : kind == Is.Trouble ? Red_ : Brass);
                    Board.Text(x + 80f, y + 48f, 64f, Board.Head, Paper, kind == Is.Ready ? Updater.Ready(0) ? "The new version is here" : "The new parts are here" : kind == Is.Loads ? "It is on its way" : kind == Is.Trouble ? "It could not be loaded" : Updater.Offered(0) ? "A new version is out" : "There is more for you");
                    y = 172f;
                    if (kind == Is.Asks)
                    {
                        if (Updater.Offered(0))
                        {
                            float e = Board.Text(x, y + 34f, 34f, Board.Text_, Quiet, "You have " + ModInfo.Version) + 20f;
                            Board.Picture(P.I_ARROW, e, y + 10f, 30f, 30f, Brass);
                            Board.Text(e + 50f, y + 34f, 34f, Board.Bold, Green_, "you get " + Updater.New(0));
                            y += 66f;
                        }
                        string news = Updater.News();
                        if (news != "")
                        {
                            Board.Text(x, y + 36f, 46f, Board.Head, Paper, "What is new");
                            y += 54f;
                            foreach (string line in news.Split('\n')) y += Board.Words(x, y, w, 30f, 39f, Board.Text_, Paper, line) + 6f;
                            y += 10f;
                        }
                        if (part)
                        {
                            Board.Text(x, y + 36f, 46f, Board.Head, Paper, "What you want");
                            y += 54f;
                            for (int i = 0; i < Parts.Count; i++)
                            {
                                if (!Updater.Offered(i)) continue;
                                bool lit = at == hotN;
                                hot[hotN++] = new Hot { X = x, Y = y, W = w, H = 76f, Part = i };
                                Board.Box(x, y, w, 76f, 14f, lit ? Sheet : Card);
                                Board.Picture(PartPic(i), x + 22f, y + 18f, 40f, 40f, lit ? Ink : Brass);
                                float e = Board.Text(x + 84f, y + 50f, 35f, Board.Text_, lit ? Ink : Paper, Parts.Names[i] + " " + Updater.New(i));
                                Board.Text(e + 22f, y + 49f, 28f, Board.Text_, lit ? Ink2 : Quiet, Updater.Mb(i) + " MB" + (i > 0 && !Parts.Here(i) ? ", " + Parts.About[i] : ""));
                                Switch(x + w - 22f, y + 38f, Updater.Ticked(i), lit);
                                y += 84f;
                            }
                            y += 10f;
                        }
                        Board.Text(x, y + 36f, 46f, Board.Head, Paper, "What happens then");
                        y += 58f;
                        int mb = 0;
                        bool atOnce = !Updater.Offered(0);                    // only parts that were not here at all: they start by themselves
                        for (int i = 0; i < Parts.Count; i++) if (Updater.Offered(i) && Updater.Ticked(i)) { mb += Updater.Mb(i); atOnce &= !Parts.Here(i); }
                        y = Step(x, y, w, 1, "It loads " + mb + " MB while you go on playing.");
                        y = Step(x, y, w, 2, "A window like this one tells you when it is ready.");
                        y = Step(x, y, w, 3, atOnce ? "They start by themselves. You find them in the menu." : "Close the game and start it again: that is all. Your level, coins and settings stay.");
                        y += 16f;
                        Button(x, y, w * 0.58f, 100f, "Update now", P.I_GET, true, Take);
                        Button(x + w * 0.58f + 16f, y, w * 0.42f - 16f, 100f, "Not now", P.I_CLOSE, false, Later);
                        y += 116f;
                        Board.Text(x, y + 26f, 26f, Board.Text_, Quiet, "Not now: it asks again the next time you start the game. You find it in Settings, Updates.");
                        y += 50f;
                    }
                    else if (kind == Is.Loads)
                    {
                        for (int i = 0; i < Parts.Count; i++)
                        {
                            int p = Updater.Percent(i);
                            bool done = Updater.Ready(i);
                            if (p < 0 && !done && !Updater.Comes(i)) continue;
                            Board.Text(x, y + 36f, 36f, Board.Text_, Paper, Parts.Names[i]);
                            Board.Right(x + w, y + 36f, 36f, Board.Bold, done ? Green_ : Brass, done ? "ready" : p < 0 ? "comes after it" : p + "%");
                            Bar(x, y + 56f, w, 20f, done ? 1f : p / 100f, Card, done ? Green_ : Brass);
                            y += 92f;
                        }
                        y += Board.Words(x, y, w, 30f, 39f, Board.Text_, Quiet, "You can close this window and go on playing. It opens again when everything is ready.") + 26f;
                        Button(x, y, w, 96f, "Go on playing", P.I_CHECK, true, Away);
                        y += 116f;
                    }
                    else
                    {
                        string s = kind == Is.Trouble ? Updater.Trouble + "\n\nLook if your internet works. In Settings, Updates you can try it again, and it asks again the next time you start the game."
                            : Updater.Ready(0) ? "Close the game and start it again, and you have it. Until then everything goes on as it was." : Updater.AnyReady ? "The new parts are there the next time you start the game." : "You can use them right now: you find them in the menu.";
                        y += Board.Words(x, y, w, 34f, 44f, Board.Text_, Paper, s) + 26f;
                        Button(x, y, w, 96f, "All right", P.I_CHECK, true, Done);
                        y += 116f;
                    }
                    high = y + 6f;
                }
                window.Show("DoggoLeveling_News", W, high, 510);
            }

            /// <summary>asked: from the menu. Otherwise it opens by itself.</summary>
            internal static void Show(bool asked)
            {
                if (Kind == Is.Nothing || !Board.Ready || Eyes() == null) return;
                if (open) Close();
                if (asked || Updater.Asks) { Updater.Told(); ShutOthers(); }
                at = -1;
                Paint();
                if (!Place(window, 0.02f, out size)) { window.Gone(); return; }
                shown = true;
                next = 0f;
                Sfx.Me("beep", 0.3f);
            }

            /// <summary>The menu of the game is open from the first second in the level the game starts with. Only one that you have opened yourself is in the way: it was shut before.</summary>
            private static object level;
            private static bool wasShut;
            private static Vector3 stood;
            private static bool OwnGameMenu()
            {
                var pc = Walker();                                            // another level has another one
                if (!ReferenceEquals(pc, level)) { level = pc; wasShut = false; }
                if (!GameMenu) { wasShut = true; return false; }
                return wasShut;
            }

            private static float lost;                                    // since when it is out of sight
            /// <summary>In front of you again, when you have turned away from it or it is far off.</summary>
            private static void Follow(float now)
            {
                var eye = Eyes();
                if (eye == null || !window.There) return;
                var to = window.Go.transform.position - eye.position;
                bool gone = to.magnitude > 3f || Vector3.Angle(Vector3.ProjectOnPlane(eye.forward, Vector3.up), Vector3.ProjectOnPlane(to, Vector3.up)) > 65f;
                if (!gone) { lost = 0f; return; }
                if (lost <= 0f) lost = now;
                if (now - lost < 0.7f) return;
                lost = 0f;
                Place(window, 0.02f, out size);
            }

            internal static void Tick(float now, bool tap)
            {
                var kind = Kind;
                bool done = kind == Is.Ready || kind == Is.Trouble, must = Updater.Asks;
                if (!done) wasReady = seenReady = false;
                bool wants = must || done && !wasReady && !seenReady;
                if (!shown && !wants) { calm = 0f; return; }
                bool dead = StaticVariables.killed || StaticVariables.grabbed, busy = !must && (dead || Games.Running || Games.On != null || BossHere || Races.Racing || Menus.Pc || OwnGameMenu());
                if (shown)
                {
                    if (!window.There || busy || open || kind == Is.Nothing) { Away(); return; }      // another level, or a fight. As long as it needs an answer it comes again at once
                    if (must) Follow(now);
                    int on_ = -1;
                    if (Aim(window, size, out float x, out float y, out bool click))
                    {
                        for (int i = 0; i < hotN; i++) if (Inside(x, y, hot[i].X, hot[i].Y, hot[i].W, hot[i].H)) on_ = i;
                        if (on_ != at) { at = on_; next = 0f; }
                        if (click && on_ >= 0)
                        {
                            Sfx.Me("beep", 0.3f);
                            var h = hot[on_];
                            if (h.Press != null) h.Press(); else Updater.Tick(h.Part, !Updater.Ticked(h.Part));
                            next = 0f;
                            if (!shown) return;
                        }
                    }
                    if (tap && done) { Done(); return; }
                    if (now >= next) { Paint(); next = now + 0.5f; }
                    return;
                }
                var pm = PlayerManager.instance;
                if (busy || dead || pm == null || pm.player == null || must && now < next) { calm = 0f; return; }
                if (must) { next = now + 1f; Updater.Told(); Show(false); return; }         // at once, whatever you are doing
                if (open) { calm = 0f; return; }
                var place = pm.player.transform.position;                     // it is ready: not while you fly or run
                if (calm <= 0f || Vector3.Distance(place, stood) > 1.2f) { calm = now; stood = place; }
                if (now - calm < 2f) return;
                calm = 0f;
                wasReady = seenReady = true;
                Show(false);
            }
        }
    }
}
