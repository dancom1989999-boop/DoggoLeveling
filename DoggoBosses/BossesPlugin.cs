// Doggo Bosses: the bosses that come with a flare, as a mod of its own: the Beast, Attack, Jaw and Colossal Titan, Rod Reiss, Ymir and Eren. It needs DoggoLeveling, which has the levels,
// the menu, the flares and the talking between players, and which fetches this one by itself. What it hands over is in Here.cs.
using System;
using UnityEngine;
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
    /// <summary>Unity takes the first of a corner's four bones when it counts fewer than four (the game's quality setting decides), so the strongest have to come first. Without this a part that hangs on a bone added later, like the Attack Titan's jaw, is not there.</summary>
    internal static class BossWeights
    {
        internal static void Sort(ref BoneWeight w)
        {
            var b = new[] { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 }; var x = new[] { w.weight0, w.weight1, w.weight2, w.weight3 };
            for (int a = 1; a < 4; a++) for (int k = a; k > 0 && x[k] > x[k - 1]; k--) { float t = x[k]; x[k] = x[k - 1]; x[k - 1] = t; int i = b[k]; b[k] = b[k - 1]; b[k - 1] = i; }
            w.boneIndex0 = b[0]; w.boneIndex1 = b[1]; w.boneIndex2 = b[2]; w.boneIndex3 = b[3]; w.weight0 = x[0]; w.weight1 = x[1]; w.weight2 = x[2]; w.weight3 = x[3];
        }
    }
}
