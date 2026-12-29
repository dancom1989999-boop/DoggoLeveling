// Grips and handles from the shop.
//   Grips and patterns are the game's own. The game gives them for achievements; here coins work too.
//   Custom handles and grips are made by this mod. Players without it see a plain handle in the main colour, and your
//   normal grip.
//   Named handles are the game's own too (FULCRUM and so on), here with permission. They cover the grip as well.
// Your choice in the game's own customize menu is never changed. Take ours off and it is back.
using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using AoQShared;
using Photon.Pun;
using UnityEngine;

namespace DoggoLeveling
{
    internal sealed class Skin
    {
        internal string Id, Name;
        internal bool Grip;
        internal int Index;              // in the game's handleMat, or 0 = one of ours
        internal int Named;              // 1 and up = a named handle of the game
        internal int Achievement = -1;   // in the game's list
        internal Color Main;             // ours only
        internal Func<float, float, Color> Paint;
        internal Texture2D Picture;
        internal bool Painted;           // a picture from the art folder, for the handle and the grip
        internal bool Custom => Paint != null || Painted;
    }

    internal static class Skins
    {
        internal const int Cost = 250;
        private const string PlayerKey = "dgHandle", GripKey = "dgGrip";
        private const int PlainGrip = 8;

        // Wearing is saved as the place in this list + 1, so only add at the end.
        private static readonly Skin[] first =
        {
            G("grip_armoured", "Armoured grip", 7, 11), G("grip_female", "Female Titan grip", 10, 12), G("grip_warhammer", "Warhammer grip", 11, 16),
            H("diamond", "Diamond", 2, 2), H("fire", "Fire", 3, 7), H("checker", "Checkerplate", 4, 8), H("triangle", "Triangle", 5, 9), H("camo", "Camo", 6, 10),
            C("gold", "Gold", new Color(1f, 0.76f, 0.2f), (x, y) => Color.Lerp(new Color(0.75f, 0.48f, 0.08f), new Color(1f, 0.9f, 0.5f), Wave(x * 1f + y * 4f))),
            C("lava", "Lava", new Color(1f, 0.3f, 0.05f), (x, y) => { float v = Cloud(x, y, 6f); return v > 0.52f ? Color.Lerp(new Color(1f, 0.25f, 0f), new Color(1f, 0.85f, 0.2f), (v - 0.52f) * 5f) : new Color(0.12f, 0.05f, 0.04f); }),
            C("ice", "Ice", new Color(0.6f, 0.88f, 1f), (x, y) => Color.Lerp(new Color(0.35f, 0.7f, 0.95f), Color.white, Mathf.Abs(Cloud(x, y, 9f) - 0.5f) < 0.04f ? 1f : Cloud(x, y, 4f) * 0.6f)),
            C("galaxy", "Galaxy", new Color(0.35f, 0.15f, 0.6f), (x, y) => Hash(x, y) > 0.985f ? Color.white : Color.Lerp(new Color(0.05f, 0.03f, 0.18f), new Color(0.65f, 0.2f, 0.75f), Cloud(x, y, 4f) * 1.6f - 0.45f)),
            C("candy", "Candy stripes", new Color(1f, 0.35f, 0.5f), (x, y) => Mathf.Repeat(x * 2f + y * 6f, 1f) < 0.5f ? new Color(1f, 0.2f, 0.35f) : Color.white),
            C("toxic", "Toxic", new Color(0.45f, 1f, 0.15f), (x, y) => Color.Lerp(new Color(0.05f, 0.2f, 0.05f), new Color(0.6f, 1f, 0.15f), Mathf.Round(Cloud(x, y, 7f) * 5f) / 4f - 0.1f)),
            C("tiger", "Tiger", new Color(1f, 0.55f, 0.1f), (x, y) => Mathf.Sin((y * 9f + Cloud(x, y, 4f) * 2.5f) * Mathf.PI * 2f) > 0.45f ? new Color(0.08f, 0.05f, 0.04f) : new Color(1f, 0.55f, 0.1f)),
            C("rainbow", "Rainbow", new Color(1f, 0.4f, 0.9f), (x, y) => Color.HSVToRGB(Mathf.Repeat(y * 2f + x, 1f), 0.8f, 1f)),
            C("sea", "Deep sea", Rgb(0x25C7D9), (x, y) => Color.Lerp(Rgb(0x05324F), Rgb(0x25C7D9), Wave(y * 5f + 0.35f * Turn(x * 2f)))),
            C("snowtiger", "Snow tiger", Rgb(0xE8ECF0), (x, y) => Color.Lerp(Rgb(0xF2F5F7), Rgb(0x1B1F26), Edge(Turn(y * 5f + 0.3f * Turn(x * 2f) + 0.12f * Turn(x * 5f + y * 3f)) - 0.35f))),
            C("carbon", "Carbon", Rgb(0x2A2E34), Carbon),
            C("bubblegum", "Bubblegum", Rgb(0xFF8AC6), (x, y) => Color.Lerp(Rgb(0xFF8AC6), Color.white, Edge(0.3f - Dot(x, y)))),
            C("storm", "Thunderstorm", Rgb(0x4A3A80), (x, y) => Color.Lerp(Rgb(0x1C1430), Rgb(0xFFE94A), 1.25f - 9f * Mathf.Abs(Mathf.Repeat(x * 2f + 0.5f * Mathf.Abs(Mathf.Repeat(y * 4f, 1f) - 0.5f), 1f) - 0.5f))),
            C("blueflame", "Blue flame", Rgb(0x2FA8FF), (x, y) => Color.Lerp(Rgb(0x050A24), Rgb(0x6FD0FF), 1.4f * Wave(y + 0.12f * Turn(x * 3f) + 0.06f * Turn(x * 7f + y * 2f)))),
            W("wrap_black", "Black wrap", 0x1B1B1E, 0x4A4A50), W("wrap_red", "Red wrap", 0x6E0F14, 0xE0333A), W("wrap_white", "White wrap", 0xA9A9A3, 0xFAFAF5),
            W("wrap_gold", "Gold wrap", 0x7A5508, 0xFFD04A), W("wrap_ocean", "Ocean wrap", 0x0A3558, 0x2F9BE0), W("wrap_forest", "Forest wrap", 0x12361B, 0x4DB35F),
            W("wrap_violet", "Violet wrap", 0x32104F, 0xA557F0),
            P("grip_carbon", "Carbon grip", Carbon), P("grip_rainbow", "Rainbow grip", (x, y) => Color.HSVToRGB(y, 0.85f, 1f)),
            N(1, "FULCRUM"), N(2, "MHW"), N(3, "XEFJORD"), N(4, "DYLAN"), N(5, "PERK"), N(6, "SLOTH"), N(7, "-JUNDER-"), N(8, "HEYCHIZ"),
            N(9, "DARKSEID"), N(10, "VENGEFUL"), N(11, "FYRE"), N(12, "PINE"), N(13, "SKELETOR"), N(14, "NOTNSFP"), N(15, "ASTA")
        };

