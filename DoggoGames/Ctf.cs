// Capture the flag, in its own arena (art/flags.txt).
//   Your half is safe. In the other half everyone of the other team can knock you out by touching you, or with paint if that is on.
//   Whoever is knocked out drops the flag where they were and starts again at their own base.
//   A dropped flag goes back when someone of its team touches it, or by itself after 20 seconds.
//   To score, carry their flag to your base while your own flag is there.
// The host decides all of it. Everyone with DoggoLeveling 1.26 sees the flags on the carriers' backs, hears what happens and sees the score.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Ctf
    {
        private const float Touch = 1.8f, Take = 2.2f, Home = 2.6f, Back = 20f, Safe = 4.5f;
        private const int Count = 0, Go = 1, Taken = 2, Dropped = 3, Returned = 4, Scored = 5, Out = 6, Need = 7, Over = 8, Left = 9;
        internal static ConfigEntry<int> Points;
        internal static ConfigEntry<bool> Guns;

        // What the host decides.
        private static readonly Dictionary<int, int> team = new Dictionary<int, int>();
        private static readonly Dictionary<int, float> safe = new Dictionary<int, float>();
        private static readonly Dictionary<int, int[]> did = new Dictionary<int, int[]>();       // flags home, knocked out, flags saved
        private static readonly float[] dropped = new float[2];
        private static float starts, ends, nextLook, nextSend, nextSure, nextNeed;
        private static int counted, warned;
        private static bool extra;

        // What everyone knows.
        private static bool on;
        private static float heard, left;
        private static readonly int[] carrier = { -1, -1 }, score = new int[2];
        private static readonly bool[] home = { true, true };
        private static readonly Vector3[] flag = new Vector3[2];                                 // in the arena's own space
        private static readonly GameObject[] poles = new GameObject[2], beams = new GameObject[2];
        private static readonly Transform[][] cloth = new Transform[2][];
        private static int mySide = -1;

        internal static void Init()
        {
            var c = Plugin.Cfg;
            Points = c.Bind("Games", "FlagsToWin", 3, new ConfigDescription("Capture the flag: flags a team needs to win.", new AcceptableValueRange<int>(1, 10)));
            Guns = c.Bind("Games", "FlagsWithPaintGuns", false, "Capture the flag: everyone also has a paint gun. A hit knocks the other player out.");
        }

        private static string Team(int f) => f == 0 ? "Red" : "Blue";
        private static Vector3 Stand(int f) => Gym.Base(f) - Gym.Place;
        internal static bool Here => Gym.Here && Gym.Kind == "flags";
        internal static bool On => on && Here;
        /// <summary>Everyone runs faster in here, whoever carries a flag a little less.</summary>
        internal static float Run => !On || !Gym.Inside ? 1f : carrier[0] == Me || carrier[1] == Me ? 1.15f : 1.35f;
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : -5;

        internal static void Clear()                     // a new level: the objects are gone
        {
            Forget();
            for (int i = 0; i < 2; i++) { poles[i] = beams[i] = null; cloth[i] = null; }
        }

        private static void Forget()
        {
            on = false;
            mySide = -1;
            team.Clear(); safe.Clear(); did.Clear();
            carrier[0] = carrier[1] = -1;
            home[0] = home[1] = true;
            score[0] = score[1] = 0;
        }

        // ---- the host ----

        internal static void Begin(Dictionary<int, int> teams, float minutes)
        {
            Forget();
            foreach (var kv in teams) team[kv.Key] = kv.Value;
            on = true;
            starts = Time.time + 7f;
            ends = starts + minutes * 60f;
            counted = 4;
            warned = 3;
            extra = false;
            for (int f = 0; f < 2; f++) flag[f] = Stand(f);
            team.TryGetValue(Me, out mySide);
            Gym.Score(0, 0);
            Tell(true);
        }

        /// <summary>Host: somebody comes into the game that is on, or changes sides. Whoever does so drops nothing: the flag goes home.</summary>
        internal static void Join(int actor, int side)
        {
            if (!on) return;
            for (int f = 0; f < 2; f++) if (carrier[f] == actor) { carrier[f] = -1; home[f] = true; flag[f] = Stand(f); }
            team[actor] = side;
            if (actor == Me) mySide = side;
            Tell(true);
        }

        internal static void End()
        {
            if (!on) return;
            Forget();
            Link.SendOwn("ctfend");
        }

        internal static string Status() => $"Red {score[0]} - Blue {score[1]}";

        /// <summary>Somebody who left, or a whole team that is gone: the game can't go on.</summary>
        internal static bool Enough()
        {
            bool red = false, blue = false;
            foreach (var kv in team) if (PhotonNetwork.CurrentRoom.GetPlayer(kv.Key) != null) { if (kv.Value == 0) red = true; else blue = true; }
            return red && blue;
        }

        private static void Lead()
        {
            if (Time.time > nextSend) Tell(false);
            if (Time.time < starts)
            {
                int n = Mathf.CeilToInt(starts - Time.time);
                if (n < counted && n <= 3) { counted = n; Event(Count, n, 0); }
                return;
            }
            if (counted > 0) { counted = 0; Event(Go, 0, 0); }
            if (Time.time < nextLook) return;
            nextLook = Time.time + 0.1f;

            var at = new Dictionary<int, Vector3>();
            foreach (var kv in Games.Places()) if (team.ContainsKey(kv.Key) && Gym.Contains(kv.Value)) at[kv.Key] = kv.Value - Gym.Place;
            float rest = ends - Time.time;
            int mark = rest < 10f ? 0 : rest < 30f ? 1 : rest < 60f ? 2 : 3;
            if (mark < warned && !extra) { warned = mark; Event(Left, mark == 0 ? 10 : mark == 1 ? 30 : 60, 0); }
            if (rest <= 0f)
            {
                if (score[0] != score[1] || extra && rest < -120f) { Finish(score[0] == score[1] ? -1 : score[0] > score[1] ? 0 : 1); return; }
                if (!extra) { extra = true; Link.Announce("It's a draw! The next flag wins"); }
            }

            // Knocked out by a touch: only in the other team's half. Red's half is where x is more than 0.
            foreach (var a in at)
            {
                int side = team[a.Key];
                if (side == 0 ? a.Value.x > 0f : a.Value.x < 0f) continue;
                foreach (var b in at)
                    if (team[b.Key] != side && Near(a.Value, b.Value, Touch) && !Safely(b.Key)) { Knock(a.Key, b.Key, true); break; }
            }
            for (int f = 0; f < 2; f++)
            {
                if (carrier[f] >= 0)
                {
                    if (!at.TryGetValue(carrier[f], out var p)) { if (PhotonNetwork.CurrentRoom.GetPlayer(carrier[f]) == null || !Lost(f)) Drop(f, flag[f]); continue; }
                    lost[f] = 0f;
                    flag[f] = p;
                    if (!Near(p, Stand(1 - f), Home)) continue;
                    if (!home[1 - f]) { if (Time.time > nextNeed) { nextNeed = Time.time + 5f; Event(Need, carrier[f], 1 - f); } continue; }
                    int who = carrier[f];
                    Note(who, 0);
                    carrier[f] = -1;
                    home[f] = true;
                    flag[f] = Stand(f);
                    score[1 - f]++;
                    Gym.Score(score[0], score[1]);
                    Event(Scored, who, f);
                    if (score[1 - f] >= Points.Value || extra) { Finish(1 - f); return; }
                    continue;
                }
                if (!home[f] && Time.time - dropped[f] > Back) { Bring(f, -1); continue; }
                foreach (var kv in at)
                {
                    if (!Near(kv.Value, flag[f], Take) || Safely(kv.Key)) continue;
                    if (team[kv.Key] == f) { if (home[f]) continue; Bring(f, kv.Key); break; }
                    if (carrier[1 - f] == kv.Key) continue;
                    carrier[f] = kv.Key;
                    home[f] = false;
                    lost[f] = 0f;
                    Event(Taken, kv.Key, f);
                    break;
                }
            }
        }

        private static readonly float[] lost = new float[2];

        /// <summary>The carrier can't be seen for a moment, for example on the way back in. True = wait a little.</summary>
        private static bool Lost(int f)
        {
            if (lost[f] == 0f) lost[f] = Time.time;
            return Time.time - lost[f] < 1.5f;
        }

        private static bool Safely(int actor) => safe.TryGetValue(actor, out float until) && Time.time < until;

        private static bool Near(Vector3 a, Vector3 b, float reach)
        {
            float up = Mathf.Abs(a.y - b.y);
            a.y = b.y = 0f;
            return up < 2.6f && (a - b).sqrMagnitude < reach * reach;
        }

        private static void Note(int actor, int what) { if (!did.TryGetValue(actor, out var n)) did[actor] = n = new int[3]; n[what]++; }

        private static void Bring(int f, int by)
        {
            home[f] = true;
            carrier[f] = -1;
            flag[f] = Stand(f);
            if (by >= 0) Note(by, 2);
            Event(Returned, by, f);
        }

        private static void Drop(int f, Vector3 where)
        {
            int who = carrier[f];
            carrier[f] = -1;
            dropped[f] = Time.time;
            lost[f] = 0f;
            // On the floor, and never outside the fence.
            where.x = Mathf.Clamp(where.x, -36.5f, 36.5f);
            where.z = Mathf.Clamp(where.z, -22.5f, 22.5f);
            float floor = 0f;
            foreach (var h in Physics.RaycastAll(Gym.Place + where + Vector3.up * 0.3f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore)) if (Gym.Part(h.collider)) floor = Mathf.Max(floor, h.point.y - Gym.Place.y);
            where.y = floor;
            flag[f] = where;
            Event(Dropped, who, f);
        }

        /// <summary>Somebody is knocked out, by a touch or by paint.</summary>
        internal static void Knock(int who, int by, bool tell)
        {
            if (!Games.Host || !on || Time.time < starts || !team.TryGetValue(who, out int a) || !team.TryGetValue(by, out int b) || a == b || Safely(who)) return;
            safe[who] = Time.time + Safe;
            Note(by, 1);
            for (int f = 0; f < 2; f++) if (carrier[f] == who) Drop(f, flag[f]);
            Event(Out, who, by);
            if (!tell) return;                           // with paint their own game knew it first
            if (who == Me) Paintball.Down(by, false); else Link.SendOwnTo(who, "ctfout", by);
        }

        private static void Finish(int won)
        {
            string best = "";
            var l = did.OrderByDescending(x => x.Value[0] * 5 + x.Value[1] * 2 + x.Value[2] * 2).FirstOrDefault();
            if (l.Value != null) best = $". Best player: {Games.Name(l.Key)} ({l.Value[0]} flags, {l.Value[1]} knockouts)";
            Event(Over, won, 0);
            Games.FlagsOver(won, (won < 0 ? "A draw" : Team(won) + " wins") + best);
        }

        private static void Tell(bool sure)
        {
            if (Time.time > nextSure) { nextSure = Time.time + 2f; sure = true; }
            nextSend = Time.time + 0.2f;
            heard = Time.time;
            left = ends - Mathf.Max(Time.time, starts);
            var data = new object[] { "ctf", new[] { carrier[0], carrier[1], home[0] ? 1 : 0, home[1] ? 1 : 0, score[0], score[1], Mathf.RoundToInt(left) }, flag[0], flag[1],
                sure ? team.Keys.ToArray() : null, sure ? team.Values.ToArray() : null };
            if (sure) Link.SendOwn(data); else Link.SendFast(data);
        }

        private static void Event(int what, int a, int b)
        {
            Tell(true);
            Link.SendOwn("ctfev", what, a, b);
            Say(what, a, b);
        }

        // ---- what everyone hears and sees ----

        private static void Say(int what, int a, int b)
        {
            if (!Gym.Inside && what != Over) return;
            string who = a >= 0 ? a == Me ? "You" : Games.Name(a) : "", flagName = Team(b).ToLowerInvariant();
            switch (what)
            {
                case Count: Sfx.Me("beep"); Plugin.Show(a.ToString()); break;
                case Go: Sfx.Me("go"); Plugin.Show("Go! Get their flag"); break;
                case Taken: Sfx.Me("flagtake"); Plugin.Show($"{who} {(a == Me ? "have" : "has")} the {flagName} flag!" + (a == Me ? " Run home!" : "")); break;
                case Dropped: Sfx.Me("flagdrop"); Plugin.Show($"The {flagName} flag was dropped!"); break;
                case Returned: Sfx.Me("flaghome"); Plugin.Show($"The {flagName} flag is back" + (a >= 0 ? $", thanks to {(a == Me ? "you" : who)}" : "")); break;
                case Scored: Sfx.Me(b == mySide ? "lose" : "flagwin"); Plugin.Show($"{who} brought the {flagName} flag home! Red {score[0]} - Blue {score[1]}"); break;
                case Out: if (b == Me) { Sfx.Me("splat"); Plugin.Show($"You knocked out {who}!"); } break;
                case Need: if (a == Me) { Sfx.Me("beep"); Plugin.Show("Your own flag has to be home first!"); } break;
                case Over: if (a >= 0 && mySide >= 0) Sfx.Me(a == mySide ? "flagwin" : "lose"); break;
                case Left: Sfx.Me("beep"); Plugin.Show(a + " seconds left"); break;
            }
        }

        internal static void Tick()
        {
            if (Points == null) return;
            if (on && Games.Host) { if (Here) Lead(); }
            else if (on && Time.time - heard > 10f) Forget();                    // the host is gone
            if (!Here || !on) { Hide(); return; }
            for (int f = 0; f < 2; f++) Draw(f);
        }

        private static void Hide() { for (int i = 0; i < 2; i++) { if (poles[i] != null && poles[i].activeSelf) poles[i].SetActive(false); if (beams[i] != null && beams[i].activeSelf) beams[i].SetActive(false); } }

        private static void Draw(int f)
        {
            if (poles[f] == null) Build(f);
            if (poles[f] == null) return;
            if (!poles[f].activeSelf) poles[f].SetActive(true);
            Vector3 at = Gym.Place + flag[f];
            float lean = 0f, turn = Time.time * 20f, size = 1f;
            bool carried = carrier[f] >= 0;
            if (carried)                                 // on the back of whoever has it
            {
                size = 0.62f;
                lean = 12f;
                if (carrier[f] == Me)
                {
                    var eye = PlayerManager.instance != null && PlayerManager.instance.centerEyeAnchor != null ? PlayerManager.instance.centerEyeAnchor.transform : null;
                    if (eye != null) { Vector3 way = eye.forward; way.y = 0f; way = way.sqrMagnitude > 0.01f ? way.normalized : Vector3.forward; at = eye.position - way * 0.42f - Vector3.up * 1.25f; turn = Quaternion.LookRotation(way).eulerAngles.y; }
                }
                else if (Games.HeadOf(carrier[f], out var head)) { at = head - Vector3.up * 1.15f; turn = Time.time * 40f; }
            }
            else if (!home[f]) lean = 16f;
            var t = poles[f].transform;
            t.position = (t.position - at).sqrMagnitude > 60f ? at : Vector3.Lerp(t.position, at, 1f - Mathf.Exp(-18f * Time.deltaTime));
            t.rotation = Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(-lean, 0f, 0f);
            t.localScale = Vector3.one * size;
            for (int i = 0; i < cloth[f].Length; i++) cloth[f][i].localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 6f - i * 0.9f) * (6f + 5f * i), 0f);
            bool shine = !carried || carrier[f] != Me;   // a light in the sky, so you can find it
            if (beams[f].activeSelf != shine) beams[f].SetActive(shine);
            if (shine) beams[f].transform.position = new Vector3(t.position.x, Gym.Place.y + 7f, t.position.z);
        }

        private static void Build(int f)
        {
            if (Gym.Paint("E8EAF0") == null || Gym.Root == null) return;
            var g = poles[f] = new GameObject("DoggoLeveling_Flag");
            g.transform.SetParent(Gym.Root, true);
            Gym.Piece(g, new Vector3(0f, 1.35f, 0f), new Vector3(0.035f, 1.35f, 0.035f), "E8EAF0");
            Gym.Piece(g, new Vector3(0f, 2.76f, 0f), new Vector3(0.07f, 0.07f, 0.07f), "FFC83D");
            cloth[f] = new Transform[5];
            Transform last = g.transform;
            for (int i = 0; i < 5; i++)                  // five strips that hang on each other, so it waves
            {
                var s = new GameObject("cloth");
                s.transform.SetParent(last, false);
                s.transform.localPosition = i == 0 ? new Vector3(0.03f, 2.25f, 0f) : new Vector3(0.27f, 0f, 0f);
                Gym.Piece(s, new Vector3(0.14f, 0f, 0f), new Vector3(0.14f, 0.42f - 0.02f * i, 0.012f), f == 0 ? i % 2 == 0 ? "D63C3A" : "B92F2E" : i % 2 == 0 ? "306CD6" : "2659B5");
                cloth[f][i] = last = s.transform;
            }
            var b = beams[f] = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(b.GetComponent<Collider>());
            b.name = "DoggoLeveling_FlagLight";
            b.transform.SetParent(Gym.Root, true);
            b.transform.localScale = new Vector3(0.5f, 7f, 0.5f);
            b.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default")) { color = f == 0 ? new Color(1f, 0.25f, 0.22f, 0.22f) : new Color(0.25f, 0.5f, 1f, 0.22f), hideFlags = HideFlags.HideAndDontSave };
        }

        // ---- messages ----

        /// <summary>True if the message was one of these.</summary>
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            if (what == null || !what.StartsWith("ctf", StringComparison.Ordinal)) return false;
            if (!from.IsMasterClient || Games.Host) return true;
            switch (what)
            {
                case "ctf":
                    if (d.Length < 4 || !(d[1] is int[] n) || n.Length < 7 || !(d[2] is Vector3 red) || !(d[3] is Vector3 blue) || !(red.sqrMagnitude < 3600f) || !(blue.sqrMagnitude < 3600f)) return true;
                    bool fresh = !on;
                    on = true;
                    heard = Time.time;
                    carrier[0] = n[0]; carrier[1] = n[1];
                    home[0] = n[2] == 1; home[1] = n[3] == 1;
                    score[0] = n[4]; score[1] = n[5];
                    left = n[6];
                    flag[0] = red; flag[1] = blue;
                    if (d.Length > 5 && d[4] is int[] who && d[5] is int[] teams && who.Length == teams.Length && who.Length < 65)
                    {
                        team.Clear();
                        for (int i = 0; i < who.Length; i++) team[who[i]] = teams[i] == 0 ? 0 : 1;
                        mySide = team.TryGetValue(Me, out int side) ? side : -1;
                        if (fresh && mySide >= 0) Plugin.Show("You are on " + Team(mySide) + "! Bring their flag to your base");
                    }
                    return true;
                case "ctfev": if (on && d.Length > 3 && d[1] is int e && d[2] is int a && d[3] is int b) Say(e, a, b); return true;
                case "ctfout": if (on && d.Length > 1 && d[1] is int by) Paintball.Down(by, false); return true;
                case "ctfend": Forget(); return true;
            }
            return true;
        }

        internal static int Side(int actor) => team.TryGetValue(actor, out int t) ? t : -1;
    }
}
