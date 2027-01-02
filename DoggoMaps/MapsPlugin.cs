// Doggo Maps: the maps of DoggoLeveling as a mod of its own. It needs DoggoLeveling, which has the levels, the menu and the talking between players, and which fetches this one by itself.
// It hands over what is below, and from then on DoggoLeveling asks this mod about the maps. In here Forest, Town and TownMap are the real ones; the ones in DoggoLeveling (Maps.cs) only ask on.
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using UnityEngine;

namespace DoggoLeveling
{
    [BepInPlugin(Guid, "DoggoMaps", DoggoMaps.ModInfo.Version)]
    [BepInDependency("doggo.aoq.leveling", "2.0.0")]
    public class MapsPlugin : BaseUnityPlugin
    {
        internal const string Guid = "doggo.aoq.maps";
        private void Awake() => Begin();

        /// <summary>Also called by DoggoLeveling when it has just fetched this file while the game runs.</summary>
        public static bool Begin()
        {
            if (!Maps.Begin(new MapsHere(), DoggoMaps.ModInfo.Version)) return false;
            try { Forest.Init(); Town.Init(); TownMap.Init(); Cave.Init(); StartsOn(); Deep(); Updater.CleanMaps(typeof(MapsPlugin).Assembly.Location); return true; }
            catch (Exception e) { Maps.Fail(e); return false; }
        }

        /// <summary>Version 2.3.1: the better maps start on, also for who has the mod already. Once: who switches one off after that keeps it off, and who has chosen another map in its place keeps that.</summary>
        private static void StartsOn()
        {
            if (Progress.Get("did_on_maps") == 1) return;
            var c = Plugin.Cfg;
            bool Is(string what) => c.TryGetEntry("Maps", what, out BepInEx.Configuration.ConfigEntry<bool> e) && e.Value;
            void On(string what) { if (c.TryGetEntry("Maps", what, out BepInEx.Configuration.ConfigEntry<bool> e)) e.Value = true; }
            void Size(string what) { if (c.TryGetEntry("Maps", what, out BepInEx.Configuration.ConfigEntry<int> e) && e.Value == 0) e.Value = 1; }
            foreach (string look in new[] { "BetterTitanForest", "BetterTitanForestLook", "FoxwoodCampLook", "UtgardLook", "NewLook", "NewCavern" }) On(look);
            Size("FoxwoodCampSize"); Size("UtgardSize");
            if (!Is("EmberCaverns")) On("DeepCaverns");
            if (!Is("OldShiganshina")) On("NewShiganshina");
            Progress.Put("did_on_maps", 1);
        }

        /// <summary>Hands over Deep Caverns, by name: a DoggoLeveling before 1.95.0 does not know them, then its menu just does not offer them.</summary>
        private static void Deep()
        {
            var t = typeof(MapsApi).Assembly.GetType("DoggoLeveling.DeepCaves");
            if (t == null) return;
            void Put(string name, object what) => t.GetField(name, BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, what);
            Put("Which", (Func<int>)(() => Cave.Which)); Put("Choose", (Action<int>)Cave.Set); Put("Status", (Func<string>)Cave.Status); Put("Stands", (Func<bool>)(() => Cave.Here));
            Put("Blue", (Func<bool>)(() => Cave.Blue)); Put("SetBlue", (Action<bool>)Cave.SetBlue); Put("SayBlue", (Func<string>)Cave.BlueStatus);      // from DoggoLeveling 1.96.0 on
        }
    }

    internal sealed class MapsHere : MapsApi
    {
        internal override void ForestTick() => Forest.Tick();
        internal override void TownTick() { Cave.Tick(); Town.Tick(); }
        internal override void TownMapTick() { TownMap.Tick(); Floor.Tick(); }
        internal override void Clear() => Forest.Clear();
        internal override void Again() => Forest.Again();
        internal override IEnumerable<string> Pictures(bool wood, bool camp, bool keep, bool none) => Forest.Pictures(wood, camp, keep, none);