        internal static readonly Skin[] All = Join(first, Art.More);
        private static Skin[] Join(Skin[] a, Skin[] b) { var l = new List<Skin>(a); l.AddRange(b); return l.ToArray(); }

        private static Skin N(int number, string name) => new Skin { Id = "named_" + number, Name = name, Named = number };
        private static Skin G(string id, string name, int index, int achievement) => new Skin { Id = id, Name = name, Grip = true, Index = index, Achievement = achievement };
        private static Skin H(string id, string name, int index, int achievement) => new Skin { Id = id, Name = name, Index = index, Achievement = achievement };
        private static Skin C(string id, string name, Color main, Func<float, float, Color> paint) => new Skin { Id = id, Name = name, Main = main, Paint = paint };
        private static Skin P(string id, string name, Func<float, float, Color> paint) => new Skin { Id = id, Name = name, Grip = true, Paint = paint };
        private static Skin W(string id, string name, int dark, int light) => P(id, name, (x, y) =>
        {
            float band = Mathf.Repeat((x + y) * 4f, 1f);         // cloth wound around it, with a dark gap between the turns
            return Color.Lerp(Rgb(dark) * 0.5f, Color.Lerp(Rgb(dark), Rgb(light), Mathf.Sin(band * Mathf.PI)), Mathf.Min(band, 1f - band) * 10f);
        });

