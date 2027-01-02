// The Attack Titan: the model out of the menu of Attack on Quest 0.3.1, with the moves the game's own titans had in that version. They were made by the makers of Attack on
// Quest and are used here with their permission ("Mini, Attack on Quest", 29 December 2026) and with credit to them. They are not ours.
// All of it is inside the mod (art/eren.pak, art/eren_*.jpg and two sounds in art/sounds.pak, made by tools/attack.py of the Quest version), so the version of the game does not matter.
// A boxer: he walks or runs up to you and hits with fists and feet. Three fights in one, as the maker of the mod wrote them down (31 December):
// 1. A few cuts in his legs, and he falls. 2. He gets up with crystal on his legs and his nape. Three hits of 1,100 or more break the crystal of a leg, then that leg takes
// 5 to 10 cuts, quickly, or it grows back. Then the other leg, he falls, and one hit of 1,100 or more breaks the crystal on his nape. A weaker one does not: he stands up
// again, and his legs heal slowly. Until they are hard you can cut a leg 3 times, then he falls again, or hit his nape while he stands. 3. The nape breaks: the blast
// throws everybody away, he goes berserk: glowing lines run over his skin, he is twice as fast, has five more moves and strings his blows together. 5,000 damage to his legs,
// and 1,500 more for each other player in the server, brings him down, and then his glowing back can be cut. He never goes down by himself.
// Whoever leaves him alone for a minute makes him slow: he walks at half the speed and hits slower, until somebody has hit him again.
// The same numbers and messages as eren.c of the Quest version: change them only in both. The host moves him and counts. Every player's own game says whether he got
// that player, and what that player's blades hit.
using System;
using System.Collections.Generic;
using System.IO;
using AoQShared;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Eren
    {
        internal const string Name = "Attack Titan", Stat = "eren", Credit = "Attack Titan: model, textures, animations and sounds by the makers of Attack on Quest, used with their permission.";
        internal const int Rest = 0, Guard = 1, Walk = 2, Run = 3, Limp = 4, Hook = 5, Heel = 6, Spin = 7, Jump = 8, Stomp = 9, Sweep = 10, Roar = 11, Downed = 12, Killed = 13,
            Combo = 14, Upper = 15, Charge = 16, Hammer = 17, Overheat = 18, Rapid = 19, Back = 20, SideL = 21, SideR = 22, Pound = 23, Leap = 24, Bite = 25, Backfist = 26, Hurl = 27;
        private const int Off = 0, Coming = 1, One = 2, Hardens = 3, Firm = 4, Angry = 5, Two = 6, Over = 7;
        private const int Crystal = 0, Bare = 1, Lame = 2, Heals = 3;       // how a leg is in the second part
        private const int VRoar = 0, VHurt = 1, VKill = 2, VBreak = 3;
        private const int Runs = 2;                       // what else the host says about how he goes

        // ---- the numbers, the same as in eren.c ----
        private const float NormalHealth = 5000f /* normal: what his bare nape can take */, FireHealth = 12000f /* hard: the last part: what his back can take */, Strong = 1100f /* a weaker hit does nothing to crystal */, NapeBreaks = 1100f, Quickly = 25f /* seconds for the cuts, then the crystal is back */, Hold = 6.8f /* so much longer he lies in the second part */;
        private const int Cracks = 3, Again = 3 /* cuts in a leg that heals, and he falls again */;
        private const float BlastWide = 70f, BlastFar = 55f;          // when his nape breaks: so close it throws you, and so far
        private const float NapeFrom = 2.3f, NapeTo = 9f, BackFrom = 1f, BackTo = 7.2f, GetsUp = 8.6f;
        private const float HeatMost = 1f, LegsTake = 5000f /* berserk: this much damage to his legs brings him down */, LegsMore = 1500f /* and this for each other player */, Bored = 60f /* nobody hurt him for so long: he gets slow */, Cooldown = 2.6f, RestFrom = 2f, RestTo = 3f /* so long after a blow */, RestCombo = 6f /* and after a combo */, Fast = 1.35f /* and every blow is that much faster */, SeesFar = 120f, Forgets = 250f, NearStop = 9f;
        private const float ShockAt = 1f, ShockWide = 9f, HammerAt = 1.12f, HammerWide = 5.5f, WaveWide = 17f, WaveFire = 28f, Ignites = 1.05f, BlowWide = 0.9f;
        private static readonly Vector3 backAt = new Vector3(0.1f, 0.26f, -2f);      // between his shoulder blades
        private static readonly float[] Lasts = { 0f, 0f, 0f, 0f, 0f, 1.75f, 1.9f, 1.7f, 3f, 2.2f, 3.6f, 4f, 11.4f, 1e9f, 2.25f, 1.75f, 2.2f, 2.6f, 8.4f, 3.7f, 0.95f, 0.95f, 0.95f, 3.2f, 2.35f, 1.85f, 1.95f, 2.75f };
        private static readonly float[] Into = { 0.45f, 0.35f, 0.4f, 0.35f, 0.5f, 0.18f, 0.18f, 0.18f, 0.2f, 0.22f, 0.18f, 0.35f, 0.2f, 0.3f, 0.15f, 0.18f, 0.2f, 0.22f, 0.2f, 0.15f, 0.12f, 0.12f, 0.12f, 0.16f, 0.16f, 0.14f, 0.14f, 0.18f };
        private static readonly float[] Speed = { 0f, 0f, 9.85f, 28f, 8.5f };
        private static float Rate(int m) => m == Run ? 0.757f : 1f;
        private struct Blow { internal int Move, A, B; internal float From, To; internal Blow(int m, int a, int b, float f, float t) { Move = m; A = a; B = b; From = f; To = t; } }
        // what of him hits you in each blow (numbers of the touch shapes), from when to when
        private static readonly Blow[] Blows =
        {
            new Blow(Hook, 10, 11, 0.55f, 1f), new Blow(Combo, 7, 8, 0.26f, 0.46f), new Blow(Combo, 10, 11, 0.74f, 1f), new Blow(Combo, 7, 8, 1.22f, 1.52f), new Blow(Upper, 10, 11, 0.54f, 0.92f),
            new Blow(Charge, 9, 13, 0.55f, 1.45f), new Blow(Charge, 12, 4, 0.55f, 1.45f), new Blow(Hammer, 8, 11, 0.98f, 1.25f), new Blow(Rapid, 7, 8, 0.32f, 0.5f), new Blow(Rapid, 10, 11, 0.62f, 0.78f), new Blow(Rapid, 7, 8, 0.9f, 1.06f),
            new Blow(Rapid, 10, 11, 1.18f, 1.34f), new Blow(Rapid, 7, 8, 1.46f, 1.62f), new Blow(Rapid, 10, 11, 2.3f, 2.78f),
            new Blow(Heel, 3, 4, 0.75f, 1.25f), new Blow(Spin, 3, 4, 0.5f, 1.1f), new Blow(Jump, 3, 4, 1.45f, 2.05f), new Blow(Jump, 0, 1, 1.45f, 2.05f),
            new Blow(Stomp, 3, 4, 0.8f, 1.1f), new Blow(Sweep, 0, 1, 0.35f, 1.85f),
            new Blow(Pound, 10, 11, 0.5f, 0.72f), new Blow(Pound, 7, 8, 0.84f, 1.02f), new Blow(Pound, 10, 11, 1.14f, 1.32f), new Blow(Pound, 7, 8, 1.42f, 1.58f), new Blow(Pound, 10, 11, 1.68f, 1.84f), new Blow(Pound, 8, 11, 2.28f, 2.5f),
            new Blow(Leap, 10, 11, 1f, 1.32f), new Blow(Leap, 3, 13, 0.9f, 1.25f), new Blow(Bite, 12, 12, 0.42f, 0.76f), new Blow(Bite, 8, 11, 0.42f, 0.66f), new Blow(Backfist, 10, 11, 0.4f, 0.88f), new Blow(Backfist, 7, 8, 1.1f, 1.38f)
        };
        // where a fist goes into the ground: the move, 0 left 1 right 2 both, when, so close it gets you, and so far the wave throws you
        private struct Hit_ { internal int Move, With; internal float When, Kill, Wide; internal Hit_(int m, int w, float t, float k, float d) { Move = m; With = w; When = t; Kill = k; Wide = d; } }
        private static readonly Hit_[] Slams =
        {
            new Hit_(Pound, 1, 0.62f, 4.5f, 13f), new Hit_(Pound, 0, 0.94f, 4.5f, 13f), new Hit_(Pound, 1, 1.24f, 4.5f, 13f), new Hit_(Pound, 0, 1.52f, 4.5f, 13f), new Hit_(Pound, 1, 1.78f, 4.5f, 14f), new Hit_(Pound, 2, 2.42f, 7.5f, 28f), new Hit_(Leap, 1, 1.26f, 7.5f, 30f)
        };
        private const float ThrowAt = 1.78f, LiftAt = 0.78f, RockWide = 5.5f;
        private static readonly Kit.Voice says = new Kit.Voice("erenroar|erenhurt1,erenhurt2,erenhurt3|erenkill1,erenkill2|erenbreak", new[] { 1f, 0.8f, 0.9f, 1f }, new[] { 1f, 1f, 1f, 1f });

        // ---- what is in the pack ----
        private sealed class Move { internal int Frames; internal float Ends; internal bool Loop; internal Vector3[] Hip; internal Vector2[] Goes; internal Quaternion[] Turn; }
        private sealed class Cap { internal int Bone, Limb; internal Vector3 A, B; internal float R; }
        private const int Parts = 3;                                 // his body, his face, his hair
        private const int Hips = 0, Head = 1, LFore = 4, RFore = 5, LHand = 6, RHand = 7, LUpLeg = 8, RUpLeg = 9, LLeg = 10, RLeg = 11, LFoot = 12, RFoot = 13, Chest = 14, Neck = 15;
        private static int bones; private static int[] parent, key; private static Vector3[] restAt; private static Quaternion[] restTurn;
        private static Cap[] caps; private static Vector3 napeAt; private static Move[] moves; private static float fps; private static Mesh mesh;
        private static bool read, broken;

        private static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static bool Read()
        {
            if (read || broken) return read;
            broken = true;
            var b = Forest.Bytes("eren.pak");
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
                napeAt = V3(r);
                moves = new Move[r.ReadInt32()];
                fps = r.ReadInt32();
                for (int m = 0; m < moves.Length; m++)
                {
                    var o = moves[m] = new Move { Frames = r.ReadInt32(), Ends = r.ReadSingle(), Loop = r.ReadInt32() != 0 };
                    o.Hip = new Vector3[o.Frames]; o.Goes = new Vector2[o.Frames]; o.Turn = new Quaternion[o.Frames * bones];
                    for (int f = 0; f < o.Frames; f++)
                    {
                        o.Hip[f] = V3(r);
                        o.Goes[f] = new Vector2(r.ReadSingle(), r.ReadSingle());                  // how far this move has carried him by now
                        for (int i = 0; i < bones; i++) o.Turn[f * bones + i] = new Quaternion(r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f);
                    }
                }
                int n = r.ReadInt32();
                var v = new Vector3[n]; var no = new Vector3[n]; var u = new Vector2[n]; var ta = new Vector4[n]; var w = new BoneWeight[n];
                for (int i = 0; i < n; i++)
                {
                    v[i] = V3(r); no[i] = V3(r); u[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); ta[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    var x = new BoneWeight { boneIndex0 = r.ReadByte(), boneIndex1 = r.ReadByte(), boneIndex2 = r.ReadByte(), boneIndex3 = r.ReadByte() };
                    x.weight0 = r.ReadByte() / 255f; x.weight1 = r.ReadByte() / 255f; x.weight2 = r.ReadByte() / 255f; x.weight3 = r.ReadByte() / 255f; BossWeights.Sort(ref x);
                    w[i] = x;
                }
                var bind = new Matrix4x4[bones];
                for (int i = 0; i < bones; i++) { var m = Matrix4x4.identity; for (int a = 0; a < 3; a++) for (int c = 0; c < 4; c++) m[a, c] = r.ReadSingle(); bind[i] = m; }
                mesh = new Mesh { name = "DoggoLeveling_AttackTitan", hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = no, uv = u, tangents = ta, boneWeights = w, bindposes = bind, subMeshCount = Parts };
                for (int k = 0; k < Parts; k++) { var t = new int[r.ReadInt32()]; for (int i = 0; i < t.Length; i++) t[i] = r.ReadUInt16(); if (t.Length % 2 == 1) r.ReadUInt16(); mesh.SetTriangles(t, k); }
            }
            return read = true;
        }

        private static readonly Material[] looks = new Material[Parts + 2];
        private static readonly string[] Pictures = { "eren_body.jpg", "eren_face.jpg", "eren_hair.jpg", "eren_body_fire.jpg", "eren_face_fire.jpg" }, Bumps = { "eren_body_n.jpg", "eren_face_n.jpg", null, "eren_body_n.jpg", "eren_face_n.jpg" };
        /// <summary>The same materials as the original: the game's lit shader with his picture and its bumps, so the light of the map falls on him like on the other titans.</summary>
        private static bool Painted()
        {
            for (int i = 0; i < Parts + 2; i++)                      // the last two: his skin while he burns
            {
                if (looks[i] != null) continue;
                var t = Forest.Picture(Pictures[i]);
                if (t == null) return false;
                var sh = Shader.Find("Standard");
                var like = sh == null ? Gym.Paint("FFFFFF") : null;
                if (sh == null && like == null) return false;
                var m = sh != null ? new Material(sh) : new Material(like);
                m.name = "DoggoLeveling_" + Pictures[i];
                m.hideFlags = HideFlags.HideAndDontSave;
                foreach (var p in new[] { "_MainTex", "_BaseMap" }) if (m.HasProperty(p)) { m.SetTexture(p, t); m.SetTextureOffset(p, Vector2.zero); m.SetTextureScale(p, Vector2.one); }
                foreach (var p in new[] { "_Color", "_BaseColor" }) if (m.HasProperty(p)) m.SetColor(p, Color.white);
                if (sh != null)
                {
                    var b = Bumps[i] != null ? Forest.Picture(Bumps[i]) : null;
                    if (b != null && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", b); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
                    m.SetFloat("_Glossiness", i == 2 ? 0.15f : i > 2 ? 0.3f : 0.42f); m.SetFloat("_Metallic", 0f);
                    var g = i > 2 ? Forest.Picture(i == 3 ? "eren_body_glow.jpg" : "eren_face_glow.jpg") : null;      // the fire in his skin shines by itself
                    if (g != null && m.HasProperty("_EmissionMap")) { m.SetTexture("_EmissionMap", g); m.SetColor("_EmissionColor", Color.white); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
                }
                looks[i] = m;
            }
            return true;
        }

        // ---- how it stands ----
        private static int phase, act = -1, flags, target = -1, cues;
        private static float phaseAt, actAt, health, most, part01, yaw, heard, nextSend, nextFull, quiet, nextAttack, nextTarget, nextWay, lastHurt, nextGrunt, nextRage;
        private static Vector3 pos, home, way;                       // what the host says
        private static bool walking, hunting, leads, soon;
        private static float heat, nextDodge, angryUntil, nape;
        private static int cuts, need = 5;                           // the cuts in his legs, and how many it takes now
        private struct Leg { internal int Is, Count; internal float At; }
        private static readonly Leg[] legs = new Leg[2];
        private static int lastBlow = -1, chain = -1, angryAt; private static bool roared;      // angryAt: whom he is after because that one hurt him
        private static float burn, nextFlame, shoveAgain, toldOnly; private static bool burning; private static int flameTurn;
        private static Vector3 shoved; private static SkinnedMeshRenderer skin;
        // what I see
        private static GameObject root; private static Transform[] bone; private static AudioSource mouthpiece, voice;
        private static Vector3 shown, hipWas, hipNow; private static float syaw, moveTime, blendAt, blendFor, oldTime, safeUntil, nextThrown, nextSteam;
        private static int playing = -1, before = -1, stepped;
        private static Quaternion[] was, now;

        internal static bool Here => phase > Off && phase < Over;
        internal static Vector3 At => shown;
        internal static bool Is(Collider c) => root != null && c != null && c.transform.IsChildOf(root.transform);
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        private static bool Fights => phase == One || phase == Firm || phase == Two;
        /// <summary>A leg of his is cut open: he does not limp, it makes him angry.</summary>
        private static bool Wild => phase == Firm && (legs[0].Is >= Lame || legs[1].Is >= Lame);
        /// <summary>His nape was not broken. He stands again and his legs heal: now both his legs and his nape can be hurt.</summary>
        private static bool Mends => phase == Firm && (legs[0].Is == Heals || legs[1].Is == Heals);
        /// <summary>The hard one goes berserk when the crystal on his nape breaks. The normal one does not: his nape is bare then and can be cut.</summary>
        private static bool Hard => Frost.HardOf(Frost.AttackTitan);
        private static bool Bare_ => !Hard && phase == Firm && nape >= NapeBreaks;
        private static float HealsFor => Hard ? 22f : 32f;
        private static float Healed(int k) => Mathf.Clamp01((Time.time - legs[k].At) / HealsFor);
        private static bool IsDown => act == Downed || act == Overheat;
        /// <summary>Berserk his blows are faster. What he says and how he lies there are not.</summary>
        private static float TempoOf(int m) => (phase == Two && m >= Hook && m != Roar && m != Downed && m != Killed && m != Overheat ? Fast : 1f) * (slug && m >= Hook && m != Roar && m != Downed && m != Killed && m != Overheat ? 0.65f : 1f);
        private static bool slug; private static float tiredUntil;
        private static bool Tired => Time.time < tiredUntil;
        /// <summary>So many seconds until he gets slow, if nobody hurts him.</summary>
        private static float Awake => Bored - (Time.time - Mathf.Max(lastHurt, phaseAt));
        private static float LegsNeed => LegsTake + LegsMore * (PhotonNetwork.InRoom ? Mathf.Max(0, PhotonNetwork.CurrentRoom.PlayerCount - 1) : 0);
        private static float ActTime => (Time.time - actAt) * TempoOf(act);
        private static bool NapeOpen => Mends || phase == Firm && act == Downed && ActTime > NapeFrom && ActTime < NapeTo + Hold;
        private static bool BackOpen => phase == Two && act == Overheat && ActTime > BackFrom && ActTime < BackTo;
        private static float Quick => (phase == Two ? 2f : Wild && Hard ? 1.35f : 1f) * (Tired ? 0.5f : 1f);
        private static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        private static Vector3 Ahead(float y) => Quaternion.Euler(0f, y, 0f) * Vector3.forward;
        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private static Vector3 Nape => bone[key[Neck]].TransformPoint(napeAt);
        private static Vector3 BackPoint => bone[key[Chest]].TransformPoint(backAt);
        private static float ClockOf(int m, float t)
        {
            if (m == Downed && phase == Firm && t > 6.3f) t = t > 6.3f + Hold ? t - Hold : 2.9f + Mathf.Abs(t - 6.3f - Hold / 2f);      // he lies there and breathes
            return t * Rate(m);
        }
        /// <summary>A few cuts in the first part, 5 to 10 in the second: more with more players and on hard.</summary>
        private static int Needs => phase == One ? Mathf.Clamp(Mathf.RoundToInt(5f * Frost.Size(Frost.AttackTitan) * (Hard ? 0.7f : 1f)), 2, 20) : Mathf.Clamp(Mathf.RoundToInt(4f + Frost.Size(Frost.AttackTitan) * (Hard ? 1.5f : 1f)), 5, 10);
        private static string Side(int k) => k == 0 ? "left" : "right";

        private static readonly Kit.Passage passage = new Kit.Passage(1);
        private static readonly Kit.Life life = new Kit.Life();
        internal static void Clear() { life.Clear(); passage.Clear(); phase = Off; act = playing = -1; flags = 0; root = null; bone = null; leads = hunting = walking = burning = false; burn = 0f; shoved = Vector3.zero; skin = stone = null; if (rock != null) Object.Destroy(rock); rock = null; rockFlies = false; said = -1; links = 0; cuts = 0; nape = 0f; legs[0] = legs[1] = default; saw = -1; for (int i = 0; i < 3; i++) { grown[i] = 0f; gone[i] = 0; } }      // a new level: the objects are gone
        private static void Remove()
        {
            if (root != null) Object.Destroy(root);
            says.Stop();
            Clear();
            quiet = Time.time + 2f;                                  // late messages must not bring him back
        }

        /// <summary>How much of him is left, over both fights: 1 = all, 0.5 = the first is over.</summary>
        internal static float Left01 => phase == Coming ? 1f : phase == One ? 1f - 0.15f * cuts / Mathf.Max(1, need) : phase == Hardens ? 0.85f : Bare_ ? 0.5f * part01 : phase == Firm ? 0.85f - 0.175f * (Done(0) + Done(1)) : phase == Two ? 0.5f * part01 : 0.5f;
        private static float Done(int k) => legs[k].Is == Crystal ? 0.5f * legs[k].Count / Cracks : legs[k].Is == Bare ? 0.5f + 0.5f * legs[k].Count / Mathf.Max(1, need) : legs[k].Is == Heals ? 1f - Healed(k) : 1f;
        private static string LegText(int k) => legs[k].Is == Crystal ? $"crystal, {legs[k].Count} of {Cracks} hits with 1,100 or more" : legs[k].Is == Bare ? $"bare, {legs[k].Count} of {need} cuts, {Mathf.Max(0f, Quickly - Time.time + legs[k].At):0} seconds left" : "done";
        internal static string Status()
        {
            if (phase == Coming) return "The Attack Titan is coming!";
            if (phase == Hardens) return "The Attack Titan's legs and nape turn into crystal!";
            if (phase == Angry) return "The Attack Titan goes berserk!";
            if (!Fights) return "He is not here.";
            return Steps() + (Tired ? " <b>He is slow now</b>, until somebody has hit him." : Awake < 45f ? $" Slow in {Mathf.Max(0f, Awake):0} seconds if nobody hits him." : "");
        }
        private static string Steps()
        {
            if (phase == One) return $"Attack Titan: cut his legs, {cuts} of {need}.";
            if (Bare_) return $"Attack Titan: his nape is bare, {Mathf.CeilToInt(100f * part01)}% health left. " + (NapeOpen ? "Cut it!" : "Bring him down again: open both legs.");
            if (phase == Firm) return IsDown && !Mends ? "He is down! One hit of 1,100 or more breaks the crystal on his nape." : Mends ? $"He stands again, but his legs still heal. Hit his nape with 1,100 or more, or cut one leg {Again} times: left {legs[0].Count}, right {legs[1].Count}. Hard again in {Mathf.Max(0f, HealsFor * (1f - Healed(0))):0} seconds." : $"Attack Titan. Left leg: {LegText(0)}. Right leg: {LegText(1)}.";
            return $"Attack Titan, berserk: {Mathf.CeilToInt(100f * part01)}% health left. " + (BackOpen ? "He is down! Cut his glowing back!" : $"Cut his legs to bring him down: {Mathf.Floor(Mathf.Min(heat, 1f) * LegsNeed):0} of {LegsNeed:0} damage.");
        }

        // ---- the menu ----

        internal static void Summon(Vector3 where)
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null || Time.time < quiet) { Plugin.Say("Not now. Try again in a moment", true); return; }
            if (!Read() || !Painted()) { Plugin.Say(broken && !read ? "eren.pak is missing from the mod" : "Not ready yet. Try again in a moment", true); return; }
            Remove();
            quiet = 0f;
            leads = true;
            home = pos = shown = where;
            var stand = pm.bossSpawn != null ? pm.bossSpawn : pm.armouredSpawn;
            yaw = syaw = stand != null ? stand.eulerAngles.y : 180f;                                       // the way the game's own bosses face here, whoever called him
            Ways.Who = 4; Ways.Clear();
            most = health = FireHealth * Frost.Size(Frost.AttackTitan);
            part01 = 1f; target = -1; lastHurt = -100f; nextWay = 0f;
            heat = angryUntil = tiredUntil = 0f; slug = false; lastBlow = chain = -1; roared = false;
            nextAttack = Time.time + 6f;
            Next(Coming);
            Do(Roar);
            Tell(true);
            Link.Announce("Lightning! The Attack Titan is here!");
        }

        internal static void Dismiss()
        {
            if (!Games.Host || phase == Off) return;
            Link.SendOwn("eren2", 2, 0);
            Escapes();
        }
        private static void Escapes()
        {
            if (!Here || root == null) { Remove(); return; }
            Plugin.Show("The Attack Titan is leaving!");
            walking = false; phase = Over; phaseAt = Time.time; act = -1; flags = 0; leads = false; passage.Go(shown);
        }

        internal static void Weaken(int percent)
        {
            if (!Games.Host || !Fights) { Plugin.Say("Not now: he can't be hurt", true); return; }
            if (phase != Two && !Bare_)                              // no health yet: one step further
            {
                if (IsDown || Mends) NapeGoes();
                else if (phase == One) Falls();
                else LegDone(legs[0].Is == Lame ? 1 : 0);
                Plugin.Say("The Attack Titan: on to the next step of the fight");
                return;
            }
            health = Mathf.Max(1f, health * (100 - Mathf.Clamp(percent, 0, 99)) / 100f);
            part01 = health / most; soon = true;
            Plugin.Say($"The Attack Titan lost {percent}% of his health");
        }

        internal static readonly KeyValuePair<int, string>[] Orders =
        {
            new KeyValuePair<int, string>(-1, "Come"), new KeyValuePair<int, string>(Hook, "Punch"), new KeyValuePair<int, string>(Combo, "Punch x3"), new KeyValuePair<int, string>(Charge, "Charge"),
            new KeyValuePair<int, string>(Hammer, "Hammer"), new KeyValuePair<int, string>(Spin, "Spin kick"), new KeyValuePair<int, string>(Jump, "Fly kick"), new KeyValuePair<int, string>(Stomp, "Stomp"),
            new KeyValuePair<int, string>(Pound, "Six fists"), new KeyValuePair<int, string>(Leap, "Leap"), new KeyValuePair<int, string>(Bite, "Bite"), new KeyValuePair<int, string>(Backfist, "Backfist"), new KeyValuePair<int, string>(Hurl, "Rock"), new KeyValuePair<int, string>(Roar, "Scream")
        };
        /// <summary>The host tells him what to do: one of his blows, or -1 = come to me.</summary>
        internal static void Order(int what)
        {
            if (!Games.Host || !Fights || IsDown) { Plugin.Say("Not now: he can't do that", true); return; }
            target = Me; hunting = true; nextTarget = Time.time + 15f;
            if (what < 0) { Say(VRoar); Plugin.Say("He is coming for you"); soon = true; return; }
            if (act >= 0) { Plugin.Say("Wait until he is done", true); return; }
            nextAttack = Time.time + Cooldown + 2f;
            chain = -1;
            Do(what);
        }

        // ---- the host ----

        private static void Next(int to) { phase = to; phaseAt = Time.time; soon = true; }
        private static void Do(int what)
        {
            slug = Tired;                                            // this blow is a slow one, from its beginning to its end
            act = what; actAt = Time.time; cues = 0; soon = true;
        }
        private static void Say(int what) { Link.SendOwn("eren2", 3, what); Speaks(what); }
        private static void Tell(bool sure)
        {
            float t = Time.time;
            soon = false;
            nextSend = t + 0.125f;
            heard = t;
            var f = new[] { phase, pos.x, pos.y, pos.z, yaw, act, act >= 0 ? t - actAt : 0f, part01, flags | (Tired ? 4 : 0) | (slug ? 8 : 0), hunting ? target : -1, walking ? 1f : 0f, Mathf.Clamp01(heat / HeatMost), t - phaseAt, most, cuts, need, nape, legs[0].Is, legs[0].Count, t - legs[0].At, legs[1].Is, legs[1].Count, t - legs[1].At, Mathf.Clamp(Awake, 0f, 99f) };
            if (sure) Link.SendOwn("eren2", 0, f); else Link.SendFast("eren2", 0, f);
        }

        private static void Lead(float dt)
        {
            float t = Time.time;
            Ways.Who = 4; pos = Kit.Apart(1, pos, dt);
            if (!leads) { leads = true; health = part01 * most; home = pos; nextAttack = t + 3f; Ways.Who = 4; Ways.Clear(); }      // the old host has left: I go on from what I have seen
            if (act >= 0) Carry(dt);
            if (act >= 0 && ActTime > Lasts[act] - (chain == Goes_ ? 0.4f : 0f) + (act == Downed && phase == Firm ? Hold : 0f))
            {
                int done = act;
                act = -1; soon = true;
                if (done == Downed || done == Overheat) { heat = 0f; nextAttack = t + 1.2f; }
                if (done == Downed) { }
            }
            if (phase == Two && heat >= HeatMost && act < 0) { heat = 0f; chain = -1; walking = false; Do(Overheat); Say(VBreak); Link.Announce("His legs give way! Cut his glowing back!"); }
            if (Fights && !IsDown && Awake <= 0f)
            {
                if (!Tired) { Link.Announce("Nobody hit him for a minute: he gets slow!"); soon = true; }
                tiredUntil = t + 6f;                                 // and for a few seconds after the next hit
            }
            if (phase == Coming) { if (t - phaseAt > 4.2f) { cuts = 0; Next(One); need = Needs; Link.Announce("Cut his legs until he falls!"); } }
            else if (phase == Hardens)                               // he lies there, gets up, and roars: then his legs are crystal
            {
                walking = false;
                if (act == Downed && t - actAt > 4.6f && t - actAt < GetsUp - 0.5f) { actAt = t - GetsUp; soon = true; }
                if (act < 0 && !roared) { roared = true; Do(Roar); }
                else if (act < 0) { legs[0] = legs[1] = new Leg { At = t }; nape = 0f; Next(Firm); need = Needs; nextAttack = t + 0.8f; Link.Announce("Crystal! Hit one leg 3 times with 1,100 or more"); }
            }
            else if (phase == Angry)                                 // he gets up, roars, and burns
            {
                walking = false;
                if (act < 0 && !roared) { roared = true; Do(Roar); }
                else if (act < 0) { most = health = FireHealth * Frost.Size(Frost.AttackTitan); part01 = 1f; heat = 0f; Next(Two); nextAttack = t + 0.6f; }
            }
            else if (Fights)
            {
                need = Needs;
                if (phase == Firm && act == Downed && !Mends && t - actAt > NapeTo + Hold) Stands("Nobody broke his nape!");
                if (Mends && Healed(0) >= 1f && act < 0) { for (int k = 0; k < 2; k++) legs[k] = new Leg { Is = Crystal, At = t }; Do(Roar); nextAttack = t + Lasts[Roar]; Link.Announce("His legs are healed and hard again!"); }
                for (int k = 0; k < 2 && phase == Firm && !IsDown; k++) if (legs[k].Is == Bare && t - legs[k].At > Quickly) { Grows(k); Link.Announce($"Too slow! His {Side(k)} leg is hard again"); }
                Hunt(t, dt);
            }
            pos.y = Mathf.MoveTowards(pos.y, Frost.Ground(pos, pos.y), 12f * dt);
            if (t > nextFull) { nextFull = t + 3f; Tell(true); }
            else if (t > nextSend || soon) Tell(soon);
        }

        /// <summary>A blow takes him along.</summary>
        private static void Carry(float dt)
        {
            float b = ActTime, a = Mathf.Max(0f, b - dt * TempoOf(act));
            var d = Gone(act, ClockOf(act, b)) - Gone(act, ClockOf(act, a));
            if (d.sqrMagnitude > 1e-8f) pos = Ways.Step(pos, pos + Quaternion.Euler(0f, yaw, 0f) * new Vector3(d.x, 0f, d.y));
        }
        /// <summary>How far this move has carried him by now: x to his side, y ahead.</summary>
        private static Vector2 Gone(int m, float time)
        {
            var o = moves[m];
            float f = Mathf.Clamp(time * fps, 0f, o.Frames - 1.001f);
            int a = (int)f;
            return Vector2.Lerp(o.Goes[a], o.Goes[a + 1], f - a);
        }
        private static int Rolls(int n) => UnityEngine.Random.Range(0, n);

        private static readonly List<int> maybe = new List<int>();
        private static void May(int m, int times) { for (int i = 0; i < times; i++) maybe.Add(m); }
        private const int Goes_ = 99;                                // the next blow follows at once, and which one he sees then
        private static int links; private static float nextHurl; private static bool goesLeft;
        /// <summary>Which blow is right for somebody there. -1 = none, he has to come closer. Not the same one twice in a row, if he has a choice.</summary>
        private static int BlowFor(float far, float high, float side)
        {
            bool hot = phase == Two;
            maybe.Clear();
            if (Mathf.Abs(side) > 45f) { if (hot && far < 15f) May(Backfist, 3); if (far < 11f && high < 7f) { May(Sweep, 2); May(Mathf.Abs(side) > 100f ? Back : side > 0f ? SideL : SideR, 1); } }
            else if (high < 6f)
            {
                if (far < 8f) { May(Stomp, 2); May(Sweep, 1); May(Back, hot ? 0 : 1); if (hot) May(Pound, 3); }
                else if (far < 17f) { May(Hammer, 2); May(Sweep, 1); May(Stomp, 1); if (hot) May(Pound, 4); }
                else if (far < 40f) { if (far < 36f) { May(Charge, hot ? 2 : 1); May(Jump, 1); } if (hot) { May(Leap, far > 22f ? 4 : 1); if (far < 24f) May(Hammer, 2); } }
            }
            else if (high < 28f)
            {
                if (far < 17f) { May(Combo, hot ? 1 : 2); May(Hook, 1); if (high > 13f) May(Upper, 2); May(Heel, 1); May(Spin, 1); if (hot) { May(Rapid, 3); May(Backfist, 3); if (high > 8f) May(Bite, 2); } }
                else if (far < 25f) { if (far < 23f) { May(Hook, 1); May(Heel, 1); May(Combo, 1); } if (hot) { May(Rapid, 2); May(Bite, 4); } }
                else if (far < 36f) { May(Charge, hot ? 3 : 1); May(Jump, 2); }
            }
            if (hot && maybe.Count == 0 && far > 34f && far < 120f && Mathf.Abs(side) < 45f && Time.time > nextHurl) { nextHurl = Time.time + UnityEngine.Random.Range(6f, 10f); May(Hurl, 1); }
            if (maybe.Count == 0) return -1;
            int b = maybe[Rolls(maybe.Count)];
            for (int i = 0; i < 5 && b == lastBlow; i++) b = maybe[Rolls(maybe.Count)];
            return b;
        }
        /// <summary>What he likes to do right after a blow that he has just done. -1 = nothing. Berserk he strings three to six of them together.</summary>
        private static int FollowUp(int b, float far, float high)
        {
            if (phase == Two) return links-- > 0 ? Goes_ : -1;
            if (Rolls(100) >= (Wild && Hard ? 80 : 35)) return -1;
            if (b == Hook && high > 6f && far < 17f) return Rolls(2) != 0 ? Upper : Combo;
            if (b == Charge && far < 22f) return high < 6f ? Hammer : Hook;
            if (b == Stomp && far < 17f) return high < 6f ? Sweep : Upper;
            if (b == Upper && far < 18f && high > 6f) return Spin;
            if ((b == SideL || b == SideR) && far < 20f) return high < 6f ? Hammer : Hook;
            if (b == Back && far < 36f) return Charge;
            return -1;
        }

        private static void Hunt(float t, float dt)
        {
            walking = false;
            if (t > nextTarget)
            {
                nextTarget = t + 1f;
                float whole = (Hard ? FireHealth : NormalHealth) * Frost.Size(Frost.AttackTitan);
                if (health > 0f && Mathf.Abs(whole - most) > 1f) { health = Mathf.Max(1f, health * whole / most); most = whole; soon = true; }      // someone came or left
                target = -1;
                float near = 1e9f;
                foreach (var kv in Games.Places())
                {
                    if (!Frost.Sees(PhotonNetwork.CurrentRoom.GetPlayer(kv.Key)) || Gym.Contains(kv.Value) || kv.Key == Me && StaticVariables.killed) continue;
                    float d = Flat(kv.Value, pos) - (kv.Key == angryAt && t < angryUntil ? 45f : 0f);      // the nearest one, but whoever hurts him counts as close
                    if (d < near) { near = d; target = kv.Key; }
                }
            }
            var head = Vector3.zero; Vector3 to;
            bool have = target >= 0 && Place(target, out head), around = false;
            int had = flags;
            float far = have ? Flat(head, pos) : 1e9f, turn = Titans.BossTurn(false) * (phase == Two ? 2.2f : 1.35f), side = have ? Mathf.DeltaAngle(yaw, YawOf(head - pos)) : 0f;
            if (hunting) { if (far > Forgets && t > lastHurt + 10f) hunting = false; }
            else if (have && (far < SeesFar && (t - phaseAt < 6f || Mathf.Abs(side) < 90f) || t < lastHurt + 3f)) { hunting = true; nextAttack = Mathf.Max(nextAttack, t + 1.5f); }
            if (IsDown) return;
            flags = 0;
            if (hunting && have)
            {
                to = head;
                bool rests = act < 0 && chain < 0 && far < 45f && t < nextAttack - 0.7f && t > phaseAt + 1f;
                if (rests)                                           // between two attacks: around you, not at you
                {
                    if (t > nextWay) { nextWay = t + 7f; goesLeft = Rolls(2) == 0; }
                    var off = pos - head; off.y = 0f; off = off.sqrMagnitude < 1f ? -Ahead(yaw) : off.normalized;
                    to = head + Quaternion.Euler(0f, goesLeft ? 40f : -40f, 0f) * off * 21f; far = Flat(to, pos) + NearStop;
                    yaw = Mathf.MoveTowardsAngle(yaw, Ways.Steer(pos, to, out around), turn * dt);
                }
                float at_ = ActTime;
                bool aims = act < 0 || (act == Hook || act == Heel || act == Spin || act == Combo || act == Upper || act == Charge || act == Bite) && at_ < 0.42f || act == Rapid && at_ < 2.1f || (act == Hammer || act == Backfist) && at_ < 0.8f || act == Jump && at_ < 1.2f || act == Stomp && at_ < 0.5f || act == Pound && at_ < 2f || act == Leap && at_ < 0.7f || act == Hurl && at_ < 1.7f;
                if (aims && !rests && far > 3f) yaw = Mathf.MoveTowardsAngle(yaw, act < 0 && far > 34f ? Ways.Steer(pos, Ways.Corner(4, pos, head), out around) : YawOf(head - pos), turn * dt);
                if (act < 0 && t > nextAttack)
                {
                    float high = head.y - 1.6f - pos.y;
                    bool linked = chain >= 0;
                    int b = linked && chain != Goes_ ? chain : BlowFor(far, high, side);
                    chain = -1;
                    if (b < 0 && linked) nextAttack = t + 0.25f;
                    if (b >= 0)
                    {
                        lastBlow = b; slug = Tired;
                        if (!linked) links = phase == Two && Rolls(100) < 60 ? 2 + Rolls(4) : 0;
                        float lasts = Lasts[b] / TempoOf(b);
                        nextAttack = t + lasts + (linked ? RestCombo : UnityEngine.Random.Range(RestFrom, RestTo) * (Tired ? 2f : 1f));      // then he walks around you for a while
                        if ((!linked || phase == Two) && (chain = FollowUp(b, far, high)) >= 0) nextAttack = t;
                        Do(b);
                        if ((phase == Two || Wild && Hard) && !linked && t > nextRage) { nextRage = t + UnityEngine.Random.Range(7f, 11f); Say(VRoar); }      // he can't keep quiet any more
                        return;
                    }
                }
                if (!rests && (far > (phase == Two ? 20f : 40f) || (had & Runs) != 0 && far > (phase == Two ? 13f : 24f))) flags |= Runs;
            }
            else
            {
                if (t > nextWay) { nextWay = t + 20f; way = home + new Vector3(UnityEngine.Random.Range(-100f, 100f), 0f, UnityEngine.Random.Range(-100f, 100f)); }
                to = way; far = Flat(to, pos);
                if (act < 0 && far > NearStop) yaw = Mathf.MoveTowardsAngle(yaw, Ways.Steer(pos, Ways.Corner(4, pos, to), out around), turn * dt);
            }
            if (act >= 0 || far < NearStop) return;
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, Ways.Steer(pos, Ways.Corner(4, pos, to), out around))) > (around ? 30f : 60f)) return;      // first he turns around
            walking = true;
            float step = Mathf.Min(Speed[Gait()] * Quick, far - NearStop + 2f) * dt;
            pos = Forest.Around(Ways.Step(pos, pos + Ahead(yaw) * step), to, 3.5f, step);          // not through walls, and around the new trees and houses
        }

        /// <summary>Somebody hit him. limb: 0 1 his legs, 2 his nape, 3 his back, -1 the rest. As much as you can do: there is no limit.</summary>
        private static void Damage(int limb, float amount, int who)
        {
            float t = Time.time;
            if (!Fights || !(amount > 0f) || limb > 3) return;
            lastHurt = t;
            angryAt = who; angryUntil = t + 6f;
            soon = true;
            if (phase == Two && limb == 3 && BackOpen)
            {
                health -= amount;
                part01 = Mathf.Max(0f, health / most);
                if (health > 0f) { return; }
                Dies();
                return;
            }
            if (NapeOpen && limb == 2)
            {
                if (Bare_)
                {
                    health -= amount; part01 = Mathf.Max(0f, health / most);
                    if (health <= 0f) { Dies(); return; }
                }
                else if (amount >= NapeBreaks) NapeGoes();
                else if (act == Downed && !Mends) Stands("That was not enough!");
                return;
            }
            if (IsDown) return;                                      // nothing else counts now
            if (limb != 0 && limb != 1) return;                      // only his legs
            if (phase == Two) { heat += amount / LegsNeed; if (heat >= HeatMost) chain = -1; }      // after the blow he is in
            else if (phase == One) { if (++cuts >= need) { Falls(); return; } }
            else if (legs[limb].Is == Crystal)
            {
                if (amount < Strong) return;
                if (++legs[limb].Count < Cracks) { Tell(true); return; }
                legs[limb] = new Leg { Is = Bare, At = t };
                Tell(true);
                Link.Announce($"His {Side(limb)} leg is bare! Cut it {need} times, quickly!");
                return;
            }
            else if (legs[limb].Is == Bare) { if (++legs[limb].Count >= need) { LegDone(limb); return; } }
            else if (legs[limb].Is == Heals) { if (++legs[limb].Count >= Again) { legs[1 - limb] = new Leg { Is = Lame, Count = need, At = t }; LegDone(limb); return; } }
            else return;
            if (act < 0 && t > nextDodge && hunting && chain < 0)                 // sometimes he steps out of the way
            {
                nextDodge = t + 7f;
                if (Rolls(100) < (phase == Two ? 60 : 40)) { int b = Rolls(3); Do(b == 0 ? Back : b == 1 ? SideL : SideR); lastBlow = act; chain = Rolls(2) != 0 ? FollowUp(act, 15f, 12f) : -1; nextAttack = t + 1f; if (phase == Two) links = 2; }
            }
        }

        private static void Dies() { Next(Over); Do(Killed); Tell(true); Link.Announce("The Attack Titan is beaten!"); Won(); }
        private static void Grows(int k) { legs[k] = new Leg { Is = Crystal, Count = Hard ? 0 : 1, At = Time.time }; soon = true; }      // thinner than the first time, if it is not hard
        /// <summary>The first part is over: he falls, and gets up with crystal.</summary>
        private static void Falls()
        {
            cuts = need; chain = -1; walking = roared = false;
            Next(Hardens); Do(Downed); Say(VBreak); Tell(true);
            Link.Announce("He falls! But something happens to his legs...");
        }
        /// <summary>His nape held: he stands up, and his legs heal slowly.</summary>
        private static void Stands(string why)
        {
            float t = Time.time;
            for (int k = 0; k < 2; k++) legs[k] = new Leg { Is = Heals, At = t };
            chain = -1; if (!Bare_) nape = 0f;
            if (act == Downed && t - actAt < GetsUp + Hold) { actAt = t - GetsUp - Hold; cues |= 0xffff; }      // at once, not when he has rested
            Tell(true); Say(VHurt);
            Link.Announce(why + $" He stands up and his legs heal. Cut a leg {Again} times, or " + (Bare_ ? "cut his bare nape!" : "hit his nape with 1,100!"));
        }
        /// <summary>The crystal on his nape is broken: a blast, and he gets up and burns.</summary>
        private static void NapeGoes()
        {
            nape = NapeBreaks;
            if (!Hard)
            {
                most = health = NormalHealth * Frost.Size(Frost.AttackTitan); part01 = 1f;
                Tell(true); Say(VBreak);
                Link.Announce("The crystal on his nape breaks! Cut his nape!");
                return;
            }
            Next(Angry);
            roared = false; chain = -1; walking = false;
            if (act == Downed) actAt = Time.time - GetsUp; else act = -1;
            cues |= 0xffff;
            Tell(true);
            Say(VHurt);
            Link.Announce("The crystal on his nape breaks! He goes berserk!");
        }
        private static void LegDone(int k)
        {
            legs[k] = new Leg { Is = Lame, Count = need, At = Time.time };
            Say(VBreak);
            if (legs[1 - k].Is != Lame) { Tell(true); Link.Announce($"His {Side(k)} leg is done! Now the {Side(1 - k)} one"); return; }
            chain = -1; walking = false; if (!Bare_) nape = 0f;
            Do(Downed); Tell(true);
            Link.Announce(Bare_ ? "He falls! Cut his nape!" : "He falls! One hit of 1,100 or more breaks the crystal on his nape!");
        }

        private static Vector3 Eyes_() => hunting && target >= 0 && Place(target, out var h) ? h : shown + Ahead(syaw) * 60f + Vector3.up * (bone[key[Head]].position.y - shown.y);
        private static bool Place(int actor, out Vector3 head)
        {
            var pm = PlayerManager.instance;
            head = Vector3.zero;
            if (actor != Me) return Games.HeadOf(actor, out head);
            if (pm == null || pm.centerEyeAnchor == null) return false;
            head = pm.centerEyeAnchor.transform.position;
            return true;
        }

        // ---- messages ----

        private static bool Fine(Vector3 v) => v.sqrMagnitude < 1e10f;

        internal static bool Message(PunPlayer who, string what, object[] d)
        {
            if (what != "eren2") return false;                       // another name than before 1.91: the old fight and this one do not understand each other
            if (d.Length < 3 || !(d[1] is int op)) return true;
            if (op == 0)
            {
                if (!who.IsMasterClient || Games.Host || Time.time < quiet || passage.Going || !(d[2] is float[] f) || f.Length < 23) return true;
                foreach (float x in f) if (!(x > -1e9f && x < 1e9f)) return true;
                int p = (int)f[0], a = (int)f[5];
                if (p <= Off || p > Over || a < -1 || a >= 0 && a < Hook || a >= Lasts.Length || p == Over && phase == Off) return true;
                if (!Read()) return true;
                bool dies = p == Over && phase != Over;
                pos = new Vector3(f[1], f[2], f[3]); yaw = f[4] % 360f;
                if (phase == Off) { Clear(); shown = pos; syaw = yaw; }
                float at = Time.time - Mathf.Max(0f, f[6]);
                if (a != act || a >= 0 && Mathf.Abs(at - actAt) > 0.6f) { act = a; actAt = at; cues = 0; }
                part01 = Mathf.Clamp01(f[7]); flags = (int)f[8] & 3; slug = ((int)f[8] & 8) != 0; tiredUntil = ((int)f[8] & 4) != 0 ? Time.time + 4f : 0f; if (f.Length > 23) lastHurt = Time.time - Bored + Mathf.Clamp(f[23], 0f, 99f); heat = Mathf.Clamp01(f[11]) * HeatMost; cuts = Mathf.Clamp((int)f[14], 0, 99); need = Mathf.Clamp((int)f[15], 1, 99); nape = Mathf.Clamp(f[16], 0f, NapeBreaks);
                for (int k = 0; k < 2; k++) legs[k] = new Leg { Is = Mathf.Clamp((int)f[17 + k * 3], 0, 3), Count = Mathf.Clamp((int)f[18 + k * 3], 0, 99), At = Time.time - f[19 + k * 3] };
                target = (int)f[9]; hunting = target >= 0; walking = f[10] > 0f; phaseAt = Time.time - f[12]; most = Mathf.Max(1f, f[13]);
                phase = p; heard = Time.time; leads = false;
                if (dies) Won();
            }
            else if (op == 1) { if (Games.Host && d.Length > 4 && d[2] is int limb && d[3] is float amount && d[4] is Vector3 at && Frost.Sees(who) && Fine(at) && Link.Few(who, "erenhit", 6, 0.3f)) Damage(limb, amount, who.ActorNumber); }
            else if (op == 2) { if (who.IsMasterClient && !Games.Host && phase > Off) Escapes(); }
            else if (op == 3) { if (d[2] is int v && v >= 0 && v < says.Count && phase > Off && (v == VKill || who.IsMasterClient) && Link.Ready(who, "erenvoice" + v, 1f)) Speaks(v); }
            else if (op == 4) { if (who.IsMasterClient && !Games.Host && d.Length > 3 && d[2] is Vector3 from && d[3] is Vector3 to && Fine(from) && Fine(to) && Here && Link.Ready(who, "erenrock", 1f)) Throws(from, to); }
            return true;
        }

        // ---- what everyone sees and hears ----

        private static void Speaks(int what)
        {
            if (bone == null) return;
            if (what != VBreak) { said = what; saidAt = Time.time; }
            says.Say(what, bone[key[what == VBreak ? LLeg : Head]].position, what == VRoar ? 130f : 45f, what == VRoar ? 0.5f : 1.2f);
        }
        /// <summary>Our own sounds: those of the game belong to the Armoured Titan.</summary>
        private static void Sound(string ours, float volume = 1f, float pitch = 1f)
        {
            if (Sfx.Volume != null && Sfx.Volume.Value <= 0f) return;
            Sfx.Play(ours, shown + Vector3.up * 5f, volume, 60f, pitch);
        }
        private static void Dust(Vector3 p, float wide, int n) { for (int i = 0; i < n; i++) Bits.AddBit("bdust", p + Ahead(i * 360f / n) * wide * 0.3f + Vector3.up * 0.5f, Ahead(i * 360f / n) * wide + Vector3.up, 1.2f, 1.5f, wide * 0.35f, false); }
        private static void BigDust(Vector3 at) { at.y = shown.y; if (Ape.Fx("DustParticleLarge", at, 1.5f, 12f) == null) Dust(at, 12f, 14); }
        private static bool Cue(int n, float when) { if (ActTime < when || (cues & 1 << n) != 0) return false; cues |= 1 << n; return ActTime < when + 1f; }

        private static void Won()
        {
            phaseAt = Time.time;
            Sound("death", 1f, 0.8f);
            Extra.BossNape(Nape, shown); Progress.WonFrost(Stat, Name);
        }

        private static bool Build()
        {
            if (root != null) return true;
            if (!Read() || !Painted()) return false;
            Ape.Borrow();
            root = new GameObject("DoggoLeveling_AttackTitan");
            root.transform.SetPositionAndRotation(shown, Quaternion.Euler(0f, syaw, 0f));
            var body = root.AddComponent<Rigidbody>();               // it moves, so it is never the floor
            body.isKinematic = true; body.useGravity = false;
            bone = new Transform[bones];
            for (int i = 0; i < bones; i++)
            {
                var o = new GameObject("bone" + i);
                o.transform.SetParent(parent[i] < 0 ? root.transform : bone[parent[i]], false);
                o.transform.localPosition = restAt[i]; o.transform.localRotation = restTurn[i];
                bone[i] = o.transform;
            }
            var s = new GameObject("skin");
            s.transform.SetParent(root.transform, false);
            var r = s.AddComponent<SkinnedMeshRenderer>();
            r.bones = bone; r.rootBone = bone[key[Hips]]; r.sharedMesh = mesh; r.sharedMaterials = new[] { looks[0], looks[1], looks[2] };
            skin = r; burning = false;
            Stone(root.transform);
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * 34f);
            r.updateWhenOffscreen = false; r.quality = SkinQuality.Bone4;
            foreach (var c in caps)
            {
                var o = new GameObject("touch");
                o.transform.SetParent(bone[c.Bone], false);
                Frost.Capsule(o.transform, c.A, c.B, c.R);
            }
            was = new Quaternion[bones]; now = new Quaternion[bones];
            playing = -1;
            mouthpiece = root.AddComponent<AudioSource>();
            mouthpiece.playOnAwake = false; mouthpiece.spatialBlend = 1f; mouthpiece.dopplerLevel = 0f; mouthpiece.minDistance = 10f; mouthpiece.maxDistance = 600f;
            return true;
        }

        private static int Gait() => !walking ? hunting ? Guard : Rest : (flags & Runs) != 0 ? Run : Walk;

        private static void Sample(int m, float time, Quaternion[] to, out Vector3 hip)
        {
            var o = moves[m];
            float f = Mathf.Clamp(time * fps, 0f, o.Frames - 1.001f);
            int a = (int)f, b = a + 1;
            hip = Vector3.Lerp(o.Hip[a], o.Hip[b], f - a);
            for (int i = 0; i < bones; i++) to[i] = Quaternion.SlerpUnclamped(o.Turn[a * bones + i], o.Turn[b * bones + i], f - a);
        }

        // his mouth goes with what he says: how far it is open, in degrees, and when. The scream: as long as the sound (tools/moresounds.py)
        private static readonly Vector2[][] Says_ =
        {
            new[] { new Vector2(0f, 0f), new Vector2(0.13f, 18f), new Vector2(1.95f, 17f), new Vector2(2.55f, 0f) }, new[] { new Vector2(0f, 0f), new Vector2(0.07f, 12f), new Vector2(0.6f, 8f), new Vector2(1.05f, 0f) },
            new[] { new Vector2(0f, 0f), new Vector2(0.1f, 10f), new Vector2(1.2f, 8f), new Vector2(1.6f, 0f) }
        };
        private static int said = -1; private static float saidAt;
        private static void Mouth()
        {
            if (said < 0 || said >= Says_.Length) return;
            var k = Says_[said]; float t = Time.time - saidAt, open = 0f;
            if (t < 0f || t > k[k.Length - 1].x) { said = -1; return; }
            for (int i = 1; i < k.Length; i++) if (t <= k[i].x) { open = Mathf.Lerp(k[i - 1].y, k[i].y, Mathf.SmoothStep(0f, 1f, (t - k[i - 1].x) / (k[i].x - k[i - 1].x))); break; }
            if (said == VRoar && t > 0.13f && t < 1.95f) open += 1.6f * Mathf.Sin(t * 47f) + Mathf.Sin(t * 31f);
            var jaw = bone[bones - 1];                               // the last bone (tools/erenjaw.py)
            if (open * 0.5f * Mathf.Deg2Rad > Mathf.Asin(Mathf.Clamp(jaw.localRotation.x, -1f, 1f))) jaw.localRotation = Quaternion.Euler(open, 0f, 0f);
        }

        private static readonly float[] LandsL = { 0f, 0f, 0.03f, 0.3f, 1.2f }, LandsR = { 0f, 0f, 0.72f, 0.83f, 0.83f };
        private static void Pose(float dt)
        {
            int m = act >= 0 ? act : Gait();
            if (act >= 0 && m == playing && Mathf.Abs(Mathf.Min(ClockOf(m, ActTime), moves[m].Ends) - moveTime) > 0.6f + dt) { Array.Copy(now, was, bones); hipWas = hipNow; before = -1; blendFor = 0.4f; blendAt = Time.time; }      // he skips a part of it
            if (m != playing)                                        // the old move goes on while the new one takes over
            {
                if (playing < 0) { before = -1; blendAt = -9f; blendFor = 0.01f; }
                else
                {
                    bool still = Time.time - blendAt < blendFor;     // it had not taken over yet: from how he stands right now
                    Array.Copy(now, was, bones); hipWas = hipNow;
                    before = still || playing >= Hook ? -1 : playing; oldTime = moveTime;
                    blendFor = (playing == Downed || playing == Overheat || playing == Roar) && m < Hook ? 0.6f : Into[m];
                    blendAt = Time.time;
                }
                playing = m;
                moveTime = 0f; stepped = 0;
            }
            var o = moves[m];
            float last = moveTime, mix = Mathf.SmoothStep(0f, 1f, (Time.time - blendAt) / Mathf.Max(0.01f, blendFor));
            moveTime = act >= 0 ? Mathf.Min(ClockOf(m, ActTime), o.Ends) : moveTime + dt * Rate(m) * (walking ? Quick : 1f);
            if (o.Loop) { moveTime %= o.Ends; if (moveTime < last) stepped = 0; }
            if (mix < 1f && before >= 0) { oldTime = (oldTime + dt * Rate(before)) % moves[before].Ends; Sample(before, oldTime, was, out hipWas); }
            Sample(m, moveTime, now, out hipNow);
            if (mix < 1f) hipNow = Vector3.Lerp(hipWas, hipNow, mix);
            for (int i = 0; i < bones; i++) { if (mix < 1f) now[i] = Quaternion.Slerp(was[i], now[i], mix); bone[i].localRotation = now[i]; }
            bone[key[Hips]].localPosition = hipNow;
            Mouth();
            if (act < 0 && walking)                                  // his feet: at these moments they come down
                for (int i = 0; i < 2; i++)
                    if ((stepped & 1 << i) == 0 && moveTime > (i == 0 ? LandsL : LandsR)[m])
                    {
                        stepped |= 1 << i;
                        var p = bone[key[i == 0 ? LFoot : RFoot]].position; p.y = shown.y;
                        Sound("step", 1f, 0.8f);
                        if (Ape.Fx("Collider_LeftFoot", p, 1f, 8f) == null) Dust(p, 4f, 4);
                    }
        }

        // ---- his crystal (art/eren_crystal.pak and eren_hard.jpg, made by tools/erencrystal.py and erenhard.py of the Quest version) ----

        private sealed class Piece { internal int Where, Bone, Hit, First, N; internal Vector3 Mid; internal float Grows; }
        private static Piece[] pieces; private static int[] whole, shows; private static Mesh stoneMesh; private static Material stoneLook; private static SkinnedMeshRenderer stone;
        private static readonly float[] grown = new float[3]; private static readonly int[] gone = new int[3];      // left leg, right leg, nape: how far it has grown, and how much is broken off
        private static float flash; private static int saw = -1, sawCuts; private static readonly Leg[] sawLeg = new Leg[2];

        private static bool ReadStone()
        {
            if (stoneMesh != null) return true;
            var b = Forest.Bytes("eren_crystal.pak");
            var t = Forest.Picture("eren_hard.jpg");
            if (b == null || t == null || looks[0] == null) return false;
            using (var r = new BinaryReader(new MemoryStream(b)))
            {
                r.ReadInt32();
                int n = r.ReadInt32();
                var v = new Vector3[n]; var no = new Vector3[n]; var u = new Vector2[n]; var ta = new Vector4[n]; var w = new BoneWeight[n];
                for (int i = 0; i < n; i++)
                {
                    v[i] = V3(r); no[i] = V3(r); u[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); ta[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    var x = new BoneWeight { boneIndex0 = r.ReadByte(), boneIndex1 = r.ReadByte(), boneIndex2 = r.ReadByte(), boneIndex3 = r.ReadByte() };
                    x.weight0 = r.ReadByte() / 255f; x.weight1 = r.ReadByte() / 255f; x.weight2 = r.ReadByte() / 255f; x.weight3 = r.ReadByte() / 255f; BossWeights.Sort(ref x);
                    w[i] = x;
                }
                whole = new int[r.ReadInt32()]; for (int i = 0; i < whole.Length; i++) whole[i] = r.ReadUInt16();
                if (whole.Length % 2 == 1) r.ReadUInt16();
                pieces = new Piece[r.ReadInt32()];
                for (int i = 0; i < pieces.Length; i++) pieces[i] = new Piece { Where = r.ReadInt32(), Bone = r.ReadInt32(), Mid = V3(r), Grows = r.ReadSingle(), Hit = r.ReadInt32(), First = r.ReadInt32(), N = r.ReadInt32() };
                shows = new int[whole.Length];
                stoneLook = new Material(looks[0]) { name = "DoggoLeveling_eren_hard", hideFlags = HideFlags.HideAndDontSave };
                foreach (var p in new[] { "_MainTex", "_BaseMap" }) if (stoneLook.HasProperty(p)) stoneLook.SetTexture(p, t);
                if (stoneLook.HasProperty("_Glossiness")) stoneLook.SetFloat("_Glossiness", 0.68f);
                if (stoneLook.HasProperty("_EmissionMap")) { stoneLook.SetTexture("_EmissionMap", t); stoneLook.SetColor("_EmissionColor", Color.white * 0.14f); stoneLook.EnableKeyword("_EMISSION"); stoneLook.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
                stoneMesh = new Mesh { name = "DoggoLeveling_AttackCrystal", hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = no, uv = u, tangents = ta, boneWeights = w, bindposes = mesh.bindposes };
                stoneMesh.MarkDynamic();
            }
            return true;
        }
        private static void Stone(Transform under)
        {
            if (!ReadStone()) return;
            var o = new GameObject("crystal");
            o.transform.SetParent(under, false);
            stone = o.AddComponent<SkinnedMeshRenderer>();
            stone.bones = bone; stone.rootBone = bone[key[Hips]]; stone.sharedMesh = stoneMesh; stone.sharedMaterial = stoneLook;
            stone.localBounds = new Bounds(Vector3.zero, Vector3.one * 34f);
            stone.updateWhenOffscreen = false; stone.quality = SkinQuality.Bone4;
            stone.enabled = false;
        }
        /// <summary>His crystal grows from his feet up, and breaks off in big parts.</summary>
        private static void Stones(float dt)
        {
            if (stone == null) return;
            bool change = false, any = false;
            for (int k = 0; k < 3; k++)
            {
                bool want = phase == Hardens && act == Roar && ActTime > 0.6f || phase == Firm && (k == 2 || legs[k].Is == Crystal || legs[k].Is == Heals);
                bool slow = want && k < 2 && phase == Firm && legs[k].Is == Heals;       // it comes back bit by bit
                int broken = want && !slow && k < 2 && phase == Firm ? legs[k].Count : 0; float most01 = slow ? Healed(k) * 0.9f : 1f;
                if (!want && grown[k] > 0f) { Bursts(k, gone[k], 3); grown[k] = 0f; gone[k] = 0; change = true; }
                if (want && broken > gone[k]) { if (grown[k] > 0.5f) Bursts(k, gone[k], broken); gone[k] = broken; change = true; }
                else if (want && broken < gone[k]) { gone[k] = broken; change = true; }
                if (want && grown[k] < most01)
                {
                    if (grown[k] == 0f) Sfx.Play("spikes", bone[key[k == 0 ? LLeg : k == 1 ? RLeg : Neck]].position, 1f, 90f, k == 2 ? 1f : 0.7f);
                    float was01 = grown[k];
                    grown[k] = Mathf.Min(most01, grown[k] + dt / 0.9f);
                    change |= (int)(was01 * 14f) != (int)(grown[k] * 14f) || grown[k] >= 1f;
                }
                any |= grown[k] > 0f;
            }
            if (stone.enabled != any) stone.enabled = any;
            if (flash > 0f) { flash = Mathf.Max(0f, flash - dt * 2.5f); if (stoneLook.HasProperty("_EmissionColor")) stoneLook.SetColor("_EmissionColor", Color.white * (0.14f + 0.6f * flash)); }
            if (!change) return;
            foreach (var p in pieces)
            {
                bool on = grown[p.Where] > 0f && p.Grows <= grown[p.Where] && p.Hit >= gone[p.Where];
                if (on) Array.Copy(whole, p.First, shows, p.First, p.N); else Array.Clear(shows, p.First, p.N);
            }
            stoneMesh.SetTriangles(shows, 0, false);
        }
        private static void Bursts(int k, int from, int to)
        {
            var c = bone[key[k == 0 ? LLeg : k == 1 ? RLeg : Neck]].position;
            flash = 1f;
            Sfx.Play("break", c, 1f, 70f, to > 2 ? 0.7f : 1f);
            if (to > 2) Sfx.Play("crash", c, 0.8f, 70f, 1.4f);
            foreach (var p in pieces)
            {
                if (p.Where != k || p.Hit < from || p.Hit >= to || Rolls(100) > 30 + Detail.Much(20)) continue;
                var at = bone[p.Bone].TransformPoint(p.Mid);
                Bits.AddBit("iceshard", at, (at - c).normalized * 7f + UnityEngine.Random.insideUnitSphere * 6f + Vector3.up * 5f, UnityEngine.Random.Range(1f, 1.8f), UnityEngine.Random.Range(0.9f, 2.2f), 0.03f, true);
            }
        }
        /// <summary>His nape breaks: everybody around him is blasted away. Nobody dies of it.</summary>
        private static void Bangs()
        {
            var n = Nape;
            Kit.Burst(1, shown, 1.1f);
            Sfx.Play("blast", n, 1f, 260f, 0.7f); Sfx.Play("bossarrive", shown, 1f, 260f, 1.1f); BigDust(shown);
            for (int i = Detail.Much(40); i > 0; i--) Tongue(n + Ball(1.5f), Ball(26f) + Vector3.up * 10f, UnityEngine.Random.Range(1.6f, 3.4f), UnityEngine.Random.value);
            var pm = PlayerManager.instance;
            if (pm == null || pm.centerEyeAnchor == null) return;
            var me = pm.centerEyeAnchor.transform.position; float d = Vector3.Distance(me, shown);
            if (d > BlastWide) return;
            safeUntil = Mathf.Max(safeUntil, Time.time + 2f);
            Kit.Fling(me, shown, Mathf.Lerp(BlastFar, 18f, d / BlastWide));
        }
        /// <summary>What has changed since I last looked, in words.</summary>
        private static void News()
        {
            if (saw == phase)
            {
                if (phase == One && cuts > sawCuts && cuts < need) Plugin.Show($"His legs: {cuts} of {need}");
                for (int k = 0; k < 2 && phase == Firm; k++)
                    if (legs[k].Is == sawLeg[k].Is && legs[k].Count > sawLeg[k].Count) Plugin.Show(legs[k].Is == Crystal ? $"The crystal cracks! {legs[k].Count} of {Cracks}" : $"His {Side(k)} leg: {legs[k].Count} of {(legs[k].Is == Heals ? Again : need)}");
            }
            if (saw == Firm && phase == Angry) Bangs();
            saw = phase; sawCuts = cuts; sawLeg[0] = legs[0]; sawLeg[1] = legs[1];
        }

        // ---- me ----

        private static void GotMe()
        {
            var pm = PlayerManager.instance;
            if (pm == null || Gym.Inside || StaticVariables.killed || StaticVariables.grabbed || Time.time < safeUntil || !Here) return;
            safeUntil = Time.time + 8f;
            Say(VKill);
            Kit.Kills("The Attack Titan got you", Frost.AttackTitan);
        }

        /// <summary>How far this line is from one of his touch shapes. 0 = it touches.</summary>
        private static float FromCap(Cap c, Vector3 a, Vector3 b, out Vector3 at)
        {
            float best = 1e9f;
            Vector3 p = bone[c.Bone].TransformPoint(c.A), l = bone[c.Bone].TransformPoint(c.B) - p;
            at = p;
            for (int i = 0; i <= 4; i++)
            {
                var s = Vector3.Lerp(a, b, i * 0.25f);
                var on = p + l * Mathf.Clamp01(Vector3.Dot(s - p, l) / Mathf.Max(1e-6f, l.sqrMagnitude));
                float d = Vector3.Distance(s, on) - c.R;
                if (d < best) { best = d; at = on + (s - on).normalized * c.R; }
            }
            return best;
        }

        /// <summary>The wind of a blow, or the wave in the ground: it throws you back.</summary>
        private static void ThrowBack(Vector3 me, Vector3 from, float how) { var away = me - from; away.y = 0f; shoved = away.normalized * how + Vector3.up * how * 0.28f; }

        private static Vector3 Fist(int with) => with == 2 ? (bone[key[LHand]].position + bone[key[RHand]].position) / 2f : bone[key[with == 0 ? LHand : RHand]].position;
        // the rock he tears out of the ground
        private static GameObject rock; private static Vector3 rockFrom, rockWay, rockTo, rockSpin; private static float rockAt = -100f, rockTime;
        private static bool rockFlies;
        private static void Throws(Vector3 from, Vector3 to)
        {
            if (rock == null) rock = Ape.Stone(0, from, RockWide);
            rockTime = Mathf.Clamp(Vector3.Distance(from, to) / 62f, 0.45f, 2.4f);
            rockFrom = from; rockTo = to; rockWay = (to - from) / rockTime + Vector3.up * (7f * rockTime); rockAt = Time.time; rockFlies = true; rockSpin = UnityEngine.Random.onUnitSphere * 260f;
            Sfx.Play("throw", from, 1f, 90f, 0.45f);
        }
        private static void Rock(Vector3 me, bool have, float dt)
        {
            if (!rockFlies)
            {
                bool has = act == Hurl && ActTime > LiftAt && ActTime < ThrowAt + 0.15f;
                if (!has) { if (rock != null) Object.Destroy(rock); rock = null; return; }
                var h = Fist(2) + Vector3.up * 0.6f;
                if (rock == null)
                {
                    rock = Ape.Stone(0, h, RockWide); if (rock == null) return;
                    var g = h; g.y = shown.y; Ape.Torn(g, 0.8f); BigDust(g); Sfx.Play("slabrip", g, 1f, 110f, 0.9f);
                }
                rock.transform.position = h; rock.transform.rotation = Quaternion.Euler(ActTime * 40f, syaw, 15f);
                return;
            }
            float t = Time.time - rockAt, u = Mathf.Min(t, rockTime);
            var p = rockFrom + rockWay * u + Vector3.down * (7f * u * u);
            if (rock != null) { rock.transform.position = p; rock.transform.Rotate(rockSpin * dt, Space.World); }
            if (Rolls(2) == 0) Air.Smoke(p, rockWay * 0.05f, 3.5f, 0.8f, new Color32(0x86, 0x78, 0x68, 0xA0));
            if (have && Vector3.Distance(p, me + Vector3.down * 0.7f) < RockWide * 0.5f + 0.9f) GotMe();
            if (t < rockTime) return;
            rockFlies = false; if (rock != null) Object.Destroy(rock); rock = null;
            Sfx.Play("crash", rockTo, 1f, 90f, 0.95f); BigDust(rockTo); Ape.Torn(rockTo, 0.8f);
            for (int i = 0; i < 12; i++) Bits.AddBit("brock", rockTo + Vector3.up, UnityEngine.Random.insideUnitSphere * 9f + Vector3.up * 8f, 1.6f, UnityEngine.Random.Range(0.4f, 1.4f), 0.05f, true);
            if (Games.Host) Ruins.Smash(rockTo, 6f, 2);
            if (have) { float d = Vector3.Distance(me, rockTo); if (d < 4f) GotMe(); else if (d < 12f) ThrowBack(me, rockTo, 16f); }
        }
        private static void Catches(Vector3 me)
        {
            float t = ActTime;
            var feet = me + Vector3.down * 1.4f;
            if (phase == Coming && Time.time - phaseAt < 3f && Flat(me, shown) < 8f && me.y < shown.y + 24f) { GotMe(); return; }      // the lightning he comes with
            if (Fights && act < 0 && walking && me.y < shown.y + 5f)      // under his feet while he walks
                foreach (int f in new[] { 0, 3 }) if (FromCap(caps[f], me, feet, out _) < 0.1f) { GotMe(); return; }
            if (!Fights || act < Hook) return;
            foreach (var b in Blows)
                if (b.Move == act && t > b.From && t < b.To)
                {
                    float d = Mathf.Min(FromCap(caps[b.A], me, feet, out _), FromCap(caps[b.B], me, feet, out _));
                    if (d < BlowWide + (phase == Two ? 0.3f : 0f)) { GotMe(); return; }
                    if (d < 3.6f && Time.time > shoveAgain) { shoveAgain = Time.time + 0.6f; ThrowBack(me, Vector3.Lerp(shown, bone[key[act == Heel || act == Spin || act == Sweep ? RFoot : RHand]].position, 0.5f), phase == Two ? 20f : 14f); }      // that was close
                }
            if (act == Stomp && t > ShockAt && t < ShockAt + 0.25f && Flat(me, bone[key[RFoot]].position) < ShockWide && feet.y < shown.y + 3f) GotMe();      // the ground shakes
            foreach (var s in Slams)
            {
                if (s.Move != act || t < s.When || t > s.When + 0.2f || feet.y > shown.y + 4f) continue;
                var p = Fist(s.With);
                if (Flat(me, p) < s.Kill) { GotMe(); return; }
                if (Flat(me, p) < s.Wide && Time.time > shoveAgain) { shoveAgain = Time.time + 0.35f; ThrowBack(me, p, s.Wide > 20f ? 30f : 16f); }
            }
            if (act == Hammer && t > HammerAt && t < HammerAt + 0.22f && feet.y < shown.y + 4f)
            {
                var p = (bone[key[LHand]].position + bone[key[RHand]].position) / 2f;
                if (Flat(me, p) < HammerWide) { GotMe(); return; }
                if (Flat(me, p) < (phase == Two ? WaveFire : WaveWide) && Time.time > shoveAgain) { shoveAgain = Time.time + 1f; ThrowBack(me, p, phase == Two ? 30f : 20f); Plugin.Show("The ground shakes!"); }
            }
        }

        /// <summary>What of him is closest to this line: which limb (2 = his nape), how far away (0 = it touches) and where.</summary>
        private static int Closest(Vector3 a, Vector3 b, out float off, out Vector3 at)
        {
            int found = -1;
            off = 1e9f;
            at = a;
            if (bone == null) return -1;
            foreach (var c in caps) { float d = FromCap(c, a, b, out var p) - (c.Limb >= 0 ? 0.25f : 0f); if (d < off) { off = d; found = c.Limb; at = p; } }
            if (off < 1.2f) { var e = Nape; for (int i = 0; i <= 4; i++) if (Vector3.Distance(Vector3.Lerp(a, b, i * 0.25f), e) < 1.4f) { off = 0f; at = e; return 2; } }
            if (phase == Two && off < 1.6f) { var e = BackPoint; for (int i = 0; i <= 4; i++) if (Vector3.Distance(Vector3.Lerp(a, b, i * 0.25f), e) < 2.4f) { off = 0f; at = e; return 3; } }
            return found;
        }

        /// <summary>This part of him can be hurt just now. 0 1 his legs, 2 his nape, 3 his back.</summary>
        private static bool Counts(int limb) => limb == 2 ? NapeOpen : limb == 3 ? BackOpen : (limb == 0 || limb == 1) && !IsDown && (phase == One || phase == Two || phase == Firm && legs[limb].Is != Lame);
        private static string Where() => phase == One || phase == Hardens ? "Cut his legs!" : phase == Firm ? IsDown && !Mends ? "Only the crystal on his nape counts now" : Mends ? "Only his legs and his nape count now" : legs[0].Is == Lame || legs[1].Is == Lame ? $"Only his {Side(legs[0].Is == Lame ? 1 : 0)} leg counts now" : "Only his legs count now" : BackOpen ? "Only his glowing back counts now" : "Cut his legs until he goes down, then his back";
        private static void Hurt(int limb, float amount, Vector3 at, bool blade = false)
        {
            bool leg = limb < 2, hard = phase == Firm && !(limb == 2 && Bare_) && (!leg || legs[limb].Is == Crystal);
            if (hard) { Sfx.Play(amount >= Strong ? "swordclang" : "tink", at, 1f, 12f, (amount >= Strong ? 0.8f : 1f) * UnityEngine.Random.Range(0.85f, 1.15f)); for (int i = 0; i < 4; i++) Bits.AddBit("bspark", at, UnityEngine.Random.insideUnitSphere * 6f + Vector3.up * 2f, 0.5f, 0.25f, 0.02f, true); }
            else Kit.Cut(at, amount);
            life.Struck(root.transform, at, leg ? 12f : 22f);
            if (limb == 2 && Bare_) Plugin.Show($"His nape! {amount:0}");
            else if (limb == 2) { Plugin.Show(amount >= NapeBreaks ? $"{amount:0}! The crystal on his nape breaks!" : $"{amount:0} is not enough. It takes one hit of 1,100 or more"); Bits.Buzz(true, 1f, 0.2f); Bits.Buzz(false, 1f, 0.2f); }
            else if (hard && amount < Strong) { if (Time.time > toldOnly) { toldOnly = Time.time + 2f; Plugin.Show($"{amount:0} is too weak. His crystal needs 1,100 or more"); } }
            else if (limb == 3) { Plugin.Show($"His back! {amount:0}"); for (int i = 0; i < 5; i++) Air.Fire(at, UnityEngine.Random.insideUnitSphere * 5f + Vector3.up * 5f, 1.6f, 0.5f); }
            else if (!blade && !Kit.SpearNow) Plugin.Show($"{amount:0}");
            if (Games.Host) Damage(limb, amount, Me); else Link.SendOwn("eren2", 1, limb, amount, at);
        }

        /// <summary>What of him this line cuts, of all that can be hurt just now. -1: nothing. past: it goes into another part of him, and that does nothing.</summary>
        private static int Hit(Vector3 a, Vector3 b, float reach, out Vector3 at, out bool past)
        {
            int found = -1; float best = reach; at = a; past = false;
            if (bone == null) return -1;
            foreach (var c in caps)
            {
                float d = FromCap(c, a, b, out var p);
                if (d < 0.05f) { if (!past) at = p; past = true; }
                if (phase == Firm && (c.Bone == key[LUpLeg] || c.Bone == key[RUpLeg])) continue;       // the ice is only below his knees
                if (c.Limb != 2 && Counts(c.Limb) && d < best) { best = d; found = c.Limb; at = p; }
            }
            if (Counts(2)) { var e = Nape; for (int i = 0; i <= 4; i++) { var s = Vector3.Lerp(a, b, i * 0.25f); float d = Vector3.Distance(s, e) - 1.5f; if (d < (found == 2 || d <= 0f ? best : Mathf.Min(best, reach))) { best = d; found = 2; at = s; } } }
            if (Counts(3)) { var e = BackPoint; for (int i = 0; i <= 4; i++) { var s = Vector3.Lerp(a, b, i * 0.25f); float d = Vector3.Distance(s, e) - 2.4f; if (d < (found == 3 || d <= 0f ? best : Mathf.Min(best, reach))) { best = d; found = 3; at = s; } } }
            if (found >= 0) past = false;
            return found;
        }
        private static void Past(Vector3 at) { Kit.Dull(at); if (Time.time < toldOnly) return; toldOnly = Time.time + 5f; Plugin.Show(Where()); }
        private static void Blades(PlayerManager pm)
        {
            for (int h = 0; h < 2 && Fights; h++)
            {
                if (!Cuts.Edge(pm, h, out var edge)) continue;
                int limb = Hit(edge[0], edge[4], 0.2f, out var at, out bool past);
                if (limb < 0) { if (past && Cuts.In(Cuts.Who.Past, h)) Past(at); continue; }
                if (!Cuts.In(Cuts.Who.Eren, h)) continue;
                int force = Cuts.Force(h);
                Cuts.Done(pm, h, force, limb == 2 || limb == 3 && true ? Cuts.Weak : Cuts.Armour);
                Hurt(limb, force, at, true);
            }
        }

        /// <summary>My boomerang or thunder spear came by here.</summary>
        /// <summary>A thunder spear went off here: close to his nape it does something, and close to a leg with crystal on it. 600 each time.</summary>
        internal static void Speared(Vector3 p, int amount)
        {
            const float close = 3.4f;
            if (!(Here && Fights) || bone == null) return;
            if (Vector3.Distance(p, Nape) <= close)
            {
                if (Counts(2)) SpearedCrystal(2, p);
                else if (Counts(3)) { Cuts.Done(PlayerManager.instance, 1, amount, 0); Hurt(3, amount, p, true); }       // too hot: his back is right below it
                else Past(p);
                return;
            }
            int leg = -1; float best = close;
            for (int k = 0; k < 2; k++)
            {
                if (phase != Firm || legs[k].Is != Crystal || !Counts(k)) continue;
                Vector3 knee = bone[key[k == 0 ? LLeg : RLeg]].position, way = bone[key[k == 0 ? LFoot : RFoot]].position - knee;
                float d = Vector3.Distance(p, knee + way * Mathf.Clamp01(Vector3.Dot(p - knee, way) / Mathf.Max(0.01f, way.sqrMagnitude)));
                if (d < best) { best = d; leg = k; }
            }
            if (leg >= 0) SpearedCrystal(leg, p);
        }
        private static float napeCracked;
        /// <summary>His crystal takes two spears. The host counts strong hits, so for him one spear is half of those it needs.</summary>
        private static void SpearedCrystal(int limb, Vector3 at)
        {
            Cuts.Done(PlayerManager.instance, 1, 1000, 0);           // the game's own number
            Sfx.Play("swordclang", at, 1f, 20f, 0.7f);
            for (int i = 0; i < 8; i++) Bits.AddBit("bspark", at, UnityEngine.Random.insideUnitSphere * 8f + Vector3.up * 3f, 0.6f, 0.3f, 0.02f, true);
            life.Struck(root.transform, at, limb < 2 ? 12f : 22f);
            int hits = 1;
            if (limb < 2) hits = Mathf.Clamp(Cracks - legs[limb].Count, 1, (Cracks + 1) / 2);
            else if (IsDown && !Mends) { napeCracked = 0f; Plugin.Show("1000! He is down: one spear breaks the crystal on his nape!"); }
            else if (Time.time > napeCracked) { napeCracked = Time.time + 15f; Plugin.Show("1000! The crystal on his nape cracks. One more spear!"); return; }
            else { napeCracked = 0f; Plugin.Show("1000! The crystal on his nape breaks!"); }
            for (int i = 0; i < hits; i++) if (Games.Host) Damage(limb, limb < 2 ? Strong : NapeBreaks, Me); else Link.SendOwn("eren2", 1, limb, limb < 2 ? Strong : NapeBreaks, at);
        }

        internal static void Thrown(Vector3 p, float reach, int amount)
        {
            if (!(Fights) || Time.time < nextThrown) return;
            int limb = Hit(p, p, Mathf.Min(reach, 2.5f), out var at, out bool past);
            if (limb < 0) { if (past || Closest(p, p, out float off, out at) >= -1 && off <= reach) { nextThrown = Time.time + 0.4f; Past(at); } return; }
            nextThrown = Time.time + 0.4f;
            Hurt(limb, amount, at);
        }

        internal static bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found)
        {
            found = Vector3.zero;
            if (!Fights || bone == null) return false;
            float least = 0.8f;
            bool any = false;
            foreach (int k in new[] { Neck, Chest, LLeg, RLeg })
            {
                Vector3 p = k == Neck ? Nape : k == Chest && phase == Two ? BackPoint : bone[key[k]].position, w = p - start;
                if (w.magnitude > far || Vector3.Dot(w.normalized, dir) < least) continue;
                least = Vector3.Dot(w.normalized, dir);
                found = p; any = true;
            }
            return any;
        }

        // when a fist or a foot flies. A: which cue, B: what of him, To: 1 = a great blow
        private static readonly Blow[] Swings =
        {
            new Blow(Hook, 2, RHand, 0.5f, 1f), new Blow(Heel, 2, RFoot, 0.75f, 0f), new Blow(Spin, 2, RFoot, 0.5f, 0f), new Blow(Sweep, 2, LFoot, 0.35f, 0f), new Blow(Jump, 3, RFoot, 1.4f, 1f),
            new Blow(Combo, 2, LHand, 0.25f, 0f), new Blow(Combo, 3, RHand, 0.74f, 0f), new Blow(Combo, 5, LHand, 1.2f, 1f), new Blow(Upper, 2, RHand, 0.5f, 1f), new Blow(Charge, 2, Chest, 0.5f, 1f), new Blow(Hammer, 2, RHand, 0.95f, 1f),
            new Blow(Rapid, 2, LHand, 0.3f, 0f), new Blow(Rapid, 3, RHand, 0.6f, 0f), new Blow(Rapid, 5, LHand, 0.88f, 0f), new Blow(Rapid, 6, RHand, 1.16f, 0f), new Blow(Rapid, 7, LHand, 1.44f, 0f), new Blow(Rapid, 8, RHand, 2.3f, 1f),
            new Blow(Pound, 2, RHand, 0.48f, 0f), new Blow(Pound, 3, LHand, 0.84f, 0f), new Blow(Pound, 5, RHand, 1.14f, 0f), new Blow(Pound, 6, LHand, 1.42f, 0f), new Blow(Pound, 7, RHand, 1.68f, 0f), new Blow(Pound, 8, RHand, 2.26f, 1f),
            new Blow(Leap, 2, Chest, 0.45f, 1f), new Blow(Leap, 3, RHand, 1.08f, 1f), new Blow(Bite, 2, Chest, 0.3f, 1f), new Blow(Backfist, 2, RHand, 0.34f, 0f), new Blow(Backfist, 3, LHand, 1.1f, 1f)
        };
        private static readonly int[] FlameFrom = { LHand, RHand, Chest, RHand, LHand, Head, LFore, RFore, LUpLeg, RUpLeg };

        /// <summary>His skin, or the burning one. It glows like coals, more and less.</summary>
        private static void Dress()
        {
            bool want = burn > 0.5f;
            if (skin == null) return;
            if (want != burning)
            {
                burning = want;
                skin.sharedMaterials = new[] { looks[want ? 3 : 0], looks[want ? 4 : 1], looks[2] };
                looks[2].color = want ? new Color(1.15f, 0.95f, 0.88f) : Color.white;
            }
            if (!burning) return;
            float g = 1.25f + 0.25f * Mathf.Sin(Time.time * 5f) + (act == Overheat ? 0.45f : 0f) + (act == Roar ? 0.4f : 0f);
            for (int i = 3; i < 5; i++) if (looks[i].HasProperty("_EmissionColor")) looks[i].SetColor("_EmissionColor", new Color(1.7f * g, 1.2f * g, 0.85f * g));
        }

        private static float curl; private static Vector3 fireWas;
        private static Vector3 Ball(float r) => UnityEngine.Random.insideUnitSphere * r;
        /// <summary>One tongue of a real fire: bright and small where it starts, then orange, thinner and redder as it climbs, and smoke and sparks out of its top.</summary>
        private static void Tongue(Vector3 p, Vector3 way, float size, float heat)
        {
            float live = UnityEngine.Random.Range(0.32f, 0.6f);
            Air.Add(Air.Flame + Rolls(2), true, p, way, live, size, size * 0.3f, 0f, 0.9f, -5f, heat > 0.66f ? new Color32(0xFF, 0xD0, 0x80, 0xF0) : heat > 0.33f ? new Color32(0xFF, 0x98, 0x3A, 0xE8) : new Color32(0xF8, 0x54, 0x18, 0xC8));
            if (Rolls(3) == 0) Air.Add(Air.Glow, true, p, way * 0.6f, live * 0.8f, size * 2.6f, size * 1.2f, 0f, 1f, -5f, new Color32(0xFF, 0x5A, 0x14, 0x48));
            if (Rolls(5) == 0) Air.Add(Air.Star, true, p, way + Ball(3.5f) + Vector3.up * 3f, UnityEngine.Random.Range(0.8f, 1.7f), 0.2f, 0.03f, 6f, 0.7f, -1.5f, new Color32(0xFF, 0xB0, 0x48, 0xFF));
            if (Rolls(6) == 0) Air.Smoke(p + Vector3.up * size * 1.6f, way * 0.7f + Vector3.up * 2.5f, size * 2.2f, 1.5f, new Color32(0x2C, 0x28, 0x26, 0x70));
        }
        /// <summary>The fire out of his nape and over his shoulders, on his fists and forearms, and a great one out of his back when that is open. It bends behind him when he moves.</summary>
        private static void Flames()
        {
            if (burn < 0.5f || Time.time < nextFlame) return;
            nextFlame = Time.time + 0.03f;
            curl += 0.03f;
            var neck = Nape; var back = -Ahead(syaw); var moves = Vector3.ClampMagnitude((neck - fireWas) / Mathf.Max(0.03f, Time.deltaTime), 30f); fireWas = neck;
            var wind = /* it goes with him, a little late: that bends it */ moves * 0.62f; float breath = 0.85f + 0.25f * Mathf.Sin(curl * 2.1f) + 0.12f * Mathf.Sin(curl * 7.3f);
            var across = Vector3.Cross(Vector3.up, back);
            for (int i = Detail.Much(4); i > 0; i--)                 // a line of fire from shoulder to shoulder, highest over his nape
            {
                float x = UnityEngine.Random.Range(-1f, 1f); x *= Mathf.Abs(x); float mid = 1f - Mathf.Abs(x);
                float h = UnityEngine.Random.value; h *= h;          // most of it starts low; what starts higher is thinner and redder
                var p = neck + across * (x * 2.3f) + Vector3.up * (h * 4f * mid * breath - Mathf.Abs(x) * 0.9f) + back * (h * 1.2f) - wind * (h * 0.12f) + Ball(0.25f);
                var way = Vector3.up * (2.2f + 3f * mid) * breath + back * (1.6f + mid) + across * Mathf.Sin(curl * 3.7f + x * 4f) * 1.3f + wind;
                Tongue(p, way, (2.4f + 3.4f * mid) * (1f - 0.5f * h) * breath * UnityEngine.Random.Range(0.75f, 1.2f), 1f - h * 1.1f - 0.3f * Mathf.Abs(x) + UnityEngine.Random.Range(-0.3f, 0.1f));
            }
            Air.Add(Air.Glow, true, neck + Vector3.up * 1.1f + back * 0.5f, wind * 0.4f, 0.16f, 5.4f * breath, 4.4f, 0f, 0f, 0f, new Color32(0xFF, 0x62, 0x16, 0x38));      // the light in the middle of it
            int w = FlameFrom[flameTurn++ % FlameFrom.Length]; bool fist = w == LHand || w == RHand;
            if (fist && Rolls(3) == 0) Tongue(bone[key[w]].position + Ball(fist ? 0.7f : 1.3f), Vector3.up * UnityEngine.Random.Range(2.5f, 5f) + Ball(0.8f) + wind, fist ? UnityEngine.Random.Range(1.4f, 2.2f) : UnityEngine.Random.Range(0.8f, 1.4f), UnityEngine.Random.Range(0.1f, 0.8f));
            if (!BackOpen) return;
            var b = BackPoint;
            for (int i = Detail.Much(3); i > 0; i--) Tongue(b + Ball(0.6f), Vector3.up * UnityEngine.Random.Range(6f, 10f) + Ball(1.6f), UnityEngine.Random.Range(2.4f, 3.8f), UnityEngine.Random.Range(0.3f, 1f));
            Air.Add(Air.Glow, true, b, Vector3.zero, 0.14f, 4.2f + 0.7f * Mathf.Sin(Time.time * 9f), 3.6f, 0f, 0f, 0f, new Color32(0xFF, 0xC8, 0x78, 0x90));
        }

        // ---- every frame ----

        internal static void Tick()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (phase == Off || dt <= 0f) return;
            if (!PhotonNetwork.InRoom) { Remove(); return; }
            if (Games.Host && Here) Lead(dt); else if (Here && Time.time - heard > 12f) { Remove(); return; }
            if (phase == Over && (passage.Going ? passage.Gone : Time.time - phaseAt > 10f)) { Remove(); return; }
            if (!Build()) return;
            var pm = PlayerManager.instance;
            bool have = pm != null && pm.centerEyeAnchor != null;
            float k = 1f - Mathf.Exp(-10f * dt);
            if (Vector3.Distance(shown, pos) > 60f) shown = pos;
            shown = Vector3.Lerp(shown, pos, k);
            syaw = Mathf.LerpAngle(syaw, yaw, k);
            if (phase == Coming && passage.New) { if (Time.time - phaseAt < 1.5f) passage.Come(shown); }
            float over = phase == Over && !passage.Going ? Time.time - phaseAt : -1f;
            root.transform.SetPositionAndRotation(shown + Vector3.down * passage.Sinks(over, 10f), Quaternion.Euler(0f, syaw, 0f));
            root.transform.localScale = Vector3.one * passage.Size(over, 10f);
            passage.Steam(bone, shown, over, 10f);
            Pose(dt);
            life.Move(root.transform, bone, parent, restTurn, key[Chest], key[Neck], key[Head], Eyes_(), act < 0 || act == Guard || act >= Hook && act <= Stomp && ActTime < 0.6f || act == Charge && ActTime < 0.5f ? 1f : 0f, act < 0 ? phase == Two ? 2f : 1f : 0.25f, phase == Two ? 0.7f : 1.1f, dt);
            if (!passage.Going) burn = Mathf.MoveTowards(burn, phase == Two || phase == Over || phase == Angry && act == Roar && ActTime > Ignites ? 1f : 0f, dt * 3f);
            Dress();
            if (shoved.magnitude > 0.5f && have && !Gym.Inside) { Bits.Push(shoved * dt); shoved *= Mathf.Exp(-3.2f * dt); } else shoved = Vector3.zero;
            if (act == Roar && phase != Hardens && Cue(0, 0f))                           // he comes with lightning around him, and gets angry with it
            {
                mouthpiece.minDistance = 100f;
                Sound("rumble", 1f, 0.7f);
                Sound("blast", 1f, 0.6f);
                if (phase != Coming && Ape.Fx("Lightning", shown + Vector3.up * 0.03f, 4f, 8f) == null) Bits.AddBit("bolt", shown, Vector3.zero, 0.4f, 3.5f, 0.1f, false);
            }
            if (act == Roar && Cue(1, 0.95f)) Speaks(VRoar);        // his head goes back and his mouth opens with it
            Stones(dt);
            News();
            var chest = bone[key[Chest]].position;
            if (act == Roar && phase == Angry && Cue(4, Ignites))    // he catches fire
            {
                Sfx.Play("ignite", chest, 1f, 200f, 0.6f); Sfx.Play("flame", chest, 1f, 200f, 0.6f); Sfx.Play("blast", shown, 1f, 200f, 0.8f);
                BigDust(shown);
                for (int i = 0; i < 46; i++) Tongue(chest + Ball(3f), Ball(18f) + Vector3.up * 9f, UnityEngine.Random.Range(1.2f, 2.8f), UnityEngine.Random.value);
                if (have && Flat(pm.centerEyeAnchor.transform.position, shown) < 30f) Kit.Fling(pm.centerEyeAnchor.transform.position, shown, 26f);
            }
            if (act != Roar && mouthpiece.minDistance > 50f) mouthpiece.minDistance = 10f;
            Vector3 foot = bone[key[RFoot]].position;
            if (act == Stomp && Cue(2, ShockAt)) { Sound("slam", 1f, 0.9f); BigDust(foot); }
            if (act == Jump && Cue(2, 2.15f)) { Sound("slam", 1f, 0.8f); BigDust(shown); }
            foreach (var w in Swings) if (act == w.Move && Cue(w.A, w.From)) { var p = bone[key[w.B]].position; Sfx.Play("throw", p, 1f, 50f, w.To > 0f ? 0.5f : 0.7f); if (phase == Two) Sfx.Play("flame", p, 0.7f, 50f, 1.3f); }
            for (int i = 0; i < Slams.Length; i++)
            {
                var s = Slams[i];
                if (s.Move != act || !Cue(10 + i % 7, s.When)) continue;
                bool great = s.Wide > 20f; var p = Fist(s.With); p.y = shown.y;
                Sound("slam", great ? 1f : 0.8f, great ? 0.75f : 1f); if (great) Sfx.Play("quake", p, 1f, 90f, 0.9f); BigDust(p); Ape.Torn(p, great ? 1.1f : 0.6f);
                for (int n = 0; n < (great ? 14 : 5); n++) Bits.AddBit("brock", p + Vector3.up * 0.4f, UnityEngine.Random.insideUnitSphere * 9f + Vector3.up * (great ? 11f : 7f), 1.6f, UnityEngine.Random.Range(0.3f, 0.9f), 0.05f, true);
                if (Games.Host) Ruins.Smash(p + Vector3.up * 2f, great ? 7f : 4f, 2);
            }
            if (act == Bite && Cue(9, 0.64f)) Sfx.Play("bite", bone[key[Head]].position, 1f, 50f, 0.8f);
            if (act == Hurl && Games.Host && Cue(9, ThrowAt))
            {
                var to = Place(target, out var h) ? h + Vector3.down * 0.7f : shown + Ahead(yaw) * 60f; var from = Fist(2);
                Link.SendOwn("eren2", 4, from, to); Throws(from, to);
            }
            if (act == Hammer && Cue(9, HammerAt))
            {
                var p = (bone[key[LHand]].position + bone[key[RHand]].position) / 2f; p.y = shown.y;
                Sound("slam", 1f, 0.75f); Sfx.Play("quake", p, 1f, 90f, 0.9f); BigDust(p); Ape.Torn(p, 0.9f);
                for (int i = 0; i < 14; i++) Bits.AddBit("brock", p + Vector3.up * 0.4f, UnityEngine.Random.insideUnitSphere * 9f + Vector3.up * 10f, 1.6f, UnityEngine.Random.Range(0.3f, 0.9f), 0.05f, true);
                if (phase == Two) for (int i = 0; i < 26; i++) { var d = Ahead(UnityEngine.Random.Range(0f, 360f)); Tongue(p + d * 2f + Vector3.up * 0.6f, d * UnityEngine.Random.Range(14f, 26f) + Vector3.up * 1.5f, UnityEngine.Random.Range(1.4f, 2.6f), UnityEngine.Random.value); }
            }
            if (act == Rapid && Cue(9, 2.6f) || act == Charge && Cue(9, 1.45f)) { Sound("slam", 0.9f, 0.95f); BigDust(act == Rapid ? bone[key[RHand]].position : foot); }
            if (act == Overheat && Cue(9, 1.15f)) { Sound("slam", 0.9f, 0.8f); BigDust(shown); Sfx.Play("sizzle", BackPoint, 1f, 120f, 0.5f); }
            if (act == Downed && Cue(3, 1.6f)) { Sound("slam", 0.7f, 1f); BigDust(shown); }
            Flames();
            if (act == Downed && Cue(2, 2.4f)) { Sound("slam", 1f, 0.7f); BigDust(shown); }
            if (act == Killed && Cue(2, 2.5f)) { Sound("slam", 1f, 0.6f); BigDust(bone[key[Hips]].position); }
            if (Time.time > nextSteam && (phase == Over || IsDown || act == Roar || phase == Two))      // steam: all over him when he is beaten, out of his nape when it is open
            {
                nextSteam = Time.time + (phase == Over ? 0.12f : IsDown ? 0.15f : act == Roar ? 0.1f : 0.5f);
                Bits.AddBit("bfluff", (act == Overheat ? BackPoint : IsDown ? bone[key[Rolls(2) == 0 ? LLeg : RLeg]].position : bone[key[phase == Over && Rolls(2) == 0 ? Hips : Chest]].position) + UnityEngine.Random.insideUnitSphere * (IsDown ? 0.6f : 4f), Vector3.up * 5f, 2f, 1.6f, 3.5f, false);
            }
            Rock(have ? pm.centerEyeAnchor.transform.position : Vector3.zero, have && !Gym.Inside, dt);
            if (phase == Off) return;
            says.Follow(bone[key[Head]].position);
            if (!Here || !have || Gym.Inside) return;
            Catches(pm.centerEyeAnchor.transform.position);
            if (root != null) Blades(pm);
        }
    }
}
