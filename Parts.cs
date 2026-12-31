// The mods that belong to DoggoLeveling and hold a part of it: Doggo Maps, Doggo Bosses, Doggo Games and Doggo Dungeon. They come together: Updater.cs fetches them, and each one tells
// this class when it is there. What of them the rest asks for is behind the doors in Door*.cs (for the maps: Maps.cs). A part that is not here is simply empty, and the menu says where to get it.
using System;
using System.Collections.Generic;
using System.Reflection;
using AoQShared;
using Photon.Pun;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("DoggoBosses")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("DoggoGames")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("DoggoDungeon")]

namespace DoggoLeveling
{
    internal static class Parts
    {
        /// <summary>Their places in the list of updates: 0 is the mod itself.</summary>
        internal const int Mod = 0, Maps_ = 1, Bosses = 2, Games = 3, Dungeon = 4, Count = 5;
        internal static readonly string[] Names = { "DoggoLeveling", "Doggo Maps", "Doggo Bosses", "Doggo Games", "Doggo Dungeon" },
            Keys = { "", "maps", "bosses", "games", "dungeon" },
            Files = { "DoggoLeveling", "DoggoMaps", "DoggoBosses", "DoggoGames", "DoggoDungeon" },
            Starts = { "", "DoggoLeveling.MapsPlugin", "DoggoLeveling.BossesPlugin", "DoggoLeveling.GamesPlugin", "DoggoLeveling.DungeonPlugin" },
            About = { "", "five better maps", "the bosses of the flares", "games for the host", "the dungeon and more bosses" };
        /// <summary>The oldest one that this version can work with.</summary>
        internal static readonly string[] Needs = { "", Maps.Needs, "1.98.0", "1.98.0", "1.98.0" };
        private static readonly string[] versions = { "", "", "", "", "" };
        private static readonly Assembly[] from = new Assembly[Count];

        internal static bool Here(int i) => i == Mod || i == Maps_ && Maps.Here || versions[i] != "";
        internal static string Version(int i) => i == Mod ? ModInfo.Version : i == Maps_ ? Maps.Version : versions[i];
        internal static string Missing(int i) => "This needs " + Names[i] + ". " + Updater.PartStatus(i);
        internal static void Need(int i) => Plugin.Say(Missing(i), true);
        /// <summary>Which part a boss is in: the Frost Titan is always there.</summary>
        internal static int OfBoss(int which) => which >= Frost.BeastTitan ? Bosses : which == 0 ? Mod : Dungeon;

        /// <summary>One bit for each part that I don't have. The host leaves me out of the games that I could not see.</summary>
        internal const string NoKey = "dgNo";
        internal static int NotHere { get { int n = 0; for (int i = Bosses; i < Count; i++) if (!Here(i)) n |= 1 << i; return n; } }
        internal static bool Has(Photon.Realtime.Player p, int i) => p.IsLocal ? Here(i) : !(p.CustomProperties != null && p.CustomProperties.ContainsKey(NoKey) && p.CustomProperties[NoKey] is int n) || (n >> i & 1) == 0;

        private static readonly string[] theirs = { "ape", "eren2", "jaw", "colo", "rod", "ymir", "found" };
        /// <summary>Nobody here knew this message: it may be for a part that I don't have.</summary>
        internal static void Heard(string what)
        {
            if (Array.IndexOf(theirs, what) >= 0) Used(Bosses);
            else if (what.StartsWith("dun") || what.StartsWith("beast") || what.StartsWith("mount") || what == "rebel") Used(Dungeon);
            else if (what.StartsWith("ctf") || what.StartsWith("dodge") || what == "paint" || what == "sball" || what == "sbowl" || what == "parkgo" || what == "race") Used(Games);
        }

        /// <summary>A part is here: it was in the plugins folder, or Updater.cs has just fetched it. False: it is too old, or there is one already.</summary>
        internal static bool Begin(int i, Assembly a, string version)
        {
            if (Here(i)) return false;
            if (Updater.Newer(Needs[i], version)) { Safe.Log?.LogWarning(Names[i] + " " + version + " is too old for this version, it needs " + Needs[i]); return false; }
            from[i] = a;
            versions[i] = version;
            Safe.Log?.LogInfo(Names[i] + " " + version + " is here");
            return true;
        }
        /// <summary>It could not start after all.</summary>
        internal static void Fail(int i, Exception e) { versions[i] = ""; from[i] = null; Safe.Log?.LogError(Names[i] + " could not start: " + e); }

        internal static System.IO.Stream Open(string name)
        {
            foreach (var a in from) { var s = a?.GetManifestResourceStream(name); if (s != null) return s; }
            return null;
        }

        private static readonly string[] told = { "", "", "", "", "" };
        /// <summary>The server uses a part that I don't have: said once for each server.</summary>
        internal static void Used(int i)
        {
            if (Here(i) || !PhotonNetwork.InRoom || told[i] == PhotonNetwork.CurrentRoom.Name) return;
            told[i] = PhotonNetwork.CurrentRoom.Name;
            Plugin.Say("This server uses " + Names[i] + " and you don't have it, so you can't see it. " + Updater.PartStatus(i), true);
        }
    }

    /// <summary>Puts what a part hands over behind its door, or takes it away again.</summary>
    internal static class DoorsOf
    {
        internal static void Put(string door, object what)
        {
            var t = typeof(DoorsOf).Assembly.GetType("DoggoLeveling." + door);
            var f = t.GetField("M", BindingFlags.Static | BindingFlags.NonPublic);
            f.SetValue(null, what ?? Activator.CreateInstance(f.FieldType, true));
        }
    }
}