        // ---- pictures ----

        internal static float Wave(float v) => 0.5f + 0.5f * Mathf.Sin(v * Mathf.PI * 2f);
        internal static float Turn(float v) => Mathf.Sin(v * Mathf.PI * 2f);
        internal static float Edge(float v) => Mathf.Clamp01(v * 8f + 0.5f);          // soft, not jagged
        internal static Color Rgb(int c) => new Color((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f);
        private static Color Carbon(float x, float y) =>
            Color.Lerp(Rgb(0x15171A), Rgb(0x3A3F46), ((int)(x * 16f) + (int)(y * 16f)) % 2 == 0 ? Mathf.Repeat(x * 16f, 1f) : Mathf.Repeat(y * 16f, 1f));
        private static float Dot(float x, float y)               // how far from the middle of the nearest dot
        {
            float row = Mathf.Floor(y * 6f), a = Mathf.Repeat(x * 6f + row % 2f * 0.5f, 1f) - 0.5f, b = Mathf.Repeat(y * 6f, 1f) - 0.5f;
            return Mathf.Sqrt(a * a + b * b);
        }
        internal static float Hash(float x, float y) => Mathf.Repeat(Mathf.Sin(x * 1271.7f + y * 3117.3f) * 43758.5f, 1f);

        /// <summary>Soft noise, the same on opposite edges so it repeats without a seam.</summary>
        internal static float Cloud(float x, float y, float size)
        {
            float a = Mathf.PerlinNoise(x * size + 10f, y * size + 10f), b = Mathf.PerlinNoise((x - 1f) * size + 10f, y * size + 10f);
            float c = Mathf.PerlinNoise(x * size + 10f, (y - 1f) * size + 10f), d = Mathf.PerlinNoise((x - 1f) * size + 10f, (y - 1f) * size + 10f);
            return Mathf.Lerp(Mathf.Lerp(a, b, x), Mathf.Lerp(c, d, x), y);
        }

        private const int Pixels = 128;
        private static int painted;

        /// <summary>How often a pattern repeats on the handle. More = smaller.</summary>
        internal static BepInEx.Configuration.ConfigEntry<int> Repeat;

        /// <summary>
        /// A handle with your own picture, for you alone: three pictures in the folder BepInEx/config/DoggoLeveling-handle. It is not part of the mod and is never sent
        /// to anybody: others see a plain handle in its main colour. Null if the pictures are not there.
        /// </summary>
        internal static Skin My;
        private const int MyPlace = 9000;                             // its place in "wear_handle": far behind the list, so the list can grow
        private static string MyFile(string name) => Path.Combine(Path.Combine(BepInEx.Paths.ConfigPath, "DoggoLeveling-handle"), name + ".jpg");

        internal static void Init()
        {
            Repeat = Plugin.Cfg.Bind("Grips and handles", "PatternRepeat", 12, new BepInEx.Configuration.ConfigDescription(
                "How often the custom patterns repeat. More = smaller patterns.", new BepInEx.Configuration.AcceptableValueRange<int>(1, 30)));
            Repeat.SettingChanged += (_, __) => { foreach (var s in All) if (s.Paint != null && made.TryGetValue(s.Id, out var mat) && mat != null) Resize(mat); };
            // The two single fox handles are gone. The one with both was last, two places further on.
            if (Progress.Get("wear_handle") > All.Length && Progress.Get("wear_handle") != MyPlace) Progress.Put("wear_handle", All.Length);
            if (File.Exists(MyFile("my_handle")) && File.Exists(MyFile("my_handle_handle")) && File.Exists(MyFile("my_handle_grip")))
            {
                My = new Skin { Id = "my_handle", Name = "My own picture", Main = Rgb(0x4A3D2C), Painted = true };
                My.Picture = Load(My.Id);
            }
            foreach (var s in All)
                if (s.Painted) s.Picture = Load(s.Id);                 // the small one, for the shop
                else if (s.Custom) s.Picture = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, true) { name = "DoggoLeveling_" + s.Id, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave };
        }

