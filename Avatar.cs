// More to choose in the game's own customize menu (the mirror in the single player forest): hairs, eyes, accessories, and two new pages,
// HEAD (what is painted on the face, and the skin) and BODY (clothes). The first ones in every list are the game's own.
// The game only ever gets one of its own numbers: a player without the mod sees the last of the game's you had, never something broken.
// Players with the mod see all of it (dgAvatar). Made by quest/tools/avatar, on the head and the body of Attack on Quest, with the permission
// of its makers. The same as avatar.c of the Quest version.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using AoQShared;
using HarmonyLib;
using Photon.Pun;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Avatar
    {
        internal const string Key = "dgAvatar";
        internal const int Hair = 0, Eyes = 1, Extra = 2, Face = 3, Skin = 4, Body = 5, Kinds = 6;
        private static readonly string[] save = { "av_hair", "av_eyes", "av_extra", "av_face", "av_skin", "av_body" };
        internal static readonly string[][] Names =
        {
            new[] { "SPIKY", "SWEPT BACK", "PONYTAIL", "BUN", "LONG", "BRAIDS", "SIDE PART", "CURLS", "MOHAWK", "BOB", "TWIN TAILS", "LOW TAIL", "MESSY", "BUZZ CUT", "AFRO", "TOPKNOT" }, new[] { "ROUND", "SHARP", "SLEEPY", "CAT", "BRIGHT", "STAR", "SMILE", "HOLLOW", "FIERCE", "HEART", "SPIRAL", "TEARY", "SMALL", "RINGS", "CROSS", "TIRED" },
            new[] { "GLASSES", "HEADBAND", "BANDAGE", "MASK", "DOG EARS", "HORNS", "FLOWERS", "HALO", "CROWN", "TOP HAT", "BEANIE", "CAT EARS", "BUNNY", "SHADES", "MONOCLE", "EARRINGS", "HEADSET", "STRAW HAT", "ANTLERS", "MOUSTACHE", "TASH" }, new[] { "SCAR", "SCRATCHES", "FRECKLES", "MARKS", "WAR PAINT", "PLASTERS", "STUBBLE", "BATTLE", "BLUSH", "WHISKERS", "CRACKS", "EYE BLACK", "SKULL", "STAR", "MOLE", "GOATEE" },
            new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10" }, new[] { "SOLDIER", "LONG COAT", "HOODIE", "SUIT", "ARMOUR", "SCARF", "FUR COAT", "T-SHIRT", "LEATHER", "SWEATER", "OVERALLS", "TRACKSUIT", "KIMONO", "PUFFER" }
        };
        private static readonly string[] extraPics = { "av_extra_glasses.jpg", "av_extra_headband.jpg", "av_extra_bandage.jpg", "av_extra_mask.jpg", "av_extra_dog_ears.jpg", "av_extra_horns.jpg", "av_extra_flowers.jpg", "av_extra_halo.jpg", "av_extra_crown.jpg", "av_extra_top_hat.jpg", "av_extra_beanie.jpg", "av_extra_cat_ears.jpg", "av_extra_bunny_ears.jpg", "av_extra_sunglasses.jpg", "av_extra_monocle.jpg", "av_extra_earrings.jpg", "av_extra_headphones.jpg", "av_extra_straw_hat.jpg", "av_extra_antlers.jpg", "av_extra_moustache.jpg", "av_extra_short_moustache.jpg" },
            facePics = { "av_m_scar.png", "av_m_scratches.png", "av_m_freckles.png", "av_m_shifter_marks.png", "av_m_war_paint.png", "av_m_plasters.png", "av_m_stubble.png", "av_m_battle_worn.png", "av_m_blush.png", "av_m_whiskers.png", "av_m_cracks.png", "av_m_eye_black.png", "av_m_skull.png", "av_m_star_mark.png", "av_m_mole.png", "av_m_goatee.png" },
            bodyPics = { "av_body_soldier.jpg", "av_body_long_coat.jpg", "av_body_hoodie.jpg", "av_body_suit.jpg", "av_body_armour.jpg", "av_body_scarf.jpg", "av_body_fur_coat.jpg", "av_body_t-shirt.jpg", "av_body_leather_jacket.jpg", "av_body_sweater.jpg", "av_body_overalls.jpg", "av_body_tracksuit.jpg", "av_body_kimono.jpg", "av_body_puffer.jpg" };
        /// <summary>The skins: pale, warm, tan, brown, dark, olive, very dark, red, green, blue. 0 is the game's own.</summary>
        internal static readonly Color32[] Skins = { new Color32(218, 186, 152, 255), new Color32(244, 220, 200, 255), new Color32(226, 178, 138, 255), new Color32(190, 140, 100, 255), new Color32(142, 96, 66, 255), new Color32(94, 62, 46, 255), new Color32(196, 160, 116, 255), new Color32(62, 42, 34, 255), new Color32(188, 78, 66, 255), new Color32(116, 158, 96, 255), new Color32(112, 142, 192, 255) };

        private static readonly int[] mine = new int[Kinds];           // what the mirror shows; on the others' screens only after CONFIRM
        private static bool read;
        /// <summary>Accessories: as many as you like. One bit for each of ours, from Theirs on one for each of the game's, and Told: this is such a list. Of those the
        /// older versions see one (Extra in dgAvatar), and a player without the mod one of the game's.</summary>
        internal const string KeyExtras = "dgAvX", SaveExtras = "av_extras";
        private const int Theirs = 24, Told = 1 << 30, AllOurs = (1 << 21) - 1, AllTheirs = 7 << Theirs;
        private static int worn; private static bool opening;
        private static int Lowest(int m, int from, int n) { for (int i = 0; i < n; i++) if ((m >> from + i & 1) != 0) return i + 1; return 0; }
        private static int Saved_()
        {
            int m = Progress.Get(SaveExtras);
            if ((m & Told) != 0) return m & (AllOurs | AllTheirs);
            int o = Mathf.Clamp(Progress.Get(save[Extra]), 0, 21), g = Mathf.Clamp(PlayerPrefs.GetInt("Accessory", 0), 0, 3);      // from before there could be more
            return o > 0 ? 1 << o - 1 : g > 0 ? 1 << Theirs + g - 1 : 0;
        }

        internal static void Init(Harmony h)
        {
            var t = typeof(AvatarCustomization); var me = typeof(Avatar);
            Safe.Patch(h, Safe.Method(t, "OnPress_CustomizeAvatar"), prefix: Safe.Hook(me, nameof(Opening)), postfix: Safe.Hook(me, nameof(Opened)));
            Safe.Patch(h, Safe.Method(t, "OnPress_CommitChanges"), postfix: Safe.Hook(me, nameof(Confirmed)));
            Safe.Patch(h, Safe.Method(t, "OnPress_ChangeHair"), postfix: Safe.Hook(me, nameof(GameHair)));
            Safe.Patch(h, Safe.Method(t, "OnPress_ChangeEyes"), postfix: Safe.Hook(me, nameof(GameEyes)));
            Safe.Patch(h, Safe.Method(t, "OnPress_ChangeAccessory"), prefix: Safe.Hook(me, nameof(GameExtra)), postfix: Safe.Hook(me, nameof(GameExtraDone)));
            Safe.Patch(h, Safe.Method(t, "OnPress_RearCam"), postfix: Safe.Hook(me, nameof(FromBehind)));
        }

        private static void Saved() { for (int i = 0; i < Kinds; i++) mine[i] = Mathf.Clamp(Progress.Get(save[i]), 0, Names[i].Length); worn = Saved_(); mine[Extra] = Lowest(worn, 0, 21); read = true; }
        private static int Packed(int[] l) => l[0] | l[1] << 5 | l[2] << 10 | l[3] << 15 | l[4] << 20 | l[5] << 24;
        private static int[] Open(int v) => new[] { Fit(Hair, v & 31), Fit(Eyes, v >> 5 & 31), Fit(Extra, v >> 10 & 31), Fit(Face, v >> 15 & 31), Fit(Skin, v >> 20 & 15), Fit(Body, v >> 24 & 31) };
        private static int Fit(int kind, int v) => v >= 0 && v <= Names[kind].Length ? v : 0;

        // ---- the files ----

        private static Mesh[] hairs, extras, bodies;
        private static Mesh face, frame, feet;
        private static byte[][] palette, drawn, lit;
        private static int eyeSize;
        private static bool broken;
        private static readonly Dictionary<string, Texture2D> pics = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        private static readonly Dictionary<int, Texture2D> eyePics = new Dictionary<int, Texture2D>();

        /// <summary>LZ4, one block.</summary>
        private static byte[] Unpack(byte[] a, int i, int n, int size)
        {
            var o = new byte[size]; int end = i + n, k = 0;
            while (i < end)
            {
                int t = a[i++], l = t >> 4, b;
                if (l == 15) do { b = a[i++]; l += b; } while (b == 255);
                Buffer.BlockCopy(a, i, o, k, l); i += l; k += l;
                if (i >= end) break;
                int from = k - (a[i] | a[i + 1] << 8); i += 2; l = (t & 15) + 4;
                if ((t & 15) == 15) do { b = a[i++]; l += b; } while (b == 255);
                while (l-- > 0) o[k++] = o[from++];
            }
            return o;
        }

        private static bool Read()
        {
            if (hairs != null) return true;
            if (broken) return false;
            try
            {
                var b = Forest.Bytes("avatar.pak");
                if (b == null || b.Length < 24 || b[0] != 'D' || b[1] != 'G' || b[2] != 'A' || b[3] != '1') { broken = true; return false; }
                using (var r = new BinaryReader(new MemoryStream(b)))
                {
                    r.ReadInt32(); int a = r.ReadInt32(), c = r.ReadInt32(), d = r.ReadInt32(), e = r.ReadInt32(); eyeSize = r.ReadInt32();
                    Mesh One(string name)
                    {
                        int n = r.ReadInt32(), m = r.ReadInt32(); Vector3[] v = new Vector3[n], no = new Vector3[n]; var uv = new Vector2[n]; var t = new int[m];
                        for (int i = 0; i < n; i++) { v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); no[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f; r.ReadSByte(); uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); }
                        for (int i = 0; i < m; i++) t[i] = r.ReadUInt16();
                        if (m % 2 == 1) r.ReadUInt16();
                        var q = new Mesh { name = "DoggoLeveling_" + name, hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = no, uv = uv, triangles = t };
                        q.RecalculateBounds();
                        return q;
                    }
                    Mesh[] Many(int n, string name) { var l = new Mesh[n]; for (int i = 0; i < n; i++) l[i] = One(name + i); return l; }
                    Mesh[] h1 = Many(a, "Hair"), x1 = Many(c, "Extra"), b1 = Many(d, "Body");
                    face = One("Face");
                    var mouth = new Vector3[face.vertexCount];
                    for (int i = 0; i < mouth.Length; i++) mouth[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    face.AddBlendShapeFrame("MouthOpen", 100f, mouth, null, null);
                    palette = new byte[e][]; drawn = new byte[e][]; lit = new byte[e][];
                    for (int i = 0; i < e; i++) { palette[i] = r.ReadBytes(768); drawn[i] = Packed_(r); lit[i] = Packed_(r); }
                    frame = One("Frame"); feet = One("Feet");
                    extras = x1; bodies = b1; hairs = h1;
                }
                return true;
            }
            catch (Exception x) { broken = true; Safe.WarnOnce("avatarpak", "more avatars: " + x); return false; }
        }
        private static byte[] Packed_(BinaryReader r) { int n = r.ReadInt32(); var b = r.ReadBytes(n); r.ReadBytes((4 - n % 4) % 4); return b; }

        private static Texture2D Pic(string file)
        {
            if (pics.TryGetValue(file, out var t) && t != null) return t;
            var b = Forest.Bytes(file);
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "DoggoLeveling_" + file, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            if (b == null || !t.LoadImage(b, false)) { Safe.WarnOnce("av" + file, "more avatars: no " + file); return null; }
            t.Compress(true); t.Apply(false, true);
            return pics[file] = t;
        }
        private static Material Cloth(string file, float shine)
        {
            if (mats.TryGetValue(file, out var m) && m != null) return m;
            var t = Pic(file); var sh = Shader.Find("Standard");
            if (t == null || sh == null) return null;
            m = new Material(sh) { name = "DoggoLeveling_" + file, hideFlags = HideFlags.HideAndDontSave, mainTexture = t, color = Color.white };
            m.SetFloat("_Glossiness", shine); m.SetFloat("_Metallic", 0f);
            return mats[file] = m;
        }
        /// <summary>Like the glass of the game's goggles, because that is drawn see-through in every version of the game.</summary>
        private static Material Painted(string file, GameObject[] own)
        {
            if (mats.TryGetValue(file, out var m) && m != null) return m;
            Material glass = null;
            if (own != null) foreach (var g in own) { var r = g != null ? g.GetComponent<MeshRenderer>() : null; if (r != null) foreach (var x in r.sharedMaterials) if (x != null && x.name.StartsWith("Glass", StringComparison.Ordinal)) glass = x; }
            var t = glass != null ? Pic(file) : null;
            if (t == null) return null;
            m = new Material(glass) { name = "DoggoLeveling_" + file, hideFlags = HideFlags.HideAndDontSave, mainTexture = t, color = Color.white };
            m.SetFloat("_Glossiness", 0f); m.SetFloat("_Metallic", 0f);
            return mats[file] = m;
        }

        /// <summary>Eyes 0 to 3 are the game's. What is skin in the picture gets the colour of the chosen one; lines, whites and the iris stay.</summary>
        private static Texture2D Eye(int eye, int skin, bool glow)
        {
            int id = eye * 32 + skin * 2 + (glow ? 1 : 0);
            if (glow) id = eye * 32 + 1;
            if (eyePics.TryGetValue(id, out var t) && t != null) return t;
            int n = eyeSize * eyeSize; var ix = Unpack(glow ? lit[eye] : drawn[eye], 0, (glow ? lit[eye] : drawn[eye]).Length, n); var p = new Color32[256];
            for (int i = 0; i < 256; i++) p[i] = glow ? new Color32((byte)i, (byte)i, (byte)i, 255) : Tone(palette[eye][i * 3], palette[eye][i * 3 + 1], palette[eye][i * 3 + 2], skin);
            var px = new Color32[n];
            for (int i = 0; i < n; i++) px[i] = p[ix[i]];
            t = new Texture2D(eyeSize, eyeSize, TextureFormat.RGB24, true) { name = "DoggoLeveling_eye" + id, hideFlags = HideFlags.HideAndDontSave, anisoLevel = 4 };
            t.SetPixels32(px); t.Apply(true); t.Compress(true); t.Apply(false, true);
            return eyePics[id] = t;
        }
        internal static Color32 Tone(byte r, byte g, byte b, int skin)
        {
            if (skin <= 0) return new Color32(r, g, b, 255);
            Color32 s = Skins[0], to = Skins[skin];
            float x = r / (float)s.r, y = g / (float)s.g, z = b / (float)s.b, most = Mathf.Max(x, Mathf.Max(y, z)), least = Mathf.Min(x, Mathf.Min(y, z));
            float w = most < 0.02f ? 0f : 1f - Mathf.Clamp01(((most - least) / most - 0.08f) / 0.14f);
            return new Color32((byte)Mathf.Clamp(r + (x * to.r - r) * w, 0, 255), (byte)Mathf.Clamp(g + (y * to.g - g) * w, 0, 255), (byte)Mathf.Clamp(b + (z * to.b - b) * w, 0, 255), 255);
        }

        // ---- on a player ----

        private sealed class Doll
        {
            internal Mesh HairWas, BodyWas; internal Material[] ClothWas; internal Texture EyeWas, GlowWas;
            internal GameObject Face; internal readonly GameObject[] Extras = new GameObject[21]; internal int ExtraNow, FaceNow, EyeNow = -1, OwnWas, OwnNow; internal bool Ruled;
            internal SkinnedMeshRenderer FaceR, Head; internal MeshRenderer HairR;
        }
        private static readonly Dictionary<int, Doll> dolls = new Dictionary<int, Doll>();

        internal static void Clear() { Mirror.Clear(); dolls.Clear(); menu = null; next = 0f; }

        /// <summary>extras: -1 = nobody told us, then the game's own ones stay as they are. layer: where what we put on the head goes, -1 = with the head.</summary>
        private static void Dress(int id, int[] l, int extras, MeshFilter hair, SkinnedMeshRenderer head, GameObject[] own, Transform torso, int layer = -1)
        {
            bool any = extras > 0;
            foreach (int v in l) any |= v > 0;
            if (!dolls.TryGetValue(id, out var d)) { if (!any) return; dolls[id] = d = new Doll(); }
            if (any && !Read()) return;
            if (hair != null)
            {
                if (d.HairR == null) d.HairR = hair.GetComponent<MeshRenderer>();
                var now = hair.sharedMesh; bool ours = now != null && Array.IndexOf(hairs, now) >= 0;
                if (!ours) d.HairWas = now;
                if (l[Hair] > 0) { if (now != hairs[l[Hair] - 1]) hair.sharedMesh = hairs[l[Hair] - 1]; }
                else if (ours) hair.sharedMesh = d.HairWas;
            }
            if (head != null)
            {
                d.Head = head;
                int want = l[Eyes] > 0 || l[Skin] > 0 ? (l[Eyes] > 0 ? l[Eyes] + 3 : -1) * 16 + l[Skin] : -1;
                var m = want >= 0 || want < -1 || d.EyeNow != -1 ? head.material : null;
                if (m != null)
                {
                    var now = m.GetTexture("_MainTex");
                    bool ours = now != null && now.name.StartsWith("DoggoLeveling_eye", StringComparison.Ordinal);
                    if (!ours) { d.EyeWas = now; d.GlowWas = m.GetTexture("_EmissionMap"); }
                    if (want == -1) { if (ours) { m.SetTexture("_MainTex", d.EyeWas); m.SetTexture("_EmissionMap", d.GlowWas); } d.EyeNow = -1; }
                    else if (want != d.EyeNow || !ours)
                    {
                        int eye = l[Eyes] > 0 ? l[Eyes] + 3 : d.EyeWas != null && d.EyeWas.name.Length > 0 ? d.EyeWas.name[d.EyeWas.name.Length - 1] - '0' : 0;      // "AnimeHead_Diffuse 2"
                        if (eye < 0 || eye >= drawn.Length) eye = 0;
                        m.SetTexture("_MainTex", Eye(eye, l[Skin], false)); m.SetTexture("_EmissionMap", l[Eyes] > 0 ? Eye(eye, 0, true) : d.GlowWas);
                        d.EyeNow = want;
                    }
                }
                if (l[Face] != d.FaceNow || l[Face] > 0 && d.Face == null)
                {
                    if (d.Face != null) Object.Destroy(d.Face);
                    d.Face = null; d.FaceNow = l[Face];
                    var mat = l[Face] > 0 ? Painted(facePics[l[Face] - 1], own) : null;
                    if (mat != null)
                    {
                        d.Face = new GameObject("DoggoLeveling_Face") { layer = layer >= 0 ? layer : head.gameObject.layer, hideFlags = HideFlags.DontSave };
                        d.Face.transform.SetParent(head.transform, false);
                        d.FaceR = d.Face.AddComponent<SkinnedMeshRenderer>(); d.FaceR.sharedMesh = face; d.FaceR.sharedMaterial = mat; d.FaceR.localBounds = face.bounds; d.FaceR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                int want_ = extras < 0 ? l[Extra] > 0 ? 1 << l[Extra] - 1 : 0 : extras & AllOurs;      // who has an older version has one
                for (int i = 0; i < d.Extras.Length; i++)
                {
                    bool put = (want_ >> i & 1) != 0;
                    if (put == (d.Extras[i] != null)) continue;
                    if (!put) { Object.Destroy(d.Extras[i]); d.Extras[i] = null; continue; }
                    var mat = Cloth(extraPics[i], Shine(i));
                    if (mat == null) continue;
                    var g = d.Extras[i] = new GameObject("DoggoLeveling_Extra") { layer = layer >= 0 ? layer : head.gameObject.layer, hideFlags = HideFlags.DontSave };
                    g.transform.SetParent(head.transform, false);
                    g.AddComponent<MeshFilter>().sharedMesh = DoggoLeveling.Avatar.extras[i]; g.AddComponent<MeshRenderer>().sharedMaterial = mat;
                }
                // the game's own: by the list, or none next to one of an older version; what was there before comes back after it
                bool rule = extras >= 0 && (any || d.Ruled) || want_ != 0;
                if (own != null && (rule || d.Ruled))
                {
                    int want3 = rule ? extras >= 0 ? extras >> Theirs & 7 : 0 : d.OwnWas;
                    for (int i = 0; i < own.Length && i < 3; i++)
                    {
                        if (own[i] == null) continue;
                        bool is_ = own[i].activeSelf;
                        if (!d.Ruled || is_ != ((d.OwnNow >> i & 1) != 0)) d.OwnWas = d.OwnWas & ~(1 << i) | (is_ ? 1 << i : 0);      // the game has changed it since
                        if (is_ != ((want3 >> i & 1) != 0)) own[i].SetActive(!is_);
                    }
                    d.OwnNow = want3; d.Ruled = rule;
                }
            }
            var f = torso != null ? torso.GetComponent<MeshFilter>() : null; var tr = f != null ? torso.GetComponent<MeshRenderer>() : null;
            if (tr != null)
            {
                var now = f.sharedMesh; bool ours = now != null && bodies != null && Array.IndexOf(bodies, now) >= 0;
                if (!ours) { d.BodyWas = now; d.ClothWas = tr.sharedMaterials; }
                if (l[Body] > 0)
                {
                    var mat = Cloth(bodyPics[l[Body] - 1], l[Body] == 5 ? 0.45f : 0.05f);
                    if (mat != null && (now != bodies[l[Body] - 1] || tr.sharedMaterial != mat)) { f.sharedMesh = bodies[l[Body] - 1]; tr.sharedMaterials = new[] { mat }; }
                }
                else if (ours) { f.sharedMesh = d.BodyWas; tr.sharedMaterials = d.ClothWas; }
            }
        }

        private static float Shine(int i) => i == 7 || i == 8 ? 0.6f : i == 13 ? 0.75f : i == 14 || i == 15 ? 0.5f : i == 9 || i == 16 ? 0.35f : 0.15f;

        private static readonly Type N = typeof(NetworkCosmetics), A = typeof(AvatarCustomization);
        private static readonly FieldInfo nHair = Safe.Field(N, "_hairMesh"), nHead = Safe.Field(N, "_animeHead"), nOwn = Safe.Field(N, "_accessories"), nCloak = Safe.Field(N, "cloak"),
            aHair = Safe.Field(A, "_hairMesh"), aHead = Safe.Field(A, "_animeHead"), aOwn = Safe.Field(A, "_accessories"), cCloak = Safe.Field(typeof(Cosmetics), "cloak");
        private static float next;
        private static AvatarCustomization menu;
        private static Cosmetics rig;

        internal static void Frame()
        {
            foreach (var d in dolls.Values)                  // what is on the head goes with it: the mouth when he speaks, and whether you see him at all
            {
                if (d.Head == null) continue;
                bool see = d.HairR == null || d.HairR.enabled;
                if (d.FaceR != null) { float w = d.Head.GetBlendShapeWeight(0); if (d.FaceR.GetBlendShapeWeight(0) != w) d.FaceR.SetBlendShapeWeight(0, w); if (d.FaceR.enabled != d.Head.enabled) d.FaceR.enabled = d.Head.enabled; }
                foreach (var x in d.Extras) if (x != null && x.activeSelf != see) x.SetActive(see);
            }
        }
        internal static void Tick()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            if (!read) Saved();
            if (rig == null) rig = Object.FindObjectOfType<Cosmetics>();
            if (menu == null) { menu = Lists.One<AvatarCustomization>(4f); if (menu != null) { try { Mirror.Keep(menu); } catch (Exception e) { Safe.WarnOnce("mirror0", "the mirror for servers: " + e); } Build(menu); } }
            try { Mirror.Tick(rig, menu); } catch (Exception e) { Safe.WarnOnce("mirror1", "the mirror: " + e); }
            var body = rig != null ? Safe.Get<GameObject>(rig, cCloak) : null;
            if (rig != null || menu != null) Dress(rig != null ? rig.GetInstanceID() : menu.GetInstanceID(), mine, worn, menu != null ? Safe.Get<MeshFilter>(menu, aHair) : null, menu != null ? Safe.Get<SkinnedMeshRenderer>(menu, aHead) : null, menu != null ? Safe.Get<GameObject[]>(menu, aOwn) : null, body != null ? body.transform.parent : null, Mirror.Unseen);
            if (!PhotonNetwork.InRoom) return;
            var sv = new int[Kinds];
            for (int i = 0; i < Kinds; i++) sv[i] = Fit(i, Progress.Get(save[i]));
            int wornNow = Saved_(); sv[Extra] = Lowest(wornNow, 0, 21);
            Link.Publish(Key, Packed(sv)); Link.Publish(KeyExtras, wornNow | Told);
            foreach (var nc in Lists.Of<NetworkCosmetics>(2f))
            {
                var pv = nc.photonView;
                if (pv == null || pv.Owner == null) continue;
                bool see = pv.IsMine || Link.Is(Link.See);
                int v = see && pv.Owner.CustomProperties != null && pv.Owner.CustomProperties.TryGetValue(Key, out object o) && o is int i ? i : 0;
                bool trying = pv.IsMine && Mirror.Choosing;
                int many = trying ? worn : pv.IsMine ? wornNow : see && pv.Owner.CustomProperties != null && pv.Owner.CustomProperties.TryGetValue(KeyExtras, out object o2) && o2 is int i2 && (i2 & Told) != 0 ? i2 & (AllOurs | AllTheirs) : -1;
                var c = Safe.Get<GameObject>(nc, nCloak);
                Dress(nc.GetInstanceID(), trying ? mine : Open(v), many, Safe.Get<MeshFilter>(nc, nHair), Safe.Get<SkinnedMeshRenderer>(nc, nHead), Safe.Get<GameObject[]>(nc, nOwn), c != null ? c.transform.parent : null);
            }
        }

        // ---- the game's menu ----

        private static void Opening() => opening = true;
        private static void Opened() { opening = false; Saved(); next = 0f; Marks(); }
        internal static void Undo() { Saved(); next = 0f; Marks(); }
        private static void FromBehind(AvatarCustomization __instance) => Mirror.Rear(__instance);
        private static void Confirmed() { for (int i = 0; i < Kinds; i++) if (Progress.Get(save[i]) != mine[i]) Progress.Put(save[i], mine[i]); if (Progress.Get(SaveExtras) != (worn | Told)) Progress.Put(SaveExtras, worn | Told); next = 0f; Mirror.Tell(); }
        private static void GameHair() => Own(Hair);
        private static void GameEyes() => Own(Eyes);
        /// <summary>Theirs go on and off too. The game keeps the last one that is on, for who has no mod.</summary>
        private static void GameExtra(ref int id)
        {
            if (opening) return;
            if (id <= 0) { worn = 0; return; }
            worn ^= 1 << Theirs + id - 1;
            if ((worn >> Theirs + id - 1 & 1) == 0) id = Lowest(worn, Theirs, 3);
        }
        private static void GameExtraDone() { if (opening) return; mine[Extra] = Lowest(worn, 0, 21); next = 0f; Marks(); }
        private static void Own(int kind) { mine[kind] = 0; next = 0f; Marks(); }

        private static readonly FieldInfo[] gameButtons = { Safe.Field(A, "_hairStyleButtons"), Safe.Field(A, "_eyeStyleButtons"), Safe.Field(A, "_accessoryButtons") }, gameNow = { Safe.Field(A, "_hairStyle"), Safe.Field(A, "_eyeStyle"), Safe.Field(A, "_accessory") };
        private static readonly Button[][] buttons = new Button[Kinds][];
        private static readonly int[] firstIcon = { 4, 24, 44, 65, 0, 82 };
        private static GameObject headPage, bodyPage;

        private const int Dot = 97;
        private static readonly Color onNow = new Color(0.35f, 0.85f, 0.4f);
        private static Color plain = Color.white;

        private static void Press(int kind, int i) { if (kind == Extra) { worn ^= 1 << i - 1; mine[Extra] = Lowest(worn, 0, 21); } else mine[kind] = i; next = 0f; Marks(); }
        /// <summary>An accessory is green while you wear it, and can be pressed again.</summary>
        private static void Green(Button b, bool on) { if (b == null) return; b.interactable = true; var im = b.targetGraphic ?? b.GetComponent<Image>(); if (im != null) im.color = on ? onNow : plain; }
        private static void Marks()
        {
            if (menu == null) return;
            for (int k = 0; k < Kinds; k++)
            {
                if (k == Extra)
                {
                    var own = Safe.Get<Button[]>(menu, gameButtons[k]);
                    if (own != null) { for (int i = 1; i < own.Length && i < 4; i++) Green(own[i], (worn >> Theirs + i - 1 & 1) != 0); if (own.Length > 0 && own[0] != null) own[0].interactable = worn != 0; }
                    if (buttons[k] != null) for (int i = 0; i < buttons[k].Length; i++) Green(buttons[k][i], (worn >> i & 1) != 0);
                    continue;
                }
                if (buttons[k] != null) for (int i = 0; i < buttons[k].Length; i++) if (buttons[k][i] != null) buttons[k][i].interactable = (k < 3 ? i + 1 : i) != mine[k];
                if (k > 2) continue;
                var g = Safe.Get<Button[]>(menu, gameButtons[k]); int now = Safe.Get(menu, gameNow[k], 0);
                if (g != null && now >= 0 && now < g.Length && g[now] != null) g[now].interactable = mine[k] > 0;
            }
        }

        private static Button Copy(Button from, Transform to, string name, string text, int icon, Action press)
        {
            var b = Object.Instantiate(from, to, false);
            b.name = "DoggoLeveling_" + name; b.onClick = new Button.ButtonClickedEvent(); b.onClick.AddListener(() => press()); b.interactable = true;
            var t = b.GetComponentInChildren<TMP_Text>(true);
            if (t != null) t.text = text;
            Icon(b, t, icon, Color.white);
            return b;
        }
        /// <summary>The picture on a button, with its name small at the bottom.</summary>
        private static void Icon(Button b, TMP_Text t, int icon, Color c)
        {
            if (icon < 0) return;
            var tex = Pic("av_avatar_icons.png");
            if (tex == null) return;
            var go = new GameObject("DoggoLeveling_Icon", typeof(RectTransform)) { layer = b.gameObject.layer };
            go.transform.SetParent(b.transform, false);
            var im = go.AddComponent<RawImage>(); im.texture = tex; im.raycastTarget = false; im.color = c; im.uvRect = new Rect(icon % 10 / 10f, 1f - (icon / 10 + 1) / 10f, .1f, .1f);
            var q = (RectTransform)go.transform; bool dot = icon == Dot; q.anchorMin = new Vector2(dot ? .08f : .12f, dot ? .08f : .22f); q.anchorMax = new Vector2(dot ? .92f : .88f, dot ? .92f : .98f); q.offsetMin = q.offsetMax = Vector2.zero;
            if (t == null) return;
            if (dot) { t.text = ""; return; }
            t.fontSize = Small; t.enableWordWrapping = false; t.alignment = TextAlignmentOptions.Bottom; t.transform.SetAsLastSibling();
            var r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(0f, 2f); r.offsetMax = Vector2.zero;
        }
        private static float Small = 6f;                     // the names: as big as the smallest buttons allow
        private static void Grid(Transform t, float cell, int across)
        {
            var g = t != null ? t.GetComponent<GridLayoutGroup>() : null;
            if (g != null) { g.cellSize = new Vector2(cell, cell); g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = across; }
        }

        private static void Build(AvatarCustomization m)
        {
            try
            {
                if (!Read()) return;
                int[] icon0 = { 0, 20, 40 }; float[] cells = { 33f, 38f, 38f };
                GridLayoutGroup last = null; Button like = null;
                for (int k = 0; k < 3; k++)
                {
                    var g = Safe.Get<Button[]>(m, gameButtons[k]);
                    if (g == null || g.Length == 0 || g[0] == null) return;
                    int kind = k; like = g[0]; var grid = like.transform.parent; Small = cells[k] * .145f;
                    if (k == Extra && g.Length > 1 && g[1] != null) { var im0 = g[1].targetGraphic; if (im0 != null) plain = im0.color; }
                    for (int i = 0; i < g.Length && i < 4; i++) if (g[i] != null) Icon(g[i], g[i].GetComponentInChildren<TMP_Text>(true), icon0[k] + i, Color.white);
                    buttons[k] = new Button[Names[k].Length];
                    for (int i = 0; i < Names[k].Length; i++) { int n = i + 1; var b = Plain(like, grid, Names[k][i], firstIcon[k] + i, () => Press(kind, n)); buttons[k][i] = b; }
                    Grid(grid, cells[k], 5); last = grid.GetComponent<GridLayoutGroup>();
                }
                // two more pages, and two more buttons for them at the top
                var page = last.transform.parent; var canvas = page.parent; var bar = canvas.Find("TopBar");
                if (bar == null || bar.childCount < 4) return;
                headPage = Page(page, "Head"); bodyPage = Page(page, "Body");
                var hg = headPage.transform.GetChild(0); var bg = bodyPage.transform.GetChild(0);
                buttons[Face] = new Button[Names[Face].Length + 1]; buttons[Body] = new Button[Names[Body].Length + 1]; buttons[Skin] = new Button[Names[Skin].Length + 1];
                Small = 31.5f * .145f;
                for (int i = 0; i <= Names[Face].Length; i++) { int n = i; buttons[Face][i] = Plain(like, hg, i == 0 ? "NONE" : Names[Face][i - 1], firstIcon[Face] + i, () => Press(Face, n)); }
                Small = 48f * .145f;
                for (int i = 0; i <= Names[Body].Length; i++) { int n = i; buttons[Body][i] = Plain(like, bg, i == 0 ? "JACKET" : Names[Body][i - 1], firstIcon[Body] + i, () => Press(Body, n)); }
                Grid(hg, 31.5f, 6); Grid(bg, 48f, 4);
                var skins = Object.Instantiate(hg.gameObject, hg.parent, false).transform; skins.name = "DoggoLeveling_Skins"; for (int i = skins.childCount - 1; i >= 0; i--) Object.DestroyImmediate(skins.GetChild(i).gameObject);
                Grid(skins, 31.5f, 6); skins.localPosition = hg.localPosition + new Vector3(0f, -112f, 0f);
                for (int i = 0; i <= Names[Skin].Length; i++) { int n = i; var b = Plain(like, skins, "", Dot, () => Press(Skin, n)); var ic = b.transform.Find("DoggoLeveling_Icon"); if (ic != null) ic.GetComponent<RawImage>().color = Avatar.Skins[i]; buttons[Skin][i] = b; }
                var tabs = new List<Button>(); foreach (Transform t in bar) { var b = t.GetComponent<Button>(); if (b != null) tabs.Add(b); }
                foreach (var t in tabs) t.onClick.AddListener(() => { if (headPage != null) headPage.SetActive(false); if (bodyPage != null) bodyPage.SetActive(false); });
                var pages = new List<GameObject>(); foreach (var n in new[] { "Hair", "Eyes", "Accessories", "Cloak" }) { var p = canvas.Find(n); if (p != null) pages.Add(p.gameObject); }
                void Show(GameObject p) { foreach (var q in pages) q.SetActive(false); headPage.SetActive(p == headPage); bodyPage.SetActive(p == bodyPage); }
                tabs.Add(Copy(tabs[0], bar, "Head", "HEAD", -1, () => Show(headPage))); tabs.Add(Copy(tabs[0], bar, "Body", "BODY", -1, () => Show(bodyPage)));
                foreach (var t in tabs) { var r = (RectTransform)t.transform; r.sizeDelta = new Vector2(400f / tabs.Count, r.sizeDelta.y); var x = t.GetComponentInChildren<TMP_Text>(true); if (x != null) { x.fontSize = 9f; x.enableWordWrapping = false; } }
                Mirror.Grow(m, frame, feet, Cloth("av_mirror.jpg", 0.35f));
                Marks();
            }
            catch (Exception e) { Safe.WarnOnce("avatarmenu", "more avatars, the menu: " + e); }
        }
        private static GameObject Page(Transform like, string name)
        {
            var p = Object.Instantiate(like.gameObject, like.parent, false); p.name = "DoggoLeveling_" + name; p.SetActive(false);
            var g = p.transform.GetChild(0);
            for (int i = g.childCount - 1; i >= 0; i--) Object.DestroyImmediate(g.GetChild(i).gameObject);
            return p;
        }
        private static Button Plain(Button like, Transform to, string text, int icon, Action press)
        {
            var b = Copy(like, to, text.Length > 0 ? text : "Skin", text, -1, press);
            var was = b.transform.Find("DoggoLeveling_Icon");           // it is a copy of one that has its picture already
            if (was != null) Object.DestroyImmediate(was.gameObject);
            Icon(b, b.GetComponentInChildren<TMP_Text>(true), icon, Color.white);
            return b;
        }
    }
}
