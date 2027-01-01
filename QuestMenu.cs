// The menu of the Quest version, on the PC: a board in front of you that the mod draws itself (Board.cs). It is the menu you start with, and holding X opens and closes it;
// in the settings you can take the pages in AoQ Mod Manager instead. On the left the groups, on top the pages of the group you are in, then what you can press, and on the right what the thing you are on is.
// The same as menu.c of the Quest version. What is on the pages is in QuestPages.cs, the window about a new version is in News.cs.
using System;
using System.Collections.Generic;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using But = OVRInput.Button;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    /// <summary>The two menus that this mod can have: the one of AoQ Mod Manager and the one of the Quest version.</summary>
    internal static class Menus
    {
        private static int frame = -1;
        private static bool pc;
        /// <summary>The PC menu is open. Asked for many times in a frame, looked up once.</summary>
        internal static bool Pc { get { int f = Time.frameCount; if (f != frame) { frame = f; pc = AoQMM.ModMenu.IsOpen; } return pc; } }
        internal static bool Open => QuestMenu.Here || Pc;
        internal static void Say(string text, bool warn) { if (QuestMenu.Here) QuestMenu.Note(text); else AoQMM.ModMenu.Toast(text, warn ? AoQMM.ToastKind.Warning : AoQMM.ToastKind.Success); }
        internal static void Say(string text) { if (QuestMenu.Here) QuestMenu.Note(text); else AoQMM.ModMenu.Toast(text); }
    }

    internal static partial class QuestMenu
    {
        // The colours: the cloth of a cloak, paper, brass, and the flares.
        private const uint Cloth = 0x16231EFF, Deep = 0x0E1814FF, Card = 0x22362DFF, Tile = 0x294037FF, Paper = 0xF2E8D0FF, Sheet = 0xEBDDB8FF, Ink = 0x1A241FFF, Ink2 = 0x59624FFF, Quiet = 0xA9B9AAFF, Brass = 0xE3B450FF,
            Green_ = 0x8AD073FF, Red_ = 0xEC7C62FF, Blue_ = 0x86C1E2FF, Purple = 0xC39BEEFF, Orange = 0xF0A650FF;      // what you are on turns into a sheet of paper
        private const string Gold = "#E3B450", Green = "#8AD073", Blue = "#86C1E2", Red = "#EC7C62";                  // the same for inside of a text

        private const float Wide = 1980f, High = 1290f, Top = 118f, Side = 292f, Foot = 78f;                          // millimetres: the board, the strip at the top, the groups on the left, the line at the bottom
        private const float ListX = 322f, ListW = 1010f, RightX = 1372f, RightW = 578f, FullW = RightX + RightW - ListX, Low = High - Foot - 14f, Gap = 9f;      // the list, and what it is on the right
        private const float Far = 1.5f;

        // ---- the settings ----

        private static ConfigEntry<bool> on;
        private static ConfigEntry<string> way;
        internal static ConfigEntry<string> Key;
        internal static readonly string[] Ways = { "Hold X, or both sticks in", "Hold X", "Hold Y", "Both sticks in" };
        internal static int Way { get => way == null ? 0 : Mathf.Max(0, Array.IndexOf(Ways, way.Value)); set => way.Value = Ways[Mathf.Clamp(value, 0, Ways.Length - 1)]; }
        /// <summary>You switched it on, or there is no other menu.</summary>
        internal static bool Used => on != null && on.Value || !AoQMM.ModMenu.HostPresent;
        internal static bool Wanted => on != null && on.Value;
        internal static void Set(bool yes)
        {
            if (on == null || on.Value == yes) return;
            on.Value = yes;
            if (yes) { if (Open()) Note("This is the menu of the Quest version. " + Ways[Way] + ": open or close it. Settings: back to the PC menu"); }
            else if (AoQMM.ModMenu.HostPresent) ToPc("settings");
        }
        private static string keyWas;
        private static KeyCode key;

        internal static void Init()
        {
            on = Plugin.Cfg.Bind("Menu", "OwnMenu", true, "Use the menu of this mod: a board in front of you that opens and closes when you hold X. Off = the pages in AoQ Mod Manager instead.");
            way = Plugin.Cfg.Bind("Menu", "QuestMenuOpens", Ways[0], new ConfigDescription("What opens and closes the Quest menu.", new AcceptableValueList<string>(Ways)));
            Key = Plugin.Cfg.Bind("Menu", "QuestMenuKey", "None", "A key on your keyboard that opens it too (a Unity KeyCode name).");
        }

        // ---- where you are in it ----

        private static Board board = new Board(), cursor = new Board();
        private static bool open, onBar;                         // onBar: the stick is on the groups on the left
        private static int page, row, sure = -1;
        private static float noteUntil, nextDraw, scroll, scrollTo, scale = 1f;
        private static string note = "";
        private static readonly float[] heldSince = new float[6];
        private static int[] lastIn, lastRow;                    // the page you had open in each group, and the thing you were on: going back is one press

        internal static bool Here => open;
        internal static void Note(string s) { note = Plugin.Clean(s); noteUntil = Time.unscaledTime + 5f; nextDraw = 0f; }

        private static int GroupOf(int p) { int g = 0; while (g < groups.Length - 1 && p >= groups[g + 1].First) g++; return g; }
        private static int End(int g) => g + 1 < groups.Length ? groups[g + 1].First : pages.Length;
        /// <summary>To another group: the page you had there. To the group you are in: its first page.</summary>
        private static int GroupPage(int g, int now) { int p = lastIn[g]; return g == GroupOf(now) || p < groups[g].First || p >= End(g) ? groups[g].First : p; }

        // ---- the board in the world ----

        private static OVRPlayerController walker;
        private static bool walked, turned;
        private static readonly System.Reflection.FieldInfo fToggle = Safe.Field(typeof(OVRPlayerController), "menuToggle");
        private static OVRPlayerController Walker()
        {
            if (walker != null) return walker;
            var pm = PlayerManager.instance;
            walker = pm != null && pm.player != null ? pm.player.GetComponentInParent<OVRPlayerController>() : null;
            return walker != null ? walker : walker = Object.FindObjectOfType<OVRPlayerController>();
        }
        /// <summary>The stick is for the menu, so it does not walk.</summary>
        private static void Still(bool yes)
        {
            var pc = Walker();
            if (pc == null) return;
            if (yes) { walked = pc.EnableLinearMovement; pc.EnableLinearMovement = false; }
            else if (walked) pc.EnableLinearMovement = true;
        }
        /// <summary>While the stick is the menu's, the game does not count down its slide and its jump any more: it does that in its walking. So a slide that was on
        /// when the menu opened would never end, and a jump would leave you hanging. The same countdown as the game's, every frame the menu is open.</summary>
        private const float SlideEnds = 0.7f;               // of the slide, a second, on the ground with the menu open. The game: 0.1
        private static void RunOut()
        {
            var pc = walker;
            if (pc == null || pc.EnableLinearMovement) return;
            float dt = Time.deltaTime;
            var body = pc.GetComponent<CharacterController>();
            bool ground = body != null && body.isGrounded;
            StaticVariables.airJumpLerpDown = Mathf.Max(0f, StaticVariables.airJumpLerpDown - (ground ? SlideEnds : 0.1f) * dt);      // on the ground it comes to rest in about a second and a half: you are reading
            StaticVariables.airJumpLerpUp = Mathf.Min(1f, StaticVariables.airJumpLerpUp + dt);
            if (pc.jumpLerpDown > -1f) pc.jumpLerpDown -= dt; else { pc.jumpLerpDown = -1f; pc.jumping = false; StaticVariables.jumpBack = false; }
            pc.jumpLerpBack = Mathf.Max(0f, pc.jumpLerpBack - dt);
            if (StaticVariables.attached || StaticVariables.grabbed || ground && pc.disableSliding) StaticVariables.airJumpLerpDown = 0f;
        }
        /// <summary>The switch in the settings: pushing a stick does nothing while the menu is open.</summary>
        internal static bool Drift { get => Progress.Get("set_drift") == 1; set => Progress.Put("set_drift", value ? 1 : 0); }
        /// <summary>With "Stick drift" on the right stick does not turn you either. Every frame, because the game switches it on again when a roll is over. Without a headset the mouse looks around as before.</summary>
        private static void NoTurning(bool yes)
        {
            if (walker == null) { turned = false; return; }
            if (yes ? !walker.EnableRotation || !Headset : !turned) return;
            turned = yes;
            walker.EnableRotation = !yes;
        }
        internal static bool GameMenu { get { var pc = walker != null ? walker : null; return pc != null && pc.nonInteractMenu != null && pc.nonInteractMenu.activeSelf; } }
        /// <summary>The PC menu and the menu of the game close, so that there is only one.</summary>
        private static void ShutOthers()
        {
            if (AoQMM.ModMenu.IsOpen)
            {
                if (AoQMM.ModMenu.OpenMenuId == ModInfo.Guid) AoQMM.ModMenu.Open();      // it comes back to its last page: that should be the list of mods, not this mod
                AoQMM.ModMenu.Close();
            }
            Walker();
            if (!GameMenu) return;
            Safe.Set(walker, fToggle, true);
            walker.MenuToggle();
        }
        private static bool byHand;                              // the PC menu was asked for from here
        internal static void ToPc(string to) { Close(); byHand = true; pcWas = oursWas = true; AoQMM.ModMenu.Open(ModInfo.Guid, to); }

        // while it is open the picture in the headset has more dots: only for who switches it on
        private static float eyesWere;
        internal static bool Soft => Progress.Get("set_sharpmenu") != 1;      // off unless asked for: the headset makes its picture anew when this changes, which is black for a moment and can crash
        internal static void Sharp(bool on)
        {
            if (on == eyesWere > 0f || on && (Soft || Detail.Level < 2 || !Headset)) return;
            float now = UnityEngine.XR.XRSettings.eyeTextureResolutionScale;
            if (on) { if (now > 0.3f && now < 1.5f) { eyesWere = now; UnityEngine.XR.XRSettings.eyeTextureResolutionScale = now * 1.25f; } }
            else { UnityEngine.XR.XRSettings.eyeTextureResolutionScale = eyesWere; eyesWere = 0f; }
        }

        internal static void Close()
        {
            PointerAway();
            board.Gone();
            cursor.Gone();
            if (open) { Still(false); NoTurning(false); }
            Sharp(false);
            open = false;
            Progress.Save();
        }

        /// <summary>Where your eyes are: the game's main camera, or else the player's own, or else any camera there is.</summary>
        internal static Transform Eyes()
        {
            var cam = Camera.main;
            if (cam != null) return cam.transform;
            var pm = PlayerManager.instance;
            if (pm != null && pm.centerEyeAnchor != null) return pm.centerEyeAnchor.transform;
            cam = Object.FindObjectOfType<Camera>();
            return cam != null ? cam.transform : null;
        }

        /// <summary>How much room there is in front of you: with a wall close by the board comes closer, and is as much smaller.</summary>
        private static float Room(Vector3 from, Quaternion turn)
        {
            float near = Far;
            for (int i = 0; i < 9; i++)                          // its middle, corners and sides
            {
                var to = turn * new Vector3((i % 3 - 1) * Wide / 2200f, (i / 3 - 1) * High / 2200f, Far);
                float far = to.magnitude;
                if (Physics.Raycast(from, to / far, out var hit, far, ~(1 << 2) & ~(1 << 8), QueryTriggerInteraction.Ignore) && hit.distance > 0.25f && !Mine(hit.collider)) near = Mathf.Min(near, Far * hit.distance / far);
            }
            return Mathf.Max(near, Far * 0.7f);                  // never small and right in your face: rather a bit into the wall
        }
        /// <summary>What belongs to me or moves does not count as a wall: my own body and what I hold, other players, titans.</summary>
        private static bool Mine(Collider c)
        {
            if (c == null) return true;
            var pm = PlayerManager.instance;
            if (pm != null && pm.player != null && c.transform.IsChildOf(pm.player.transform.root)) return true;
            return c.attachedRigidbody != null || c.gameObject.name.StartsWith("DoggoL", StringComparison.Ordinal);
        }

        /// <summary>In front of your eyes, upright, and it moves along with you. down: so much lower than your eyes.</summary>
        private static bool Place(Board b, float down, out float size)
        {
            size = 1f;
            var eye = Eyes();
            if (eye == null || !b.There) return false;
            Vector3 at = eye.position, to = Vector3.ProjectOnPlane(eye.forward, Vector3.up);
            var turn = Quaternion.LookRotation(to.sqrMagnitude < 0.0001f ? Vector3.forward : to);
            float away = Room(at, turn);
            size = away / Far;
            var t = b.Go.transform;
            t.localScale = Vector3.one * size;
            t.position = at + turn * new Vector3(0f, -down * size, away);
            t.rotation = turn;
            if (eye.parent != null) t.SetParent(eye.parent, true);
            return true;
        }

        internal static bool Open()
        {
            if (open) return true;
            if (!Board.Ready) { Plugin.Say("The Quest menu can't be shown: its picture is missing", true); return false; }
            if (Eyes() == null) return false;
            if (News.Must) { Sfx.Me("pop", 0.3f); return false; }      // first the answer about the update
            ShutOthers();
            News.Away();
            if (lastIn == null) { lastIn = new int[groups.Length]; lastRow = new int[pages.Length]; }
            open = true;                                         // from here on Close cleans up
            Sharp(true);
            onBar = false;
            sure = -1;
            noteUntil = 0f;
            if (page == ChatAt) row = 0;                         // not on the keys, or the stick would only choose letters
            scroll = scrollTo = 0f;
            Draw();
            ShowRow();
            scroll = scrollTo;
            nextDraw = 0f;
            if (!Place(board, 0.05f, out scale)) { Close(); return false; }
            Still(true);
            return true;
        }

        // ---- what is on a page ----

        private enum K { Row, Tile, Key, Head, Text, Fact }
        private enum S { None, Price, Mine, On, Not }            // what you have of it: a price, it is yours, it is in use, not yet
        private sealed class Thing
        {
            internal K Kind;
            internal S State;
            internal int Sw, Across, Pic, Line, Cost;            // Sw: 1 off, 2 on
            internal bool Right;                                 // it stands on the right side, where otherwise the explanation is
            internal bool Big, Rests;                            // Big: a button that does something big. Rests: nothing happens when you press it
            internal string Name, Value, Sub, Tip, Does, Again, Title;
            internal uint Tint;
            internal Action Press;
            internal float Part, X, Y, W, H;                     // Part: a bar, 0 to 1, below 0 = none

            internal Thing Clean(K kind)
            {
                Kind = kind; State = S.None; Sw = Line = Cost = 0; Across = 1; Pic = -1; Big = Rests = false; Right = beside; Tint = 0; Press = null; Part = -1f; X = Y = W = H = 0f;
                Name = Value = Sub = Tip = Does = Again = Title = null;
                return this;
            }
            internal Thing Shows(string s) { Value = s; return this; }
            internal Thing Under(string s) { Sub = s; return this; }
            internal Thing Tells(string s) { Tip = s; return this; }
            internal Thing Doing(string s) { Does = s; return this; }                    // what pressing it does
            internal Thing Asks(string s) { Again = s; return this; }                    // it asks once more before it does it, with these words
            internal Thing Called(string s) { Title = s; return this; }                  // what it is called on the right side
            internal Thing Turned(bool yes) { Sw = yes ? 2 : 1; return this; }           // a switch
            internal Thing Price(int coins) { State = S.Price; Cost = coins; return this; }
            internal Thing Is(S s) { State = s; return this; }
            internal Thing Face(int pic) { Pic = pic; return this; }
            internal Thing Painted(uint rgba) { Tint = rgba; return this; }
            internal Thing Loud() { Big = true; return this; }
            internal Thing Still() { Rests = true; return this; }
            internal Thing Filled(float p) { Part = Mathf.Clamp01(p); return this; }
            internal Thing AsKey() { Kind = K.Key; return this; }
        }
        private static readonly List<Thing> things = new List<Thing>();      // all that were ever needed; itemN of them are on the page
        private static readonly List<int> focus = new List<int>();           // those that you can be on, in order
        private static int itemN, tileAcross;
        private static float tileHigh, allHigh;
        private static bool plainPage;
        private static bool beside;                                           // from here on things stand on the right side
        private static int listRow;                                           // where you were on the left, when you are on the right
        private const int RightLine = 10000;
        private static void Beside() { beside = true; Tiles(1); }
        private static int aboutPic;                                          // the right side while nothing explains itself
        private static string aboutTitle, aboutText;

        private static Thing Add(K kind) { if (itemN == things.Count) things.Add(new Thing()); return things[itemN++].Clean(kind); }
        /// <summary>From here on the things to press stand next to each other: so many across, this high. 1 = rows again.</summary>
        private static void Tiles(int across, float high = 0f) { tileAcross = across; tileHigh = high; }
        /// <summary>One thing that you can press. What is said after it (Face, Tells..) is about this one.</summary>
        private static Thing To(string name, Action press)
        {
            var t = Add(tileAcross > 1 && tileHigh > 100f ? K.Tile : K.Row);
            t.Name = name; t.Press = press; t.Across = Mathf.Max(1, tileAcross); t.H = tileHigh;
            focus.Add(itemN - 1);
            return t;
        }
        private static void Title(string s) => Add(K.Head).Name = s;
        private static void Words(string s) => Add(K.Text).Name = s;         // a few lines to read
        private static Thing Fact(string name, string s) { var t = Add(K.Fact); t.Name = name; t.Value = s; return t; }      // a line with a name and what it is
        private static void About(int pic, string title, string text) { aboutPic = pic; aboutTitle = title; aboutText = text; }
        private static void ToPage(int p) { page = p; row = 0; onBar = false; scroll = scrollTo = 0f; sure = -1; nextDraw = 0f; }
        /// <summary>1,234, everywhere the same.</summary>
        private static string N(long n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        // ---- where everything is ----

        private static float ListWide => plainPage ? FullW : ListW;
        private struct Tab { internal float X, Y, W, H; internal int Page; }
        private static readonly List<Tab> tabs = new List<Tab>();
        private static float tabsLow;                                         // where the pages of the group end
        private static void LayTabs()
        {
            int g = GroupOf(page);
            float x = ListX - 6f, y = Top + 18f;
            tabs.Clear();
            if (End(g) - groups[g].First < 2) { tabsLow = y; return; }        // one page: nothing to choose
            for (int p = groups[g].First; p < End(g); p++)
            {
                float w = Board.Wide(pages[p].Name, 31f, Board.Bold) + 40f;
                if (x + w > RightX + RightW + 6f) { x = ListX - 6f; y += 62f; }
                tabs.Add(new Tab { X = x, Y = y, W = w, H = 56f, Page = p });
                x += w + 8f;
            }
            tabsLow = y + 56f + 18f;
        }

        private const float SidePic = 190f;
        private static float sideText;                                        // how high the words above the things on the right are
        private static void LayRight()
        {
            const float wide = RightW - 28f, off = RightX + 14f - ListX;
            sideText = Board.Words(0f, 0f, RightW - 52f, 26f, 34f, Board.Text_, 0, aboutText, false);
            float y = tabsLow + 14f + SidePic + 82f + sideText + 14f, high = 0f;
            int col = 0, line = RightLine - 1, across = 0;
            for (int i = 0; i < itemN; i++)
            {
                var t = things[i];
                if (!t.Right) continue;
                bool free = t.Kind <= K.Key;
                if (!free || t.Across != across || col >= across) { if (col > 0) y += high + 7f; col = 0; high = 0f; across = free ? t.Across : 0; if (free) line++; }
                if (free)
                {
                    float w = (wide - 7f * (t.Across - 1)) / t.Across;
                    t.X = off + (w + 7f) * col; t.Y = y; t.W = w; t.Line = line;
                    if (t.H < 1f) t.H = 62f;
                    if (t.H > high) high = t.H;
                    col++;
                    continue;
                }
                t.X = off; t.Y = y; t.W = wide; t.Line = -1;
                t.H = t.Kind == K.Head ? 44f : t.Kind == K.Text ? Board.Words(0f, 0f, wide - 20f, 27f, 36f, Board.Text_, 0, t.Name, false) + 4f : 40f;
                y += t.H + 4f;
            }
        }
        private static void LayOut()
        {
            if (beside) LayRight();
            float y = 0f, wide = ListWide, high = 0f;
            int col = 0, line = -1, across = 0;
            for (int i = 0; i < itemN; i++)
            {
                var t = things[i];
                if (t.Right) continue;
                bool free = t.Kind <= K.Key;
                if (!free || t.Across != across || col >= across) { if (col > 0) y += high + Gap; col = 0; high = 0f; across = free ? t.Across : 0; if (free) line++; }
                if (free)
                {
                    float w = (wide - Gap * (t.Across - 1)) / t.Across;
                    t.X = (w + Gap) * col; t.Y = y; t.W = w; t.Line = line;
                    if (t.H < 1f) t.H = t.Sub != null ? 98f : 74f;
                    if (t.H > high) high = t.H;
                    col++;
                    continue;
                }
                t.X = 0f; t.Y = y; t.W = wide; t.Line = -1;
                if (t.Kind == K.Head) { if (i > 0) { y += 16f; t.Y = y; } t.H = 46f; }
                else if (t.Kind == K.Text) t.H = Board.Words(0f, 0f, wide - 20f, 27f, 36f, Board.Text_, 0, t.Name, false) + 4f;
                else t.H = t.Part >= 0f ? 52f : 40f;
                y += t.H + (t.Kind == K.Fact ? 4f : Gap);
            }
            if (col > 0) y += high;
            allHigh = y;
        }
        private static float SeeHigh => Low - tabsLow;
        private static void KeepIn() { float most = Mathf.Max(0f, allHigh - SeeHigh); scrollTo = Mathf.Clamp(scrollTo, 0f, most); scroll = Mathf.Clamp(scroll, 0f, most); }
        /// <summary>The thing you are on is in sight, with what stands above it.</summary>
        private static void ShowRow()
        {
            if (row < 0 || row >= focus.Count || things[focus[row]].Right) return;
            var t = things[focus[row]];
            float top = t.Y, low = t.Y + t.H;
            int i = focus[row];
            while (i > 0 && (things[i - 1].Kind > K.Key || things[i - 1].Line == t.Line)) { i--; if (things[i].Y < top) top = things[i].Y; }
            if (low - top > SeeHigh * 0.7f) top = t.Y;
            if (top - 12f < scrollTo) scrollTo = top - 12f;
            if (low + 12f > scrollTo + SeeHigh) scrollTo = low + 12f - SeeHigh;
            KeepIn();
        }

        // ---- drawing ----

        private static bool Icon(int p) => p >= P.I_FIRST && p <= P.I_LAST;
        private static bool Map(int p) => p >= P.MAP_FIRST && p <= P.MAP_LAST;
        private static bool Blade(int p) => p >= P.BLADE_FIRST && p <= P.BLADE_LAST;
        private static bool Boss(int p) => p >= P.BOSS_FIRST && p <= P.BOSS_LAST;
        private static bool Cape(int p) => p >= P.CAPE_FIRST && p <= P.CAPE_LAST;
        private static bool Handle(int p) => p >= P.SKIN_FIRST && p <= P.SKIN_LAST;

        private static void Coins(float right, float mid, float size, int coins, uint c)
        {
            Board.Picture(P.COIN, right - size * 1.15f, mid - size * 0.575f, size * 1.15f, size * 1.15f);
            Board.Right(right - size * 1.35f, mid + size * 0.35f, size, Board.Bold, c, N(coins));
        }
        private static void Bar(float x, float y, float w, float h, float p, uint back, uint c)
        {
            Board.Box(x, y, w, h, h / 2f, back);
            if (p > 0f) Board.Box(x, y, Mathf.Max(h, w * Mathf.Clamp01(p)), h, h / 2f, c);
        }
        private static void Switch(float right, float mid, bool yes, bool lit)
        {
            const float w = 112f, h = 48f;
            float x = right - w, y = mid - h / 2f;
            Board.Box(x, y, w, h, h / 2f, yes ? 0x5DA648FFu : lit ? 0xB9AE8CFFu : 0x3B4F45FFu);
            Board.Box(yes ? x + w - h + 5f : x + 5f, y + 5f, h - 10f, h - 10f, (h - 10f) / 2f, yes ? 0xFFFFFFFFu : lit ? 0xF6EFDCFFu : 0xB8C4B6FFu);
            Board.Middle(yes ? x + (w - h) / 2f + 8f : x + h + (w - h) / 2f - 8f, mid + 9f, 26f, Board.Bold, yes ? 0xFFFFFFFFu : lit ? Ink2 : 0xC3CEC0FFu, yes ? "On" : "Off");
        }
        /// <summary>What stands at the right end of a row: a switch, a price, that it is yours. Returns where it starts.</summary>
        private static float Ending(Thing t, float right, float mid, float size, bool lit)
        {
            if (t.Sw > 0) { Switch(right, mid, t.Sw == 2, lit); return right - 124f; }
            if (t.State == S.Price) { Coins(right, mid, size, t.Cost, lit ? 0x7A4E06FFu : Brass); return right - size * 1.6f - Board.Wide(N(t.Cost), size, Board.Bold); }
            if (t.State == S.On) { Board.Box(right - 40f, mid - 20f, 40f, 40f, 20f, 0x5DA648FF); Board.Picture(P.I_CHECK, right - 32f, mid - 12f, 24f, 24f); right -= 52f; }
            string s = t.Value ?? (t.State == S.Mine ? "Yours" : t.State == S.On ? "On" : "");
            if (s.Length == 0) return right;
            uint c = lit ? Ink : t.State == S.On ? Green_ : t.State == S.Mine || t.State == S.Not ? Quiet : Brass;
            return Board.Right(right, mid + size * 0.35f, size, Board.Text_, c, s) - 14f;
        }

        private static void DrawItem(int i, float y0)
        {
            var t = things[i];
            float x = ListX + t.X, y = y0 + t.Y, w = t.W, h = t.H, mid = y + h / 2f;
            if (y > Low || y + h < tabsLow) return;
            bool lit = !onBar && row < focus.Count && focus[row] == i, ask = sure >= 0 && sure < focus.Count && focus[sure] == i && t.Again != null;
            string name = ask ? t.Again : t.Name;
            uint c = lit ? Ink : Paper, quiet = lit ? Ink2 : Quiet;
            switch (t.Kind)
            {
                case K.Head: Board.Text(x + 4f, y + 36f, 45f, Board.Head, Paper, name); return;
                case K.Text: Board.Words(x + 6f, y + 2f, w - 20f, 27f, 36f, Board.Text_, Quiet, name); return;
                case K.Fact:
                    Board.Text(x + 6f, y + 30f, 30f, Board.Text_, Paper, name);
                    Board.Right(x + w - 10f, y + 30f, 30f, Board.Bold, Brass, t.Value);
                    if (t.Part >= 0f) Bar(x + 6f, y + 41f, w - 16f, 7f, t.Part, Card, t.Part >= 1f ? Green_ : Brass);
                    return;
                case K.Key:
                    Board.Box(x, y, w, h, 12f, lit ? Sheet : Card);
                    if (t.Pic >= 0) Board.Picture(t.Pic, x + w / 2f - 20f, mid - 20f, 40f, 40f, c); else Board.Middle(x + w / 2f, mid + 14f, 40f, Board.Bold, c, name);
                    return;
            }
            uint back = ask ? 0xB5452FFFu : lit ? Sheet : t.Big ? 0x2F5A3DFFu : t.Kind == K.Tile ? Tile : Card;
            if (ask) { c = quiet = Paper; lit = false; }
            Board.Plain = lit || ask;
            bool icon = Icon(t.Pic);
            if (t.Kind == K.Row)
            {
                float left = x + 24f, right = x + w - 22f;
                Board.Box(x, y, w, h, 13f, back);
                if (t.Pic >= 0)
                {
                    float s = icon ? 40f : h - 14f;
                    Board.Picture(t.Pic, x + 14f + (icon ? 6f : 0f), mid - s / 2f, s, s, icon ? lit ? Ink : t.Tint != 0 ? t.Tint : Brass : 0xFFFFFFFFu);
                    left = x + 14f + (icon ? 6f : 0f) + s + 18f;
                }
                else if (t.Tint != 0) { Board.Box(x + 18f, mid - 19f, 38f, 38f, 10f, t.Tint); left = x + 72f; }
                right = Ending(t, right, mid, 33f, lit);
                float size = Board.Fit(name, 35f, t.Big ? Board.Bold : Board.Text_, right - left);
                if (t.Sub != null) { Board.Text(left, y + 42f, size, Board.Text_, c, name); Board.Text(left, y + 78f, Board.Fit(t.Sub, 26f, Board.Text_, right - left), Board.Text_, quiet, t.Sub); }
                else Board.Text(left, mid + size * 0.35f, size, t.Big ? Board.Bold : Board.Text_, c, name);
                if (t.Part >= 0f) Bar(x + 14f, y + h - 9f, w - 28f, 5f, t.Part, lit ? 0xC9BC95FFu : 0x16231EFFu, t.Part >= 1f ? Green_ : lit ? 0x9A6A12FFu : Brass);
            }
            else
            {
                bool boss = Boss(t.Pic), has = t.Sw > 0 || t.State != S.None || t.Value != null;
                float under = has ? 84f : 48f, pic = h - under - 8f;
                Board.Box(x, y, w, h, 16f, back);
                if (Map(t.Pic) || Cape(t.Pic) || Handle(t.Pic)) Board.Fill(t.Pic, x + 8f, y + 8f, w - 16f, pic);
                else
                {
                    Board.Box(x + 8f, y + 8f, w - 16f, pic, 10f, lit ? 0xD9C99CFFu : boss ? 0x4A6B5CFFu : 0x38544AFFu);
                    if (Blade(t.Pic)) Board.Turned(t.Pic, x + w / 2f, y + 8f + pic / 2f, Mathf.Min(w - 26f, pic * 2f), 24f);
                    else if (icon) { float s = Mathf.Min(72f, pic - 16f); Board.Picture(t.Pic, x + w / 2f - s / 2f, y + 8f + pic / 2f - s / 2f, s, s, lit ? Ink : t.Tint != 0 ? t.Tint : Brass); }
                    else if (t.Pic >= 0) Board.Picture(t.Pic, x + 8f, y + 8f + (boss ? 6f : 4f), w - 16f, pic - (boss ? 6f : 8f));
                    else if (t.Tint != 0) Board.Box(x + w / 2f - pic * 0.3f, y + 8f + pic * 0.2f, pic * 0.6f, pic * 0.6f, 14f, t.Tint);
                    else Board.Middle(x + w / 2f, y + 8f + pic / 2f + 22f, 66f, Board.Head, lit ? Ink2 : Brass, name.TrimStart('-', ' ').Substring(0, 1));
                }
                if (t.State == S.On) { Board.Box(x + w - 48f, y + 14f, 34f, 34f, 17f, 0x5DA648FF); Board.Picture(P.I_CHECK, x + w - 41f, y + 21f, 20f, 20f); }
                float size = Board.Fit(name, 28f, Board.Text_, w - 16f), ny = y + h - under + 32f;
                Board.Middle(x + w / 2f, ny, size, Board.Text_, c, name);
                if (t.Sw > 0) Switch(x + w / 2f + 56f, ny + 32f, t.Sw == 2, lit);
                else if (t.State == S.Price) { float n = Board.Wide(N(t.Cost), 27f, Board.Bold) + 38f; Coins(x + w / 2f + n / 2f, ny + 27f, 27f, t.Cost, lit ? 0x7A4E06FFu : Brass); }
                else if (has) { string s = t.Value ?? (t.State == S.On ? "On" : "Yours"); Board.Middle(x + w / 2f, ny + 36f, Board.Fit(s, 26f, Board.Text_, w - 16f), Board.Text_, lit ? Ink2 : t.State == S.On ? Green_ : Quiet, s); }
                if (t.Part >= 0f) Bar(x + 14f, y + h - 9f, w - 28f, 5f, t.Part, lit ? 0xC9BC95FFu : 0x16231EFFu, t.Part >= 1f ? Green_ : Brass);
            }
            Board.Plain = false;
        }

        /// <summary>The right side when there is something to press on it: the picture and the name of what it is about, and its things below.</summary>
        private static void DrawRight()
        {
            const float x = RightX, w = RightW;
            float y = tabsLow;
            Board.Box(x, y, w, Low - y, 20f, Deep);
            y += 14f;
            Board.Box(x + 14f, y, w - 28f, SidePic, 14f, 0x3A564AFF);
            Board.Glow(x + w / 2f - 270f, y + 6f, 540f, SidePic - 12f, 0x8FB39BA0);
            if (aboutPic >= 0) Board.Picture(aboutPic, x + 14f, y + 6f, w - 28f, SidePic - 6f);
            y += SidePic;
            Board.Plain = true;
            Board.Text(x + 26f, y + 62f, Board.Fit(aboutTitle, 54f, Board.Head, w - 52f), Board.Head, Paper, aboutTitle);
            Board.Plain = false;
            Board.Clip(tabsLow, Low);
            Board.Words(x + 26f, y + 82f, w - 52f, 26f, 34f, Board.Text_, 0xD5DCCBFF, aboutText);
            for (int i = 0; i < itemN; i++) if (things[i].Right) DrawItem(i, 0f);
            Board.Clip();
        }

        /// <summary>The right side: what the thing you are on is, what it costs, and what a press does.</summary>
        private static void DrawSide()
        {
            var t = !onBar && row >= 0 && row < focus.Count ? things[focus[row]] : null;
            const float x = RightX, w = RightW, low = Low, left_ = x + 26f, iw = w - 52f;
            float y = tabsLow;
            Board.Box(x, y, w, low - y, 20f, Deep);
            bool own = t != null && (t.Tip != null || t.State != S.None || t.Pic > P.I_LAST);      // it explains itself, or the page is explained
            int pic = own ? t.Pic : aboutPic;
            string title = own ? t.Title ?? t.Name : aboutTitle, text = own ? t.Tip : aboutText;
            bool icon = Icon(pic), wide = Map(pic);
            y += 14f;
            if (own && pic < 0 && t.Tint != 0 && t.Kind == K.Tile) { Board.Box(x + 14f, y, w - 28f, 160f, 14f, t.Tint); y += 160f; }
            if (pic >= 0 && !icon)
            {
                float ph = wide ? (w - 28f) * 9f / 16f : Cape(pic) ? 360f : low - y > 800f ? 320f : 290f;
                if (!wide) ph = Mathf.Max(150f, Mathf.Min(ph, low - (t != null && !t.Rests ? 76f : 14f) - y - 92f - Board.Words(0f, 0f, iw, 28f, 37f, Board.Text_, 0, text, false)));      // a long text gets the room of the picture
                if (wide) Board.Fill(pic, x + 14f, y, w - 28f, ph);
                else
                {
                    Board.Box(x + 14f, y, w - 28f, ph, 14f, 0x3A564AFF);
                    Board.Glow(x + w / 2f - 270f, y + 6f, 540f, ph - 12f, 0x8FB39BA0);
                    if (Blade(pic)) Board.Turned(pic, x + w / 2f, y + ph / 2f, w * 0.78f, 18f);
                    else if (Handle(pic)) Board.Picture(pic, x + 14f, y + 40f, w - 28f, ph - 80f);
                    else Board.Picture(pic, x + 14f, y + 8f, w - 28f, ph - 8f);
                }
                y += ph;
            }
            Board.Plain = true;
            float left = left_;
            if (icon) { Board.Picture(pic, left, y + 22f, 50f, 50f, own && t.Tint != 0 ? t.Tint : Brass); left += 66f; }
            Board.Text(left, y + 64f, Board.Fit(title, 58f, Board.Head, x + w - 26f - left), Board.Head, Paper, title);
            Board.Plain = false;
            y += 92f;
            if (own)
            {
                if (t.State == S.Price)
                {
                    float n = Board.Wide(N(t.Cost), 36f, Board.Bold);
                    int have = Progress.Get("coins");
                    Coins(left_ + n + 50f, y + 16f, 36f, t.Cost, Brass);
                    Board.Text(left_ + n + 68f, y + 28f, 27f, Board.Text_, have < t.Cost ? Red_ : Quiet, have < t.Cost ? N(t.Cost - have) + " more to go" : "you have " + N(have));
                    y += 50f;
                }
                else if ((t.State == S.On || t.State == S.Mine) && t.Value != " ") { Board.Text(left_, y + 26f, 30f, Board.Bold, t.State == S.On ? Green_ : Quiet, t.Value ?? (t.State == S.On ? "On" : "Yours")); y += 48f; }
                if (t.Part >= 0f) { Bar(left_, y + 4f, iw, 14f, t.Part, Card, t.Part >= 1f ? Green_ : Brass); y += 36f; }
            }
            if (page == 0 && !own) y = HomeSide(left_, y, iw);
            Board.Clip(tabsLow, low - (t != null && !t.Rests ? 76f : 14f));
            float room = low - (t != null && !t.Rests ? 76f : 14f) - y, letters = 28f;      // and if that is not enough, smaller letters
            while (letters > 23f && Board.Words(0f, 0f, iw, letters, letters * 37f / 28f, Board.Text_, 0, text, false) > room) letters -= 1f;
            Board.Words(left_, y, iw, letters, letters * 37f / 28f, Board.Text_, 0xD5DCCBFF, text);
            Board.Clip(tabsLow, low);
            if (t != null && !t.Rests)
            {
                string d = t.Does ?? (t.Again != null ? "Press twice" : t.Sw > 0 ? t.Sw == 2 ? "Press to switch it off" : "Press to switch it on" : t.State == S.Price ? "Press to buy it" : t.State == S.On ? "Press to take it off" : t.State == S.Mine ? "Press to use it" : "Press to do it");
                Board.Box(x + 14f, low - 66f, w - 28f, 52f, 12f, 0x1B2B24FF);
                Board.Picture(P.I_HAND, left_ - 2f, low - 55f, 28f, 30f, Brass);
                Board.Text(left_ + 40f, low - 31f, Board.Fit(d, 28f, Board.Text_, iw - 44f), Board.Text_, Paper, d);
            }
            Board.Clip();
        }

        private static int overGroup = -1, overTab = -1, overArrow;          // what the pointer is on, besides the things of the page
        private static bool overClose;
        private static int LevelFrom(int level) => 50 * (level - 1) * (level - 1);      // XP needed to be at a level
        private static void Draw()
        {
            int g = GroupOf(page);
            // what is on the page
            itemN = 0; focus.Clear();
            Tiles(1);
            plainPage = beside = false;
            aboutPic = -1; aboutTitle = aboutText = "";
            pages[page].Fill();
            if (row >= focus.Count) row = Mathf.Max(0, focus.Count - 1);
            if (sure >= focus.Count || sure != row) sure = -1;
            LayTabs();
            LayOut();
            KeepIn();

            Board.Start();
            Board.Shade(20f, 30f, Wide - 40f, High - 40f, 120f, 0x00000090);
            Board.Box(0f, 0f, Wide, High, 34f, 0x6B4F2CFF);                   // the strap around it
            Board.Box(5f, 5f, Wide - 10f, High - 10f, 30f, Deep);
            Board.Box(Side, Top, Wide - Side - 5f, High - Top - 5f, 28f, Cloth);
            Board.Box(Side, Top, 60f, 60f, 0f, Cloth);
            Board.Box(Wide - 65f, Top, 60f, 60f, 0f, Cloth);
            Board.Box(Side, High - 65f, 60f, 60f, 0f, Cloth);
            // the strip at the top: whose menu it is, your level, your coins
            Board.Picture(P.I_PAW, 30f, 28f, 56f, 56f, Brass);
            float x = Board.Text(104f, 77f, 56f, Board.Head, Paper, "DoggoLeveling") + 14f;
            Board.Text(x, 77f, 26f, Board.Text_, Quiet, ModInfo.Version);
            int l = Progress.Level, from = LevelFrom(l), to = LevelFrom(l + 1), xp = Progress.Get("xp"), stars = Extra.Prestige;
            x = 640f;
            float e = Board.Text(x, 58f, 34f, Board.Bold, Paper, "Level " + l) + 14f;
            Board.Text(e, 58f, 28f, Board.Text_, Quiet, OwnMenu.Title());
            for (int i = 0; i < stars && i < 10; i++) Board.Picture(P.I_STAR, x + 420f - i * 26f, 33f, 22f, 22f, Purple);
            Bar(x, 76f, 440f, 14f, (xp - from) / (float)(to - from), 0x2A3E35FF, Blue_);
            Board.Text(x + 456f, 91f, 25f, Board.Text_, Quiet, N(xp - from) + " of " + N(to - from) + " XP");
            Coins(Wide - 142f, 59f, 42f, Progress.Get("coins"), Brass);
            Board.Box(Wide - 104f, 23f, 74f, 72f, 16f, overClose ? Sheet : 0x2A3E35FFu);
            Board.Picture(P.I_CLOSE, Wide - 84f, 42f, 34f, 34f, overClose ? Ink : Paper);
            // the groups
            for (int i = 0; i < groups.Length; i++)
            {
                float y = Top + 16f + i * 106f;
                bool here = i == g, lit = overGroup == i || onBar && here;
                if (lit) Board.Box(16f, y, Side - 32f, 94f, 16f, Sheet); else if (here) { Board.Box(16f, y, Side - 16f + 20f, 94f, 16f, Cloth); Board.Box(16f, y + 14f, 7f, 66f, 3f, Brass); }
                Board.Picture(groups[i].Pic, 44f, y + 25f, 44f, 44f, lit ? Ink : here ? Brass : 0x8FA294FFu);
                Board.Text(108f, y + 59f, 36f, here ? Board.Bold : Board.Text_, lit ? Ink : here ? Paper : 0xC2CDBFFFu, groups[i].Name);
                if (groups[i].Pic == P.I_SETTINGS && Updater.Asks) Board.Box(82f, y + 16f, 20f, 20f, 10f, Red_);
            }
            Board.Middle(Side / 2f, High - 34f, 25f, Board.Text_, 0x8FA294FF, PhotonNetwork.InRoom ? PhotonNetwork.IsMasterClient ? "You are the host" : "In a server" : "Playing alone");
            // the pages of the group
            for (int i = 0; i < tabs.Count; i++)
            {
                var b = tabs[i];
                bool here = b.Page == page, lit = overTab == i;
                if (lit) Board.Box(b.X, b.Y, b.W, b.H, 12f, Sheet); else if (here) Board.Box(b.X, b.Y, b.W, b.H, 12f, 0x31493EFF);
                Board.Middle(b.X + b.W / 2f, b.Y + 39f, 31f, here ? Board.Bold : Board.Text_, lit ? Ink : here ? Paper : Quiet, pages[b.Page].Name);
                if (here && !lit) Board.Box(b.X + 20f, b.Y + 50f, b.W - 40f, 4f, 2f, Brass);
            }
            // the page
            Board.Clip(tabsLow, Low);
            for (int i = 0; i < itemN; i++) if (!things[i].Right) DrawItem(i, tabsLow - scroll);
            Board.Clip();
            if (allHigh > SeeHigh + 1f)                                       // more than fits: how far down you are, and two arrows
            {
                float bx = plainPage ? RightX + RightW + 4f : ListX + ListWide + 11f, by = tabsLow + 40f, bh = SeeHigh - 80f, k = SeeHigh / allHigh;
                Board.Box(bx, by, 9f, bh, 4f, Deep);
                Board.Box(bx, by + bh * scroll / allHigh, 9f, bh * k, 4f, 0x6F877AFF);
                Board.Picture(P.I_UP, bx - 9f, tabsLow + 4f, 27f, 27f, overArrow == 1 ? Sheet : scroll > 1f ? Brass : 0x4A5F54FFu);
                Board.Picture(P.I_DOWN, bx - 9f, Low - 31f, 27f, 27f, overArrow == 2 ? Sheet : scroll < allHigh - SeeHigh - 1f ? Brass : 0x4A5F54FFu);
            }
            if (beside) DrawRight(); else if (!plainPage) DrawSide();
            // the line at the bottom: a message, or what the buttons do
            float fy = High - 30f;
            if (Time.unscaledTime < noteUntil) { Board.Picture(P.I_BELL, ListX, fy - 27f, 32f, 32f, Brass); Board.Text(ListX + 46f, fy, Board.Fit(note, 32f, Board.Bold, Wide - ListX - 80f), Board.Bold, Brass, note); }
            else
            {
                float hx = ListX;
                foreach (var k in !Headset ? keys : Drift ? hintsNoSticks : hints)
                {
                    if (k[0] == "Y" && Way == 2) continue;
                    hx = Board.Text(hx, fy, 26f, Board.Bold, 0xC9D2C4FF, k[0] ?? (Way == 2 ? "Hold Y" : Way == 3 ? "Both sticks in" : "Hold X")) + 9f;
                    hx = Board.Text(hx, fy, 26f, Board.Text_, 0x8FA294FF, k[1]) + 30f;
                }
            }
            board.Show("DoggoLeveling_Menu", Wide, High, 500);
        }
        private static readonly string[][] hints = { new[] { "Trigger", "press" }, new[] { "Left stick", "move, turn pages" }, new[] { "X", "press" }, new[] { "Right stick", "scroll" }, new[] { "Y", "the groups on the left" }, new[] { null, "close" } },
            hintsNoSticks = { new[] { "Point and pull the trigger", "press" }, new[] { "Hold it on an arrow", "scroll" }, new[] { "X", "press" }, new[] { "Y", "next page" }, new[] { null, "close" } },
            keys = { new[] { "Mouse", "point and click" }, new[] { "Arrow keys", "move, turn pages" }, new[] { "Enter", "press" }, new[] { "Mouse wheel", "scroll" }, new[] { "Tab", "the groups on the left" }, new[] { "Esc", "close" } };

        // ---- moving around ----

        /// <summary>A headset is in use. Without one you look at a screen, and the mouse points.</summary>
        private static bool Headset { get { try { return UnityEngine.XR.XRSettings.enabled && UnityEngine.XR.XRDevice.isPresent; } catch (Exception) { return true; } } }
        private static bool Down(But b) => OVRInput.Get(b);

        private static void Press()
        {
            if (onBar || row < 0 || row >= focus.Count) return;      // nothing to press there
            var t = things[focus[row]];
            var what = t.Press;
            if (t.Again != null && sure != row) { sure = row; nextDraw = 0f; return; }
            sure = -1;
            nextDraw = 0f;
            what?.Invoke();
        }

        /// <summary>Pushing the stick counts once, and again and again while you keep it there.</summary>
        private static int Pushed(int i, bool down, float now)
        {
            if (!down) { heldSince[i] = 0f; return 0; }
            if (heldSince[i] == 0f) { heldSince[i] = now + 0.35f; return 1; }
            if (now < heldSince[i]) return 0;
            heldSince[i] = now + 0.09f;
            return 1;
        }

        /// <summary>Up and down go to the next line, to what is closest there. Left and right go to the neighbour; false = there is none.</summary>
        private static bool StepLine(int way_)
        {
            if (focus.Count == 0) return false;
            var me = things[focus[row]];
            if (!me.Right) listRow = row;
            int want = me.Line + way_, best = -1;
            float mid = me.X + me.W / 2f, far = float.MaxValue;
            if (want < 0) return false;
            for (int i = 0; i < focus.Count; i++) { var t = things[focus[i]]; float d = Mathf.Abs(t.X + t.W / 2f - mid); if (t.Line == want && d < far) { far = d; best = i; } }
            if (best < 0 && me.Right) return true;                            // the right side ends here
            row = best >= 0 ? best : way_ > 0 ? 0 : focus.Count - 1;          // down from the last line: the first
            return true;
        }
        private static bool StepSide(int way_)
        {
            int to = row + way_;
            if (beside && focus.Count > 0)                                    // from the list to the right side and back
            {
                bool there = things[focus[row]].Right;
                int first = focus.FindIndex(i => things[i].Right);
                bool same = to >= 0 && to < focus.Count && things[focus[to]].Line == things[focus[row]].Line;
                if (!same && !there && way_ > 0 && first >= 0) { listRow = row; row = first; return true; }
                if (!same && there && way_ < 0) { row = Mathf.Clamp(listRow, 0, Mathf.Max(0, first - 1)); return true; }
            }
            if (focus.Count == 0 || to < 0 || to >= focus.Count || things[focus[to]].Line != things[focus[row]].Line) return false;
            row = to;
            return true;
        }
        private static void TurnTo(int p) { lastRow[page] = row; page = p; row = lastRow[page]; scroll = scrollTo = 0f; sure = -1; nextDraw = -1f; }

        // ---- the pointer ----

        private static GameObject beam;
        private static Mesh beamMesh;
        private static int hand = 1;
        private static readonly bool[] wasPull = new bool[2];
        private static bool pointing, aimPull;                    // aimPull: the trigger of the hand that points is pulled, or the button of the mouse
        private static void PointerAway()
        {
            if (beam != null) Object.Destroy(beam);
            beam = null;
            cursor.Gone();
            pointing = false;
            if (overGroup >= 0 || overTab >= 0 || overClose || overArrow != 0) nextDraw = 0f;
            overGroup = overTab = -1; overClose = false; overArrow = 0;
        }

        /// <summary>The hand points at one of our boards: the trigger is for that.</summary>
        internal static bool Points => pointing && Time.frameCount - pointedIn <= 3;      // only while it really does: a board that went away with its level must not keep the grips and triggers
        private static int pointedIn;
        private static bool wasMenus;
        /// <summary>The trigger was pulled for one of our boards: no hook and no flare flies until it is let go.</summary>
        internal static bool Pulled()
        {
            bool pull = Down(But.PrimaryIndexTrigger) || Down(But.SecondaryIndexTrigger);
            if (!pull) wasMenus = false; else if (Points && !StaticVariables.leftHooked && !StaticVariables.rightHooked) wasMenus = true;
            return wasMenus;
        }

        private static void MakeBeam()
        {
            var mat = Board.Paint(false);
            if (mat == null) return;
            if (beamMesh == null)
            {
                const float r = 0.0014f;
                var uv = Board.White;
                var c = new Color32(0xE3, 0xB4, 0x50, 0xFF);
                beamMesh = new Mesh { name = "DoggoLeveling_Pointer", hideFlags = HideFlags.HideAndDontSave };
                beamMesh.vertices = new[] { new Vector3(-r, 0f, 0f), new Vector3(r, 0f, 0f), new Vector3(r, 0f, 1f), new Vector3(-r, 0f, 1f), new Vector3(0f, -r, 0f), new Vector3(0f, r, 0f), new Vector3(0f, r, 1f), new Vector3(0f, -r, 1f) };
                beamMesh.uv = new[] { uv, uv, uv, uv, uv, uv, uv, uv };
                beamMesh.colors32 = new[] { c, c, c, c, c, c, c, c };
                beamMesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
            }
            beam = new GameObject("DoggoLeveling_Pointer");
            beam.AddComponent<MeshFilter>().sharedMesh = beamMesh;
            var show = beam.AddComponent<MeshRenderer>();
            show.sharedMaterial = mat; show.sortingOrder = 515; show.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; show.receiveShadows = false;
        }

        /// <summary>A beam from your hand to a board, and a dot where it meets it. x, y: there, in millimetres. False = the hand points somewhere else.</summary>
        internal static bool Aim(Board to, float size, out float x, out float y, out bool click)
        {
            x = y = 0f;
            click = false;
            bool vr = Headset;
            for (int i = 0; i < 2; i++)                           // the other hand: first it takes the beam
            {
                bool pull = Down(i == 0 ? But.PrimaryIndexTrigger : But.SecondaryIndexTrigger);
                if (pull && !wasPull[i]) { click = hand == i; hand = i; }
                wasPull[i] = pull;
            }
            aimPull = wasPull[hand];
            if (!to.There) { PointerAway(); return false; }
            Vector3 at, dir;
            Quaternion turn;
            if (vr)
            {
                var pm = PlayerManager.instance;
                var h = pm == null ? null : hand == 0 ? pm.leftHandAnchor : pm.rightHandAnchor;
                if (h == null) { PointerAway(); return false; }
                at = h.position; turn = h.rotation; dir = turn * Vector3.forward;
            }
            else
            {
                var cam = Camera.main;
                if (cam == null) { PointerAway(); return false; }
                var ray = cam.ScreenPointToRay(Input.mousePosition);
                at = ray.origin; dir = ray.direction; turn = Quaternion.LookRotation(dir);
                click |= Input.GetMouseButtonDown(0);
                aimPull |= Input.GetMouseButton(0);
            }
            var tr = to.Go.transform;
            var back = Quaternion.Inverse(tr.rotation);
            Vector3 o = back * (at - tr.position), d = back * dir;
            float t = d.z > 0.05f ? -o.z / d.z : -1f;
            x = (o.x + d.x * t) / size * 1000f + to.W / 2f;
            y = to.H / 2f - (o.y + d.y * t) / size * 1000f;
            if (t < 0f || t > 6f || x < -20f || y < -20f || x > to.W + 20f || y > to.H + 20f) { PointerAway(); return false; }
            pointing = true; pointedIn = Time.frameCount; aimedAt = to; aimedSize = size;
            if (vr)
            {
                if (beam == null) MakeBeam();
                if (beam != null) { beam.transform.position = at; beam.transform.rotation = turn; beam.transform.localScale = new Vector3(1f, 1f, t); }
            }
            if (!cursor.There)
            {
                Board.Start();
                Board.Box(0f, 0f, 26f, 26f, 13f, 0x1A241FFF);
                Board.Box(4f, 4f, 18f, 18f, 9f, Brass);
                cursor.Show("DoggoLeveling_Pointer", 26f, 26f, 520);
            }
            if (cursor.There) { var c = cursor.Go.transform; c.position = at + dir * (t - 0.004f); c.rotation = tr.rotation; c.localScale = Vector3.one * size; }
            return true;
        }

        private static Board aimedAt; private static float aimedSize; private static int aimedFrame;
        /// <summary>Just before the picture the game puts the hands where they really are. The beam and its dot go along once more then, or they would lag behind while you move.</summary>
        internal static void LastMoment(Camera c)
        {
            if (!pointing || aimedAt == null || !aimedAt.There || !Headset || aimedFrame == Time.frameCount) return;
            aimedFrame = Time.frameCount;
            try
            {
                var pm = PlayerManager.instance;
                var h = pm == null ? null : hand == 0 ? pm.leftHandAnchor : pm.rightHandAnchor;
                if (h == null) return;
                var tr = aimedAt.Go.transform;
                var back = Quaternion.Inverse(tr.rotation);
                Vector3 at = h.position, dir = h.forward, o = back * (at - tr.position), d = back * dir;
                float t = d.z > 0.05f ? -o.z / d.z : -1f;
                if (t < 0f || t > 6f) return;
                if (beam != null) { beam.transform.position = at; beam.transform.rotation = h.rotation; beam.transform.localScale = new Vector3(1f, 1f, t); }
                if (cursor.There) { var p = cursor.Go.transform; p.position = at + dir * (t - 0.004f); p.rotation = tr.rotation; }
            }
            catch (Exception e) { Safe.WarnOnce("pointer", "the pointer: " + e); }
        }

        private static bool Inside(float x, float y, float bx, float by, float w, float h) => x >= bx && x < bx + w && y >= by && y < by + h;
        private static float lastX, lastY, rollFrom;
        private static bool byKeys;                          // the last thing you moved with was the keyboard, not the pointer
        /// <summary>What the beam is on lights up, and the trigger presses it. An arrow scrolls on as long as the trigger is held. Without the sticks X does the same as the trigger: tap goes off when it was for something besides the page.</summary>
        private static void Pointer(float now, float dt, ref bool tap)
        {
            if (!Aim(board, scale, out float x, out float y, out bool click)) return;
            bool moved = click || Mathf.Abs(x - lastX) + Mathf.Abs(y - lastY) > 12f, oc = Inside(x, y, Wide - 112f, 14f, 100f, 92f);      // the hand rests: then the stick decides
            if (moved) { lastX = x; lastY = y; byKeys = false; } else moved = Drift && !byKeys;
            int og = -1, ot = -1, oa = 0;
            if (x < Side && y > Top + 10f) { int i = (int)((y - Top - 16f) / 106f); if (i >= 0 && i < groups.Length) og = i; }
            for (int i = 0; i < tabs.Count; i++) if (Inside(x, y, tabs[i].X - 4f, tabs[i].Y - 3f, tabs[i].W + 8f, tabs[i].H + 6f)) ot = i;
            if (allHigh > SeeHigh + 1f) { float bx = plainPage ? RightX + RightW + 4f : ListX + ListWide + 11f; if (x > bx - 22f && x < bx + 34f) oa = Inside(x, y, bx - 22f, tabsLow - 10f, 56f, 90f) ? 1 : Inside(x, y, bx - 22f, Low - 80f, 56f, 96f) ? 2 : 0; }
            if (og != overGroup || ot != overTab || oc != overClose || oa != overArrow) { if (nextDraw > 0f) nextDraw = 0f; overGroup = og; overTab = ot; overClose = oc; overArrow = oa; }
            if (!aimPull || oa == 0) rollFrom = 0f; else if (rollFrom > 0f && now > rollFrom) { scrollTo += (oa == 1 ? -1f : 1f) * dt * 1900f; KeepIn(); }
            if (tap && Drift && !byKeys && (oc || og >= 0 || ot >= 0 || oa != 0)) { click = true; tap = false; }
            if (click && (oc || og >= 0 || ot >= 0 || oa != 0))
            {
                Sfx.Me("beep", 0.2f);
                if (oc) { Close(); return; }
                if (oa != 0) { scrollTo += (oa == 1 ? -1f : 1f) * SeeHigh * 0.75f; KeepIn(); rollFrom = now + 0.4f; return; }
                onBar = false;
                TurnTo(og >= 0 ? GroupPage(og, page) : tabs[ot].Page);
                return;
            }
            if (!moved || oc || og >= 0 || ot >= 0 || oa != 0 || y < tabsLow || y > Low) return;
            for (int i = 0; i < focus.Count; i++)
            {
                var it = things[focus[i]];
                if (!Inside(x, it.Right ? y : y + scroll - tabsLow, ListX + it.X - 4f, it.Y - 4f, it.W + 8f, it.H + 8f)) continue;
                if (i != row || onBar) { row = i; onBar = false; nextDraw = 0f; }
                if (click) { Sfx.Me("beep", 0.2f); Press(); }
                return;
            }
        }

        // ---- every frame ----

        private static bool xWas, yWas, tabWas, pcWas, oursWas;
        private static float held, was;
        internal static void Tick()
        {
            if (on == null) return;
            float now = Time.unscaledTime, dt = now - was;
            was = now;
            int how = Way;
            bool x = Down(But.Three), tap = false, sticks = how != 1 && how != 2 && Down(But.PrimaryThumbstick) && Down(But.SecondaryThumbstick);
            bool want = sticks || (how == 2 ? Down(But.Four) : how != 3 && x);
            if (!want) { if (xWas && !x && held >= 0f && held < 1e17f) tap = true; held = 0f; }
            else if (held == 0f) held = now;
            else if (held > 0f && held < 1e17f && now - held >= 0.6f)
            {
                held = 1e18f;                                    // done with this press
                if (open) Close(); else if (Used) Open();
            }
            if ((how == 2 || how == 3) && xWas && !x) tap = true;
            xWas = x;
            if (Buttons.KeyOf(Key.Value, ref keyWas, ref key) != KeyCode.None && Used && Input.GetKeyDown(key) && !Safe.Typing()) { if (open) Close(); else Open(); }
            News.Tick(now, tap);
            Pulled();                                            // it has to see when the trigger is let go

            // the pages of this mod in the PC menu: with the switch on this menu comes instead, unless you asked for them
            bool pc = Menus.Pc, ours = pc && AoQMM.ModMenu.OpenMenuId == ModInfo.Guid;
            if (ours && !oursWas && !byHand && !open && Wanted && Board.Ready)
            {
                if (pcWas) Open();                               // you picked this mod in the list of mods
                else AoQMM.ModMenu.Open();                       // you only pressed Mods, and the Mod Manager went back to where you were: then to its list of mods
            }
            if (!pc) byHand = false;
            pcWas = pc; oursWas = ours;

            if (!open) return;
            if (!board.There || GameMenu) { Close(); return; }   // another level was loaded, or the menu of the game was opened
            bool typing = Safe.Typing();
            bool K_(KeyCode k) => !typing && Input.GetKey(k);
            if (!typing && Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }

            bool sticks_ = !Drift;                               // keys always work
            NoTurning(!sticks_);
            RunOut();
            int go = Pushed(1, sticks_ && Down(But.PrimaryThumbstickRight) || K_(KeyCode.RightArrow), now) - Pushed(0, sticks_ && Down(But.PrimaryThumbstickLeft) || K_(KeyCode.LeftArrow), now),
                step = Pushed(3, sticks_ && Down(But.PrimaryThumbstickDown) || K_(KeyCode.DownArrow), now) - Pushed(2, sticks_ && Down(But.PrimaryThumbstickUp) || K_(KeyCode.UpArrow), now),
                roll = Pushed(5, sticks_ && Down(But.SecondaryThumbstickDown) || K_(KeyCode.PageDown), now) - Pushed(4, sticks_ && Down(But.SecondaryThumbstickUp) || K_(KeyCode.PageUp), now);
            bool b4 = how != 2 && Down(But.Four), turn = !sticks_ && b4 && !yWas, tab = K_(KeyCode.Tab), top = sticks_ && b4 && !yWas || tab && !tabWas;
            yWas = b4; tabWas = tab;
            if (!typing && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) tap = true;
            if (go != 0 || step != 0 || top || turn) { byKeys = !turn; sure = -1; nextDraw = nextDraw < 0f ? -1f : 0f; Sfx.Me("pop", 0.12f); }
            if (turn) { onBar = false; TurnTo((page + 1) % pages.Length); }      // Y without the sticks: the next page
            else if (top) onBar = !onBar;                        // Y: to the groups and back
            else if (onBar)                                      // there up and down go to the next group, left and right back to the page
            {
                if (step != 0) TurnTo(GroupPage((GroupOf(page) + step + groups.Length) % groups.Length, page));
                else if (go != 0) onBar = false;
            }
            else if (step != 0) { if (!StepLine(step) && step < 0) onBar = true; ShowRow(); }
            else if (go != 0 && !StepSide(go)) TurnTo((page + go + pages.Length) % pages.Length);
            if (roll != 0) { scrollTo += roll * 230f; KeepIn(); }
            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (wheel != 0f) { scrollTo -= wheel * 900f; KeepIn(); }
            if (nextDraw < 0f) { Draw(); nextDraw = now + 0.5f; if (row > 0) ShowRow(); scroll = scrollTo; }      // another page: at once, so that the pointer knows where things are
            Pointer(now, dt, ref tap);
            if (!open) return;
            if (tap && !onBar) { Sfx.Me("beep", 0.2f); Press(); if (!open) return; }
            lastIn[GroupOf(page)] = page;
            if (page != ChatAt) lastRow[page] = row;
            if (Mathf.Abs(scrollTo - scroll) > 0.5f) { scroll += (scrollTo - scroll) * (1f - Mathf.Exp(-dt * 16f)); if (Mathf.Abs(scrollTo - scroll) < 1f) scroll = scrollTo; nextDraw = nextDraw < 0f ? -1f : 0f; }
            if (now < nextDraw) return;
            Draw();
            nextDraw = now + 0.5f;
        }
    }
}