        /// <summary>One picture per frame, so the game doesn't freeze while it starts.</summary>
        private static void PaintNext()
        {
            while (painted < All.Length && All[painted].Paint == null) painted++;
            if (painted >= All.Length) return;
            var s = All[painted++];
            var px = new Color[Pixels * Pixels];
            for (int y = 0; y < Pixels; y++) for (int x = 0; x < Pixels; x++) { var c = s.Paint(x / (float)Pixels, y / (float)Pixels); c.a = 1f; px[y * Pixels + x] = c; }
            s.Picture.SetPixels(px);
            s.Picture.Apply(true);
        }

        /// <summary>A picture from inside the mod, or null.</summary>
        private static Texture2D Load(string name)
        {
            using (var stream = name.StartsWith("my_handle") ? File.OpenRead(MyFile(name)) : typeof(Skins).Assembly.GetManifestResourceStream(name + ".jpg"))
            {
                if (stream == null) { Safe.Log?.LogWarning(name + ".jpg is missing from the mod"); return null; }
                var bytes = new System.IO.MemoryStream();
                stream.CopyTo(bytes);
                var t = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = "DoggoLeveling_" + name, hideFlags = HideFlags.HideAndDontSave };
                if (!t.LoadImage(bytes.ToArray())) return null;
                t.Compress(true);
                t.anisoLevel = 4;
                return t;
            }
        }

        private static void Resize(Material mat)
        {
            foreach (var p in new[] { "_MainTex", "_BaseMap" }) if (mat.HasProperty(p)) mat.SetTextureScale(p, Vector2.one * Repeat.Value);
        }

        // ---- shop ----

        private static readonly HashSet<string> earned = new HashSet<string>();      // by the game's achievements

        internal static bool Have(Skin s) => s == My || Progress.Get("own_" + s.Id) == 1 || earned.Contains(s.Id);
        internal static int Bought { get { int c = 0; foreach (var s in All) if (Progress.Get("own_" + s.Id) == 1) c++; return c; } }

        private static string Slot(Skin s) => s.Grip ? "wear_grip" : "wear_handle";
        internal static bool Wears(Skin s) => Worn(s.Grip) == s;

        private static Skin Worn(bool grip)
        {
            int i = Progress.Get(grip ? "wear_grip" : "wear_handle") - 1;
            if (!grip && i == MyPlace - 1) return My;
            return i >= 0 && i < All.Length && All[i].Grip == grip && Have(All[i]) ? All[i] : null;
        }

        internal static void Buy(Skin s)
        {
            if (Have(s) || !Progress.Spend(Cost)) return;
            Progress.Unlock("own_" + s.Id);
            Wear(s);
        }

        internal static void Wear(Skin s)
        {
            if (!Have(s)) return;
            Progress.Put(Slot(s), s == My ? MyPlace : Array.IndexOf(All, s) + 1);
            next = 0f;
            Plugin.Say("You now use: " + s.Name);
        }

        internal static void TakeOff(Skin s)
        {
            Progress.Put(Slot(s), 0);
            next = 0f;
            Plugin.Say("Back to your own");
        }

        // ---- putting it on ----

        private static readonly FieldInfo fNetMats = Safe.Field(typeof(NetworkCosmetics), "handleMat"), fNetLeft = Safe.Field(typeof(NetworkCosmetics), "leftHandle"),
            fNetRight = Safe.Field(typeof(NetworkCosmetics), "rightHandle"), fAchievements = Safe.Field(typeof(Cosmetics), "achievements"),
            fNamed = Safe.Field(typeof(CustomHandles), "customHandles");
        private static readonly Dictionary<string, Material> made = new Dictionary<string, Material>();
        private static float next;
        private static Cosmetics rig;
        private static bool rigOurs;
        private static NetworkCosmetics avatar;          // mine, that others see
        private static float avatarSince;
        private static string sent = "";

        internal static void Clear() { rig = null; rigOurs = false; avatar = null; sent = ""; }

