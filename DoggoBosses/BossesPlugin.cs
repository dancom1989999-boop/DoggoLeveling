// Doggo Bosses: the bosses that come with a flare, as a mod of its own: the Beast, Attack, Jaw and Colossal Titan, Rod Reiss, Ymir and Eren. It needs DoggoLeveling, which has the levels,
// the menu, the flares and the talking between players, and which fetches this one by itself. What it hands over is in Here.cs.
using System;
using BepInEx;

namespace DoggoLeveling
{
    [BepInPlugin(Guid, "DoggoBosses", DoggoBosses.ModInfo.Version)]
    [BepInDependency("doggo.aoq.leveling", "1.98.0")]
    public class BossesPlugin : BaseUnityPlugin
    {
        internal const string Guid = "doggo.aoq.bosses";
        private void Awake() => Begin();

        /// <summary>Also called by DoggoLeveling when it has just fetched this file while the game runs.</summary>
        public static bool Begin()
        {
            var a = typeof(BossesPlugin).Assembly;
            if (!Parts.Begin(Parts.Bosses, a, DoggoBosses.ModInfo.Version)) return false;
            try { Jaw.Init(); Hand.Over(true); Updater.CleanPart(Parts.Bosses, a.Location); return true; }
            catch (Exception e) { Hand.Over(false); Parts.Fail(Parts.Bosses, e); return false; }
        }
    }
}
