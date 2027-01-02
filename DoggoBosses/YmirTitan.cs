// The Ymir Founding Titan: 80 metres tall, half flesh and half bone. The body is made from "AoT 4 - Ymir Founding Titan (F.V) (3D Model)" by HiGuys920 (Sketchfab, licence CC BY 4.0), with a new mesh, skeleton,
// pictures and moves made for this mod.
// She is slow and silent. You climb her with your hooks: her nape counts all the time, but not much while she stands. Cut her ankles and she goes down on her knees.
// She lays a hand on the ground, it glows, and spikes of bone come out of the ground around her or in rows: get away from the glow. They stand for a while, and your hooks hold on them.
// She throws spears of bone at those who are far away, covers her nape with a plate of bone (break it, or cut her ankles), and her silent scream throws everyone off her.
// At half her health she is faster, and the spikes come twice. When she is beaten she crumbles into sand, from her feet up.
// The same numbers and messages as ymir.c of the Quest version: change them only in both. The host moves her and counts. Every player's own game says whether she got that player.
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
    internal static class Ymir
    {
        internal const string Name = "Ymir Founding Titan", Stat = "ymir", Credit = "Ymir Founding Titan: made from \"AoT 4 - Ymir Founding Titan (F.V) (3D Model)\" by HiGuys920 on Sketchfab, licence CC BY 4.0. Changed: new mesh, skeleton, pictures and moves.";
        // the moves, in the order of the packs
        private const int Idle = 0, Walk = 1, Turn = 2, ReachL = 3, ReachR = 4, SweepL = 5, SweepR = 6, Stomp = 7, Palm = 8, Spikes = 9, Spears = 10, Harden = 11, Scream = 12, Down = 13, Killed = 14, Arise = 15, Moves_ = 16;
        private const int Off = 0, Coming = 1, Fight = 2, Over = 3;
        private const int VScream = 0, VHurt = 1, VKill = 2, VSigh = 3;
        // ---- the numbers, the same as in ymir.c ----
        private const float Health = 20000f /* her nape on hard, for every place in the server */, Worn = 5000f, WornMore = 2500f /* her ankles on hard: alone, and for every place more. The normal one has half of both */, HeldFor = 9f /* so much longer she stays on her knees */, Standing = 0.4f /* her nape while she stands */, NapeWide = 5.2f, Safe_ = 12f, Forgets = 520f, Speed = 12.5f, TurnsBy = 28f;
        private const float Pace = 1.136f /* her walk against how it was made: 11 metres a second */, Crush = 13f /* so close to where her hand or her foot comes down */;
        private const float PlatePart = 0.05f /* the plate over her nape holds so much of her health */, PlateFor = 40f, TouchAt = 1.4f /* her hand is on the ground */, SecondAt = 3.1f, ThrowAt = 2.40f, ScreamAt = 1.5f, ScreamFar = 130f, Rises = 0.4f, Crumbles = 0.9f, OverFor = 15f;
        private const int Most = 40;                                 // so many bones there are at once, spikes and spears together; on the Quest 24
        private static readonly float[] Lasts = { 0f, 0f, 0f, 4.5f, 4.5f, 5.2f, 5.2f, 4f, 5.6f, 6f, 5f, 3.2f, 4.5f, 9f, 1e9f, 6f };
        // when a blow gets you: the move, what of her (key bones), from when to when. Down: when it hits the ground, 0 = never
        private struct Blow { internal int Move, With; internal float From, To, Down; internal Blow(int m, int w, float f, float t, float d) { Move = m; With = w; From = f; To = t; Down = d; } }
        private static readonly Blow[] Blows =
        {
            new Blow(ReachL, LHand, 1.35f, 2.05f, 0f), new Blow(ReachR, RHand, 1.35f, 2.05f, 0f), new Blow(SweepL, LHand, 1.4f, 2.55f, 0f), new Blow(SweepR, RHand, 1.4f, 2.55f, 0f),
            new Blow(Stomp, LFoot, 1.38f, 1.7f, 1.62f), new Blow(Palm, LHand, 1.78f, 2.16f, 2.1f), new Blow(Palm, RHand, 1.8f, 2.16f, 2.1f)
        };
        private static readonly Kit.Voice says = new Kit.Voice("ymirscream|ymirhurt1,ymirhurt2|ymirkill1|ymirsigh1,ymirsigh2", new[] { 1f, 0.95f, 1f, 0.8f }, new[] { 1f, 1f, 1f, 1f });

        // ---- what is in the packs ----
        private sealed class Move { internal int Frames; internal float Ends; internal bool Loop; internal Vector3[] Hip; internal Vector2[] Goes; internal Quaternion[] Turn; }
        private sealed class Cap { internal int Bone, Limb; internal Vector3 A, B; internal float R; }
        private const int Parts = 3;                                 // flesh, bone, hair
        private const int Hips = 0, Head = 1, LFore = 4, RFore = 5, LHand = 6, RHand = 7, LUpLeg = 8, RUpLeg = 9, LLeg = 10, RLeg = 11, LFoot = 12, RFoot = 13, Chest = 14, Neck = 15;
        private static int bones; private static int[] parent, key; private static Vector3[] restAt; private static Quaternion[] restTurn;
        private static Cap[] caps; private static Vector3 napeAt; private static Move[] moves; private static float fps; private static Mesh mesh;
        private static bool had;

        private static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static bool Read()
        {
            if (had) return true;
            if (mesh != null) { Object.Destroy(mesh); mesh = null; }
            var b = Forest.Bytes("ymir.pak");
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
                        o.Goes[f] = new Vector2(r.ReadSingle(), r.ReadSingle());                  // how far this move has carried her by now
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
                mesh = new Mesh { name = "DoggoLeveling_YmirTitan", hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = no, uv = u, tangents = ta, boneWeights = w, bindposes = bind, subMeshCount = Parts };
                for (int k = 0; k < Parts; k++) { var t = new int[r.ReadInt32()]; for (int i = 0; i < t.Length; i++) t[i] = r.ReadUInt16(); if (t.Length % 2 == 1) r.ReadUInt16(); mesh.SetTriangles(t, k); }
            }
            had = true;
            return true;
        }

        private static readonly Material[] looks = new Material[Parts];
        private static readonly string[] Pictures = { "body", "bone", "hair" };
        private static bool Painted()
        {
            string who = "ymir_";
            for (int i = 0; i < Parts; i++)
            {
                if (looks[i] != null) continue;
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
                    m.SetFloat("_Glossiness", i == 0 ? 0.4f : i == 1 ? 0.3f : 0.22f); m.SetFloat("_Metallic", 0f);
                }
                looks[i] = m;
            }
            return true;
        }

        // ---- how it stands ----
        private static int phase, act = -1, flags, target = -1, cues, lastAct;
        private static float phaseAt, actAt, rate = 1f, health, most, part01, worn, yaw, heard, nextSend, nextFull, quiet, nextAttack, nextTarget, nextWay, lastHurt, safeFrom, nextGrunt, climbs, nextSpears, nextSpikes, nextScream, nextHarden;
        private static float plate01, plateUntil;                    // the bone over her nape: 0 = none
        private static Vector3 pos, home, roam;
        private static bool hunting, leads, soon; private static int angryAt; private static float angryUntil;
        private const int Walks = 1, Turns = 2;
        // what I see
        private static GameObject root; private static Transform[] bone;
        private static Vector3 shown, hipWas, hipNow, shoved; private static float syaw, moveTime, blendAt, blendFor, oldTime, safeUntil, nextThrown, shoveAgain, toldOnly, nextPuff, flungAgain, glowNext, plateShown;
        private static int playing = -1, before = -1, footWas = -1;
        private static Quaternion[] was, now;
        private sealed class Wave { internal Vector3 At; internal float Born, Far, Next; internal bool Hit; }        // it runs over the ground from where she stamped
        private static readonly List<Wave> waves = new List<Wave>();
        private const int Free = 0, Waits = 1, Stands = 2, Flies = 3, Falls = 4;
        /// <summary>A bone: a spike that comes out of the ground, or a spear. All of them are made once and used again and again.</summary>
        private sealed class Bone { internal GameObject Go; internal int Is; internal Vector3 At, Way, To; internal float Born, Lasts, Long, Next; internal bool Spear; }
        private static readonly Bone[] shards = new Bone[Most];
        private static GameObject held, plate; private static Mesh shardMesh, plateMesh;

        internal static bool Here => phase > Off && phase < Over;
        internal static Vector3 At => shown;
        internal static float Left01 => phase == Coming ? 1f : part01;
        internal static bool Is(Collider c) => root != null && c != null && c.transform.IsChildOf(root.transform);
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        // the hard one: more spikes, a shorter warning, quicker blows
        private static bool Hard => Frost.HardOf(Frost.YmirTitan);
        private static float Whole => Health * Frost.Slots * (Hard ? 1f : 0.5f);
        private static float Ankles => (Worn + WornMore * (Frost.Slots - 1)) * (Hard ? 1f : 0.5f);
        private static float Warning => Hard ? 0.95f : 1.4f;         // so long the ground glows before a spike comes out: never less than 0.8
        private static int SpikesNow => Hard ? 18 : 12; private static int SpearsNow => Hard ? 8 : 5;
        private static float ClockOf(int m, float t) => m != Down || t < 5f ? t : t > 5f + HeldFor ? t - HeldFor : 5f - 0.3f * (1f - Mathf.Cos((t - 5f) * 6.2832f / 3f));      // she kneels there and breathes
        private static bool IsDown => act == Down;
        private static bool Mad => part01 < 0.5f;
        private static float ActTime => (Time.time - actAt) * rate;
        private static bool NapeOpen => phase == Fight;
        private static float Quick => (Mad ? 1.25f : 1f) * (Hard ? 1f : 0.9f);
        private static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        private static Vector3 Ahead(float y) => Quaternion.Euler(0f, y, 0f) * Vector3.forward;
        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private static Vector3 Nape => bone[key[Neck]].TransformPoint(napeAt);

        private static readonly Kit.Passage passage = new Kit.Passage(5);
        private static readonly Kit.Life life = new Kit.Life();
        internal static void Clear()
        {
            life.Clear(); passage.Clear(); phase = Off; act = playing = footWas = -1; flags = 0; rate = 1f; root = null; bone = null; leads = hunting = false; shoved = Vector3.zero; plate01 = plateShown = 0f; waves.Clear();
            for (int i = 0; i < Most; i++) if (shards[i] != null) { if (shards[i].Go != null) Object.Destroy(shards[i].Go); shards[i] = null; }
            if (held != null) Object.Destroy(held); held = null; plate = null;      // the plate goes with her body
        }
        private static void Remove()
        {
            if (root != null) Object.Destroy(root);
            says.Stop();
            Clear();
            quiet = Time.time + 2f;
        }

        internal static string Status()
        {
            if (phase == Coming) return "The Ymir Founding Titan is coming!";
            if (phase != Fight) return "She is not here.";
            string h = $"Ymir Founding Titan: her nape {Mathf.CeilToInt(100f * part01)}%. ";
            if (act == Spikes) return h + "Get away from where the ground glows!";
            if (IsDown) return h + "She is on her knees! Cut her nape!";
            if (plate01 > 0f) return h + $"A plate of bone covers it: {Mathf.CeilToInt(100f * plate01)}% left. Break it, or cut her ankles: {Mathf.FloorToInt(100f * worn)}% done.";
            return h + $"Climb her and cut her nape, or cut her ankles: {Mathf.FloorToInt(100f * worn)}% done.";
        }

        // ---- the menu ----

        internal static void Summon(Vector3 where)
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null || Time.time < quiet) { Plugin.Say("Not now. Try again in a moment", true); return; }
            Remove();
            if (!Read() || !Painted()) { Plugin.Say("Not ready yet. Try again in a moment", true); return; }
            quiet = 0f; leads = true;
            home = pos = shown = where;
            var stand = pm.bossSpawn != null ? pm.bossSpawn : pm.armouredSpawn;
            yaw = syaw = stand != null ? stand.eulerAngles.y : 180f;
            Ways.Who = 8; Ways.Clear();
            most = health = Whole;
            part01 = 1f; worn = climbs = plate01 = 0f; target = -1; lastHurt = -100f; nextWay = safeFrom = nextSpears = nextSpikes = 0f; angryUntil = 0f; lastAct = -1;
            nextAttack = Time.time + 7f; nextScream = Time.time + 14f; nextHarden = Time.time + 25f;
            Next(Coming);
            Do(Arise);
            Tell(true);
            Link.Announce($"The Ymir Founding Titan is here!");
        }
        internal static void Dismiss() { if (!Games.Host || phase == Off) return; Link.SendOwn("ymir", 2, 0); Escapes(); }
        private static void Escapes() { if (!Here || root == null) { Remove(); return; } Plugin.Show("The Ymir Founding Titan fades away into sand and light!"); Sandy(24); Loose(); phase = Over; phaseAt = Time.time; act = -1; flags = 0; leads = false; passage.Go(shown); }
        internal static void Weaken(int percent)
        {
            if (!Games.Host || phase != Fight) { Plugin.Say("Not now: she can't be hurt", true); return; }
            health = Mathf.Max(1f, health * (100 - Mathf.Clamp(percent, 0, 99)) / 100f);
            part01 = health / most; soon = true;
            Plugin.Say($"The Ymir Founding Titan lost {percent}% of his health");
        }

        // ---- the host ----

        private static void Next(int to) { phase = to; phaseAt = Time.time; soon = true; }
        private static void Do(int what) { act = what; actAt = Time.time; cues = 0; soon = true; rate = what >= ReachL && what <= Scream ? (Hard ? Mad ? 1.15f : 1f : Mad ? 1f : 0.88f) : 1f; }      // slower blows on normal
        private static void Say(int what) { Link.SendOwn("ymir", 3, what); Speaks(what); }
        private static int Rolls(int n) => UnityEngine.Random.Range(0, n);
        private static float Wait(float a, float b) => UnityEngine.Random.Range(a, b) / Quick;
        private static void Tell(bool sure)
        {
            float t = Time.time;
            soon = false; nextSend = t + 0.125f; heard = t;
            var f = new[] { 0f, phase, pos.x, pos.y, pos.z, yaw, act, act >= 0 ? t - actAt : 0f, part01, flags, hunting ? target : -1, worn, rate, plate01, t - phaseAt, most };
            if (sure) Link.SendOwn("ymir", 0, f); else Link.SendFast("ymir", 0, f);
        }

        private static float ActLasts => act == Down ? Lasts[Down] + HeldFor : Lasts[act] / rate;
        private static void Lead(float dt)
        {
            float t = Time.time;
            Ways.Who = 8; pos = Kit.Apart(5, pos, dt);
            if (!leads) { leads = true; health = part01 * most; home = pos; nextAttack = t + 3f; nextScream = t + 10f; nextHarden = t + 20f; plateUntil = t + PlateFor; safeFrom = climbs = 0f; Ways.Who = 8; Ways.Clear(); }
            if (act >= 0 && t - actAt > ActLasts)
            {
                int done = act;
                act = -1; soon = true;
                if (done == Down) { safeFrom = t + Safe_; nextAttack = t + 1f; }
            }
            if (phase == Coming) { if (act < 0) Next(Fight); }
            else if (phase == Fight) { Find(t); Hunts(t, dt); }
            if (plate01 > 0f && t > plateUntil) Breaks(false);
            pos.y = Mathf.MoveTowards(pos.y, Frost.Ground(pos, pos.y), 8f * dt);
            if (t > nextFull) { nextFull = t + 3f; Tell(true); } else if (t > nextSend || soon) Tell(soon);
        }
        private static void Find(float t)
        {
            if (t < nextTarget) return;
            nextTarget = t + 0.5f;
            float whole = Whole;
            if (health > 0f && Mathf.Abs(whole - most) > 1f) { health = Mathf.Max(1f, health * whole / most); most = whole; soon = true; }
            target = -1; float near = 1e9f; bool on = false;
            foreach (var kv in Games.Places())
            {
                if (!Frost.Sees(PhotonNetwork.CurrentRoom.GetPlayer(kv.Key)) || Gym.Contains(kv.Value) || kv.Key == Me && StaticVariables.killed) continue;
                float far = Flat(kv.Value, pos), up = kv.Value.y - pos.y, d = far - (kv.Key == angryAt && t < angryUntil ? 40f : 0f);
                if (far < 22f && up > (IsDown ? 18f : 32f) && up < 92f) on = true;
                if (d < near) { near = d; target = kv.Key; }
            }
            climbs = on ? climbs + 0.5f : Mathf.Max(0f, climbs - 0.25f);       // how long somebody has been up there
            hunting = target >= 0 && (near < Forgets || t < lastHurt + 10f);
        }

        private static readonly int[] can = new int[16]; private static int cans;
        private static void May(int what, int chance) { if (what == lastAct) chance = (chance + 1) / 2; for (; chance > 0 && cans < can.Length; chance--) can[cans++] = what; }
        private static void Hunts(float t, float dt)
        {
            flags = 0;
            bool have = Place(target, out var head) && hunting;
            float far = have ? Flat(head, pos) : 1e9f, high = have ? head.y - pos.y : 0f, to = have ? Mathf.DeltaAngle(yaw, YawOf(head - pos)) : 0f;
            if (act >= 0)                                            // she still turns a little while she lifts her arm
            {
                if (have && (act >= ReachL && act <= Palm && ActTime < 1f || act == Spears && ActTime < ThrowAt - 0.4f)) yaw = Mathf.MoveTowardsAngle(yaw, yaw + to, TurnsBy * dt);
                return;
            }
            if (!have) { Roams(t, dt); return; }
            if (t > nextScream && climbs > 1.6f) { climbs = 0f; nextScream = t + (Hard ? 13f : 22f) / Quick; Do(Scream); return; }
            if (t > nextHarden && plate01 <= 0f && part01 < 0.92f && (climbs > 0.4f || t < lastHurt + 3f)) { nextHarden = t + (Hard ? 45f : 75f); Do(Harden); Link.Announce("A plate of bone grows over her nape! Break it, or cut her ankles"); return; }
            if (t > nextAttack)
            {
                cans = 0;
                bool ahead = Mathf.Abs(to) < 40f;                    // to: + = to her right
                if (far < 24f && high < 30f) { May(Stomp, 4); May(Spikes, t > nextSpikes ? 3 : 0); if (to > 0f) May(SweepR, 1); else May(SweepL, 1); }
                else if (far < 60f && high < 28f && Mathf.Abs(to) < 75f)
                {
                    if (to > -20f) May(SweepR, 2);
                    if (to < 20f) May(SweepL, 2);
                    if (ahead) May(Palm, 4);
                    May(Spikes, t > nextSpikes ? 4 : 0);
                }
                else if (far < 60f && high >= 28f && high < 96f && Mathf.Abs(to) < 60f) { May(ReachL, to < 12f ? 3 : 0); May(ReachR, to > -12f ? 3 : 0); May(Scream, t > nextScream ? 2 : 0); }
                if (far > 40f && far < 150f && high < 40f && t > nextSpikes) May(Spikes, 3);
                if (far > 55f && far < 320f && ahead && t > nextSpears) May(Spears, far > 95f ? 6 : 3);
                if (cans > 0)
                {
                    int b = can[Rolls(cans)];
                    if (b == Spears) nextSpears = t + Wait(7f, 11f);
                    if (b == Spikes) nextSpikes = t + Wait(9f, 14f);
                    if (b == Scream) nextScream = t + Wait(14f, 20f);
                    lastAct = b; Do(b); nextAttack = t + Lasts[b] / rate + (Mad && Hard && Rolls(5) < 3 ? 0.1f : Wait(0.4f, 1.3f) * (Hard ? 1f : 1.7f));
                    if (Rolls(4) == 0) Say(VSigh);
                    return;
                }
            }
            Goes(head, far, 40f, dt);
        }
        private static void Goes(Vector3 there, float far, float stop, float dt)
        {
            float want = YawOf(there - pos), off = Mathf.DeltaAngle(yaw, want);
            if (far > 8f) yaw = Mathf.MoveTowardsAngle(yaw, want, TurnsBy * Quick * dt);
            if (far > stop && Mathf.Abs(off) < 50f) { flags = Walks; pos = Ways.Step(pos, pos + Ahead(yaw) * Mathf.Min(Speed * Quick * dt, far - stop)); }
            else if (Mathf.Abs(off) > 12f && far > 8f) flags = Turns;
        }
        private static void Roams(float t, float dt)
        {
            if (t > nextWay) { nextWay = t + 25f; roam = home + new Vector3(UnityEngine.Random.Range(-70f, 70f), 0f, UnityEngine.Random.Range(-70f, 70f)); }
            Goes(roam, Flat(roam, pos), 9f, dt);
        }

        /// <summary>Somebody hit her. limb: 0 1 legs, 2 nape, 3 4 arms, -1 the rest.</summary>
        private static void Damage(int limb, float amount, int who)
        {
            float t = Time.time;
            if (phase != Fight || !(amount > 0f) || limb > 4) return;
            lastHurt = t; angryAt = who; angryUntil = t + 5f; soon = true;
            if (limb == 2)
            {
                if (!NapeOpen) return;
                if (plate01 > 0f)                                    // first the plate has to go
                {
                    plate01 = Mathf.Max(0f, plate01 - amount / (most * PlatePart));
                    if (plate01 <= 0f) Breaks(true);
                    return;
                }
                bool calm = !Mad;
                amount *= IsDown ? 1f : Standing;
                health -= amount; part01 = Mathf.Max(0f, health / most);
                if (health > 0f) { if (calm && Mad) { Say(VScream); Link.Announce("The Ymir Founding Titan moves faster now, and the bones come twice!"); } else if (t > nextGrunt) { nextGrunt = t + UnityEngine.Random.Range(8f, 14f); Say(VHurt); } return; }
                Next(Over); Do(Killed); Tell(true);
                Link.Announce("The Ymir Founding Titan is beaten!");
                Won();
                return;
            }
                        if (limb != 0 && limb != 1 || IsDown || t < safeFrom) return;
            worn += amount / Ankles;
            if (worn >= 1f) { worn = 0f; if (plate01 > 0f) Breaks(true); Do(Down); Say(VHurt); Link.Announce("Her ankles give way! Cut her nape!"); Tell(true); return; }
            if (t > nextGrunt) { nextGrunt = t + UnityEngine.Random.Range(9f, 15f); Say(VHurt); }
        }

        /// <summary>For the host: the plate over her nape is gone. Everyone sees it break when the next message says so.</summary>
        private static void Breaks(bool broken) { plate01 = 0f; soon = true; if (broken) Link.Announce("The bone over her nape is broken!"); }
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
            if (what != "ymir") return false;
            if (d.Length < 3 || !(d[1] is int op)) return true;
            if (op == 0)
            {
                if (!who.IsMasterClient || Games.Host || Time.time < quiet || passage.Going || !(d[2] is float[] f) || f.Length < 16) return true;
                foreach (float x in f) if (!(x > -1e9f && x < 1e9f)) return true;
                int p = (int)f[1], a = (int)f[6];
                if (p <= Off || p > Over || a < -1 || a >= Moves_ || p == Over && phase == Off) return true;
                bool fresh = phase == Off, dies = p == Over && phase != Over;
                if (!Read()) return true;
                pos = new Vector3(f[2], f[3], f[4]); yaw = f[5] % 360f;
                if (fresh) { Clear(); shown = pos; syaw = yaw; }
                float at = Time.time - Mathf.Max(0f, f[7]);
                if (a != act || a >= 0 && Mathf.Abs(at - actAt) > 0.5f) { bool same = a == act; act = a; actAt = at; if (!same || at > actAt + 1f) cues = 0; }
                part01 = Mathf.Clamp01(f[8]); flags = (int)f[9]; target = (int)f[10]; hunting = target >= 0;
                worn = f[11]; rate = Mathf.Clamp(f[12], 0.5f, 1.5f); plate01 = Mathf.Clamp01(f[13]); phaseAt = Time.time - f[14]; most = Mathf.Max(1f, f[15]);
                phase = p; heard = Time.time; leads = false;
                if (dies) Won();
            }
            else if (op == 1) { if (Games.Host && d.Length > 4 && d[2] is int limb && d[3] is float amount && d[4] is Vector3 at && Frost.Sees(who) && at.sqrMagnitude < 1e10f && Link.Few(who, "ymirhit", 6, 0.3f)) Damage(limb, amount, who.ActorNumber); }
            else if (op == 2) { if (who.IsMasterClient && !Games.Host && phase > Off) Escapes(); }
            else if (op == 3) { if (d[2] is int v && v >= 0 && v < says.Count && phase > Off && (v == VKill || who.IsMasterClient) && Link.Ready(who, "ymirvoice" + v, 0.8f)) Speaks(v); }
            else if (op == 4) { if (who.IsMasterClient && !Games.Host && phase == Fight && d.Length > 6 && d[2] is int seed && d[3] is Vector3 from && d[4] is Vector3 goal && d[5] is int many && d[6] is float warn && from.sqrMagnitude < 1e8f && goal.sqrMagnitude < 1e8f && warn < 5f && Link.Ready(who, "ymirspikes", 0.5f)) Grows(seed, from, goal, Mathf.Clamp(many, 1, 18), Mathf.Max(0.8f, warn)); }
            else if (op == 5) { if (who.IsMasterClient && !Games.Host && phase == Fight && d.Length > 5 && d[2] is int s && d[3] is Vector3 a1 && d[4] is Vector3 b1 && d[5] is int n && a1.sqrMagnitude < 1e8f && b1.sqrMagnitude < 1e8f && Link.Ready(who, "ymirspears", 0.5f)) Hurls(s, a1, b1, Mathf.Clamp(n, 1, 8)); }
            return true;
        }

        // ---- what everyone sees and hears ----

        private static void Speaks(int what)
        {
            if (bone == null) return;
            says.Say(what, bone[key[Head]].position, what == VScream ? 320f : 150f, what == VScream ? 4f : 2f);
        }
        private static void Dust(Vector3 p, float wide, int n) { n = Detail.Much(n); for (int i = 0; i < n; i++) Bits.AddBit("bdust", p + Ahead(i * 360f / n) * wide * 0.3f + Vector3.up * 0.5f, Ahead(i * 360f / n) * wide + Vector3.up, 1.4f, 2f, wide * 0.4f, false); }
        private static void Debris(Vector3 p, int n, float how) { n = Detail.Much(n); for (int i = 0; i < n; i++) Bits.AddBit("brock", p + UnityEngine.Random.insideUnitSphere * 3f + Vector3.up, UnityEngine.Random.insideUnitSphere * how + Vector3.up * how, 2.2f, UnityEngine.Random.Range(0.3f, 1.2f), 0.05f, true); }
        private static bool Cue(int n, float when) { if (ActTime < when || (cues & 1 << n) != 0) return false; cues |= 1 << n; return ActTime < when + 1f; }
        private static void Won() { phaseAt = Time.time; Sfx.Play("death", shown, 1f, 200f, 0.8f); Extra.BossNape(Nape, shown); Progress.WonFrost(Stat, Name); Loose(); }
        private static Vector3 Body(float up) => Vector3.Lerp(bone[key[Hips]].position, bone[key[Neck]].position, up);
        private static readonly Color32 White = new Color32(0xF4, 0xF0, 0xE6, 0xC8), Sand = new Color32(0xD8, 0xCC, 0xAE, 0xC4), Dark = new Color32(0x8E, 0x82, 0x6C, 0xB4), Light = new Color32(0xFF, 0xF2, 0xC8, 0xFF);
        private static Color32 Lit(float a) { var c = Light; c.a = (byte)Mathf.Clamp(a * 255f, 0f, 255f); return c; }
        /// <summary>Fine sand that runs off her.</summary>
        private static void Sandy(int n)
        {
            if (bone == null) return;
            n = Detail.Much(n);
            for (int i = 0; i < n; i++)
            {
                var c = caps[Rolls(caps.Length)];
                var p = bone[c.Bone].TransformPoint(Vector3.Lerp(c.A, c.B, UnityEngine.Random.value)); var away = UnityEngine.Random.onUnitSphere; away.y *= 0.3f;
                Air.Smoke(p + away * c.R, away * UnityEngine.Random.Range(2f, 6f) + Vector3.down * 4f, UnityEngine.Random.Range(6f, 12f), UnityEngine.Random.Range(1.6f, 2.8f), i % 3 == 0 ? White : Sand);
            }
        }
        /// <summary>A ring of light and sand that runs away from her.</summary>
        private static void Ring(Vector3 p, float how)
        {
            Air.Add(Air.Glow, true, p + Vector3.up * 30f, Vector3.zero, 1.6f, 60f * how, 130f * how, 0f, 0f, 0f, Lit(0.6f));
            waves.Add(new Wave { At = p, Born = Time.time, Far = 95f * how, Hit = true });
            int n = Detail.Much(26);
            for (int i = 0; i < n; i++)
            {
                var d = Ahead(i * 360f / n + UnityEngine.Random.Range(-8f, 8f));
                Air.Smoke(p + d * 12f + Vector3.up * 2f, d * (38f * how) + Vector3.up * 2f, 18f * how, 2.8f, i % 2 == 0 ? Sand : White);
                Air.Smoke(p + d * 9f + Vector3.up * UnityEngine.Random.Range(6f, 60f), d * 5f + Vector3.up * 5f, 24f * how, 3.6f, i % 2 == 0 ? White : Sand);
            }
        }

        private static bool Build()
        {
            if (root != null) return true;
            if (!Read() || !Painted()) return false;
            Ape.Borrow();
            root = new GameObject("DoggoLeveling_YmirTitan");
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
            r.bones = bone; r.rootBone = bone[key[Hips]]; r.sharedMesh = mesh; r.sharedMaterials = looks;
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * 270f);
            r.updateWhenOffscreen = false; r.quality = SkinQuality.Bone4;
            foreach (var c in caps)
            {
                var o = new GameObject("touch");
                o.transform.SetParent(bone[c.Bone], false);
                Frost.Capsule(o.transform, c.A, c.B, c.R);
            }
            Bones();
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

        /// <summary>Which move she makes now, and where in it (-1 = by its own clock).</summary>
        private static int Now(out float at)
        {
            at = -1f;
            if (act >= 0) { at = ClockOf(act, ActTime); return act; }
            return (flags & Walks) != 0 ? Walk : (flags & Turns) != 0 ? Turn : Idle;
        }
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
                    blendFor = act < 0 ? 0.9f : 0.5f; blendAt = Time.time;
                }
                if (m != playing) moveTime = 0f;
                playing = m;
            }
            var o = moves[m];
            float mix = Mathf.SmoothStep(0f, 1f, (Time.time - blendAt) / Mathf.Max(0.01f, blendFor));
            moveTime = at >= 0f ? Mathf.Min(at, o.Ends) : moveTime + dt * (m == Walk ? Quick * Pace : m == Idle && Mad ? 1.3f : 1f);
            if (o.Loop) moveTime %= o.Ends; else moveTime = Mathf.Min(moveTime, o.Ends);
            if (mix < 1f && before >= 0) { oldTime = (oldTime + dt) % moves[before].Ends; Sample(before, oldTime, was, out hipWas); }
            Sample(m, moveTime, now, out hipNow);
            if (mix < 1f) hipNow = Vector3.Lerp(hipWas, hipNow, mix);
            for (int i = 0; i < bones; i++) { if (mix < 1f) now[i] = Quaternion.Slerp(was[i], now[i], mix); bone[i].localRotation = now[i]; }
            bone[key[Hips]].localPosition = hipNow;
        }

        // ---- her bones ----

        private const float Thick = 0.085f;                          // half as wide as this part of its length
        /// <summary>A bent spike of bone, one metre long, that stands on its thick end.</summary>
        private static Mesh Shard()
        {
            const int sides = 7, rings = 6;
            var v = new Vector3[(sides + 1) * rings + 1]; var u = new Vector2[v.Length]; var t = new int[sides * (rings - 1) * 6 + sides * 3];
            int k = 0;
            for (int r = 0; r < rings; r++)
            {
                float h = r / (float)rings, y = h * 1.12f - 0.12f, w = Thick * (1f - 0.80f * h) * (r == 1 ? 1.12f : r == 3 ? 0.92f : 1f), bend = 0.075f * h * h;
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * 6.2832f / sides, rough = 1f + 0.16f * Mathf.Sin((s % sides) * 2.7f + r * 1.9f);
                    v[k] = new Vector3(Mathf.Cos(a) * w * rough, y, Mathf.Sin(a) * w * rough + bend); u[k++] = Strip(Mathf.Abs(s * 2f / sides - 1f), 1f - h * 0.95f);
                }
            }
            v[k] = new Vector3(0f, 1f, 0.085f); u[k] = Strip(0.5f, 0.02f);
            int n = 0;
            for (int r = 0; r < rings - 1; r++) for (int s = 0; s < sides; s++) { int a = r * (sides + 1) + s, b = a + sides + 1; t[n++] = a; t[n++] = b; t[n++] = a + 1; t[n++] = a + 1; t[n++] = b; t[n++] = b + 1; }
            for (int s = 0; s < sides; s++) { int a = (rings - 1) * (sides + 1) + s; t[n++] = a; t[n++] = k; t[n++] = a + 1; }
            return Made("DoggoLeveling_YmirBone", v, u, t);
        }
        /// <summary>The plate that covers her nape.</summary>
        private static Mesh Plate()
        {
            const int w = 9, h = 7;
            var v = new Vector3[w * h]; var u = new Vector2[v.Length]; var t = new int[(w - 1) * (h - 1) * 6];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float a = x * 2f / (w - 1) - 1f, b = y * 2f / (h - 1) - 1f, edge = Mathf.Max(Mathf.Abs(a), Mathf.Abs(b));
                float ridge = (1f - Mathf.Abs(a)) * 0.55f + (y % 2 == 0 ? 0.22f : 0f) * (1f - edge);
                v[y * w + x] = new Vector3(a * 4.6f * (1f - 0.28f * b * b), b * 4.1f + 0.35f * Mathf.Abs(a), -1.15f - ridge + 1.5f * a * a + 0.7f * b * b + (edge > 0.99f ? 1.6f : 0f));
                u[y * w + x] = Strip(Mathf.Abs(a), 0.1f + 0.8f * (b * 0.5f + 0.5f));
            }
            int n = 0;
            for (int y = 0; y < h - 1; y++) for (int x = 0; x < w - 1; x++) { int a = y * w + x, b = a + w; t[n++] = a; t[n++] = b; t[n++] = a + 1; t[n++] = a + 1; t[n++] = b; t[n++] = b + 1; }
            return Made("DoggoLeveling_YmirPlate", v, u, t);
        }
        private static Vector2 Strip(float across, float along) => new Vector2((904f + across * 112f) / 1024f, 1f - (606f + along * 408f) / 1024f);      // where the picture has plain bone
        private static Mesh Made(string name, Vector3[] v, Vector2[] u, int[] t)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave, vertices = v, uv = u, triangles = t };
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
        private static GameObject Thing(string name, Mesh m) { var o = new GameObject(name); o.AddComponent<MeshFilter>().sharedMesh = m; o.AddComponent<MeshRenderer>().sharedMaterial = looks[1]; return o; }
        /// <summary>All the bones she will ever need, hidden: nothing new is made while she fights.</summary>
        private static void Bones()
        {
            if (shardMesh == null) shardMesh = Shard();
            if (plateMesh == null) plateMesh = Plate();
            for (int i = 0; i < Most - 1; i++)
            {
                if (shards[i] != null && shards[i].Go != null) continue;
                var o = Thing("DoggoLeveling_YmirBone", shardMesh);
                Frost.Capsule(o.transform, new Vector3(0f, 0.02f, 0f), new Vector3(0f, 0.55f, 0.02f), Thick * 0.80f);      // your hooks hold on it
                Frost.Capsule(o.transform, new Vector3(0f, 0.55f, 0.025f), new Vector3(0f, 0.93f, 0.07f), Thick * 0.38f);
                o.SetActive(false);
                shards[i] = new Bone { Go = o };
            }
            if (held == null) { held = Thing("DoggoLeveling_YmirSpear", shardMesh); held.SetActive(false); }
            if (plate == null) { plate = Thing("plate", plateMesh); plate.transform.SetParent(bone[key[Neck]], false); plate.transform.localPosition = napeAt; plate.SetActive(false); }
        }
        private static Bone Next() { foreach (var s in shards) if (s != null && s.Is == Free && s.Go != null) return s; return null; }
        private static void Put(Bone s, int what, float lasts) { s.Is = what; s.Born = Time.time; s.Lasts = lasts; s.Next = 0f; }
        /// <summary>All that stands crumbles now.</summary>
        private static void Loose() { foreach (var s in shards) if (s != null && s.Is != Free) { if (s.Is == Waits) { s.Is = Free; s.Go.SetActive(false); } else if (s.Is != Falls) { if (s.Is == Flies) { s.Is = Free; s.Go.SetActive(false); } else Put(s, Falls, Crumbles); } } }

        /// <summary>Spikes out of the ground, the same on every screen: the numbers come from the seed. An even seed: a ring around her. Odd: three rows towards the goal. The first twelve are those that the Quest shows too.</summary>
        private static void Grows(int seed, Vector3 from, Vector3 goal, int many, float warn)
        {
            uint s = (uint)seed * 2654435761u + 12345u;
            float R() { s = s * 1664525u + 1013904223u; return (s >> 16) / 65535f; }
            bool ring = seed % 2 == 0; float way = YawOf(goal - from), far = Mathf.Clamp(Flat(goal, from), 30f, 150f);
            for (int i = 0; i < many; i++)
            {
                float r1 = R(), r2 = R(), r3 = R(), r4 = R(); Vector3 p; float later, y;
                if (ring) { y = way + (i < 12 ? i * 30f : (i - 12) * 60f + 15f) + (r1 - 0.5f) * 14f; float o = (i < 12 ? i % 2 == 0 ? 30f : 44f : 58f) + (r2 - 0.5f) * 6f; p = from + Ahead(y) * o; later = (o - 27f) * 0.012f; }
                else { int row = i % 3 - 1, k = i / 3; y = way + row * 11f; float o = far - 20f + k * 14f + (r1 - 0.5f) * 5f; p = from + Ahead(y) * o + Ahead(y + 90f) * ((r2 - 0.5f) * 7f); later = k * 0.13f; }
                var b = Next(); if (b == null) return;
                p.y = Frost.Ground(p, shown.y);
                Put(b, Waits, warn + later);
                b.Spear = false; b.At = p; b.Long = (ring ? 26f : 22f) + r3 * 12f; b.Way = (Vector3.up + Ahead(y + (r4 - 0.5f) * 80f) * (0.10f + 0.16f * r2)).normalized;
            }
            Sfx.Play("ymirglow", from, 1f, 190f, 1f);
        }
        /// <summary>Spears of bone, thrown at somebody far away. The first one goes where she stood.</summary>
        private static void Hurls(int seed, Vector3 from, Vector3 goal, int many)
        {
            uint s = (uint)seed * 2654435761u + 12345u;
            float R() { s = s * 1664525u + 1013904223u; return (s >> 16) / 65535f; }
            float far = Vector3.Distance(from, goal);
            for (int i = 0; i < many; i++)
            {
                float a = R() * 6.2832f, wide = i == 0 ? 0f : 6f + R() * 17f, time = Mathf.Clamp(far / 78f, 1.2f, 3.4f) + i * 0.11f, size = 15f + R() * 4f;
                var b = Next(); if (b == null) return;
                var to = goal + new Vector3(Mathf.Cos(a) * wide, 0f, Mathf.Sin(a) * wide); to.y = Frost.Ground(to, goal.y);
                Put(b, Flies, time);
                b.Spear = true; b.At = from; b.To = to; b.Way = (to - from) / time + Vector3.up * (7f * time); b.Long = size;
                b.Go.transform.localScale = Vector3.one * size; b.Go.transform.SetPositionAndRotation(from, Quaternion.FromToRotation(Vector3.up, b.Way)); b.Go.SetActive(true);
            }
            Sfx.Play("coloswing", from, 1f, 200f, 1.25f);
        }
        private static void Shards(Vector3 me, bool have)
        {
            float now_ = Time.time;
            for (int i = 0; i < Most; i++)
            {
                var s = shards[i];
                if (s == null || s.Is == Free || s.Go == null) continue;
                float t = now_ - s.Born; var go = s.Go.transform;
                if (s.Is == Waits)                                   // the ground glows where it will come
                {
                    if (now_ > s.Next)
                    {
                        s.Next = now_ + 0.16f; float k = Mathf.Clamp01(t / s.Lasts);
                        Air.Add(Air.Glow, true, s.At + Vector3.up * 1.2f, Vector3.zero, 0.34f, 9f + 5f * k, 12f + 6f * k, 0f, 0f, 0f, Lit(0.35f + 0.6f * k));
                        Air.Smoke(s.At + Vector3.up * 0.5f, Vector3.up * (3f + 8f * k), 4f + 3f * k, 0.8f, Sand);
                    }
                    if (t < s.Lasts) continue;
                    Put(s, Stands, 5.5f); go.localScale = Vector3.one * s.Long; go.rotation = Quaternion.FromToRotation(Vector3.up, s.Way) * Quaternion.Euler(0f, i * 67f, 0f); go.position = s.At - s.Way * s.Long; s.Go.SetActive(true);
                    Dust(s.At, 12f, 5); Debris(s.At, 3, 13f); if (i % 3 == 0) Sfx.Play("ymirspike", s.At, 1f, 130f, UnityEngine.Random.Range(0.85f, 1.15f));
                    if (Games.Host) Ruins.Smash(s.At + Vector3.up * 3f, 5f, 3);
                    t = 0f;
                }
                if (s.Is == Stands)
                {
                    if (!s.Spear)
                    {
                        float k = Mathf.Clamp01(t / Rises); k = 1f - (1f - k) * (1f - k);
                        if (t < Rises + 0.2f) go.position = s.At - s.Way * (s.Long * (1f - k));
                        if (have && t < Rises && ToLine(me + Vector3.down * 0.7f, s.At, s.At + s.Way * (s.Long * k)) < s.Long * Thick + 1.1f) GotMe();
                        if (phase == Off || bone == null) return;
                    }
                    if (t > s.Lasts) { Put(s, Falls, Crumbles); Sfx.Play("crash", s.At, 0.5f, 60f, UnityEngine.Random.Range(1.1f, 1.4f)); }
                    continue;
                }
                if (s.Is == Falls)                                   // it breaks down into sand
                {
                    if (now_ > s.Next) { s.Next = now_ + 0.12f; var g = s.Spear ? s.To : s.At; Air.Smoke(g + UnityEngine.Random.insideUnitSphere * 2f + Vector3.up * 2f, UnityEngine.Random.insideUnitSphere * 4f, 7f, 1.3f, Sand); Debris(g + s.Way.normalized * (s.Spear ? 0f : s.Long * 0.3f * (1f - t / s.Lasts)), 1, 4f); }
                    go.position += Vector3.down * (s.Long * 1.25f / s.Lasts * Mathf.Min(Time.deltaTime, 0.1f));
                    if (t > s.Lasts) { s.Is = Free; s.Go.SetActive(false); }
                    continue;
                }
                float u = Mathf.Min(t, s.Lasts);                     // a spear in the air
                var p = s.At + s.Way * u + Vector3.down * (7f * u * u); var v = s.Way + Vector3.down * (14f * u); var n = v.normalized;
                go.SetPositionAndRotation(p - n * (s.Long * 0.5f), Quaternion.FromToRotation(Vector3.up, n));
                if (now_ > s.Next) { s.Next = now_ + 0.07f; Air.Smoke(p - n * (s.Long * 0.5f), v * 0.06f, 3.6f, 0.9f, White); }
                if (have && t < s.Lasts && Mathf.Min(ToLine(me, p - n * (s.Long * 0.5f), p + n * (s.Long * 0.5f)), ToLine(me + Vector3.down * 1.3f, p - n * (s.Long * 0.5f), p + n * (s.Long * 0.5f))) < 2.1f) { GotMe(); if (phase == Off || bone == null) return; }
                if (t < s.Lasts) continue;
                Put(s, Stands, 4.5f); s.Way = n; go.position = s.To - n * (s.Long * 0.62f);      // it sticks in the ground
                if (have) { float d = Vector3.Distance(me, s.To); if (d < 3.5f) { GotMe(); if (phase == Off || bone == null) return; } else if (d < 11f && Time.time > shoveAgain) { shoveAgain = Time.time + 0.5f; ThrowBack(me, s.To, 14f); } }
                Dust(s.To, 11f, 5); Debris(s.To, 4, 9f); Ape.Torn(s.To, 0.7f); Sfx.Play("ymirspike", s.To, 0.9f, 90f, UnityEngine.Random.Range(1.1f, 1.4f)); if (Games.Host) Ruins.Smash(s.To, 5f, 3);
            }
        }
        /// <summary>The spear in her hand before she throws, and the plate over her nape.</summary>
        private static void Holds(float dt)
        {
            if (held != null)
            {
                bool has = act == Spears && ActTime > 0.7f && ActTime < ThrowAt;
                if (held.activeSelf != has) held.SetActive(has);
                if (has)
                {
                    float k = Mathf.SmoothStep(0f, 1f, (ActTime - 0.7f) / 0.9f); var h = bone[key[RHand]];
                    var tip = (Ahead(syaw) * 1f + Vector3.up * 0.12f).normalized;
                    held.transform.localScale = Vector3.one * (17f * Mathf.Max(0.05f, k)); held.transform.SetPositionAndRotation(h.position + h.right * 3f - tip * (8.5f * k), Quaternion.FromToRotation(Vector3.up, tip));
                }
            }
            if (plate == null) return;
            float want = plate01 > 0f ? 1f : 0f;
            if (want < plateShown)                                   // it breaks
            {
                plateShown = 0f; var p = Nape; Debris(p, 14, 16f); for (int i = Detail.Much(8); i > 0; i--) Air.Smoke(p, UnityEngine.Random.insideUnitSphere * 9f, 8f, 1.4f, Sand);
                Sfx.Play("crash", p, 1f, 140f, 0.8f);
            }
            else plateShown = Mathf.MoveTowards(plateShown, want, dt * 1.4f);
            if (plate.activeSelf != plateShown > 0f) plate.SetActive(plateShown > 0f);
            if (plateShown > 0f) plate.transform.localScale = Vector3.one * Mathf.SmoothStep(0.1f, 1f, plateShown);
        }
        /// <summary>The wave from where she stamped: dust that runs over the ground. Who stands in its way is thrown over.</summary>
        private static void Waves(Vector3 me, bool have)
        {
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                var w = waves[i]; float t = Time.time - w.Born, r = 8f + t * 46f;
                if (t < 0f) continue;
                if (r > w.Far) { waves.RemoveAt(i); continue; }
                if (Time.time > w.Next)
                {
                    w.Next = Time.time + 0.09f;
                    int n = Detail.Much(Mathf.Clamp((int)(r * 0.35f), 8, 22)); float off = UnityEngine.Random.Range(0f, 360f);
                    for (int k = 0; k < n; k++) { var d = Ahead(off + k * 360f / n); Air.Smoke(w.At + d * r + Vector3.up * 1.2f, d * 22f + Vector3.up * 3f, 7f + r * 0.07f, 0.9f, k % 3 == 0 ? Dark : Sand); }
                    if (Detail.Level > 1) Bits.AddBit("brock", w.At + Ahead(off) * r + Vector3.up, Ahead(off) * 9f + Vector3.up * 8f, 1.2f, UnityEngine.Random.Range(0.4f, 1.3f), 0.05f, true);
                }
                if (w.Hit || !have) continue;
                float d_ = Flat(me, w.At), up = me.y - 1.6f - w.At.y;
                if (d_ > r + 3f || d_ < r - 6f || up > 3.2f || up < -6f) continue;
                w.Hit = true;
                if (Time.time > shoveAgain) { shoveAgain = Time.time + 0.6f; ThrowBack(me, w.At, Mathf.Lerp(30f, 14f, r / w.Far)); shoved += Vector3.up * 9f; Bits.Buzz(true, 0.9f, 0.2f); Bits.Buzz(false, 0.9f, 0.2f); }
            }
        }
        // ---- me ----

        private static void GotMe()
        {
            var pm = PlayerManager.instance;
            if (pm == null || Gym.Inside || StaticVariables.killed || StaticVariables.grabbed || Time.time < safeUntil || !Here) return;
            safeUntil = Time.time + 8f;
            Say(VKill);
            Kit.Kills("The Ymir Founding Titan got you", Frost.YmirTitan);
        }
        /// <summary>How far this line is from one of her touch shapes. 0 = it touches.</summary>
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

        private static void ThrowBack(Vector3 me, Vector3 from, float how) { var away = me - from; away.y = 0f; shoved = away.normalized * how + Vector3.up * how * 0.3f; }
        private static float ToLine(Vector3 p, Vector3 a, Vector3 b) { var l = b - a; return Vector3.Distance(p, a + l * Mathf.Clamp01(Vector3.Dot(p - a, l) / Mathf.Max(1e-6f, l.sqrMagnitude))); }
        /// <summary>How far I am from this hand or foot of her.</summary>
        private static bool Under(int b, int k) { while (b > k) b = parent[b]; return b == k; }      // the fingers belong to the hand
        private static float From(int part, Vector3 me, Vector3 feet)
        {
            float best = 1e9f;
            foreach (var c in caps) if (Under(c.Bone, key[part])) best = Mathf.Min(best, FromCap(c, me, feet, out _));
            return best < 1e8f ? best : ToLine(bone[key[part]].position, me, feet) - 4f;
        }
        private static void Catches(Vector3 me, float dt)
        {
            var feet = me + Vector3.down * 1.4f;
            float t = ActTime, far = Flat(me, shown), up = me.y - shown.y;
            if (phase == Coming)
            {
                if (act == Arise && t < 0.6f) { if (far < (Hard ? 28f : 20f) && up < 90f) GotMe(); else if (far < (Hard ? 180f : 120f) && Time.time > flungAgain) { flungAgain = Time.time + 2f; safeUntil = Mathf.Max(safeUntil, Time.time + 1.5f); Kit.Fling(me, shown, Mathf.Lerp(60f, 14f, (far - 20f) / (Hard ? 160f : 100f))); } }
                return;
            }
            if (phase != Fight) return;
            if (act < 0)                                             // under her feet while she walks
            {
                if ((playing == Walk || playing == Turn) && up < 14f && (From(LFoot, me, feet) < 0.2f || From(RFoot, me, feet) < 0.2f)) GotMe();
                return;
            }
            if (act == Scream)                                       // it throws you off her and away, but it does not kill
            {
                float r = (t - ScreamAt) * 95f;
                if (t > ScreamAt && r < ScreamFar + 20f && far < Mathf.Min(r + 6f, ScreamFar) && far > r - 40f && up < 130f && Time.time > flungAgain) { flungAgain = Time.time + 3f; safeUntil = Mathf.Max(safeUntil, Time.time + 1.2f); Kit.Fling(me, shown, (Hard ? 1.35f : 1f) * Mathf.Lerp(62f, 20f, far / ScreamFar)); Plugin.Show("Her scream throws you away!"); }
                return;
            }
            foreach (var b in Blows)
            {
                if (b.Move != act || t < b.From || t > b.To + 0.3f) continue;
                if (t < b.To && From(b.With - 2, me, feet) < (b.With == LFoot ? 0.8f : 1f) || t < b.To && (act == ReachL || act == ReachR) && From(b.With, me, feet) < 3.2f) { GotMe(); return; }      // from the elbow or the knee down
                if (b.Down > 0f && t > b.Down && up < 11f)            // where it comes down nobody lives, and around it you fly
                {
                    float d = Flat(me, bone[key[b.With]].position);
                    if (d < Crush && t < b.Down + 0.2f) { GotMe(); return; }
                    if (d < 36f && Time.time > shoveAgain) { shoveAgain = Time.time + 0.8f; ThrowBack(me, bone[key[b.With]].position, Mathf.Lerp(32f, 14f, d / 36f)); }
                }
            }
        }

        private static int Closest(Vector3 a, Vector3 b, out float off, out Vector3 at)
        {
            int found = -1; off = 1e9f; at = a;
            if (bone == null) return -1;
            foreach (var c in caps) { float d = FromCap(c, a, b, out var p); if (d < off) { off = d; found = c.Limb; at = p; } }
            if (off < 1f) { var e = Nape; for (int i = 0; i <= 4; i++) if (Vector3.Distance(Vector3.Lerp(a, b, i * 0.25f), e) < 3.8f) { off = 0f; at = Vector3.Lerp(a, b, i * 0.25f); return 2; } }
            return found;
        }
        /// <summary>This part of her can be hurt just now. 0 1 her ankles, 2 her nape.</summary>
        private static bool Counts(int limb) => limb == 2 ? NapeOpen : (limb == 0 || limb == 1) && phase == Fight && !IsDown;
        private static string Where() => IsDown ? "Only her nape counts now" : "Only her nape and her ankles count";
        private static void Hurt(int limb, float amount, Vector3 at, bool blade = false)
        {
            if (limb == 2 && plate01 > 0f) { Kit.Dull(at); Debris(at, 2, 6f); Plugin.Show($"The bone over her nape: {100f * plate01:0}% left"); Bits.Buzz(true, 0.7f, 0.1f); Bits.Buzz(false, 0.7f, 0.1f); if (Games.Host) Damage(limb, amount, Me); else Link.SendOwn("ymir", 1, limb, amount, at); return; }
            Kit.Cut(at, amount);
            if (limb == 2) { life.Struck(root.transform, at, 5f); Plugin.Show($"Her nape! {(IsDown ? amount : amount * Standing):0}"); Bits.Buzz(true, 1f, 0.2f); Bits.Buzz(false, 1f, 0.2f); }
            else if (!blade && !Kit.SpearNow) Plugin.Show($"{amount:0}");
            if (Games.Host) Damage(limb, amount, Me); else Link.SendOwn("ymir", 1, limb, amount, at);
        }
        /// <summary>What of her this line cuts, of all that can be hurt just now. -1: nothing. past: it goes into another part of her, and that does nothing.</summary>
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
            if (Counts(2)) { var e = Nape; for (int i = 0; i <= 4; i++) { var s = Vector3.Lerp(a, b, i * 0.25f); float d = Vector3.Distance(s, e) - NapeWide; if (d < (found == 2 || d <= 0f ? best : Mathf.Min(best, reach))) { best = d; found = 2; at = s; } } }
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
                if (!Cuts.In(Cuts.Who.Ymir, h)) continue;
                int force = Cuts.Force(h);
                Cuts.Done(pm, h, force, limb == 2 && plate01 <= 0f ? Cuts.Weak : Cuts.Armour);
                Hurt(limb, force, at, true);
            }
        }
        /// <summary>A thunder spear went off here: only close to her nape it does something.</summary>
        internal static void Speared(Vector3 p, int amount)
        {
            if (!(Here && phase == Fight) || bone == null || Vector3.Distance(p, Nape) > NapeWide + 3f) return;
            if (Counts(2)) Hurt(2, amount, p); else Past(p);
        }

        internal static void Thrown(Vector3 p, float reach, int amount)
        {
            if (!(phase == Fight) || Time.time < nextThrown) return;
            int limb = Hit(p, p, Mathf.Min(reach, 6f), out var at, out bool past);
            if (limb < 0) { if (past || Closest(p, p, out float off, out at) >= -1 && off <= reach) { nextThrown = Time.time + 0.4f; Past(at); } return; }
            nextThrown = Time.time + 0.4f;
            Hurt(limb, amount, at);
        }
        internal static bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found)
        {
            found = Vector3.zero;
            if (phase != Fight || bone == null) return false;
            float least = 0.8f; bool any = false;
            foreach (int k in new[] { Neck, LFore, RFore, LFoot, RFoot })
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
            if (phase == Over && (passage.Going ? passage.Gone : Time.time - phaseAt > OverFor)) { Remove(); return; }
            if (phase == Off || !Build()) return;
            var pm = PlayerManager.instance;
            bool have = pm != null && pm.centerEyeAnchor != null;
            if (Vector3.Distance(shown, pos) > 60f) shown = pos;
            shown = Vector3.Lerp(shown, pos, 1f - Mathf.Exp(-6f * dt));
            syaw = Mathf.LerpAngle(syaw, yaw, 1f - Mathf.Exp(-5f * dt));
            if (phase == Coming && passage.New) { if (Time.time - phaseAt < 1.5f) passage.Come(shown); }
            float over = phase == Over && !passage.Going ? Time.time - phaseAt : -1f;
            root.transform.SetPositionAndRotation(shown + Vector3.down * (over >= 0f ? Sinks(over) : act == Arise ? 34f * (1f - Mathf.SmoothStep(0f, 1f, ActTime / 3.4f)) : passage.Sinks(-1f, OverFor)), Quaternion.Euler(0f, syaw, 0f));
            root.transform.localScale = Vector3.one * (over >= 0f ? 1f : passage.Size(-1f, OverFor));
            if (over < 0f) passage.Steam(bone, shown, -1f, OverFor);
            Pose(dt);
            life.Move(root.transform, bone, parent, restTurn, key[Chest], key[Neck], key[Head], Eyes_(), act < 0 || act >= ReachL && act <= Palm && ActTime < 0.9f || act == Spears && ActTime < ThrowAt ? 0.75f : 0f, act < 0 ? 1f : 0.2f, 3.6f, dt);
            Looks(dt);
            var me = have ? pm.centerEyeAnchor.transform.position : Vector3.zero;
            Holds(dt);
            Shards(me, have && !Gym.Inside); if (phase == Off || bone == null) return; Waves(me, have && !Gym.Inside);
            if (shoved.magnitude > 0.5f && have && !Gym.Inside) { Bits.Push(shoved * dt); shoved *= Mathf.Exp(-2.4f * dt); } else shoved = Vector3.zero;
            says.Follow(bone[key[Head]].position);
            if (!Here || !have || Gym.Inside) return;
            Catches(me, dt);
            if (root != null) Blades(pm);
        }
        /// <summary>For the host: every house around her.</summary>
        private static void Razes(float far)
        {
            if (!Games.Host) return;
            for (int i = 0; i < 9; i++) Ruins.Smash(shown + Vector3.up * 4f, far * (i + 1) / 9f, 8);
        }
        /// <summary>Beaten, she goes down into her own sand: so deep she is.</summary>
        private static float Sinks(float over) => over < 4.6f ? 0f : 56f * Mathf.Pow(Mathf.Clamp01((over - 4.6f) / (OverFor - 5.4f)), 1.25f);
        /// <summary>For the host: where they come out and at whom.</summary>
        private static void Calls()
        {
            var goal = Place(target, out var head) ? head : shown + Ahead(yaw) * 60f;
            float far = Flat(goal, shown); int seed = Rolls(1 << 19) * 2 + (far < 52f ? 0 : 1);
            Link.SendOwn("ymir", 4, seed, shown, goal, SpikesNow, Warning); Grows(seed, shown, goal, SpikesNow, Warning);
        }
        private static void Looks(float dt)
        {
            if (act == Arise && Cue(0, 0f)) { Ring(shown, phase == Coming ? 1.8f : 1f); if (phase == Coming) Razes(Hard ? 60f : 40f); }
            if (act == Arise && Cue(1, 2.6f)) Speaks(VSigh);
            if (act == Arise && ActTime < 4f && Time.time > glowNext) { glowNext = Time.time + 0.1f; var d = Ahead(UnityEngine.Random.Range(0f, 360f)); Air.Add(Air.Glow, true, shown + Vector3.up * UnityEngine.Random.Range(2f, 40f), Vector3.up * 6f, 0.7f, 26f, 14f, 0f, 0f, 0f, Lit(0.35f)); Air.Smoke(shown + d * UnityEngine.Random.Range(8f, 20f) + Vector3.up * 2f, d * 9f + Vector3.up * 5f, 15f, 2.2f, Sand); }
            if (act == Spikes)
            {
                var p = bone[key[RHand]].position; p.y = shown.y + 0.4f;
                if (Cue(0, TouchAt)) { Sfx.Play("coloslam2", p, 0.7f, 160f, 0.8f); Dust(p, 15f, 8); if (Games.Host) Calls(); }
                if (Mad && Cue(1, SecondAt) && Games.Host) Calls();     // at half her health they come twice
                if (ActTime > TouchAt - 0.3f && ActTime < 4.5f && Time.time > glowNext) { glowNext = Time.time + 0.1f; Air.Add(Air.Glow, true, p + Vector3.up, Vector3.zero, 0.3f, 16f, 22f, 0f, 0f, 0f, Lit(0.6f)); }
            }
            if (act == Spears)
            {
                if (ActTime > 0.7f && ActTime < ThrowAt && Time.time > glowNext) { glowNext = Time.time + 0.1f; Air.Add(Air.Glow, true, bone[key[RHand]].position, Vector3.zero, 0.3f, 12f, 17f, 0f, 0f, 0f, Lit(0.5f)); }
                if (Cue(0, 0.7f)) Sfx.Play("ymirglow", bone[key[RHand]].position, 0.8f, 220f, 1.3f);
                if (Games.Host && Cue(1, ThrowAt))
                {
                    var goal = Place(target, out var head) ? head + Vector3.down * 1.4f : shown + Ahead(yaw) * 90f;
                    goal.y = Frost.Ground(goal, goal.y);
                    var from = bone[key[RHand]].position + Ahead(syaw) * 5f; int seed = Rolls(1 << 20);
                    Link.SendOwn("ymir", 5, seed, from, goal, SpearsNow); Hurls(seed, from, goal, SpearsNow);
                }
            }
            if (act == Harden)
            {
                if (ActTime > 0.5f && ActTime < 2.1f && Time.time > glowNext) { glowNext = Time.time + 0.1f; Air.Add(Air.Glow, true, Nape, Vector3.zero, 0.3f, 12f, 18f, 0f, 0f, 0f, Lit(0.6f)); }
                if (Cue(0, 1f)) Sfx.Play("ymirglow", Nape, 1f, 200f, 0.8f);
                if (Games.Host && Cue(1, 1.6f)) { plate01 = 1f; plateUntil = Time.time + PlateFor; soon = true; }
            }
            if (act == Scream && Cue(0, ScreamAt - 0.1f))
            {
                Speaks(VScream); var h = bone[key[Head]].position; int n = Detail.Much(30);
                for (int i = 0; i < n; i++) { var d = Ahead(i * 360f / n); Air.Smoke(shown + d * 10f + Vector3.up * UnityEngine.Random.Range(1f, 5f), d * 80f, 15f, 1.5f, i % 2 == 0 ? White : Sand); if (i % 2 == 0) Air.Smoke(h + d * 4f, d * 62f + UnityEngine.Random.insideUnitSphere * 14f, 13f, 1.2f, White); }
                Air.Add(Air.Glow, true, h, Vector3.zero, 0.7f, 20f, 90f, 0f, 0f, 0f, Lit(0.5f));
                waves.Add(new Wave { At = shown, Born = Time.time, Far = ScreamFar, Hit = true });
                if (Games.Host) Ruins.Smash(shown + Vector3.up * 4f, 45f, 8);
            }
            if (act == Down && Cue(2, 1.6f) || act == Killed && Cue(2, 2.6f)) { var p = shown + Ahead(syaw) * 14f; Sfx.Play("coloslam1", p, 0.9f, 240f, 0.95f); Dust(p, 24f, 16); Debris(p, 10, 12f); }
            for (int i = 0; i < Blows.Length; i++)
            {
                var b = Blows[i];
                if (b.Move != act) continue;
                int n = 4 + i % 12;
                var p = bone[key[b.With]].position;
                if (Cue(n, Mathf.Max(0f, b.From - 0.2f))) Sfx.Play("coloswing", p, 0.8f, 170f, UnityEngine.Random.Range(0.75f, 0.95f));
                if (b.Down > 0f && Cue(n + 12, b.Down)) { p.y = shown.y + 0.5f; Ape.Torn(p, 1.4f); Sfx.Play(Rolls(2) == 0 ? "coloslam1" : "coloslam2", p, 1f, 210f, UnityEngine.Random.Range(0.95f, 1.15f)); Dust(p, 24f, 12); Debris(p, 10, 15f); if (Games.Host) Ruins.Smash(p + Vector3.up * 2f, 13f, 8);
                    waves.Add(new Wave { At = p, Born = Time.time, Far = act == Stomp ? 80f : 70f }); }       // a wave over the ground
                else if (b.Down <= 0f && Games.Host && ActTime > b.From && ActTime < b.To && p.y < shown.y + 25f && Rolls(5) == 0) Ruins.Smash(p, 9f, 5);
            }
            if (phase == Over && !passage.Going)                     // the edge where she turns into sand climbs up her, because she sinks into it
            {
                float t = Time.time - phaseAt;
                if (t > 3.4f && t < OverFor - 0.6f && Time.time > nextPuff)
                {
                    nextPuff = Time.time + 0.09f; if (Cue(3, 4.4f)) Sfx.Play("ymirkill1", shown, 0.8f, 220f, 0.6f);
                    for (int i = Detail.Much(4); i > 0; i--) { var d = Ahead(UnityEngine.Random.Range(0f, 360f)); Air.Smoke(shown + Ahead(syaw) * 12f + d * UnityEngine.Random.Range(3f, 17f) + Vector3.up * UnityEngine.Random.Range(0f, 4f), d * 5f + Vector3.up * 2f, 13f, 2.4f, i % 2 == 0 ? Sand : Dark); }
                    if (Rolls(2) == 0) Debris(shown + Ahead(syaw) * 12f + UnityEngine.Random.insideUnitSphere * 9f, 1, 6f);
                    Sandy(2);
                }
            }
            else if (Time.time > nextPuff) { nextPuff = Time.time + 0.7f; Sandy(1); }      // a little sand always runs off her
            if (playing == Walk || playing == Turn)                  // her steps
            {
                int foot = bone[key[LFoot]].position.y < bone[key[RFoot]].position.y ? 0 : 1;
                if (foot != footWas)
                {
                    if (footWas >= 0) { var p = bone[key[foot == 0 ? LFoot : RFoot]].position; p.y = shown.y + 0.3f; Sfx.Play(foot == 0 ? "colostep1" : "colostep2", p, playing == Walk ? 0.8f : 0.5f, 150f, UnityEngine.Random.Range(1.0f, 1.12f)); Dust(p, 10f, 7); if (Games.Host) Ruins.Smash(p + Vector3.up * 3f, 8f, 5); }
                    footWas = foot;
                }
            }
        }
    }
}