        internal static void Tick()
        {
            if (painted < All.Length) PaintNext();
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            Skin grip = Worn(true), handle = Worn(false);
            if (handle != null && handle.Named > 0) grip = null;         // it covers both
            int g = grip != null && !grip.Custom ? grip.Index : PlayerPrefs.GetInt("WeaponGrip", 8), own = PlayerPrefs.GetInt("HandleMatActive", 1);
            int m = handle != null && !handle.Custom && handle.Named == 0 ? handle.Index : own >= 1 && own <= 6 ? own : 1;
            float hue = PlayerPrefs.GetFloat("HandleH", 0f), sat = PlayerPrefs.GetFloat("HandleS", 0f), val = PlayerPrefs.GetFloat("HandleV", 0.3f);
            if (handle != null && handle.Custom) { m = 1; Color.RGBToHSV(handle.Main, out hue, out sat, out val); }
            bool any = grip != null || handle != null;
            Mine(any, grip, handle, g, m, Color.HSVToRGB(hue, sat, val), own);
            if (PhotonNetwork.InRoom) Room(any, grip, handle, g, m, hue, sat, val, own);
        }

        /// <summary>The blades in my own hands.</summary>
        private static void Mine(bool any, Skin grip, Skin handle, int g, int m, Color colour, int own)
        {
            if (rig == null) { rig = UnityEngine.Object.FindObjectOfType<Cosmetics>(); rigOurs = false; }
            if (rig == null || rig.handleMat == null) return;
            var ach = Safe.Get<Achievements>(rig, fAchievements);
            if (ach != null && ach.achievementsList != null)
                foreach (var s in All)
                    if (s.Achievement >= 0 && s.Achievement < ach.achievementsList.Length && ach.achievementsList[s.Achievement] != null && ach.achievementsList[s.Achievement].Unlocked) earned.Add(s.Id);
            if (!any && !rigOurs) return;
            if (rig.handleMat.Length <= PlainGrip || g < 0 || g >= rig.handleMat.Length || m >= rig.handleMat.Length) return;
            if (!any && own == 7)                        // a supporter's own handles: the game puts them back itself
            {
                rigOurs = false;
                var ch = rig.GetComponent<CustomHandles>();
                if (ch != null) ch.CustomHandle();
                return;
            }
            if (handle != null && handle.Named > 0)
            {
                var ch = rig.GetComponent<CustomHandles>();
                if (ch == null) ch = UnityEngine.Object.FindObjectOfType<CustomHandles>();
                var all = ch != null ? Safe.Get<Material[]>(ch, fNamed) : null;
                int l = NamedLeft(handle.Named);
                if (all == null || l + 1 >= all.Length) return;
                Put(rig.leftHandle, all[l], all[l]);
                Put(rig.rightHandle, all[l + 1], all[l + 1]);
                rigOurs = true;
                return;
            }
            var mat = handle != null && handle.Custom ? Ours(handle, rig.handleMat) : Copy(rig.handleMat[m], m, colour);
            var gm = handle != null && handle.Painted ? Ours(handle, rig.handleMat, true) : grip != null && grip.Custom ? Ours(grip, rig.handleMat) : rig.handleMat[g];
            Put(rig.leftHandle, gm, mat);
            Put(rig.rightHandle, gm, mat);
            rigOurs = any;
        }

        /// <summary>My avatar for the others, and other players' custom handles for me.</summary>
        private static void Room(bool any, Skin grip, Skin handle, int g, int m, float hue, float sat, float val, int own)
        {
            int customGrip = Number(grip);
            Link.Publish(PlayerKey, Number(handle));
            Link.Publish(GripKey, customGrip);
            foreach (var nc in UnityEngine.Object.FindObjectsOfType<NetworkCosmetics>())
            {
                var pv = nc.photonView;
                if (pv == null || pv.Owner == null) continue;
                if (pv.IsMine) Tell(nc, pv, any, handle != null ? handle.Named : 0, customGrip, g, m, hue, sat, val, own);
                Skin h = Theirs(pv.Owner, PlayerKey, false), gr = Theirs(pv.Owner, GripKey, true);
                MeshRenderer left = Safe.Get<MeshRenderer>(nc, fNetLeft), right = Safe.Get<MeshRenderer>(nc, fNetRight);
                if ((h == null && gr == null) || (!pv.IsMine && !Link.Is(Link.See))) continue;
                var mats = Safe.Get<Material[]>(nc, fNetMats);
                if (mats == null || mats.Length <= PlainGrip) continue;
                Material hm = h != null ? Ours(h, mats) : null, gm = h != null && h.Painted ? Ours(h, mats, true) : gr != null ? Ours(gr, mats) : null;
                Put(left, gm, hm);
                Put(right, gm, hm);
            }
        }

