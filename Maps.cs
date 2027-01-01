// The bridge to Doggo Maps, the second part of this mod: the Better Titan Forest, Foxwood Camp, Utgard and Greywatch, the new and the old Shiganshina and Crystal Caverns.
// DoggoLeveling works without it: then the maps are the game's own. Doggo Maps is a mod of its own (DoggoMaps.dll). When it starts it hands over its own MapsApi here, and from
// then on everything below asks it. Updater.cs fetches it by itself, so the two come together. The rest of the mod uses Forest, Town and TownMap as if they were here.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("DoggoMaps")]

namespace DoggoLeveling
{
    /// <summary>What the rest of the mod asks the maps. Without Doggo Maps these are the answers.</summary>
    internal class MapsApi
    {
        internal static MapsApi Now = new MapsApi();

        internal virtual void ForestTick() { }
        internal virtual void TownTick() { }
        internal virtual void TownMapTick() { }
        internal virtual void Clear() { }
        internal virtual void Again() { }
        internal virtual IEnumerable<string> Pictures(bool wood, bool camp, bool keep, bool none) => new string[0];

        // the forest
        internal virtual bool ForestWanted => false;
        internal virtual void ForestSet(bool on) => Maps.Need();
        internal virtual bool ForestLookOnly => false;
        internal virtual void ForestSetLook(bool on) => Maps.Need();
        internal virtual string ForestLookStatus => "";
        internal virtual string ForestStatus => Maps.Missing;
        internal virtual bool Whole => false;
        internal virtual bool ForestHere => false;
        internal virtual Vector3 Around(Vector3 p, Vector3 goal, float wide, float step) => p;
        internal virtual bool Giant(out Vector3 at, out float yaw) { at = Vector3.zero; yaw = 0f; return false; }
        internal virtual bool TreeIs(int i) => false;
        internal virtual bool TreeStands(int i) => false;
        internal virtual float TreeYaw(int i) => 0f;
        internal virtual Vector3 Tree(int i, out float thick, out float high) { thick = high = 1f; return Vector3.zero; }
        internal virtual int TreeNear(Vector3 p, float least, float most) => -1;
        internal virtual int TreeAny(Vector3 p, float most) => -1;
        internal virtual void TreeFell(int i, bool felled) { }
        internal virtual void TreesBack() { }
        internal virtual void TreesFelled(List<int> into, int most) { }
        internal virtual GameObject TreeLook(int i) => null;
        internal virtual void TreeLean(int i, float side, float deg) { }
        internal virtual void ShakeTrees(Vector3 p, float much) { }
        /// <summary>A shape without shadows or probes.</summary>
        internal virtual GameObject Look(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r.sharedMaterial = mat;
            return go;
        }

        // the camp
        internal virtual bool CampUp => false;
        internal virtual int CampWanted => 0;
        internal virtual int CampChoice => 0;
        internal virtual void CampChoose(int i) => Maps.Need();
        internal virtual string CampStatus => Maps.Missing;
        internal virtual bool CampLookOnly => false;
        internal virtual void CampSetLook(bool on) => Maps.Need();
        internal virtual string CampLookStatus => "";

        // Utgard
        internal virtual int UtgardWanted => 0;
        internal virtual void UtgardChoose(int i) => Maps.Need();
        internal virtual string UtgardStatus => Maps.Missing;
        internal virtual bool UtgardLookOnly => false;
        internal virtual void UtgardSetLook(bool on) => Maps.Need();
        internal virtual string UtgardLookStatus => "";

        // the new look of Shiganshina and Crystal Caverns
        internal virtual bool TownLook => false;
        internal virtual void TownSetLook(bool on) => Maps.Need();
        internal virtual string TownStatus => Maps.Missing;
        internal virtual bool CaveLook => false;
        internal virtual void CaveSetLook(bool on) => Maps.Need();
        internal virtual string CaveStatus => Maps.Missing;
        internal virtual bool HasWall => false;
        internal virtual void Lay(Vector3 p, Vector3 n, out Vector2 uv, out Vector4 along) { uv = Vector2.zero; along = Vector4.zero; }
        internal virtual Color Tint(Vector3 p, Vector3 n) => Color.white;
        internal virtual bool Dress(GameObject piece) => false;
        internal virtual void Watch() { }

