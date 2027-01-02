// The Eren Founding Titan: a skeleton 267 metres long and 120 high, carried by 88 pairs of ribs. The body is made from "AoT 4 - Eren Founding Titan (F.V) (3D Model)" by HiGuys920 (Sketchfab,
// licence CC BY 4.0), with a new mesh, skeleton, pictures and moves made for this mod.
// He walks slowly over everything. You hook on to his ribs, climb up to his spine and walk along it to his nape behind the head: it counts all the time, but not much while he stands.
// Cut the ribs of one side, left or right, until they give way: then he sinks to that side, and his nape is close to the ground and free.
// Steam comes out of his ribs and fills the cage under him, but never his spine. On his spine the two rows of spikes close over you, stretch after stretch, from the tail to the nape: jump off when they open.
// With half of his health left everything goes faster. If the map is too small for him he comes smaller: see Settle.
// The same numbers and messages as founder.c of the Quest version: change them only in both. The host moves him and counts. Every player's own game says whether he got that player.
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
    internal static class Founder
    {
        internal const string Name = "Eren Founding Titan", Stat = "founder", Credit = "Eren Founding Titan: made from \"AoT 4 - Eren Founding Titan (F.V) (3D Model)\" by HiGuys920 on Sketchfab, licence CC BY 4.0. Changed: new mesh, skeleton, pictures and moves.";
        // the moves, in the order of the packs
        private const int Idle = 0, Walk = 1, Turn = 2, StabL = 3, StabR = 4, SweepL = 5, SweepR = 6, Spikes = 7, Swing = 8, Rain_ = 9, Steam = 10, Scream = 11, DownL = 12, DownR = 13, Killed = 14, Arise = 15, Acts = 16;
        private const int Off = 0, Coming = 1, Fight = 2, Over = 3;
        private const int VRoar = 0, VHurt = 1, VKill = 2, VCreak = 3;
        // ---- the numbers, the same as in founder.c ----
        private const int Numbers = 17;
        private const float Health = 24000f /* his nape on hard, for every place in the server */, Worn = 4500f, WornMore = 2250f /* the ribs of one side on hard: alone, and for every place more. The normal one has half of all */, HeldFor = 8f /* so much longer he stays down */, SteamFor = 4f, Standing = 0.4f /* his nape while he stands */;
        private const float NapeWide = 4.6f, Safe_ = 12f, Forgets = 620f, Speed = 7.5f, TurnsBy = 7f /* as the moves were made: metres and degrees a second */, HotFor = 1.5f, OverFor = 14f;
        private const float StabAt = 1.76f, SteamAt = 1.3f, ScreamAt = 1.5f, RainAt = 1.6f, RainAgain = 2.1f, Row = 14.5f /* a group of ribs is so wide to both sides of its bone */;
        private static readonly float[] Lasts = { 0f, 0f, 0f, 4.4f, 4.4f, 4.4f, 4.4f, 5.4f, 4.4f, 4.4f, 3.6f, 3.6f, 6.8f, 6.8f, 1e9f, 4.6f };
        private static readonly float[] SpikeAt = { 3.3f, 2.8f, 2.3f, 1.8f, 1.3f };             // when the spikes of each stretch close, the first one is the one behind his nape
        private static readonly float[] SpikeEnd = { 58.5f, 17f, -23.5f, -64f, -200f };         // and where each stretch ends
        private static readonly float[] Drop = { 0.9f, 1.32f, 1.74f, 2.16f, 2.58f, 3f, 3.42f };  // when each group of ribs falls, when he is beaten
        private static readonly float[] Probes = { 0f, 0f, 0f, 130f, 0f, 60f, 0f, -60f, 0f, -120f, -45f, 25f, 45f, 25f };      // x and z of the places that have to be inside the map
        private static readonly Kit.Voice says = new Kit.Voice("founroar|founhurt1,founhurt2|founkill|founcreak1,founcreak2", new[] { 1f, 1f, 1f, 0.9f }, new[] { 1f, 1f, 1f, 1f });

        // ---- what is in the packs ----
        private sealed class Move { internal int Frames; internal float Ends; internal bool Loop; internal Vector3[] Hip; internal Quaternion[] Turn; }
        private sealed class Cap { internal int Bone, Limb; internal Vector3 A, B; internal float R; internal bool Plank => Limb == 0 || Limb == 1; }      // the ribs are planks: as thick as R, and Row to both sides along the bone's own z
        private const int Parts = 3;                                 // bone, head, hair with sinews and spine
        private const int Hips = 0, Head = 1, Chest = 14, Neck = 15;
        private const int F3 = 3, Hair1 = 10, Hair2 = 11, Groups = 7;
        private static int Low(int side, int k) => (side == 0 ? 21 : 35) + 2 * k;                // the lower half of a group of ribs, front to back. The upper half is the bone before it
        private static int bones; private static int[] parent, key; private static Vector3[] restAt; private static Quaternion[] restTurn;
        private static Cap[] caps; private static Vector3 napeAt; private static Move[] moves; private static float fps; private static Mesh mesh;
        private static readonly Vector3[] tipAt = new Vector3[Groups * 2];                       // where the ribs of a group touch the ground, in its lower bone
        private static bool had;

        private static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static bool Read()
        {
            if (had) return true;
            var b = Forest.Bytes("founder.pak");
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
                foreach (var c in caps) for (int i = 0; i < Groups * 2; i++) if (c.Plank && c.Bone == Low(i / Groups, i % Groups)) tipAt[i] = c.B;      // the last one of the bone
                moves = new Move[r.ReadInt32()];
                fps = r.ReadInt32();
                for (int m = 0; m < moves.Length; m++)
                {
                    var o = moves[m] = new Move { Frames = r.ReadInt32(), Ends = r.ReadSingle(), Loop = r.ReadInt32() != 0 };
                    o.Hip = new Vector3[o.Frames]; o.Turn = new Quaternion[o.Frames * bones];
                    for (int f = 0; f < o.Frames; f++)
                    {
                        o.Hip[f] = V3(r); r.ReadSingle(); r.ReadSingle();                        // no move carries him along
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
                mesh = new Mesh { name = "DoggoLeveling_FounderTitan", hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = no, uv = u, tangents = ta, boneWeights = w, bindposes = bind, subMeshCount = Parts };
                for (int k = 0; k < Parts; k++) { var t = new int[r.ReadInt32()]; for (int i = 0; i < t.Length; i++) t[i] = r.ReadUInt16(); if (t.Length % 2 == 1) r.ReadUInt16(); mesh.SetTriangles(t, k); }
            }
            had = true;
            return true;
        }

        private static readonly Material[] looks = new Material[Parts];
        private static readonly string[] Pictures = { "bone", "head", "hair" };
        private static bool Painted()
        {
            const string who = "founder_";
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
                    m.SetFloat("_Glossiness", i == 2 ? 0.3f : 0.22f); m.SetFloat("_Metallic", 0f);
                }
                looks[i] = m;
            }
            return true;
        }

        // ---- how it stands ----
        private static int phase, act = -1, flags, target = -1, cues, lastAct, pick /* which ribs stab: -1 to 2, from the front to the back */;
        private static float size = 1f, rate = 1f, phaseAt, actAt, health, most, part01, wornL, wornR, yaw, heard, nextSend, nextFull, quiet, nextAttack, nextTarget, nextWay, lastHurt, safeFrom, nextGrunt, nextSteam, nextScream;
        private static Vector3 pos, home, roam;
        private static bool hunting, leads, soon; private static int angryAt; private static float angryUntil;
        private const int Walks = 1, Turns = 2, Left = 4, Back = 8;
        // where he may go: looked at one after the other, ten times a second
        private static readonly bool[] may = new bool[4]; private static int looksAt, inside; private static float nextLook, backUntil;
        private const int Ahead_ = 0, Behind = 1, ToLeft = 2, ToRight = 3;
        // what I see
        private static GameObject root; private static Transform[] bone;
        private static Vector3 shown, hipWas, hipNow, shoved; private static float syaw, moveTime, blendAt, blendFor, oldTime, oldPace, safeUntil, nextThrown, shoveAgain, toldOnly, nextPuff, hot, hissAt, flungAgain, nextStep, nextCrush;
        private static int playing = -1, before = -1, crush;
        private static Quaternion[] was, now;
        private static readonly bool[] up_ = new bool[Groups * 2]; private static readonly float[] landed = new float[Groups * 2];
        private static int rides = -1; private static Vector3 ridesAt, rodeAt;                   // the bone I stand on
        private sealed class Stone { internal GameObject Go; internal Vector3 From, Way, To, Spin; internal float Born, Lasts, Wide, Next; internal bool Piece; }
        private sealed class Wave { internal Vector3 At; internal float Born, Far, Next; internal bool Hit; }        // it runs over the ground from where he struck
        private static readonly List<Wave> waves = new List<Wave>();
        private static readonly List<Stone> stones = new List<Stone>();

        internal static bool Here => phase > Off && phase < Over;
        internal static Vector3 At => shown;
        internal static float Left01 => phase == Coming ? 1f : part01;
        internal static bool Is(Collider c) => root != null && c != null && c.transform.IsChildOf(root.transform);
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        private static bool Hard => Frost.HardOf(Frost.FounderTitan);
        private static float Whole => Health * Frost.Slots * (Hard ? 1f : 0.5f);
        private static float Ribs => (Worn + WornMore * (Frost.Slots - 1)) * (Hard ? 1f : 0.5f);
        private static bool IsDown => act == DownL || act == DownR;
        private static bool Mad => part01 < 0.5f;
        private static float Quick => (Hard ? 1.04f : 0.88f) * (Mad ? 1.2f : 1f);               // never more than 1.25: every warning stays at least a second long
        private static float ActTime => (Time.time - actAt) * rate;                              // in the time of the moves
        /// <summary>In some moves he stays for a while: he lies there and breathes, or steams.</summary>
        private static float ClockOf(int m, float t)
        {
            float from = m == DownL || m == DownR ? 3.6f : m == Steam ? 1.9f : 1e9f, held = m == Steam ? SteamFor : HeldFor;
            return t < from ? t : t > from + held ? t - held : from - 0.25f * (1f - Mathf.Cos((t - from) * 6.2832f / (held * 0.25f)));
        }
        private static bool Steams => act == Steam && ActTime > SteamAt && ActTime < 2.4f + SteamFor;
        private static bool NapeOpen => phase == Fight;
        private static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        private static Vector3 Ahead(float y) => Quaternion.Euler(0f, y, 0f) * Vector3.forward;
        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private static Vector3 Nape => bone[key[Neck]].TransformPoint(napeAt);
        private static Vector3 Tip(int i) => bone[Low(i / Groups, i % Groups)].TransformPoint(tipAt[i]);
        /// <summary>A place as he sees it: x to his right, z ahead, in the metres of the big one.</summary>
        private static Vector3 Local(Vector3 p, Vector3 at, float y) => Quaternion.Euler(0f, -y, 0f) * (p - at) / size;

        private static readonly Kit.Passage passage = new Kit.Passage(6);
        private static readonly Kit.Life life = new Kit.Life();
        internal static void Clear() { life.Clear(); passage.Clear(); phase = Off; act = playing = rides = -1; flags = 0; root = null; foreach (var s in stones) if (s.Go != null) Object.Destroy(s.Go); bone = null; leads = hunting = false; shoved = Vector3.zero; hot = 0f; stones.Clear(); waves.Clear(); Array.Clear(up_, 0, up_.Length); Array.Clear(landed, 0, landed.Length); }
        private static void Remove()
        {
            if (root != null) Object.Destroy(root);
            says.Stop();
            Clear();
            quiet = Time.time + 2f;
        }

        internal static string Status()
        {
            if (phase == Coming) return "The Eren Founding Titan is coming!";
            if (phase != Fight) return "He is not here.";
            string h = $"Eren Founding Titan: his nape {Mathf.CeilToInt(100f * part01)}%. ";
            if (act == Steam) return h + "Steam! Away from his ribs, and out from under him.";
            if (act == Spikes) return h + "The spikes on his back are closing! Jump off his spine.";
            if (IsDown) return h + "He has sunk down! Cut his nape!";
            return h + $"Climb his spine and cut his nape, or cut the ribs of one side: left {Mathf.FloorToInt(100f * wornL)}%, right {Mathf.FloorToInt(100f * wornR)}% done.";
        }

        // ---- inside the map ----

        /// <summary>Titans can walk here, or close by: a house on the way is no hole in the map.</summary>
        private static bool Inside(Vector3 p)
        {
            p.y = Frost.Ground(p, pos.y);
            return Ways.Ground(p) || Ways.Ground(p + Vector3.right * 13f) || Ways.Ground(p + Vector3.left * 13f) || Ways.Ground(p + Vector3.forward * 13f) || Ways.Ground(p + Vector3.back * 13f);
        }
        /// <summary>How many places of him are inside the map if he stands like this. 7 = all of him.</summary>
        private static int Fits(Vector3 p, float y)
        {
            int n = 0; var q = Quaternion.Euler(0f, y, 0f);
            for (int i = 0; i < Probes.Length; i += 2) if (Inside(p + q * new Vector3(Probes[i], 0f, Probes[i + 1]) * size)) n++;
            return n;
        }
        private static readonly RaycastHit[] wall = new RaycastHit[16];
        /// <summary>The great walls stop him: something solid at the height of 34 metres, in front of him or behind him.</summary>
        private static bool Walled(bool behind)
        {
            var way = Ahead(yaw) * (behind ? -1f : 1f);
            int n = Physics.RaycastNonAlloc(pos + way * (behind ? 95f : 80f) * size + Vector3.up * 34f, way, wall, 62f * size, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = wall[i].collider;
                if (c == null || c is CharacterController || c.attachedRigidbody != null || wall[i].normal.y > 0.55f || Kit.Part(c) || c.GetComponentInParent<PhotonView>() != null) continue;
                return true;
            }
            return false;
        }
        /// <summary>A step or a turn is allowed if no more of him is outside after it than now. So he always stays inside, or comes back in.</summary>
        private static void Looks_(float t)
        {
            if (t < nextLook) return;
            nextLook = t + 0.1f;
            int k = looksAt; looksAt = (looksAt + 1) % 5;
            if (k == 4) { inside = Fits(pos, yaw); return; }
            may[k] = (k > Behind || !Walled(k == Behind)) && Fits(k == Ahead_ ? pos + Ahead(yaw) * 10f * size : k == Behind ? pos - Ahead(yaw) * 10f * size : pos, k == ToLeft ? yaw - 7f : k == ToRight ? yaw + 7f : yaw) >= inside;
        }
        /// <summary>How big he is on this map, and how he stands: the biggest of 100, 80 and 60 percent with which all of him is inside the map, whichever way he looks. If he never is, he has 60 percent and stands as well as he can.</summary>
        private static void Settle()
        {
            float facing = yaw; int best = -1; Vector3 at = pos, there = pos; float how = yaw;
            for (int s = 0; s < 3; s++)
            {
                size = 1f - 0.2f * s;
                for (int k = 0; k < 8; k++) { float y = facing + 45f * k; int n = Fits(at, y); if (n == 7) { yaw = y; return; } if (s == 2 && n > best) { best = n; how = y; there = at; } }
            }
            for (int d = 0; d < 4; d++)                              // a bit to the side
            {
                var p = at + Ahead(facing + 90f * d) * 35f;
                if (!Inside(p)) continue;
                for (int k = 0; k < 8; k++) { float y = facing + 45f * k; int n = Fits(p, y); if (n > best) { best = n; how = y; there = p; } }
            }
            pos = there; yaw = how;
        }

        // ---- the menu ----

        internal static void Summon(Vector3 where)
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null || Time.time < quiet) { Plugin.Say("Not now. Try again in a moment", true); return; }
            Remove();
            if (!Read() || !Painted()) { Plugin.Say("Not ready yet. Try again in a moment", true); return; }
            quiet = 0f; leads = true;
            pos = where;
            var stand = pm.bossSpawn != null ? pm.bossSpawn : pm.armouredSpawn;
            yaw = stand != null ? stand.eulerAngles.y : 180f;
            Ways.Who = 9; Ways.Clear();
            Settle();
            pos.y = Frost.Ground(pos, where.y); home = shown = pos; syaw = yaw;
            most = health = Whole;
            part01 = 1f; wornL = wornR = 0f; target = -1; lastHurt = -100f; nextWay = safeFrom = nextLook = backUntil = 0f; angryUntil = 0f; lastAct = -1; pick = 0; inside = 7; looksAt = 0;
            for (int i = 0; i < 4; i++) may[i] = false;
            nextAttack = Time.time + 6f; nextSteam = Time.time + 20f; nextScream = Time.time + 25f;
            Next(Coming);
            Do(Arise);
            Tell(true);
            Link.Announce("The Eren Founding Titan is here!");
        }
        internal static void Dismiss() { if (!Games.Host || phase == Off) return; Link.SendOwn("found", 2, 0); Escapes(); }
        private static void Escapes() { if (!Here || root == null) { Remove(); return; } Plugin.Show("The Eren Founding Titan turns to dust!"); Cloud(24); phase = Over; phaseAt = Time.time; act = -1; flags = 0; leads = false; passage.Go(shown); }
        internal static void Weaken(int percent)
        {
            if (!Games.Host || phase != Fight) { Plugin.Say("Not now: he can't be hurt", true); return; }
            health = Mathf.Max(1f, health * (100 - Mathf.Clamp(percent, 0, 99)) / 100f);
            part01 = health / most; soon = true;
            Plugin.Say($"The Eren Founding Titan lost {percent}% of his health");
        }

        // ---- the host ----

        private static void Next(int to) { phase = to; phaseAt = Time.time; soon = true; }
        private static void Do(int what) { act = what; actAt = Time.time; rate = what >= StabL && what <= Scream ? Quick : 1f; cues = 0; soon = true; }
        private static void Say(int what) { Link.SendOwn("found", 3, what); Speaks(what); }
        private static int Rolls(int n) => UnityEngine.Random.Range(0, n);
        private static float Wait(float a, float b) => UnityEngine.Random.Range(a, b) * (Hard ? 1f : 2.1f) / Quick;
        private static void Tell(bool sure)
        {
            float t = Time.time;
            soon = false; nextSend = t + 0.125f; heard = t;
            var f = new[] { size, phase, pos.x, pos.y, pos.z, yaw, act, act >= 0 ? t - actAt : 0f, part01, flags, hunting ? target : -1, wornL, wornR, pick, t - phaseAt, most, rate };
            if (sure) Link.SendOwn("found", 0, f); else Link.SendFast("found", 0, f);
        }

        private static float ActLasts => Lasts[act] + (IsDown ? HeldFor : act == Steam ? SteamFor : 0f);
        private static void Lead(float dt)
        {
            float t = Time.time;
            if (!leads) { leads = true; health = part01 * most; home = pos; nextAttack = t + 3f; nextSteam = t + 12f; nextScream = t + 18f; safeFrom = 0f; Ways.Who = 9; Ways.Clear(); }
            if (act >= 0 && ActTime > ActLasts)
            {
                int done = act;
                act = -1; soon = true;
                if (done == DownL || done == DownR) { safeFrom = t + Safe_; nextAttack = t + 1f; }
                if (done == Steam) nextSteam = t + Wait(17f, 24f);
            }
            if (phase == Coming) { if (act < 0) Next(Fight); }
            else if (phase == Fight) { Looks_(t); Find(t); Hunts(t, dt); }
            pos.y = Mathf.MoveTowards(pos.y, Frost.Ground(pos, pos.y), 6f * dt);
            if (t > nextFull) { nextFull = t + 3f; Tell(true); } else if (t > nextSend || soon) Tell(soon);
        }

        private static void Find(float t)
        {
            if (t < nextTarget) return;
            nextTarget = t + 0.5f;
            float whole = Whole;
            if (health > 0f && Mathf.Abs(whole - most) > 1f) { health = Mathf.Max(1f, health * whole / most); most = whole; soon = true; }
            target = -1; float near = 1e9f;
            foreach (var kv in Games.Places())
            {
                if (!Frost.Sees(PhotonNetwork.CurrentRoom.GetPlayer(kv.Key)) || Gym.Contains(kv.Value) || kv.Key == Me && StaticVariables.killed) continue;
                float d = Flat(kv.Value, pos) - (kv.Key == angryAt && t < angryUntil ? 60f : 0f);
                if (d < near) { near = d; target = kv.Key; }
            }
            hunting = target >= 0 && (near < Forgets || t < lastHurt + 10f);
        }

        private static readonly int[] can = new int[24]; private static int cans;
        private static void May(int what, int chance) { if (what == lastAct) chance = (chance + 1) / 2; for (; chance > 0 && cans < can.Length; chance--) can[cans++] = what; }
        private static void Hunts(float t, float dt)
        {
            flags = 0;
            if (act >= 0) return;
            if (!(Place(target, out var head) && hunting))
            {
                if (t > nextWay) { nextWay = t + 40f; roam = home + new Vector3(UnityEngine.Random.Range(-120f, 120f), 0f, UnityEngine.Random.Range(-120f, 120f)); }
                Goes(roam, t, dt);
                return;
            }
            var l = Local(head, pos, yaw); float side = Mathf.Abs(l.x), far = Flat(head, pos) / size;
            bool long_ = l.z > -112f && l.z < 100f, on = side < 13f && l.y > 36f && l.z > -118f && l.z < 128f, under = side < 47f && long_ && !on && l.y < 60f;
            if (t > nextAttack)
            {
                cans = 0;
                if (on) { May(Spikes, 7); if (l.z > 60f && t > nextScream) May(Scream, 3); }
                else if (under) { if (t > nextSteam) May(Steam, 6); May(l.x < 0f ? StabL : StabR, 2); if (l.z > 90f) May(Swing, 3); }
                else if (side < 88f && l.z > -75f && l.z < 82f) { May(l.x < 0f ? StabL : StabR, 4); if (l.y < 40f && side < 82f) May(l.x < 0f ? SweepL : SweepR, 3); if (t > nextSteam && side < 62f) May(Steam, 3); }
                if (!on && l.z > 92f && l.z < 148f && side < 55f) May(Swing, 6);
                if (!on && far > 55f && far < 420f) May(Rain_, far > 110f ? 5 : 2);
                if (t > nextScream && far < 170f) May(Scream, 1);
                if (cans > 0)
                {
                    int b = can[Rolls(cans)];
                    if (b == StabL || b == StabR) pick = l.z > 33f ? -1 : l.z > 4f ? 0 : l.z > -25f ? 1 : 2;
                    if (b == Scream) nextScream = t + Wait(16f, 26f);
                    if (b == Steam) Link.Announce("Steam out of his ribs! Get away from them, and out from under him!");
                    lastAct = b; Do(b); nextAttack = t + Lasts[b] / rate + (b == Steam ? SteamFor / rate : 0f) + (Mad ? Wait(0.2f, 0.8f) : Wait(0.7f, 1.8f));
                    if (Rolls(3) == 0) Say(VCreak);
                    return;
                }
            }
            Goes(head, t, dt);
        }
        /// <summary>He walks to it, over everything in his way. Where the map ends he turns on the spot, or steps back to have room for it.</summary>
        private static void Goes(Vector3 there, float t, float dt)
        {
            float far = Flat(there, pos), off = Mathf.DeltaAngle(yaw, YawOf(there - pos)), fast = Speed * Quick * size * dt, turn = TurnsBy * Quick * dt;
            bool left = off < 0f, turns = may[left ? ToLeft : ToRight];
            if (t < backUntil && may[Behind]) { flags = Walks | Back; pos -= Ahead(yaw) * fast; return; }
            if (far > 70f * size && Mathf.Abs(off) < 42f && may[Ahead_])
            {
                if (turns && Mathf.Abs(off) > 3f) yaw = Mathf.MoveTowardsAngle(yaw, yaw + off, turn * 0.5f);
                flags = Walks; pos += Ahead(yaw) * Mathf.Min(fast, far - 70f * size); return;
            }
            if (Mathf.Abs(off) > 9f && far > 30f * size)
            {
                if (turns) { flags = Turns | (left ? Left : 0); yaw = Mathf.MoveTowardsAngle(yaw, yaw + off, turn); return; }
                if (may[Behind]) { backUntil = t + 4f; return; }
                if (may[Ahead_]) { flags = Walks; pos += Ahead(yaw) * fast; return; }
                if (may[left ? ToRight : ToLeft]) { flags = Turns | (left ? 0 : Left); yaw += left ? turn : -turn; }      // the other way round
            }
        }

        /// <summary>Somebody hit him. limb: 0 the ribs on his left, 1 on his right, 2 nape, -1 the rest.</summary>
        private static void Damage(int limb, float amount, int who)
        {
            float t = Time.time;
            if (phase != Fight || !(amount > 0f) || limb < 0 || limb > 2) return;
            lastHurt = t; angryAt = who; angryUntil = t + 5f; soon = true;
            if (limb == 2)
            {
                bool calm = !Mad;
                health -= amount * (IsDown ? 1f : Standing);
                part01 = Mathf.Max(0f, health / most);
                if (health > 0f) { if (calm && Mad) { Say(VRoar); nextScream = 0f; Link.Announce("The Eren Founding Titan is furious! Everything goes faster now."); } else if (t > nextGrunt) { nextGrunt = t + UnityEngine.Random.Range(7f, 12f); Say(VHurt); } return; }
                Next(Over); Do(Killed); Tell(true);
                Link.Announce("The Eren Founding Titan is beaten!");
                Won();
                return;
            }
            if (!Counts(limb) || t < safeFrom) return;
            float worn = (limb == 0 ? wornL : wornR) + amount / Ribs;
            if (worn >= 1f) { wornL = wornR = 0f; Do(limb == 0 ? DownL : DownR); Say(VHurt); Link.Announce($"The ribs on his {(limb == 0 ? "left" : "right")} give way! Cut his nape!"); Tell(true); return; }
            if (limb == 0) wornL = worn; else wornR = worn;
            if (t > nextGrunt) { nextGrunt = t + UnityEngine.Random.Range(9f, 15f); Say(VHurt); }
        }

        private static Vector3 Eyes_() => hunting && target >= 0 && Place(target, out var h) ? h : shown + Ahead(syaw) * 260f + Vector3.up * (bone[key[Head]].position.y - shown.y);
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
            if (what != "found") return false;
            if (d.Length < 3 || !(d[1] is int op)) return true;
            if (op == 0)
            {
                if (!who.IsMasterClient || Games.Host || Time.time < quiet || passage.Going || !(d[2] is float[] f) || f.Length < Numbers) return true;
                foreach (float x in f) if (!(x > -1e9f && x < 1e9f)) return true;
                int p = (int)f[1], a = (int)f[6];
                if (f[0] < 0.5f || f[0] > 1.01f || f[16] < 0.5f || f[16] > 2f || p <= Off || p > Over || a < -1 || a >= Acts || p == Over && phase == Off) return true;
                bool dies = p == Over && phase != Over;
                if (!Read()) return true;
                pos = new Vector3(f[2], f[3], f[4]); yaw = f[5] % 360f;
                if (phase == Off) { Clear(); shown = pos; syaw = yaw; }
                size = f[0]; rate = f[16]; pick = Mathf.Clamp((int)f[13], -1, 2);
                float at = Time.time - Mathf.Max(0f, f[7]);
                if (a != act || a >= 0 && Mathf.Abs(at - actAt) > 0.5f) { bool same = a == act; act = a; actAt = at; if (!same || at > actAt + 1f) cues = 0; }
                part01 = Mathf.Clamp01(f[8]); flags = (int)f[9]; target = (int)f[10]; hunting = target >= 0;
                wornL = f[11]; wornR = f[12]; phaseAt = Time.time - f[14]; most = Mathf.Max(1f, f[15]);
                phase = p; heard = Time.time; leads = false;
                if (dies) Won();
            }
            else if (op == 1) { if (Games.Host && d.Length > 4 && d[2] is int limb && d[3] is float amount && d[4] is Vector3 at && Frost.Sees(who) && at.sqrMagnitude < 1e10f && Link.Few(who, "foundhit", 6, 0.3f)) Damage(limb, amount, who.ActorNumber); }
            else if (op == 2) { if (who.IsMasterClient && !Games.Host && phase > Off) Escapes(); }
            else if (op == 3) { if (d[2] is int v && v >= 0 && v < says.Count && phase > Off && (v == VKill || who.IsMasterClient) && Link.Ready(who, "foundvoice" + v, 0.8f)) Speaks(v); }
            else if (op == 4) { if (who.IsMasterClient && !Games.Host && phase == Fight && d.Length > 6 && d[2] is int s && d[3] is Vector3 a1 && d[4] is Vector3 b1 && d[5] is float w && d[6] is int many && a1.sqrMagnitude < 1e8f && b1.sqrMagnitude < 1e8f && w > 0f && w < 200f && Link.Ready(who, "foundrain", 0.25f)) Rains(s, a1, b1, w, Mathf.Clamp(many, 1, 16)); }
            return true;
        }

        // ---- what everyone sees and hears ----

        private static void Speaks(int what)
        {
            if (bone == null) return;
            says.Say(what, bone[key[Head]].position, what == VRoar ? 340f : 180f, what == VRoar ? 4f : 2f);
        }
        private static void Dust(Vector3 p, float wide, int n) { n = Detail.Much(n); for (int i = 0; i < n; i++) Bits.AddBit("bdust", p + Ahead(i * 360f / n) * wide * 0.3f + Vector3.up * 0.5f, Ahead(i * 360f / n) * wide + Vector3.up, 1.4f, 2f, wide * 0.4f, false); }
        private static void Debris(Vector3 p, int n, float how) { n = Detail.Much(n); for (int i = 0; i < n; i++) Bits.AddBit("brock", p + UnityEngine.Random.insideUnitSphere * 3f + Vector3.up, UnityEngine.Random.insideUnitSphere * how + Vector3.up * how, 2.2f, UnityEngine.Random.Range(0.3f, 1.2f), 0.05f, true); }
        private static bool Cue(int n, float when) { if (ActTime < when || (cues & 1 << n) != 0) return false; cues |= 1 << n; return ActTime < when + 1f; }
        private static void Won() { phaseAt = Time.time; Sfx.Play("death", shown, 1f, 200f, 0.8f); Extra.BossNape(Nape, shown); Progress.WonFrost(Stat, Name); }
        private static readonly Color32 White = new Color32(0xEE, 0xEC, 0xE8, 0xD2), Warm = new Color32(0xF2, 0xD2, 0xB4, 0xC4), Ash = new Color32(0x42, 0x3C, 0x38, 0xB0), Earth = new Color32(0x86, 0x78, 0x68, 0xC0);
        /// <summary>Steam out of his ribs.</summary>
        private static void Cloud(int n)
        {
            if (bone == null) return;
            for (int i = Detail.Much(n); i > 0; i--)
            {
                var c = caps[Rolls(caps.Length)];
                var p = bone[c.Bone].TransformPoint(Vector3.Lerp(c.A, c.B, UnityEngine.Random.value) + Vector3.forward * (c.Plank ? UnityEngine.Random.Range(-Row, Row) : 0f)); var away = UnityEngine.Random.onUnitSphere; away.y *= 0.3f;
                Air.Smoke(p + away * c.R, away * UnityEngine.Random.Range(6f, 14f) + Vector3.up * 6f, UnityEngine.Random.Range(15f, 28f) * size, UnityEngine.Random.Range(1.8f, 3f), i % 3 == 0 ? Warm : White);
            }
        }
        private static void Bolt(Vector3 p) { if (Ape.Fx("Lightning", p + Vector3.up * 0.03f, 9f, 8f) == null) Bits.AddBit("bolt", p, Vector3.zero, 0.5f, 9f, 0.1f, false); }

        private static bool Build()
        {
            if (root != null) return true;
            if (!Read() || !Painted()) return false;
            Ape.Borrow();
            root = new GameObject("DoggoLeveling_FounderTitan");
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
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * 420f);
            r.updateWhenOffscreen = false; r.quality = SkinQuality.Bone4;
            foreach (var c in caps)
            {
                var o = new GameObject("touch");
                o.transform.SetParent(bone[c.Bone], false);
                if (!c.Plank) { Frost.Capsule(o.transform, c.A, c.B, c.R); continue; }
                var g = new GameObject("body") { layer = Frost.HookLayer() };                    // a piece of the wall of ribs
                g.transform.SetParent(o.transform, false);
                g.transform.localPosition = (c.A + c.B) * 0.5f;
                g.transform.localRotation = Quaternion.LookRotation(Vector3.forward - Vector3.Project(Vector3.forward, c.B - c.A), c.B - c.A);
                g.AddComponent<BoxCollider>().size = new Vector3(c.R * 2f, (c.B - c.A).magnitude, Row * 2f);
                var k = g.AddComponent<Rigidbody>(); k.isKinematic = true; k.useGravity = false; // the game ties a hook to the body that it hits
            }
            was = new Quaternion[bones]; now = new Quaternion[bones];
            playing = -1;
            return true;
        }

        private static readonly int[][] Swaps = { new[] { 0, 2, 3, 1, 4, 5, 6 }, null, new[] { 0, 1, 4, 2, 3, 5, 6 }, new[] { 0, 1, 4, 5, 2, 3, 6 } };      // the stab is made for the groups 2 and 3: which group does what for the others
        private static void Sample(int m, float time, Quaternion[] to, out Vector3 hip)
        {
            var o = moves[m];
            float f = Mathf.Clamp(time * fps, 0f, o.Frames - 1.001f);
            int a = (int)f, b = a + 1;
            hip = Vector3.Lerp(o.Hip[a], o.Hip[b], f - a);
            var swap = m == StabL || m == StabR ? Swaps[pick + 1] : null; int first = Low(m == StabL ? 0 : 1, 0) - 1;
            for (int i = 0; i < bones; i++)
            {
                int k = swap != null && i >= first && i < first + Groups * 2 ? first + swap[(i - first) / 2] * 2 + (i - first) % 2 : i;
                to[i] = Quaternion.SlerpUnclamped(o.Turn[a * bones + k], o.Turn[b * bones + k], f - a);
            }
        }

        private static void Pose(float dt)
        {
            float at = act >= 0 ? ClockOf(act, ActTime) : -1f, pace = Quick * ((flags & (Turns | Left)) == (Turns | Left) || (flags & Back) != 0 ? -1f : 1f);      // backwards the turn to the right is one to the left
            int m = act >= 0 ? act : (flags & Walks) != 0 ? Walk : (flags & Turns) != 0 ? Turn : Idle;
            if (m == Idle) pace = 1f;
            bool skips = m == playing && at >= 0f && Mathf.Abs(Mathf.Min(at, moves[m].Ends) - moveTime) > 0.5f + dt * 2f;
            if (m != playing || skips)
            {
                if (playing < 0) { before = -1; blendAt = -9f; blendFor = 0.01f; }
                else
                {
                    bool still = Time.time - blendAt < blendFor;
                    Array.Copy(now, was, bones); hipWas = hipNow;
                    before = still || skips || !moves[playing].Loop ? -1 : playing; oldTime = moveTime;
                    blendFor = act < 0 ? 1.1f : act == Killed || IsDown ? 0.35f : 0.6f; blendAt = Time.time;
                }
                if (m != playing) moveTime = 0f;
                playing = m;
            }
            var o = moves[m];
            float mix = Mathf.SmoothStep(0f, 1f, (Time.time - blendAt) / Mathf.Max(0.01f, blendFor));
            moveTime = at >= 0f ? Mathf.Min(at, o.Ends) : Mathf.Repeat(moveTime + dt * pace, o.Ends);
            if (mix < 1f && before >= 0) { oldTime = Mathf.Repeat(oldTime + dt * oldPace, moves[before].Ends); Sample(before, oldTime, was, out hipWas); } else oldPace = pace;
            Sample(m, moveTime, now, out hipNow);
            if (mix < 1f) hipNow = Vector3.Lerp(hipWas, hipNow, mix);
            for (int i = 0; i < bones; i++) { if (mix < 1f) now[i] = Quaternion.Slerp(was[i], now[i], mix); bone[i].localRotation = now[i]; }
            bone[key[Hips]].localPosition = hipNow;
        }

        // ---- splinters of bone ----

        private static Mesh splinter;
        /// <summary>A long pointed piece of bone, so many metres long.</summary>
        private static GameObject Splinter(Vector3 at, float wide)
        {
            if (looks[0] == null) return null;
            if (splinter == null)
            {
                var v = new Vector3[10]; var u = new Vector2[10]; var t = new List<int>();
                for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2f; v[i] = new Vector3(Mathf.Cos(a) * 0.075f, -0.22f, Mathf.Sin(a) * 0.075f); v[i + 4] = new Vector3(Mathf.Cos(a) * 0.05f, 0.15f, Mathf.Sin(a) * 0.05f); u[i] = new Vector2(i * 0.25f, 0.1f); u[i + 4] = new Vector2(i * 0.25f, 0.45f); }
                v[8] = Vector3.down * 0.5f; v[9] = Vector3.up * 0.5f; u[8] = new Vector2(0.5f, 0f); u[9] = new Vector2(0.5f, 0.8f);
                for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; t.AddRange(new[] { i, i + 4, j, j, i + 4, j + 4, 8, i, j, i + 4, 9, j + 4 }); }
                splinter = new Mesh { name = "DoggoLeveling_Splinter", hideFlags = HideFlags.HideAndDontSave, vertices = v, uv = u, triangles = t.ToArray() };
                splinter.RecalculateNormals(); splinter.RecalculateTangents(); splinter.RecalculateBounds();
            }
            var o = new GameObject("DoggoLeveling_Splinter");
            o.AddComponent<MeshFilter>().sharedMesh = splinter; o.AddComponent<MeshRenderer>().sharedMaterial = looks[0];
            o.transform.position = at; o.transform.localScale = Vector3.one * wide;
            return o;
        }
        /// <summary>The splinters he throws up, and where they come down: the same places on every screen, the numbers come from the seed. The ground glows there from the moment they fly.</summary>
        private static void Rains(int seed, Vector3 from, Vector3 around, float wide, int many)
        {
            uint s = (uint)seed * 2654435761u + 12345u;
            float R() { s = s * 1664525u + 1013904223u; return (s >> 16) / 65535f; }
            for (int i = 0; i < many; i++)
            {
                float a = R() * 6.2832f, out_ = i == 0 ? 0f : Mathf.Sqrt(R()) * wide, time = 2.6f + R() * 1.5f, big = 9f + 6f * R(), along = (R() - 0.5f) * 130f * size;
                var to = around + new Vector3(Mathf.Cos(a) * out_, 0f, Mathf.Sin(a) * out_); var start = from + Ahead(syaw) * along;
                if (stones.Count < 44) stones.Add(new Stone { Go = Splinter(start, big), From = start, Way = (to - start) / time + Vector3.up * (9f * time), To = to, Born = Time.time, Lasts = time, Wide = big });
            }
            Sfx.Play("founrain", from, 1f, 260f, 1f);
        }
        /// <summary>For the host: splinters for everyone.</summary>
        private static void Rain(Vector3 around, float wide, int many)
        {
            if (!Games.Host || stones.Count > 30) return;
            around.y = Frost.Ground(around, shown.y);
            int seed = Rolls(1 << 20); var from = bone[key[Hips]].position + Vector3.up * 14f * size;
            Link.SendOwn("found", 4, seed, from, around, wide, many); Rains(seed, from, around, wide, many);
        }
        /// <summary>The wave from where he struck: dust that runs over the ground. Who stands in its way is thrown over.</summary>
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
                    for (int k = 0; k < n; k++) { var d = Ahead(off + k * 360f / n); Air.Smoke(w.At + d * r + Vector3.up * 1.2f, d * 22f + Vector3.up * 3f, 7f + r * 0.07f, 0.9f, k % 3 == 0 ? Ash : Earth); }
                    if (Detail.Level > 1) Bits.AddBit("brock", w.At + Ahead(off) * r + Vector3.up, Ahead(off) * 9f + Vector3.up * 8f, 1.2f, UnityEngine.Random.Range(0.4f, 1.3f), 0.05f, true);
                }
                if (w.Hit || !have) continue;
                float d_ = Flat(me, w.At), up = me.y - 1.6f - w.At.y;
                if (d_ > r + 3f || d_ < r - 6f || up > 3.2f || up < -6f) continue;
                w.Hit = true;
                if (Time.time > shoveAgain) { shoveAgain = Time.time + 0.6f; ThrowBack(me, w.At, Mathf.Lerp(30f, 14f, r / w.Far)); shoved += Vector3.up * 9f; Bits.Buzz(true, 0.9f, 0.2f); Bits.Buzz(false, 0.9f, 0.2f); }
            }
        }
        /// <summary>A broken piece that flies off, lies there and is gone.</summary>
        private static void Splits(Vector3 at, Vector3 way, float wide)
        {
            if (stones.Count > 44) return;
            stones.Add(new Stone { Go = Splinter(at, wide), From = at, Way = way, Spin = UnityEngine.Random.onUnitSphere * 360f, Born = Time.time, Lasts = UnityEngine.Random.Range(2.2f, 3.4f), Wide = wide, Piece = true });
        }
        private static void Stones(Vector3 me, bool have, float dt)
        {
            for (int i = stones.Count - 1; i >= 0; i--)
            {
                var s = stones[i]; float t = Time.time - s.Born;
                if (s.Piece)
                {
                    if (t > s.Lasts || s.Go == null) { if (s.Go != null) Object.Destroy(s.Go); stones.RemoveAt(i); continue; }
                    s.Way += Vector3.down * (20f * dt); var q = s.From + s.Way * dt;
                    if (q.y < shown.y + s.Wide * 0.08f && s.Way.y < 0f) { q.y = shown.y + s.Wide * 0.08f; s.Way = new Vector3(s.Way.x * 0.45f, -s.Way.y * 0.28f, s.Way.z * 0.45f); s.Spin *= 0.4f; }
                    s.From = q; s.Go.transform.position = q + Vector3.down * Mathf.Max(0f, (t - s.Lasts + 0.5f) * 2f * s.Wide); s.Go.transform.Rotate(s.Spin * dt, Space.World);
                    continue;
                }
                float u = Mathf.Min(t, s.Lasts);
                var p = s.From + s.Way * u + Vector3.down * (9f * u * u); var v = s.Way + Vector3.down * (18f * u);
                if (s.Go != null) { s.Go.transform.position = p; s.Go.transform.rotation = Quaternion.FromToRotation(Vector3.up, v); }
                if (have && t < s.Lasts && ToLine(p, me, me + Vector3.down * 1.4f) < s.Wide * 0.12f + 0.7f) { GotMe(); if (i >= stones.Count) return; }
                if (Time.time > s.Next)                              // the place it falls on glows, more and more
                {
                    s.Next = Time.time + 0.14f; float k = u / s.Lasts;
                    Air.Add(Air.Glow, true, s.To + Vector3.up * 0.8f, Vector3.zero, 0.24f, 9f - 2f * k, 8f - 2f * k, 0f, 0f, 0f, new Color32(0xFF, 0x50, 0x20, (byte)(70 + 170 * k)));
                    if (v.y < 0f) Air.Smoke(p - v.normalized * s.Wide * 0.4f, v * 0.1f, s.Wide * 0.35f, 0.8f, White);
                }
                if (t < s.Lasts) continue;
                stones.RemoveAt(i);
                if (s.Go != null) Object.Destroy(s.Go);
                if (have) { float d = Vector3.Distance(me, s.To); if (d < 5.5f) GotMe(); else if (d < 14f) ThrowBack(me, s.To, 13f); }
                for (int k = Detail.Much(3); k > 0; k--) Splits(s.To + Vector3.up * 1.5f + UnityEngine.Random.insideUnitSphere * 1.5f, UnityEngine.Random.insideUnitSphere * 10f + Vector3.up * UnityEngine.Random.Range(8f, 14f), s.Wide * UnityEngine.Random.Range(0.16f, 0.35f));
                Dust(s.To, 14f, 6); Ape.Torn(s.To, 1f);
                Sfx.Play(i % 2 == 0 ? "crash" : "founstab", s.To, 1f, 80f, UnityEngine.Random.Range(1.15f, 1.5f));
                if (Games.Host) Ruins.Smash(s.To, 6f, 3);
            }
        }

        // ---- me ----

        private static void GotMe()
        {
            var pm = PlayerManager.instance;
            if (pm == null || Gym.Inside || StaticVariables.killed || StaticVariables.grabbed || Time.time < safeUntil || !Here) return;
            safeUntil = Time.time + 8f; hot = 0f;
            Say(VKill);
            Kit.Kills("The Eren Founding Titan got you", Frost.FounderTitan);
        }
        /// <summary>How far this line is from one of his touch shapes. 0 = it touches.</summary>
        private static float FromCap(Cap c, Vector3 a, Vector3 b, out Vector3 at)
        {
            float best = 1e9f, r = c.R * size;
            Vector3 p = bone[c.Bone].TransformPoint(c.A), l = bone[c.Bone].TransformPoint(c.B) - p, z = c.Plank ? bone[c.Bone].forward : Vector3.zero;
            at = p;
            for (int i = 0; i <= 4; i++)
            {
                var s = Vector3.Lerp(a, b, i * 0.25f); var w = z * Mathf.Clamp(Vector3.Dot(s - p, z), -Row * size, Row * size);
                var on = p + w + l * Mathf.Clamp01(Vector3.Dot(s - p - w, l) / Mathf.Max(1e-6f, l.sqrMagnitude));
                float d = Vector3.Distance(s, on) - r;
                if (d < best) { best = d; at = on + (s - on).normalized * r; }
            }
            return best;
        }
        private static void ThrowBack(Vector3 me, Vector3 from, float how) { var away = me - from; away.y = 0f; shoved = away.normalized * how + Vector3.up * how * 0.3f; }
        private static float ToLine(Vector3 p, Vector3 a, Vector3 b) { var l = b - a; return Vector3.Distance(p, a + l * Mathf.Clamp01(Vector3.Dot(p - a, l) / Mathf.Max(1e-6f, l.sqrMagnitude))); }
        /// <summary>How far I am from this group of ribs: from its lower half, or from the ground its points stand on.</summary>
        private static float FromRibs(int i, Vector3 me, Vector3 feet) { float best = 1e9f; int b = Low(i / Groups, i % Groups); foreach (var c in caps) if (c.Bone == b) best = Mathf.Min(best, FromCap(c, me, feet, out _)); return best; }
        private static float FromRow(int i, Vector3 me) { var p = Tip(i); var z = bone[Low(i / Groups, i % Groups)].forward; z.y = 0f; z = z.normalized * Row * size; p.y = me.y; return ToLine(me, p - z, p + z); }
        private static bool Swings(int limb, float t) => act == SweepL && limb == 0 || act == SweepR && limb == 1 ? t > 1.6f && t < 2.4f : false;

        private static void Catches(Vector3 me, float dt)
        {
            var feet = me + Vector3.down * 1.4f;
            float t = ActTime, far = Flat(me, shown), up = me.y - shown.y;
            if (phase == Coming)
            {
                if (act == Arise && t < 0.6f) { var c = Local(me, shown, syaw); if (Mathf.Abs(c.x) < 40f && Mathf.Abs(c.z) < 100f && up < 100f * size) GotMe(); else if (far < 240f * size && Time.time > flungAgain) { flungAgain = Time.time + 2f; safeUntil = Mathf.Max(safeUntil, Time.time + 1.5f); Kit.Fling(me, shown, Mathf.Lerp(70f, 14f, far / (240f * size))); } }
                return;
            }
            if (phase != Fight) return;
            var l = Local(me, shown, syaw);
            if (Steams)                                              // the steam: near his ribs you burn at once, in the cage under him a little later. His spine stays free
            {
                float near = 1e9f; foreach (var c in caps) if (c.Plank) near = Mathf.Min(near, FromCap(c, me, feet, out _));
                bool under = Mathf.Abs(l.x) < 48f && l.z > -112f && l.z < 100f && l.y < 42f;
                if (near < 4f || under) { if (hot <= 0f) Plugin.Show(near < 4f ? "Hot steam! Get away from his ribs" : "Hot steam! Get out from under him"); hot += dt * (near < 4f ? 1f : 0.5f); Bits.Buzz(true, 0.5f, 0.05f); Bits.Buzz(false, 0.5f, 0.05f); if (hot > HotFor) { GotMe(); return; } }
                else hot = Mathf.Max(0f, hot - dt * 0.7f);
                return;
            }
            hot = Mathf.Max(0f, hot - dt * 0.7f);
            if (act < 0)                                             // under his ribs when they come down
            {
                if (up < 8f) for (int i = 0; i < Groups * 2; i++) if (Time.time - landed[i] < 0.25f && FromRow(i, me) < 2.6f) { GotMe(); return; }
                return;
            }
            if (act == StabL || act == StabR)
            {
                for (int k = 2; k < 4; k++)
                {
                    int i = (act == StabL ? 0 : Groups) + k + pick;
                    if (t > 1.55f && t < 1.9f && FromRibs(i, me, feet) < 1f) { GotMe(); return; }
                    if (t < StabAt || t > StabAt + 0.4f || up > 12f) continue;
                    float d = FromRow(i, me);
                    if (d < 8f * size) { GotMe(); return; }
                    if (d < 36f * size && Time.time > shoveAgain) { shoveAgain = Time.time + 0.8f; ThrowBack(me, Tip(i), Mathf.Lerp(32f, 14f, d / (36f * size))); }
                }
            }
            else if (act == SweepL || act == SweepR) { if (t > 1.6f && t < 2.4f) for (int k = 1; k < 6; k++) if (FromRibs((act == SweepL ? 0 : Groups) + k, me, feet) < 1f) { GotMe(); return; } }
            else if (act == Spikes)
            {
                int k = 0; while (k < 4 && l.z < SpikeEnd[k]) k++;
                if (l.z > 102f || l.z < -112f || t < SpikeAt[k] - 0.03f || t > SpikeAt[k] + 0.4f) return;
                foreach (var c in caps) if (c.Limb == -1 && c.Bone <= 6 && FromCap(c, feet, feet, out _) < 5f * size) { GotMe(); return; }
            }
            else if (act == Swing)
            {
                if (t < 1.5f || t > 2.6f) return;
                foreach (var c in caps) if ((c.Bone == key[Head] || c.Bone == key[Neck]) && FromCap(c, me, feet, out _) < 1.2f) { GotMe(); return; }
                Vector3 a = bone[Hair1].position /* his hair, down to the ground */, b = bone[Hair2].position, e = bone[Hair2].TransformPoint(Vector3.down * 22f);
                if (up < 14f * size) a.y = b.y = e.y = me.y;                                       // it whips over the ground, and nobody on the ground gets under it
                if (Mathf.Min(LineToLine(a, b, me, feet), LineToLine(b, e, me, feet)) < 6f * size) GotMe();
            }
            else if (act == Scream) { if (t > ScreamAt && t < ScreamAt + 0.4f && Time.time > flungAgain && Vector3.Distance(me, bone[key[Head]].position) < 75f * size) { flungAgain = Time.time + 2f; Kit.Fling(me, bone[key[Head]].position, 45f); Plugin.Show("His scream throws you away!"); } }
            else if (IsDown) { if (t > 1.2f && t < 2f) foreach (var c in caps) if ((c.Bone == key[Head] || c.Bone == key[Chest]) && FromCap(c, me, feet, out _) < 0.4f && up < 14f) { GotMe(); return; } }      // his head comes down on you
        }
        private static float LineToLine(Vector3 a, Vector3 b, Vector3 me, Vector3 feet) { float d = 1e9f; for (int i = 0; i <= 2; i++) d = Mathf.Min(d, ToLine(Vector3.Lerp(me, feet, i * 0.5f), a, b)); return d; }

        /// <summary>Who stands on his spine or on his ribs goes along with him.</summary>
        private static void Rides(PlayerManager pm, Vector3 me)
        {
            var body = pm.player != null ? pm.player.GetComponent<CharacterController>() : null;
            if (body == null && pm.player != null) body = pm.player.GetComponentInParent<CharacterController>();
            if (body == null || !body.enabled || !body.isGrounded || me.y < shown.y + 3f) { rides = -1; return; }
            if (rides >= 0) { var d = bone[rides].TransformPoint(ridesAt) - rodeAt; if (d.sqrMagnitude > 1e-8f && d.sqrMagnitude < 9f) { Bits.Push(d); me += d; } }
            var feet = me; feet.y = body.bounds.min.y; float best = 1.2f; rides = -1;
            foreach (var c in caps) { float d = FromCap(c, feet, feet, out _); if (d < best) { best = d; rides = c.Bone; } }
            if (rides >= 0) { ridesAt = bone[rides].InverseTransformPoint(feet); rodeAt = feet; }
        }

        private static int Closest(Vector3 a, Vector3 b, out float off, out Vector3 at)
        {
            int found = -1; off = 1e9f; at = a;
            if (bone == null) return -1;
            foreach (var c in caps) { float d = FromCap(c, a, b, out var p); if (d < off) { off = d; found = c.Limb; at = p; } }
            return found;
        }
        /// <summary>This part of him can be hurt just now. 0 the ribs on his left, 1 on his right, 2 his nape.</summary>
        private static bool Counts(int limb) => limb == 2 ? NapeOpen : (limb == 0 || limb == 1) && phase == Fight && !IsDown && !Steams;
        private static string Where() => Steams ? "The steam is too hot, only his nape counts" : IsDown ? "Only his nape counts now" : "Only his nape and his ribs count";
        private static void Hurt(int limb, float amount, Vector3 at, bool blade = false)
        {
            Kit.Cut(at, amount);
            if (limb == 2) { Plugin.Show($"His nape! {(IsDown ? amount : amount * Standing):0}"); Bits.Buzz(true, 1f, 0.2f); Bits.Buzz(false, 1f, 0.2f); }
            else if (!blade && !Kit.SpearNow) Plugin.Show($"{amount:0}");
            if (Games.Host) Damage(limb, amount, Me); else Link.SendOwn("found", 1, limb, amount, at);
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
            if (Counts(2)) { var e = Nape; for (int i = 0; i <= 4; i++) { var s = Vector3.Lerp(a, b, i * 0.25f); float d = Vector3.Distance(s, e) - NapeWide * size; if (d < (found == 2 || d <= 0f ? best : Mathf.Min(best, reach))) { best = d; found = 2; at = s; } } }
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
                if (!Cuts.In(Cuts.Who.Founder, h)) continue;
                int force = Cuts.Force(h);
                Cuts.Done(pm, h, force, limb == 2 ? Cuts.Weak : Cuts.Armour);
                Hurt(limb, force, at, true);
            }
        }
        /// <summary>A thunder spear went off here: at his nape or at his ribs.</summary>
        internal static void Speared(Vector3 p, int amount)
        {
            if (!(Here && phase == Fight) || bone == null) return;
            if (Vector3.Distance(p, Nape) <= NapeWide * size + 3f) { Hurt(2, amount, p); return; }
            int limb = Closest(p, p, out float off, out var at);
            if (off > 4f) return;
            if (limb >= 0 && Counts(limb)) Hurt(limb, amount, at); else Past(at);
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
            for (int k = 0; k < 11; k++)                             // his nape, and the ribs that stand on the ground
            {
                int i = (k - 1) / 5 * Groups + (k - 1) % 5 + 1;
                Vector3 p = k == 0 ? Nape : Vector3.Lerp(bone[Low(i / Groups, i % Groups)].position, Tip(i), 0.7f), w = p - start;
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
            if (Vector3.Distance(shown, pos) > 60f) { shown = pos; syaw = yaw; }
            shown = Vector3.Lerp(shown, pos, 1f - Mathf.Exp(-6f * dt));
            syaw = Mathf.LerpAngle(syaw, yaw, 1f - Mathf.Exp(-5f * dt));
            if (phase == Coming && passage.New) { if (Time.time - phaseAt < 1.5f) passage.Come(shown); }
            float over = phase == Over && !passage.Going ? Time.time - phaseAt : -1f;
            root.transform.SetPositionAndRotation(shown + Vector3.down * passage.Sinks(over, OverFor) * size, Quaternion.Euler(0f, syaw, 0f));
            root.transform.localScale = Vector3.one * (passage.Size(over, OverFor) * size);
            passage.Steam(bone, shown, over, OverFor);
            Pose(dt);
            life.Move(root.transform, bone, parent, restTurn, key[Chest], key[Neck], key[Head], Eyes_(), act < 0 || act >= StabL && act <= SweepR ? 0.7f : 0f, 0f, 4.5f, dt);
            Looks(dt);
            var me = have ? pm.centerEyeAnchor.transform.position : Vector3.zero;
            Stones(me, have && !Gym.Inside, dt); Waves(me, have && !Gym.Inside);
            if (shoved.magnitude > 0.5f && have && !Gym.Inside) { Bits.Push(shoved * dt); shoved *= Mathf.Exp(-2.4f * dt); } else shoved = Vector3.zero;
            if (bone == null) return;
            says.Follow(bone[key[Head]].position);
            if (!Here || !have || Gym.Inside) { rides = -1; return; }
            Catches(me, dt);
            if (root != null) { Rides(pm, me); Blades(pm); }
        }
        private static void Quake(Vector3 p, float far) { p.y = shown.y; waves.Add(new Wave { At = p, Born = Time.time, Far = far }); }
        private static void Looks(float dt)
        {
            float t = ActTime;
            if (act == Arise)
            {
                if (Cue(0, 0f) && phase == Coming) { for (int k = -1; k < 2; k++) Bolt(shown + Ahead(syaw) * 85f * k * size); Sfx.Play("blast", shown, 1f, 400f, 0.4f); Sfx.Play("rumble", shown, 1f, 400f, 0.5f); for (int k = -1; k < 2; k++) { var p = shown + Ahead(syaw) * 80f * k * size; Dust(p, 60f * size, 18); Debris(p, 10, 22f); if (Games.Host) for (int i = 1; i < 4; i++) Ruins.Smash(p + Vector3.up * 4f, 25f * i * size, 8); } }
                if (t < 3f && Time.time > nextPuff) { nextPuff = Time.time + 0.09f; var p = shown + Ahead(syaw) * UnityEngine.Random.Range(-115f, 115f) * size + Ahead(syaw + 90f) * UnityEngine.Random.Range(-60f, 60f) * size; Air.Smoke(p + Vector3.up * 4f, Vector3.up * 9f, 34f * size, 2.6f, Rolls(2) == 0 ? Earth : White); if (Rolls(7) == 0) Bolt(p); }
                if (Cue(1, 2.4f)) Speaks(VRoar);
            }
            if (act == StabL || act == StabR)
            {
                int i = (act == StabL ? 0 : Groups) + 2 + pick;
                if (Cue(0, 0.05f)) Sfx.Play("founcreak" + (1 + Rolls(2)), Tip(i), 1f, 160f, 1.1f);
                if (t < StabAt && Time.time > nextPuff)              // the ground glows where they will come down
                {
                    nextPuff = Time.time + 0.12f;
                    for (int k = 0; k < 2; k++) { var z = Ahead(syaw) * UnityEngine.Random.Range(-Row, Row) * size; var p = shown + Quaternion.Euler(0f, syaw, 0f) * new Vector3((act == StabL ? -1f : 1f) * 61f, 0f, 47.5f - 29f * (pick + 1) + (k == 0 ? 14.5f : -14.5f)) * size + z; Air.Add(Air.Glow, true, p + Vector3.up, Vector3.zero, 0.3f, 12f * size, 10f * size, 0f, 0f, 0f, new Color32(0xFF, 0x50, 0x20, (byte)(60 + 80 * t))); }
                }
                if (Cue(1, 1.5f)) Sfx.Play("coloswing", Tip(i), 1f, 190f, 0.8f);
                if (Cue(2, StabAt)) for (int k = 0; k < 2; k++) { var p = Tip(i + k); p.y = shown.y + 0.5f; if (k == 0) Sfx.Play("founstab", p, 1f, 260f, UnityEngine.Random.Range(0.9f, 1.05f)); Dust(p, 24f * size, 12); Debris(p, 9, 16f); Ape.Torn(p, 1.8f); Quake(p, 75f * size); if (Games.Host) Ruins.Smash(p + Vector3.up * 2f, 18f * size, 8); }
            }
            if (act == SweepL || act == SweepR)
            {
                int g = act == SweepL ? 0 : Groups;
                if (Cue(0, 0.05f)) Sfx.Play("founcreak" + (1 + Rolls(2)), Tip(g + 3), 1f, 180f, 0.9f);
                if (t < 1.5f && Time.time > nextPuff) { nextPuff = Time.time + 0.1f; var p = Tip(g + 1 + Rolls(5)); p.y = shown.y + 1f; Air.Smoke(p, Vector3.up * 3f, 9f * size, 1f, Earth); }
                if (Cue(1, 1.5f)) Sfx.Play("coloswing", Tip(g + 2), 1f, 220f, 0.65f);
                if (t > 1.6f && t < 2.4f && Time.time > nextPuff) { nextPuff = Time.time + 0.05f; int i = g + 1 + crush++ % 5; var p = Tip(i); p.y = shown.y + 1f; Air.Smoke(p, Ahead(syaw) * -22f + Vector3.up * 4f, 17f * size, 1.5f, Rolls(3) == 0 ? Ash : Earth); if (Games.Host) Ruins.Smash(p + Vector3.up * 2f, 16f * size, 5); }
            }
            if (act == Spikes)
            {
                if (Cue(0, 0.05f)) Sfx.Play("founcreak1", bone[4].position, 1f, 200f, 1.25f);
                for (int k = 0; k < 5; k++)
                {
                    var p = shown + Quaternion.Euler(0f, syaw, 0f) * new Vector3(0f, 0f, 80f - 41f * k) * size; p.y = bone[k == 0 ? 2 : k == 1 ? 1 : k == 2 ? 0 : k + 1].position.y + 3f * size;
                    if (t > SpikeAt[k] - 1.25f && t < SpikeAt[k] && Time.time > nextPuff) { nextPuff = Time.time + 0.04f; Air.Add(Air.Glow, true, p + Ahead(syaw) * UnityEngine.Random.Range(-19f, 19f) * size, Vector3.zero, 0.3f, 7f, 6f, 0f, 0f, 0f, new Color32(0xFF, 0x50, 0x20, (byte)(60 + 150 * (1f - (SpikeAt[k] - t) / 1.25f)))); }
                    if (Cue(4 + k, SpikeAt[k])) Sfx.Play("founspike", p, 1f, 130f, 0.9f + 0.06f * k);
                }
            }
            if (act == Swing)
            {
                if (Cue(0, 0.05f)) Speaks(VCreak);
                if (Cue(1, 1.45f)) Sfx.Play("coloswing", bone[key[Head]].position, 1f, 240f, 0.9f);
                if (t > 1.6f && t < 2.5f && Time.time > nextPuff) { nextPuff = Time.time + 0.05f; var p = bone[Hair2].TransformPoint(Vector3.down * 18f); p.y = shown.y + 1f; Air.Smoke(p, Vector3.up * 4f, 15f * size, 1.4f, Earth); if (Games.Host) Ruins.Smash(p + Vector3.up * 2f, 15f * size, 5); }
            }
            if (act == Rain_)
            {
                if (Cue(0, 0.05f)) Sfx.Play("founcreak2", bone[key[Hips]].position, 1f, 220f, 0.85f);
                if (Games.Host && Cue(1, RainAt)) { var p = Place(target, out var h) ? h : shown + Ahead(yaw) * 170f; Rain(p, 42f, Mad ? 16 : 12); }
                if (Games.Host && Cue(2, RainAgain)) { var p = shown + Ahead(yaw) * 170f; int n = 0; foreach (var kv in Games.Places()) if (Flat(kv.Value, pos) < 420f && Rolls(++n) == 0) p = kv.Value; Rain(p, 55f, Mad ? 14 : 9); }      // and at anybody
            }
            if (act == Scream)
            {
                if (Cue(0, 0.05f)) Sfx.Play("founcreak1", bone[key[Head]].position, 1f, 200f, 0.8f);
                if (Cue(1, ScreamAt)) { Speaks(VRoar); var p = bone[key[Head]].position; for (int i = Detail.Much(18); i > 0; i--) { var d = UnityEngine.Random.onUnitSphere; Air.Smoke(p + d * 6f, d * 42f, 12f, 1.2f, White); } Quake(p, 150f * size); Dust(new Vector3(p.x, shown.y, p.z), 40f, 14); }
            }
            if (IsDown || act == Killed)                             // he falls
            {
                if (IsDown && Cue(0, 0.1f)) Sfx.Play("founcreak2", shown, 1f, 260f, 0.7f);
                if (IsDown && Cue(1, 1.9f)) { Sfx.Play("coloslam1", shown, 1f, 300f, 0.7f); for (int k = 0; k < 5; k++) { var p = Tip((act == DownL ? 0 : Groups) + 1 + k); p.y = shown.y + 0.5f; Dust(p, 34f * size, 8); Debris(p, 4, 14f); if (Games.Host) Ruins.Smash(p + Vector3.up * 2f, 22f * size, 8); } }
                if (act == Killed) for (int k = 0; k < Groups; k++) if (Cue(2 + k, Drop[k] + 0.7f)) for (int s = 0; s < 2; s++)      // one group of ribs after another
                {
                    var p = Tip(s * Groups + k); p.y = shown.y + 1f; if (s == 0) Sfx.Play(k % 2 == 0 ? "founstab" : "coloslam2", p, 1f, 260f, 0.75f + 0.05f * k); Dust(p, 32f * size, 9);
                    for (int i = Detail.Much(3); i > 0; i--) Splits(Vector3.Lerp(bone[Low(s, k)].position, p, UnityEngine.Random.value), UnityEngine.Random.insideUnitSphere * 9f + Vector3.up * 7f, UnityEngine.Random.Range(5f, 11f) * size);
                }
                if (act == Killed && Cue(10, 3.75f)) { Sfx.Play("coloslam1", shown, 1f, 340f, 0.55f); Sfx.Play("rumble", shown, 1f, 340f, 0.6f); for (int k = -2; k < 3; k++) Dust(shown + Ahead(syaw) * 45f * k * size, 50f * size, 12); }
            }
            if (Steams || act == Steam && t < SteamAt)
            {
                if (Time.time > nextPuff) { nextPuff = Time.time + (Steams ? 0.06f : 0.2f); Cloud(Steams ? 8 : 3); }
                if (Time.time > hissAt) { hissAt = Time.time + 1.1f; Sfx.Play("flame", shown + Vector3.up * 30f, 1f, 240f, Steams ? 0.5f : 0.8f); }
            }
            else if (Time.time > nextPuff && (act < 0 || act == Killed && t > 4f)) { nextPuff = Time.time + (phase == Over ? 0.07f : 0.5f); Cloud(phase == Over ? 5 : 1); }
            if (playing == Walk || playing == Turn) Steps(); else Array.Clear(up_, 0, up_.Length);
        }
        /// <summary>His ribs come down one after another, and break what is under them.</summary>
        private static void Steps()
        {
            for (int i = 0; i < Groups * 2; i++)
            {
                if (i % Groups == 0 || i % Groups == Groups - 1) continue;                       // the first and the last ones hang in the air
                var p = Tip(i); float high = (p.y - shown.y) / size;
                if (high > 3f) up_[i] = true;
                if (!up_[i] || high > 0.9f) continue;
                up_[i] = false; landed[i] = Time.time; p.y = shown.y + 0.4f;
                Dust(p, 11f * size, 5);
                if (Time.time > nextStep) { nextStep = Time.time + 0.16f; Sfx.Play("founstep", p, 0.9f, 170f, UnityEngine.Random.Range(0.85f, 1.15f)); }
                if (Games.Host) Ruins.Smash(p + Vector3.up * 3f, 17f * size, 5);
            }
            if (Games.Host && Time.time > nextCrush) { nextCrush = Time.time + 0.4f; crush++; Ruins.Smash(shown + Ahead(syaw) * (crush % 7 - 3) * 32f * size + Vector3.up * 3f, 34f * size, 5); }      // and what his spine and his cage run over
        }
    }
}
