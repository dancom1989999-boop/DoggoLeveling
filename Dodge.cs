// Dodgeball in the gym. Two teams, each on its own half. A ball thrown by the other team that hits you before it touches
// anything costs a life. Catch it out of the air and it costs the thrower one instead. The last team standing wins the round.
// Every player's own machine says when they were hit, so nobody is out for a ball that missed on their screen. The host
// keeps the lives and the rounds and tells the others.
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Dodge
    {
        private static readonly Dictionary<int, int> team = new Dictionary<int, int>(), lives = new Dictionary<int, int>();       // team 0 red, 1 blue
        private static readonly Dictionary<int, float> safe = new Dictionary<int, float>();
        private static bool on;
        private static float heard, starts, nextSend, mySafe;

        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        private static int Lives(int actor) => lives.TryGetValue(actor, out int n) ? n : 0;

        internal static bool On => on;
        internal static bool Live => on && Time.time > starts;
        /// <summary>I am in the game and not out.</summary>
        internal static bool Alive => on && Lives(Me) > 0;
        internal static bool Enemy(int actor) => on && team.TryGetValue(actor, out int t) && team.TryGetValue(Me, out int mine) && t != mine;

        internal static void Clear() { on = false; team.Clear(); lives.Clear(); safe.Clear(); }

        // ---- the host ----

        internal static void Begin(Dictionary<int, int> teams)
        {
            Clear();
            foreach (var kv in teams) team[kv.Key] = kv.Value;
            Round();
        }

        /// <summary>Everyone back in, on their own side, and the balls to the middle line.</summary>
        internal static void Round()
        {
            on = true;
            starts = Time.time + 6f;
            lives.Clear();
            foreach (int a in new List<int>(team.Keys)) if (PhotonNetwork.CurrentRoom.GetPlayer(a) == null) team.Remove(a);
            foreach (int a in team.Keys) lives[a] = Games.DodgeLives.Value;
            Tell();
            Gym.Spots(team);
            Gym.ResetBalls();
        }

        /// <summary>Host: in from the next round on.</summary>
        internal static void Join(int actor, int side) { if (!on) return; team[actor] = side; lives[actor] = 0; Tell(); }

        internal static void End()
        {
            if (!on) return;
            Clear();
            Tell();
        }

        /// <summary>Twice a second. The team that has won this round, or -1.</summary>
        internal static int Winner(Dictionary<int, Vector3> at)
        {
            if (Time.time > nextSend) Tell();
            if (Time.time < starts + 6f) return -1;      // time to arrive
            foreach (int a in new List<int>(team.Keys))
            {
                if (Lives(a) <= 0) continue;
                if (PhotonNetwork.CurrentRoom.GetPlayer(a) != null && at.TryGetValue(a, out var p) && Gym.Contains(p)) continue;
                lives[a] = 0;                            // left the server or the gym
                Tell();
            }
            int red = 0, blue = 0;
            foreach (var kv in team) if (Lives(kv.Key) > 0) { if (kv.Value == 0) red++; else blue++; }
            return red > 0 && blue > 0 ? -1 : red > 0 ? 0 : 1;
        }

        internal static string Left()
        {
            int red = 0, blue = 0;
            foreach (var kv in team) if (Lives(kv.Key) > 0) { if (kv.Value == 0) red++; else blue++; }
            return $"{red} red and {blue} blue still in";
        }

        private static void Lose(int who, int by, bool caught)
        {
            if (!Live || Lives(who) <= 0 || Lives(by) <= 0 || !team.TryGetValue(who, out int a) || !team.TryGetValue(by, out int b) || a == b) return;
            if (safe.TryGetValue(who, out float until) && Time.time < until) return;
            safe[who] = Time.time + 1.5f;
            int n = --lives[who];
            string w = Games.Name(who), o = Games.Name(by), rest = n > 0 ? $"{w} has {n} left" : w + " is out";
            Link.Announce(caught ? $"{o} caught it! {rest}" : $"{o} hit {w}! {rest}");
            Tell();
        }

        private static void Tell()
        {
            nextSend = Time.time + 2f;
            heard = Time.time;
            var who = new List<int>(team.Keys);
            Link.SendOwn("dodge", on, who.ToArray(), who.ConvertAll(a => team[a]).ToArray(), who.ConvertAll(Lives).ToArray(), Mathf.Max(0f, starts - Time.time));
            Outside();
        }

        // ---- everyone ----

        private static bool wasIn;

        private static void Outside()                    // a seat for me when I am out
        {
            bool now = Alive;
            if (wasIn && !now && on) { Gym.Seat(); Plugin.Show("You are out! Watch from the seats"); }
            wasIn = now;
        }

        /// <summary>A ball of the other team hit me.</summary>
        internal static void Hit(int thrower)
        {
            if (!Live || !Alive || Time.time < mySafe) return;
            mySafe = Time.time + 1.5f;
            if (Games.Host) Lose(Me, thrower, false); else Link.SendOwn("dodgehit", thrower);
        }

        /// <summary>I caught a ball of the other team.</summary>
        internal static void Caught(int thrower)
        {
            if (!Live || !Alive) return;
            mySafe = Time.time + 1f;
            if (Games.Host) Lose(thrower, Me, true); else Link.SendOwn("dodgecatch", thrower);
        }

        /// <summary>Everyone stays on their own half, and whoever is out stays with the seats.</summary>
        internal static void Keep(GameObject player, Vector3 place)
        {
            if (!on) return;
            if (!Games.Host && Time.time - heard > 8f) { Clear(); wasIn = false; return; }      // the host is gone
            if (!team.TryGetValue(Me, out int side)) return;
            var body = player.GetComponent<CharacterController>();
            if (body == null || !body.enabled) return;
            Vector3 at = player.transform.position - place, back = Vector3.zero;
            if (Alive) { if (side == 0 && at.x < 0.5f) back.x = 0.5f - at.x; else if (side == 1 && at.x > -0.5f) back.x = -0.5f - at.x; }
            else if (at.z > -12.5f) back.z = -12.5f - at.z;
            if (back != Vector3.zero) body.Move(Vector3.ClampMagnitude(back, 0.5f));
        }

        /// <summary>True if the message was one of these.</summary>
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            switch (what)
            {
                case "dodge":
                    if (!from.IsMasterClient || d.Length < 6 || !(d[1] is bool now) || !(d[2] is int[] who) || !(d[3] is int[] teams) || !(d[4] is int[] left) || !(d[5] is float wait)
                        || who.Length != teams.Length || who.Length != left.Length || who.Length > 64) return true;
                    bool fresh = !on && now;
                    on = now;
                    heard = Time.time;
                    starts = Time.time + Mathf.Clamp(wait, 0f, 30f);
                    team.Clear(); lives.Clear();
                    for (int i = 0; i < who.Length; i++) { team[who[i]] = teams[i] == 0 ? 0 : 1; lives[who[i]] = left[i]; }
                    if (fresh && team.TryGetValue(Me, out int mine)) Plugin.Show("Dodgeball! You are on " + (mine == 0 ? "Red" : "Blue"));
                    Outside();
                    return true;
                case "dodgehit":
                    if (Games.Host && d.Length > 1 && d[1] is int by) Lose(from.ActorNumber, by, false);
                    return true;
                case "dodgecatch":
                    if (Games.Host && d.Length > 1 && d[1] is int thrower) Lose(thrower, from.ActorNumber, true);
                    return true;
            }
            return false;
        }
    }
}