        // the new and the old Shiganshina
        internal virtual int TownWhich => 0;
        internal virtual void TownMapSet(bool on) => Maps.Need();
        internal virtual void TownOldSet(bool on) => Maps.Need();
        internal virtual string TownMapStatus => Maps.Missing;
        internal virtual string TownOldStatus => Maps.Missing;
        internal virtual bool TownOldHere => false;
        internal virtual bool OldTitansWanted => false;
        internal virtual bool OldTitansNow => false;
        internal virtual void SetOldTitans(bool on) => Maps.Need();
        internal virtual string OldTitansStatus => "";
        internal virtual bool OldTitan(out Vector3 at) { at = Vector3.zero; return false; }
    }

    /// <summary>Deep Caverns. Doggo Maps from 1.85.0 on puts these in when it starts; an older one does not know them, and then they stay empty and the menu does not offer it.
    /// They are not in MapsApi, because a new Doggo Maps must also start with a DoggoLeveling that is older than this.</summary>
    internal static class DeepCaves
    {
        internal static Func<int> Which;                         // 0 off, 1 Deep Caverns, 2 Ember Caverns: in a server the host's choice
        internal static Action<int> Choose;
        internal static Func<string> Status;
        internal static Func<bool> Stands;                       // is it there now
        internal static Func<bool> Blue;                         // the old map in blue crystal, for me alone. Doggo Maps from 1.86.0 on
        internal static Action<bool> SetBlue;
        internal static Func<string> SayBlue;
        internal static bool IsBlue => Blue != null && Blue();
        internal static void PutBlue(bool on) { if (SetBlue != null) SetBlue(on); else if (Can) Plugin.Say("Blue crystals need a newer Doggo Maps. " + Updater.MapsStatus(), true); else Maps.Need(); }
        internal static string BlueText() => SayBlue != null ? SayBlue() : Maps.Here ? "This needs a newer Doggo Maps." : Maps.Missing;
        internal static bool Can => Which != null && Choose != null && Status != null && Stands != null;
        internal static bool On => Can && Which() == 1;
        internal static bool Ember => Can && Which() == 2;
        /// <summary>A Doggo Maps before 1.86.0 has no Ember Caverns.</summary>
        internal static bool CanEmber => Can && !Updater.Newer("1.86.0", Maps.Version);
        internal static void SetEmber(bool on) { if (CanEmber) Choose(on ? 2 : 0); else if (Can) Plugin.Say("Ember Caverns need a newer Doggo Maps. " + Updater.MapsStatus(), true); else Maps.Need(); }
        internal static string SayEmber() => Can && !CanEmber ? "This needs a newer Doggo Maps." : Can && Which() == 1 ? "Off." : Say();
        internal static bool Here => Can && Stands();
        internal static void Set(bool on) { if (Can) Choose(on ? 1 : 0); else Maps.Need(); }
        internal static string Say() => Can ? Status() : Maps.Here ? "This needs a newer Doggo Maps." : Maps.Missing;
        internal static void Clear() { Which = null; Choose = null; Status = null; Stands = null; Blue = null; SetBlue = null; SayBlue = null; }
    }

    internal static class Maps
    {
        /// <summary>The oldest Doggo Maps that this version can work with.</summary>
        internal const string Needs = "1.87.0";
        internal static string Version = "";                     // which one is here, or ""
        private static Assembly from;
        private static float next;
        private static string told = "";

        internal static bool Here => Version != "";
        internal static string Missing => "This map needs Doggo Maps. " + Updater.MapsStatus();
        internal static void Need() => Plugin.Say("This needs Doggo Maps. " + Updater.MapsStatus(), true);

        /// <summary>Before the menu is made, with or without the maps.</summary>
        internal static void Init() => Forest.Limit = Plugin.Cfg.Bind("Maps", "BetterTitanForestTitans", 24, new ConfigDescription("Better Titan Forest: how many titans there are at once. The game's own limit is 12.", new AcceptableValueRange<int>(12, 40)));

