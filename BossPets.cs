// The small bosses that follow you as pets. Each of our bosses that you beat 5 times on hard sends you one: free, never for coins. They only look nice, like the others.
// Their shapes and steps are in art/bosspets.pak, made from the bosses themselves by tools/bosspets.py of the Quest version: one shape of less than 3,000 triangles each,
// 8 pictures of its walk and 4 of how it stands, and what is between two of them is worked out here. The same as the second half of pets.c of the Quest version.
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class BossPets
    {
        internal const int Need = 5;
        private const float Near = 25f;                  // further away it stands still
        // In the order of the bosses. A player's choice is saved as the place in the list of pets, so only add at the end.
        private static readonly string[] names = { "Mini Frost Titan", "Mini Mountain Titan", "Mini Monkey King", "Mini Storm Roc", "Mini Sand Wyrm", "Mini Widow Queen", "Mini Kraken", "Mini Ember Wyvern", "Mini Golem", "Mini Samurai", "Mini Ripper", "Mini Lumberjack",
            "Mini Captain Rusk", "Mini Beast Titan", "Mini Attack Titan", "Mini Jaw Titan", "Mini Colossal Titan", "Mini Rod Reiss", "Mini Ymir", "Mini Eren Founder" };

        /// <summary>His picture on the board.</summary>
        internal static string Face(Pet p) => p.Boss == "widow" ? "spider" : p.Boss == "ember" ? "dragon" : p.Boss == "ape" ? "beast" : p.Boss == "eren" ? "attack" : p.Boss;

        private sealed class Shape { internal int From, Points, Corners, Wide, High; internal float Size; internal bool Flies; internal Vector3[][] At, N; internal Vector2[] Uv; internal int[] Tris; internal Material Paint; }
        private static readonly Dictionary<string, Shape> shapes = new Dictionary<string, Shape>();
        private static byte[] file;
        private static int walk, idle;

        internal static int Wins(Pet p) => Progress.Get("hard_" + p.Boss);
        internal static string How(Pet p) => $"Beat it {Need} times on hard: {Mathf.Min(Wins(p), Need)} of {Need}";

        /// <summary>The last of them was just beaten on hard.</summary>
        internal static void Beaten(string boss)
        {
            int n = Progress.Get("hard_" + boss);
            var pet = Array.Find(Pets.All, p => p.Boss == boss);
            if (pet != null && n == Need) Plugin.Show($"{Need} times on hard! The {pet.Name} is yours. Call it in the menu: Pets", true);
        }

        internal static void AddTo(List<Pet> l)
        {
            file = Forest.Bytes("bosspets.pak");
            if (file == null || file.Length < 16 || file[0] != 'B' || file[3] != '1') { file = null; return; }
            int n = BitConverter.ToInt32(file, 4), p = 16;
            walk = BitConverter.ToInt32(file, 8); idle = BitConverter.ToInt32(file, 12);
            for (int i = 0; i < n; i++)
            {
                string id = System.Text.Encoding.ASCII.GetString(file, p, 16).TrimEnd('\0');
                var s = shapes[id] = new Shape { Flies = file[p + 16] == 'f', Points = BitConverter.ToInt32(file, p + 20), Corners = BitConverter.ToInt32(file, p + 24), Wide = BitConverter.ToInt32(file, p + 28), High = BitConverter.ToInt32(file, p + 32), Size = BitConverter.ToSingle(file, p + 36), From = p + 40 };
                p = s.From + s.Points * 4 + s.Corners * 2 + (walk + idle) * s.Points * 9 + 768 + s.Wide * s.High;
                p = (p + 3) & ~3;
            }
            for (int i = 0; i < Records.Stats.Length && i < names.Length; i++)
                if (shapes.TryGetValue(Records.Stats[i], out var s)) l.Add(new Pet { Id = "boss_" + Records.Stats[i], Name = names[i], Moves = s.Flies ? "fly" : "walk", Boss = Records.Stats[i] });
        }

        private static Shape Of(Pet pet)
        {
            if (!shapes.TryGetValue(pet.Boss, out var s) || s.At != null) return s;
            int p = s.From, n = s.Points;
            s.Uv = new Vector2[n];
            for (int i = 0; i < n; i++, p += 4) s.Uv[i] = new Vector2(BitConverter.ToUInt16(file, p) / 65535f, BitConverter.ToUInt16(file, p + 2) / 65535f);
            s.Tris = new int[s.Corners];
            for (int i = 0; i < s.Corners; i++, p += 2) s.Tris[i] = BitConverter.ToUInt16(file, p);
            var at = new Vector3[walk + idle][]; s.N = new Vector3[walk + idle][];
            float k = s.Size / 32767f;
            for (int f = 0; f < at.Length; f++)
            {
                var a = at[f] = new Vector3[n]; var b = s.N[f] = new Vector3[n];
                for (int i = 0; i < n; i++, p += 6) a[i] = new Vector3(BitConverter.ToInt16(file, p) * k, BitConverter.ToInt16(file, p + 2) * k, BitConverter.ToInt16(file, p + 4) * k);
                for (int i = 0; i < n; i++, p += 3) b[i] = new Vector3((sbyte)file[p] / 127f, (sbyte)file[p + 1] / 127f, (sbyte)file[p + 2] / 127f);
            }
            s.At = at;
            return s;
        }

        /// <summary>On the game's plain handle material, like all pets. Null = not ready yet.</summary>
        internal static Material Paint(Pet pet)
        {
            if (!shapes.TryGetValue(pet.Boss, out var s)) return null;
            if (s.Paint != null) return s.Paint;
            var rig = Object.FindObjectOfType<Cosmetics>();
            if (rig == null || rig.handleMat == null || rig.handleMat.Length < 2 || rig.handleMat[1] == null) return null;
            int p = s.From + s.Points * 4 + s.Corners * 2 + (walk + idle) * s.Points * 9, n = s.Wide * s.High;
            var px = new Color32[n];
            for (int i = 0; i < n; i++) { int c = p + file[p + 768 + i] * 3; px[i] = new Color32(file[c], file[c + 1], file[c + 2], 255); }
            var t = new Texture2D(s.Wide, s.High, TextureFormat.RGBA32, true) { name = "DoggoLeveling_" + pet.Id, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px); t.Apply(true, true);
            var mat = new Material(rig.handleMat[1]) { name = "DoggoLeveling_Pet_" + pet.Id, hideFlags = HideFlags.HideAndDontSave };
            foreach (var w in new[] { "_MainTex", "_BaseMap" }) if (mat.HasProperty(w)) { mat.SetTexture(w, t); mat.SetTextureOffset(w, Vector2.zero); mat.SetTextureScale(w, Vector2.one); }
            foreach (var w in new[] { "_Color", "_BaseColor" }) if (mat.HasProperty(w)) mat.SetColor(w, Sky.Soft);
            return s.Paint = mat;
        }
        /// <summary>These and the paint of the small bosses.</summary>
        internal static IEnumerable<Material> With(IEnumerable<Material> others) { foreach (var m in others) yield return m; foreach (var s in shapes.Values) if (s.Paint != null) yield return s.Paint; }

        internal static Body Make(Pet pet) { var s = Of(pet); return s == null || s.At == null ? null : new Body(s); }

        /// <summary>One of them that is there now.</summary>
        internal sealed class Body
        {
            internal readonly Mesh Mesh;
            private readonly Shape s; private readonly Vector3[] v, n; private float steps, breath, goes; private int skip;
            private static int count;
            internal Body(object shape)
            {
                s = (Shape)shape; v = (Vector3[])s.At[walk].Clone(); n = (Vector3[])s.N[walk].Clone(); skip = count++ & 1;
                Mesh = new Mesh { name = "DoggoLeveling_BossPet", hideFlags = HideFlags.HideAndDontSave };
                Mesh.MarkDynamic();
                Mesh.vertices = v; Mesh.normals = n; Mesh.uv = s.Uv; Mesh.triangles = s.Tris;
                Mesh.bounds = new Bounds(new Vector3(0f, s.Size * 0.5f, 0f), Vector3.one * s.Size * 2.4f);
            }
            internal void Drop() { if (Mesh != null) Object.Destroy(Mesh); }

            /// <summary>busy: how much it walks, 0 = it stands. pace: steps in a second, both feet.</summary>
            internal void Move(float busy, float pace, float dt, Vector3 owner, Vector3 at)
            {
                steps = Mathf.Repeat(steps + pace * dt, 1f); breath = Mathf.Repeat(breath + 0.4f * dt, 1f); goes = Mathf.Lerp(goes, busy, 1f - Mathf.Exp(-8f * dt));
                if ((Time.frameCount & 1) != skip) return;           // every second frame is enough
                var cam = PlayerManager.instance != null && PlayerManager.instance.centerEyeAnchor != null ? PlayerManager.instance.centerEyeAnchor.transform.position : owner;
                if ((cam - at).sqrMagnitude > Near * Near) return;
                float a = steps * walk, b = breath * idle; int a0 = (int)a % walk, a1 = (a0 + 1) % walk, b0 = (int)b % idle, b1 = (b0 + 1) % idle; a -= (int)a; b -= (int)b;
                float g = goes < 0.02f ? 0f : goes > 0.98f ? 1f : goes, k0 = g * (1f - a), k1 = g * a, k2 = (1f - g) * (1f - b), k3 = (1f - g) * b;
                Mix(v, s.At, a0, a1, walk + b0, walk + b1, k0, k1, k2, k3);
                Mix(n, s.N, a0, a1, walk + b0, walk + b1, k0, k1, k2, k3);
                Mesh.vertices = v; Mesh.normals = n;
            }
            private static void Mix(Vector3[] o, Vector3[][] f, int i0, int i1, int i2, int i3, float k0, float k1, float k2, float k3)
            {
                Vector3[] a = f[i0], b = f[i1], c = f[i2], d = f[i3];
                if (k2 + k3 <= 0f) { for (int i = 0; i < o.Length; i++) { o[i].x = a[i].x * k0 + b[i].x * k1; o[i].y = a[i].y * k0 + b[i].y * k1; o[i].z = a[i].z * k0 + b[i].z * k1; } return; }
                if (k0 + k1 <= 0f) { for (int i = 0; i < o.Length; i++) { o[i].x = c[i].x * k2 + d[i].x * k3; o[i].y = c[i].y * k2 + d[i].y * k3; o[i].z = c[i].z * k2 + d[i].z * k3; } return; }
                for (int i = 0; i < o.Length; i++) { o[i].x = a[i].x * k0 + b[i].x * k1 + c[i].x * k2 + d[i].x * k3; o[i].y = a[i].y * k0 + b[i].y * k1 + c[i].y * k2 + d[i].y * k3; o[i].z = a[i].z * k0 + b[i].z * k1 + c[i].z * k2 + d[i].z * k3; }
            }
        }
    }
}
