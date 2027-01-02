// Lets another player help with your levels, if you say so.
//
// A player with Doggo Control can ask to be your admin. Nothing happens until you press Allow, and it ends when one of you
// leaves or you press Stop. The maker of the mod does not have to ask (Owner.cs): that is how points made by cheating go away and how
// rewards are given. Then they can change your coins, level, stats, awards, perks and weapons. You see every change,
// and your save from before is kept as progress-before-admin.txt.
// The host (or your admin) can also bring you to them; that has its own switch.
using System;
using AoQShared;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    public static class Admin
    {
        /// <summary>For Doggo Control: everyone who has switched on friends and clans. The database only tells it to the maker of the mod.</summary>
        internal static string[] AllPlayers() => Online.Everyone.ConvertAll(p => p.Name.Replace('|', ' ') + "|" + p.Level + "|" + p.Kills + "|" + p.Awards + "|" + (p.On ? 1 : 0) + "|" + (long)((Online.Now() - p.Seen) / 60000.0)).ToArray();
        internal static string AllPlayersState() => !Online.On ? "off" : Online.EveryoneRefused ? "refused" : "";
        internal static string LoadAllPlayers() { if (Online.On) Online.LoadEveryone(null); return AllPlayersState(); }

        private static int asking = -1, admin = -1;
        private static string askName, adminName, room, fresh;
        private static int freshFor = -1;
        private static float freshUntil;
        private static bool owner, saved;

        internal static bool Asking => asking >= 0;
        internal static bool Active => admin >= 0;
        internal static string AskText() => $"{askName} asks to be your admin. They could change your coins, level, stats and awards until one of you leaves.";
        internal static bool CanStop => Active && !owner;
        internal static string ActiveText() => owner ? $"{adminName}, the maker of DoggoLeveling, is here as admin. You see everything they change." : $"{adminName} is your admin and can change your levels.";

        // ---- for Doggo Control on this PC (it finds these by name) ----

        /// <summary>Changes my own save. Returns what happened.</summary>
        public static string Do(string what, int amount, string award) => Progress.Change(what, amount, award);

        /// <summary>"id|name|group" of every award.</summary>
        public static string[] AwardList() => Progress.awards.ConvertAll(a => a.Id + "|" + a.Name + "|" + a.Group).ToArray();

        internal sealed class Item { internal string Key, Name, Kind; }
        private static System.Collections.Generic.List<Item> items;

        /// <summary>Everything that can be bought and worn.</summary>
        internal static System.Collections.Generic.List<Item> Items
        {
            get
            {
                if (items != null) return items;
                var l = new System.Collections.Generic.List<Item>();
                foreach (var p in Pets.All) l.Add(new Item { Key = "own_pet_" + p.Id, Name = p.Name, Kind = "Pets" });
                foreach (var s in Skins.All) l.Add(new Item { Key = "own_" + s.Id, Name = s.Name, Kind = s.Grip ? "Grips" : "Handles" });
                foreach (var b in Wear.Blades) l.Add(new Item { Key = b.Key, Name = b.Name, Kind = "Blades" });
                foreach (var k in Cloaks.All) l.Add(new Item { Key = k.Key, Name = k.Name, Kind = "Cloak shapes" });
                foreach (var c in Wear.Capes) l.Add(new Item { Key = c.Key, Name = c.Name, Kind = "Capes" });
                foreach (var e in Extra.Looks[Extra.Effect]) if (Extra.Given(e)) l.Add(new Item { Key = "own_effect_" + e.Id, Name = e.Name + " (kill effect)", Kind = "Kill effects" });
                return items = l;
            }
        }

        /// <summary>"key|name|kind" of everything that can be bought and worn.</summary>
        public static string[] ItemList() => Items.ConvertAll(i => i.Key + "|" + i.Name + "|" + i.Kind).ToArray();

        /// <summary>The keys of the capes and handles that are only given as a reward.</summary>
        public static string[] RewardList() { var l = new System.Collections.Generic.List<string>(); foreach (var c in Wear.Capes) if (c.Price == 0) l.Add(c.Key); foreach (var s in Skins.All) if (s.Reward) l.Add("own_" + s.Id); foreach (var e in Extra.Looks[Extra.Effect]) if (Extra.Given(e)) l.Add("own_effect_" + e.Id); return l.ToArray(); }

        /// <summary>"id|name|group" of every perk.</summary>
        public static string[] PerkList() => Array.ConvertAll(Perks.All, p => p.Id + "|" + p.Name + "|" + p.Group);

        // The games and bosses, for the host of a server.
        public static string[] GameList() => Games.Names;
        public static void StartGame(int which) { if (which < 0 || which >= Games.Names.Length) return; Games.Pick = which; Games.Start(); }
        public static void StopGame() => Games.Stop("Game stopped");
        public static string GameStatus() => Games.Status();
        public static string[] BossList() => Frost.Names;
        public static void CallBoss(int which) => Frost.Summon(which);
        public static void SendBossAway() => Frost.Dismiss();
        public static string BossStatus() => Frost.Status();
        public static void WeakenBoss(int percent) => Frost.Weaken(percent);
        public static void OpenMap(string which) => Gym.Open(which);
        public static void BringAllIn() => Gym.BringAll();
        public static void CloseMap() => Gym.Close();

        /// <summary>Level, XP, coins, kills, unlocked awards, all awards.</summary>
        public static int[] Numbers()
        {
            int got = 0;
            foreach (var a in Progress.awards) if (a.Got) got++;
            return new[] { Progress.Level, Progress.Get("xp"), Progress.Get("coins"), Progress.Get("kills"), got, Progress.awards.Count };
        }

        // ---- the player's answer ----

        internal static void Allow()
        {
            if (!Asking) return;
            Progress.Backup("progress-before-admin.txt");
            owner = false;
            admin = asking;
            adminName = askName;
            asking = -1;
            Reply("adminyes");
            Reply("adminstats", Numbers());
            Plugin.Say(adminName + " is now your admin");
        }

        internal static void Deny()
        {
            if (!Asking) return;
            To(asking, "adminno");
            asking = -1;
        }

        internal static void Stop()
        {
            if (!CanStop) return;
            Reply("adminno");
            admin = -1;
            Plugin.Say(adminName + " is no longer your admin");
        }

        internal static void SlowTick()
        {
            string now = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : null;
            if (now != room) { room = now; asking = admin = freshFor = -1; owner = saved = false; }
            if (now == null) return;
            if (Asking && PhotonNetwork.CurrentRoom.GetPlayer(asking) == null) asking = -1;
            if (Active && PhotonNetwork.CurrentRoom.GetPlayer(admin) == null) { admin = -1; owner = false; }
        }

        // ---- messages ----

        private static void Reply(params object[] data) => To(admin, data);
        private static void To(int actor, params object[] data) => Link.SendOwnTo(actor, data);

        /// <summary>True if the message was one of these.</summary>
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            switch (what)
            {
                case "adminask":
                    if (from.ActorNumber == admin) { Reply("adminyes"); Reply("adminstats", Numbers()); return true; }
                    if (Asking || Active || !Link.Ready(from, "adminask", 20f)) return true;
                    asking = from.ActorNumber;
                    askName = Plugin.Clean(from.NickName);
                    Plugin.Show($"{askName} asks to be your admin. Answer in the menu: DoggoLeveling");
                    return true;
                case "adminkey":                         // the maker of the mod: prove it
                    if (from.ActorNumber == admin) { Reply("adminyes"); Reply("adminstats", Numbers()); return true; }
                    if (!Link.Ready(from, "adminkey", 5f)) return true;
                    fresh = Owner.Fresh();
                    freshFor = from.ActorNumber;
                    freshUntil = Time.unscaledTime + 30f;
                    To(freshFor, "adminnonce", fresh);
                    return true;
                case "adminlogin":
                    if (from.ActorNumber != freshFor || Time.unscaledTime > freshUntil || d.Length < 2) return true;
                    freshFor = -1;                       // good for one try
                    if (!Owner.Signed(Owner.Text(PhotonNetwork.CurrentRoom.Name, PhotonNetwork.LocalPlayer.ActorNumber, from.ActorNumber, fresh), d[1] as string)) { To(from.ActorNumber, "adminbad"); return true; }
                    if (Active && admin != from.ActorNumber) Reply("adminno");
                    asking = -1;
                    admin = from.ActorNumber;
                    adminName = Plugin.Clean(from.NickName);
                    owner = true;
                    Reply("adminyes", true);
                    Reply("adminstats", Numbers());
                    Plugin.Say($"{adminName}, the maker of DoggoLeveling, is here as admin");
                    return true;
                case "admin":
                    if (from.ActorNumber != admin) { To(from.ActorNumber, "adminno"); return true; }
                    if (d.Length < 4 || !(d[1] is string op) || !(d[2] is int amount)) return true;
                    if (owner && !saved) { saved = true; Progress.Backup("progress-before-admin.txt"); }
                    string result = Progress.Change(op, amount, d[3] as string);
                    Plugin.Show($"{adminName}: {result}");
                    Reply("adminmsg", result);
                    Reply("adminstats", Numbers());
                    return true;
                case "bring":
                    if (d.Length < 2 || !(d[1] is Vector3 at) || !Link.Ready(from, "bring", 2f)) return true;
                    string why = from.ActorNumber != admin && !from.IsMasterClient ? "needs you to be the host or their admin"
                        : from.ActorNumber != admin && !Link.Is(Link.Bring) ? "has that switched off" : Move(at);
                    if (why == null) Plugin.Show(Plugin.Clean(from.NickName) + " brought you here");
                    To(from.ActorNumber, "adminmsg", why == null ? "is here" : why);
                    return true;
            }
            return false;
        }

        // ---- moving me ----

        private static readonly System.Reflection.FieldInfo fLeft = Safe.Field(typeof(GrapplingHook), "leftHook"), fRight = Safe.Field(typeof(GrapplingHook), "rightHook"),
            fDrift = Safe.Field(typeof(GrapplingHook), "driftForwardAmount"), fSpeed = Safe.Field(typeof(GrapplingHook), "playerTravelSpeed"),
            fBoost = Safe.Field(typeof(OVRPlayerController), "boostDirection");

        /// <summary>Next to that player. Null = done, otherwise why not.</summary>
        private static string Move(Vector3 to)
        {
            var pm = PlayerManager.instance;
            var me = pm != null ? pm.player : null;
            if (me == null) return "is not in the level";
            if (StaticVariables.killed || StaticVariables.grabbed) return "is dead or grabbed right now";
            if (!(to.sqrMagnitude < 4e8f)) return "could not be moved";

            // Everyone gets their own spot around that player, unless a wall is in between.
            Vector3 side = Quaternion.Euler(0f, PhotonNetwork.LocalPlayer.ActorNumber * 67f, 0f) * Vector3.forward * 2f;
            Vector3 dest = Physics.Raycast(to, side.normalized, side.magnitude + 0.5f, ~0, QueryTriggerInteraction.Ignore) ? to + Vector3.up * 0.5f : to + side;
            var cc = me.GetComponent<CharacterController>();
            float feet = cc != null ? Mathf.Clamp(me.transform.position.y - cc.bounds.min.y, 0.1f, 3f) : 1f;
            foreach (var h in Physics.RaycastAll(dest + Vector3.up, Vector3.down, feet + 1f, ~0, QueryTriggerInteraction.Ignore))      // not into a slope
                if (!h.collider.transform.IsChildOf(me.transform) && h.collider.GetComponentInParent<NetworkAssign>() == null) dest.y = Mathf.Max(dest.y, h.point.y + feet + 0.05f);

            Put(me, dest);
            return null;
        }

        /// <summary>To exactly this place. Feet = it is the floor there. Null = done.</summary>
        internal static string Place(Vector3 dest, bool feet)
        {
            var pm = PlayerManager.instance;
            var me = pm != null ? pm.player : null;
            if (me == null) return "is not in the level";
            if (StaticVariables.killed || StaticVariables.grabbed) return "is dead or grabbed right now";
            var cc = me.GetComponent<CharacterController>();
            if (feet) dest.y += (cc != null ? Mathf.Clamp(me.transform.position.y - cc.bounds.min.y, 0.1f, 3f) : 1f) + 0.05f;
            Put(me, dest);
            return null;
        }

        private static void Put(GameObject me, Vector3 dest)
        {
            // The game's own way of letting go: hooks back first, or the move would be undone.
            var gh = me.GetComponent<GrapplingHook>();
            if (gh != null)
            {
                if (StaticVariables.leftHooked || StaticVariables.leftFired) gh.ReturnLeftHook();
                if (StaticVariables.rightHooked || StaticVariables.rightFired) gh.ReturnRightHook();
            }
            me.transform.position = dest;
            if (gh != null)
            {
                if (!StaticVariables.readyToFireLeft) Home(Safe.Get<GameObject>(gh, fLeft), gh.leftHookHolder);
                if (!StaticVariables.readyToFireRight) Home(Safe.Get<GameObject>(gh, fRight), gh.rightHookHolder);
                Safe.Set(gh, fDrift, 0f);
                Safe.Set(gh, fSpeed, 6f);
            }
            Physics.SyncTransforms();
            var move = me.GetComponent<OVRPlayerController>();
            if (move != null) { move.Stop(); Safe.Set(move, fBoost, Vector3.zero); }
            StaticVariables.fallSpeed = 0f;
            StaticVariables.airJumpLerpDown = 0f;
            TellFly();
        }

        private static void Home(GameObject hook, GameObject holder)
        {
            if (hook != null && holder != null) hook.transform.SetPositionAndRotation(holder.transform.position, holder.transform.rotation);
        }

        /// <summary>Doggo Fly holds its own position; it has to know this move was meant.</summary>
        private static void TellFly()
        {
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("doggo.aoq.fly", out var info) || info.Instance == null) return;
            var m = AccessTools.Method(info.Instance.GetType(), "AcceptPosition", Type.EmptyTypes);
            if (m != null && m.IsStatic) m.Invoke(null, null);
        }
    }
}