        internal override bool ForestWanted => Forest.Wanted();
        internal override void ForestSet(bool on) => Forest.Set(on);
        internal override bool ForestLookOnly => Forest.LookOnly();
        internal override void ForestSetLook(bool on) => Forest.SetLook(on);
        internal override string ForestLookStatus => Forest.LookStatus();
        internal override string ForestStatus => Forest.Status();
        internal override bool Whole => Forest.Whole;
        internal override bool ForestHere => Forest.Here;
        internal override Vector3 Around(Vector3 p, Vector3 goal, float wide, float step) => Forest.Around(p, goal, wide, step);
        internal override bool Giant(out Vector3 at, out float yaw) => Forest.Giant(out at, out yaw);
        internal override bool TreeIs(int i) => Forest.TreeIs(i);
        internal override bool TreeStands(int i) => Forest.TreeStands(i);
        internal override float TreeYaw(int i) => Forest.TreeYaw(i);
        internal override Vector3 Tree(int i, out float thick, out float high) => Forest.Tree(i, out thick, out high);
        internal override int TreeNear(Vector3 p, float least, float most) => Forest.TreeNear(p, least, most);
        internal override int TreeAny(Vector3 p, float most) => Forest.TreeAny(p, most);
        internal override void TreeFell(int i, bool felled) => Forest.TreeFell(i, felled);
        internal override void TreesBack() => Forest.TreesBack();
        internal override void TreesFelled(List<int> into, int most) => Forest.TreesFelled(into, most);
        internal override GameObject TreeLook(int i) => Forest.TreeLook(i);
        internal override void TreeLean(int i, float side, float deg) => Forest.TreeLean(i, side, deg);
        internal override void ShakeTrees(Vector3 p, float much) => Forest.ShakeTrees(p, much);
        internal override GameObject Look(string name, Transform parent, Mesh mesh, Material mat) => Forest.Look(name, parent, mesh, mat);

        internal override bool CampUp => Forest.Camp.Up;
        internal override int CampWanted => Forest.Camp.Wanted();
        internal override int CampChoice => Forest.Camp.Choice();
        internal override void CampChoose(int i) => Forest.Camp.Choose(i);
        internal override string CampStatus => Forest.Camp.Status();
        internal override bool CampLookOnly => Forest.Camp.LookOnly();
        internal override void CampSetLook(bool on) => Forest.Camp.SetLook(on);
        internal override string CampLookStatus => Forest.Camp.LookStatus();

        internal override int UtgardWanted => Forest.Utgard.Wanted();
        internal override void UtgardChoose(int i) => Forest.Utgard.Choose(i);
        internal override string UtgardStatus => Forest.Utgard.Status();
        internal override bool UtgardLookOnly => Forest.Utgard.LookOnly();
        internal override void UtgardSetLook(bool on) => Forest.Utgard.SetLook(on);
        internal override string UtgardLookStatus => Forest.Utgard.LookStatus();

        internal override bool TownLook => Town.Look();
        internal override void TownSetLook(bool on) => Town.SetLook(on);
        internal override string TownStatus => Town.Status();
        internal override bool CaveLook => Town.CaveLook();
        internal override void CaveSetLook(bool on) { Town.SetCaveLook(on); Cave.Again(); }
        internal override string CaveStatus => Cave.LookStatus();
        internal override bool HasWall => Town.HasWall;
        internal override void Lay(Vector3 p, Vector3 n, out Vector2 uv, out Vector4 along) => Town.Lay(p, n, out uv, out along);
        internal override Color Tint(Vector3 p, Vector3 n) => Town.Tint(p, n);
        internal override bool Dress(GameObject piece) => Town.Dress(piece);
        internal override void Watch() => Town.Watch();

        internal override int TownWhich => TownMap.Which;
        internal override void TownMapSet(bool on) => TownMap.Set(on);
        internal override void TownOldSet(bool on) => TownMap.SetOld(on);
        internal override string TownMapStatus => TownMap.Status();
        internal override string TownOldStatus => TownMap.OldStatus();
        internal override bool TownOldHere => TownMap.OldHere;
        internal override bool OldTitansWanted => TownMap.OldTitansWanted;
        internal override bool OldTitansNow => TownMap.OldTitansNow;
        internal override void SetOldTitans(bool on) => TownMap.SetOldTitans(on);
        internal override string OldTitansStatus => TownMap.OldTitansStatus();
        internal override bool OldTitan(out Vector3 at) => TownMap.OldTitan(out at);
    }
}
