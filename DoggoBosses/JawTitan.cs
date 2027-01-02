// The Jaw Titan: one boss, two titans. The host picks in the menu who comes: Porco or Falco. The models are by HiGuys920 (Sketchfab, licence CC BY 4.0, "AoT 4 - Porco Galliard
// Jaw Titan" and "AoT 4 - Falco Jaw Titan"), with a new skeleton, mouth, pictures and moves made for this mod.
// Porco: small and fast, on all fours. He bites and claws, jumps onto trees and walls and leaps at you from there. His mask is too hard to cut. Cut him while he hangs or flies, and he
// falls. Falco: circles in the air, dives with his claws first and blows you away. Cut him, his wings most of all, and he crashes. Both: only the nape counts, while he lies there.
// The same numbers and messages as jaw.c of the Quest version: change them only in both. The host moves him and counts. Every player's own game says whether he got that player.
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
    internal static class Jaw
    {
        internal const string Name = "Jaw Titan", Stat = "jaw", Credit = "Jaw Titan: both models by HiGuys920 on Sketchfab, licence CC BY 4.0. Changed: new skeleton, mouth, pictures and moves, fewer triangles.";
        internal const int Porco = 0, Falco = 1;
        internal static readonly string[] Who = { "Porco", "Falco" };
        // the moves, in the order of the packs
        private const int Rest = 0, Guard = 1, Walk = 2, Run = 3, Killed = 16, Down = 15, Moves_ = 21;
        private const int Cling = 4, Climb = 5, Leap = 6, Air = 7, Land = 8, Bite = 9, ClawL = 10, ClawR = 11, Flurry = 12, Pounce = 13, Roar = 14, Shield = 17, SwingL = 18, SwingR = 19 /* that hand holds on to what he goes around */, AirBite = 20;
        private const int Fly = 3, Glide = 4, Hover = 5, TakeOff = 6, FLand = 7, Dive = 8, Talons = 9, Screech = 10, Gust = 11, Claw = 12, FBite = 13, Falling = 14;
        private const int Off = 0, Coming = 1, Fight = 2, Over = 3;
        private const int Ground = 0, Path = 1, Hangs = 2, Flies = 3;       // where he is
        private const int PLeap = 0, PAttack = 1, PFall = 2, PUp = 3, PLand = 4, PThrough = 5 /* Porco: he bites in the middle of it */;       // what kind of way through the air
        private const int VRoar = 0, VHurt = 1, VKill = 2, VGrowl = 3;
        // ---- the numbers, the same as in jaw.c ----
        private const float Health = 4000f, WornPorco = 2500f, WornFalco = 2200f, Knock = 300f /* such a cut takes Porco out of the air */, NapeFrom = 1.5f, NapeTo = 8f, Safe_ = 5f, Forgets = 260f;
        private static readonly float[][] Lasts =
        {
            new[] { 0f, 0f, 0f, 0f, 0f, 0f, 0.7f, 0f, 0.6f, 1.1f, 1f, 1f, 2.6f, 1.25f, 3f, 10f, 1e9f, 0f, 0f, 0f, 0f },
            new[] { 0f, 0f, 0f, 0f, 0f, 0f, 1.2f, 1.2f, 0f, 1.2f, 2.5f, 2.4f, 1.6f, 1.1f, 0f, 10f, 1e9f, 0f, 0f, 0f, 0f }
        };
        // when a blow gets you: the move, what of him (key bones), from when to when, how close
        private struct Blow { internal int Kind, Move, With; internal float From, To, Wide; internal Blow(int k, int m, int w, float f, float t, float d) { Kind = k; Move = m; With = w; From = f; To = t; Wide = d; } }
        private static readonly Blow[] Blows =
        {
            new Blow(0, Bite, Head, 0.34f, 0.5f, 1.8f), new Blow(0, ClawL, LHand, 0.36f, 0.54f, 1.8f), new Blow(0, ClawR, RHand, 0.36f, 0.54f, 1.8f), new Blow(0, Flurry, RHand, 0.42f, 0.58f, 1.8f), new Blow(0, Flurry, LHand, 0.7f, 0.86f, 1.8f), new Blow(0, Flurry, RHand, 0.98f, 1.14f, 1.8f), new Blow(0, Flurry, LHand, 1.26f, 1.42f, 1.8f),
            new Blow(0, Flurry, Head, 1.76f, 1.92f, 1.8f), new Blow(0, Pounce, LHand, 0.14f, 0.44f, 1.8f), new Blow(0, Pounce, RHand, 0.14f, 0.44f, 1.8f), new Blow(0, Pounce, Head, 0.28f, 0.5f, 2.3f), new Blow(0, Pounce, Head, 0.7f, 0.86f, 1.9f),
            new Blow(1, Claw, RHand, 0.37f, 0.55f, 1.8f), new Blow(1, Claw, LHand, 0.86f, 1.04f, 1.8f), new Blow(1, FBite, Head, 0.36f, 0.56f, 2.2f)
        };
        private static readonly Kit.Voice[] voices = { new Kit.Voice("porroar|porhurt1,porhurt2,porhurt3|porkill|porgrowl1,porgrowl2", new[] { 1f, 0.85f, 0.95f, 1f }, new[] { 1f, 1f, 1f, 1f }), new Kit.Voice("falroar|falhurt1,falhurt2,falhurt3|falkill|falcall1,falcall2", new[] { 1f, 0.85f, 0.95f, 0.9f }, new[] { 1f, 1f, 1f, 1f }) };
        private static Kit.Voice says => voices[kind];

        // ---- what is in the packs ----
        private sealed class Move { internal int Frames; internal float Ends; internal bool Loop; internal Vector3[] Hip; internal Vector2[] Goes; internal Quaternion[] Turn; }
        private sealed class Cap { internal int Bone, Limb; internal Vector3 A, B; internal float R; }
        private const int Parts = 3;                                 // body, face, hair
        private const int Hips = 0, Head = 1, LFore = 4, RFore = 5, LHand = 6, RHand = 7, LUpLeg = 8, RUpLeg = 9, LLeg = 10, RLeg = 11, LFoot = 12, RFoot = 13, Chest = 14, Neck = 15;
        private static int bones; private static int[] parent, key; private static Vector3[] restAt; private static Quaternion[] restTurn;
        private static Cap[] caps; private static Vector3 napeAt; private static Move[] moves; private static float fps; private static Mesh mesh;
        private static int had = -1;

        private static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static bool Read()
        {
            if (had == kind) return true;                            // the pack of the one who is here
            if (mesh != null) { Object.Destroy(mesh); mesh = null; }
            had = -1;
            var b = Forest.Bytes(kind == Porco ? "porco.pak" : "falco.pak");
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
                mesh = new Mesh { name = "DoggoLeveling_JawTitan", hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = no, uv = u, tangents = ta, boneWeights = w, bindposes = bind, subMeshCount = Parts };
                for (int k = 0; k < Parts; k++) { var t = new int[r.ReadInt32()]; for (int i = 0; i < t.Length; i++) t[i] = r.ReadUInt16(); if (t.Length % 2 == 1) r.ReadUInt16(); mesh.SetTriangles(t, k); }
            }
            had = kind;
            return true;
        }

        private static readonly Material[][] looks = { new Material[Parts], new Material[Parts] };
        private static readonly string[] Pictures = { "body", "face", "hair" };
        private static bool Painted()
        {
            string who = kind == Porco ? "porco_" : "falco_";
            for (int i = 0; i < Parts; i++)
            {
                if (looks[kind][i] != null) continue;
                var t = Forest.Picture(who + Pictures[i] + ".jpg");
                if (t == null) return false;
                var sh = Shader.Find("Standard");
                var like = sh == null ? Gym.Paint("FFFFFF") : null;
                if (sh == null && like == null) return false;
                var m = sh != null ? new Material(sh) : new Material(like);
                m.name = "DoggoLeveling_" + who + Pictures[i]; m.hideFlags = HideFlags.HideAndDontSave;
                foreach (var p in new[] { "_MainTex", "_BaseMap" }) if (m.HasProperty(p)) m.SetTexture(p, t);
                foreach (var p in new[] { "_Color", "_BaseColor" }) if (m.HasProperty(p)) m.SetColor(p, Color.white);
                if (sh != null)
                {
                    var b = Forest.Picture(who + Pictures[i] + "_n.jpg");
                    if (b != null && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", b); m.EnableKeyword("_NORMALMAP"); }
                    m.SetFloat("_Glossiness", i == 2 ? 0.15f : 0.35f); m.SetFloat("_Metallic", 0f);
                }
                looks[kind][i] = m;
            }
            return true;
        }

        // ---- how it stands ----
        private static BepInEx.Configuration.ConfigEntry<int> pick;
        internal static void Init() => pick = Plugin.Cfg.Bind("Bosses", "JawTitan", 0, "Who comes as the Jaw Titan: 0 Porco, 1 Falco.");
        /// <summary>Who comes next: the host's choice in the menu.</summary>
        internal static int Picked { get => Mathf.Clamp(pick.Value, 0, 1); set => pick.Value = value; }
        private static int kind, phase, act = -1, flags, target = -1, cues, mode, way, attacks;
        private static float phaseAt, actAt, health, most, part01, worn, yaw, heard, nextSend, nextFull, quiet, nextAttack, nextTarget, nextTrick, nextWay, lastHurt, safeFrom, nextGrunt, wayAt, wayFor, landsAt, hangsTo, turnAround = 1f;
        private static Vector3 pos, home, roam, wa, wc, wb;          // wa wc wb: the curve he flies along. Everyone goes along it by his own clock
        private static bool hunting, leads, soon; private static int angryAt; private static float angryUntil;
        private const int Walks = 1, Runs = 2, Wild = 4, Hovers = 8;
        // what I see
        private static GameObject root; private static Transform[] bone;
        private static Vector3 shown, hipWas, hipNow, shoved; private static float syaw, goes, bitten, moveTime, blendAt, blendFor, oldTime, safeUntil, nextThrown, shoveAgain, toldOnly, nextStep, nextWind;
        private static int playing = -1, before = -1;
        private static Quaternion[] was, now;

        internal static bool Here => phase > Off && phase < Over;
        internal static Vector3 At => shown;
        internal static float Left01 => phase == Coming ? 1f : part01;
        internal static bool Is(Collider c) => root != null && c != null && c.transform.IsChildOf(root.transform);
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        private static bool IsDown => act == Down;
        private static bool Mad => part01 < 0.5f;
        private static float ActTime => Time.time - actAt;
        private static bool NapeOpen => phase == Fight && IsDown && ActTime > NapeFrom && ActTime < NapeTo;
        /// <summary>The normal one is slower, waits longer, growls before he leaps and leaps to where you are, not to where you will be.</summary>
        private static bool Hard => Frost.HardOf(Frost.JawTitan);
        private static float Quick => (Hard ? 1f : 0.85f) * (Mad ? 1.25f : 1f);
        private static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        private static Vector3 Ahead(float y) => Quaternion.Euler(0f, y, 0f) * Vector3.forward;
        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private static Vector3 Nape => bone[key[Neck]].TransformPoint(napeAt);
        private static Vector3 Curve(float u) => Vector3.Lerp(Vector3.Lerp(wa, wc, u), Vector3.Lerp(wc, wb, u), u);
        private static float Along => Mathf.Clamp01((Time.time - wayAt) / Mathf.Max(0.05f, wayFor));
        private static string He => "The Jaw Titan";

        private static readonly Kit.Passage passage = new Kit.Passage(2);
        private static readonly Kit.Life life = new Kit.Life();
        internal static void Clear() { life.Clear(); passage.Clear(); phase = Off; act = playing = -1; flags = mode = 0; root = null; bone = null; leads = hunting = false; shoved = Vector3.zero; }
        private static void Remove()
        {
            if (root != null) Object.Destroy(root);
            says.Stop();
            Clear();
            quiet = Time.time + 2f;
        }

        internal static string Status()
        {
            if (phase == Coming) return $"The Jaw Titan ({Who[kind]}) is coming!";
            if (phase != Fight) return "He is not here.";
            string h = $"Jaw Titan ({Who[kind]}): his nape {Mathf.CeilToInt(100f * part01)}%. ";
            if (IsDown) return h + "He is down! Cut his nape!";
            if (kind == Porco) return h + (mode == Ground ? "Cut his arms and legs. His mask is too hard." : "Cut him now, and he falls!");
            return h + (mode == Ground ? "He is on the ground. Cut his wings and legs!" : "Cut his wings, and he crashes.");
        }

        // ---- the menu ----

        internal static void Summon(Vector3 where)
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null || Time.time < quiet) { Plugin.Say("Not now. Try again in a moment", true); return; }
            Remove();
            kind = Picked;
            if (!Read() || !Painted()) { Plugin.Say("Not ready yet. Try again in a moment", true); return; }
            quiet = 0f; leads = true;
            home = pos = shown = where;
            var stand = pm.bossSpawn != null ? pm.bossSpawn : pm.armouredSpawn;
            yaw = syaw = stand != null ? stand.eulerAngles.y : 180f;
            Ways.Who = 5; Ways.Clear();
            most = health = Health * Frost.Size(Frost.JawTitan);
            part01 = 1f; worn = 0f; target = -1; lastHurt = -100f; nextWay = safeFrom = 0f; attacks = 0; angryUntil = 0f;
            nextAttack = nextTrick = Time.time + 5f;
            Next(Coming); mode = Ground;
            Do(kind == Porco ? Roar : Screech);
            Tell(true);
            Link.Announce($"Lightning! The Jaw Titan is here: {Who[kind]}!");
        }
        internal static void Dismiss() { if (!Games.Host || phase == Off) return; Link.SendOwn("jaw", 2, 0); Escapes(); }
        private static void Escapes() { if (!Here || root == null) { Remove(); return; } Plugin.Show("The Jaw Titan is leaving!"); if (mode == Path) { mode = Ground; pos = shown; pos.y = Frost.Ground(pos, pos.y); } phase = Over; phaseAt = Time.time; act = -1; flags = 0; leads = false; passage.Go(shown); }
        internal static void Weaken(int percent)
        {
            if (!Games.Host || phase != Fight) { Plugin.Say("Not now: he can't be hurt", true); return; }
            health = Mathf.Max(1f, health * (100 - Mathf.Clamp(percent, 0, 99)) / 100f);
            part01 = health / most; soon = true;
            Plugin.Say($"The Jaw Titan lost {percent}% of his health");
        }

        // ---- the host ----

        private static void Next(int to) { phase = to; phaseAt = Time.time; soon = true; }
        private static void Do(int what) { act = what; actAt = Time.time; cues = 0; soon = true; }
        private static void Say(int what) { Link.SendOwn("jaw", 3, what); Speaks(what); }
        private static int Rolls(int n) => UnityEngine.Random.Range(0, n);
        private static void Tell(bool sure)
        {
            float t = Time.time;
            soon = false; nextSend = t + 0.125f; heard = t;
            var f = new[] { kind, phase, pos.x, pos.y, pos.z, yaw, act, act >= 0 ? t - actAt : 0f, part01, flags, hunting ? target : -1, mode, way, wa.x, wa.y, wa.z, wc.x, wc.y, wc.z, wb.x, wb.y, wb.z, t - wayAt, wayFor, worn, t - phaseAt, most };
            if (sure) Link.SendOwn("jaw", 0, f); else Link.SendFast("jaw", 0, f);
        }

        private static void Go(int what, Vector3 to, Vector3 bend, float seconds)
        {
            mode = Path; way = what; wa = pos; wc = bend; wb = to; wayAt = Time.time; wayFor = seconds; act = -1; cues = 0;
            var d = to - pos; if (new Vector2(d.x, d.z).magnitude > 1f) yaw = YawOf(d);
            Tell(true);
        }
        /// <summary>A jump from here to there, over the middle.</summary>
        private static void Jump(int what, Vector3 to, float speed) { float far = Vector3.Distance(pos, to); Go(what, to, (pos + to) / 2f + Vector3.up * Mathf.Clamp(far * 0.35f, 4f, 16f), Mathf.Clamp(far / speed, 0.6f, 2.2f)); }
        /// <summary>Something that stands there between these two places. Players, titans and stones that fly do not count.</summary>
        private static bool Wall(Vector3 a, Vector3 b) { var d = b - a; return Physics.Raycast(a, d.normalized, out var h, d.magnitude, ~0, QueryTriggerInteraction.Ignore) && h.collider.attachedRigidbody == null && h.collider.GetComponentInParent<Rigidbody>() == null && !(h.collider is CharacterController); }
        /// <summary>He fits through on this curve: his middle and both his sides. until: how much of it, because at the end there may be the trunk he goes to.</summary>
        private static bool Fits(Vector3 a, Vector3 c, Vector3 b, float until)
        {
            var side = Vector3.Cross(Vector3.up, b - a); side.y = 0f; side = side.sqrMagnitude < 0.01f ? Vector3.right : side.normalized;
            float wide = kind == Porco ? 1.3f : 3.2f;
            for (int s = -1; s <= 1; s++)
            {
                var was_ = a + side * (s * wide * 0.4f) + Vector3.up * 2.6f;
                for (int i = 1; i <= 6; i++)
                {
                    float u = until * i / 6f;
                    var p = Vector3.Lerp(Vector3.Lerp(a, c, u), Vector3.Lerp(c, b, u), u) + side * (s * wide) + Vector3.up * 2.6f;
                    if (Wall(was_, p)) return false;
                    was_ = p;
                }
            }
            return true;
        }
        /// <summary>A free way from here to there: over the middle, higher, or around what stands there, on this side or on that.</summary>
        private static bool FreeWay(Vector3 a, Vector3 b, float until, out Vector3 bend)
        {
            float far = Vector3.Distance(a, b); var m = (a + b) / 2f;
            var side = Vector3.Cross(Vector3.up, b - a); side.y = 0f; side = side.sqrMagnitude < 0.01f ? Vector3.right : side.normalized;
            float up = Mathf.Clamp(far * 0.3f, 3f, 13f); int s = Rolls(2) * 2 - 1;
            bend = m + Vector3.up * up;
            if (Fits(a, bend, b, until)) return true;
            for (int i = 0; i < 4; i++) { bend = m + side * (s * (i % 2 == 0 ? 1f : -1f) * Mathf.Clamp(far * (i < 2 ? 0.45f : 0.85f), 7f, 34f)) + Vector3.up * up * 0.8f; if (Fits(a, bend, b, until)) return true; }
            bend = m + Vector3.up * (up + 14f);
            return Fits(a, bend, b, until);
        }
        // whom he looks at, and how that one moves: he leaps to where you will be
        private static int seen_ = -1; private static Vector3 seenAt, seenGoes; private static float seenWhen;
        private static void Watch(Vector3 head)
        {
            float t = Time.time, d = t - seenWhen;
            if (seen_ != target || d > 1f) { seen_ = target; seenGoes = Vector3.zero; seenAt = head; seenWhen = t; return; }
            if (d < 0.1f) return;
            seenGoes = Vector3.Lerp(seenGoes, Vector3.ClampMagnitude((head - seenAt) / d, 30f), 0.4f); seenAt = head; seenWhen = t;
        }
        /// <summary>At somebody. Porco comes down right in front of him and bites as he lands, or bites on the way if he is up in the air. Falco goes through with his claws. False: there is no free way.</summary>
        private static bool Attack(Vector3 head, float speed)
        {
            float soon_ = Mathf.Clamp(Vector3.Distance(pos, head) / speed, 0f, 1.2f);
            var at = head + new Vector3(seenGoes.x, seenGoes.y * 0.4f, seenGoes.z) * (soon_ * (Hard ? 0.6f : 0f)) + Vector3.down * 0.4f;
            var dir = at - pos; dir.y = 0f; dir = dir.sqrMagnitude < 1f ? Ahead(yaw) : dir.normalized;
            if (kind == Porco)
            {
                var stands = at - dir * 3.75f; float floor = Frost.Ground(new Vector3(stands.x, at.y + 1f, stands.z), at.y - 1.2f);
                if (at.y - floor < 5f)
                {
                    stands.y = floor;
                    if (!FreeWay(pos, stands, 0.95f, out var bend)) return false;
                    float l = Vector3.Distance(pos, bend) * 0.5f + Vector3.Distance(bend, stands) * 0.5f + Vector3.Distance(pos, stands) * 0.5f;
                    Go(PAttack, stands, bend, Mathf.Clamp(l / speed, 0.5f, 2.2f)); return true;
                }
            }
            var end = at + dir * (kind == Porco ? 8f : 26f);
            float low = Frost.Ground(new Vector3(end.x, at.y, end.z), at.y - 1.6f);
            end.y = kind == Porco ? low : Mathf.Max(low + 14f, at.y + 12f);
            var mid = at - dir * (kind == Porco ? 4.4f : 0f) + Vector3.down * (kind == Porco ? 3.5f : 5f);      // that is where his feet are when his mouth or his claws are at you
            var c = 2f * mid - (pos + end) / 2f;
            if (!Fits(pos, c, end, 0.95f)) return false;
            Go(kind == Porco ? PThrough : PAttack, end, c, Mathf.Clamp((Vector3.Distance(pos, mid) + Vector3.Distance(mid, end)) / speed, 0.7f, 2.6f));
            return true;
        }
        private static void Falls()
        {
            worn = 0f;
            Say(VHurt);
            Link.Announce("He is down! Cut his nape!");
            if (mode == Ground) { mode = Ground; Do(Down); Tell(true); return; }
            var to = pos + Ahead(yaw) * 3f; to.y = Frost.Ground(to, pos.y - 10f);
            Go(PFall, to, (pos + to) / 2f + Vector3.up * 2f, Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0.5f, pos.y - to.y) / 12f), 0.4f, 1.8f));
        }

        /// <summary>A trunk or a wall to hold on to: all around, not too far, with a free way to it, and best with a free way from it to you. He ends up high on it, with his face to it.</summary>
        private static bool Perch(Vector3 near, out Vector3 at, out float turn, out Vector3 bend)
        {
            at = bend = pos; turn = yaw;
            int from = Rolls(36), tries = 0; bool any = false; float high = mode == Hangs ? UnityEngine.Random.Range(-3f, 6f) : UnityEngine.Random.Range(11f, 19f);
            for (int i = 0; i < 36 && tries < 7; i++)
            {
                var d = Ahead((from + i * 7) % 36 * 10f);
                var a = pos + Vector3.up * high;
                if (!Physics.Raycast(a, d, out var h, 90f, ~0, QueryTriggerInteraction.Ignore) || h.distance < 9f || Mathf.Abs(h.normal.y) > 0.4f || h.collider.attachedRigidbody != null || h.collider.GetComponentInParent<Rigidbody>() != null) continue;
                if (!Physics.Raycast(a - Vector3.up * 5f, d, out _, h.distance + 3f, ~0, QueryTriggerInteraction.Ignore) || Flat(h.point, near) > 75f || Flat(h.point, near) < 8f) continue;
                var p = h.point + h.normal * HangsOff; p.y -= 5f; tries++;
                if (!FreeWay(pos, p, 0.8f, out var b)) continue;
                bool good = FreeWay(p, near + (p - near).normalized * 3f + Vector3.down * 1.5f, 0.9f, out _);
                if (any && !good) continue;
                any = true; at = p; bend = b; turn = YawOf(-h.normal);
                if (good) return true;
            }
            return any;
        }
        /// <summary>Up something, and from there at you.</summary>
        private static bool Climbs(Vector3 head, float t)
        {
            if (!Perch(head, out var at, out turnTo, out var bend)) return false;
            hangsTo = t + 60f;
            Go(PLeap, at, bend, Mathf.Clamp((Vector3.Distance(pos, bend) + Vector3.Distance(bend, at) + Vector3.Distance(pos, at)) * 0.5f / (31f * Quick), 0.5f, 2.2f));
            hangsTo = t + wayFor + Wait(0.35f, 0.8f);
            if (!Hard) Say(VRoar);                                   // you hear when he goes up, and he looks at you for a moment
            return true;
        }
        private const float HangsOff = 1.2f;
        private const float Hit_ = 0.34f;                            // in Pounce his feet are down and his teeth shut, in AirBite they shut

        private static void Lead(float dt)
        {
            float t = Time.time;
            Ways.Who = 5; if (mode == Ground) pos = Kit.Apart(2, pos, dt);
            if (!leads) { leads = true; health = part01 * most; home = pos; nextAttack = nextTrick = t + 3f; hangsTo = t + 1f; landsAt = t + 8f; safeFrom = 0f; Ways.Who = 5; Ways.Clear(); }
            if (act >= 0 && t - actAt > Lasts[kind][act])
            {
                int done = act;
                act = -1; soon = true;
                if (done == Down) { safeFrom = t + Safe_; nextAttack = t + 0.8f; nextTrick = t + 1.5f; if (kind == Falco) landsAt = t + 0.5f; }
            }
            if (phase == Coming) { if (act < 0) Next(Fight); landsAt = t + 1f; }
            else if (phase == Fight)
            {
                Find(t);
                if (kind == Porco) Hunts(t, dt); else Soars(t, dt);
            }
            if (mode == Path)
            {
                pos = Curve(Along);
                if (Along >= 1f) Arrives(t);
            }
            else if (mode == Ground && act >= 0) Carry(dt);
            if (mode == Ground) pos.y = Mathf.MoveTowards(pos.y, Frost.Ground(pos, pos.y), 14f * dt);
            if (t > nextFull) { nextFull = t + 3f; Tell(true); } else if (t > nextSend || soon) Tell(soon);
        }
        /// <summary>A blow takes him along.</summary>
        private static void Carry(float dt)
        {
            float b = ActTime, a = Mathf.Max(0f, b - dt);
            var d = Gone(act, b) - Gone(act, a);
            if (d.sqrMagnitude > 1e-8f) pos = Ways.Step(pos, pos + Quaternion.Euler(0f, yaw, 0f) * new Vector3(d.x, 0f, d.y));
        }
        private static Vector2 Gone(int m, float time) { var o = moves[m]; float f = Mathf.Clamp(time * fps, 0f, o.Frames - 1.001f); int a = (int)f; return Vector2.Lerp(o.Goes[a], o.Goes[a + 1], f - a); }
        private static float turnTo, pace_; private static int links_;
        private static void Arrives(float t)
        {
            int what = way;
            act = -1; soon = true;
            if (what == PFall) { mode = Ground; Do(Down); return; }
            if (kind == Porco)
            {
                if (what == PLeap && hangsTo > t) { mode = Hangs; yaw = turnTo; Say(VGrowl); return; }
                mode = Ground;
                if (what == PAttack) { Do(Pounce); actAt = t - Hit_; } else Do(Land);      // his teeth are shut now: he began to bite in the air
                nextAttack = t + (what == PAttack ? 1f : 0.65f); links_ = 0;
                if (Rolls(100) < (!Hard ? 0 : Mad ? 60 : 25)) nextTrick = t + 1.1f;
                return;
            }
            if (what == PLand) { mode = Ground; landsAt = t + 9f; nextAttack = t + 0.8f; return; }
            mode = Flies;
        }
        private static void Find(float t)
        {
            if (t < nextTarget) return;
            nextTarget = t + 1f;
            float whole = Health * Frost.Size(Frost.JawTitan);
            if (health > 0f && Mathf.Abs(whole - most) > 1f) { health = Mathf.Max(1f, health * whole / most); most = whole; soon = true; }
            target = -1; float near = 1e9f;
            foreach (var kv in Games.Places())
            {
                if (!Frost.Sees(PhotonNetwork.CurrentRoom.GetPlayer(kv.Key)) || Gym.Contains(kv.Value) || kv.Key == Me && StaticVariables.killed) continue;
                float d = Flat(kv.Value, pos) - (kv.Key == angryAt && t < angryUntil ? 40f : 0f);
                if (d < near) { near = d; target = kv.Key; }
            }
            hunting = target >= 0 && (near < Forgets || t < lastHurt + 10f);
        }
        private static float Wait(float a, float b) => UnityEngine.Random.Range(a, b) * (Hard ? 1f : 1.9f) / Quick;

        // on all fours, up the trees, and down on you
        private static void Hunts(float t, float dt)
        {
            flags = Mad ? Wild : 0;
            bool have = Place(target, out var head) && hunting;
            if (have) Watch(head);
            if (mode == Hangs)
            {
                if (t < hangsTo) return;
                if (have)
                {
                    if (Attack(head, 36f * Quick)) { Say(VRoar); nextTrick = t + Wait(4f, 7f); return; }
                    if (links_ < 3 && Climbs(head, t)) { links_++; return; }      // something is in the way: on to another one, and from there
                }
                { var to = pos + Quaternion.Euler(0f, yaw, 0f) * Vector3.back * 8f; to.y = Frost.Ground(to, pos.y - 12f); hangsTo = 0f; links_ = 0; Jump(PLeap, to, 22f); }
                return;
            }
            if (mode == Path || IsDown) { pace_ = 0f; return; }
            if (!have) { Roams(t, dt, 9f); return; }
            float far = Flat(head, pos), high = head.y - 1.6f - pos.y;
            if (act >= 0) { if (act != Land && t - actAt < 0.35f && far > 2f) yaw = Mathf.MoveTowardsAngle(yaw, YawOf(head - pos), 260f * dt); return; }
            if (t > nextTrick)                                       // up something, and from there at you. If there is nothing: straight from the ground
            {
                nextTrick = t + Wait(4f, 7f);
                if (far > 9f && far < 38f && Rolls(100) < 45 && Attack(head, 34f * Quick)) return;
                if (Climbs(head, t)) return;
                if (far > 8f && far < 60f && Attack(head, 34f * Quick)) return;
                if (far <= 8f) { var back = pos - Ahead(yaw) * 17f; back.y = Frost.Ground(back, pos.y); if (Mathf.Abs(back.y - pos.y) < 6f && !Physics.Raycast(pos + Vector3.up * 5f, -Ahead(yaw), 19f, ~0, QueryTriggerInteraction.Ignore)) { float y = yaw; hangsTo = 0f; Jump(PLeap, back, 26f); yaw = y; nextTrick = t + wayFor + 0.7f; return; } }
            }
            if (high > 9f && far < 30f) nextTrick = Mathf.Min(nextTrick, t + 0.7f);      // you are too high for him: he jumps soon
            if (t > nextAttack && far < 8.5f && high < 9f)
            {
                int r = Rolls(Mad ? 5 : 4), b = r == 0 ? Bite : r == 1 ? ClawL : r == 2 ? ClawR : Flurry;
                yaw = Mathf.MoveTowardsAngle(yaw, YawOf(head - pos), 60f);
                Do(b); nextAttack = t + Lasts[Porco][b] + Wait(0.3f, 0.8f);
                return;
            }
            Runs_(head, far, 27f, 5f, dt);
        }
        private static void Runs_(Vector3 to, float far, float speed, float stop, float dt)
        {
            float want = far > 25f ? Ways.Steer(pos, Ways.Corner(5, pos, to), out _) : YawOf(to - pos);
            yaw = Mathf.MoveTowardsAngle(yaw, want, 230f * dt);
            float off = Mathf.Abs(Mathf.DeltaAngle(yaw, want));
            if (far < stop || kind == Falco && off > 70f) { pace_ = 0f; return; }
            bool runs = speed > 12f && far > (pace_ > 12f ? 9f : 13f);
            float most_ = (runs ? speed : kind == Porco ? 8f : 6.5f) * Quick * (off > 70f ? 0.25f : off > 35f ? 0.6f : 1f);      // he slows down for a sharp corner
            pace_ = Mathf.MoveTowards(pace_, most_, (most_ > pace_ ? 34f : 60f) * dt);
            flags |= Walks | (runs && pace_ > 11f ? Runs : 0);
            float step = Mathf.Min(pace_, far - stop + 2f) * dt;
            pos = Forest.Around(Ways.Step(pos, pos + Ahead(yaw) * step), to, 2.4f, step);
        }
        private static void Roams(float t, float dt, float speed)
        {
            if (act >= 0) return;
            if (t > nextWay) { nextWay = t + 15f; roam = home + new Vector3(UnityEngine.Random.Range(-90f, 90f), 0f, UnityEngine.Random.Range(-90f, 90f)); }
            float far = Flat(roam, pos);
            if (far > 8f) Runs_(roam, far, speed, 5f, dt);
        }

        // around you in the air, then down with his claws first. After a few times he has to rest on the ground
        private static void Soars(float t, float dt)
        {
            flags = Mad ? Wild : 0;
            bool have = Place(target, out var head) && hunting;
            if (have) Watch(head);
            if (mode == Path || IsDown) return;
            float far = have ? Flat(head, pos) : 1e9f;
            if (mode == Ground)
            {
                if (t > landsAt && (act < 0 || act == Land)) { attacks = 0; var up = pos + Ahead(yaw) * 14f + Vector3.up * 22f; for (int i = 1; i < 8 && !Fits(pos, pos + Vector3.up * 14f, up, 1f); i++) up = pos + Ahead(yaw + i * 45f) * (i < 7 ? 14f : 1f) + Vector3.up * 22f; Go(PUp, up, pos + Vector3.up * 14f, 1.5f); nextAttack = t + Wait(3f, 4.5f); return; }
                if (act >= 0) return;
                if (!have) { Roams(t, dt, 9f); return; }
                if (t > nextAttack && far < 9f && head.y - pos.y < 11f) { int b = Rolls(2) == 0 ? Claw : FBite; yaw = Mathf.MoveTowardsAngle(yaw, YawOf(head - pos), 60f); Do(b); nextAttack = t + Lasts[Falco][b] + Wait(0.8f, 1.6f); return; }
                Runs_(head, far, 10f, 5f, dt);
                return;
            }
            var c = have ? head : home + Vector3.up * 4f;
            float floor = Frost.Ground(pos, pos.y - 20f);
            if (act >= 0)                                            // he stays where he is and beats his wings at you
            {
                flags |= Hovers;
                if (have) yaw = Mathf.MoveTowardsAngle(yaw, YawOf(head - pos), 160f * dt);
                return;
            }
            if (have && t > nextAttack && far < 70f)
            {
                nextAttack = t + Wait(3f, 5f);
                if (attacks >= (Mad ? 5 : 3))
                {
                    var from = (pos - head).normalized * 14f; Vector3 to = pos, over = pos;
                    for (int i = 0; i < 6; i++)
                    {
                        to = head + Quaternion.Euler(0f, (i % 2 == 0 ? -1f : 1f) * ((i + 1) / 2) * 50f, 0f) * from; to.y = Frost.Ground(new Vector3(to.x, head.y, to.z), head.y - 1.6f);
                        over = new Vector3((pos.x + to.x) / 2f, Mathf.Max(pos.y, to.y) + 3f, (pos.z + to.z) / 2f);
                        if (Fits(pos, over, to, 0.95f)) break;
                    }
                    attacks = 0; Go(PLand, to, over, Mathf.Clamp(Vector3.Distance(pos, to) / 18f, 1.4f, 3.5f));
                    return;
                }
                attacks++;
                if (Rolls(100) < 28 && far < 45f) { Do(Gust); return; }
                if (Attack(head, 30f * Quick)) { Say(VRoar); return; }
                attacks--; nextAttack = t + 0.7f;                   // something is in the way: once more from further round
            }
            // the circle
            var off = pos - c; off.y = 0f; if (off.sqrMagnitude < 1f) off = Vector3.forward;
            var next = Quaternion.Euler(0f, turnAround * 35f, 0f) * off.normalized * 34f + c; next.y = Mathf.Max(c.y + 15f, floor + 16f);
            var go = next - pos; float speed = 23f * Quick;
            var step = Vector3.ClampMagnitude(go, speed * dt);
            if (Physics.Raycast(pos + Vector3.up * 5f, go.normalized, out var wall, 9f, ~0, QueryTriggerInteraction.Ignore) && wall.collider.attachedRigidbody == null) { turnAround = -turnAround; step = Vector3.up * speed * dt; }      // round the other way, and over it
            pos += step;
            yaw = Mathf.MoveTowardsAngle(yaw, YawOf(go), 150f * dt);
        }

        /// <summary>Somebody hit him. limb: 0 1 legs, 2 nape, 3 4 arms or wings, 5 the mask, -1 the rest.</summary>
        private static void Damage(int limb, float amount, int who)
        {
            float t = Time.time;
            if (phase != Fight || !(amount > 0f) || limb > 5) return;
            lastHurt = t; angryAt = who; angryUntil = t + 6f; soon = true;
            if (NapeOpen && limb == 2)
            {
                bool calm = !Mad;
                health -= amount; part01 = Mathf.Max(0f, health / most);
                if (health > 0f) { if (calm && Mad) { Say(VRoar); Link.Announce("The Jaw Titan is furious!"); } else if (t > nextGrunt) { nextGrunt = t + UnityEngine.Random.Range(4f, 7f); Say(VHurt); } return; }
                Next(Over); Do(Killed); Tell(true);
                Link.Announce("The Jaw Titan is beaten!");
                Won();
                return;
            }
            if (IsDown || t < safeFrom || limb == 2 || limb == 5 || limb < 0 || mode == Path && way == PFall) return;
            if (kind == Porco && mode != Ground && amount >= Knock) { Falls(); return; }
            worn += amount * (kind == Porco ? limb == 0 || limb == 1 ? 1.5f : 1f : limb == 3 || limb == 4 ? 1.5f : 0.8f) / ((kind == Porco ? WornPorco : WornFalco) * Frost.Size(Frost.JawTitan));
            if (worn >= 1f) { Falls(); return; }
            if (t > nextGrunt) { nextGrunt = t + UnityEngine.Random.Range(7f, 12f); Say(VHurt); }
        }

        private static Vector3 Eyes_() => hunting && target >= 0 && Place(target, out var h) ? h : shown + Ahead(syaw) * 60f + Vector3.up * (bone[key[Head]].position.y - shown.y);
        private static bool Place(int actor, out Vector3 head)
        {
            var pm = PlayerManager.instance;
            head = Vector3.zero;
            if (actor < 0) return false;
            if (actor != Me) return Games.HeadOf(actor, out head);
            if (pm == null || pm.centerEyeAnchor == null) return false;
            head = pm.centerEyeAnchor.transform.position;
            return true;
        }

        // ---- messages ----

        internal static bool Message(PunPlayer who, string what, object[] d)
        {
            if (what != "jaw") return false;
            if (d.Length < 3 || !(d[1] is int op)) return true;
            if (op == 0)
            {
                if (!who.IsMasterClient || Games.Host || Time.time < quiet || passage.Going || !(d[2] is float[] f) || f.Length < 27) return true;
                foreach (float x in f) if (!(x > -1e9f && x < 1e9f)) return true;
                int k = (int)f[0], p = (int)f[1], a = (int)f[6], mo = (int)f[11];
                if (k < 0 || k > 1 || p <= Off || p > Over || a < -1 || a >= (k == Porco ? Moves_ : 18) || p == Over && phase == Off || mo < 0 || mo > Flies) return true;
                if (phase != Off && k != kind) { if (root != null) Object.Destroy(root); Clear(); }
                bool fresh = phase == Off, dies = p == Over && phase != Over;
                kind = k;
                if (!Read()) return true;
                pos = new Vector3(f[2], f[3], f[4]); yaw = f[5] % 360f;
                if (fresh) { Clear(); shown = pos; syaw = yaw; }
                float at = Time.time - Mathf.Max(0f, f[7]);
                if (a != act || a >= 0 && Mathf.Abs(at - actAt) > 0.5f) { act = a; actAt = at; cues = 0; }
                part01 = Mathf.Clamp01(f[8]); flags = (int)f[9]; target = (int)f[10]; hunting = target >= 0; way = Mathf.Clamp((int)f[12], 0, 5);
                var from = new Vector3(f[13], f[14], f[15]); float began = Time.time - f[22];
                if (mode != mo || mo == Path && ((from - wa).sqrMagnitude > 0.01f || Mathf.Abs(began - wayAt) > 0.4f)) wayAt = began;
                mode = mo; wa = from; wc = new Vector3(f[16], f[17], f[18]); wb = new Vector3(f[19], f[20], f[21]); wayFor = Mathf.Clamp(f[23], 0.05f, 10f);
                worn = f[24]; phaseAt = Time.time - f[25]; most = Mathf.Max(1f, f[26]);
                phase = p; heard = Time.time; leads = false;
                if (dies) Won();
            }
            else if (op == 1) { if (Games.Host && d.Length > 4 && d[2] is int limb && d[3] is float amount && d[4] is Vector3 at && Frost.Sees(who) && at.sqrMagnitude < 1e10f && Link.Few(who, "jawhit", 6, 0.3f)) Damage(limb, amount, who.ActorNumber); }
            else if (op == 2) { if (who.IsMasterClient && !Games.Host && phase > Off) Escapes(); }
            else if (op == 3) { if (d[2] is int v && v >= 0 && v < says.Count && phase > Off && (v == VKill || who.IsMasterClient) && Link.Ready(who, "jawvoice" + v, 0.8f)) Speaks(v); }
            return true;
        }

        // ---- what everyone sees and hears ----

        private static void Speaks(int what)
        {
            if (bone == null) return;
            says.Say(what, bone[key[Head]].position, what == VRoar ? 70f : 35f, what == VRoar ? 2.4f : 1f);
        }
        private static void Dust(Vector3 p, float wide, int n) { n = Detail.Much(n); for (int i = 0; i < n; i++) Bits.AddBit("bdust", p + Ahead(i * 360f / n) * wide * 0.3f + Vector3.up * 0.5f, Ahead(i * 360f / n) * wide + Vector3.up, 1.1f, 1.2f, wide * 0.3f, false); }
        private static bool Cue(int n, float when) { if (ActTime < when || (cues & 1 << n) != 0) return false; cues |= 1 << n; return ActTime < when + 1f; }
        private static void Won() { phaseAt = Time.time; Sfx.Play("death", shown, 1f, 60f, 1.2f); Extra.BossNape(Nape, shown); Progress.WonFrost(Stat, Name); }

        private static bool Build()
        {
            if (root != null) return true;
            if (!Read() || !Painted()) return false;
            Ape.Borrow();
            root = new GameObject("DoggoLeveling_JawTitan");
            root.transform.SetPositionAndRotation(shown, Quaternion.Euler(0f, syaw, 0f));
            var body = root.AddComponent<Rigidbody>();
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
            r.bones = bone; r.rootBone = bone[key[Hips]]; r.sharedMesh = mesh; r.sharedMaterials = looks[kind];
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * 26f);
            r.updateWhenOffscreen = false; r.quality = SkinQuality.Bone4;
            foreach (var c in caps)
            {
                var o = new GameObject("touch");
                o.transform.SetParent(bone[c.Bone], false);
                Frost.Capsule(o.transform, c.A, c.B, c.R);
            }
            was = new Quaternion[bones]; now = new Quaternion[bones];
            playing = -1;
            return true;
        }

        private static void Sample(int m, float time, Quaternion[] to, out Vector3 hip)
        {
            var o = moves[m];
            float f = Mathf.Clamp(time * fps, 0f, o.Frames - 1.001f);
            int a = (int)f, b = a + 1;
            hip = Vector3.Lerp(o.Hip[a], o.Hip[b], f - a);
            for (int i = 0; i < bones; i++) to[i] = Quaternion.SlerpUnclamped(o.Turn[a * bones + i], o.Turn[b * bones + i], f - a);
        }

        /// <summary>Which move he makes now, and where in it if his way says so (-1 = by its own clock).</summary>
        private static int Now(out float at)
        {
            at = -1f;
            if (act >= 0) { at = ActTime; return act; }
            if (mode == Path)
            {
                float u = Along, s = Time.time - wayAt;
                if (kind == Porco) { 
                    if (way == PFall) return Air;
                    float left_ = wayFor - s, bites = s - 0.5f * wayFor + Hit_;
                    if (way == PAttack && left_ < Hit_) { at = Hit_ - left_; return Pounce; }      // his mouth opens in the air and shuts as he lands
                    if (way == PThrough && bites > 0f && bites < 0.8f) { at = bites; return AirBite; }
                    if (s < 0.3f) { at = 0.4f + s; return Leap; }
                    var l = wb - wa; float aside = (l.x * (wc.z - wa.z) - l.z * (wc.x - wa.x)) / Mathf.Max(1f, new Vector2(l.x, l.z).magnitude);      // how far to his left this way bends
                    return u > 0.2f && u < 0.72f && Mathf.Abs(aside) > 5f ? aside > 0f ? SwingR : SwingL : Air;
                }
                if (way == PFall) return Falling;
                if (way == PUp) { at = s; return TakeOff; }
                if (way == PLand) { float left = wayFor - s; if (left < 1.2f) { at = 1.2f - left; return FLand; } return Glide; }
                float hit = 0.5f * wayFor - 0.6f;                    // his claws close in the middle of the way
                if (s > hit && s < hit + 1.2f) { at = s - hit; return Talons; }
                return s < hit ? Dive : Fly;
            }
            if (mode == Hangs) return Cling;
            if (mode == Flies) return (flags & Hovers) != 0 ? Hover : Mathf.Repeat(Time.time, 7f) < 3.2f ? Glide : Fly;
            return (flags & Walks) == 0 ? hunting ? kind == Porco && Mad ? Shield : Guard : Rest : kind == Porco && (flags & Runs) != 0 ? Run : Walk;
        }
        private static readonly float[][] Pace = { new[] { 7.24f, 32.2f }, new[] { 3.33f, 3.33f } };      // for how fast each move was made, metres a second
        private static void Pose(float dt)
        {
            int m = Now(out float at);
            bool skips = m == playing && at >= 0f && Mathf.Abs(Mathf.Min(at, moves[m].Ends) - moveTime) > 0.5f + dt;
            if (m != playing || skips)
            {
                if (playing < 0) { before = -1; blendAt = -9f; blendFor = 0.01f; }
                else
                {
                    bool still = Time.time - blendAt < blendFor;
                    Array.Copy(now, was, bones); hipWas = hipNow;
                    before = still || skips || !moves[playing].Loop ? -1 : playing; oldTime = moveTime;
                    blendFor = mode == Path ? 0.14f : 0.25f; blendAt = Time.time;
                }
                if (m != playing) moveTime = 0f;
                playing = m;
            }
            var o = moves[m];
            float mix = Mathf.SmoothStep(0f, 1f, (Time.time - blendAt) / Mathf.Max(0.01f, blendFor));
            moveTime = at >= 0f ? Mathf.Min(at, o.Ends) : moveTime + dt * (mode == Ground && (flags & Walks) != 0 && (m == Walk || kind == Porco && m == Run) ? Mathf.Clamp(goes / Pace[kind][m == Run ? 1 : 0], 0.45f, 2.6f) : 1f);
            if (o.Loop) moveTime %= o.Ends; else moveTime = Mathf.Min(moveTime, o.Ends);
            if (mix < 1f && before >= 0) { oldTime = (oldTime + dt) % moves[before].Ends; Sample(before, oldTime, was, out hipWas); }
            Sample(m, moveTime, now, out hipNow);
            if (mix < 1f) hipNow = Vector3.Lerp(hipWas, hipNow, mix);
            for (int i = 0; i < bones; i++) { if (mix < 1f) now[i] = Quaternion.Slerp(was[i], now[i], mix); bone[i].localRotation = now[i]; }
            bone[key[Hips]].localPosition = hipNow;
        }

        // ---- me ----

        private static void GotMe()
        {
            var pm = PlayerManager.instance;
            if (pm == null || Gym.Inside || StaticVariables.killed || StaticVariables.grabbed || Time.time < safeUntil || !Here) return;
            safeUntil = Time.time + 8f;
            Say(VKill);
            Kit.Kills("The Jaw Titan got you", Frost.JawTitan);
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

        private static void ThrowBack(Vector3 me, Vector3 from, float how) { var away = me - from; away.y = 0f; shoved = away.normalized * how + Vector3.up * how * 0.25f; }
        private static float ToLine(Vector3 p, Vector3 a, Vector3 b) { var l = b - a; return Vector3.Distance(p, a + l * Mathf.Clamp01(Vector3.Dot(p - a, l) / Mathf.Max(1e-6f, l.sqrMagnitude))); }
        /// <summary>How far I am from his head, or from this arm of his below the elbow.</summary>
        private static float Near(int part, Vector3 me, Vector3 feet)
        {
            float d = ToLine(bone[key[part]].position, me, feet);
            if (part == LHand || part == RHand) foreach (var c in caps) { int b = c.Bone; while (b > key[part - 2]) b = parent[b]; if (b == key[part - 2]) d = Mathf.Min(d, FromCap(c, me, feet, out _) + 1f); }
            return d;
        }
        private static void Catches(Vector3 me)
        {
            var feet = me + Vector3.down * 1.4f;
            if (phase == Coming && Time.time - phaseAt < 2f && Flat(me, shown) < 6f && me.y < shown.y + 14f) { GotMe(); return; }
            if (phase != Fight) return;
            if (mode == Path && (way == PAttack || way == PThrough) && Along > 0.12f && Along < (kind == Porco && way == PAttack ? 1f : 0.9f))
            {
                float d = Mathf.Min(ToLine(bone[key[Head]].position, me, feet), Mathf.Min(ToLine(bone[key[kind == Porco ? LHand : LFoot]].position, me, feet), ToLine(bone[key[kind == Porco ? RHand : RFoot]].position, me, feet)));
                if (d < 1.9f) { GotMe(); return; }
                if (d < 5f && Time.time > shoveAgain) { shoveAgain = Time.time + 0.8f; ThrowBack(me, shown, 13f); }
                return;
            }
            if (act < 0) return;
            float t = ActTime;
            foreach (var b in Blows) if (b.Kind == kind && b.Move == act && t > b.From && t < b.To && Near(b.With, me, feet) < b.Wide) { GotMe(); return; }
            if (kind == Falco && act == Gust && Time.time > shoveAgain)
                foreach (float w in GustAt) if (t > w && t < w + 0.25f && Vector3.Distance(me, shown) < 55f && Vector3.Angle(Ahead(syaw), new Vector3(me.x - shown.x, 0f, me.z - shown.z)) < 55f) { shoveAgain = Time.time + 0.5f; ThrowBack(me, shown, 26f); Plugin.Show("His wings blow you away!"); }
        }
        private static readonly float[] GustAt = { 0.45f, 1.07f, 1.7f };

        private static int Closest(Vector3 a, Vector3 b, out float off, out Vector3 at)
        {
            int found = -1; off = 1e9f; at = a;
            if (bone == null) return -1;
            foreach (var c in caps) { float d = FromCap(c, a, b, out var p); if (d < off) { off = d; found = c.Limb; at = p; } }
            if (off < 1f) { var e = Nape; for (int i = 0; i <= 4; i++) if (Vector3.Distance(Vector3.Lerp(a, b, i * 0.25f), e) < 1.1f) { off = 0f; at = e; return 2; } }
            return found;
        }
        /// <summary>This part of him can be hurt just now. 0 1 his legs, 2 his nape, 3 4 his arms or wings, 5 his mask.</summary>
        private static bool Counts(int limb) => limb == 2 ? NapeOpen : phase == Fight && !IsDown && !(mode == Path && way == PFall) && (limb == 3 || limb == 4 || (limb == 0 || limb == 1) && (kind == Porco || mode == Ground));
        private static string Where() => IsDown ? "Only his nape counts now" : kind == Porco ? "Only his arms and legs count" : mode == Ground ? "Only his wings and legs count" : "Only his wings count";
        private static void Hurt(int limb, float amount, Vector3 at, bool blade = false)
        {
            Kit.Cut(at, amount);
            life.Struck(root.transform, at, limb == 2 ? 26f : 16f);
            if (limb == 2) { Plugin.Show($"His nape! {amount:0}"); Bits.Buzz(true, 1f, 0.2f); Bits.Buzz(false, 1f, 0.2f); }
            else if (!blade && !Kit.SpearNow) Plugin.Show($"{amount:0}");
            if (Games.Host) Damage(limb, amount, Me); else Link.SendOwn("jaw", 1, limb, amount, at);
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
                if (c.Limb != 2 && Counts(c.Limb) && d < best) { best = d; found = c.Limb; at = p; }
            }
            if (Counts(2)) { var e = Nape; for (int i = 0; i <= 4; i++) { var s = Vector3.Lerp(a, b, i * 0.25f); float d = Vector3.Distance(s, e) - 1.1f; if (d < (found == 2 || d <= 0f ? best : Mathf.Min(best, reach))) { best = d; found = 2; at = s; } } }
            if (found >= 0) past = false;
            return found;
        }
        private static void Past(Vector3 at) { Kit.Dull(at); if (Time.time < toldOnly) return; toldOnly = Time.time + 5f; Plugin.Show(Where()); }
        private static void Blades(PlayerManager pm)
        {
            for (int h = 0; h < 2 && phase == Fight; h++)
            {
                if (!Cuts.Edge(pm, h, out var edge)) continue;
                int limb = Hit(edge[0], edge[4], 0.2f, out var at, out bool past);
                if (limb < 0) { if (past && Cuts.In(Cuts.Who.Past, h)) Past(at); continue; }
                if (!Cuts.In(Cuts.Who.Jaw, h)) continue;
                int force = Cuts.Force(h);
                Cuts.Done(pm, h, force, limb == 2 || limb == 3 && false ? Cuts.Weak : Cuts.Armour);
                Hurt(limb, force, at, true);
            }
        }
        /// <summary>A thunder spear went off here: only close to his nape it does something.</summary>
        internal static void Speared(Vector3 p, int amount)
        {
            if (!(Here && phase == Fight) || bone == null || Vector3.Distance(p, Nape) > 2.4f) return;
            if (Counts(2)) Hurt(2, amount, p); else Past(p);
        }

        internal static void Thrown(Vector3 p, float reach, int amount)
        {
            if (!(phase == Fight) || Time.time < nextThrown) return;
            int limb = Hit(p, p, Mathf.Min(reach, 1.6f), out var at, out bool past);
            if (limb < 0) { if (past || Closest(p, p, out float off, out at) >= -1 && off <= reach) { nextThrown = Time.time + 0.4f; Past(at); } return; }
            nextThrown = Time.time + 0.4f;
            Hurt(limb, amount, at);
        }
        internal static bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found)
        {
            found = Vector3.zero;
            if (phase != Fight || bone == null) return false;
            float least = 0.8f; bool any = false;
            foreach (int k in new[] { Neck, LFore, RFore, LLeg, RLeg })
            {
                Vector3 p = k == Neck ? Nape : bone[key[k]].position, w = p - start;
                if (w.magnitude > far || Vector3.Dot(w.normalized, dir) < least) continue;
                least = Vector3.Dot(w.normalized, dir); found = p; any = true;
            }
            return any;
        }

        // ---- every frame ----

        internal static void Tick()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (phase == Off || dt <= 0f) return;
            if (!PhotonNetwork.InRoom) { Remove(); return; }
            if (Games.Host && Here) Lead(dt); else if (Here && Time.time - heard > 12f) { Remove(); return; }
            if (phase == Over && (passage.Going ? passage.Gone : Time.time - phaseAt > 8f)) { Remove(); return; }
            if (phase == Off || !Build()) return;
            var pm = PlayerManager.instance;
            bool have = pm != null && pm.centerEyeAnchor != null;
            var to = mode == Path ? Curve(Along) : pos;
            float k = 1f - Mathf.Exp(-(mode == Path ? 18f : 10f) * dt);
            if (Vector3.Distance(shown, to) > 60f) shown = to;
            var stood = shown;
            shown = Vector3.Lerp(shown, to, k);
            goes = Mathf.Lerp(goes, Mathf.Min(40f, Flat(shown, stood) / dt), 1f - Mathf.Exp(-8f * dt));
            syaw = Mathf.LerpAngle(syaw, yaw, 1f - Mathf.Exp(-9f * dt));
            if (phase == Coming && passage.New) { if (Time.time - phaseAt < 1.5f) passage.Come(shown); }
            float over = phase == Over && !passage.Going ? Time.time - phaseAt : -1f;
            root.transform.SetPositionAndRotation(shown + Vector3.down * passage.Sinks(over, 8f), Quaternion.Euler(0f, syaw, 0f));
            root.transform.localScale = Vector3.one * passage.Size(over, 8f);
            passage.Steam(bone, shown, over, 8f);
            Pose(dt);
            life.Move(root.transform, bone, parent, restTurn, key[Chest], key[Neck], key[Head], Eyes_(), mode == Hangs || mode == Flies && (flags & Hovers) != 0 || mode == Ground && act < 0 ? 1f : 0f, mode == Ground && act < 0 ? 1f : mode == Flies ? 0.6f : 0f, 0.6f, dt);
            if (shoved.magnitude > 0.5f && have && !Gym.Inside) { Bits.Push(shoved * dt); shoved *= Mathf.Exp(-3.2f * dt); } else shoved = Vector3.zero;
            if (phase == Coming && Cue(0, 0f)) {  Sfx.Play("rumble", shown, 1f, 120f, 0.9f); Sfx.Play("blast", shown, 1f, 120f, 0.8f); }
            if (phase == Coming && Cue(1, 0.8f)) Speaks(VRoar);
            if (act == Down && Cue(2, kind == Porco ? 0.9f : 0.3f)) { Sfx.Play("slam", shown, 1f, 60f, 1.1f); Dust(shown, 8f, 10); }
            if (act == Killed && Cue(2, kind == Porco ? 1.8f : 2.05f)) { Sfx.Play("slam", shown, 1f, 60f, 1f); Dust(shown, 8f, 10); }
            if (kind == Porco && act == Pounce && Cue(2, Hit_ - 0.02f)) { Sfx.Play("thud", shown, 1f, 45f, 0.75f); Dust(shown, 6f, 8); }
            if (kind == Porco && mode == Path && way == PThrough && bitten != wayAt && Time.time - wayAt > 0.5f * wayFor - 0.04f) { bitten = wayAt; Sfx.Play("bite", bone[key[Head]].position, 1f, 30f, 0.7f); }
            if (kind == Porco && act == Land && Cue(2, 0.02f)) { Sfx.Play("thud", shown, 1f, 40f, 0.8f); Dust(shown, 5f, 7); }
            foreach (var b in Blows) if (b.Kind == kind && b.Move == act && Cue(4 + (int)(b.From * 6f) % 20, Mathf.Max(0f, b.From - 0.1f))) Sfx.Play(b.With == Head ? "bite" : "throw", bone[key[b.With]].position, 1f, 25f, b.With == Head ? 0.7f : 1.1f);
            if (kind == Falco && act == Gust) for (int i = 0; i < 3; i++) if (Cue(i, GustAt[i])) { Sfx.Play("wings", shown + Vector3.up * 6f, 1f, 60f, 0.55f); Dust(shown + Ahead(syaw) * 8f, 14f, 9); }
            if (kind == Falco && (mode == Flies || mode == Path && way != PFall) && Time.time > nextWind) { nextWind = Time.time + (playing == Fly || playing == Hover || playing == TakeOff ? 0.75f : 2.4f); Sfx.Play("wings", shown + Vector3.up * 6f, 0.7f, 30f, 0.7f); }
            if (mode == Ground && (flags & Walks) != 0 && Time.time > nextStep) { nextStep = Time.time + ((flags & Runs) != 0 ? 0.24f : 0.5f); Sfx.Play("step", shown, 0.8f, 25f, 1.15f); }
            if (IsDown && Rolls(8) == 0) Bits.AddBit("bfluff", Nape + UnityEngine.Random.insideUnitSphere * 0.4f, Vector3.up * 4f, 1.4f, 0.9f, 2f, false);
            says.Follow(bone[key[Head]].position);
            if (!Here || !have || Gym.Inside) return;
            Catches(pm.centerEyeAnchor.transform.position);
            if (root != null) Blades(pm);
        }
    }
}