        private static int Number(Skin s) => s != null && s != My && s.Custom ? Array.IndexOf(All, s) + 1 : 0;

        /// <summary>The custom handle or grip a player says they wear, or null.</summary>
        private static Skin Theirs(Photon.Realtime.Player p, string key, bool grip)
        {
            if (p.CustomProperties == null || !p.CustomProperties.TryGetValue(key, out object o) || !(o is int i) || i < 1 || i > All.Length) return null;
            var s = All[i - 1];
            return s.Custom && s.Grip == grip ? s : null;
        }

        /// <summary>The game's own message, so everyone sees grips and patterns, with or without this mod.</summary>
        private static void Tell(NetworkCosmetics nc, PhotonView pv, bool any, int named, int customGrip, int g, int m, float hue, float sat, float val, int own)
        {
            if (avatar != nc)
            {
                if (avatar != null) return;              // a second one of mine is a decoy from another mod
                avatar = nc;
                avatarSince = Time.unscaledTime;
                sent = "";
            }
            if (Time.unscaledTime - avatarSince < 2f) return;        // after the game sent my normal look
            string now = named > 0 ? "named " + named : any ? $"{customGrip} {g} {m} {hue} {sat} {val}" : "";
            if (now == sent) return;
            sent = now;
            if (!any && own == 7) { nc.SetCustomHandle(); return; }
            if (named > 0) { pv.RPC("CustomHandle", RpcTarget.AllBuffered, NamedLeft(named), NamedLeft(named) + 1); return; }
            pv.RPC("EditHandles", RpcTarget.AllBuffered, g, m, hue, sat, val);
        }

        /// <summary>Its left handle in the game's list; the right one is next. The list skips a place after the 11th.</summary>
        private static int NamedLeft(int named) => named * 2 - (named > 11 ? 0 : 1);

        private static void Put(MeshRenderer r, Material grip, Material handle)
        {
            if (r == null) return;
            var now = r.sharedMaterials;
            if (now.Length < 2 || ((handle == null || now[1] == handle) && (grip == null || now[0] == grip))) return;
            if (grip != null) now[0] = grip;
            if (handle != null) now[1] = handle;
            r.sharedMaterials = now;
        }

        /// <summary>Its material. Painted ones have a second one, for the grip.</summary>
        private static Material Ours(Skin s, Material[] mats, bool gripPart = false)
        {
            string k = gripPart ? s.Id + "_grip" : s.Id;
            if (made.TryGetValue(k, out var mat) && mat != null) return mat;
            mat = new Material(mats[s.Grip || gripPart ? PlainGrip : 1]) { name = "DoggoLeveling_" + k, hideFlags = HideFlags.HideAndDontSave };
            var picture = s.Painted ? Load(s.Id + (gripPart ? "_grip" : "_handle")) : s.Picture;
            foreach (var p in new[] { "_MainTex", "_BaseMap" })
                if (mat.HasProperty(p)) { mat.SetTexture(p, picture); mat.SetTextureOffset(p, Vector2.zero); mat.SetTextureScale(p, Vector2.one); }
            foreach (var p in new[] { "_Color", "_BaseColor" }) if (mat.HasProperty(p)) mat.SetColor(p, Color.white);
            if (!s.Painted) Resize(mat);
            return made[k] = mat;
        }

        /// <summary>One of the game's patterns in my colour, without touching the game's own copy.</summary>
        private static Material Copy(Material from, int index, Color colour)
        {
            string k = "game" + index;
            if (!made.TryGetValue(k, out var mat) || mat == null) made[k] = mat = new Material(from) { hideFlags = HideFlags.HideAndDontSave };
            if (mat.color != colour) mat.color = colour;
            return mat;
        }
    }
}
