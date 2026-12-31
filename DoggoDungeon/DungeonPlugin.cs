// Doggo Dungeon: the dungeon with its weapons, and the big bosses of the menu: Monkey King, Storm Roc, Sand Wyrm, Widow Queen, Kraken, Ember Dragon, Stone Golem, Ghost Samurai, Wall Ripper,
// Giant Lumberjack, Captain Rusk and the Mountain Titan. A mod of its own. It needs DoggoLeveling, which fetches it by itself. The dungeon is started like a game, so it needs Doggo Games too.
using System;
using BepInEx;
using HarmonyLib;

namespace DoggoLeveling
{
    [BepInPlugin(Guid, "DoggoDungeon", DoggoDungeon.ModInfo.Version)]
    [BepInDependency("doggo.aoq.leveling", "1.98.0")]
    public class DungeonPlugin : BaseUnityPlugin
    {
        internal const string Guid = "doggo.aoq.dungeon";
        private void Awake() => Begin();

        /// <summary>Also called by DoggoLeveling when it has just fetched this file while the game runs.</summary>
        public static bool Begin()
        {
            var a = typeof(DungeonPlugin).Assembly;
            if (!Parts.Begin(Parts.Dungeon, a, DoggoDungeon.ModInfo.Version)) return false;
            try { var h = new Harmony(Guid); Mountain.Init(h); Beasts.Init(); Rebels.Init(h); Hand.Over(true); Updater.CleanPart(Parts.Dungeon, a.Location); return true; }
            catch (Exception e) { Hand.Over(false); Parts.Fail(Parts.Dungeon, e); return false; }
        }
    }
}
