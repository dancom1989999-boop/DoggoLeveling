// The bosses in single player. They think in terms of a server and its host, so while one is here this makes a server that exists only
// on your own PC (Photon's offline mode): nothing goes over the internet and nobody can join. It is gone 12 seconds after the last boss,
// when you change the map, and before the game's own multiplayer page connects. The same as solo.c of the Quest version.
using System;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace DoggoLeveling
{
    internal static class Solo
    {
        /// <summary>My own small server is on.</summary>
        internal static bool On { get; private set; }
        private static int wanted = -1; private static float since, empty; private static string map = "";

        /// <summary>I stand on one of the single player maps.</summary>
        internal static bool Can => On || !PhotonNetwork.InRoom && PlayerManager.instance != null && PlayerManager.instance.player != null && Plugin.Map.Length > 0 && !Plugin.Map.StartsWith("Multi_", StringComparison.Ordinal);
        /// <summary>These need something that only a server's map has.</summary>
        internal static bool Fits(int which) => which != 1 && which != Frost.Commander && which != 2 + Beasts.Ripper && which != 2 + Beasts.Jack;

        internal static void Setup(Harmony h)
        {
            var m = AccessTools.Method(AccessTools.TypeByName("PhotonNetworkingAoQ.NetworkMenu"), "ConnectMultiplayer");
            if (m != null) h.Patch(m, new HarmonyMethod(typeof(Solo), nameof(Stop)));
        }
        /// <summary>Call this boss as soon as the small server is there.</summary>
        internal static void Call(int which)
        {
            if (!Fits(which)) { Plugin.Say(OwnMenu.BossName(which) + " needs the map of a server. Host one, it can be a private one", true); return; }
            wanted = which; since = Time.time;
            if (PhotonNetwork.IsConnected && !PhotonNetwork.OfflineMode) PhotonNetwork.Disconnect();
            Plugin.Say(OwnMenu.BossName(which) + " is coming");
        }
        internal static void Stop()
        {
            wanted = -1;
            if (!On) return;
            if (Frost.Here) Frost.Dismiss();
            On = false;
            PhotonNetwork.OfflineMode = false;
        }
        internal static void Tick()
        {
            if (On)
            {
                if (Plugin.Map != map || !PhotonNetwork.OfflineMode) { Stop(); return; }
                if (Frost.Here || Kit.AnyComes || wanted >= 0) empty = Time.time;
                else if (Time.time - empty > 12f) { Stop(); return; }
            }
            if (wanted < 0) return;
            if (!On)
            {
                if (!Can || Time.time - since > 10f) { wanted = -1; Plugin.Say("Not now. Try again in a moment", true); return; }
                if (PhotonNetwork.IsConnected) return;               // it is still leaving
                PhotonNetwork.OfflineMode = true;
                if (!PhotonNetwork.OfflineMode || !PhotonNetwork.CreateRoom("single player", new RoomOptions { MaxPlayers = 1, IsVisible = false }) || !PhotonNetwork.InRoom) { PhotonNetwork.OfflineMode = false; wanted = -1; return; }
                On = true; map = Plugin.Map; since = empty = Time.time;
                return;
            }
            if (Time.time - since < 0.6f) return;
            int k = wanted; wanted = -1;
            Frost.Summon(k);
        }
    }
}
