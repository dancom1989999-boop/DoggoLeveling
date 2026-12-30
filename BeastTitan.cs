// The Beast Titan of Attack on Quest 0.5.0h: its real model, pictures, moves and voice. They were made by the makers of Attack on Quest and are used here
// with their permission ("Mini, Attack on Quest", 29 December 2026) and with credit to them. They are not ours.
// All of it is inside the mod (art/ape.pak, art/ape_*.jpg and his voice in art/sounds.pak, made by tools/ape.py of the Quest version), so the version of the game does not matter.
// He fights the way he does there. The numbers, the messages and what they mean are the same as in ape.c of the Quest version: change them only in both.
// The host moves him and counts. Every player's own game says whether he got that player, and what that player's blades hit.
using System;
using System.Collections.Generic;
using System.IO;
using AoQShared;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Ape
    {
        internal const string Name = "Beast Titan", Stat = "ape", Credit = "Beast Titan: model, textures, animations and voice by the makers of Attack on Quest, used with their permission.";
        internal const int Idle = 0, Stand = 1, Walk = 2, LegR = 3, LegL = 4, ArmR = 5, ArmL = 6, Slam = 7, Grab = 8, Pick = 9, PickL = 10, Pitch = 11, PitchL = 12, Fall = 13, GetUp = 14, Eyes = 15, Killed = 16, Sweep = 17, SweepL = 18, GrabL = 19, Hold = 20, CoverR = 21, CoverL = 22;
        private const int Off = 0, Coming = 1, One = 2, Down = 3, Two = 4, Over = 5;

        // ---- the numbers, the same as in ape.c ----
        private const float Health = 7000f, CutsOff = 1000f, Adds = 2500f, Cooldown = 5f, SlamAt = 1.45f, SweepFrom = 1.2f, SweepTo = 1.75f, GrabFrom = 0.95f, GrabTo = 1.4f, ThrowAt = 1.6f, CrushAt = 2.05f, RockAt = 1.1f /* his hand is in the ground */, FallsAt = 1.12f, NapeFrom = 2.4f /* he lies there: his nape can be cut, if no hand is on it */, YellAt = 3f, RockSpeed = 250f, RockWide = 1.5f, HandWide = 1.5f;
        private const float SlamWide = 7.5f, SlamHand = 5f, NearStop = 10f, SeesFar = 100f, Forgets = 250f, WaitsMost = 120f;
        private const int Titans4 = 4, Gravel = 11;
        private const float RegrowWait = 14f, RegrowFor = 6f;      // after so long an arm or a leg starts to grow back, and this is how long it takes
        private const float LimbNear = 16f, LimbFar = 70f /* he walks this far to fetch one */, LimbSpeed = 130f, LimbWide = 2.4f, GravelSpeed = 170f, GravelWide = 1.1f;
        // how long each one lasts, how fast it plays, and how long the change into it takes: from the game's own list of moves
        private static readonly float[] Lasts = { 0f, 2.53f, 0f, 0f, 0f, 0f, 0f, 3.2f, 2.7f, 2.6f, 2.6f, 3.3f, 3.3f, 1e9f, 4.85f, 7.47f, 1e9f, 3.1f, 3.1f, 2.7f, 0f, 0f, 0f };
        private static readonly float[] Rate = { 1f, 0.4f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f };
        private static readonly float[] Into = { 0.5f, 0.05f, 0.5f, 0.75f, 0.75f, 0.75f, 0.75f, 0.35f, 0.3f, 0.35f, 0.35f, 0.15f, 0.15f, 0.3f, 0.4f, 0.5f, 0.25f, 0.35f, 0.35f, 0.3f, 0.45f, 0.4f, 0.4f };      // from anything else into this one
        private static readonly float[] Out = { 0f, 1f, 0f, 0f, 0f, 0f, 0f, 0.5f, 0.5f, 0.4f, 0.4f, 0.5f, 0.5f, 0.5f, 0.4f, 1f, 0f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f };                              // from one of his attacks back to standing or walking
        private static readonly float[] Pace = { 0f, 0f, 10.66f, 8.66f, 8.66f, 10.2f, 10.2f };
        private static readonly string[] Voices = { "beastintro", "beastyell", "beasthurt", "beastworry", "beastkill1", "beastkill2", "beastkill3", "beastkill4" };

        // ---- what is in the pack ----
        private sealed class Move { internal int Frames; internal float Ends; internal bool Loop; internal Vector3[] Hip; internal Vector2[] Goes; internal Quaternion[] Turn; }
        private sealed class Cap { internal int Bone, Limb; internal Vector3 A, B; internal float R; }
        private static int bones;
        private static int[] parent, key;
        private static Vector3[] restAt; private static Quaternion[] restTurn;
        private static Cap[] caps; private static Move[] moves; private static float fps;
        private static Vector3[] sv, sn; private static Vector2[] suv; private static Vector4[] st; private static BoneWeight[] sw; private static Matrix4x4[] bind;
        private static readonly int[] from = new int[5], count = new int[5]; private static readonly int[][] tris = new int[4][];
        private static int[] mouthAt; private static Vector3[] mouthWay; private static byte[][] talk; private static readonly Mesh[] stones = new Mesh[7];      // the things he fights with, made by tools/aperock.py: a boulder, that one crushed, four shards, torn up ground
        private const int Boulder = 0, Crushed = 1, Shard = 2, TornUp = 6;
        private static readonly Mesh[] meshes = new Mesh[5]; private static readonly int[][] uses = new int[5][];
        private static bool read, broken;
        private const int Hips = 0, Head = 1, LArm = 2, RArm = 3, LFore = 4, RFore = 5, LHand = 6, RHand = 7, LLeg = 10, RLeg = 11, LFoot = 12, RFoot = 13, Chest = 14, Neck = 15;

        private static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static bool Read()
        {
            if (read || broken) return read;
            broken = true;
            var b = Forest.Bytes("ape.pak");
            if (b == null) return false;
            using (var r = new BinaryReader(new MemoryStream(b)))
            {
                r.ReadInt32();
                bones = r.ReadInt32();
                parent = new int[bones]; restAt = new Vector3[bones]; restTurn = new Quaternion[bones];
                for (int i = 0; i < bones; i++) { parent[i] = r.ReadInt32(); restAt[i] = V3(r); restTurn[i] = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }
                key = new int[16];
                for (int i = 0; i < 16; i++) key[i] = r.ReadInt32();
                caps = new Cap[r.ReadInt32()];
                for (int i = 0; i < caps.Length; i++) caps[i] = new Cap { Bone = r.ReadInt32(), A = V3(r), B = V3(r), R = r.ReadSingle(), Limb = r.ReadInt32() };
                moves = new Move[r.ReadInt32()];
                fps = r.ReadInt32();
                for (int m = 0; m < moves.Length; m++)
                {
                    var o = moves[m] = new Move { Frames = r.ReadInt32(), Ends = r.ReadSingle(), Loop = r.ReadInt32() != 0 };
                    o.Hip = new Vector3[o.Frames]; o.Goes = new Vector2[o.Frames]; o.Turn = new Quaternion[o.Frames * bones];
                    for (int f = 0; f < o.Frames; f++)
                    {
                        o.Hip[f] = V3(r);
                        o.Goes[f] = new Vector2(r.ReadSingle(), r.ReadSingle());      // how far this move has carried him by now
                        for (int i = 0; i < bones; i++) o.Turn[f * bones + i] = new Quaternion(r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f);
                    }
                }
                int n = r.ReadInt32();
                sv = new Vector3[n]; sn = new Vector3[n]; suv = new Vector2[n]; st = new Vector4[n]; sw = new BoneWeight[n];
                for (int i = 0; i < n; i++)
                {
                    sv[i] = V3(r); sn[i] = V3(r); suv[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); st[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    var w = new BoneWeight { boneIndex0 = r.ReadByte(), boneIndex1 = r.ReadByte(), boneIndex2 = r.ReadByte(), boneIndex3 = r.ReadByte() };
                    w.weight0 = r.ReadByte() / 255f; w.weight1 = r.ReadByte() / 255f; w.weight2 = r.ReadByte() / 255f; w.weight3 = r.ReadByte() / 255f;
                    sw[i] = w;
                }
                for (int i = 0; i < 5; i++) { from[i] = r.ReadInt32(); count[i] = r.ReadInt32(); }
                bind = new Matrix4x4[bones];
                for (int i = 0; i < bones; i++) { var m = Matrix4x4.identity; for (int a = 0; a < 3; a++) for (int c = 0; c < 4; c++) m[a, c] = r.ReadSingle(); bind[i] = m; }
                for (int k = 0; k < 4; k++) { tris[k] = new int[r.ReadInt32()]; for (int i = 0; i < tris[k].Length; i++) tris[k][i] = r.ReadUInt16(); if (tris[k].Length % 2 == 1) r.ReadUInt16(); }
                mouthAt = new int[r.ReadInt32()]; mouthWay = new Vector3[mouthAt.Length];
                for (int i = 0; i < mouthAt.Length; i++) { mouthAt[i] = r.ReadInt32(); mouthWay[i] = V3(r); }
                talk = new byte[r.ReadInt32()][];
                for (int i = 0; i < talk.Length; i++) { int l = r.ReadInt32(); talk[i] = r.ReadBytes(l); r.ReadBytes((4 - l % 4) % 4); }
                for (int q = 0; q < stones.Length; q++)
                {
                    if (q == 1) r.ReadInt32();
                    int rv = r.ReadInt32(), ri = r.ReadInt32();
                    var v = new Vector3[rv]; var no = new Vector3[rv]; var u = new Vector2[rv]; var t = new int[ri];
                    for (int i = 0; i < rv; i++) { v[i] = V3(r); no[i] = V3(r); u[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); }
                    for (int i = 0; i < ri; i++) t[i] = r.ReadUInt16();
                    if (ri % 2 == 1) r.ReadUInt16();
                    stones[q] = new Mesh { name = "DoggoLeveling_ApeRock" + q, hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = no, uv = u, triangles = t };
                }
            }
            for (int part = 0; part < 5; part++)         // the body and the four limbs that can come off
            {
                int a = from[part], n = count[part];
                var m = new Mesh { name = "DoggoLeveling_Ape" + part, hideFlags = HideFlags.HideAndDontSave };
                var v = new Vector3[n]; var no = new Vector3[n]; var u = new Vector2[n]; var ta = new Vector4[n]; var w = new BoneWeight[n];
                Array.Copy(sv, a, v, 0, n); Array.Copy(sn, a, no, 0, n); Array.Copy(suv, a, u, 0, n); Array.Copy(st, a, ta, 0, n); Array.Copy(sw, a, w, 0, n);
                m.vertices = v; m.normals = no; m.uv = u; m.tangents = ta; m.boneWeights = w; m.bindposes = bind;
                var mine = new List<int>(); var lists = new List<int[]>();
                for (int k = 0; k < 4; k++)
                {
                    var l = new List<int>();
                    for (int i = 0; i + 2 < tris[k].Length; i += 3) if (tris[k][i] >= a && tris[k][i] < a + n) { l.Add(tris[k][i] - a); l.Add(tris[k][i + 1] - a); l.Add(tris[k][i + 2] - a); }
                    if (l.Count > 0) { mine.Add(k); lists.Add(l.ToArray()); }
                }
                m.subMeshCount = lists.Count;
                for (int k = 0; k < lists.Count; k++) m.SetTriangles(lists[k], k);
                if (part == 0) { var d = new Vector3[n]; for (int i = 0; i < mouthAt.Length; i++) d[mouthAt[i]] = mouthWay[i]; m.AddBlendShapeFrame("mouth", 100f, d, null, null); }
                meshes[part] = m;
                uses[part] = mine.ToArray();
            }
            return read = true;
        }

        private static readonly Material[] looks = new Material[5];
        private static readonly string[] Files = { "ape_skin2.jpg", "ape_skin1.jpg", "ape_skin3.jpg", "ape_hair.jpg", "ape_bark.jpg" };
        private static readonly string[] Bumps = { "ape_skin2_n.jpg", "ape_skin1_n.jpg", "ape_skin3_n.jpg", "ape_hair_n.jpg", null };
        /// <summary>The same materials as the original: the game's lit shader with his picture and its bumps, so the light of the map falls on him like on the other titans. The rock is plain bark.</summary>
        private static bool Painted()
        {
            for (int i = 0; i < 5; i++)
            {
                if (looks[i] != null) continue;
                var t = Forest.Picture(Files[i]);
                if (t == null) return false;
                var sh = Shader.Find("Standard");
                var like = sh == null ? Gym.Paint("FFFFFF") : null;
                if (sh == null && like == null) return false;
                if (sh == null) Safe.WarnOnce("apeshader" + i, "Beast Titan: this version of the game has no lit shader, he gets a plain one");
                var m = (sh != null ? new Material(sh) : new Material(like));
                m.name = "DoggoLeveling_" + Files[i];
                m.hideFlags = HideFlags.HideAndDontSave;
                foreach (var p in new[] { "_MainTex", "_BaseMap" }) if (m.HasProperty(p)) { m.SetTexture(p, t); m.SetTextureOffset(p, Vector2.zero); m.SetTextureScale(p, Vector2.one); }
                foreach (var p in new[] { "_Color", "_BaseColor" }) if (m.HasProperty(p)) m.SetColor(p, Color.white);
                if (Bumps[i] != null && m.HasProperty("_BumpMap"))
                {
                    var b = Forest.Picture(Bumps[i]);
                    if (b != null) { m.SetTexture("_BumpMap", b); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
                    m.SetFloat("_Glossiness", 0.5f); m.SetFloat("_Metallic", 0f);
                }
                looks[i] = m;
            }
            return true;
        }

        // ---- the game's own lightning, blood, dust and sounds: the Beast Titan has the same ones as the Warhammer Titan, and that one is in every version ----

        private static GameObject hammer, big;
        private static AudioClip thunder, bolts, fall, dead, stepClip;
        private static bool looked;
        internal static void Borrow()
        {
            if (looked) return;
            looked = true;
            hammer = Resources.Load<GameObject>("WarhammerMulti");
            big = Resources.Load<GameObject>("NetworkArmouredTitanBig");
            Component c = null;
            if (hammer != null) foreach (var x in hammer.GetComponentsInChildren<MonoBehaviour>(true)) if (x != null && x.GetType().Name == "WarhammerController") c = x;
            if (c != null)
            {
                AudioClip Get(string f) { var i = Safe.Field(c.GetType(), f); return i != null ? Safe.Get<AudioClip>(c, i) : null; }
                thunder = Get("_thunder"); bolts = Get("_lightningBolts"); fall = Get("_fall"); dead = Get("_death");
            }
            var foot = Find(hammer, "Collider_LeftFoot");
            var fs = foot != null ? foot.GetComponent("Footstep") : null;
            var ff = fs != null ? Safe.Field(fs.GetType(), "_footStep") : null;
            if (ff != null) stepClip = Safe.Get<AudioClip>(fs, ff);
            Safe.Log?.LogInfo($"Beast Titan: lightning {Find(hammer, "Lightning") != null}, blood {Find(hammer, "StrikeBlood") != null}, dust {Find(big, "DustParticleLarge") != null}, sounds {thunder != null} {bolts != null} {fall != null} {dead != null} {stepClip != null}");
        }
        private static Transform Find(GameObject g, string name)
        {
            if (g == null) return null;
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
        private static GameObject Effect(GameObject from, string name, Vector3 at, float size, float lasts)
        {
            var t = Find(from, name);
            if (t == null) return null;
            var g = Object.Instantiate(t.gameObject, at, t.rotation);
            g.name = "DoggoLeveling_" + name;
            foreach (var c in g.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var c in g.GetComponentsInChildren<MonoBehaviour>(true)) if (c != null && c.GetType().Name == "Footstep") Object.DestroyImmediate(c);
            g.transform.localScale = Vector3.one * size;
            g.SetActive(true);
            var p = g.GetComponent<ParticleSystem>();
            if (p != null) p.Play(true);
            Object.Destroy(g, lasts);
            return g;
        }
        // the same for the Attack Titan
        internal static GameObject Fx(string name, Vector3 at, float size, float lasts) => Effect(name == "DustParticleLarge" ? big : hammer, name, at, size, lasts);
        internal static AudioClip ThunderClip => thunder; internal static AudioClip BoltsClip => bolts; internal static AudioClip FallClip => fall; internal static AudioClip DeadClip => dead; internal static AudioClip StepClip => stepClip;
        private static AudioSource mouthpiece;
        /// <summary>One of the game's sounds, from him. If this version does not have it, one of ours.</summary>
        private static void Sound(AudioClip clip, string ours, float volume = 1f, float pitch = 1f)
        {
            if (Sfx.Volume != null && Sfx.Volume.Value <= 0f) return;
            if (clip == null || mouthpiece == null) { Sfx.Play(ours, shown + Vector3.up * 5f, volume, 60f, pitch); return; }
            mouthpiece.PlayOneShot(clip, volume * (Sfx.Volume != null ? Sfx.Volume.Value : 1f));
        }

        // ---- how it stands ----
        private static int phase, act = -1, limbs, target = -1, left, cues;
        private static float phaseAt, actAt, health, most, part01, yaw, heard, nextSend, nextFull, quiet, nextAttack, nextTarget, nextWay, calledAt, lastHurt;
        private static Vector3 pos, home, way;           // what the host says
        private static bool walking, hunting, leads, soon;
        private static readonly float[] worn = new float[5];     // what each limb took already, and his eyes
        private static int cover = -1;                  // which hand is on his nape: 0 left, 1 right, -1 none
        private static int carries;                       // what he throws next: 0 a rock, 1 a hand full of rubble, 2 and more one of his own limbs that were cut off
        private static readonly float[] cutAt = new float[4], grow = new float[4], grewTo = new float[4];      // grow: 0 to 1, how far each limb has grown back
        private static readonly List<GameObject> called = new List<GameObject>();
        // what I see
        private static GameObject root, rock;
        private static Transform[] bone; private static readonly SkinnedMeshRenderer[] skins = new SkinnedMeshRenderer[5];
        private static Vector3 shown, hipWas, hipNow; private static float syaw, moveTime, blendAt, blendFor, oldTime, headWeight, leftWeight, rightWeight, mouth;
        private static int playing = -1, before = -1, shownLimbs, stepped;
        private static Quaternion[] was, now;
        private sealed class Flying { internal GameObject Go; internal Vector3 At, Way, Spin; internal float Born, Ends; internal int Kind, Limb; internal bool Lies, Held; internal Quaternion Turn; }      // Kind: 1 a rock, 2 a limb he threw, 3 rubble. Limb: which one, from 1
        private static readonly List<Flying> flying = new List<Flying>();
        private static float safeUntil, nextThrown, talkAt; private static int talkNow = -1; private static AudioSource voice;

        internal static bool Here => phase > Off && phase < Over;
        internal static Vector3 At => shown;
        internal static bool Is(Collider c) => root != null && c != null && c.transform.IsChildOf(root.transform);
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        private static bool Fights => phase == One || phase == Two;
        private static bool Cut(int limb) => (limbs >> limb & 1) != 0;
        private static bool Lying => phase == Down || Cut(0) && Cut(1);
        private static bool Hurts => Fights || phase == Down && act == Fall && Time.time - actAt > NapeFrom;
        private static Vector3 Nape => bone[key[Neck]].TransformPoint(new Vector3(0.221f, -0.578f, -1.821f));
        private static bool Limps => (limbs & 15) != 0;              // without an arm or a leg he never stands still
        private static float Quick => Frost.Hard ? 1.2f : 1f;
        private static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        private static Vector3 Ahead(float y) => Quaternion.Euler(0f, y, 0f) * Vector3.forward;
        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private static void Away(GameObject g) { if (g != null) Object.Destroy(g); }

        internal static void Clear()                     // a new level: the objects are gone
        {
            phase = Off; act = playing = -1; limbs = shownLimbs = carries = 0; cover = -1; Array.Clear(grow, 0, 4); Array.Clear(grewTo, 0, 4);
            root = rock = null; bone = null; flying.Clear(); called.Clear(); talkNow = -1; leads = false; comesAt = 0f;
        }

        private static void Remove()
        {
            Away(root);
            foreach (var f in flying) Away(f.Go);
            if (talkNow >= 0) Sfx.Stop(voice, Voices[talkNow]);
            Clear();
            quiet = Time.time + 2f;                      // late messages must not bring him back
        }

        internal static string Status()
        {
            string h = Mathf.CeilToInt(100f * part01) + "% health left";
            if (phase == Coming) return "The Beast Titan is coming!";
            if (phase == One) return $"Beast Titan: {h}. " + (Lying ? cover >= 0 ? "He is down! Cut the hand off his nape!" : "He is down, and his nape is open!" : "A strong cut takes off an arm or a leg.");
            if (phase == Down) return $"The Beast Titan is down and has called titans. {left} left, then he gets up again! " + (cover >= 0 ? "Cut the hand off his nape." : "His nape is open: what you cut now he won't have later.");
            if (phase == Two) return $"Beast Titan, second round: {h}.";
            return "He is not here.";
        }

        // ---- the menu ----

        internal static void Summon(Vector3 where)
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null || Time.time < quiet) { Plugin.Say("Not now. Try again in a moment", true); return; }
            if (!Read() || !Painted()) { Plugin.Say(broken && !read ? "ape.pak is missing from the mod" : "Not ready yet. Try again in a moment", true); return; }
            Remove();
            quiet = 0f;
            leads = true;
            home = pos = shown = where;
            var stand = pm.bossSpawn != null ? pm.bossSpawn : pm.armouredSpawn;
            yaw = syaw = stand != null ? stand.eulerAngles.y : 180f;                                       // the way the game's own bosses face here, whoever called him
            Ways.Mine = Is; Ways.Clear();
            most = health = Health * Frost.Size();
            part01 = 1f; limbs = 0; left = Titans4; hunting = walking = false; target = -1; lastHurt = 0f;
            Array.Clear(worn, 0, 5);
            nextAttack = Time.time + 8f; nextWay = 0f;
            Next(Coming);
            Do(Stand);
            Tell(true);
            Link.Announce("Lightning! The Beast Titan is here!");
        }

        internal static void Dismiss()
        {
            if (!Games.Host || phase == Off) return;
            Link.SendOwn("ape", 2, 0);
            Escapes();
        }

        private static void Escapes()
        {
            Thunder(shown);
            if (phase > Off && phase < Over) Plugin.Show("The Beast Titan is escaping!");
            Remove();
        }

        internal static void Weaken(int percent)
        {
            if (!Games.Host || !Fights) { Plugin.Say("Not now: he can't be hurt", true); return; }
            health = Mathf.Max(1f, health * (100 - Mathf.Clamp(percent, 0, 99)) / 100f);
            part01 = health / most; soon = true;
            Plugin.Say($"The Beast Titan lost {percent}% of his health");
        }

        /// <summary>The host tells him what to do: one of his attacks, or -1 = come to me.</summary>
        internal static void Order(int what)
        {
            if (!Games.Host || !Fights || Lying) { Plugin.Say("Not now: he can't do that", true); return; }
            target = Me; hunting = true; nextTarget = Time.time + 15f;
            if (what < 0) { Say(0); Plugin.Say("He is coming for you"); soon = true; return; }
            if (act >= 0) { Plugin.Say("Wait until he is done", true); return; }
            if (Cut(2) && Cut(3)) { Plugin.Say("He has no arms left for that", true); return; }
            if (what == Pick && Cut(3)) what = PickL;
            if (what == Grab && Cut(3)) what = GrabL;
            if (what == Sweep && (Cut(3) || !Cut(2) && UnityEngine.Random.value < 0.5f)) what = SweepL;
            if (what == Pick || what == PickL) carries = Picks(false);
            nextAttack = Time.time + Cooldown + 2f;
            Do(what);
        }

        // ---- the host ----

        private static readonly Dictionary<int, Vector3> foes = new Dictionary<int, Vector3>();
        private static void Next(int to) { phase = to; phaseAt = Time.time; soon = true; }
        private static void Do(int what) { if (what == Fall && act != Fall) cover = !Cut(3) ? 1 : !Cut(2) ? 0 : -1; act = what; actAt = Time.time; cues = 0; soon = true; }
        private static void Say(int what) { Link.SendOwn("ape", 4, what); Speaks(what); }

        private static void Lead(float dt)
        {
            float t = Time.time;
            if (!leads)                                  // the old host has left: I go on from what I have seen
            {
                leads = true;
                health = part01 * most; home = pos; calledAt = t; called.Clear(); nextAttack = t + 3f;
                for (int i = 0; i < 4; i++) cutAt[i] = t - (grow[i] > 0f ? RegrowWait + grow[i] * RegrowFor : 0f);
            }
            if (act >= 0) Carry(dt);
            if (act >= 0 && t - actAt > Lasts[act])
            {
                int done = act;
                act = -1; soon = true;
                if ((done == Pick || done == PickL) && !Lying) Do(done == Pick ? Pitch : PitchL);
            }
            Regrows(t);
            if (Lying && Here && act != Fall && phase != Coming) Do(Fall);
            if (phase == Coming) { if (t - phaseAt > 5f) Next(One); }
            else if (phase == Down) Waits(t);
            else if (Fights) Hunt(t, dt);
            pos.y = Mathf.MoveTowards(pos.y, Frost.Ground(pos, pos.y), 12f * dt);
            if (t > nextFull) { nextFull = t + 3f; Tell(true); }
            else if (t > nextSend || soon) Tell(soon);
        }

        /// <summary>A move takes him along: when he falls he ends up behind where he stood.</summary>
        private static void Carry(float dt)
        {
            float b = (Time.time - actAt) * Rate[act], a = Mathf.Max(0f, b - dt * Rate[act]);
            var d = Gone(act, b) - Gone(act, a);
            pos = Ways.Step(pos, pos + Quaternion.Euler(0f, yaw, 0f) * new Vector3(d.x, 0f, d.y));
        }
        private static Vector2 Gone(int m, float time)
        {
            var o = moves[m];
            float f = Mathf.Clamp(time * fps, 0f, o.Frames - 1.001f);
            int a = (int)f;
            return Vector2.Lerp(o.Goes[a], o.Goes[Mathf.Min(a + 1, o.Frames - 1)], f - a);
        }

        /// <summary>A limb of his that lies here. limb: from 1.</summary>
        private static Flying LimbLies(int limb) { foreach (var f in flying) if (limb > 0 && f.Go != null && f.Lies && !f.Held && f.Limb == limb) return f; return null; }
        /// <summary>What he picks up: a limb that was cut off if one lies near, or else a rock or a hand full of rubble.</summary>
        private static int Picks(bool gravel)
        {
            float near = LimbNear; int best = 0;
            for (int l = 1; l <= 4; l++) { var f = LimbLies(l); if (f != null && Flat(f.At, pos) < near) { near = Flat(f.At, pos); best = l; } }
            return best > 0 ? best + 1 : gravel || UnityEngine.Random.value < 0.3f ? 1 : 0;
        }
        /// <summary>The nearest limb of his that he can go and fetch.</summary>
        private static Flying LimbToFetch()
        {
            float near = LimbFar; Flying best = null;
            for (int l = 1; l <= 4; l++) { var f = LimbLies(l); if (f != null && Flat(f.At, pos) < near && Mathf.Abs(f.At.y - pos.y) < 8f) { near = Flat(f.At, pos); best = f; } }
            return best;
        }
        /// <summary>What was cut off grows back, slowly, each one on its own.</summary>
        private static void Regrows(float t)
        {
            float wait = RegrowWait * (Frost.Hard ? 0.65f : 1f), takes = RegrowFor * (Frost.Hard ? 0.75f : 1f);
            for (int i = 0; i < 4; i++)
            {
                if (!Cut(i)) { grow[i] = 0f; continue; }
                float g = Mathf.Clamp01((t - cutAt[i] - wait) / takes);
                if (g > 0f && grow[i] <= 0f) soon = true;
                grow[i] = g;
                if (g >= 1f && Fights) { limbs &= ~(1 << i); grow[i] = worn[i] = 0f; soon = true; }
            }
            if (Fights && act == Fall && !Lying) { Do(GetUp); hunting = true; nextAttack = t + 7f; }      // he has a leg to stand on again
        }

        private static void Hunt(float t, float dt)
        {
            walking = false;
            if (t > nextTarget)
            {
                nextTarget = t + 1f;
                float whole = Health * Frost.Size();
                if (health > 0f && Mathf.Abs(whole - most) > 1f) { health = Mathf.Max(1f, health * whole / most); most = whole; soon = true; }      // someone came or left
                foes.Clear();
                foreach (var kv in Games.Places()) if (Frost.Sees(PhotonNetwork.CurrentRoom.GetPlayer(kv.Key)) && !Gym.Contains(kv.Value) && !(kv.Key == Me && StaticVariables.killed)) foes[kv.Key] = kv.Value;
                target = -1;
                float near = 1e9f;
                foreach (var kv in foes) if (Flat(kv.Value, pos) < near) { near = Flat(kv.Value, pos); target = kv.Key; }
            }
            Vector3 head = Vector3.zero;
            bool have = target >= 0 && Place(target, out head);
            float far = have ? Flat(head, pos) : 1e9f;
            if (hunting) { if (far > Forgets && t > lastHurt + 10f) hunting = false; }
            else if (have && (far < SeesFar && (t - phaseAt < 6f || Vector3.Angle(Ahead(yaw), new Vector3(head.x - pos.x, 0f, head.z - pos.z)) < 90f) || t < lastHurt + 3f)) { hunting = true; nextAttack = t + Cooldown; Say(0); }
            if (Lying) return;
            float turn = Titans.BossTurn;
            Vector3 to;
            bool around = false;
            if (hunting && have)
            {
                to = head;
                var own = act < 0 && far > 24f && !(Cut(2) && Cut(3)) && t < nextAttack + 12f ? LimbToFetch() : null;
                bool fetch = own != null && Flat(own.At, pos) > LimbNear - 3f;
                if (fetch) { to = own.At; far = Flat(own.At, pos) + 1f; }
                bool aims = act < 0 || (act == Slam || act == Grab || act == GrabL || act == Sweep || act == SweepL) && t - actAt < 0.9f || act == Pick || act == PickL || (act == Pitch || act == PitchL) && t - actAt < 1.3f;
                var piece = (act == Pick || act == PickL) && t - actAt < RockAt ? LimbLies(carries - 1) : null;
                if (piece != null) { aims = false; yaw = Mathf.MoveTowardsAngle(yaw, YawOf(piece.At - pos) + (act == Pick ? -34f : 34f), turn * 1.5f * dt); }      // his hand goes to the limb that lies there
                if (aims && far > (Limps ? NearStop : 3f)) yaw = Mathf.MoveTowardsAngle(yaw, act < 0 && far > NearStop ? Ways.Steer(pos, Ways.Corner(0, pos, to), out around) : YawOf(to - pos), turn * dt);
                if (act < 0 && !fetch && t > nextAttack && !(Cut(2) && Cut(3)))
                {
                    bool right = !Cut(3) && (Cut(2) || UnityEngine.Random.value < 0.5f);
                    float high = head.y - 1.6f - pos.y;
                    if (far < 24f && high < 27f)         // close: a slam, a swing along the ground, or he reaches up
                    {
                        Do(high > 9f ? right ? Grab : GrabL : UnityEngine.Random.value < 0.5f ? Slam : right ? Sweep : SweepL);
                        nextAttack = t + Cooldown / Quick;
                        return;
                    }
                    if (far >= 50f || high >= 27f || Limps || own != null || t > nextAttack + 3f)      // far: he throws. In between he comes closer first, and throws rubble if that takes too long
                    {
                        carries = Picks(far < 70f);
                        Do(right ? Pick : PickL);
                        nextAttack = t + Cooldown / Quick + 3f;
                        return;
                    }
                }
            }
            else
            {
                if (t > nextWay) { nextWay = t + 20f; way = home + new Vector3(UnityEngine.Random.Range(-100f, 100f), 0f, UnityEngine.Random.Range(-100f, 100f)); }
                to = way; far = Flat(to, pos);
                if (act < 0 && far > NearStop) yaw = Mathf.MoveTowardsAngle(yaw, Ways.Steer(pos, Ways.Corner(0, pos, to), out around), turn * dt);
            }
            if (act >= 0 || far < NearStop && !Limps) return;
            if (!Limps && Mathf.Abs(Mathf.DeltaAngle(yaw, Ways.Steer(pos, Ways.Corner(0, pos, to), out around))) > (around ? 30f : 60f)) return;      // first he turns around
            walking = true;
            float step = (Limps ? Pace[Gait(true)] * Quick : Mathf.Min(Pace[Gait(true)] * Quick, far - NearStop + 2f)) * dt;
            pos = Forest.Around(Ways.Step(pos, pos + Ahead(yaw) * step), to, 3.5f, step);          // not through walls, and around the new trees and houses
        }

        /// <summary>He lies there until the titans he called are dead.</summary>
        private static void Waits(float t)
        {
            float since = t - phaseAt;
            walking = false;
            if (since > YellAt && calledAt < phaseAt)
            {
                calledAt = t;
                left = Titans4;
                Say(1);
                Link.Announce("The Beast Titan calls titans! Kill all four before he gets up");
                for (int i = 0; i < Titans4; i++)
                {
                    var p = pos + Ahead(yaw + 45f + i * 90f) * 35f;
                    p.y = Frost.Ground(p, pos.y);
                    var go = Spawner.MakeAt(i % 2 == 0 ? "Normal" : "Abnormal", 0f, p);
                    if (go != null) called.Add(go);
                }
            }
            if (calledAt < phaseAt || t < calledAt + 2f) return;
            int alive = 0;
            foreach (var go in called) if (!Spawner.Gone(go)) alive++;
            if (called.Count == 0) alive = left;         // the old host called them: I can only wait
            if (alive != left) { left = alive; soon = true; }
            if (left > 0 && t - calledAt < (called.Count == 0 ? 30f : WaitsMost)) return;
            most = Health * Frost.Size();                // whoever has joined by now counts too
            part01 = Mathf.Max(0.25f, part01); health = most * part01;      // cuts into his nape while he was down count
            limbs = 0; left = 0; cover = -1;
            Array.Clear(worn, 0, 5);
            hunting = true;
            nextAttack = t + 7f;
            Next(Two);
            Do(GetUp);
            Link.Announce("The Beast Titan gets up again. Now finish him!");
        }

        /// <summary>Somebody hit him. limb: 0 1 his legs, 2 3 his arms, 4 his eyes, 5 his nape, -1 the rest. As much as you can do: there is no limit.</summary>
        private static void Damage(int limb, float amount, Vector3 at)
        {
            if (!Hurts || !(amount > 0f) || limb > 5 || limb >= 0 && limb < 4 && Cut(limb)) return;
            lastHurt = Time.time;
            soon = true;
            if (Lying)                                   // he is down: only his nape counts, and the hand on it can be cut off
            {
                if (cover >= 0 && limb == 2 + cover)
                {
                    worn[limb] += amount;
                    if (amount < CutsOff && worn[limb] < Adds) return;
                    worn[limb] = 0f;
                    limbs |= 1 << limb; cutAt[limb] = lastHurt; grow[limb] = 0f; cover = -1;
                    Say(2);
                    Link.Announce("His hand is off! His nape is open!");
                    return;
                }
                if (limb != 5 || cover >= 0) return;
                health -= amount;
                if (phase == Down) health = Mathf.Max(health, 0.25f * most);
                part01 = Mathf.Max(0f, health / most);
            }
            else
            {
                if (limb == 5) limb = -1;
                health -= amount;
                part01 = Mathf.Max(0f, health / most);
                if (limb >= 0)
                {
                    worn[limb] += amount;
                    if (amount >= CutsOff || worn[limb] >= Adds)
                    {
                        worn[limb] = 0f;
                        if (limb < 4) { limbs |= 1 << limb; cutAt[limb] = lastHurt; grow[limb] = 0f; if (health > 0f) Say(2); if (limb > 1 && (act == Pick || act == PickL || act == Pitch || act == PitchL)) act = -1; }
                        else if (health > 0f && !Lying && act != Eyes) { Do(Eyes); Say(3); }
                    }
                }
            }
            if (health > 0f || phase == Down) return;
            if (phase == One) { health = most; part01 = 1f; calledAt = 0f; left = Titans4; Next(Down); if (act != Fall) Do(Fall); Tell(true); return; }
            Next(Over);
            Do(Killed);
            Tell(true);
            Link.Announce("The Beast Titan is beaten!");
            Won();
        }

        private static bool Place(int actor, out Vector3 head)
        {
            var pm = PlayerManager.instance;
            head = Vector3.zero;
            if (actor != Me) return Games.HeadOf(actor, out head);
            if (pm == null || pm.centerEyeAnchor == null) return false;
            head = pm.centerEyeAnchor.transform.position;
            return true;
        }

        private static void Tell(bool sure)
        {
            float t = Time.time;
            soon = false;
            nextSend = t + 0.125f;
            heard = t;
            var f = new[] { phase, pos.x, pos.y, pos.z, yaw, act, act >= 0 ? t - actAt : 0f, part01, limbs, hunting ? target : -1, walking ? 1f : 0f, left, t - phaseAt, most, carries, grow[0], grow[1], grow[2], grow[3], cover };
            if (sure) Link.SendOwn("ape", 0, f); else Link.SendFast("ape", 0, f);
        }

        // ---- messages ----

        private static bool Fine(Vector3 v) => v.sqrMagnitude < 1e10f;

        internal static bool Message(PunPlayer who, string what, object[] d)
        {
            if (what != "ape") return false;
            if (d.Length < 3 || !(d[1] is int op)) return true;
            if (op == 0)
            {
                if (!who.IsMasterClient || Games.Host || Time.time < quiet || !(d[2] is float[] f) || f.Length < 14) return true;
                foreach (float x in f) if (!(x > -1e9f && x < 1e9f)) return true;
                int p = (int)f[0], a = (int)f[5];
                if (p <= Off || p > Over || a < -1 || a >= Lasts.Length || p == Over && phase == Off) return true;
                if (!Read()) return true;
                bool first = phase == Off, dies = p == Over && phase != Over;
                pos = new Vector3(f[1], f[2], f[3]); yaw = f[4] % 360f;
                if (first) { Clear(); shown = pos; syaw = yaw; shownLimbs = (int)f[8]; }
                float at = Time.time - Mathf.Max(0f, f[6]);
                if (a != act || a >= 0 && Mathf.Abs(at - actAt) > 0.6f) { bool same = a == act && a == Fall; act = a; if (!same) { actAt = at; cues = 0; } }
                part01 = Mathf.Clamp01(f[7]); limbs = (int)f[8] & 15; target = (int)f[9]; hunting = target >= 0; walking = f[10] > 0f; left = (int)f[11]; phaseAt = Time.time - f[12]; most = Mathf.Max(1f, f[13]);
                phase = p; heard = Time.time; leads = false;
                if (f.Length >= 20) { cover = Mathf.Clamp(Mathf.RoundToInt(f[19]), -1, 1); carries = Mathf.Clamp((int)f[14], 0, 5); for (int i = 0; i < 4; i++) grow[i] = Mathf.Clamp01(f[15 + i]); }
                if (dies) Won();
            }
            else if (op == 1) { if (Games.Host && d.Length > 4 && d[2] is int limb && d[3] is float amount && d[4] is Vector3 at && Frost.Sees(who) && Fine(at) && Link.Few(who, "apehit", 6, 0.3f)) { if (Link.Ready(who, "apetold", 10f)) Safe.Log?.LogInfo($"Beast Titan: player {who.ActorNumber} hit him for {amount:0}"); Damage(limb, amount, at); } }
            else if (op == 2) { if (who.IsMasterClient && phase > Off) Escapes(); }
            else if (op == 3) { if (who.IsMasterClient && phase > Off && d.Length > 3 && d[2] is Vector3 a && d[3] is Vector3 w && Fine(a) && Fine(w)) Throws(a, w, d.Length > 4 && d[4] is int thing ? thing : 0); }
            else if (op == 5) Expect(who.ActorNumber, d[2] is int kind && kind == 2);
            else if (op == 4) { if (d[2] is int v && v >= 0 && v < Voices.Length && phase > Off && (v > 3 || who.IsMasterClient) && Link.Ready(who, "apevoice" + v, 1f)) Speaks(v); }
            return true;
        }

        // ---- what everyone sees and hears ----

        private static void Speaks(int what)
        {
            if (bone == null) return;
            if (talkNow >= 0) Sfx.Stop(voice, Voices[talkNow]);
            talkNow = what;
            talkAt = Time.time;
            voice = Sfx.Play(Voices[what], bone[key[Head]].position, 1f, 40f);
        }

        /// <summary>The bolt from the sky he leaves with.</summary>
        internal static void Thunder(Vector3 at)
        {
            if (bolts != null && Sfx.Volume != null && Sfx.Volume.Value > 0f)
            {
                var o = new GameObject("DoggoLeveling_Bolt");
                o.transform.position = at;
                var a = o.AddComponent<AudioSource>();
                a.spatialBlend = 1f; a.minDistance = 80f; a.maxDistance = 1000f; a.dopplerLevel = 0f; a.clip = bolts; a.volume = Sfx.Volume.Value;
                a.Play();
                Object.Destroy(o, bolts.length + 0.5f);
            }
            else Sfx.Play("blast", at, 1f, 120f, 0.6f);
            var g = Effect(hammer, "LightningBolt", at, 1f, 1.5f);
            Component c = g != null ? g.GetComponent("LightningBoltScript") : null;
            if (c == null) { Away(g); Beasts.AddBit("bolt", at, Vector3.zero, 0.4f, 3.5f, 0.1f, false); return; }
            foreach (var f in new[] { "StartObject", "EndObject" }) { var i = Safe.Field(c.GetType(), f); if (i != null) Safe.Set(c, i, null); }
            var from = Safe.Field(c.GetType(), "StartPosition"); var to = Safe.Field(c.GetType(), "EndPosition");
            if (from != null) Safe.Set(c, from, at + Vector3.up * 100f);
            if (to != null) Safe.Set(c, to, at);
        }
        private static void BigDust(Vector3 at) { at.y = shown.y; if (Effect(big, "DustParticleLarge", at, 1.5f, 12f) == null) Dust(at, 12f, 14); }
        private static void Dust(Vector3 p, float wide, int n) { for (int i = 0; i < n; i++) Beasts.AddBit("bdust", p + Ahead(i * 360f / n) * wide * 0.3f + Vector3.up * 0.5f, Ahead(i * 360f / n) * wide + Vector3.up, 1.2f, 1.5f, wide * 0.35f, false); }
        private static bool Cue(int n, float when) { if (Time.time - actAt < when || (cues & 1 << n) != 0) return false; cues |= 1 << n; return Time.time - actAt < when + 1f; }

        private static void Won()
        {
            phaseAt = Time.time;
            Sound(dead, "death", 1f, 0.8f);
            Progress.WonFrost(Stat, Name);
        }

        private static bool better;
        /// <summary>His own look, or the better one.</summary>
        private static void Dress(int k, bool wanted)
        {
            var r = skins[k];
            if (r == null) return;
            if (!wanted || !BossLooks.Beast(k, bind, out var mesh, out var l))
            {
                mesh = meshes[k];
                l = new Material[uses[k].Length];
                for (int i = 0; i < l.Length; i++) l[i] = looks[uses[k][i]];
            }
            r.sharedMesh = mesh; r.sharedMaterials = l;
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * 34f);
        }

        private static bool Build()
        {
            if (root != null) return true;
            if (!Read() || !Painted()) return false;
            Borrow();
            root = new GameObject("DoggoLeveling_BeastTitan");
            root.transform.SetPositionAndRotation(shown, Quaternion.Euler(0f, syaw, 0f));
            var body = root.AddComponent<Rigidbody>();   // it moves, so it is never the floor
            body.isKinematic = true; body.useGravity = false;
            bone = new Transform[bones];
            for (int i = 0; i < bones; i++)
            {
                var o = new GameObject("bone" + i);
                o.transform.SetParent(parent[i] < 0 ? root.transform : bone[parent[i]], false);
                o.transform.localPosition = restAt[i]; o.transform.localRotation = restTurn[i];
                bone[i] = o.transform;
            }
            for (int k = 0; k < 5; k++)
            {
                var o = new GameObject("skin" + k);
                o.transform.SetParent(root.transform, false);
                var r = skins[k] = o.AddComponent<SkinnedMeshRenderer>();
                r.bones = bone; r.rootBone = bone[key[Hips]];
                Dress(k, false);
                r.localBounds = new Bounds(Vector3.zero, Vector3.one * 34f);
                r.updateWhenOffscreen = false; r.quality = SkinQuality.Bone4;
                r.enabled = k == 0 || (shownLimbs >> k - 1 & 1) == 0;
            }
            better = false;
            Array.Clear(grewTo, 0, 4);
            touch = new GameObject[caps.Length];
            for (int i = 0; i < caps.Length; i++)
            {
                var o = touch[i] = new GameObject("touch");
                o.transform.SetParent(bone[caps[i].Bone], false);
                Frost.Capsule(o.transform, caps[i].A, caps[i].B, caps[i].R);
                o.SetActive(caps[i].Limb < 0 || caps[i].Limb > 3 || (shownLimbs >> caps[i].Limb & 1) == 0);
            }
            was = new Quaternion[bones]; now = new Quaternion[bones];
            playing = -1;
            mouthpiece = root.AddComponent<AudioSource>();
            mouthpiece.playOnAwake = false; mouthpiece.spatialBlend = 1f; mouthpiece.dopplerLevel = 0f; mouthpiece.minDistance = 10f; mouthpiece.maxDistance = 600f;
            return true;
        }
        private static GameObject[] touch;

        /// <summary>Which of his moves goes with how he stands now.</summary>
        private static int Gait(bool goes) => Cut(1) ? LegR : Cut(0) ? LegL : !goes ? Idle : Cut(3) ? ArmR : Cut(2) ? ArmL : Walk;

        private static void Sample(int m, float time, Quaternion[] to, out Vector3 hip)
        {
            var o = moves[m];
            float f = Mathf.Clamp(time * fps, 0f, o.Frames - 1.001f);
            int a = (int)f, b = Mathf.Min(a + 1, o.Frames - 1);
            hip = Vector3.Lerp(o.Hip[a], o.Hip[b], f - a);
            for (int i = 0; i < bones; i++) to[i] = Quaternion.SlerpUnclamped(o.Turn[a * bones + i], o.Turn[b * bones + i], f - a);
        }

        private static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        private static void Size(int b, float s) { if (bone[b].localScale.x != s) bone[b].localScale = Vector3.one * s; }

        private static void Pose(float dt)
        {
            int m = act >= 0 ? act : Gait(walking);
            if (act == Fall && Time.time - actAt > moves[Fall].Ends) m = cover == 1 ? CoverR : cover == 0 ? CoverL : Hold;      // he lies there and breathes hard
            if (m != playing)                            // the old move goes on while the new one takes over, as in the game
            {
                if (playing < 0) { before = -1; blendAt = -9f; blendFor = 0.01f; }
                else
                {
                    bool still = Time.time - blendAt < blendFor;      // it had not taken over yet: from how he stands right now
                    Array.Copy(now, was, bones); hipWas = hipNow;
                    before = still ? -1 : playing; oldTime = moveTime;
                    blendFor = m < Slam && playing >= Slam ? Out[playing] : Into[m];
                    blendAt = Time.time;
                }
                playing = m;
                moveTime = 0f; stepped = 0;
            }
            var o = moves[m];
            float last = moveTime, mix = Ease((Time.time - blendAt) / Mathf.Max(0.01f, blendFor));
            moveTime = act >= 0 && m < Hold ? Mathf.Min((Time.time - actAt) * Rate[m], o.Ends) : moveTime + dt * (walking ? Quick : 1f);
            if (o.Loop) { moveTime %= o.Ends; if (moveTime < last) stepped = 0; }
            if (mix < 1f && before >= 0)
            {
                oldTime += dt * Rate[before];
                oldTime = moves[before].Loop ? oldTime % moves[before].Ends : Mathf.Min(oldTime, moves[before].Ends);
                Sample(before, oldTime, was, out hipWas);
            }
            Sample(m, moveTime, now, out hipNow);
            if (mix < 1f) hipNow = Vector3.Lerp(hipWas, hipNow, mix);
            for (int i = 0; i < bones; i++)
            {
                if (mix < 1f) now[i] = Quaternion.Slerp(was[i], now[i], mix);
                bone[i].localRotation = now[i];
            }
            bone[key[Hips]].localPosition = hipNow;
            for (int i = 0; i < 4; i++)                  // what grows back: first the stump gets longer, then the hand or the foot comes out of it
            {
                bool back = (shownLimbs >> i & 1) != 0;
                Size(key[i < 2 ? LLeg + i : LFore + i - 2], back ? 0.04f + 0.96f * Ease(grow[i] * 1.15f) : 1f);
                Size(key[i < 2 ? LFoot + i : LHand + i - 2], back ? 0.35f + 0.65f * Ease(grow[i] * 1.6f - 0.6f) : 1f);
            }
            if (act < 0 && walking)                      // his feet: at these moments they come down
                for (int i = 0; i < 2; i++)
                    if ((stepped & 1 << i) == 0 && moveTime > (m == Walk ? i == 0 ? 0.5f : 1.43f : o.Ends * (i == 0 ? 0.26f : 0.74f)))
                    {
                        stepped |= 1 << i;
                        var p = bone[key[i == 0 ? LFoot : RFoot]].position; p.y = shown.y;
                        Sound(stepClip, "step", 1f, 0.75f);
                        if (Effect(hammer, "Collider_LeftFoot", p, 1f, 8f) == null) Dust(p, 4f, 4);
                    }
        }

        /// <summary>His head follows the one he is after, and his hands reach for whoever comes too close.</summary>
        private static void Looks(float dt)
        {
            Vector3 head = Vector3.zero;
            bool have = Fights && target >= 0 && !Lying && Place(target, out head);
            float far = have ? Vector3.Distance(head, shown) : 1e9f, k = Mathf.Min(1f, 4f * dt);
            bool free = act < 0;
            headWeight = Mathf.Lerp(headWeight, have && (free || act == Slam || act == Grab) ? 0.9f : 0f, Mathf.Min(1f, 2f * dt));
            var right = root.transform.right; var to = (head - shown).normalized;
            leftWeight = Mathf.Lerp(leftWeight, have && free && far < 12f && !Cut(2) && Vector3.Angle(-right, to) < 95f ? 1f : 0f, k);
            rightWeight = Mathf.Lerp(rightWeight, have && free && far < 12f && !Cut(3) && Vector3.Angle(right, to) < 95f ? 1f : 0f, k);
            if (!have) return;
            var h = bone[key[Head]];
            if (headWeight > 0.01f)
            {
                var ahead = h.forward; var want = Vector3.RotateTowards(ahead, (head - h.position).normalized, 1.1f, 0f);
                h.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(ahead, want), headWeight) * h.rotation;
            }
            if (leftWeight > 0.01f) Reach(LArm, LFore, LHand, head, leftWeight);
            if (rightWeight > 0.01f) Reach(RArm, RFore, RHand, head, rightWeight);
        }
        private static void Reach(int arm, int fore, int hand, Vector3 to, float weight)
        {
            Transform a = bone[key[arm]], f = bone[key[fore]], h = bone[key[hand]];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 2; j++)
                {
                    var t = j == 0 ? f : a;
                    t.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(h.position - t.position, to - t.position), weight * 0.6f) * t.rotation;
                }
        }

        private static GameObject Shape(string name, Mesh mesh, Material[] with, Vector3 at, Quaternion turn)
        {
            var o = new GameObject(name);
            o.transform.SetPositionAndRotation(at, turn);
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            o.AddComponent<MeshRenderer>().sharedMaterials = with;
            return o;
        }

        /// <summary>An arm or a leg comes off and falls next to him, or all of them are back.</summary>
        private static void Limbs()
        {
            if (shownLimbs == limbs) return;
            for (int i = 0; i < 4; i++)
            {
                bool gone = (limbs >> i & 1) != 0;
                if (gone == ((shownLimbs >> i & 1) != 0)) continue;
                var r = skins[i + 1];
                if (gone)
                {
                    var m = new Mesh();
                    r.BakeMesh(m);
                    var v = m.vertices;
                    var c = Vector3.zero;
                    foreach (var p in v) c += p;
                    c /= Mathf.Max(1, v.Length);
                    for (int k = 0; k < v.Length; k++) v[k] -= c;
                    m.vertices = v;
                    m.RecalculateBounds();
                    var at = r.transform.TransformPoint(c);
                    var side = at - shown; side.y = 0f;
                    var one = new Flying { Go = Shape("DoggoLeveling_ApeLimb", m, r.sharedMaterials, at, r.transform.rotation), At = at, Way = side.normalized * 5f + Vector3.up * 6f, Spin = UnityEngine.Random.insideUnitSphere * 90f, Born = Time.time, Ends = Time.time + 14f };
                    one.Ends = Time.time + 60f; one.Limb = i + 1;
                    flying.Add(one);
                    Blood(at, 10);
                }
                r.enabled = !gone;
                r.SetPropertyBlock(null);
                if (!gone)                               // the new one is there: the old one that lies around goes up in steam
                    foreach (var f in flying)
                        if (f.Go != null && f.Limb == i + 1 && !f.Held && f.Kind == 0)
                        {
                            for (int k = 0; k < 9; k++) Beasts.AddBit("bfluff", f.At + UnityEngine.Random.insideUnitSphere * 1.5f, new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(3f, 6f), UnityEngine.Random.Range(-1f, 1f)), 1.6f, UnityEngine.Random.Range(1f, 2f), 2f, false);
                            Sfx.Play("sizzle", f.At, 0.8f, 40f, 0.6f);
                            f.Ends = 0f;
                        }
                for (int k = 0; k < caps.Length; k++) if (caps[k].Limb == i && touch[k] != null) touch[k].SetActive(!gone);
            }
            shownLimbs = limbs;
        }

        private static float nextBlood;
        internal static void Blood(Vector3 at, int n)
        {
            var g = Time.time > nextBlood ? Effect(hammer, "StrikeBlood", at, 2.5f, 4f) : null;
            if (g != null)
            {
                nextBlood = Time.time + 0.1f;
                var a = g.GetComponentInChildren<AudioSource>(true);
                if (a != null) { a.gameObject.SetActive(true); a.Play(); }
                return;
            }
            for (int i = 0; i < n; i++) Beasts.AddBit("blood", at, UnityEngine.Random.insideUnitSphere * 7f + Vector3.up * 4f, 0.8f, UnityEngine.Random.Range(0.25f, 0.6f), 0.05f, true);
        }

        private static MaterialPropertyBlock raw;
        private static float toldGrow, nextPlough;
        /// <summary>Every frame: the stumps that grow, raw at first and with steam. They get their skin at the end.</summary>
        private static void Growing(float dt)
        {
            for (int i = 0; i < 4; i++)
            {
                float g = grow[i];
                if ((shownLimbs >> i & 1) == 0) { grewTo[i] = 0f; continue; }
                Vector3 a = bone[key[i < 2 ? LLeg + i : LFore + i - 2]].position, b = bone[key[i < 2 ? LFoot + i : LHand + i - 2]].position;
                if (g > 0f && grewTo[i] <= 0f)
                {
                    skins[i + 1].enabled = true;
                    Sfx.Play("sizzle", a, 1f, 45f, 0.55f);
                    if (Time.time > toldGrow || toldGrow > Time.time + 9f) { toldGrow = Time.time + 8f; Plugin.Show("The Beast Titan grows " + (i < 2 ? "a leg" : "an arm") + " back!"); }
                }
                grewTo[i] = g;
                if (g <= 0f) continue;
                if (raw == null) raw = new MaterialPropertyBlock();
                float c = Ease(g * 1.25f - 0.25f);
                raw.SetColor("_Color", new Color(0.85f + 0.15f * c, 0.16f + 0.84f * c, 0.12f + 0.88f * c, 1f));
                skins[i + 1].SetPropertyBlock(raw);
                if (UnityEngine.Random.value < 16f * dt) Beasts.AddBit("bfluff", Vector3.Lerp(a, b, UnityEngine.Random.value * 1.1f) + UnityEngine.Random.insideUnitSphere * 0.5f, new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(3f, 6f), UnityEngine.Random.Range(-1f, 1f)), 1.3f, UnityEngine.Random.Range(0.7f, 1.4f), 1.6f, false);
            }
        }

        private static Vector3 RockAt_(bool right) => bone[key[right ? RHand : LHand]].TransformPoint(new Vector3(0f, 1.5f, 0.75f));
        private static Vector3 Palm(bool right) => bone[key[right ? RHand : LHand]].TransformPoint(new Vector3(0f, 1.3f, 0f));
        private static void Splinters(Vector3 p, int n, float wide, float up, float least, float most) { for (int i = 0; i < n; i++) Beasts.AddBit("brock", p + Vector3.up * 0.5f, UnityEngine.Random.insideUnitSphere * wide + Vector3.up * up, 1.4f, UnityEngine.Random.Range(least, most), 0.05f, true); }

        private static bool rockIs;
        /// <summary>The ground he has torn up stays like that for a while.</summary>
        internal static void Torn(Vector3 p, float size)
        {
            Painted();
            if (!Read()) return;
            if (looks[4] == null || stones[TornUp] == null) return;
            var g = Shape("DoggoLeveling_ApeGround", stones[TornUp], new[] { looks[4] }, p, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            g.transform.localScale = Vector3.one * size;
            flying.Add(new Flying { Go = g, At = p, Born = Time.time, Ends = Time.time + 11f, Kind = 4, Lies = true });
        }

        private static void Rock()
        {
            float t = Time.time - actAt;
            bool right = act == Pick || act == Pitch, picks = act == Pick || act == PickL, pitches = act == Pitch || act == PitchL, busy = picks && t > RockAt || pitches && t < ThrowAt;
            Flying piece = null;
            foreach (var f in flying) if (f.Held) piece = f;
            if (piece == null && picks && t > RockAt && t < RockAt + 0.5f && carries > 1) piece = LimbLies(carries - 1);
            if (piece != null && piece.Go != null)
            {
                if (busy || pitches && t < ThrowAt + 0.4f)   // in his fist, along his hand
                {
                    piece.Held = true;
                    piece.Go.transform.SetPositionAndRotation(Vector3.Lerp(piece.At, RockAt_(right), pitches ? 1f : Ease((t - RockAt) / 0.3f)), bone[key[right ? RHand : LHand]].rotation * Quaternion.Euler(90f, 0f, 0f));
                }
                else { piece.Held = piece.Lies = false; piece.At = piece.Go.transform.position; piece.Way = Vector3.zero; }      // he was stopped: it falls down again
            }
            bool want = busy && piece == null, crushed = carries == 1 && (picks && t > CrushAt || pitches);
            if (rock != null && rockIs != crushed) { Away(rock); rock = null; }
            if (want && rock == null)
            {
                rockIs = crushed;
                rock = Shape("rock", stones[crushed ? Crushed : Boulder], new[] { looks[4] }, Vector3.zero, Quaternion.identity);
                rock.transform.SetParent(bone[key[right ? RHand : LHand]], false);
                rock.transform.localPosition = new Vector3(0f, 1.5f, 0.75f);
                rock.transform.localRotation = Quaternion.identity;
            }
            if (picks && carries == 1 && Cue(6, CrushAt))    // he crushes it in his fist
            {
                var p = RockAt_(right);
                Sfx.Play("break", p, 1f, 60f, 0.7f); Sfx.Play("crash", p, 0.8f, 60f, 1.2f);
                Splinters(p, 16, 8f, 3f, 0.12f, 0.4f); Dust(p, 2.5f, 5);
            }
            if (picks && Cue(4, RockAt))                     // he tears it out of the ground
            {
                var p = Palm(right); p.y = shown.y;
                Sfx.Play("slabrip", p, 1f, 50f, 0.8f);
                Torn(p, 0.6f);
                Dust(p, 7f, 7); Splinters(p, 8, 6f, 9f, 0.2f, 0.7f);
            }
            if (pitches && Cue(5, ThrowAt) && Games.Host && target >= 0 && Place(target, out var head))
            {
                var a = RockAt_(right); var w = (head + Vector3.down * 0.4f - a).normalized * (carries > 1 ? LimbSpeed : carries == 1 ? GravelSpeed : RockSpeed);
                Link.SendOwn("ape", 3, a, w, carries);
                Throws(a, w, carries);
            }
            if (!want && rock != null) { Away(rock); rock = null; }
        }

        private static void ThrownOne(Vector3 a, Vector3 w, float size, int kind, int which)
        {
            var g = Shape("DoggoLeveling_ApeRock", stones[which], new[] { looks[4] }, a, Quaternion.identity);
            g.transform.localScale = Vector3.one * size;
            flying.Add(new Flying { Go = g, At = a, Way = w, Spin = UnityEngine.Random.onUnitSphere * 400f, Born = Time.time, Ends = Time.time + 4f, Kind = kind });
        }
        /// <summary>The same on every screen. what: 0 a rock, 1 rubble that flies apart, 2 and more one of his limbs.</summary>
        private static void Throws(Vector3 a, Vector3 w, int what)
        {
            if (looks[4] == null || stones[0] == null) return;
            Vector3 way = w.normalized, side = Vector3.Cross(Vector3.up, way).normalized, up = Vector3.Cross(way, side);
            if (what > 1)
            {
                Flying f = null;
                foreach (var x in flying) if (x.Held) f = x;
                if (f == null) f = LimbLies(what - 1);
                if (f != null && f.Go != null)
                {
                    f.Held = f.Lies = false; f.Kind = 2; f.At = a; f.Way = w; f.Born = Time.time; f.Ends = Time.time + 5f; f.Turn = Quaternion.LookRotation(way);
                    Sfx.Play("launch", a, 1f, 60f, 0.55f);
                    return;
                }
                what = 0;                                    // I came later and don't have it: a rock
            }
            if (what == 1)
                for (int i = 0; i < Gravel; i++)
                {
                    float r = 0.15f * Mathf.Sqrt(i / (float)Gravel), g = i * 2.4f;
                    ThrownOne(a, (way + side * r * Mathf.Cos(g) + up * r * Mathf.Sin(g) * 0.7f).normalized * w.magnitude * (1f - 0.015f * i), 0.55f + 0.07f * (i * 7 % 6), 3, Shard + i % 4);
                }
            else ThrownOne(a, w, 1f, 1, Boulder);
            Sfx.Play("launch", a, 1f, 60f, what == 1 ? 0.95f : 0.7f);
        }

        private static readonly RaycastHit[] hits = new RaycastHit[24];
        private static void Fly(float dt, bool have, Vector3 me)
        {
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var f = flying[i];
                if (f.Go == null || Time.time > f.Ends) { if (f.Go != null && f.Limb > 0) { var mf = f.Go.GetComponent<MeshFilter>(); if (mf != null) Object.Destroy(mf.sharedMesh); } Away(f.Go); flying.RemoveAt(i); continue; }
                if (f.Held) continue;
                if (f.Lies) { f.Go.transform.position = f.At + Vector3.down * Mathf.Max(0f, 3f - (f.Ends - Time.time)); continue; }
                if (f.Kind == 0) f.Way.y -= 18f * dt;
                Vector3 to = f.At + f.Way * dt;
                if (f.Kind > 0)
                {
                    if (have)                            // is it me?
                    {
                        var line = to - f.At; var body = me + Vector3.down * 0.6f;
                        float k = Mathf.Clamp01(Vector3.Dot(body - f.At, line) / Mathf.Max(1e-6f, line.sqrMagnitude));
                        if (Vector3.Distance(f.At + line * k, body) < (f.Kind == 2 ? LimbWide : f.Kind == 3 ? GravelWide : RockWide)) GotMe();
                    }
                    float d = f.Way.magnitude * dt, best = 1e9f;
                    int n = Physics.RaycastNonAlloc(f.At, f.Way.normalized, hits, d, ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n; k++) { var c = hits[k].collider; if (c == null || Is(c) || c is CharacterController || c.attachedRigidbody != null || c.GetComponentInParent<NetworkAssign>() != null) continue; best = Mathf.Min(best, hits[k].distance); }
                    if (best < 1e8f)
                    {
                        to = f.At + f.Way.normalized * best;
                        if (f.Kind == 3) { if (i % 3 == 0) Dust(to, 2.5f, 3); Splinters(to, 2, 5f, 4f, 0.15f, 0.4f); if (i % 4 == 0) Sfx.Play("thud", to, 0.8f, 30f, 1.2f); Away(f.Go); flying.RemoveAt(i); continue; }
                        for (int k = 0; k < 9; k++) Beasts.AddBit("brock", to, UnityEngine.Random.insideUnitSphere * 9f + Vector3.up * 6f, 1.6f, UnityEngine.Random.Range(0.4f, 1.1f), 0.05f, true);
                        Dust(to, 6f, 6);
                        Sfx.Play(f.Kind == 2 ? "slam" : "crash", to, 1f, 45f, 0.9f);
                        if (f.Kind == 2)                 // his arm or leg bounces off and lies there
                        {
                            Blood(to, 8);
                            f.At = to - f.Way.normalized * 1.5f; f.Way = f.Way.normalized * -4f + Vector3.up * 7f; f.Kind = 0; f.Spin = UnityEngine.Random.insideUnitSphere * 60f; f.Ends = Time.time + 40f;
                            continue;
                        }
                        Away(f.Go); flying.RemoveAt(i);
                        continue;
                    }
                }
                else if (f.Way.y < 0f && to.y < Frost.Ground(to, shown.y) + 0.8f) { f.Lies = true; to.y = Frost.Ground(to, shown.y) + 0.8f; Sfx.Play("thud", to, 1f, 30f, 0.7f); Dust(to, 3f, 5); }
                f.At = to;
                f.Go.transform.position = to;
                if (f.Kind == 2) f.Go.transform.rotation = f.Turn * Quaternion.Euler(620f * (Time.time - f.Born), 0f, 0f);      // end over end
                else f.Go.transform.Rotate(f.Spin * dt, Space.World);
            }
        }

        // ---- me ----

        private static void GotMe()
        {
            var pm = PlayerManager.instance;
            if (pm == null || Gym.Inside || StaticVariables.killed || StaticVariables.grabbed || Time.time < safeUntil || !Here) return;
            safeUntil = Time.time + 8f;
            Say(UnityEngine.Random.Range(4, 8));
            Plugin.Show("The Beast Titan got you");
            Records.ByBoss();
            if (pm.loadCurrentScene != null) pm.loadCurrentScene.ResetPlayer();
        }

        private static void Catches(Vector3 me)
        {
            float t = Time.time - actAt;
            bool can = Fights && !Lying && act != GetUp && act != Eyes;
            if (can)
                for (int i = 0; i < 2; i++)
                {
                    if (Cut(2 + i)) continue;
                    var h = bone[key[i == 0 ? LHand : RHand]];
                    var c = h.TransformPoint(new Vector3(0f, 1.3f, 0f));
                    var near = me + Vector3.down * Mathf.Clamp(me.y - c.y, 0f, 1.4f);
                    bool grabs = act == (i == 0 ? GrabL : Grab) && t > GrabFrom && t < GrabTo;
                    if (act == (i == 0 ? SweepL : Sweep) && t > SweepFrom && t < SweepTo)      // his whole arm, from the elbow to the claws
                    {
                        Vector3 e = bone[key[i == 0 ? LFore : RFore]].position, l = c - e, b = me + Vector3.down * 0.6f;
                        if (Vector3.Distance(b, e + l * Mathf.Clamp01(Vector3.Dot(b - e, l) / Mathf.Max(1e-5f, l.sqrMagnitude))) < 3f) { GotMe(); return; }
                    }
                    if (Vector3.Distance(c, near) < HandWide || grabs && Vector3.Distance(c, near) < 3.8f || act == Slam && t > SlamAt && t < SlamAt + 0.25f && Vector3.Distance(c, near) < SlamHand) { GotMe(); return; }
                }
            if (act == Slam && t > SlamAt && t < SlamAt + 0.25f || phase == Coming && Time.time - phaseAt < 4f)      // under him: the slam, and the lightning he comes with
                if (Vector3.Distance(me, shown) < SlamWide) GotMe();
        }

        /// <summary>What of him is closest to this line. 0 = it touches.</summary>
        private static Cap Closest(Vector3 a, Vector3 b, out float off, out Vector3 at)
        {
            Cap found = null;
            off = 1e9f;
            at = a;
            if (bone == null) return null;
            foreach (var c in caps)
            {
                if (c.Limb >= 0 && c.Limb < 4 && Cut(c.Limb)) continue;
                Vector3 p = bone[c.Bone].TransformPoint(c.A), q = bone[c.Bone].TransformPoint(c.B);
                for (int i = 0; i <= 4; i++)
                {
                    var s = Vector3.Lerp(a, b, i * 0.25f);
                    var l = q - p;
                    var on = p + l * Mathf.Clamp01(Vector3.Dot(s - p, l) / Mathf.Max(1e-6f, l.sqrMagnitude));
                    float d = Vector3.Distance(s, on) - c.R - (c.Limb >= 0 ? 0.25f : 0f);      // where two parts meet, it is the one that can come off
                    if (d < off) { off = d; found = c; at = on + (s - on).normalized * c.R; }
                }
            }
            if (found == null) return null;
            if (Lying && act == Fall && Time.time - actAt > 1.5f)      // his nape, or the hand on it
            {
                var n = Nape;
                for (int i = 0; i <= 4; i++) if (Vector3.Distance(Vector3.Lerp(a, b, i * 0.25f), n) < 2f) { off = 0f; at = n; return new Cap { Bone = found.Bone, Limb = cover >= 0 ? 2 + cover : 5 }; }
            }
            // his eyes are in his head: a cut across his face is one of them
            if (off < 0.9f)
            {
                var h = bone[key[Head]];
                var e = h.TransformPoint(new Vector3(0f, 1.1f, 1.3f));
                for (int i = 0; i <= 4; i++) if (Vector3.Distance(Vector3.Lerp(a, b, i * 0.25f), e) < 0.8f) { off = 0f; at = e; return new Cap { Bone = found.Bone, Limb = 4 }; }
            }
            return found;
        }

        private static float onlyNape;
        private static void Hurt(int limb, float amount, Vector3 at, bool blade = false)
        {
            Blood(at, 5);
            if (Lying && limb == 5) { Plugin.Show($"His nape! {amount:0}"); Blood(at, 12); Arms.Buzz(true, 1f, 0.2f); Arms.Buzz(false, 1f, 0.2f); }
            else if (Lying && !(cover >= 0 && limb == 2 + cover)) { if (Time.time > onlyNape) { onlyNape = Time.time + 2.5f; Plugin.Show(cover >= 0 ? "Only his nape counts now: cut the hand off it!" : "Only his nape counts now!"); } }
            else if (!blade) Plugin.Show($"{(limb == 4 ? "In his eyes! " : "")}{amount:0}"); else if (limb == 4) Plugin.Show("In his eyes!");
            if (Games.Host) Damage(limb, amount, at); else Link.SendOwn("ape", 1, limb, amount, at);
        }

        private static void Blades(PlayerManager pm)
        {
            for (int h = 0; h < 2 && Hurts; h++)
            {
                if (!Cuts.Edge(pm, h, out var edge)) continue;
                var hit = Closest(edge[0], edge[4], out float off, out var at);
                if (hit == null || off > 0.35f || !Cuts.In(Cuts.Who.Ape, h)) continue;
                int force = Cuts.Force(h);
                Cuts.Done(pm, h, force, hit.Limb >= 4 ? Cuts.Weak : Cuts.Armour);
                Hurt(hit.Limb, force, at, true);
            }
        }

        /// <summary>My boomerang or thunder spear came by here.</summary>
        internal static void Thrown(Vector3 p, float reach, int amount)
        {
            if (!Hurts || Time.time < nextThrown) return;
            var hit = Closest(p, p, out float off, out var at);
            if (hit == null || off > reach) return;
            nextThrown = Time.time + 0.4f;
            Hurt(hit.Limb, amount, at);
        }

        internal static bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found)
        {
            found = Vector3.zero;
            if (!Hurts || bone == null) return false;
            float least = 0.8f;
            if (Lying) { found = Nape; return (found - start).magnitude < far && Vector3.Dot((found - start).normalized, dir) > least; }
            foreach (int k in new[] { Head, Chest, LFore, RFore, 10, 11 })
            {
                if (k == LFore && Cut(2) || k == RFore && Cut(3) || k == 10 && Cut(0) || k == 11 && Cut(1)) continue;
                Vector3 p = bone[key[k]].TransformPoint(new Vector3(0f, k == LFore || k == RFore ? 3.5f : k >= 10 && k != Chest ? 1f : 0f, 0f)), w = p - start;      // the middle of the part that can come off
                if (w.magnitude > far || Vector3.Dot(w.normalized, dir) < least) continue;
                least = Vector3.Dot(w.normalized, dir);
                found = p;
            }
            return found != Vector3.zero;
        }

        // ---- the brown and the golden flare ----
        // The game's gun has five colours in a server: red, green, black, purple, white. Brown is the sixth, for him, like the game's own brown flare of single player in 0.5.0h.
        // Gold is the seventh, for the Attack Titan. For players without the mod both are white ones: that is what the game knows.

        private const int Green = 1, White = 4, Brown = 5, Gold = 6;
        private static readonly Color BrownColour = new Color(0.36f, 0.19f, 0.07f), GoldColour = new Color(1f, 0.72f, 0.08f);
        private static readonly System.Reflection.FieldInfo fColour = Safe.Field(typeof(NetworkFlareGun), "currentColour"), fRing = Safe.Field(typeof(NetworkFlareGun), "flareGunRing");
        private static NetworkFlareGun gun;
        private static float nextGun, comesAt, nextLook;
        private static int colourWas, comes;

        private static void FlareTick()
        {
            float t = Time.time;
            if (gun == null)
            {
                if (t < nextGun) return;
                nextGun = t + 1f;
                foreach (var g in Resources.FindObjectsOfTypeAll<NetworkFlareGun>())
                    if (g != null && g.gameObject.scene.IsValid() && g.photonView != null && g.photonView.IsMine) { gun = g; break; }
                if (gun == null) return;
            }
            var all = gun.flareColours;
            if (all != null && all.Length > White && all.Length <= Gold) { var more = new GameObject[Gold + 1]; for (int i = 0; i <= Gold; i++) more[i] = all[Mathf.Min(i, White)]; gun.flareColours = more; }
            int colour = Safe.Get<int>(gun, fColour);
            if (colour != colourWas)
            {
                colourWas = colour;
                if (colour == Brown || colour == Gold) { var ring = Safe.Get<Material>(gun, fRing); if (ring != null) ring.color = colour == Gold ? GoldColour : BrownColour; Plugin.Show(colour == Gold ? "Golden flare: the Attack Titan" : "Brown flare: the Beast Titan"); }
            }
            if (comesAt > 0f && t > comesAt) { comesAt = 0f; if (Games.Host && !Frost.Here) Frost.Summon(comes); }
        }

        internal static void Init(Harmony h) =>
            Safe.Patch(h, AccessTools.Method(typeof(PhotonNetwork), "Instantiate", new[] { typeof(string), typeof(Vector3), typeof(Quaternion), typeof(byte), typeof(object[]) }), postfix: Safe.Hook(typeof(Ape), nameof(Made)));

        /// <summary>A flare of mine has just left the gun, however it was fired: other mods load the gun again at once, so the gun itself does not tell.</summary>
        private static void Made(string __0, object[] __4, GameObject __result)
        {
            try
            {
                if (gun == null || __result == null || __0 == null || !__0.Contains("Flare") || __4 != null && __4.Length > 0 || Rebels.Here) return;
                bool gold = colourWas == Gold;
                if ((colourWas == Brown || gold) && __0.StartsWith("WhiteFlare", StringComparison.Ordinal))
                {
                    Safe.Log?.LogInfo(gold ? "a golden flare" : "a brown flare");
                    Link.SendOwn("ape", 5, gold ? 2 : 1);
                    Trails(__result, gold);
                    if (!Games.Host) Plugin.Show(gold ? "Only the host's golden flare calls the Attack Titan" : "Only the host's brown flare calls the Beast Titan");
                    else if (!Frost.Here) { comes = gold ? Frost.AttackTitan : Frost.BeastTitan; if (comesAt <= 0f) comesAt = Time.time + 3f; }
                    else if (!(gold ? Eren.Here : Here)) Plugin.Show("There is a boss here already");
                }
                else if (colourWas == Green && Games.Host && (Here || Eren.Here) && __0.StartsWith("GreenFlare", StringComparison.Ordinal)) Frost.Dismiss();
            }
            catch (Exception e) { Safe.WarnOnce("apeflare", "brown flare: " + e); }
        }
        private static readonly Texture2D[] puffs = new Texture2D[2];
        /// <summary>The flare keeps the game's own smoke, only brown, like the brown flare of single player in 0.5.0h. Its shader takes no colour, so the soft puff itself is brown.</summary>
        private static void Trails(GameObject flare, bool gold)
        {
            var puff = puffs[gold ? 1 : 0];
            if (puff == null)
            {
                const int n = 64;
                puff = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
                var c = new Color[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float r = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31f, a = r < 1f ? (1f - r) * (1f - r) : 0f;
                    c[y * n + x] = gold ? new Color(a, 0.7f * a, 0.06f * a, a) : new Color(0.5f * a, 0.25f * a, 0f, a);
                }
                puff.SetPixels(c);
                puff.Apply(true, true);
                puffs[gold ? 1 : 0] = puff;
            }
            foreach (var p in flare.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                p.material.mainTexture = puff;
                p.gameObject.name = "BrownFlareParticles";
            }
        }

        // Brown flares of the others: here each one is a white flare that has just come, or comes in a moment. It is the newest white one of whoever fired it.
        private sealed class Awaited { internal int Actor; internal bool Gold; internal float Until; }
        private static readonly List<Awaited> awaited = new List<Awaited>();

        private static void Expect(int actor, bool gold) { if (awaited.Count < 16) awaited.Add(new Awaited { Actor = actor, Gold = gold, Until = Time.time + 3f }); }

        private static void Smoke()
        {
            if (awaited.Count == 0 || Time.time < nextLook) return;
            nextLook = Time.time + 0.1f;
            var views = Object.FindObjectsOfType<PhotonView>();
            for (int i = awaited.Count - 1; i >= 0; i--)
            {
                PhotonView best = null;
                foreach (var v in views)
                    if (v.OwnerActorNr == awaited[i].Actor && v.name.StartsWith("WhiteFlare", StringComparison.Ordinal) && (best == null || v.ViewID > best.ViewID) && v.transform.Find("BrownFlareParticles") == null) best = v;
                if (best != null) Trails(best.gameObject, awaited[i].Gold);
                if (best != null || Time.time > awaited[i].Until) awaited.RemoveAt(i);
            }
        }

        // ---- every frame ----

        internal static void Tick()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (PhotonNetwork.InRoom) { FlareTick(); Smoke(); }
            if (phase == Off && dt > 0f && flying.Count > 0) Fly(dt, false, Vector3.zero);      // the torn up ground of the Attack Titan
            if (phase == Off || dt <= 0f) return;
            if (!PhotonNetwork.InRoom) { Remove(); return; }
            if (Games.Host && Here) Lead(dt); else if (Here && Time.time - heard > 12f) { Remove(); return; }
            if (phase == Over && Time.time - phaseAt > 10f) { Remove(); return; }
            if (!Build()) return;
            if (better != BossLooks.On && (better || BossLooks.BeastReady())) { better = !better; for (int i = 0; i < 5; i++) Dress(i, better); }
            var pm = PlayerManager.instance;
            bool have = pm != null && pm.centerEyeAnchor != null;
            Vector3 me = have ? pm.centerEyeAnchor.transform.position : Vector3.zero;
            float k = 1f - Mathf.Exp(-10f * dt);
            if (Vector3.Distance(shown, pos) > 60f) shown = pos;
            shown = Vector3.Lerp(shown, pos, k);
            syaw = Mathf.LerpAngle(syaw, yaw, k);
            root.transform.SetPositionAndRotation(shown, Quaternion.Euler(0f, syaw, 0f));
            Limbs();
            Pose(dt);
            Growing(dt);
            Looks(dt);
            Rock();
            if (phase == Coming && (cues & 1) == 0)      // he comes with lightning around him, like in the game
            {
                cues |= 1;
                mouthpiece.minDistance = 100f;
                Sound(thunder, "rumble", 1f, 0.7f);
                Sound(bolts, "blast", 1f, 0.6f);
                if (Effect(hammer, "Lightning", shown + Vector3.up * 0.03f, 4f, 8f) == null) Beasts.AddBit("bolt", shown, Vector3.zero, 0.4f, 3.5f, 0.1f, false);
            }
            if (phase != Coming && mouthpiece.minDistance > 50f) mouthpiece.minDistance = 10f;
            if (act == Slam && Cue(1, SlamAt))
            {
                var p = Cut(2) ? Palm(true) : Cut(3) ? Palm(false) : (Palm(true) + Palm(false)) / 2f; p.y = shown.y;
                Sound(fall, "slam", 1f, 0.8f); BigDust(p); Torn(p, 1f); Splinters(p, 14, 9f, 11f, 0.3f, 0.9f);
            }
            if (act == Sweep || act == SweepL)           // his claws plough through the ground
            {
                float when = Time.time - actAt;
                if (Cue(1, SweepFrom - 0.1f)) { Sfx.Play("throw", shown, 1f, 60f, 0.45f); nextPlough = 0f; }
                if (when > SweepFrom && when < SweepTo && when > nextPlough)
                {
                    nextPlough = when + 0.05f;
                    var p = Palm(act == Sweep);
                    if (p.y < shown.y + 5f) { p.y = shown.y; Dust(p, 3.5f, 2); Splinters(p, 1, 6f, 7f, 0.2f, 0.6f); }
                }
            }
            if ((act == Grab || act == GrabL) && Cue(1, 0.75f)) Sfx.Play("throw", bone[key[Chest]].position, 1f, 60f, 0.55f);
            if (act == Fall && Cue(2, FallsAt)) { Sound(fall, "slam", 1f, 0.6f); BigDust(shown); }
            if (phase == Over && UnityEngine.Random.value < 8f * dt) Beasts.AddBit("bfluff", bone[key[Chest]].position + UnityEngine.Random.insideUnitSphere * 6f, Vector3.up * 5f, 2f, 2f, 4f, false);
            float open = 0f;
            if (talkNow >= 0)
            {
                int i = (int)((Time.time - talkAt) * 20f);
                if (i < talk[talkNow].Length) { open = talk[talkNow][i] / 2.55f; Sfx.Follow(voice, Voices[talkNow], bone[key[Head]].position); } else talkNow = -1;
            }
            mouth = Mathf.Lerp(mouth, open, Mathf.Min(1f, dt * 25f));
            skins[0].SetBlendShapeWeight(0, mouth);
            Fly(dt, have, me);
            if (!Here) return;
            if (have && !Gym.Inside) { Catches(me); if (root == null) return; Blades(pm); }
        }
    }
}
