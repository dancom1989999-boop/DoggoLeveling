// The shapes of the cloaks from the shop: art/cloaks.bin and cloaks.txt, made by quest/tools/cloaks.py. First you pick a shape, then what is on it (Wear.cs).
// The game's cloak is cloth that moves, tied to the 171 corners of its shape. Every shape here has the same corners in the same order, only somewhere else, so the cloth
// goes on moving and every design fits. Collars, shoulder plates and wings don't move: they are a second shape on top. Players with this mod see each other's.
using System;
using System.Collections.Generic;
using System.IO;
using AoQShared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Cloaks
    {
        internal sealed class Kind { internal string Id, Name, Text; internal int Price; internal Mesh Cloth, Extra; internal string Key => "own_cloak_" + Id; }
        internal static Kind[] All = new Kind[0];
        internal const string RoomKey = "dgCloak";

        internal static void Init()
        {
            var l = new List<Kind>();
            foreach (var line in Pics.Lines("cloaks.txt"))
            {
                var a = line.Split('|');
                if (a.Length >= 4 && line[0] != '#') l.Add(new Kind { Id = a[0], Name = a[1], Price = int.Parse(a[2]), Text = a[3] });
            }
            All = l.ToArray();
        }

        // ---- shop ----

        internal static bool Have(Kind k) => Progress.Get(k.Key) == 1;
        /// <summary>The one I wear, as its place in the list from 1 on. 0 = the game's own shape.</summary>
        internal static int Worn { get { int i = Progress.Get("wear_cloak"); return i > 0 && i <= All.Length && Have(All[i - 1]) ? i : 0; } }
        internal static string WornName => Worn > 0 ? All[Worn - 1].Name : "The game's own";
        internal static void Buy(Kind k)
        {
            if (Have(k) || !Progress.Spend(k.Price)) return;
            Progress.Unlock(k.Key);
            Sfx.Me("buy");
            Use(k);
        }
        internal static void Use(Kind k) { if (k == null) Progress.Put("wear_cloak", 0); else if (Have(k)) Progress.Put("wear_cloak", Array.IndexOf(All, k) + 1); Wear.Soon(); }

        // ---- putting it on ----

        private sealed class On { internal SkinnedMeshRenderer Rend; internal int Now; internal GameObject Copy; internal readonly List<Renderer> Seen = new List<Renderer>(); }
        private static readonly Dictionary<int, On> on = new Dictionary<int, On>();
        private static bool read;

        internal static void Clear() => on.Clear();

        /// <summary>which: from 1 on, 0 = as it was. What is on it comes from the game's own cloak, whatever that wears: a design of the shop, or one of the game's.</summary>
        internal static void Dress(SkinnedMeshRenderer r, int which)
        {
            if (r == null) return;
            int id = r.GetInstanceID();
            if (which < 0 || which > All.Length) which = 0;
            if (!on.TryGetValue(id, out var o)) { if (which == 0) return; on[id] = o = new On { Rend = r }; }
            if (which != o.Now || (which > 0 && o.Copy == null))
            {
                if (which > 0 && !Read()) return;
                if (o.Copy != null) { r.enabled = o.Seen[0] != null && o.Seen[0].enabled; Object.Destroy(o.Copy); }
                else if (o.Now > 0) r.enabled = true;
                o.Copy = null;
                o.Seen.Clear();
                o.Now = which;
                if (which > 0) Make(o, All[which - 1]);
            }
            if (o.Copy == null) return;
            // Who hides a player hides everything on them, also the copy. Only the game's own cloak may never come back next to it.
            if (r.enabled) { r.enabled = false; foreach (var s in o.Seen) if (s != null) s.enabled = true; }
            if (o.Copy.activeSelf != r.gameObject.activeSelf) o.Copy.SetActive(r.gameObject.activeSelf);
            foreach (var s in o.Seen) if (s != null && s.sharedMaterial != r.sharedMaterial) s.sharedMaterial = r.sharedMaterial;
        }

        /// <summary>The cloth only reads its shape when it wakes up, so this is a copy of the cloak that got its shape before it ever woke.</summary>
        private static void Make(On o, Kind k)
        {
            var from = o.Rend.gameObject;
            bool there = from.activeSelf, seen = o.Rend.enabled;
            if (there) from.SetActive(false);
            var go = o.Copy = Object.Instantiate(from, from.transform.parent, false);
            if (there) from.SetActive(true);
            go.name = "DoggoLeveling_Cloak";
            var r = go.GetComponent<SkinnedMeshRenderer>();
            r.sharedMesh = k.Cloth;
            r.localBounds = new Bounds(k.Cloth.bounds.center, k.Cloth.bounds.size * 1.6f);
            var filter = go.GetComponent<MeshFilter>();
            if (filter != null) filter.sharedMesh = k.Cloth;
            o.Seen.Add(r);
            if (k.Extra != null)
            {
                var e = new GameObject("DoggoLeveling_CloakExtra");
                e.transform.SetParent(go.transform, false);
                e.layer = go.layer;
                e.AddComponent<MeshFilter>().sharedMesh = k.Extra;
                o.Seen.Add(e.AddComponent<MeshRenderer>());
            }
            foreach (var s in o.Seen) s.enabled = seen;
            o.Rend.enabled = false;
            go.SetActive(there);
        }

        private static bool Read()
        {
            if (read) return All.Length > 0 && All[0].Cloth != null;
            read = true;
            using (var s = typeof(Cloaks).Assembly.GetManifestResourceStream("cloaks.bin"))
            {
                if (s == null) { Safe.Log.LogWarning("The shapes of the cloaks are missing from the mod"); return false; }
                using (var r = new BinaryReader(s))
                {
                    int many = r.ReadInt32(), vn = r.ReadInt32(), tn = r.ReadInt32();
                    Vector2[] uv = Two(r, vn);
                    int[] t = Ints(r, tn);
                    for (int k = 0; k < many && k < All.Length; k++)
                    {
                        All[k].Cloth = Make(All[k].Id, Three(r, vn), Small(r, vn), uv, t);
                        int en = r.ReadInt32(), et = r.ReadInt32();
                        if (en > 0) All[k].Extra = Make(All[k].Id + "_extra", Three(r, en), Small(r, en), Two(r, en), Ints(r, et));
                    }
                }
            }
            return true;
        }
        private static Vector3[] Three(BinaryReader r, int n) { var v = new Vector3[n]; for (int i = 0; i < n; i++) v[i] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * (1.25f / 32767f); return v; }
        private static Vector3[] Small(BinaryReader r, int n) { var v = new Vector3[n]; for (int i = 0; i < n; i++) v[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f; return v; }
        private static Vector2[] Two(BinaryReader r, int n) { var v = new Vector2[n]; for (int i = 0; i < n; i++) v[i] = new Vector2(r.ReadUInt16(), r.ReadUInt16()) / 65535f; return v; }
        private static int[] Ints(BinaryReader r, int n) { var v = new int[n]; for (int i = 0; i < n; i++) v[i] = r.ReadUInt16(); return v; }
        private static Mesh Make(string name, Vector3[] v, Vector3[] n, Vector2[] uv, int[] t)
        {
            var m = new Mesh { name = "DoggoLeveling_Cloak_" + name, hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = n, uv = uv, triangles = t };
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }
    }
}
