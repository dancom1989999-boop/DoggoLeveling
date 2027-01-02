// Better titans: the normal and abnormal titans and the crawlers with a rounder body, drawn skin, hair and faces of their own. Only how they look. The game's own body stays where it is, unseen: the game
// makes what you can hit and hook out of it, so nobody has an advantage or a disadvantage, and players with and without this can play together.
// The host switches it for everyone with the mod, and you can switch it on for yourself, like the better bosses. Made from the model of Attack on Quest, with the permission of its makers
// (quest/tools/titans). The same as titanlooks.c of the Quest version.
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
    internal static class TitanLooks
    {
        private const string Key = "dgTitanLooks";
        private static ConfigEntry<bool> all, mine;
        private static bool broken;
        private static Mesh[] lods;
        private static readonly string[] names = { "titan_body", "titan_hair", "titan_face1", "titan_face2", "titan_face3", "titan_face4", "titan_face5", "titan_body_n", "titan_hair_n", "titan_face_n", "titan_fat", "titan_fat_n" };
        private static readonly Texture2D[] pics = new Texture2D[12];
        private static readonly Material[] mats = new Material[8];       // body, hair, five faces, the body of a fat one

        private static void Settings()
        {
            if (all != null) return;
            all = Plugin.Cfg.Bind("Titans", "BetterTitans", true, "Better titans: when you are the host, everyone with the mod sees the normal titans and crawlers with better bodies, faces and hair. What you can hit stays the same.");
            mine = Plugin.Cfg.Bind("Titans", "BetterTitansForMe", false, "Better titans for you alone, also when the host has them off.");
        }
        internal static bool ForAll() { Settings(); return PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient ? Link.Room(Key) is int n && n == 1 : all.Value; }
        internal static bool ForMe() { Settings(); return mine.Value; }
        internal static bool On => !broken && (ForAll() || ForMe());
        internal static void SetAll(bool on)
        {
            Settings();
            if (!BossLooks.Host) { Plugin.Say("Only the host can switch this for everyone. You can use \"Only for me\"", true); return; }
            all.Value = on; next = 0f;
            Plugin.Say(on ? "Better titans: on for everyone with the mod" : ForMe() ? "Better titans: only for you now" : "Better titans: off");
        }
        internal static void SetMine(bool on) { Settings(); mine.Value = on; next = 0f; Plugin.Say(on ? "Better titans: on for you" : ForAll() ? "The host has them on, so you still see them" : "Better titans: off"); }
        internal static string Status() => broken ? "titan.pak is missing from the mod." : !On ? "You see the game's own titans." : ForAll() ? "On for everyone with the mod." : "On, only for you.";

        // ---- the files ----

        private static bool Read()
        {
            if (lods != null) return true;
            if (broken) return false;
            try
            {
                var b = Forest.Bytes("titan.pak");
                if (b == null || b.Length < 12 || b[0] != 'D' || b[1] != 'G' || b[2] != 'T' || b[3] != '1') { broken = true; return false; }
                using (var r = new BinaryReader(new MemoryStream(b)))
                {
                    r.ReadInt32();
                    int bones = r.ReadInt32(); var l = new Mesh[r.ReadInt32()]; var bind = new Matrix4x4[bones];
                    for (int k = 0; k < bones; k++) { var m = Matrix4x4.identity; for (int i = 0; i < 3; i++) for (int c = 0; c < 4; c++) m[i, c] = r.ReadSingle(); bind[k] = m; }
                    Vector3 V3() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < l.Length; i++)
                    {
                        int n = r.ReadInt32(); Vector3[] v = new Vector3[n], nn = new Vector3[n]; var u = new Vector2[n]; var t = new Vector4[n]; var w = new BoneWeight[n];
                        for (int k = 0; k < n; k++)
                        {
                            v[k] = V3(); nn[k] = V3(); u[k] = new Vector2(r.ReadSingle(), r.ReadSingle()); t[k] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                            w[k] = new BoneWeight { boneIndex0 = r.ReadByte(), boneIndex1 = r.ReadByte(), boneIndex2 = r.ReadByte(), boneIndex3 = r.ReadByte(), weight0 = r.ReadByte() / 255f, weight1 = r.ReadByte() / 255f, weight2 = r.ReadByte() / 255f, weight3 = r.ReadByte() / 255f };
                        }
                        var m = new Mesh { name = "DoggoLeveling_Titan" + i, hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = nn, uv = u, tangents = t, boneWeights = w, bindposes = bind, subMeshCount = 3 };
                        for (int k = 0; k < 3; k++) { var tr = new int[r.ReadInt32()]; for (int j = 0; j < tr.Length; j++) tr[j] = r.ReadUInt16(); if (tr.Length % 2 == 1) r.ReadUInt16(); m.SetTriangles(tr, k); }
                        foreach (var s in new[] { "Body", "Hair", "Head" }) { Vector3[] d = new Vector3[n], dn = new Vector3[n]; for (int k = 0; k < n; k++) { d[k] = V3(); dn[k] = V3(); } m.AddBlendShapeFrame(s, 100f, d, dn, null); }
                        m.UploadMeshData(true);
                        l[i] = m;
                    }
                    lods = l;
                }
                return true;
            }
            catch (Exception e) { broken = true; Safe.WarnOnce("titanpak", "better titans: " + e); return false; }
        }
        /// <summary>One more picture at a time, so the game never stops for them. False = not all of them are there yet.</summary>
        private static bool Pictures()
        {
            for (int k = 0; k < pics.Length; k++)
            {
                if (pics[k] != null) continue;
                string file = names[k] + ".jpg";
                if (Preload.Busy(file)) return false;
                var t = Preload.Take(file, false);
                if (t == null)
                {
                    var b = Forest.Bytes(file);
                    t = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = "DoggoLeveling_" + names[k] };
                    if (b == null || !t.LoadImage(b, false)) { broken = true; return false; }
                    t.Compress(true); Preload.Keep(file, t, false); t.Apply(false, true);
                }
                t.wrapMode = TextureWrapMode.Repeat; t.hideFlags = HideFlags.HideAndDontSave; t.anisoLevel = 4;
                pics[k] = t;
                return false;
            }
            if (mats[0] != null) return true;
            var sh = Shader.Find("Standard");
            if (sh == null) { broken = true; return false; }
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i] = new Material(sh) { name = "DoggoLeveling_Titan" + names[i], hideFlags = HideFlags.HideAndDontSave, mainTexture = pics[i == 7 ? 10 : i], color = Color.white };
                m.SetTexture("_BumpMap", pics[i == 7 ? 11 : 7 + Mathf.Min(i, 2)]); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_Glossiness", i == 1 ? 0.34f : 0.20f); m.SetFloat("_Metallic", 0f);
            }
            return true;
        }

        // ---- the titans ----

        private sealed class Body { internal Component T; internal SkinnedMeshRenderer Old, New; internal int Lod, Face = -1; internal bool Fat; internal float Next; internal Color Hair; }
        private static readonly List<Body> bodies = new List<Body>();
        private static readonly Dictionary<Type, System.Reflection.FieldInfo> fields = new Dictionary<Type, System.Reflection.FieldInfo>();
        private static MaterialPropertyBlock block;
        private static float next;
        private static bool shownOn;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private static SkinnedMeshRenderer Own(Component t)
        {
            var k = t.GetType();
            if (!fields.TryGetValue(k, out var f)) fields[k] = f = Safe.Field(k, "titanMesh");
            return Safe.Get<SkinnedMeshRenderer>(t, f);
        }
        /// <summary>The game's own body, and not one that this mod gave him, like that of the Smiling or the Mountain Titan.</summary>
        private static bool Plain(SkinnedMeshRenderer r) => r != null && r.sharedMesh != null && r.sharedMesh.name == "Titan" && r.sharedMesh.blendShapeCount == 3;

        private static void Add(Component t)
        {
            foreach (var b in bodies) if (b.T == t) return;
            var old = Own(t);
            if (!Plain(old) || old.bones.Length != 63 || old.forceRenderingOff) return;
            // Not under the titan: the game looks there for bodies when it makes what you can hit
            var go = new GameObject("DoggoLeveling_TitanBody") { layer = old.gameObject.layer, hideFlags = HideFlags.DontSave };
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = lods[lods.Length - 1]; r.bones = old.bones; r.rootBone = old.rootBone; r.localBounds = old.localBounds;
            r.shadowCastingMode = old.shadowCastingMode; r.receiveShadows = old.receiveShadows; r.lightProbeUsage = old.lightProbeUsage; r.updateWhenOffscreen = false; r.enabled = false;
            var n = new Body { T = t, Old = old, New = r, Lod = lods.Length - 1 };
            bodies.Add(n);
            Dress(n);
        }
        private static void Remove(Body b) { if (b.New != null) Object.Destroy(b.New.gameObject); if (b.Old != null) b.Old.forceRenderingOff = false; }

        /// <summary>His shape, his hair and his face are those the game gave him.</summary>
        private static void Dress(Body b)
        {
            b.Next = Time.time + 0.25f + UnityEngine.Random.value * 0.1f;
            for (int i = 0; i < 3; i++) { float w = b.Old.GetBlendShapeWeight(i); if (b.New.GetBlendShapeWeight(i) != w) b.New.SetBlendShapeWeight(i, w); }
            var was = b.Old.sharedMaterials;
            if (was.Length < 3 || was[0] == null || was[2] == null) return;
            int face = 0; var t = was[2].mainTexture;
            if (t != null && t.name.StartsWith("TitanFace", StringComparison.Ordinal) && t.name.Length > 9) face = Mathf.Clamp(t.name[9] - '1', 0, 4);
            bool fat = b.Old.GetBlendShapeWeight(0) >= 40f;      // no abs on a fat one
            if (face != b.Face || fat != b.Fat) { b.Face = face; b.Fat = fat; b.New.sharedMaterials = new[] { mats[1], mats[fat ? 7 : 0], mats[2 + face] }; b.Hair = Color.clear; }
            var hair = was[0].color;
            if (hair == b.Hair) return;
            b.Hair = hair;
            if (block == null) block = new MaterialPropertyBlock();
            block.Clear(); block.SetColor(ColorId, new Color(Mathf.Min(1f, hair.r * 1.3f + 0.02f), Mathf.Min(1f, hair.g * 1.3f + 0.02f), Mathf.Min(1f, hair.b * 1.3f + 0.02f), 1f)); b.New.SetPropertyBlock(block, 0);
        }

        internal static void Tick()
        {
            for (int i = bodies.Count - 1; i >= 0; i--)
            {
                var b = bodies[i];
                if (b.T == null || b.Old == null || b.New == null || !Plain(b.Old)) { Remove(b); bodies.RemoveAt(i); continue; }
                bool see = b.Old.enabled && b.Old.gameObject.activeInHierarchy && !Titans.Hidden;
                if (b.New.enabled != see) b.New.enabled = see;
                if (!b.Old.forceRenderingOff) b.Old.forceRenderingOff = true;
                if (!see || Time.time < b.Next) continue;
                Dress(b);
                var pm = PlayerManager.instance;
                if (pm == null || pm.centerEyeAnchor == null || lods.Length < 2) continue;
                float far = Vector3.Distance(pm.centerEyeAnchor.transform.position, b.Old.transform.position);
                int lod = far < (b.Lod == 0 ? 110f : 95f) ? 0 : 1;
                if (lod == b.Lod) continue;
                b.Lod = lod; var box = b.New.localBounds; b.New.sharedMesh = lods[lod]; b.New.localBounds = box;
                for (int k = 0; k < 3; k++) b.New.SetBlendShapeWeight(k, b.Old.GetBlendShapeWeight(k));
            }
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            if (PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient)
            {
                Settings();
                if (!(Link.Room(Key) is int told) || told != (all.Value ? 1 : 0)) PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { Key, all.Value ? 1 : 0 } });
            }
            if (!On) { if (shownOn) { foreach (var b in bodies) Remove(b); bodies.Clear(); shownOn = false; } return; }
            if (!Read()) return;
            shownOn = true;
            if (!Pictures()) { next = Time.unscaledTime + 0.05f; return; }
            float old = PhotonNetwork.InRoom ? 1f : 0.5f;
            foreach (var t in Lists.Of<TitanAI_Multi>(old)) if (t != null) Add(t);
            foreach (var t in Lists.Of<CrawlerAIMulti>(old)) if (t != null) Add(t);
            foreach (var t in Lists.Of<TitanAI>(old)) if (t != null) Add(t);
            foreach (var t in Lists.Of<CrawlerAI>(old)) if (t != null) Add(t);
        }
    }
}
