// Better bosses: the Armoured, the Female and the Warhammer Titan and the Beast Titan with rounder and richer bodies, new pictures and new weapons.
// Only how they look: bones, moves, hits and speed stay the game's own. The host switches it for everyone with the mod, and you can switch it on for yourself.
// Made from the models of Attack on Quest, with the permission of its makers. The same as looks.c of the Quest version.
using System;
using System.Collections.Generic;
using System.IO;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class BossLooks
    {
        private const string Key = "dgLooks";
        private const int BeastFirst = 6, Pictures = 12;     // the Beast Titan's five parts in the file; how many pictures there are

        private sealed class Part
        {
            internal string Name; internal int Points, Bones, Kind; internal bool Beast; internal int[] Paint;
            internal Vector3[] V, N; internal Vector2[] U; internal Vector4[] T; internal BoneWeight[] W; internal int[][] Tris; internal Matrix4x4[] Bind;
            internal string[] ShapeNames; internal Vector3[][] Shapes; internal Mesh Mesh;
        }
        private sealed class Was { internal SkinnedMeshRenderer R; internal MeshFilter F; internal Renderer Draw; internal Mesh Mesh; internal Material[] Mats; internal Bounds Box; }

        private static Part[] parts;
        private static bool broken;
        private static readonly Texture2D[] pics = new Texture2D[Pictures * 2];
        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        private static readonly List<Was> changed = new List<Was>();
        private static ConfigEntry<bool> all, mine;
        private static float next;
        private static bool shownOn;

        private static void Settings()
        {
            if (all != null) return;
            all = Plugin.Cfg.Bind("Bosses", "BetterBosses", true, "Better bosses: when you are the host, everyone with the mod sees the game's bosses with better bodies, pictures and weapons.");
            mine = Plugin.Cfg.Bind("Bosses", "BetterBossesForMe", false, "Better bosses for you alone, also when the host has them off.");
        }
        internal static bool Host => !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;
        internal static bool ForAll() { Settings(); return PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient ? Link.Room(Key) is int n && n == 1 : all.Value; }
        internal static bool ForMe() { Settings(); return mine.Value; }
        internal static bool On => !broken && (ForAll() || ForMe());
        internal static void SetAll(bool on)
        {
            Settings();
            if (!Host) { Plugin.Say("Only the host can switch this for everyone. You can use \"Only for me\"", true); return; }
            all.Value = on; next = 0f;
            Plugin.Say(on ? "Better bosses: on for everyone with the mod" : ForMe() ? "Better bosses: only for you now" : "Better bosses: off");
        }
        internal static void SetMine(bool on) { Settings(); mine.Value = on; next = 0f; Plugin.Say(on ? "Better bosses: on for you" : ForAll() ? "The host has them on, so you still see them" : "Better bosses: off"); }
        internal static string Status() => broken ? "boss.pak is missing from the mod." : !On ? "You see the game's own bosses." : ForAll() ? "On for everyone with the mod." : "On, only for you.";

        // ---- the file ----

        private static bool Read()
        {
            if (parts != null || broken) return parts != null;
            var b = Forest.Bytes("boss.pak");
            if (b == null || b.Length < 8 || b[0] != 'B' || b[3] != '2') { broken = true; return false; }
            using (var r = new BinaryReader(new MemoryStream(b)))
            {
                Vector3 V3() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                string Text(int n) { var s = System.Text.Encoding.ASCII.GetString(r.ReadBytes(n)); int z = s.IndexOf('\0'); return z < 0 ? s : s.Substring(0, z); }
                r.ReadInt32();
                var list = new Part[r.ReadInt32()];
                for (int i = 0; i < list.Length; i++)
                {
                    var p = list[i] = new Part { Name = Text(24), Points = r.ReadInt32(), Bones = r.ReadInt32(), Kind = r.ReadInt32() };
                    p.Beast = p.Kind == 1;                   // 0 = a body or weapon, 1 = the Beast Titan, 2 = a thing without bones: his spikes, the egg and its cord
                    int subs = r.ReadInt32(), n = r.ReadInt32(), shapes = r.ReadInt32();
                    p.Paint = new int[subs];
                    for (int k = 0; k < 4; k++) { int m = r.ReadInt32(); if (k < subs) p.Paint[k] = m; }
                    if (!p.Beast)
                    {
                        p.Bind = new Matrix4x4[p.Bones];
                        for (int k = 0; k < p.Bones; k++) { var m = Matrix4x4.identity; for (int a = 0; a < 3; a++) for (int c = 0; c < 4; c++) m[a, c] = r.ReadSingle(); p.Bind[k] = m; }
                    }
                    p.V = new Vector3[n]; p.N = new Vector3[n]; p.U = new Vector2[n]; p.T = new Vector4[n]; p.W = new BoneWeight[n];
                    for (int k = 0; k < n; k++)
                    {
                        p.V[k] = V3(); p.N[k] = V3(); p.U[k] = new Vector2(r.ReadSingle(), r.ReadSingle()); p.T[k] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        var w = new BoneWeight { boneIndex0 = r.ReadByte(), boneIndex1 = r.ReadByte(), boneIndex2 = r.ReadByte(), boneIndex3 = r.ReadByte() };
                        w.weight0 = r.ReadByte() / 255f; w.weight1 = r.ReadByte() / 255f; w.weight2 = r.ReadByte() / 255f; w.weight3 = r.ReadByte() / 255f; Weights.Sort(ref w);
                        p.W[k] = w;
                    }
                    p.Tris = new int[subs][];
                    for (int k = 0; k < subs; k++) { var t = p.Tris[k] = new int[r.ReadInt32()]; for (int j = 0; j < t.Length; j++) t[j] = r.ReadUInt16(); if (t.Length % 2 == 1) r.ReadUInt16(); }
                    p.ShapeNames = new string[shapes]; p.Shapes = new Vector3[shapes][];
                    for (int k = 0; k < shapes; k++) { p.ShapeNames[k] = Text(16); var d = p.Shapes[k] = new Vector3[n]; for (int j = r.ReadInt32(); j > 0; j--) { int at = r.ReadInt32(); d[at] = V3(); } }
                }
                parts = list;
            }
            return true;
        }

        /// <summary>The body of a part. bind: the bones of the Beast Titan, who has his own list.</summary>
        private static Mesh Body(Part p, Matrix4x4[] bind)
        {
            if (p.Mesh != null) return p.Mesh;
            var m = new Mesh { name = "DoggoLeveling_Better" + p.Name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = p.V; m.normals = p.N; m.uv = p.U; m.tangents = p.T;
            if (p.Beast || p.Bones > 0) { m.boneWeights = p.W; m.bindposes = p.Beast ? bind : p.Bind; }
            m.subMeshCount = p.Tris.Length;
            for (int k = 0; k < p.Tris.Length; k++) m.SetTriangles(p.Tris[k], k);
            for (int k = 0; k < p.Shapes.Length; k++) m.AddBlendShapeFrame(p.ShapeNames[k], 100f, p.Shapes[k], null, null);
            m.UploadMeshData(false);                         // the processor needs it too: without its own copy the weapon can't change its shape
            p.V = p.N = null; p.U = null; p.T = null; p.W = null; p.Tris = null; p.Shapes = null;
            return p.Mesh = m;
        }

        /// <summary>One of the pictures, packed small for the graphics card. Null = not yet: only one is made at a time, so the game never stops for it.</summary>
        private static Texture2D Pic(int i, bool bump)
        {
            int k = i * 2 + (bump ? 1 : 0);
            if (pics[k] != null) return pics[k];
            if (made) return null;
            made = true;
            string file = "boss_" + i + (bump ? "_n.jpg" : ".jpg");
            if (Preload.Busy(file)) return null;
            var t = Preload.Take(file, false);
            if (t != null) { t.wrapMode = TextureWrapMode.Repeat; t.hideFlags = HideFlags.HideAndDontSave; t.anisoLevel = 4; return pics[k] = t; }
            var b = Forest.Bytes(file);
            if (b == null) { broken = true; return null; }
            t = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = "DoggoLeveling_boss" + k, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave, anisoLevel = 4 };
            if (!t.LoadImage(b, false)) { broken = true; return null; }
            t.Compress(true);
            Preload.Keep(file, t, false);
            t.Apply(false, true);
            return pics[k] = t;
        }
        /// <summary>While you play and no boss is there: one more picture gets ready. Only those that were unpacked once before, because that would be felt.</summary>
        internal static void Warm()
        {
            if (!On) return;
            for (int k = 0; k < pics.Length; k++)
            {
                if (pics[k] != null) continue;
                string file = "boss_" + k / 2 + (k % 2 == 1 ? "_n.jpg" : ".jpg");
                if (!Preload.Has(file)) continue;
                if (!Preload.Asked(file)) { Preload.Ask(new[] { file }); return; }
                made = false;
                Pic(k / 2, k % 2 == 1);
                return;
            }
        }
        private static bool made;

        private static float Shine(int i) => i == 5 ? 0.55f : i == 10 ? 0.62f : i == 11 ? 0.75f : i == 3 || i == 4 ? 0.42f : i >= 6 ? 0.3f : 0.32f;
        private static Material Paint(int i, Material like)
        {
            string key = i + "/" + (like != null && like.shader != null ? like.shader.name : "");
            if (mats.TryGetValue(key, out var m) && m != null) return m;
            var t = Pic(i, false); var b = t != null ? Pic(i, true) : null;
            if (t == null || b == null) return null;
            var sh = Shader.Find("Standard");
            m = sh != null ? new Material(sh) : like != null ? new Material(like) : null;
            if (m == null) return null;
            m.name = "DoggoLeveling_Boss" + i; m.hideFlags = HideFlags.HideAndDontSave;
            foreach (var p in new[] { "_MainTex", "_BaseMap" }) if (m.HasProperty(p)) { m.SetTexture(p, t); m.SetTextureOffset(p, Vector2.zero); m.SetTextureScale(p, Vector2.one); }
            foreach (var p in new[] { "_Color", "_BaseColor" }) if (m.HasProperty(p)) m.SetColor(p, Color.white);
            if (m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", b); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Glossiness", Shine(i)); m.SetFloat("_Metallic", 0f);
            return mats[key] = m;
        }

        // ---- the game's own bosses ----

        private static bool Better(SkinnedMeshRenderer r)
        {
            var old = r.sharedMesh;
            if (old == null) return true;
            Part p = null;
            foreach (var q in parts) if (q.Kind == 0 && q.Points == old.vertexCount && q.Name == old.name) p = q;
            if (p == null || p.Bones > 0 && r.bones.Length != p.Bones) return true;
            var was = r.sharedMaterials;
            var l = new Material[p.Paint.Length];
            for (int i = 0; i < l.Length; i++) if ((l[i] = Paint(p.Paint[i], was.Length > 0 ? was[0] : null)) == null) return false;
            var weights = new float[old.blendShapeCount];
            for (int i = 0; i < weights.Length; i++) weights[i] = r.GetBlendShapeWeight(i);
            changed.Add(new Was { R = r, Draw = r, Mesh = old, Mats = was, Box = r.localBounds });
            var box = r.localBounds;
            r.sharedMesh = Body(p, null); r.sharedMaterials = l; r.localBounds = box;
            for (int i = 0; i < weights.Length && i < r.sharedMesh.blendShapeCount; i++) r.SetBlendShapeWeight(i, weights[i]);
            return true;
        }
        /// <summary>The Warhammer Titan's spikes, his egg and its cord. Also those that are not to be seen right now, so they are ready when he needs them.</summary>
        private static bool Things(Transform root)
        {
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var old = f.sharedMesh; var draw = f.GetComponent<MeshRenderer>();
                if (old == null || draw == null) continue;
                Part p = null;
                foreach (var q in parts) if (q.Kind == 2 && q.Points == old.vertexCount && q.Name == old.name) p = q;
                if (p == null) continue;
                var was = draw.sharedMaterials;
                var l = new Material[p.Paint.Length];
                for (int i = 0; i < l.Length; i++) if ((l[i] = Paint(p.Paint[i], was.Length > 0 ? was[0] : null)) == null) return false;
                changed.Add(new Was { F = f, Draw = draw, Mesh = old, Mats = was });
                f.sharedMesh = Body(p, null); draw.sharedMaterials = l;
            }
            return true;
        }
        private static void Back()
        {
            foreach (var w in changed)
            {
                if (w.F != null) { w.F.sharedMesh = w.Mesh; if (w.Draw != null) w.Draw.sharedMaterials = w.Mats; continue; }
                if (w.R == null) continue;
                var weights = new float[w.R.sharedMesh != null ? w.R.sharedMesh.blendShapeCount : 0];
                for (int i = 0; i < weights.Length; i++) weights[i] = w.R.GetBlendShapeWeight(i);
                w.R.sharedMesh = w.Mesh; w.R.sharedMaterials = w.Mats; w.R.localBounds = w.Box;
                for (int i = 0; i < weights.Length && i < w.Mesh.blendShapeCount; i++) w.R.SetBlendShapeWeight(i, weights[i]);
            }
            changed.Clear();
        }

        // ---- the Beast Titan, who comes from this mod ----

        /// <summary>His five parts. False = not ready, or switched off: then he looks as always.</summary>
        internal static bool Beast(int part, Matrix4x4[] bind, out Mesh mesh, out Material[] paint)
        {
            mesh = null; paint = null;
            if (!On || !Read()) return false;
            var p = parts[BeastFirst + part];
            paint = new Material[p.Paint.Length];
            for (int i = 0; i < paint.Length; i++) if ((paint[i] = Paint(p.Paint[i], null)) == null) return false;
            mesh = Body(p, bind);
            return true;
        }
        internal static bool BeastReady() { if (!On || !Read()) return false; for (int i = 6; i < 10; i++) if (Paint(i, null) == null) return false; return true; }

        // ---- his spikes: dust where they come out of the ground, splinters when the cocoon breaks ----

        private sealed class Spike { internal Transform T; internal float Size; }
        private static readonly List<Spike> spikes = new List<Spike>();
        private static void Spikes(Component w)
        {
            spikes.RemoveAll(s => s.T == null);
            var f = Safe.Field(w.GetType(), "_damageSpikes");
            var all = f != null ? f.GetValue(w) as Transform : null;
            if (all == null) return;
            foreach (Transform t in all)
            {
                if (!t.name.StartsWith("Spike", StringComparison.Ordinal)) continue;
                bool had = false;
                foreach (var s in spikes) if (s.T == t) had = true;
                if (!had) spikes.Add(new Spike { T = t, Size = t.localScale.y });
            }
        }
        private static void Burst()
        {
            foreach (var s in spikes)
            {
                if (s.T == null) continue;
                float size = s.T.lossyScale.y, was = s.Size;
                s.Size = size;
                if (size > 1.2f && was <= 1.2f) { var p = s.T.position; p.y += 2.5f; Air.Dust(p, 5f); }
                else if (size < was - 0.05f && was > 8f && size <= 8f)
                    for (int i = 0; i < 3; i++) Bits.AddBit("iceshard", s.T.position + s.T.up * UnityEngine.Random.Range(4f, 14f), UnityEngine.Random.insideUnitSphere * 9f + Vector3.up * 4f, UnityEngine.Random.Range(1f, 1.8f), UnityEngine.Random.Range(0.5f, 1.3f), 0.05f, true);
            }
        }

        internal static void Tick()
        {
            made = false;
            if (spikes.Count > 0 && shownOn) Burst();
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.6f;
            if (PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient)
            {
                Settings();
                if (!(Link.Room(Key) is int told) || told != (all.Value ? 1 : 0)) PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { Key, all.Value ? 1 : 0 } });
            }
            bool on = On;
            if (!on) { if (shownOn) { Back(); shownOn = false; } return; }
            if (!Read()) return;
            shownOn = true;
            changed.RemoveAll(w => w.Draw == null);
            foreach (var w in Lists.Of<Prefabs.WarhammerTitan.Scripts.WarhammerController>(1.5f))
            {
                if (w == null) continue;
                Spikes(w);
                if (!Things(w.transform.root)) { next = Time.unscaledTime + 0.05f; return; }
            }
            foreach (var r in Lists.Of<SkinnedMeshRenderer>(1.5f))
                if (r != null && !Better(r)) { next = Time.unscaledTime + 0.05f; break; }          // the next picture in the next moment
        }
    }
    /// <summary>Unity takes the first of a corner's four bones when it counts fewer than four (the game's quality setting decides), so the strongest have to come first. Without this a part that hangs on a bone added later, like the Attack Titan's jaw, is not there.</summary>
    internal static class Weights
    {
        internal static void Sort(ref BoneWeight w)
        {
            var b = new[] { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 }; var x = new[] { w.weight0, w.weight1, w.weight2, w.weight3 };
            for (int a = 1; a < 4; a++) for (int k = a; k > 0 && x[k] > x[k - 1]; k--) { float t = x[k]; x[k] = x[k - 1]; x[k - 1] = t; int i = b[k]; b[k] = b[k - 1]; b[k - 1] = i; }
            w.boneIndex0 = b[0]; w.boneIndex1 = b[1]; w.boneIndex2 = b[2]; w.boneIndex3 = b[3]; w.weight0 = x[0]; w.weight1 = x[1]; w.weight2 = x[2]; w.weight3 = x[3];
        }
    }
}