        /// <summary>Doggo Maps is here: it was in the plugins folder, or Updater.cs has just fetched it. False: this one is too old, or there is one already.</summary>
        internal static bool Begin(MapsApi api, string version)
        {
            if (Here) return false;
            if (Updater.Newer(Needs, version)) { AoQShared.Safe.Log?.LogWarning("Doggo Maps " + version + " is too old for this version, it needs " + Needs); return false; }
            from = api.GetType().Assembly;
            Version = version;
            MapsApi.Now = api;
            AoQShared.Safe.Log?.LogInfo("Doggo Maps " + version + " is here");
            return true;
        }
        /// <summary>It could not start after all.</summary>
        internal static void Fail(Exception e) { MapsApi.Now = new MapsApi(); DeepCaves.Clear(); Version = ""; from = null; AoQShared.Safe.Log?.LogError("Doggo Maps could not start: " + e); }

        /// <summary>A file inside this mod, or inside Doggo Maps.</summary>
        internal static Stream Open(string name) => typeof(Maps).Assembly.GetManifestResourceStream(name) ?? from?.GetManifestResourceStream(name) ?? Parts.Open(name);

        /// <summary>The host has switched on a map that I don't have: say it once for each server.</summary>
        internal static void Tick()
        {
            if (Here || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 3f;
            if (!PhotonNetwork.InRoom) { told = ""; return; }
            string room = PhotonNetwork.CurrentRoom.Name;
            if (told == room) return;
            foreach (var k in new[] { "dgForest", "dgCamp", "dgUtgard", "dgTown", "dgCave", "dgDeep" })
                if (Link.Room(k) is int n && n > 0) { told = room; Plugin.Say("This server uses Doggo Maps and you don't have it, so your map looks different. " + Updater.MapsStatus(), true); return; }
        }
    }

    // ---- the maps, the way the rest of the mod sees them ----

    internal static class Forest
    {
        private static MapsApi M => MapsApi.Now;
        internal static ConfigEntry<int> Limit;                  // titans at once
        internal static bool Mine => !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;
        internal static void Tick() { Maps.Tick(); M.ForestTick(); }
        internal static void Clear() => M.Clear();
        internal static void Again() => M.Again();
        internal static IEnumerable<string> Pictures(bool wood, bool camp, bool keep, bool none) => M.Pictures(wood, camp, keep, none);
        internal static bool Wanted() => M.ForestWanted;
        internal static void Set(bool on) => M.ForestSet(on);
        internal static bool LookOnly() => M.ForestLookOnly;
        internal static void SetLook(bool on) => M.ForestSetLook(on);
        internal static string LookStatus() => M.ForestLookStatus;
        internal static string Status() => M.ForestStatus;
        internal static bool Whole => M.Whole;
        internal static bool Here => M.ForestHere;
        internal static Vector3 Around(Vector3 p, Vector3 goal, float wide, float step) => M.Around(p, goal, wide, step);
        internal static Vector3 Free(Vector3 p, float wide) => M.Around(p, p, wide, 0f);
        internal static bool Touches(Vector3 p, float wide) => Free(p, wide) != p;
        internal static bool Giant(out Vector3 at, out float yaw) => M.Giant(out at, out yaw);
        internal static bool TreeIs(int i) => M.TreeIs(i);
        internal static bool TreeStands(int i) => M.TreeStands(i);
        internal static float TreeYaw(int i) => M.TreeYaw(i);
        internal static Vector3 Tree(int i, out float thick, out float high) => M.Tree(i, out thick, out high);
        internal static Vector3 Tree(int i) => M.Tree(i, out _, out _);
        internal static int TreeNear(Vector3 p, float least, float most) => M.TreeNear(p, least, most);
        internal static int TreeAny(Vector3 p, float most) => M.TreeAny(p, most);
        internal static void TreeFell(int i, bool felled) => M.TreeFell(i, felled);
        internal static void TreesBack() => M.TreesBack();
        internal static void TreesFelled(List<int> into, int most) => M.TreesFelled(into, most);
        internal static GameObject TreeLook(int i) => M.TreeLook(i);
        internal static void TreeLean(int i, float side, float deg) => M.TreeLean(i, side, deg);
        internal static void ShakeTrees(Vector3 p, float much) => M.ShakeTrees(p, much);
        internal static GameObject Look(string name, Transform parent, Mesh mesh, Material mat) => M.Look(name, parent, mesh, mat);

