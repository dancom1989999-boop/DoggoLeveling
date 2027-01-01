// Doggo Games: the games that the host of a room can start, paintball, capture the flag, dodgeball and the races, as a mod of its own. It needs DoggoLeveling, which has the menu, the places
// and the talking between players, and which fetches this one by itself. What it hands over is in Here.cs.
using System;
using BepInEx;

namespace DoggoLeveling
{
    [BepInPlugin(Guid, "DoggoGames", DoggoGames.ModInfo.Version)]
    [BepInDependency("doggo.aoq.leveling", "2.0.0")]
    public class GamesPlugin : BaseUnityPlugin
    {
        internal const string Guid = "doggo.aoq.games";
        private void Awake() => Begin();

        /// <summary>Also called by DoggoLeveling when it has just fetched this file while the game runs.</summary>
        public static bool Begin()
        {
            var a = typeof(GamesPlugin).Assembly;
            if (!Parts.Begin(Parts.Games, a, DoggoGames.ModInfo.Version)) return false;
            try { Games.Init(); Races.Init(); Paintball.Init(); Ctf.Init(); Shigan.Init(new HarmonyLib.Harmony(Guid)); Hand.Over(true); Updater.CleanPart(Parts.Games, a.Location); return true; }
            catch (Exception e) { Hand.Over(false); Parts.Fail(Parts.Games, e); return false; }
        }
    }
}
