// Crystal Caverns, both kinds of it: the new look of the two halls (rock with depth, moss, wet stone, crystals of many colours that light the rock beside them, water,
// mist, rays and drops), for you alone; and Deep Caverns, which the host switches: the same map with many more caves around it and five more levels below it, twenty halls
// and 25 km of tunnels down to 590 metres, joined to the old halls by ten openings and two chimneys. Each lies in a file of its own, made by quest/tools/cave. The deeper,
// the darker. The light is painted on the corners, so there is no lamp that costs time. What you can't see from the room you are in is not drawn. The same as cave.inc of the Quest version.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Cave
    {
        private const string RoomKey = "dgCave", DeepKey = "dgDeep";
        /// <summary>Which Deep Caverns these are: the number in deep.pak. Players with others don't share them, they would stand in each other's walls. Until Doggo Maps 1.86 "dgCave" = 1 said it;
        /// now that stays 0 and "dgDeep" has this number, so an older mod leaves its own caves closed. The same in cave.inc.</summary>
        private const int Layout = 3;
        private static readonly string[] pics = { "cave_rock", "cave_floor", "cave_gem", "cave_water", "cave_brick", "cave_planks", "cave_air" };
        private const int Rock = 0, Gem = 2, Water = 3, Planks = 5, AirMat = 6;
        private sealed class Piece
        {
            internal int Which, Mat, Vn, Tn, At; internal bool Hard, Sides; internal Vector3 Mid; internal float Fine, Size;      // Which: 0 both, 1 only the look, 2 only Deep Caverns
            internal Task<Made> Making; internal Task Baking; internal GameObject Go; internal Mesh Mesh; internal Renderer Draw; internal bool Ready; internal Vector3 Lo, Hi;      // Lo, Hi: the box it lies in
        }
        private sealed class Made { internal Vector3[] V; internal Vector2[] Uv; internal Color32[] C; internal int[] T; internal Vector3 Lo, Hi; }
        private sealed class Plan { internal byte[] Raw; internal Piece[] Pieces; internal int Words, SeeAt, TableAt; internal Vector3 Low; internal float Room; internal int X, Y, Z, Nx, Ny, Nz, CanAt; internal Vector3 At; internal float Step; internal Vector4[] Fills; internal float[][] Shut; }

        private static ConfigEntry<bool> wanted, ember, blue;
        private static int planOf;                               // 0 cave.pak: the look, 1 cave3.pak: Ember Caverns, 2 cave4.pak: the old map in blue crystal, 3 deep.pak: Deep Caverns
        private static readonly List<Collider> off = new List<Collider>();      // what the game would let you bump into where there is nothing to see now
        private static Plan plan;                                // read once, kept for the next time
        private static Task<Plan> reading;
        private static readonly Material[] mats = new Material[7];
        private static readonly List<Material> sums = new List<Material>();
        private static readonly List<Object> mine = new List<Object>();
        private static readonly List<Renderer> hidden = new List<Renderer>();
        private static readonly List<GameObject> fills = new List<GameObject>();
        private static Collider wall;
        private static Terrain field;
        private static GameObject drops;
        private static int up, says = -1, room = -1, matAt;      // up: 0 nothing, 1 the look, 2 Deep Caverns, 3 Ember Caverns, 4 the old map in blue crystal: only a look
        private static bool shown, lit, other;                  // other: the host has Deep Caverns of another version
        private static float next, nextRoom, nextLook, nextBox, began, lostAt;
        private static string level = "", problem = "";
        private static Vector3 good;
        private static Color fogWas, lightWas;
        private static float mistWas;
        private static readonly Color Fog = new Color(0.030f, 0.062f, 0.095f), Light = new Color(0.46f, 0.55f, 0.70f), Smoke = new Color(0.105f, 0.060f, 0.045f), Glow = new Color(0.72f, 0.56f, 0.48f);
        private const float Mist = 0.0026f, MistDeep = 0.0062f, Dark = 0.05f;      // and at the very bottom
        /// <summary>How much of the light is left at this height: all of it in the old caves, a twentieth at the bottom. The same curve as in deepmesh.py, which paints the rock with it.</summary>
        private static float Dim(float y) => Dark + (1f - Dark) * Mathf.Pow(1f - Mathf.Clamp01((-4f - y) / 586f), 2.2f);

        internal static void Init()
        {
            wanted = Plugin.Cfg.Bind("Maps", "DeepCaverns", false, "Crystal Caverns with many more caves: halls, tunnels and shafts, 590 metres deep. In a server the host decides.");
            blue = Plugin.Cfg.Bind("Maps", "BlueCaverns", false, "Crystal Caverns: the map as the game has it, every pillar and wall, with new rock and clear blue crystal. For you alone, on every server.");
            ember = Plugin.Cfg.Bind("Maps", "EmberCaverns", false, "Another cave in place of the Crystal Caverns, as big as they are: columns of rock, rings and bridges of stone, amber crystals. In a server the host decides.");
        }
        internal static bool Blue => blue != null && blue.Value;
        internal static void SetBlue(bool on)
        {
            blue.Value = on; next = 0f; problem = "";
            Plugin.Say(on ? Which > 0 ? "Blue crystals: on. You see them when " + NameOf(Which) + " are off" : "Blue crystals: on" + (Map ? "" : ". You see them on the map Crystal Caverns") : "Blue crystals: off");
        }
        internal static string BlueStatus() => problem != "" ? problem : !Blue ? "Off." : Which > 0 ? "On, but " + NameOf(Which) + " are here now." : up == 4 ? shown ? "You see them now." : "Being painted.." : "On. You see them on the map Crystal Caverns.";
        private static string PicOf(int i) => i == Gem && up == 4 ? "cave_blue" : pics[i];
        private static int Mine => ember != null && ember.Value ? 2 : wanted != null && wanted.Value ? 1 : 0;
        private static bool Map => Plugin.Map.Contains("CrystalCaves");
        internal static int Which => PhotonNetwork.InRoom ? Mathf.Clamp(says, 0, 2) : Mine;
        internal static bool Deep => Which == 1;
        internal static bool Ember => Which == 2;
        private static string NameOf(int w) => w == 2 ? "Ember Caverns" : "Deep Caverns";
        /// <summary>Does it stand now, with all you stand on.</summary>
        internal static bool Here => (up == 2 || up == 3) && shown;
        internal static bool Up => up > 0;
        private static int Want => !Map ? 0 : Ember ? 3 : Deep ? 2 : Blue ? 4 : Town.CaveLook() ? 1 : 0;
        internal static string Status() => problem != "" ? problem : other && Which == 0 ? "The host has other Deep Caverns than you: one of you needs the newest Doggo Maps." : Which == 0 ? Forest.Mine ? "Off." : "Off. Only the host of this server can switch it." : Here ? NameOf(Which) + (Ember ? " are here." : " are open.") : Map ? "Being built.." : "On. You see it on the map Crystal Caverns.";
        internal static string LookStatus() => problem != "" ? problem : Which > 0 ? NameOf(Which) + " bring their own look with them." : !Town.CaveLook() ? "The map is as it always was." : up == 1 ? shown ? "You see it now." : "Being painted.." : "You see it on that map.";
        internal static void Set(int to)
        {
            if (!Forest.Mine) { Plugin.Say("Only the host can switch the map. You can use the new look", true); return; }
            int was = Which;
            wanted.Value = to == 1; ember.Value = to == 2;
            if (PhotonNetwork.InRoom) { Tell(to); says = to; }
            next = 0f; problem = "";
            Plugin.Say(to > 0 ? NameOf(to) + ": on" + (Map ? "" : ". Go to the map Crystal Caverns to see them") : NameOf(was) + ": off");
        }
        internal static void Again() { next = 0f; problem = ""; }
        private static void Tell(int to) => PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { RoomKey, to == 2 ? 2 : 0 }, { DeepKey, to == 1 ? Layout : 0 } });
        private static void Ask()
        {
            if (Time.unscaledTime < nextRoom) return;
            nextRoom = Time.unscaledTime + 0.5f;
            says = -1; other = false;
            if (PhotonNetwork.InRoom)
            {
                int n = Link.Room(RoomKey) is int a ? a : -1, d = Link.Room(DeepKey) is int b ? b : 0;
                other = n == 1 || n <= 0 && d > 0 && d != Layout;
                says = n == 2 ? 2 : other ? 0 : d == Layout ? 1 : n;
            }
            if (says < 0 && PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient && Mine > 0) { says = Mine; Tell(says); }      // a new server, and the host has it on
        }

        // ---- the file ----

        private static Plan Read(byte[] pak)
        {
            var packed = new byte[pak.Length - 4];
            Buffer.BlockCopy(pak, 4, packed, 0, packed.Length);
            var raw = Inflater.All(packed, BitConverter.ToInt32(pak, 0));
            int at = 4;
            int I() { at += 4; return BitConverter.ToInt32(raw, at - 4); }
            float F() { at += 4; return BitConverter.ToSingle(raw, at - 4); }
            bool two = raw[3] == '2';                            // deep.pak: with the places that are shut for titans, and the box of each piece
            if (raw[0] != 'C' || raw[3] != '1' && !two) throw new Exception("this is another file");
            int many = I(), rooms = I();
            var p = new Plan { Raw = raw, Pieces = new Piece[many], Words = I(), Fills = new Vector4[I()] };
            int steps = I(); I(); int shut = I();
            p.Shut = new float[two ? shut : 0][];
            p.Low = new Vector3(F(), F(), F()); p.Room = F(); p.X = I(); p.Y = I(); p.Z = I(); I();
            p.At = new Vector3(F(), F(), F()); p.Step = F(); p.Nx = I(); p.Ny = I(); p.Nz = I();
            int kind = I();
            if (two && kind != Layout) throw new Exception("these are other Deep Caverns");
            for (int i = 0; i < many; i++)
            {
                p.Pieces[i] = new Piece { Which = raw[at], Mat = raw[at + 1], Hard = raw[at + 2] == 1, Sides = raw[at + 3] == 1 };
                at += 4;
                var q = p.Pieces[i];
                q.Mid = new Vector3(F(), F(), F()); q.Fine = F(); q.Size = F(); q.Vn = I(); q.Tn = I();
            }
            for (int i = 0; i < p.Fills.Length; i++) p.Fills[i] = new Vector4(F(), F(), F(), F());
            at += steps * 28;
            for (int i = 0; i < p.Shut.Length; i++) p.Shut[i] = new[] { F(), F(), F(), F(), F(), F(), F() };
            if (two) at += many * 24;                            // the headset needs the boxes beforehand, here they come with the pieces
            p.SeeAt = at; at += rooms * p.Words * 4;
            p.TableAt = at; at += p.X * p.Y * p.Z * 2;
            p.CanAt = at; at += (p.Nx * p.Ny * p.Nz + 7) / 8;
            foreach (var q in p.Pieces) { q.At = at; at += q.Vn * (q.Sides ? 10 : 13) + q.Tn * 6; }
            if (at != raw.Length) throw new Exception("the file is not whole");
            return p;
        }

        /// <summary>All the numbers of a piece. Runs beside the game. Every number is how far it is from the one before; the picture lies on rock from one of three sides.</summary>
        private static Made Make(Plan p, Piece q)
        {
            int n = q.Vn, tn = q.Tn * 3, at = q.At;
            var d = p.Raw;
            var o = new Made { V = new Vector3[n], Uv = new Vector2[n], C = new Color32[n], T = new int[tn] };
            short x = 0, y = 0, z = 0;
            for (int i = 0; i < n; i++)
            {
                x += (short)(d[at + i] | d[at + 3 * n + i] << 8); y += (short)(d[at + n + i] | d[at + 4 * n + i] << 8); z += (short)(d[at + 2 * n + i] | d[at + 5 * n + i] << 8);
                o.V[i] = new Vector3(x / q.Fine, y / q.Fine, z / q.Fine);
                if (i == 0) o.Lo = o.Hi = o.V[0]; else { o.Lo = Vector3.Min(o.Lo, o.V[i]); o.Hi = Vector3.Max(o.Hi, o.V[i]); }
            }
            at += 6 * n;
            if (q.Sides)
            {
                for (int i = 0; i < n; i++) { var w = (o.V[i] + q.Mid) / q.Size; int a = d[at + i]; o.Uv[i] = a == 0 ? new Vector2(w.z, w.y) : a == 1 ? new Vector2(w.x, w.z) : new Vector2(w.x, w.y); }
                at += n;
            }
            else
            {
                float s = q.Mat == AirMat ? 16384f : 1024f;
                x = y = 0;
                for (int i = 0; i < n; i++) { x += (short)(d[at + i] | d[at + 2 * n + i] << 8); y += (short)(d[at + n + i] | d[at + 3 * n + i] << 8); o.Uv[i] = new Vector2(x / s, y / s); }
                at += 4 * n;
            }
            byte r = 0, g = 0, b = 0;
            for (int i = 0; i < n; i++) { r += d[at + i]; g += d[at + n + i]; b += d[at + 2 * n + i]; o.C[i] = new Color32(r, g, b, 255); }
            at += 3 * n;
            for (int i = 0, newest = 0; i < tn; i++) { int id = newest - (d[at + i] | d[at + tn + i] << 8); if (id == newest) newest++; o.T[i] = id; }      // how far behind the newest corner
            o.Lo += q.Mid; o.Hi += q.Mid;
            return o;
        }

        private static void Build(Piece q, Made o)
        {
            q.Go = new GameObject("DoggoLeveling_Cave") { hideFlags = HideFlags.DontSave };
            q.Go.transform.position = q.Mid;
            q.Lo = o.Lo; q.Hi = o.Hi;
            q.Mesh = new Mesh { name = "DoggoLeveling_Cave", vertices = o.V, uv = o.Uv, colors32 = o.C, triangles = o.T };
            q.Mesh.RecalculateBounds();
            q.Go.AddComponent<MeshFilter>().sharedMesh = q.Mesh;
            q.Draw = q.Go.AddComponent<MeshRenderer>();
            q.Draw.sharedMaterial = mats[q.Mat];
            q.Draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            q.Draw.receiveShadows = false;
            q.Draw.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            q.Draw.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            q.Draw.enabled = false;                              // all of them at once, when the last one is there
            if (!q.Hard) { q.Mesh.UploadMeshData(true); q.Ready = true; return; }
            int id = q.Mesh.GetInstanceID();
            q.Baking = Task.Run(() => Physics.BakeMesh(id, false));      // the slow part of something to stand on, also beside the game
        }
        private static void Harden(Piece q)
        {
            q.Baking = null;
            var go = new GameObject("DoggoLeveling_CaveSolid") { hideFlags = HideFlags.DontSave };      // on a thing of its own, as in TownMap
            go.transform.SetParent(q.Go.transform, false);
            go.AddComponent<MeshCollider>().sharedMesh = q.Mesh;
            q.Ready = true;
        }
        private static void Drop(Piece q)
        {
            if (q.Go != null) Object.Destroy(q.Go);
            if (q.Mesh != null) Object.Destroy(q.Mesh);
            q.Go = null; q.Mesh = null; q.Draw = null; q.Making = null; q.Baking = null; q.Ready = false;
        }

        // ---- the pictures ----

        private static bool Coat(int i)
        {
            string pic = PicOf(i);
            if (Preload.Busy(pic)) return false;
            var t = Preload.Take(pic, false);
            if (t == null)
            {
                var b = Forest.Bytes(pic + ".jpg");
                t = new Texture2D(2, 2, TextureFormat.RGB24, true);
                if (b == null || !t.LoadImage(b, false)) throw new Exception("the picture " + pic + " is missing");
                t.Compress(true);
                Preload.Keep(pic, t, false);
                t.Apply(false, true);
            }
            t.name = "DoggoLeveling_" + pic; t.wrapMode = TextureWrapMode.Repeat; t.anisoLevel = i < 2 ? 6 : 2;
            mine.Add(t);
            var sum = Forest.Solid("Cave", t, Color.white, true, i == AirMat ? 3000 : 2000, null);
            if (sum == null)                                 // no material that knows corners: then only the picture
            {
                var plain = Shader.Find(i == AirMat ? "Legacy Shaders/Particles/Additive" : "Unlit/Texture");
                if (plain == null && i != AirMat) throw new Exception("this version of the game has no material for it");
                mats[i] = plain == null ? null : new Material(plain) { name = "DoggoLeveling_Cave", mainTexture = t };
                if (mats[i] != null) mine.Add(mats[i]);
                return true;
            }
            sums.Add(sum);
            if (i == AirMat) { mats[i] = sum; return true; }
            var go = new GameObject("DoggoLeveling_Cave");
            var r = go.AddComponent<MeshRenderer>();
            Forest.Layers(r, sum, true);
            mats[i] = r.sharedMaterial;
            Object.Destroy(go);
            return true;
        }

        // ---- the game's own things that ours stand for ----

        private static void Hide(string name) { var go = GameObject.Find(name); var r = go != null ? go.GetComponent<Renderer>() : null; if (r != null && r.enabled) { hidden.Add(r); r.enabled = false; } }
        private static void Off(Collider c) { if (c != null && c.enabled) { off.Add(c); c.enabled = false; } }
        private static void Show()
        {
            shown = true;
            Hide("Walls"); Hide("Columns1"); Hide("Columns2");
            field = Terrain.activeTerrain;
            if (field != null) field.enabled = false;            // still there to stand on
            if (up != 4) foreach (string name in new[] { "Columns1", "Columns2" })      // our pillars are solid themselves, up to the last branch
            {
                var go = GameObject.Find(name);
                Off(go != null ? go.GetComponent<Collider>() : null);
            }
            if (up == 3) foreach (var c in Object.FindObjectsOfType<CapsuleCollider>()) if (c.name.StartsWith("Capsule", StringComparison.Ordinal) && c.transform.lossyScale.y > 50f) Off(c);      // the middle of its pillars
            if (up == 2)
            {
                var go = GameObject.Find("Walls");
                wall = go != null ? go.GetComponent<Collider>() : null;
                if (wall != null) wall.enabled = false;          // now the openings are open
                if (field != null) foreach (var c in field.GetComponents<Collider>()) Off(c);      // the game's flat ground lies through the whole map: our floors carry instead
                Wider();
                Stations();
                Titans();
                try { Film(); } catch (Exception e) { Safe.WarnOnce("film", "the film: " + e.Message); }
            }
            fogWas = RenderSettings.fogColor; lightWas = RenderSettings.ambientLight; mistWas = RenderSettings.fogDensity; lit = true;
            RenderSettings.fogColor = up == 3 ? Smoke : Fog; RenderSettings.ambientLight = up == 3 ? Glow : Light; RenderSettings.fogDensity = Mist;
            dimWas = 1f;
            Rain();
            room = -1; nextLook = 0f;
        }

        // ---- deeper than the game allows: it takes back to the start whoever leaves a box that ends at the ground ----
        private const float Lowest = -690f;
        private static Transform box;
        private static Vector3 boxAt, boxSize;
        private static void Wider()
        {
            var go = GameObject.Find("ReloadLevel");
            if (go == null) return;
            box = go.transform; boxAt = box.position; boxSize = box.localScale;
            float top = boxAt.y + boxSize.y / 2f;
            box.localScale = new Vector3(boxSize.x, top - Lowest, boxSize.z);
            box.position = new Vector3(boxAt.x, (top + Lowest) / 2f, boxAt.z);
        }
        private static void Narrower() { if (box != null) { box.localScale = boxSize; box.position = boxAt; } box = null; }

        // ---- it gets darker on the way down: the mist, and the light on everything that moves. The rock has it painted on. ----
        private static float dimWas = 1f, sunWas;
        private static Light sun;
        private static void Deeper(float y)
        {
            float d = up == 2 ? Dim(y) : 1f;
            if (Mathf.Abs(d - dimWas) < 0.004f && (d < 1f || dimWas >= 1f)) return;
            if (dimWas >= 1f) { var go = GameObject.Find("Environment/Directional Light"); sun = go != null ? go.GetComponent<Light>() : null; if (sun != null) sunWas = sun.intensity; }
            dimWas = d;
            RenderSettings.fogColor = Fog * d; RenderSettings.ambientLight = Light * (0.12f + 0.88f * d); RenderSettings.fogDensity = Mathf.Lerp(MistDeep, Mist, (d - Dark) / (1f - Dark));
            if (sun != null) { sun.intensity = sunWas * d; if (d >= 1f) sun = null; }
            if (dropsMesh == null || Mathf.Abs(d - dropsDim) < 0.06f && d < 1f) return;      // the drops shine by themselves: darker too, in a few steps
            dropsDim = d;
            var c = new Color32[dropsMesh.vertexCount];
            float k = d * d;
            for (int i = 0; i < c.Length; i++) c[i] = new Color32((byte)(60 * k), (byte)(78 * k), (byte)(90 * k), 255);
            dropsMesh.colors32 = c;
        }
        private static Mesh dropsMesh;
        private static float dropsDim = 1f;

        // ---- the secret cinema: a film of 112 pictures, 7 a second, all on one sheet. Everyone sees the same moment, by the clock of the server ----
        private const int Pictures = 112;
        private static readonly Vector3 ScreenAt = new Vector3(-53.094f, -585.009f, 589.940f), ScreenLook = new Vector3(0.925f, -0.000f, -0.380f);      // both from deepmesh.py
        private static GameObject film;
        private static Material filmMat;
        private static int filmAt = -1;
        private static void Film()
        {
            var b = Forest.Bytes("cave_film.jpg");
            var t = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (b == null || !t.LoadImage(b, false)) throw new Exception("the film is missing");
            t.name = "DoggoLeveling_film"; t.wrapMode = TextureWrapMode.Clamp; t.Apply(false, true); mine.Add(t);
            var like = Shader.Find("Unlit/Texture");
            filmMat = like != null ? new Material(like) { mainTexture = t } : Forest.Solid("Film", t, Color.white, false, 2000, null);
            if (filmMat == null) return;
            filmMat.name = "DoggoLeveling_Film"; mine.Add(filmMat);
            Vector3 side = new Vector3(ScreenLook.z, 0f, -ScreenLook.x) * 8.80f, up_ = Vector3.up * 4.95f;
            const float w = 254f / 2048f, h = 142f / 2048f;      // one picture, without its very edge
            var m = new Mesh { name = "DoggoLeveling_Film", vertices = new[] { side - up_, side + up_, -side + up_, -side - up_ }, uv = new[] { new Vector2(0f, 0f), new Vector2(0f, h), new Vector2(w, h), new Vector2(w, 0f) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            m.RecalculateBounds(); mine.Add(m);
            film = new GameObject("DoggoLeveling_Film") { hideFlags = HideFlags.DontSave };
            film.transform.position = ScreenAt + ScreenLook * 0.05f;
            film.AddComponent<MeshFilter>().sharedMesh = m;
            var r = film.AddComponent<MeshRenderer>(); r.sharedMaterial = filmMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false;
            filmAt = -1;
        }
        private static void Play(Vector3 me)
        {
            if (film == null || filmMat == null) return;
            bool near = (me - ScreenAt).sqrMagnitude < 60f * 60f;
            var r = film.GetComponent<Renderer>(); if (r.enabled != near) r.enabled = near;
            if (!near) { filmAt = -1; return; }
            double now = PhotonNetwork.InRoom ? PhotonNetwork.Time : Time.unscaledTime;
            int i = (int)(now * 7.0 % Pictures);
            if (i == filmAt) return;
            if (i == 0) Sfx.Play("cavefilm", ScreenAt, 0.9f, 14f);
            filmAt = i;
            filmMat.mainTextureOffset = new Vector2((i % 8 * 256 + 1) / 2048f, 1f - ((i / 8 + 1) * 144 - 1) / 2048f);
        }

        /// <summary>The same box as the game's, unseen: what you see is an outpost of ours, in the file. There are few boxes, and they are always at the stations nearest to you.</summary>
        private const int Boxes = 6;
        private static readonly int[] boxOf = new int[Boxes];
        private static void Stations()
        {
            var from = GameObject.Find("Refills/Box-Refill");
            if (from == null) return;
            for (int i = 0; i < Boxes && i < plan.Fills.Length; i++)
            {
                var o = Object.Instantiate(from, new Vector3(0f, -660f, 0f), from.transform.rotation);
                foreach (var r in o.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                foreach (Transform k in o.transform) k.gameObject.SetActive(false);
                o.transform.localScale = new Vector3(36f, 18f, 36f);
                fills.Add(o); boxOf[i] = -1;
            }
        }
        private static void Nearest(Vector3 me)
        {
            for (int i = 0; i < fills.Count; i++)
            {
                int best = -1; float d = 1e9f;                   // the nearest station that no box before this one has
                for (int k = 0; k < plan.Fills.Length; k++)
                {
                    var f = plan.Fills[k];
                    float e = (new Vector3(f.x, f.y, f.z) - me).sqrMagnitude;
                    if (e < d && !(Array.IndexOf(near, k, 0, i) >= 0)) { d = e; best = k; }
                }
                near[i] = best;
            }
            for (int i = 0; i < fills.Count; i++)                // who stands right already stays: a box is not moved for nothing
            {
                if (near[i] < 0 || Array.IndexOf(boxOf, near[i], 0, fills.Count) >= 0) continue;
                for (int k = 0; k < fills.Count; k++)
                {
                    if (boxOf[k] >= 0 && Array.IndexOf(near, boxOf[k], 0, fills.Count) >= 0) continue;
                    boxOf[k] = near[i];
                    var f = plan.Fills[near[i]];
                    if (fills[k] != null) fills[k].transform.position = new Vector3(f.x, f.y + 0.9f, f.z);
                    break;
                }
            }
        }
        private static readonly int[] near = new int[Boxes];

        /// <summary>Drops that fall from the ceiling around you: one thin shape that slides down, and begins again after 40 metres, where it looks the same.</summary>
        private static void Rain()
        {
            if (mats[AirMat] == null) return;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color32>(); var t = new List<int>();
            var rnd = new System.Random(4);
            for (int i = 0; i < 44; i++)
            {
                float x = (float)rnd.NextDouble() * 48f - 24f, z = (float)rnd.NextDouble() * 48f - 24f, y = (float)rnd.NextDouble() * 40f, w = i * 1.7f;
                var s = new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w)) * 0.018f;
                for (int k = 0; k < 4; k++)
                {
                    int a = v.Count;
                    var p = new Vector3(x, y + k / 2 * 40f - 20f, z);
                    v.Add(p - s); v.Add(p + s); v.Add(p + s + Vector3.up * 0.75f); v.Add(p - s + Vector3.up * 0.75f);
                    uv.Add(new Vector2(0.1f, 0.1f)); uv.Add(new Vector2(0.4f, 0.1f)); uv.Add(new Vector2(0.4f, 0.9f)); uv.Add(new Vector2(0.1f, 0.9f));
                    for (int m = 0; m < 4; m++) c.Add(new Color32(60, 78, 90, 255));
                    t.AddRange(k % 2 == 0 ? new[] { a, a + 1, a + 2, a, a + 2, a + 3 } : new[] { a, a + 2, a + 1, a, a + 3, a + 2 });
                }
            }
            var mesh = new Mesh { name = "DoggoLeveling_Drops", vertices = v.ToArray(), uv = uv.ToArray(), colors32 = c.ToArray(), triangles = t.ToArray() };
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(50f, 90f, 50f));
            mine.Add(mesh); dropsMesh = mesh; dropsDim = 1f;
            drops = Forest.Look("DoggoLeveling_Drops", null, mesh, mats[AirMat]);
        }

        // ---- the ways of titans (only the host's game leads them): worked out once more for the game's two halls and the old caves round them, no further. The game's own ways lie under the whole
        // map, also where we have rock, so titans went through our walls and pillars there. Ours know what is solid. What is new below the old caves is shut for titans, and so are the stations. ----

        private static readonly List<NavMeshData> ways = new List<NavMeshData>();
        private static readonly List<NavMeshDataInstance> laid = new List<NavMeshDataInstance>();
        private static NavMeshData[] waysWas;
        private static List<NavMeshBuildSource> sources;
        private static AsyncOperation digging;
        private static int dug;
        private static readonly Bounds WaysIn = new Bounds(new Vector3(0f, 19f, 273f), new Vector3(1190f, 44f, 1260f));
        private static void Titans()
        {
            try
            {
                sources = new List<NavMeshBuildSource>();
                foreach (var q in plan.Pieces)
                {
                    if (!q.Hard || q.Mesh == null || q.Mat == Planks && q.Which == 2 || q.Hi.y < WaysIn.min.y || q.Lo.y > WaysIn.max.y) continue;      // (stations stand in niches that are shut)
                    sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = q.Mesh, transform = Matrix4x4.TRS(q.Mid, Quaternion.identity, Vector3.one), area = 0 });
                }
                foreach (var b in plan.Shut) sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.ModifierBox, size = new Vector3(b[3], b[4], b[5]) * 2f, transform = Matrix4x4.TRS(new Vector3(b[0], b[1], b[2]), Quaternion.Euler(0f, b[6], 0f), Vector3.one), area = 1 });
                for (int i = 0; i < NavMesh.GetSettingsCount(); i++) ways.Add(new NavMeshData(NavMesh.GetSettingsByIndex(i).agentTypeID));
                dug = 0;
                DigNext();
            }
            catch (Exception e) { sources = null; digging = null; Safe.WarnOnce("caveways", "Deep Caverns: titans keep the ways of the game: " + e.Message); }
        }
        private static void DigNext()                            // one kind of titan after the other, beside the game
        {
            if (dug >= ways.Count) { digging = null; sources = null; Join(); return; }
            var how = NavMesh.GetSettingsByIndex(dug);
            how.agentRadius = Mathf.Max(how.agentRadius, 2.6f); how.agentHeight = Mathf.Max(how.agentHeight, 8f); how.agentClimb = Mathf.Max(how.agentClimb, 1.4f);
            digging = NavMeshBuilder.UpdateNavMeshDataAsync(ways[dug], how, sources, WaysIn);
            dug++;
        }
        private static void Join()
        {
            waysWas = Array.FindAll(Resources.FindObjectsOfTypeAll<NavMeshData>(), w => !ways.Contains(w));
            NavMesh.RemoveAllNavMeshData();
            foreach (var w in ways) laid.Add(NavMesh.AddNavMeshData(w));
            Settle();
        }
        /// <summary>Whoever is walking already gets a place on the new ways.</summary>
        private static void Settle()
        {
            foreach (var a in Object.FindObjectsOfType<NavMeshAgent>())
            {
                if (!a.enabled || !NavMesh.SamplePosition(a.transform.position, out var on, 90f, NavMesh.AllAreas)) continue;
                a.enabled = false;
                a.transform.position = on.position;
                a.enabled = true;
            }
        }
        private static void WaysDown(bool here)
        {
            if (digging != null) foreach (var w in ways) if (w != null) NavMeshBuilder.Cancel(w);
            foreach (var l in laid) l.Remove();
            if (here && waysWas != null) { foreach (var w in waysWas) if (w != null) NavMesh.AddNavMeshData(w); Settle(); }      // not when another level is there already: it has its own
            foreach (var w in ways) if (w != null) Object.Destroy(w);
            digging = null; sources = null; waysWas = null; laid.Clear(); ways.Clear();
        }

        // ---- every tick ----

        private static void Down()
        {
            if (up == 0) return;
            bool here = wall != null || hidden.Count > 0 && hidden[0] != null;      // not when another level is there already
            WaysDown(here);
            if (sun != null) sun.intensity = sunWas;
            sun = null; dimWas = 1f;
            if (wall != null) wall.enabled = true;
            foreach (var c in off) if (c != null) c.enabled = true;
            off.Clear();
            foreach (var r in hidden) if (r != null) r.enabled = true;
            if (field != null) field.enabled = true;
            if (lit && here) { RenderSettings.fogColor = fogWas; RenderSettings.ambientLight = lightWas; RenderSettings.fogDensity = mistWas; }
            if (here && up == 2 && shown) Home();
            Narrower();                                          // after that: who leaves the box is taken back by the game
            foreach (var o in fills) if (o != null) Object.Destroy(o);
            if (drops != null) Object.Destroy(drops);
            if (film != null) Object.Destroy(film);
            film = null; filmMat = null;
            if (plan != null) foreach (var q in plan.Pieces) Drop(q);
            foreach (var s in sums) Forest.Drop(s);
            foreach (var o in mine) if (o != null) Object.Destroy(o);
            sums.Clear(); mine.Clear(); hidden.Clear(); fills.Clear(); Array.Clear(mats, 0, mats.Length);
            wall = null; field = null; drops = null; up = 0; shown = lit = false; matAt = 0; room = -1; lostAt = 0f;
        }

        private static int RoomAt(Vector3 p)
        {
            int x = Mathf.FloorToInt((p.x - plan.Low.x) / plan.Room), y = Mathf.FloorToInt((p.y - plan.Low.y) / plan.Room), z = Mathf.FloorToInt((p.z - plan.Low.z) / plan.Room);
            if (x < 0 || y < 0 || z < 0 || x >= plan.X || y >= plan.Y || z >= plan.Z) return -1;
            int i = plan.TableAt + ((x * plan.Y + y) * plan.Z + z) * 2, r = plan.Raw[i] | plan.Raw[i + 1] << 8;
            return r == 0xffff ? -1 : r;
        }
        /// <summary>Is there any cave at all at this place.</summary>
        private static bool CanBe(Vector3 p)
        {
            int x = Mathf.FloorToInt((p.x - plan.At.x) / plan.Step), y = Mathf.FloorToInt((p.y - plan.At.y) / plan.Step), z = Mathf.FloorToInt((p.z - plan.At.z) / plan.Step);
            if (x < 0 || y < 0 || z < 0 || x >= plan.Nx || y >= plan.Ny || z >= plan.Nz) return false;
            int i = (x * plan.Ny + y) * plan.Nz + z;
            return (plan.Raw[plan.CanAt + i / 8] >> (i & 7) & 1) != 0;
        }
        // ---- the way between the two halls: the game's own, a straight tunnel along z, 18 metres wide and 30 high. The file knows what is seen from each room of 32 metres,
        // but through this tunnel you look 600 metres far into the other hall, on a line that few of its rooms have (and in two of the three files none: there the tunnel was
        // rock). So that is worked out here, for where the eye is right now: a piece of the other side is drawn when a straight line from the eye to its box fits through the
        // tunnel. Nothing else of the other hall is: away from that line it costs what it did. (Pieces are wide and lie through each other, so a finer test than the box draws no less.) The same numbers as cave.inc. ----
        private const float TunA = 237f, TunB = 326f, TunL = -13f, TunR = 13f, TunLow = 2.5f, TunHigh = 41f;      // a little more than the walls: -9.6..9, 6..36.5
        private struct Sight { internal bool Any, Far; internal float Z, X, Y, Xa, Xb, Ya, Yb, FXa, FXb, FYa, FYb; }      // looking one way: how steep a line may be to the side and upwards, into the tunnel and out of its far end
        private static Sight ahead, back;
        private static Sight Aim(float z, float x, float y, float near, float far)
        {
            var s = new Sight { Z = z, X = x, Y = y, Xa = -1e6f, Xb = 1e6f, Ya = -1e6f, Yb = 1e6f };
            if (z >= far) return s;                              // behind it: the file knows this side
            if (z > near) { if (x < TunL || x > TunR || y < TunLow || y > TunHigh) return s; }      // beside the tunnel, in rock or in another cave
            else { float d = Mathf.Max(near - z, 0.01f); s.Xa = (TunL - x) / d; s.Xb = (TunR - x) / d; s.Ya = (TunLow - y) / d; s.Yb = (TunHigh - y) / d; }
            float e = Mathf.Max(far - z, 0.01f);
            s.FXa = Mathf.Max(s.Xa, (TunL - x) / e); s.FXb = Mathf.Min(s.Xb, (TunR - x) / e); s.FYa = Mathf.Max(s.Ya, (TunLow - y) / e); s.FYb = Mathf.Min(s.Yb, (TunHigh - y) / e);
            s.Any = true; s.Far = s.FXa <= s.FXb && s.FYa <= s.FYb;
            return s;
        }
        /// <summary>Leaves of lo..hi only where a * d is at most b.</summary>
        private static void Cut(float a, float b, ref float lo, ref float hi) { if (a > 1e-7f) hi = Mathf.Min(hi, b / a); else if (a < -1e-7f) lo = Mathf.Max(lo, b / a); else if (b < 0f) hi = lo - 1f; }
        /// <summary>Is there a line from the eye, no steeper than allowed, that ends in this box at a depth of d0..d1.</summary>
        private static bool Reach(ref Sight s, float xa, float xb, float ya, float yb, float d0, float d1, float x0, float x1, float y0, float y1)
        {
            if (d0 > d1 || x0 > x1 || y0 > y1) return false;
            Cut(xa, x1 - s.X, ref d0, ref d1); Cut(-xb, s.X - x0, ref d0, ref d1); Cut(ya, y1 - s.Y, ref d0, ref d1); Cut(-yb, s.Y - y0, ref d0, ref d1);
            return d0 <= d1;
        }
        private static bool Through(ref Sight s, float z0, float z1, Vector3 lo, Vector3 hi, float near, float far)
        {
            if (!s.Any) return false;
            if (Reach(ref s, s.Xa, s.Xb, s.Ya, s.Yb, Mathf.Max(z0, Mathf.Max(near, s.Z)) - s.Z, Mathf.Min(z1, far) - s.Z, Mathf.Max(lo.x, TunL), Mathf.Min(hi.x, TunR), Mathf.Max(lo.y, TunLow), Mathf.Min(hi.y, TunHigh))) return true;      // what lies in the tunnel itself
            return s.Far && Reach(ref s, s.FXa, s.FXb, s.FYa, s.FYb, Mathf.Max(z0, far) - s.Z, z1 - s.Z, lo.x, hi.x, lo.y, hi.y);      // and behind its far end
        }
        private static bool Sees(Piece q) => q.Hi.y > 0f && (Through(ref ahead, q.Lo.z, q.Hi.z, q.Lo, q.Hi, TunA, TunB) || Through(ref back, -q.Hi.z, -q.Lo.z, q.Lo, q.Hi, -TunB, -TunA));
        private static void Look(Vector3 eye)
        {
            int r = RoomAt(eye);
            if (r < 0) r = room;                                 // between two rooms: what the last one saw
            room = r;
            ahead = Aim(eye.z, eye.x, eye.y, TunA, TunB); back = Aim(-eye.z, eye.x, eye.y, -TunB, -TunA);
            for (int i = 0; i < plan.Pieces.Length; i++)
            {
                var q = plan.Pieces[i];
                if (q.Draw == null) continue;
                bool see = r < 0 || (plan.Raw[plan.SeeAt + r * plan.Words * 4 + i / 8] >> (i & 7) & 1) != 0 || Sees(q);
                if (q.Draw.enabled != see) q.Draw.enabled = see;
            }
        }
        private static bool InHalls(Vector3 p) => p.y > -1f && p.y < 112f && (new Vector2(p.x + 1f, p.z + 27f).magnitude < 252f || new Vector2(p.x, p.z - 596f).magnitude < 252f || Mathf.Abs(p.x) < 19f && p.z > 200f && p.z < 340f);
        /// <summary>The new caves close: whoever is in them stands at the start again.</summary>
        private static void Home()
        {
            var pm = PlayerManager.instance;
            var s = GameObject.Find("PlayerSpawn");
            if (pm != null && pm.player != null && s != null && !Gym.Inside && !InHalls(pm.player.transform.position) && pm.player.transform.position.y < 250f) Admin.Place(s.transform.position, true);
        }

        internal static void Tick()
        {
            if (wanted == null) return;
            Ask();
            if (level != Plugin.Map) { level = Plugin.Map; Down(); problem = ""; next = Time.unscaledTime + 0.2f; began = Time.unscaledTime; }
            if (digging != null && digging.isDone) { try { DigNext(); } catch (Exception e) { digging = null; Safe.WarnOnce("caveways", "Deep Caverns: titans keep the ways of the game: " + e.Message); } }
            if (shown && hidden.Count > 0 && hidden[0] == null) { Down(); next = Time.unscaledTime + 0.5f; began = Time.unscaledTime; }      // the same level was loaded once more
            var pm = PlayerManager.instance;
            if (shown && pm != null && pm.player != null) Stay(pm);
            if (Time.unscaledTime < next) return;
            int want = Want;
            if (up > 0 && want != up) { Down(); began = Time.unscaledTime; }
            if (want == 0)
            {
                bool soon = !Map && !PhotonNetwork.InRoom ? Which > 0 || Blue || Town.CaveLook() : false;
                if (soon && plan == null && reading == null && Plugin.Map == "Menu") Get(Ember ? 1 : Deep ? 3 : Blue ? 2 : 0);
                next = Time.unscaledTime + 0.4f;
                return;
            }
            if (problem != "" || pm == null || pm.player == null) return;
            try { Work(want, pm.player.transform.position); }
            catch (Exception e) { Safe.WarnOnce("cave", "Crystal Caverns: " + e); Down(); problem = "It could not be built here: " + e.Message; }
        }
        private static void Get(int which)
        {
            string file = which == 1 ? "cave3.pak" : which == 2 ? "cave4.pak" : which == 3 ? "deep.pak" : "cave.pak";
            planOf = which; plan = null;
            reading = Task.Run(() => { var b = Forest.Bytes(file); if (b == null) throw new Exception(file + " is missing"); return Read(b); });
        }

        private static void Work(int want, Vector3 me)
        {
            next = 0f;
            if (shown) { next = Time.unscaledTime + 0.4f; return; }
            if (up == 0) { up = want; var ask = (string[])pics.Clone(); ask[Gem] = PicOf(Gem); Preload.Ask(ask); }
            int file = up == 3 ? 1 : up == 4 ? 2 : up == 2 ? 3 : 0;
            if ((plan != null || reading != null) && planOf != file) { plan = null; reading = null; }
            if (plan == null)
            {
                if (reading == null) Get(file);
                if (!reading.IsCompleted) return;
                if (reading.IsFaulted) throw reading.Exception.InnerException;
                plan = reading.Result; reading = null;
            }
            if (matAt < pics.Length) { if (Coat(matAt)) matAt++; return; }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int most = Time.unscaledTime - began < 12f ? 12 : 4, busy = 0, left = 0;
            foreach (var q in plan.Pieces)
            {
                if (q.Which != 0 && q.Which != up || q.Ready) continue;
                left++;
                bool time = clock.ElapsedMilliseconds < most;
                if (q.Baking != null) { if (q.Baking.IsCompleted && time) Harden(q); else busy++; continue; }
                if (q.Making != null)
                {
                    if (!q.Making.IsCompleted || !time) { busy++; continue; }
                    var made = q.Making;
                    q.Making = null;
                    if (made.IsFaulted) throw made.Exception.InnerException;
                    Build(q, made.Result);
                    continue;
                }
                if (busy >= 10) continue;
                var p = plan; var it = q;
                q.Making = Task.Run(() => Make(p, it));
                busy++;
            }
            if (left == 0) Show();
        }

        /// <summary>What is seen from here, the water, the drops, and a way back for whoever is where nobody can be.</summary>
        private static void Stay(PlayerManager pm)
        {
            Vector3 me = pm.player.transform.position, eye = pm.centerEyeAnchor != null ? pm.centerEyeAnchor.transform.position : me;
            float t = Time.time;
            if (mats[Water] != null) mats[Water].mainTextureOffset = new Vector2(Mathf.Repeat(t * 0.013f, 1f), Mathf.Repeat(t * 0.008f, 1f));
            if (drops != null) drops.transform.position = new Vector3(Mathf.Round(me.x / 12f) * 12f, Mathf.Round(me.y / 40f) * 40f + 20f - Mathf.Repeat(t * 15f, 40f), Mathf.Round(me.z / 12f) * 12f);
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 0.06f;
            Look(eye);
            if (up != 2) return;
            Play(eye);
            bool away = Gym.Inside || me.y > 250f;
            Deeper(away ? 0f : eye.y);
            if (!away && Time.unscaledTime > nextBox) { nextBox = Time.unscaledTime + 0.5f; Nearest(me); }
            if (away) { lostAt = 0f; return; }
            if (CanBe(me + Vector3.up)) { lostAt = 0f; if (Physics.Raycast(me + Vector3.up * 0.3f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)) good = me; return; }
            if (lostAt == 0f) { lostAt = Time.unscaledTime; return; }
            if (Time.unscaledTime - lostAt < 1.5f || good == Vector3.zero) return;
            if (Admin.Place(good + Vector3.up * 0.5f, true) == null) lostAt = 0f;
        }
    }
}