        internal static byte[] Bytes(string name)
        {
            using (var s = Maps.Open(name))
            {
                if (s == null) return null;
                var b = new byte[s.Length];
                int at = 0;
                while (at < b.Length) { int n = s.Read(b, at, b.Length - at); if (n <= 0) break; at += n; }
                return b;
            }
        }
        internal static Texture2D Picture(string name)
        {
            var t = Preload.Take(name, false);
            if (t != null) { t.wrapMode = TextureWrapMode.Repeat; t.hideFlags = HideFlags.HideAndDontSave; t.anisoLevel = 4; return t; }
            var b = Bytes(name);
            if (b == null) return null;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "DoggoLeveling_" + name, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave, anisoLevel = 4 };
            if (!t.LoadImage(b, false)) return null;
            Preload.Keep(name, t, false);
            t.Apply(false, true);
            return t;
        }
        /// <summary>One plain colour, for birds and other small things.</summary>
        internal static Material Tinted(Color c)
        {
            var m = Air.Plain("Unlit/Color", null, -1);
            if (m != null) m.color = new Color(c.r * 0.39f, c.g * 0.36f, c.b * 0.27f);
            return m;
        }

        internal static class Camp
        {
            internal static readonly string[] Sizes = { "Off", "On" };
            internal static bool Up => M.CampUp;
            internal static int Wanted() => M.CampWanted;
            internal static int Choice() => M.CampChoice > 0 ? 1 : 0;
            internal static void Choose(int i) => M.CampChoose(i > 0 ? 2 : 0);
            private static bool grown;
            /// <summary>The small camp is gone: who had it gets the whole one.</summary>
            internal static void Grow() { if (grown || M.CampChoice == 0) return; if (M.CampChoice == 1) { if (!Games.Host) return; M.CampChoose(2); } grown = true; }
            internal static string Status() => M.CampStatus;
            internal static bool LookOnly() => M.CampLookOnly;
            internal static void SetLook(bool on) => M.CampSetLook(on);
            internal static string LookStatus() => M.CampLookStatus;
        }
        internal static class Utgard
        {
            internal static readonly string[] Sizes = { "Off", "The old keep", "Greywatch" };
            internal static int Wanted() => M.UtgardWanted;
            internal static int Choice() => M.UtgardWanted;
            internal static void Choose(int i) => M.UtgardChoose(i);
            internal static string Status() => M.UtgardStatus;
            internal static bool LookOnly() => M.UtgardLookOnly;
            internal static void SetLook(bool on) => M.UtgardSetLook(on);
            internal static string LookStatus() => M.UtgardLookStatus;
        }
    }

    internal static class Town
    {
        private static MapsApi M => MapsApi.Now;
        internal static void Tick() { M.TownTick(); Forest.Camp.Grow(); }
        internal static bool Look() => M.TownLook;
        internal static void SetLook(bool on) => M.TownSetLook(on);
        internal static string Status() => M.TownStatus;
        internal static bool CaveLook() => M.CaveLook;
        internal static void SetCaveLook(bool on) => M.CaveSetLook(on);
        internal static string CaveStatus() => M.CaveStatus;
        internal static bool HasWall => M.HasWall;
        internal static void Lay(Vector3 p, Vector3 n, out Vector2 uv, out Vector4 along) => M.Lay(p, n, out uv, out along);
        internal static Color Tint(Vector3 p, Vector3 n) => M.Tint(p, n);
        internal static bool Dress(GameObject piece) => M.Dress(piece);
        internal static void Watch() => M.Watch();
    }

    internal static class TownMap
    {
        private static MapsApi M => MapsApi.Now;
        internal static void Tick() { M.TownMapTick(); Ways.Gates(); }
        internal static int Which => M.TownWhich;
        internal static bool Wanted => M.TownWhich == 1;
        internal static bool OldWanted => M.TownWhich == 2;
        internal static void Set(bool on) => M.TownMapSet(on);
        internal static void SetOld(bool on) => M.TownOldSet(on);
        internal static string Status() => M.TownMapStatus;
        internal static string OldStatus() => M.TownOldStatus;
        internal static bool OldHere => M.TownOldHere;
        internal static bool OldTitansWanted => M.OldTitansWanted;
        internal static bool OldTitansNow => M.OldTitansNow;
        internal static void SetOldTitans(bool on) => M.SetOldTitans(on);
        internal static string OldTitansStatus() => M.OldTitansStatus;
        internal static bool OldTitan(out Vector3 at) => M.OldTitan(out at);
    }
}
