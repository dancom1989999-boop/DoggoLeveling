// The better maps live: day and night, stars and a moon, birds, crickets, fireflies and lamps that glow. The same as sky.c of the Quest version.
// The code of a map says when all of it stands (Sky.Place) and may name its far mountains (Sky.Far) and its lamps (Sky.Lamps). Everything is undone when it goes.
using System.Collections.Generic;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Sky
    {
        // ---- the time ----
        // A day takes 14 minutes. The host tells the room once a minute where it is, and once more when somebody comes in, so everybody has the same time.
        private const float Day = 840f;
        private const string Key = "dgDay";
        internal static readonly string[] Modes = { "They go round", "Always day", "Always night" };
        internal static ConfigEntry<bool> Birds, Hoppers;
        internal static ConfigEntry<string> Mode;
        private static float when = 0.1f, dark, nextWord, nextHear;      // 0 .5 day, .5 .6 evening, .6 .9 night, .9 1 morning
        private static int mode, heardWord = -1, people;
        private static bool hadWord, fogOurs;
        private static float burn, burnWant;
        /// <summary>The forest is on fire: everything glows red, and it flickers.</summary>
        internal static void Burn(float much) => burnWant = much;
        private static Color fogWas, fogSet;
        private static int fogScene, place, ticked = -1;

        /// <summary>What is different about a map: how thick the night is, its mist at night (and how much of that) and by day.</summary>
        private sealed class Look { internal float Veil, Much; internal Color Night, Day; internal bool Dark; }      // Dark: the map itself is at night, here the day is what is added
        private static readonly Look[] looks =
        {
            null,
            new Look { Veil = 0.58f, Night = new Color(0.05f, 0.07f, 0.13f), Much = 0.6f },
            new Look { Veil = 0.66f, Night = new Color(0.05f, 0.07f, 0.13f), Much = 0.7f },
            new Look { Dark = true, Day = new Color(0.56f, 0.60f, 0.63f), Much = 1f },
        };
        private static readonly Color Gain = new Color(1.35f, 1.30f, 1.10f);      // how much light the day adds where the map itself is dark

        /// <summary>The better map that stands now: 0 none, 1 Titan Forest, 2 Training, 3 Utgard.</summary>
        internal static int Place
        {
            get => place;
            set
            {
                if (value < 0 || value >= looks.Length) value = 0;
                if (value == 0) { lamps.Clear(); lampsOf.Clear(); far.Clear(); }
                if (value == place) return;
                burn = burnWant = 0f;
                FogBack(); Clear();
                place = value;
                dark = place != 0 && looks[place].Dark ? 1f : 0f;      // it begins the way the map is, and then the time comes
            }
        }
        /// <summary>How much of a night it is on the better map: 0 day, 1 night.</summary>
        internal static float Dark => place != 0 ? dark : 0f;
        private static GameObject veil;
        private static Material veilMat;
        private static Mesh veilMesh, birdMesh, cricketMesh;

        internal static void Init()
        {
            Birds = Plugin.Cfg.Bind("Maps", "Birds", true, "The better maps: birds, and their songs. Only for you.");
            Hoppers = Plugin.Cfg.Bind("Maps", "Grasshoppers", true, "The better maps: grasshoppers and crickets, and their song. Only for you.");
            Mode = Plugin.Cfg.Bind("Maps", "BetterTitanForestDay", Modes[0], new ConfigDescription("The better maps: day and night. In a server the host decides.", new AcceptableValueList<string>(Modes)));
        }

        private static float Smooth(float t) => Mathf.SmoothStep(0f, 1f, t);
        private static float DarkAt(float w) => w < 0.48f ? 0f : w < 0.62f ? Smooth((w - 0.48f) / 0.14f) : w < 0.88f ? 1f : 1f - Smooth((w - 0.88f) / 0.12f);
        internal static int Mine => Mathf.Max(0, System.Array.IndexOf(Modes, Mode.Value));
        internal static void Choose(int i) { if (Forest.Mine) Mode.Value = Modes[i]; else Plugin.Say("The host decides about day and night", true); }
        private static float Rnd(float a, float b) => UnityEngine.Random.Range(a, b);

        internal static string Status()
        {
            if (place == 0) return "";
            return mode != 0 ? Modes[mode] + "." : "Now it is " + (when < 0.48f ? "day" : when < 0.62f ? "evening" : when < 0.88f ? "night" : "morning") + ".";
        }

        private static void SayTime()
        {
            nextWord = Time.time + 60f;
            PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { Key, mode * 100000 + (int)(when * 10000f) } });
        }

        private static void TimeTick(float dt)
        {
            if (!PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient)
            {
                bool changed = mode != Mine;
                mode = Mine;
                if (PhotonNetwork.InRoom)
                {
                    if (!hadWord && Link.Room(Key) is int old) when = old % 100000 / 10000f;      // the last host may have had another time
                    hadWord = true;
                    int now = PhotonNetwork.CurrentRoom.PlayerCount;
                    if (changed || now > people || Time.time > nextWord) SayTime();
                    people = now;
                }
            }
            else if (Time.time > nextHear)
            {
                nextHear = Time.time + 1f;
                if (Link.Room(Key) is int w && w >= 0 && w != heardWord) { heardWord = w; mode = w / 100000 % 3; when = w % 100000 / 10000f; }
                hadWord = true;
            }
            when += dt / Day;
            if (when >= 1f) when -= 1f;
            dark = Mathf.MoveTowards(dark, mode == 1 ? 0f : mode == 2 ? 1f : DarkAt(when), dt * 0.12f);
        }

        /// <summary>The night is a thin dark blue veil around your eyes, and lamps are drawn after it: the light of the maps is painted on and can't be turned down.
        /// Where the map itself is dark, the day is a veil of light that makes everything behind it more than twice as bright.</summary>
        private static void VeilTick(Transform eye)
        {
            var look = looks[place];
            bool here = eye.position.y < 350f;                 // not in the rooms high above the map
            float night = look.Dark || !here ? 0f : dark, light = look.Dark && here ? 1f - dark : 0f, fire = here ? burn : 0f;
            float red = here && (when > 0.48f && when < 0.62f || when > 0.88f) ? Mathf.Sin(dark * Mathf.PI) : 0f;      // the light of a low sun
            if (night < 0.01f && light < 0.01f && fire < 0.01f)
            {
                Show(veil, false); Show(glare, false); Show(dome, false); Show(stars, false); Show(moon, false); Show(sun, false);
                lifted = Color.white; dayNow = 0f;
                FogBack(); FarTick();
                return;
            }
            var tint = new Color(0.02f + 0.16f * red, 0.035f + 0.045f * red, 0.10f - 0.06f * red, (AoQMM.ModMenu.IsOpen ? 0.35f : look.Veil) * night);      // less while you read the menu
            if (look.Dark) tint = new Color(0.55f, 0.24f, 0.08f, 0.14f * red);
            var gain = new Color(1f + Gain.r * light, 1f + Gain.g * light, 1f + Gain.b * light);
            lifted = gain; dayNow = light;
            FogTake();
            var fog = Color.Lerp(fogWas, look.Night, night * look.Much);
            if (look.Dark)
            {
                fog = Color.Lerp(fogWas, look.Day, light);
                fog = new Color(fog.r / gain.r, fog.g / gain.g, fog.b / gain.b);      // the veil of light comes over it, too
            }
            if (fire >= 0.01f)
            {
                float f = fire * (0.85f + 0.15f * Mathf.Sin(Time.time * 9f) * Mathf.Sin(Time.time * 3.7f));
                tint = new Color(Mathf.Lerp(0.02f, 0.62f, f), Mathf.Lerp(0.035f, 0.17f, f), Mathf.Lerp(0.1f, 0.02f, f), tint.a + (0.3f - tint.a * 0.4f) * f);
                fog = Color.Lerp(fog, new Color(0.42f, 0.13f, 0.04f), fire * 0.6f);
            }
            if (tint.a >= 0.01f)
            {
                if (veilMat == null) veilMat = Air.Plain("Sprites/Default", Texture2D.whiteTexture, 3600);
                if (veil == null && veilMat != null) veil = Bare("DoggoLeveling_Night", eye, VeilShape(), veilMat);
                if (veilMat != null) veilMat.color = tint;
            }
            Show(veil, tint.a >= 0.01f);
            if (light >= 0.01f)
            {
                if (glareMat == null) glareMat = Mix(UnityEngine.Rendering.BlendMode.DstColor, UnityEngine.Rendering.BlendMode.One, false, 2900) ?? Air.Plain("Sprites/Default", Texture2D.whiteTexture, 2900);      // before smoke, glass and the menu
                if (glare == null && glareMat != null) glare = Bare("DoggoLeveling_Day", eye, GlareShape(), glareMat);
                if (glareMat != null) glareMat.color = glareMat.shader.name == "Sprites/Default" ? new Color(0.75f, 0.78f, 0.8f, 0.16f * light) : new Color(Mathf.Sqrt(gain.r) - 1f, Mathf.Sqrt(gain.g) - 1f, Mathf.Sqrt(gain.b) - 1f, 1f);      // it is drawn twice
            }
            Show(glare, light >= 0.01f);
            FogSet(fog);
            FarTick();
            if (place != 1) HeavenTick(eye.position, look, fog, gain, light, red);      // the forest has a roof of leaves
        }

        private static void Show(GameObject go, bool yes) { if (go != null && go.activeSelf != yes) go.SetActive(yes); }

        private static GameObject Bare(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = Forest.Look(name, parent, mesh, mat);
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>A material that mixes with what is behind it in its own way. null: this game has none that can.</summary>
        private static Material Mix(UnityEngine.Rendering.BlendMode mine, UnityEngine.Rendering.BlendMode behind, bool depth, int queue)
        {
            foreach (string name in new[] { "Hidden/Internal-Colored", "Particles/Standard Unlit" })
            {
                var s = Shader.Find(name);
                if (s == null) continue;
                var m = new Material(s) { renderQueue = queue, hideFlags = HideFlags.HideAndDontSave };
                if (!m.HasProperty("_SrcBlend") || !m.HasProperty("_DstBlend") || !m.HasProperty("_ZWrite")) { Object.Destroy(m); continue; }
                m.SetInt("_SrcBlend", (int)mine); m.SetInt("_DstBlend", (int)behind); m.SetInt("_ZWrite", depth ? 1 : 0);
                if (m.HasProperty("_Cull")) m.SetInt("_Cull", 0);
                return m;
            }
            return null;
        }

        private static Mesh VeilShape()
        {
            if (veilMesh != null) return veilMesh;
            var v = new Vector3[8];
            for (int i = 0; i < 8; i++) v[i] = new Vector3((i & 1) != 0 ? 0.3f : -0.3f, (i & 2) != 0 ? 0.3f : -0.3f, (i & 4) != 0 ? 0.2f : -0.2f);
            var white = new Color32[8];
            for (int i = 0; i < 8; i++) white[i] = new Color32(255, 255, 255, 255);
            int[] side = { 0, 1, 3, 2, 4, 6, 7, 5, 0, 4, 5, 1, 2, 3, 7, 6, 0, 2, 6, 4, 1, 5, 7, 3 };
            var t = new List<int>();
            for (int i = 0; i < 24; i += 4) t.AddRange(new[] { side[i], side[i + 1], side[i + 2], side[i], side[i + 2], side[i + 3] });
            veilMesh = new Mesh { name = "DoggoLeveling_Night", hideFlags = HideFlags.HideAndDontSave, vertices = v, colors32 = white, triangles = t.ToArray() };
            veilMesh.RecalculateBounds();
            return veilMesh;
        }

        /// <summary>The same box with each side twice: one time can't make anything more than twice as bright.</summary>
        private static Mesh GlareShape()
        {
            if (glareMesh != null) return glareMesh;
            var one = VeilShape();
            var t = new List<int>(one.triangles);
            t.AddRange(one.triangles);
            glareMesh = new Mesh { name = "DoggoLeveling_Day", hideFlags = HideFlags.HideAndDontSave, vertices = one.vertices, colors32 = one.colors32, triangles = t.ToArray() };
            glareMesh.RecalculateBounds();
            return glareMesh;
        }

        // ---- the mist. A boss that changes it goes first: then it is left alone until it is as it was ----

        private static void FogTake()
        {
            int scene = SceneManager.GetActiveScene().handle;
            if (fogOurs && scene == fogScene) return;
            fogOurs = true; fogScene = scene;                  // a new level brings its own
            fogWas = fogSet = RenderSettings.fogColor;
        }

        private static void FogSet(Color c) { if (RenderSettings.fogColor == fogSet) RenderSettings.fogColor = fogSet = c; }

        private static void FogBack()
        {
            if (fogOurs && SceneManager.GetActiveScene().handle == fogScene) RenderSettings.fogColor = fogWas;
            fogOurs = false;
        }

        // ---- far mountains: no light and no mist reach them, so they get the colour of the mist ----

        private static readonly List<Material> far = new List<Material>();
        private static Material hideMat;
        private static bool hides;

        /// <summary>The far mountains of a map: they go dark and bright with the mist, and the stars are behind them.</summary>
        internal static void Far(GameObject go, Material mat)
        {
            if (go == null || mat == null) return;
            far.Add(mat);
            if (hideMat == null) hideMat = Mix(UnityEngine.Rendering.BlendMode.Zero, UnityEngine.Rendering.BlendMode.One, true, mat.renderQueue + 1);
            hides = hideMat != null;
            if (hides) Bare("DoggoLeveling_Behind", go.transform, go.GetComponent<MeshFilter>().sharedMesh, hideMat);
        }

        private static Color lifted = Color.white;      // how much brighter the day of a dark map makes everything
        private static float dayNow;
        /// <summary>For bright things of ours, or they turn plain white in that day.</summary>
        internal static Color Soft => new Color(1f / Mathf.Pow(lifted.r, 0.75f), 1f / Mathf.Pow(lifted.g, 0.75f), 1f / Mathf.Pow(lifted.b, 0.75f));

        private static void FarTick()
        {
            if (far.Count == 0) return;
            var c = Color.white;
            if (fogOurs) c = new Color(fogSet.r / Mathf.Max(0.02f, fogWas.r), fogSet.g / Mathf.Max(0.02f, fogWas.g), fogSet.b / Mathf.Max(0.02f, fogWas.b));
            float grey = (c.r + c.g + c.b) / 3f;
            c = Color.Lerp(c, new Color(grey, grey, grey), 0.5f);      // not too blue
            if (place == 3)                                    // the veil of day is drawn over them as well
            {
                float k = Mathf.Lerp(0.36f, 1.15f, dayNow);
                c = new Color(k / lifted.r, k / lifted.g, k * 1.04f / lifted.b);
            }
            foreach (var m in far) if (m != null) m.color = c;
        }

        // ---- the sky: at night a dark one with stars and a moon, over a dark map a bright one with a sun ----

        private const int Around = 32;
        private static readonly float[] Rows = { -16f, -5f, 0f, 4f, 9f, 16f, 26f, 40f, 62f, 90f };
        private static GameObject glare, dome, stars, moon, sun;
        private static Material glareMat, domeMat, starMat, moonMat, sunMat;
        private static Mesh glareMesh, domeMesh, starMesh, moonMesh, sunMesh;
        private static Texture2D lightsTex;
        private static readonly Color[] domeColours = new Color[(Around + 1) * 10];
        private static float nextDome;

        private static Vector3 Way(float around, float up) { float a = around * Mathf.Deg2Rad, u = up * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a) * Mathf.Cos(u), Mathf.Sin(u), Mathf.Cos(a) * Mathf.Cos(u)); }

        /// <summary>From the east over the south to the west. t: 0 it comes up, 1 it is gone.</summary>
        private static Vector3 Arc(float t, float high) => Way(90f + 180f * t, high * Mathf.Sin(t * Mathf.PI) - 3f);

        private static Mesh DomeShape()
        {
            if (domeMesh != null) return domeMesh;
            var v = new Vector3[domeColours.Length];
            var t = new List<int>();
            for (int r = 0; r < Rows.Length; r++)
                for (int k = 0; k <= Around; k++)
                {
                    int o = r * (Around + 1) + k;
                    v[o] = Way(k * 360f / Around, Rows[r]) * 960f;
                    if (r + 1 < Rows.Length && k < Around) t.AddRange(new[] { o, o + Around + 1, o + Around + 2, o, o + Around + 2, o + 1 });
                }
            domeMesh = new Mesh { name = "DoggoLeveling_Sky", hideFlags = HideFlags.HideAndDontSave, vertices = v, colors = domeColours, triangles = t.ToArray() };
            domeMesh.MarkDynamic();
            domeMesh.RecalculateBounds();
            return domeMesh;
        }

        /// <summary>A star on the left, the moon on the right, made with numbers.</summary>
        private static Texture2D Lights()
        {
            if (lightsTex != null) return lightsTex;
            const int n = 128;
            var px = new Color32[n * 2 * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, w = (y + 0.5f) / n * 2f - 1f, d = Mathf.Sqrt(u * u + w * w), edge = Mathf.Clamp01((1f - d) * 4f);
                    px[y * n * 2 + x] = new Color(1f, 1f, 1f, edge * Mathf.Clamp01(Mathf.Exp(-d * d * 40f) + 0.35f * Mathf.Exp(-d * 5f)));
                    float disc = Mathf.Clamp01((0.36f - d) * 40f), spots = Mathf.Clamp01((Mathf.PerlinNoise(u * 5f + 7f, w * 5f + 3f) - 0.42f) * 3.5f), rough = Mathf.PerlinNoise(u * 17f + 40f, w * 17f + 9f);
                    float b = 1f - 0.24f * spots - 0.1f * rough;
                    px[y * n * 2 + n + x] = new Color(b, b, Mathf.Min(1f, b * 1.03f), Mathf.Max(disc, edge * 0.3f * Mathf.Exp(-Mathf.Max(0f, d - 0.36f) * 6f)));
                }
            lightsTex = new Texture2D(n * 2, n, TextureFormat.RGBA32, true) { name = "DoggoLeveling_Moon", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            lightsTex.SetPixels32(px);
            lightsTex.Apply(true, true);
            return lightsTex;
        }

        private static void Quad(List<Vector3> v, List<Vector2> uv, List<Color> c, List<int> t, Vector3 way, float size, bool right, Color colour)
        {
            var q = Quaternion.LookRotation(way);
            int o = v.Count;
            for (int i = 0; i < 4; i++)
            {
                float x = i > 1 ? 1f : -1f, y = i == 1 || i == 2 ? 1f : -1f;
                v.Add(way * 975f + q * new Vector3(x * size, y * size, 0f));
                uv.Add(new Vector2((right ? 0.75f : 0.25f) + x * 0.245f, 0.5f + y * 0.49f));
                c.Add(colour);
            }
            t.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
        }

        private static Mesh LightShape(ref Mesh mesh, int kind)      // 0 the stars, 1 the moon, 2 the sun: they look at the middle
        {
            if (mesh != null) return mesh;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
            if (kind == 1) Quad(v, uv, c, t, Vector3.forward, 62f, true, Color.white);
            else if (kind == 2) Quad(v, uv, c, t, Vector3.forward, 150f, false, Color.white);
            else
            {
                var dice = new System.Random(7);
                float R() => (float)dice.NextDouble();
                for (int i = 0; i < 900; i++)
                {
                    float y = R() * 2f - 1f, a = R() * 6.2832f, s = Mathf.Sqrt(1f - y * y), big = R(), warm = R();
                    big *= big * big;
                    Quad(v, uv, c, t, new Vector3(Mathf.Cos(a) * s, y, Mathf.Sin(a) * s), 2.6f + 5f * big, false, new Color(0.8f + 0.2f * warm, 0.88f, 1f - 0.2f * warm, 0.35f + 0.65f * big));
                }
            }
            mesh = new Mesh { name = "DoggoLeveling_Stars", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetColors(c); mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void Heavenly(ref GameObject go, ref Material mat, ref Mesh mesh, int kind, int queue, Vector3 at, Quaternion turn, Color colour)
        {
            if (colour.a < 0.01f) { Show(go, false); return; }
            if (mat == null) mat = Air.Plain("Sprites/Default", Lights(), queue);
            if (mat == null) return;
            if (go == null) go = Bare("DoggoLeveling_Stars", null, LightShape(ref mesh, kind), mat);
            Show(go, true);
            mat.color = colour;
            go.transform.SetPositionAndRotation(at, turn);
        }

        private static void HeavenTick(Vector3 eye, Look look, Color fog, Color gain, float light, float red)
        {
            float night = look.Dark ? 0f : dark, much = Mathf.Max(look.Dark ? light : dark, red);
            float day = mode == 1 ? 0.35f : mode == 2 ? 2f : Mathf.Repeat(when - 0.93f, 1f) / 0.62f, moonAt = mode == 2 ? 0.4f : mode == 1 ? 2f : Mathf.Repeat(when - 0.5f, 1f) / 0.46f;
            var sunWay = Arc(Mathf.Clamp01(day), 52f);
            if (much >= 0.01f)
            {
                if (domeMat == null) domeMat = Air.Plain("Sprites/Default", Texture2D.whiteTexture, 2540);      // over the sky of the map, behind its mountains
                if (dome == null && domeMat != null) { dome = Bare("DoggoLeveling_Sky", null, DomeShape(), domeMat); nextDome = 0f; }
                if (dome != null) dome.transform.position = eye;
                if (dome != null && Time.time > nextDome)
                {
                    nextDome = Time.time + 0.15f;
                    float sink = when > 0.88f || when < 0.2f ? 90f : 270f;      // where the sky is red
                    Color low = look.Dark ? look.Day : new Color(fog.r * 1.1f, fog.g * 1.15f, fog.b * 1.35f), top = look.Dark ? new Color(0.34f, 0.51f, 0.76f) : new Color(0.03f, 0.05f, 0.14f);
                    for (int i = 0; i < domeColours.Length; i++)
                    {
                        float up = Rows[i / (Around + 1)], round = i % (Around + 1) * 360f / Around;
                        var c = Color.Lerp(low, top, Smooth(Mathf.Clamp01(up / 55f)));
                        if (look.Dark && day <= 1f) c = Color.Lerp(c, new Color(1f, 0.96f, 0.86f), 0.7f * Mathf.Pow(Mathf.Max(0f, Vector3.Dot(Way(round, up), sunWay)), 14f));
                        float a = look.Dark ? light : Mathf.Clamp01(night * 1.15f) * 0.97f;
                        float g = red * Mathf.Exp(-up * up / 260f) * (0.3f + 0.7f * Mathf.Pow(0.5f + 0.5f * Mathf.Cos((round - sink) * Mathf.Deg2Rad), 2f));
                        c = Color.Lerp(c, new Color(1f, 0.47f, 0.2f), g * 0.85f);
                        a += (1f - a) * g * 0.8f;
                        domeColours[i] = new Color(c.r / gain.r, c.g / gain.g, c.b / gain.b, a);
                    }
                    domeMesh.colors = domeColours;
                }
            }
            Show(dome, much >= 0.01f);
            var turn = Quaternion.AngleAxis(when * 360f, new Vector3(0f, 0.6f, 0.8f));
            Heavenly(ref stars, ref starMat, ref starMesh, 0, 3650, eye, turn, new Color(1f, 1f, 1f, far.Count > 0 && !hides ? 0f : Mathf.Clamp01((night - 0.45f) * 1.8f)));      // after the dark of the night
            Heavenly(ref moon, ref moonMat, ref moonMesh, 1, 3651, eye, Quaternion.LookRotation(Arc(Mathf.Clamp01(moonAt), 48f)), new Color(1f, 1f, 1f, moonAt > 1f || far.Count > 0 && !hides ? 0f : Mathf.Clamp01((night - 0.3f) * 1.6f)));
            Heavenly(ref sun, ref sunMat, ref sunMesh, 2, 2545, eye, Quaternion.LookRotation(sunWay), new Color(1f / gain.r, 0.95f / gain.g, 0.8f / gain.b, look.Dark && day <= 1f ? light : 0f));
        }

        // ---- lamps and windows get a soft light around them at night ----

        private struct Lamp { internal Vector3 At; internal float Size, Far; }
        private const int MostLamps = 64;
        private static readonly List<Lamp> lamps = new List<Lamp>(), lit = new List<Lamp>();
        private static readonly Dictionary<Mesh, Vector4[]> lampsOf = new Dictionary<Mesh, Vector4[]>();
        private static readonly Vector3[] lampV = new Vector3[MostLamps * 4];
        private static readonly Color32[] lampC = new Color32[MostLamps * 4];
        private static GameObject lampGo;
        private static Mesh lampMesh;
        private static Material lampMat;
        private static float nextLit, litTo;

        /// <summary>The shining parts of a building that stands now: each lamp and window in them gets its light.</summary>
        internal static void Lamps(Transform house, Mesh shining)
        {
            if (house == null || shining == null) return;
            if (!lampsOf.TryGetValue(shining, out var spots))
            {
                var v = shining.vertices;
                var t = shining.triangles;
                var found = new List<Vector4>();               // the middle of what is close together, and how many corners it has
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Vector3 p = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
                    int k = found.FindIndex(f => ((Vector3)f - p).sqrMagnitude < 1.7f);
                    if (k < 0) found.Add(new Vector4(p.x, p.y, p.z, 1f));
                    else { var f = found[k]; var m = ((Vector3)f * f.w + p) / (f.w + 1f); found[k] = new Vector4(m.x, m.y, m.z, f.w + 1f); }
                }
                lampsOf[shining] = spots = found.ToArray();
            }
            foreach (var s in spots) lamps.Add(new Lamp { At = house.TransformPoint(s), Size = Mathf.Clamp(shining.bounds.size.y, 1.3f, 2.1f) });
        }

        private static void LampsTick(Vector3 eye)
        {
            float glow = eye.y > 350f ? 0f : Mathf.Clamp01((dark - 0.25f) * 1.5f);
            if (glow < 0.01f || lamps.Count == 0) { Show(lampGo, false); return; }
            if (Time.time > nextLit)                           // the nearest ones
            {
                nextLit = Time.time + 0.3f;
                lit.Clear();
                foreach (var l in lamps) { var n = l; n.Far = (l.At - eye).magnitude; if (n.Far < 170f) lit.Add(n); }
                lit.Sort((a, b) => a.Far.CompareTo(b.Far));
                litTo = lit.Count > MostLamps ? lit[MostLamps].Far : 170f;
                if (lit.Count > MostLamps) lit.RemoveRange(MostLamps, lit.Count - MostLamps);
            }
            if (lampMat == null) lampMat = Air.Shining(3690);
            if (lampMat == null) return;
            if (lampMesh == null)
            {
                var uv = new Vector2[MostLamps * 4];
                var t = new int[MostLamps * 6];
                for (int i = 0; i < MostLamps; i++)
                {
                    int o = i * 4, q = i * 6;
                    Air.Corners(Air.Glow, uv, o);
                    t[q] = o; t[q + 1] = o + 1; t[q + 2] = o + 2; t[q + 3] = o; t[q + 4] = o + 2; t[q + 5] = o + 3;
                }
                lampMesh = new Mesh { name = "DoggoLeveling_Glow", hideFlags = HideFlags.HideAndDontSave };
                lampMesh.MarkDynamic();
                lampMesh.vertices = lampV; lampMesh.uv = uv; lampMesh.colors32 = lampC; lampMesh.triangles = t;
                lampMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 18000f);
            }
            if (lampGo == null) lampGo = Bare("DoggoLeveling_Glow", null, lampMesh, lampMat);
            Show(lampGo, true);
            for (int i = 0; i < MostLamps; i++)
            {
                int o = i * 4;
                if (i >= lit.Count) { lampV[o] = lampV[o + 1] = lampV[o + 2] = lampV[o + 3] = new Vector3(0f, -50f, 0f); continue; }
                var l = lit[i];
                var to = eye - l.At;
                float d = to.magnitude, s = l.Size * (1f + d * 0.006f), a = glow * Mathf.Clamp01((litTo - d) / (0.35f * litTo)) * Mathf.Clamp01((d - 0.8f) / 3f);
                a *= 0.9f + 0.1f * Mathf.Sin(Time.time * 6f + l.At.x * 3f) * Mathf.Sin(Time.time * 2.3f + l.At.z);
                var z = d > 0.01f ? to / d : Vector3.forward;
                var x = Vector3.Cross(Vector3.up, z).normalized;
                var y = Vector3.Cross(z, x) * s;
                x *= s;
                var p = l.At + z * Mathf.Min(0.35f, d * 0.3f);      // a little in front of the wall it is on
                lampV[o] = p - x - y; lampV[o + 1] = p - x + y; lampV[o + 2] = p + x + y; lampV[o + 3] = p + x - y;
                lampC[o] = lampC[o + 1] = lampC[o + 2] = lampC[o + 3] = new Color32(255, 158, 70, (byte)(a * 105f));
            }
            lampMesh.vertices = lampV;
            lampMesh.colors32 = lampC;
        }

        // ---- birds ----

        private sealed class Bird { internal GameObject Go; internal Vector3 At, Way = Vector3.forward, Off; internal float Flap, Speed, Size; internal int Flock; }
        private static readonly List<Bird> birds = new List<Bird>();
        private static readonly Vector3[] flockTo = new Vector3[6];
        private static readonly float[] flockUntil = new float[6];
        private static readonly Material[] birdMat = new Material[3];
        private static float nextSong, nextLoop, nextFly;

        private static Mesh BirdShape()
        {
            if (birdMesh != null) return birdMesh;
            // a body, a tail, and wings that lie a little over it: when it is squeezed and turned over from top to bottom, they beat
            float[] p = { 0, 0, .5f, .09f, .02f, .12f, -.09f, .02f, .12f, 0, .1f, .12f, 0, -.09f, .1f, 0, .02f, -.38f, .13f, .02f, -.62f, -.13f, .02f, -.62f,
                .06f, .05f, .2f, .06f, .05f, -.14f, .5f, .3f, .16f, .5f, .3f, -.16f, 1.05f, .42f, -.12f, -.06f, .05f, .2f, -.06f, .05f, -.14f, -.5f, .3f, .16f, -.5f, .3f, -.16f, -1.05f, .42f, -.12f };
            int[] f = { 0, 1, 3, 0, 3, 2, 0, 4, 1, 0, 2, 4, 5, 3, 1, 5, 2, 3, 5, 1, 4, 5, 4, 2, 5, 6, 7, 8, 9, 10, 9, 11, 10, 10, 11, 12, 13, 15, 14, 14, 15, 16, 15, 17, 16 };
            int n = p.Length / 3;
            var v = new Vector3[n * 2];
            var nr = new Vector3[n * 2];
            var uv = new Vector2[n * 2];
            var t = new int[f.Length * 2];
            for (int i = 0; i < n * 2; i++) { int q = i % n * 3; v[i] = new Vector3(p[q], p[q + 1], p[q + 2]); nr[i] = new Vector3(0f, i < n ? 0.75f : 0.25f, 0.66f); uv[i] = new Vector2(0.375f + p[q] * 0.05f, 0.625f + p[q + 2] * 0.05f); }
            for (int i = 0; i < f.Length; i += 3) for (int k = 0; k < 3; k++) { t[i * 2 + k] = f[i + k]; t[i * 2 + 3 + k] = f[i + 2 - k] + n; }      // from both sides
            birdMesh = new Mesh { name = "DoggoLeveling_Bird", hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = nr, uv = uv, triangles = t };
            birdMesh.RecalculateBounds();
            return birdMesh;
        }

        private static Vector3 NearMe(Vector3 me, float from, float to, float low, float high) { float a = Rnd(0f, 6.28f), r = Rnd(from, to); return new Vector3(me.x + Mathf.Cos(a) * r, Rnd(low, high), me.z + Mathf.Sin(a) * r); }

        private static void BirdsTick(Vector3 me, float dt)
        {
            bool wanted = Birds == null || Birds.Value;
            int n = !wanted || dark > 0.75f ? 0 : new[] { 8, 12, 18, 24, 32, 42 }[Detail.Level];      // at night they sleep
            float now = Time.time;
            for (int i = 0; i < flockTo.Length; i++) if (now > flockUntil[i] || (flockTo[i] - me).magnitude > 190f) { flockTo[i] = NearMe(me, 25f, 120f, 16f, 52f); flockUntil[i] = now + Rnd(7f, 16f); }
            for (int i = 0; i < Mathf.Max(n, birds.Count); i++)
            {
                if (i >= n) { if (birds[i].Go != null) birds[i].Go.SetActive(false); continue; }
                if (birds.Count <= i) birds.Add(new Bird());
                var b = birds[i];
                if (b.Go == null)
                {
                    int c = i % 5 == 4 ? 2 : i % 2;
                    if (birdMat[c] == null) birdMat[c] = Forest.Tinted(c == 0 ? new Color(0.35f, 0.42f, 0.6f) : c == 1 ? new Color(0.8f, 0.8f, 0.85f) : new Color(1.6f, 1.75f, 2.3f));
                    if (birdMat[c] == null) return;
                    b.Go = Forest.Look("DoggoLeveling_Bird", null, BirdShape(), birdMat[c]);
                    b.At = NearMe(me, 60f, 140f, 20f, 60f);
                    b.Off = UnityEngine.Random.insideUnitSphere * 7f; b.Flap = Rnd(0f, 6f); b.Speed = Rnd(9f, 14f); b.Size = Rnd(0.42f, 0.62f) * (i % 6 == 0 ? 1.5f : 1f); b.Flock = i % flockTo.Length;
                }
                b.Go.SetActive(true);
                if ((b.At - me).magnitude > 260f) b.At = NearMe(me, 130f, 190f, 25f, 60f);
                Vector3 to = flockTo[b.Flock] + b.Off - b.At, away = b.At - me;
                if (away.magnitude < 9f) { to = away.normalized * 30f + Vector3.up * 12f; if (now > nextSong - 2f) { nextSong = now + 2.5f; Sfx.Play("wings", b.At, 0.5f, 4f, Rnd(0.9f, 1.2f)); } }      // you scared it
                b.Way = Vector3.Lerp(b.Way, to.normalized, 1.9f * dt).normalized;
                Vector3 p = b.At + b.Way * (b.Speed * dt), q = Forest.Around(p, b.At + to, 1.5f, b.Speed * dt);
                if (q != p && (q - b.At).sqrMagnitude > 1e-6f) b.Way = Vector3.Lerp(b.Way, (q - b.At).normalized, 6f * dt).normalized;      // around the trunks
                b.At = q;
                bool glide = b.Way.y < -0.12f;
                b.Flap += dt * (glide ? 3f : 15f + b.Way.y * 12f);
                float beat = glide ? 0.45f : Mathf.Sin(b.Flap) * 0.95f + 0.12f;
                b.Go.transform.SetPositionAndRotation(b.At, Quaternion.LookRotation(b.Way));
                b.Go.transform.localScale = new Vector3(b.Size, b.Size * (Mathf.Abs(beat) < 0.06f ? 0.06f : beat), b.Size);
            }
            if (!wanted || now <= nextSong) return;
            nextSong = now + Rnd(3f, 9f) * (dark > 0.3f ? 2.2f : 1f);
            if (dark < 0.6f) Sfx.Play(new[] { "bird1", "bird2", "bird3", "bird1", "bird2", "crow" }[UnityEngine.Random.Range(0, 6)], NearMe(me, 12f, 45f, me.y + 6f, me.y + 26f), Rnd(0.35f, 0.8f), 7f, Rnd(0.88f, 1.16f));
            else if (UnityEngine.Random.Range(0, 3) == 0) Sfx.Play("owl", NearMe(me, 25f, 60f, me.y + 8f, me.y + 22f), 0.75f, 12f, Rnd(0.9f, 1.06f));
        }

        // ---- crickets and fireflies ----

        private sealed class Cricket { internal GameObject Go; internal Vector3 At, Way; internal float Jump, Yaw; internal bool Air; }
        private static readonly List<Cricket> crickets = new List<Cricket>();
        private static Material cricketMat;

        private static Mesh CricketShape()
        {
            if (cricketMesh != null) return cricketMesh;
            // a body, a head, two big back legs with their knees up
            float[] b = { 0, .03f, 0, .016f, .014f, .045f, 0, .034f, .05f, .014f, .014f, .014f, .03f, .05f, -.03f, .004f, .03f, .008f, -.03f, .05f, -.03f, .004f, .03f, .008f, .035f, .03f, -.055f, .003f, .036f, .004f, -.035f, .03f, -.055f, .003f, .036f, .004f };
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int k = 0; k < b.Length; k += 6)
                for (int f = 0; f < 6; f++)
                {
                    int ax = f / 2, a = v.Count;
                    float s = f % 2 == 1 ? 1f : -1f;
                    for (int j = 0; j < 4; j++)
                    {
                        var c = Vector3.zero;
                        c[ax] = s; c[(ax + 1) % 3] = j == 1 || j == 2 ? s : -s; c[(ax + 2) % 3] = j > 1 ? 1f : -1f;
                        v.Add(new Vector3(b[k] + c.x * b[k + 3], b[k + 1] + c.y * b[k + 4], b[k + 2] + c.z * b[k + 5]));
                        n.Add(new Vector3(ax == 0 ? s * 0.7f : 0f, ax == 1 ? s : 0.3f, ax == 2 ? s * 0.7f : 0f));
                        uv.Add(new Vector2(0.375f, 0.625f));
                    }
                    t.AddRange(new[] { a, a + 1, a + 2, a, a + 2, a + 3 });
                }
            cricketMesh = new Mesh { name = "DoggoLeveling_Cricket", hideFlags = HideFlags.HideAndDontSave };
            cricketMesh.SetVertices(v); cricketMesh.SetNormals(n); cricketMesh.SetUVs(0, uv); cricketMesh.SetTriangles(t, 0);
            cricketMesh.RecalculateBounds();
            return cricketMesh;
        }

        private static void CricketsTick(Vector3 me, float dt)
        {
            float now = Time.time;
            bool wanted = Hoppers == null || Hoppers.Value;
            if (wanted && now > nextLoop)                                // one song after the other, from another side each time, a little over each other. A few by day, many at night
            {
                nextLoop = now + 2.7f;
                if (me.y < 60f) Sfx.Play("crickets", NearMe(me, 4f, 16f, 0f, 0.4f), (0.22f + 0.5f * dark) * (me.y < 12f ? 1f : 1f - (me.y - 12f) / 60f), 5f, Rnd(0.93f, 1.07f));
            }
            int n = !wanted || Detail.Level < 1 || me.y > 7f ? 0 : 6 + Detail.Level * 2;
            for (int i = 0; i < Mathf.Max(n, crickets.Count); i++)
            {
                if (i >= n) { if (crickets[i].Go != null) crickets[i].Go.SetActive(false); continue; }
                if (crickets.Count <= i) crickets.Add(new Cricket());
                var c = crickets[i];
                if (c.Go == null)
                {
                    if (cricketMat == null) cricketMat = Forest.Tinted(new Color(0.55f, 0.92f, 0.45f));
                    if (cricketMat == null) return;
                    c.Go = Forest.Look("DoggoLeveling_Cricket", null, CricketShape(), cricketMat);
                    c.Go.transform.localScale = Vector3.one * Rnd(1.1f, 1.7f);
                    c.At = NearMe(me, 2f, 9f, 0f, 0f); c.At.y = 0.05f;
                    c.Jump = now + Rnd(0f, 3f);
                }
                c.Go.SetActive(true);
                var off = new Vector2(c.At.x - me.x, c.At.z - me.z);
                if (off.magnitude > 13f) { c.At = NearMe(me, 3f, 10f, 0f, 0f); c.At.y = 0.05f; c.Air = false; }
                bool scared = off.magnitude < 1.4f;
                if (!c.Air && (now > c.Jump || scared))
                {
                    float a = scared ? Mathf.Atan2(off.y, off.x) + Rnd(-0.6f, 0.6f) : Rnd(0f, 6.28f), s = Rnd(1f, 2.2f);
                    c.Way = new Vector3(Mathf.Cos(a) * s, Rnd(2f, 3.4f), Mathf.Sin(a) * s);
                    c.Yaw = Mathf.Atan2(c.Way.x, c.Way.z) * Mathf.Rad2Deg;
                    c.Air = true;
                }
                if (c.Air)
                {
                    c.Way.y -= 11f * dt;
                    c.At += c.Way * dt;
                    if (c.At.y <= 0.05f) { c.At.y = 0.05f; c.Air = false; c.Jump = now + Rnd(0.6f, 5f); }
                }
                c.Go.transform.SetPositionAndRotation(c.At, Quaternion.Euler(c.Air ? -c.Way.y * 14f : 0f, c.Yaw, 0f));
            }
            if (dark <= 0.55f || now <= nextFly) return;       // fireflies: they light up, drift, and go out
            nextFly = now + (Detail.Level < 2 ? 0.4f : Detail.Level < 4 ? 0.13f : 0.07f);
            var p = NearMe(me, 3f, 28f, Mathf.Max(0.4f, me.y - 4f), me.y + 5f);
            global::DoggoLeveling.Air.Add(global::DoggoLeveling.Air.Glow, true, p, UnityEngine.Random.insideUnitSphere * 0.7f, Rnd(2f, 4f), 0.05f, 0.16f, 0f, 0.1f, 0f, new Color32(0xC8, 0xFF, 0x50, 0xFF));
            global::DoggoLeveling.Air.Add(global::DoggoLeveling.Air.Glow, true, p, Vector3.up * 0.1f, 1.6f, 0.3f, 0.7f, 0f, 0.1f, 0f, new Color32(0x7F, 0xC0, 0x20, 0x38));
        }

        internal static void Clear()
        {
            foreach (var b in birds) if (b.Go != null) Object.Destroy(b.Go);
            foreach (var c in crickets) if (c.Go != null) Object.Destroy(c.Go);
            birds.Clear(); crickets.Clear();
            for (int i = 0; i < 3; i++) { if (birdMat[i] != null) Object.Destroy(birdMat[i]); birdMat[i] = null; }
            if (cricketMat != null) Object.Destroy(cricketMat);
            cricketMat = null;
            foreach (var g in new[] { veil, glare, dome, stars, moon, sun, lampGo }) if (g != null) Object.Destroy(g);
            veil = glare = dome = stars = moon = sun = lampGo = null;
            lit.Clear(); nextLit = 0f;
            hadWord = false; heardWord = -1; dark = 0f; nextWord = 0f;
        }

        /// <summary>Every frame. It does nothing while no better map stands.</summary>
        internal static void Tick()
        {
            if (place == 0 || ticked == Time.frameCount) return;
            ticked = Time.frameCount;
            var pm = PlayerManager.instance;
            if (pm == null || pm.centerEyeAnchor == null) return;
            var eye = pm.centerEyeAnchor.transform;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            TimeTick(dt);
            burn = Mathf.MoveTowards(burn, burnWant, dt * 0.5f);
            VeilTick(eye);
            LampsTick(eye.position);
            if (eye.position.y > 350f) return;
            BirdsTick(eye.position, dt);
            CricketsTick(eye.position, dt);
        }
    }
}
