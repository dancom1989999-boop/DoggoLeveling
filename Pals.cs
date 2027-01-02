// The way to the servers of your friends and your clan. Who your friends are, and in which server they play, comes from Online.cs. Which clans are in a server writes its host's
// game into the list of servers: only the letters, and only of players who let themselves be found. When the multiplayer page is open and one of them plays in a server that is
// listed and has room, you go there by itself after five seconds. The same as pals.inc of the Quest version.
using System;
using System.Collections.Generic;
using AoQShared;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Pals
    {
        private const string MineKey = "dgFind", RoomKey = "dgWho";
        private const float Wait = 5f;
        /// <summary>A server where somebody is whom I know.</summary>
        internal sealed class Place { internal string Room, Who; internal int Players, Max; internal bool Friend, Full; }
        private sealed class Ear : ILobbyCallbacks
        {
            public void OnJoinedLobby() { rooms.Clear(); went = ""; places.Clear(); }
            public void OnLeftLobby() { rooms.Clear(); places.Clear(); }
            public void OnLobbyStatisticsUpdate(List<TypedLobbyInfo> l) { }
            public void OnRoomListUpdate(List<RoomInfo> l) { foreach (var r in l) { if (r.RemovedFromList) rooms.Remove(r.Name); else rooms[r.Name] = r; } nextLook = 0f; }
        }
        private static readonly Dictionary<string, RoomInfo> rooms = new Dictionary<string, RoomInfo>();
        internal static readonly List<Place> places = new List<Place>();
        private static bool hears;
        private static string listed = "", went = "", left = "", going = "";
        private static float nextLook, nextHost, goAt;

        internal static bool Auto { get => Progress.Get("off_paljoin") != 1; set => Progress.Put("off_paljoin", value ? 0 : 1); }
        /// <summary>I look at the list of servers and want to know where my friends are.</summary>
        internal static bool Looking => Online.On && Auto && PhotonNetwork.IsConnected && !PhotonNetwork.InRoom && PhotonNetwork.InLobby;

        private static string PropOf(PunPlayer p, string key) => p != null && p.CustomProperties != null && p.CustomProperties.TryGetValue(key, out object o) && o is string s && s.Length < 400 ? s : "";
        // ---- in a server ----

        private static void InRoom()
        {
            if (PhotonNetwork.OfflineMode) return;
            rooms.Clear(); places.Clear(); going = "";
            left = PhotonNetwork.CurrentRoom.Name;
            if (Time.unscaledTime < nextHost) return;
            nextHost = Time.unscaledTime + 3f;
            string me = Online.On && Online.Place && Online.Clan.Length > 0 ? Online.Clan : "";
            Link.Publish(MineKey, me);                       // only who has switched friends and clans on, and lets himself be found
            if (!PhotonNetwork.IsMasterClient) return;
            var words = new List<string>();
            foreach (var p in PhotonNetwork.PlayerList)
            {
                string clan = p.IsLocal ? me : PropOf(p, MineKey);
                if (Online.Fits(clan) && !words.Contains(clan)) words.Add(clan);
            }
            words.Sort(string.CompareOrdinal);
            string all = words.Count == 0 ? "" : "|" + string.Join("|", words.ToArray()) + "|";
            var room = PhotonNetwork.CurrentRoom;
            if (listed != room.Name && all != "")
            {
                var l = new List<string>(room.PropertiesListedInLobby ?? new string[0]);      // what the game itself shows there stays
                if (!l.Contains("m")) l.Add("m");
                if (!l.Contains(RoomKey)) { l.Add(RoomKey); room.SetPropertiesListedInLobby(l.ToArray()); }
                listed = room.Name;
            }
            string now = room.CustomProperties.TryGetValue(RoomKey, out object o) && o is string s ? s : "";
            if (now != all) room.SetCustomProperties(new Hashtable { { RoomKey, all } });
        }

        // ---- on the page with the servers ----

        /// <summary>Friends tell the first 24 letters of the name of their server. Two servers that begin the same: then nobody knows which one it is.</summary>
        private static bool Alone(string nice) { int n = 0; foreach (var r in rooms.Values) if (r != null && Online.Nice(r.Name) == nice) n++; return n == 1; }
        private static void Look()
        {
            places.Clear();
            if (!Online.On) return;
            string clan = Online.Clan;
            foreach (var r in rooms.Values)
            {
                if (r == null || r.CustomProperties == null) continue;
                if (r.CustomProperties.TryGetValue("m", out object m) && m is string dev && dev == "d") continue;      // the game does not show these
                string who = r.CustomProperties.TryGetValue(RoomKey, out object o) && o is string w && w.Length <= 1200 ? w : "";
                var names = new List<string>();
                foreach (var f in Online.Friends) if (f.On && f.Room != null && f.Room != "private" && f.Room == Online.Nice(r.Name) && Alone(f.Room)) names.Add(f.Name);
                bool friend = names.Count > 0, mates = clan.Length > 0 && who.IndexOf("|" + clan + "|", StringComparison.Ordinal) >= 0;
                if (!friend && !mates) continue;
                if (mates) names.Add("your clan " + clan);
                places.Add(new Place { Room = r.Name, Who = string.Join(", ", names.ToArray()), Players = r.PlayerCount, Max = r.MaxPlayers, Friend = friend, Full = !r.IsOpen || r.MaxPlayers > 0 && r.PlayerCount >= r.MaxPlayers });
            }
            places.Sort((a, b) => a.Friend != b.Friend ? a.Friend ? -1 : 1 : b.Players - a.Players);
        }
        internal static void Go(Place p)
        {
            if (!PhotonNetwork.InLobby || p.Full) { Plugin.Say("That server is full", true); return; }
            going = ""; went = p.Room;
            if (!PhotonNetwork.JoinRoom(p.Room)) { Plugin.Say("That did not work", true); return; }
            try { PlayerManager.instance.networkMenu.JoinedGame(); } catch (Exception e) { Safe.WarnOnce("paljoin", "joining a friend: " + e.Message); }
        }
        internal static void Stay() { if (going == "") return; went = going; going = ""; Plugin.Say("You stay here"); }
        internal static string Going => going;
        internal static int Seconds => Mathf.Max(0, Mathf.CeilToInt(goAt - Time.unscaledTime));

        internal static void Tick()
        {
            if (!PhotonNetwork.IsConnected) { if (rooms.Count > 0) { rooms.Clear(); places.Clear(); } going = ""; return; }
            if (!hears) { hears = true; PhotonNetwork.AddCallbackTarget(new Ear()); }
            if (PhotonNetwork.InRoom) { InRoom(); return; }
            if (!PhotonNetwork.InLobby) { going = ""; return; }
            if (Time.unscaledTime > nextLook) { nextLook = Time.unscaledTime + 1f; Look(); }
            var to = places.Find(p => p.Room == going);
            if (going != "")
            {
                if (to == null || to.Full || !Auto) { going = ""; return; }
                if (Menus.Open) { Stay(); return; }
                if (Time.unscaledTime > goAt) Go(to);
                return;
            }
            if (!Auto) return;
            to = places.Find(p => !p.Full && p.Room != went && p.Room != left);      // not back into the one I have just left
            if (to == null) return;
            going = to.Room; goAt = Time.unscaledTime + Wait;
            Plugin.Show($"{to.Who}: {to.Players} of {to.Max} are playing. You join them in {Wait:0} seconds. Open the menu to stay here", true);
        }
    }
}
