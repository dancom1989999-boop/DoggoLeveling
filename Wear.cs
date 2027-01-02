// Custom blades and capes from the shop. What there is, is in art/wear.txt; the pictures are in art/wear.pak.
// Players with DoggoLeveling see each other's. Everyone else sees your normal blades and your normal cape: nothing in the game's
// own customize menu is changed. Your own cape is something others see on you, you can't see it yourself.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Globalization;
using System.Reflection;
using AoQShared;
using HighlightPlus;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal sealed class Look
    {
        internal bool Cape;
        internal string Id, Name, Fx;
        internal int Price;
        internal float Glow, From;
        internal Color Main, One, Two;
        internal string Key => (Cape ? "own_cape_" : "own_blade_") + Id;
        internal string Pic => (Cape ? "c_" : "b_") + Id;
    }

    internal static class Wear
    {
        private const string BladeKey = "dgBlade", CapeKey = "dgCape";
        internal static Look[] Blades = new Look[0], Capes = new Look[0];
        internal static BepInEx.Configuration.ConfigEntry<bool> Effects;

        internal static void Init()
        {
            Effects = Plugin.Cfg.Bind("Blades and capes", "Effects", true, "Flames, mist, sparks and so on around custom blades.");
            var blades = new List<Look>();
            var capes = new List<Look>();
            foreach (var line in Pics.Lines("wear.txt"))
            {
                var a = line.Split('|');
                if (a.Length < 10 || line[0] == '#') continue;
                var l = new Look
                {
                    Cape = a[0] == "cape", Id = a[1], Name = a[2], Price = int.Parse(a[3]), Main = Rgb(a[4]), Glow = F(a[5]), From = F(a[6]), Fx = a[7], One = Rgb(a[8]), Two = Rgb(a[9])
                };
                (l.Cape ? capes : blades).Add(l);
            }
            Blades = blades.ToArray();
            Capes = capes.ToArray();
            Cloaks.Init();
        }

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        private static Color Rgb(string s) => Skins.Rgb(Convert.ToInt32(s, 16));

        // ---- shop ----

        internal static bool Have(Look l) => Progress.Get(l.Key) == 1;
        private static Look[] List(bool cape) => cape ? Capes : Blades;
        private static string Slot(bool cape) => cape ? "wear_cape" : "wear_blade";
        internal static Look Worn(bool cape) { var l = List(cape); int i = Progress.Get(Slot(cape)) - 1; return i >= 0 && i < l.Length && Have(l[i]) ? l[i] : null; }
        internal static int Bought { get { int c = 0; foreach (var l in Blades) if (Have(l)) c++; foreach (var l in Capes) if (Have(l)) c++; return c; } }

        internal static void Buy(Look l)
        {
            if (Have(l) || l.Price <= 0 || !Progress.Spend(l.Price)) return;
            Progress.Unlock(l.Key);
            Sfx.Me("buy");
            Use(l);
        }

        internal static void Use(Look l)
        {
            if (!Have(l)) return;
            Progress.Put(Slot(l.Cape), Array.IndexOf(List(l.Cape), l) + 1);
            next = 0f;
            Plugin.Say(l.Cape ? $"You wear the {l.Name}. Others with this mod see it on you" : "You now use: " + l.Name);
        }

        internal static void TakeOff(Look l)
        {
            Progress.Put(Slot(l.Cape), 0);
            next = 0f;
            Plugin.Say("Back to your own");
        }

        // ---- putting it on ----

        private static readonly FieldInfo fHandleL = Safe.Field(typeof(NetworkCosmetics), "leftHandle"), fHandleR = Safe.Field(typeof(NetworkCosmetics), "rightHandle");
        /// <summary>How the game puts the handle into a hand: 40 degrees up, and its middle a bit under the hand.</summary>
        internal static readonly Quaternion Grip = Quaternion.Euler(-40f, 0f, 0f);
        internal static readonly Vector3 GripAt = new Vector3(0f, -0.066f, -0.008f);
        /// <summary>The hand of another player, like leftHandAnchor and rightHandAnchor of my own. The handle's own place is far beside what you see of it.</summary>
        internal static bool Hand(NetworkCosmetics nc, bool right, out Vector3 at, out Quaternion turn)
        {
            var h = nc != null ? Safe.Get<MeshRenderer>(nc, right ? fHandleR : fHandleL) : null;
            at = Vector3.zero; turn = Quaternion.identity;
            if (h == null || !h.gameObject.activeInHierarchy) return false;
            var blade = Quaternion.LookRotation(-h.transform.forward, h.transform.up);       // the blade points along -z
            at = h.transform.position + blade * new Vector3(0.129f, -0.003f, -0.341f);
            turn = blade * Quaternion.Inverse(Grip);
            return true;
        }

        private static readonly FieldInfo fLeft = Safe.Field(typeof(NetworkCosmetics), "leftBlade"), fRight = Safe.Field(typeof(NetworkCosmetics), "rightBlade"),
            fCloak = Safe.Field(typeof(NetworkCosmetics), "cloak"), fMesh = Safe.Field(typeof(NetworkCosmetics), "cloakMesh"), fCloaks = Safe.Field(typeof(NetworkCosmetics), "cloaks"),
            fMats = Safe.Field(typeof(NetworkCosmetics), "handleMat"),
            fOwnCloak = Safe.Field(typeof(Cosmetics), "cloak"), fOwnMesh = Safe.Field(typeof(Cosmetics), "cloakMesh"), fOwnCloaks = Safe.Field(typeof(Cosmetics), "cloaks");

        /// <summary>What something looked like before.</summary>
        private sealed class Before
        {
            internal Look On;
            internal readonly Dictionary<Renderer, Material[]> Mats = new Dictionary<Renderer, Material[]>();
            internal readonly Dictionary<MeshFilter, Mesh> Shapes = new Dictionary<MeshFilter, Mesh>();
            internal Color Flash, Over;
            internal GameObject Fx;
            internal bool Hidden;
        }

        private static readonly Dictionary<int, Before> before = new Dictionary<int, Before>();
        private static readonly Dictionary<string, Material> made = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Texture2D> glowing = new Dictionary<string, Texture2D>();
        private static Cosmetics rig;
        private static global::Blades own;
        private static float next;

        internal static void Soon() => next = 0f;
        internal static void Clear() { Cloaks.Clear(); before.Clear(); rig = null; own = null; next = 0f; }

        internal static void Tick()
        {
            if (Time.unscaledTime < next || Blades.Length == 0) return;
            next = Time.unscaledTime + 1f;
            Look blade = Worn(false), cape = Worn(true);
            if (rig == null) rig = Object.FindObjectOfType<Cosmetics>();
            if (rig != null && rig.handleMat != null && rig.handleMat.Length > 1)
            {
                Blade(rig.leftBlade, blade, rig.handleMat, true);
                Blade(rig.rightBlade, blade, rig.handleMat, true);
                if (own == null) own = Lists.One<global::Blades>(3f);
                if (own != null)                         // the spare ones at your hips
                    foreach (var g in new[] { own.bladeL1, own.bladeL2, own.bladeL3, own.bladeL4, own.bladeR1, own.bladeR2, own.bladeR3, own.bladeR4 }) Blade(g, blade, rig.handleMat, false);
            }
            if (rig != null)                                 // on me too, as my own mirror shows me: also alone, where nobody else has a cape to look at
            {
                var mesh = Safe.Get<SkinnedMeshRenderer>(rig, fOwnMesh);
                Cape(rig.GetInstanceID(), mesh, Safe.Get<GameObject>(rig, fOwnCloak), Safe.Get<Material[]>(rig, fOwnCloaks), cape);
                Cloaks.Dress(mesh, Cloaks.Worn, cape);
            }
            if (!PhotonNetwork.InRoom) return;
            Link.Publish(BladeKey, Progress.Get(Slot(false)) > 0 && blade != null ? Array.IndexOf(Blades, blade) + 1 : 0);
            Link.Publish(CapeKey, cape != null ? Array.IndexOf(Capes, cape) + 1 : 0);
            Link.Publish(Cloaks.RoomKey, Cloaks.Worn);
            foreach (var nc in Lists.Of<NetworkCosmetics>(2f))
            {
                var pv = nc.photonView;
                if (pv == null || pv.Owner == null) continue;
                bool see = pv.IsMine || Link.Is(Link.See);
                var mats = Safe.Get<Material[]>(nc, fMats);
                if (mats != null && mats.Length > 1)
                {
                    var b = see ? Theirs(pv.Owner, BladeKey, Blades) : null;
                    Blade(Safe.Get<GameObject>(nc, fLeft), b, mats, !pv.IsMine);
                    Blade(Safe.Get<GameObject>(nc, fRight), b, mats, !pv.IsMine);
                }
                Cape(nc.GetInstanceID(), Safe.Get<SkinnedMeshRenderer>(nc, fMesh), Safe.Get<GameObject>(nc, fCloak), Safe.Get<Material[]>(nc, fCloaks), see ? Theirs(pv.Owner, CapeKey, Capes) : null);
                Cloaks.Dress(Safe.Get<SkinnedMeshRenderer>(nc, fMesh), see && pv.Owner.CustomProperties.TryGetValue(Cloaks.RoomKey, out object sh) && sh is int shape ? shape : 0, see ? Theirs(pv.Owner, CapeKey, Capes) : null);
            }
        }

        private static Look Theirs(Photon.Realtime.Player p, string key, Look[] list) =>
            p.CustomProperties != null && p.CustomProperties.TryGetValue(key, out object o) && o is int i && i > 0 && i <= list.Length ? list[i - 1] : null;

        private static void Blade(GameObject go, Look l, Material[] mats, bool fx)
        {
            if (go == null) return;
            int id = go.GetInstanceID();
            if (!before.TryGetValue(id, out var b)) { if (l == null) return; before[id] = b = new Before(); }
            var flash = go.GetComponent<WeaponFlash>();
            var glow = go.GetComponent<HighlightEffect>();
            if (b.On == null && l != null)               // remember the colours of its owner
            {
                if (flash != null) b.Flash = flash.flashColour;
                if (glow != null) b.Over = glow.overlayColor;
            }
            if (b.On != l && b.Fx != null) { Object.Destroy(b.Fx); b.Fx = null; }
            if (l == null)
            {
                if (b.On == null) return;
                foreach (var kv in b.Mats) if (kv.Key != null) kv.Key.sharedMaterials = kv.Value;
                b.Mats.Clear();
                foreach (var kv in b.Shapes) if (kv.Key != null) kv.Key.sharedMesh = kv.Value;
                b.Shapes.Clear();
                if (flash != null) flash.flashColour = b.Flash;
                if (glow != null) glow.overlayColor = b.Over;
                b.On = null;
                return;
            }
            var mat = BladeMat(l, mats[1]);
            if (mat == null) return;
            MeshRenderer main = null;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var now = r.sharedMaterials;
                if (main == null) main = r;
                Shape(b, r.GetComponent<MeshFilter>(), l);
                if (now.Length == 0 || now[0] == mat) continue;
                b.Mats[r] = now;
                var all = new Material[now.Length];
                for (int i = 0; i < all.Length; i++) all[i] = mat;
                r.sharedMaterials = all;
            }
            if (flash != null) flash.flashColour = l.Main;
            if (glow != null) glow.overlayColor = l.Main;
            b.On = l;
            bool want = fx && Effects.Value && l.Fx != "none" && main != null;
            if (want && b.Fx == null) b.Fx = Around(main, l);
            else if (!want && b.Fx != null) { Object.Destroy(b.Fx); b.Fx = null; }
        }

        // ---- the shapes: art/blades.bin, made by quest/tools/blades.py. Only what you see: the game works out every hit with its own boxes ----

        private static readonly float[,] ends = { { -7.85f, 5.084f }, { -7.85f, 4.367f }, { 0.354f, 4.367f }, { -7.85f, 1.159f } };       // the game's blade: whole, without its root, the stub, the end that broke off
        private static Mesh[] shapes;
        private const string ShapeName = "DoggoLeveling_Shape";

        private static void Shape(Before b, MeshFilter f, Look l)
        {
            var now = f != null ? f.sharedMesh : null;
            if (now == null) return;
            if (!now.name.StartsWith(ShapeName, StringComparison.Ordinal)) b.Shapes[f] = now;       // the game's own; also when it just put another one there
            else if (!b.Shapes.TryGetValue(f, out now) || now == null) return;
            if (shapes == null) shapes = Load();
            var box = now.bounds;
            int blade = Array.IndexOf(Blades, l), kind = -1;
            for (int i = 0; i < 4; i++) if (Mathf.Abs(box.min.z - ends[i, 0]) < 0.05f && Mathf.Abs(box.max.z - ends[i, 1]) < 0.05f) kind = i;
            if (kind < 0 || blade < 0 || blade * 4 + kind >= shapes.Length) { if (f.sharedMesh != now) f.sharedMesh = now; b.Shapes.Remove(f); return; }
            var want = shapes[blade * 4 + kind];
            if (f.sharedMesh != want) f.sharedMesh = want;
        }

        private static Mesh[] Load()
        {
            using (var s = typeof(Wear).Assembly.GetManifestResourceStream("blades.bin"))
            {
                if (s == null) { Safe.Log.LogWarning("The shapes of the blades are missing from the mod"); return new Mesh[0]; }
                using (var r = new System.IO.BinaryReader(s))
                {
                    var all = new Mesh[r.ReadInt32() * 4];
                    for (int k = 0; k < all.Length; k++)
                    {
                        int vn = r.ReadInt32(), tn = r.ReadInt32();
                        Vector3[] v = new Vector3[vn], n = new Vector3[vn];
                        var uv = new Vector2[vn];
                        var t = new int[tn];
                        for (int i = 0; i < vn; i++) v[i] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * (10f / 32767f);
                        for (int i = 0; i < vn; i++) n[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f;
                        for (int i = 0; i < vn; i++) uv[i] = new Vector2(v[i].y / 12.934f * 4f + 0.5f, (5.084f - v[i].z) / 12.934f * 4f);
                        for (int i = 0; i < tn; i++) t[i] = r.ReadUInt16();
                        all[k] = new Mesh { name = ShapeName + k, hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = n, uv = uv, triangles = t };
                        all[k].RecalculateBounds();
                    }
                    return all;
                }
            }
        }

        private static void Cape(int id, SkinnedMeshRenderer mesh, GameObject cloak, Material[] cloaks, Look l)
        {
            if (mesh == null) return;
            if (!before.TryGetValue(id, out var b)) { if (l == null) return; before[id] = b = new Before(); }
            if (l == null)
            {
                if (b.On == null) return;
                if (b.Mats.TryGetValue(mesh, out var old)) mesh.sharedMaterials = old;
                b.Mats.Clear();
                if (b.Hidden && cloak != null) cloak.SetActive(false);
                b.On = null;
                return;
            }
            var mat = CapeMat(l, cloaks);
            if (mat == null) return;
            if (b.On == null) b.Hidden = cloak != null && !cloak.activeSelf;       // someone without a cape
            if (cloak != null && !cloak.activeSelf) cloak.SetActive(true);
            b.On = l;
            if (mesh.sharedMaterial == mat) return;
            b.Mats[mesh] = mesh.sharedMaterials;                                    // also when they just picked another one of the game's
            mesh.sharedMaterials = new[] { mat };
        }

        // ---- materials ----

        /// <summary>The picture, with how much each bit glows as its transparency (that is where the game's shader looks).</summary>
        private static Texture2D Glowing(Look l)
        {
            if (glowing.TryGetValue(l.Pic, out var t) && t != null) return t;
            var from = Pics.Get(l.Pic);
            if (from == null) return null;
            var px = from.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                float bright = Mathf.Max(px[i].r, Mathf.Max(px[i].g, px[i].b)) / 255f;
                px[i].a = (byte)(255f * l.Glow * Mathf.Clamp01((bright - l.From) / Mathf.Max(0.05f, 1f - l.From)));
            }
            t = new Texture2D(from.width, from.height, TextureFormat.RGBA32, true) { name = "DoggoLeveling_glow_" + l.Pic, wrapMode = TextureWrapMode.Mirror, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px);
            t.Apply(true);
            return glowing[l.Pic] = t;
        }

        private static Material BladeMat(Look l, Material plain)
        {
            if (made.TryGetValue(l.Pic, out var mat) && mat != null) return mat;
            var t = Glowing(l);
            if (t == null || plain == null) return null;
            mat = new Material(plain) { name = "DoggoLeveling_" + l.Pic, hideFlags = HideFlags.HideAndDontSave };
            foreach (var p in new[] { "_MainTex", "_BaseMap", "_Illum" })
                if (mat.HasProperty(p)) { mat.SetTexture(p, t); mat.SetTextureOffset(p, Vector2.zero); mat.SetTextureScale(p, Vector2.one); }
            foreach (var p in new[] { "_Color", "_BaseColor" }) if (mat.HasProperty(p)) mat.SetColor(p, Color.white);
            return made[l.Pic] = mat;
        }

        /// <summary>From one of the game's own capes, because that is drawn from both sides.</summary>
        private sealed class Fit { internal Task<Color32[]> Work; internal Material Mat; internal Texture2D Pic; internal float Used; internal int W, H; }
        private static readonly Dictionary<string, Fit> fits = new Dictionary<string, Fit>();
        /// <summary>The design as it has to be painted for this shape. Null: not ready yet, then it wears the usual one for a moment.</summary>
        internal static Material Fitted(Look l, int shape, Material like)
        {
            string key = l.Pic + "/" + shape;
            if (!fits.TryGetValue(key, out var f))
            {
                var from = Pics.Get(l.Pic);
                if (from == null || like == null) return null;
                foreach (var old in new List<string>(fits.Keys))      // what nobody has worn for a while
                    if (Time.unscaledTime - fits[old].Used > 60f && fits[old].Mat != null) { Object.Destroy(fits[old].Mat); Object.Destroy(fits[old].Pic); fits.Remove(old); }
                f = fits[key] = new Fit { W = from.width, H = from.height };
                var px = from.GetPixels32();
                int w = f.W, h = f.H;
                f.Work = Task.Run(() => Cloaks.Fit(px, w, h, shape));
            }
            f.Used = Time.unscaledTime;
            if (f.Mat != null) return f.Mat;
            if (f.Work == null || !f.Work.IsCompleted) { next = Mathf.Min(next, Time.unscaledTime + 0.1f); return null; }
            if (f.Work.IsFaulted) { Safe.WarnOnce("capefit", "a design for a shape: " + f.Work.Exception.InnerException.Message); return null; }
            f.Pic = new Texture2D(f.W, f.H, TextureFormat.RGBA32, true) { name = "DoggoLeveling_" + key, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            f.Pic.SetPixels32(f.Work.Result);
            f.Pic.Apply(true, true);
            f.Work = null;
            f.Mat = new Material(like) { name = "DoggoLeveling_" + key, hideFlags = HideFlags.HideAndDontSave };
            foreach (var p in new[] { "_MainTex", "_BaseMap", "_EmissionMap" }) if (f.Mat.HasProperty(p)) f.Mat.SetTexture(p, f.Pic);
            return f.Mat;
        }

        private static Material CapeMat(Look l, Material[] cloaks)
        {
            if (made.TryGetValue(l.Pic, out var mat) && mat != null) return mat;
            var t = Pics.Get(l.Pic);
            Material from = null;
            if (cloaks != null) foreach (var c in cloaks) if (c != null) { from = c; break; }
            if (t == null || from == null) return null;
            mat = new Material(from) { name = "DoggoLeveling_" + l.Pic, hideFlags = HideFlags.HideAndDontSave };
            foreach (var p in new[] { "_MainTex", "_BaseMap" })
                if (mat.HasProperty(p)) { mat.SetTexture(p, t); mat.SetTextureOffset(p, Vector2.zero); mat.SetTextureScale(p, Vector2.one); }
            foreach (var p in new[] { "_Color", "_BaseColor" }) if (mat.HasProperty(p)) mat.SetColor(p, Color.white);
            foreach (var p in new[] { "_DetailAlbedoMap", "_DetailMask", "_SpecGlossMap" }) if (mat.HasProperty(p)) mat.SetTexture(p, null);
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", t);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white * (l.Glow * 0.7f));
            if (mat.HasProperty("_EmissionIntensity")) mat.SetFloat("_EmissionIntensity", l.Glow * 0.7f);
            return made[l.Pic] = mat;
        }

        // ---- flames, mist and sparks ----

        private static Material dot, light;

        private static Material Dot(bool bright)
        {
            if (bright ? light != null : dot != null) return bright ? light : dot;
            const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x - (n - 1) / 2f, y - (n - 1) / 2f).magnitude / (n / 2f), a = Mathf.Clamp01(1f - d);
                    a *= a;
                    t.SetPixel(x, y, bright ? new Color(a, a, a, a) : new Color(1f, 1f, 1f, a));
                }
            t.Apply(false);
            var shader = (bright ? Shader.Find("Mobile/Particles/Additive") : null) ?? Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
            var m = new Material(shader) { mainTexture = t, hideFlags = HideFlags.HideAndDontSave };
            return bright ? light = m : dot = m;
        }

        private static GameObject Around(MeshRenderer blade, Look l)
        {
            var mesh = blade.GetComponent<MeshFilter>();
            if (mesh == null || mesh.sharedMesh == null) return null;
            var size = mesh.sharedMesh.bounds;
            var g = new GameObject("DoggoLeveling_BladeFx");
            g.transform.SetParent(blade.transform, false);
            g.transform.localPosition = size.center;
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;              // it stays behind when you swing
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.maxParticles = 90;
            float rate = 34f, life = 0.45f, small = 0.02f, big = 0.055f, speed = 0.05f, up = 0f;
            bool bright = true, shrink = true;
            switch (l.Fx)
            {
                case "flame": rate = 60f; life = 0.42f; small = 0.035f; big = 0.085f; up = 1.5f; break;
                case "mist": rate = 26f; life = 1f; small = 0.05f; big = 0.12f; up = -0.12f; shrink = false; break;
                case "ember": rate = 26f; life = 0.9f; small = 0.008f; big = 0.022f; speed = 0.25f; up = 0.8f; break;
                case "spark": rate = 40f; life = 0.16f; small = 0.012f; big = 0.045f; speed = 0.9f; break;
                case "drip": rate = 18f; life = 0.6f; small = 0.01f; big = 0.026f; speed = 0.02f; up = -3.5f; break;
                case "smoke": rate = 24f; life = 0.9f; small = 0.05f; big = 0.12f; up = 0.35f; bright = false; shrink = false; break;
                case "stars": rate = 16f; life = 0.7f; small = 0.008f; big = 0.026f; speed = 0.08f; up = 0.06f; break;
            }
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSize = new ParticleSystem.MinMaxCurve(small, big);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, speed);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            float strong = l.Fx == "mist" ? 0.3f : l.Fx == "smoke" ? 0.4f : 0.85f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(l.One.r, l.One.g, l.One.b, strong), new Color(l.Two.r, l.Two.g, l.Two.b, strong));
            var emit = ps.emission;
            emit.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size.size;
            if (up != 0f)
            {
                var force = ps.forceOverLifetime;
                force.enabled = true;
                force.space = ParticleSystemSimulationSpace.World;
                force.y = up;
            }
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var ramp = new Gradient();
            ramp.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(l.Fx == "flame" ? new Color(1f, 0.45f, 0.25f) : Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(ramp);
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, shrink ? AnimationCurve.Linear(0f, 1f, 1f, 0.15f) : AnimationCurve.Linear(0f, 0.5f, 1f, 1f));
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Dot(bright);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 0.2f;
            ps.Play();
            return g;
        }
    }
}
