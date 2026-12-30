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
        internal sealed class Kind { internal string Id, Name, Text; internal int Price; internal Mesh Cloth, Extra; internal Vector2[] Flat; internal string Key => "own_cloak_" + Id; }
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
        internal static void Dress(SkinnedMeshRenderer r, int which, Look design = null)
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
            var paint = (design != null ? Wear.Fitted(design, which - 1, r.sharedMaterial) : null) ?? r.sharedMaterial;
            foreach (var s in o.Seen) if (s != null && s.sharedMaterial != paint) s.sharedMaterial = paint;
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
                    int bn = r.ReadInt32(), bt = r.ReadInt32();      // the back, which has the emblem on it
                    int[] corner = Ints(r, bn);
                    backT = Ints(r, bt);
                    backUv = new Vector2[bn];
                    for (int i = 0; i < bn; i++) backUv[i] = uv[corner[i]];
                    for (int k = 0; k < many && k < All.Length; k++) { var f = All[k].Flat = new Vector2[bn]; for (int i = 0; i < bn; i++) f[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); }
                }
            }
            return true;
        }
        // ---- every design painted again for every shape, so the emblem is never pulled, squeezed or cut off: the same as fit() in cloaks.py ----
        private static int[] backT;
        private static Vector2[] backUv;
        /// <summary>px: the design, w by h, from the bottom up. Works beside the game. For the shape: where each corner of its back lies on a flat emblem that is as big as there is room for.</summary>
        internal static Color32[] Fit(Color32[] px, int w, int h, int shape)
        {
            var flat = All[shape].Flat;
            var o = (Color32[])px.Clone();
            if (flat == null) return o;
            for (int t = 0; t + 2 < backT.Length; t += 3)
            {
                Vector2 a = Vector2.Scale(backUv[backT[t]], new Vector2(w, h)), b = Vector2.Scale(backUv[backT[t + 1]], new Vector2(w, h)), c = Vector2.Scale(backUv[backT[t + 2]], new Vector2(w, h));
                Vector2 fa = flat[backT[t]], fb = flat[backT[t + 1]], fc = flat[backT[t + 2]];
                float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
                if (Mathf.Abs(d) < 1e-6f) continue;
                int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - 2), x1 = Mathf.Min(w - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 2), y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(b.y, c.y)) - 2), y1 = Mathf.Min(h - 1, (int)Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + 2);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px_ = x + 0.5f, py = y + 0.5f, wa = ((b.y - c.y) * (px_ - c.x) + (c.x - b.x) * (py - c.y)) / d, wb = ((c.y - a.y) * (px_ - c.x) + (a.x - c.x) * (py - c.y)) / d, wc = 1f - wa - wb;
                        if (wa < -0.02f || wb < -0.02f || wc < -0.02f) continue;
                        float fx = fa.x * wa + fb.x * wb + fc.x * wc, fy = fa.y * wa + fb.y * wb + fc.y * wc, r = Mathf.Sqrt(fx * fx / (0.36f * 0.36f) + fy * fy / (0.265f * 0.265f));
                        if (r >= 2f) continue;
                        float s = Mathf.Clamp01(r - 1f), k = 1f - s * s * (3f - 2f * s), u = px_ / w, v = py / h;
                        u += (Mathf.Clamp(0.499f + fx, 0.01f, 0.99f) - u) * k;      // the emblem in the middle, and at the edges the cloth as it always was
                        v += (Mathf.Clamp(0.492f + fy, 0.02f, 0.77f) - v) * k;
                        float sx = Mathf.Clamp(u * w - 0.5f, 0f, w - 1.001f), sy = Mathf.Clamp(v * h - 0.5f, 0f, h - 1.001f);
                        int ix = (int)sx, iy = (int)sy, at = iy * w + ix;
                        o[y * w + x] = Color32.Lerp(Color32.Lerp(px[at], px[at + 1], sx - ix), Color32.Lerp(px[at + w], px[at + w + 1], sx - ix), sy - iy);
                    }
            }
            return o;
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
