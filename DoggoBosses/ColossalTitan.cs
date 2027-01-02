// The Colossal Titan, Bertholdt: 107 metres tall, his chin is as high as the walls of Shiganshina. The body is made from "Colossal Titan" by Falah3D (Sketchfab, licence CC BY 4.0), with a new mesh, skeleton, pictures and moves made for
// this mod.
// You climb him with your hooks: his nape counts all the time, 90 metres up, but not much while he stands. Cut his ankles and he goes down on his knees, and it is only half as high.
// Nothing else of him can be hurt.
// He is slow, but everything he does shakes the town: where a foot or a fist comes down a wave runs over the ground and rocks rain down. He sweeps, kicks, claps, throws burning rubble,
// and lets out steam that burns everyone off him. In Shiganshina he tears a house out of the town with one hand and throws it.
// He explodes when he comes, and twice more: with two thirds and one third of his health. At the end he hides himself in smoke: after 10 seconds something glows in it, after 20 all of him explodes.
// The same numbers and messages as colossal.c of the Quest version: change them only in both. The host moves him and counts. Every player's own game says whether he got that player.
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
    internal static class Colossal
    {
        internal const string Name = "Colossal Titan", Stat = "colossal", Credit = "Colossal Titan: made from \"Colossal Titan\" by Falah3D on Sketchfab, licence CC BY 4.0. Changed: new mesh, skeleton, pictures and moves.";
        // the moves, in the order of the packs
        private const int Idle = 0, Walk = 1, Turn = 2, SlamL = 3, SlamR = 4, SweepL = 5, SweepR = 6, Kick = 7, Stomp = 8, Swat = 9, SteamIn = 10, Steam = 11, SteamOut = 12, Roar = 13, Throw = 14, Down = 15, Killed = 16, Arise = 17, Special = 18, Reach = 19, Double = 20, Stomps = 21, Clap = 22, Moves_ = 23;
        private const int Blast = 23, Final = 24, Gust = 25, Acts = 26;     // he explodes, his last explosion, and a short gust of steam: the moves of the steam
        // He takes a house and throws it. It has no move of its own: his right fist comes down (SlamR), goes back up the same way with the house in it, and comes down again without it.
        // In the messages it is Throw with the flag Houses, so that a version that doesn't know it shows something harmless.
        private const int House = 26, Houses = 4;
        private const float HouseGrab = 1.9f /* his hand is on it */, HouseLift = 2.4f, HouseUp = 3.7f /* it is over his head */, HouseSwing = 0.35f, HouseAt = 4f /* he lets go */, HouseLand = 4.38f /* his empty fist is on the ground */, HouseSide = 13.5f, HouseFar = 42.8f /* where his fist comes down: so far to his right, so far away */;
        private const int Off = 0, Coming = 1, Fight = 2, Over = 3;
        private const int VRoar = 0, VHurt = 1, VKill = 2, VGrowl = 3;
        // ---- the numbers, the same as in colossal.c ----
        private const float Health = 20000f /* his nape on hard, for every place in the server */, Worn = 5000f, WornMore = 2500f /* his ankles on hard: alone, and for every place more. The normal one has half of both */, HeldFor = 7f /* so much longer he stays on his knees: 15 seconds between the fall and getting up */, Standing = 0.4f /* his nape while he stands */, NapeWide = 5.2f, Safe_ = 12f, Forgets = 520f, BlastAt = 5f, Kills = 60f /* so close his explosion kills */, Throws = 260f /* and so far it throws you */, SteamWide = 23f, SteamTop = 122f, HotFor = 0.9f, Speed = 20f, TurnsBy = 31f;
        private const float FinalOrange = 10f, FinalAt = 20f, FinalKills = 125f, FinalThrows = 340f, Smoke = 105f /* so wide his smoke is */, GustAt = 0.8f;
        private const float SteamFor = 6f, Every = 7f, Pace = 0.93f /* his walk against how it was made */, Crush = 16.5f /* so close to where his hand or his foot comes down */;
        private static readonly float[] Lasts = { 0f, 0f, 0f, 5.5f, 5.5f, 5f, 5f, 4f, 3.5f, 4f, 1.6f, 0f, 1.4f, 4f, 6f, 12f, 1e9f, 5f, 4f, 4.5f, 6f, 6f, 4.6f, 6.6f, 21.5f, 2.6f, 6f };
        // when a blow gets you: the move, what of him (key bones), from when to when. Down: when it hits the ground, 0 = never
        private struct Blow { internal int Move, With; internal float From, To, Down; internal Blow(int m, int w, float f, float t, float d) { Move = m; With = w; From = f; To = t; Down = d; } }
        private static readonly Blow[] Blows =
        {
            new Blow(SlamL, LHand, 1.6f, 1.95f, 1.9f), new Blow(SlamR, RHand, 1.6f, 1.95f, 1.9f), new Blow(SweepL, LHand, 1.3f, 2.25f, 0f), new Blow(SweepR, RHand, 1.3f, 2.25f, 0f), new Blow(Kick, RFoot, 1.1f, 1.55f, 0f),
            new Blow(Stomp, LFoot, 1.15f, 1.45f, 1.38f), new Blow(Swat, RHand, 1.2f, 2.15f, 0f), new Blow(Special, RHand, 1.05f, 1.7f, 0f), new Blow(Reach, LHand, 1.5f, 2.2f, 0f),
            new Blow(Double, LHand, 1.72f, 2.08f, 2.02f), new Blow(Double, RHand, 1.72f, 2.08f, 0f), new Blow(Stomps, LFoot, 0.95f, 1.32f, 1.25f), new Blow(Stomps, RFoot, 2.3f, 2.67f, 2.6f), new Blow(Stomps, LFoot, 3.65f, 4.02f, 3.95f),
            new Blow(Clap, LHand, 1.3f, 1.75f, 0f), new Blow(Clap, RHand, 1.3f, 1.75f, 0f),
            new Blow(House, RHand, 4.05f, 4.4f, HouseLand)
        };
        private const float ThrowAt = 3.55f;
        private const int Rocks = 11;
        private static readonly Kit.Voice says = new Kit.Voice("coloroar|colohurt1,colohurt2,colohurt3|colokill1,colokill2|cologrowl1,cologrowl2", new[] { 1f, 0.95f, 1f, 1f }, new[] { 1f, 1f, 1f, 1f });

        // ---- what is in the packs ----
        private sealed class Move { internal int Frames; internal float Ends; internal bool Loop; internal Vector3[] Hip; internal Vector2[] Goes; internal Quaternion[] Turn; }
        private sealed class Cap { internal int Bone, Limb; internal Vector3 A, B; internal float R; }
        private const int Parts = 3;                                 // body, head, hands and feet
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
            var b = Forest.Bytes("bert.pak");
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
                mesh = new Mesh { name = "DoggoLeveling_ColossalTitan", hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = no, uv = u, tangents = ta, boneWeights = w, bindposes = bind, subMeshCount = Parts };
                for (int k = 0; k < Parts; k++) { var t = new int[r.ReadInt32()]; for (int i = 0; i < t.Length; i++) t[i] = r.ReadUInt16(); if (t.Length % 2 == 1) r.ReadUInt16(); mesh.SetTriangles(t, k); }
            }
            had = kind;
            return true;
        }

        private static readonly Material[][] looks = { new Material[Parts], new Material[Parts] };
        private static readonly string[] Pictures = { "body", "head", "limbs" };
        private static bool Painted()
        {
            string who = "bert_";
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
                    m.SetFloat("_Glossiness", 0.42f); m.SetFloat("_Metallic", 0f);
                }
                looks[kind][i] = m;
            }
            return true;
        }

        // ---- how it stands ----
        private static int kind, phase, act = -1, flags, target = -1, cues, thin, blasts, lastAct;
        private static float phaseAt, actAt, health, most, part01, worn, yaw, heard, nextSend, nextFull, quiet, nextAttack, nextTarget, nextSteam, nextWay, lastHurt, safeFrom, nextGrunt, sinceSteam, climbs, nextThrow, nextGust, nextClose, nextHouse;
        private static Vector3 pos, home, roam;
        private static bool hunting, leads, soon; private static int angryAt; private static float angryUntil;
        private const int Walks = 1, Turns = 2;
        // what I see
        private static GameObject root; private static Transform[] bone;
        private static Vector3 shown, hipWas, hipNow, shoved; private static float syaw, moveTime, blendAt, blendFor, oldTime, safeUntil, nextThrown, shoveAgain, toldOnly, nextPuff, hot, hissAt, flungAgain;
        private static int playing = -1, before = -1, footWas = -1;
        private static Quaternion[] was, now;
        private sealed class Stone { internal GameObject Go; internal Vector3 From, Way, To, Spin; internal float Born, Lasts, Wide, Next; internal bool Piece, Home; }      // Home: a house
        private sealed class Wave { internal Vector3 At; internal float Born, Far, Next; internal bool Hit; }        // it runs over the ground from where he stamped
        private static readonly List<Wave> waves = new List<Wave>();
        private static readonly List<Stone> stones = new List<Stone>();
        private static GameObject block;                             // the one between his hands
        private static GameObject held;                              // the house in his right hand
        private static Vector3 grabAt, heldFrom; private static bool grabs; private static Quaternion heldTurn, handTurn; private static float heldWide = 15f;
        private static Vector3 Between => (bone[key[RHand]].position + bone[key[LHand]].position) * 0.5f;

        internal static bool Here => phase > Off && phase < Over;
        internal static Vector3 At => shown;
        internal static float Left01 => phase == Coming ? 1f : part01;
        internal static bool Is(Collider c) => root != null && c != null && c.transform.IsChildOf(root.transform);
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        // the hard one: everything about his explosions is bigger
        private static bool Hard => Frost.HardOf(Frost.ColossalTitan);
        private static float Whole => Health * Frost.Slots * (Hard ? 1f : 0.5f);
        private static float Ankles => (Worn + WornMore * (Frost.Slots - 1)) * (Hard ? 1f : 0.5f);
        private static float Knocks => Hard ? 1.6f : 1f;            // how much further they throw you
        private static float BlastKills => Hard ? 100f : Kills; private static float BlastThrows => Hard ? 520f : Throws;
        private static float LastKills => Hard ? 260f : FinalKills; private static float LastThrows => Hard ? 1200f : FinalThrows;
        private static float SmokeWide => Hard ? Smoke * 4f : Smoke * 2f;
        private static float ClockOf(int m, float t) => m != Down || t < 6f ? t : t > 6f + HeldFor ? t - HeldFor : 6f - 0.3f * (1f - Mathf.Cos((t - 6f) * 6.2832f / 3.5f));      // he kneels there and breathes
        private static bool IsDown => act == Down;
        private static bool Mad => part01 < 0.6f;
        private static float ActTime => Time.time - actAt;
        /// <summary>Hot steam comes out of him: nobody can stay on him.</summary>
        private static bool Steams => act == SteamIn && ActTime > 0.9f || act == Steam || act == SteamOut && ActTime < 0.5f || act == Blast && ActTime > BlastAt || act == Final && ActTime > 0.9f;
        private static bool NapeOpen => phase == Fight && !Steams && act != Blast && act != Final;
        private static float Quick => (Mad ? 1.22f : 1.06f);
        private static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        private static Vector3 Ahead(float y) => Quaternion.Euler(0f, y, 0f) * Vector3.forward;
        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private static Vector3 Nape => bone[key[Neck]].TransformPoint(napeAt);

        private static readonly Kit.Passage passage = new Kit.Passage(3);
        private static readonly Kit.Life life = new Kit.Life();
        internal static void Clear() { life.Clear(); passage.Clear(); phase = Off; act = playing = footWas = -1; flags = 0; root = null; foreach (var s in stones) if (s.Go != null) Object.Destroy(s.Go); Drop(); LetGo(); grabs = false; bone = null; leads = hunting = false; shoved = Vector3.zero; hot = 0f; stones.Clear(); waves.Clear(); }
        private static void Remove()
        {
            if (root != null) Object.Destroy(root);
            says.Stop();
            Clear();
            quiet = Time.time + 2f;
        }

        internal static string Status()
        {
            if (Shigan.On) return Shigan.Status();
            if (phase == Coming) return $"The Colossal Titan is coming!";
            if (phase != Fight) return "He is not here.";
            string h = $"Colossal Titan: his nape {Mathf.CeilToInt(100f * part01)}%. ";
            if (act == Blast) return h + "He is going to explode! Get away from him!";
            if (act == Final) return h + "His last explosion, the biggest of all! Get far away from the smoke!";
            if (Steams || act == SteamIn) return h + "Steam! Stay away until it stops.";
            if (IsDown) return h + "He is on his knees! Cut his nape!";
            return h + $"Climb him and cut his nape, or cut his ankles: {Mathf.FloorToInt(100f * worn)}% done.";
        }

        // ---- the menu ----

        internal static void Summon(Vector3 where)
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null || Time.time < quiet) { Plugin.Say("Not now. Try again in a moment", true); return; }
            Remove();
            kind = 0;
            if (!Read() || !Painted()) { Plugin.Say("Not ready yet. Try again in a moment", true); return; }
            quiet = 0f; leads = true;
            home = pos = shown = where;
            var stand = pm.bossSpawn != null ? pm.bossSpawn : pm.armouredSpawn;
            yaw = syaw = stand != null ? stand.eulerAngles.y : 180f;
            Ways.Who = 6; Ways.Clear();
            most = health = Whole;
            part01 = 1f; worn = sinceSteam = climbs = 0f; target = -1; lastHurt = -100f; nextWay = safeFrom = nextThrow = nextGust = nextClose = nextHouse = 0f; thin = blasts = 0; angryUntil = 0f; lastAct = -1;
            nextAttack = Time.time + 5.5f; nextSteam = Time.time + 14f;
            Next(Coming);
            Do(Arise);
            Tell(true);
            Link.Announce($"The Colossal Titan is here!");
        }
        // ---- the game Fight for Shiganshina: he breaks the gate and walks to the middle of the town. Nobody can hurt him, and he doesn't run after anybody ----
        private const float MarchPace = 0.4f;                        // so slow he walks then, against his usual walk
        private static float nextSmash, marchYaw;
        /// <summary>For the host: he is here at once, and looks this way.</summary>
        internal static void Comes(Vector3 at, float way) { Summon(at); if (phase != Coming) return; yaw = syaw = marchYaw = way; nextSmash = Time.time + 16f; Tell(true); }
        internal static void Kicks() { if (Games.Host && Here) { Next(Fight); Do(Kick); Say(VRoar); } }
        private static void Marches(float t, float dt, bool have, float far, float high, float to)
        {
            if (t > nextSteam && climbs > 2f) { climbs = 0f; nextSteam = t + 20f; Do(SteamIn); return; }
            if (t > nextGust && climbs > 1.2f && Rolls(3) == 0) { climbs = 0f; nextGust = t + 12f; Do(Gust); return; }
            if (have && t > nextAttack && far < 74f)                 // somebody is at his feet
            {
                cans = 0;
                if (climbs > 0.9f && far < 23f) May(Swat, 6); else if (high < 28f && far < 24f) { May(Stomps, 3); May(Stomp, 3); } else if (high < 28f && Mathf.Abs(to) < 75f) { May(to > 0f ? SlamR : SlamL, 3); May(to > 0f ? SweepR : SweepL, 2); }
                if (cans > 0) { int b = can[Rolls(cans)]; lastAct = b; Do(b); nextAttack = t + Lasts[b] + Wait(3f, 6f); return; }
            }
            var goal = Shigan.Goal; float left = Flat(goal, pos);
            if (left > 3f)
            {
                float want = YawOf(goal - pos); yaw = Mathf.MoveTowardsAngle(yaw, want, TurnsBy * 0.6f * dt);
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, want)) < 40f) { flags = Walks; pos += Ahead(yaw) * Mathf.Min(Speed * Quick * MarchPace * dt, left); } else flags = Turns;      // straight on, through everything
                marchYaw = yaw;
                return;
            }
            if (t > nextSmash)                                       // he takes the houses around him apart
            {
                bool there = Shigan.AtCentre;
                marchYaw = there ? yaw + UnityEngine.Random.Range(45f, 110f) : 180f + UnityEngine.Random.Range(-50f, 50f);
                if (!(Rolls(3) == 0 && Takes())) { cans = 0; May(SlamL, 2); May(SlamR, 2); May(Double, 2); May(SweepL, 2); May(SweepR, 2); May(Stomps, 3); May(Kick, 1); int b = can[Rolls(cans)]; lastAct = b; Do(b); }
                nextSmash = t + Lasts[act] + (there ? UnityEngine.Random.Range(0.6f, 1.8f) : UnityEngine.Random.Range(4f, 8f));
                if (Rolls(3) == 0) Say(VGrowl);
                return;
            }
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, marchYaw)) > 4f) { yaw = Mathf.MoveTowardsAngle(yaw, marchYaw, TurnsBy * 0.6f * dt); flags = Turns; }
        }
        internal static void Dismiss() { if (!Games.Host || phase == Off) return; Link.SendOwn("colo", 2, 0); Escapes(); }
        private static void Escapes() { if (!Here || root == null) { Remove(); return; } Plugin.Show("The Colossal Titan disappears in his steam!"); Cloud(24); phase = Over; phaseAt = Time.time; act = -1; flags = 0; leads = false; passage.Go(shown); }
        internal static void Weaken(int percent)
        {
            if (!Games.Host || phase != Fight) { Plugin.Say("Not now: he can't be hurt", true); return; }
            health = Mathf.Max(1f, health * (100 - Mathf.Clamp(percent, 0, 99)) / 100f);
            part01 = health / most; soon = true;
            Plugin.Say($"The Colossal Titan lost {percent}% of his health");
        }

        // ---- the host ----

        private static void Next(int to) { phase = to; phaseAt = Time.time; soon = true; }
        private static void Do(int what) { act = what; actAt = Time.time; cues = 0; soon = true; }
        private static void Say(int what) { Link.SendOwn("colo", 3, what); Speaks(what); }
        private static int Rolls(int n) => UnityEngine.Random.Range(0, n);
        private static float Wait(float a, float b) => UnityEngine.Random.Range(a, b) / Quick;
        private static void Tell(bool sure)
        {
            float t = Time.time;
            soon = false; nextSend = t + 0.125f; heard = t;
            var f = new[] { kind, phase, pos.x, pos.y, pos.z, yaw, act == House ? Throw : act, act >= 0 ? t - actAt : 0f, part01, flags | (act == House ? Houses : 0), hunting ? target : -1, worn, thin, blasts, t - phaseAt, most };
            if (sure) Link.SendOwn("colo", 0, f); else Link.SendFast("colo", 0, f);
        }

        private static float ActLasts => act == Steam ? SteamFor : act == Down ? Lasts[Down] + HeldFor : Lasts[act];
        private static void Lead(float dt)
        {
            float t = Time.time;
            Ways.Who = 6; pos = Kit.Apart(3, pos, dt);
            if (!leads) { leads = true; health = part01 * most; home = pos; nextAttack = t + 3f; nextSteam = t + 12f; safeFrom = climbs = 0f; Ways.Who = 6; Ways.Clear(); }
            if (act >= 0 && t - actAt > ActLasts)
            {
                int done = act;
                act = -1; soon = true;
                if (done == Down) { safeFrom = t + Safe_; nextAttack = t + 1f; }
                if (done == SteamIn) Do(Steam);
                if (done == Steam || done == Blast) Do(SteamOut);
                if (done == Final) { Do(Down); Say(VHurt); Link.Announce("He has nothing left. Cut his nape!"); }
                if (done == SteamOut) { nextSteam = t + Every * (Hard ? 1f : 2.4f) / Quick; nextAttack = t + 1.2f; }
            }
            if (phase == Coming) { if (act < 0) Next(Fight); }
            else if (phase == Fight) { Find(t); Hunts(t, dt); }
            if (act >= 0 && act < Moves_) Carry(dt);
            pos.y = Mathf.MoveTowards(pos.y, Frost.Ground(pos, pos.y), 8f * dt);
            if (t > nextFull) { nextFull = t + 3f; Tell(true); } else if (t > nextSend || soon) Tell(soon);
        }
        /// <summary>A blow takes him along.</summary>
        private static void Carry(float dt)
        {
            float b = ActTime, a = Mathf.Max(0f, b - dt);
            var d = Gone(act, ClockOf(act, b)) - Gone(act, ClockOf(act, a));
            if (d.sqrMagnitude > 1e-8f && Shigan.On) return;         // he stays where the game wants him
            if (d.sqrMagnitude > 1e-8f) pos = Ways.Step(pos, pos + Quaternion.Euler(0f, yaw, 0f) * new Vector3(d.x, 0f, d.y));
        }
        private static Vector2 Gone(int m, float time) { var o = moves[m]; float f = Mathf.Clamp(time * fps, 0f, o.Frames - 1.001f); int a = (int)f; return Vector2.Lerp(o.Goes[a], o.Goes[a + 1], f - a); }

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
                if (far < 24f && up > (IsDown ? 25f : 43f) && up < 120f) on = true;
                if (d < near) { near = d; target = kv.Key; }
            }
            climbs = on ? climbs + 0.5f : Mathf.Max(0f, climbs - 0.25f);       // how long somebody has been up there
            hunting = target >= 0 && (near < Forgets || t < lastHurt + 10f);
        }

        private static readonly int[] can = new int[12]; private static int cans;
        private static void May(int what, int chance) { if (what == lastAct) chance = (chance + 1) / 2; for (; chance > 0 && cans < can.Length; chance--) can[cans++] = what; }
        private static void Hunts(float t, float dt)
        {
            flags = 0;
            bool have = Place(target, out var head) && hunting;
            float far = have ? Flat(head, pos) : 1e9f, high = have ? head.y - pos.y : 0f, to = have ? Mathf.DeltaAngle(yaw, YawOf(head - pos)) : 0f;
            if (act >= 0)                                            // he still turns a little while he lifts his arm
            {
                if (have && act >= SlamL && act <= Stomp && ActTime < 1f || have && act == Throw && ActTime < ThrowAt - 0.6f || have && act >= Special && act <= Clap && ActTime < 1f || have && act == House && ActTime > HouseLift && ActTime < HouseAt - 0.3f) yaw = Mathf.MoveTowardsAngle(yaw, yaw + to, TurnsBy * dt);
                if (act == House && grabs && ActTime < 1.5f) yaw = Mathf.MoveTowardsAngle(yaw, YawOf(grabAt - pos) - HouseSide, TurnsBy * dt);      // his fist comes down on the house
                return;
            }
            if (Shigan.On) { Marches(t, dt, have, far, high, to); return; }
            if (blasts < 2 && part01 < (blasts == 0 ? 0.667f : 0.334f)) { blasts++; Do(Blast); Say(VRoar); Link.Announce("He is going to explode! Get away from him!"); return; }
            if (blasts == 2 && part01 < 0.15f) { blasts++; Do(Final); Say(VRoar); Link.Announce("Smoke! This is his last explosion, and the biggest. Get far away!"); return; }
            if (!have) { Roams(t, dt); return; }
            if (t > nextSteam && (climbs > 2f || sinceSteam > 0.05f || far < 50f && t > nextClose)) { sinceSteam = climbs = 0f; thin++; nextClose = t + (Hard ? 26f : 50f); Do(SteamIn); Link.Announce("Steam! Get off him!"); return; }
            if (t > nextGust && climbs > 1.2f && Rolls(3) == 0) { climbs = 0f; nextGust = t + Wait(7f, 11f) * (Hard ? 1f : 2.2f); Do(Gust); return; }
            if (t > nextAttack && t > nextHouse && far > 40f && far < 320f && Mathf.Abs(to) < 75f && Rolls(100) < (Hard ? 34 : 20) && Takes())       // a house is in his reach, and somebody to throw it at
            {
                nextHouse = t + Wait(9f, 14f) * (Hard ? 0.7f : 1f);
                lastAct = House; nextAttack = t + Lasts[House] + (Mad && Rolls(5) < 3 ? 0.05f : Wait(0.2f, 0.9f));
                if (Rolls(3) == 0) Say(VGrowl);
                return;
            }
            if (t > nextAttack)
            {
                cans = 0;
                bool ahead = Mathf.Abs(to) < 40f; float side = to;    // + = to his right
                if (climbs > 0.9f && far < 23f) May(Swat, 6);
                else if (far < 24f && high < 28f) { May(Stomps, 4); May(Stomp, 2); May(Kick, ahead ? 1 : 0); }
                else if (far < 74f && high < 28f && Mathf.Abs(to) < 75f)
                {
                    if (side > -20f) { May(SlamR, 2); May(SweepR, 2); }
                    if (side < 20f) { May(SlamL, 2); May(SweepL, 2); }
                    if (ahead) { May(Double, 3); May(Kick, far < 50f ? 2 : 1); }
                    May(Stomps, 2);
                }
                else if (far < 84f && high >= 28f && ahead) { May(Special, 3); May(Reach, 2); May(Clap, 3); }
                if (far > 58f && far < 300f && ahead && t > nextThrow) May(Throw, far > 100f ? 5 : 2);
                if (far > 70f && far < 170f && high < 28f && ahead) May(Kick, 2);         // what he kicks up flies that far
                if (cans > 0)
                {
                    int b = can[Rolls(cans)];
                    if (b == Throw) nextThrow = t + Wait(6f, 9f);
                    lastAct = b; Do(b); nextAttack = t + Lasts[b] + (Mad && Rolls(5) < 3 ? 0.05f : Wait(0.2f, 0.9f));       // furious: the next one follows at once
                    if (Rolls(3) == 0) Say(VGrowl);
                    return;
                }
            }
            Goes(head, far, 43f, dt);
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

        /// <summary>Somebody hit him. limb: 0 1 legs, 2 nape, 3 4 arms, -1 the rest.</summary>
        private static void Damage(int limb, float amount, int who)
        {
            float t = Time.time;
            if (phase != Fight || !(amount > 0f) || limb > 4 || Shigan.On) return;
            lastHurt = t; angryAt = who; angryUntil = t + 5f; soon = true;
            if (limb == 2)
            {
                if (!NapeOpen) return;
                bool calm = !Mad;
                amount *= IsDown ? 1f : Standing;
                health -= amount; if (blasts < 3) health = Mathf.Max(health, most * 0.03f);        // not before his last explosion
                part01 = Mathf.Max(0f, health / most); sinceSteam += amount / most;
                if (health > 0f) { if (calm && Mad) { Say(VRoar); Link.Announce("The Colossal Titan is furious!"); } else if (t > nextGrunt) { nextGrunt = t + UnityEngine.Random.Range(7f, 12f); Say(VHurt); } return; }
                Next(Over); Do(Killed); Tell(true);
                Link.Announce("The Colossal Titan is beaten!");
                Won();
                return;
            }
            if (limb != 0 && limb != 1 || IsDown || t < safeFrom || Steams || act >= Blast && act <= Gust || act == SteamIn) return;
            worn += amount / Ankles;
            if (worn >= 1f) { worn = 0f; Do(Down); Say(VHurt); Link.Announce("His ankles give way! Cut his nape!"); Tell(true); return; }
            if (t > nextGrunt) { nextGrunt = t + UnityEngine.Random.Range(9f, 15f); Say(VHurt); }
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
            if (what != "colo") return false;
            if (d.Length < 3 || !(d[1] is int op)) return true;
            if (op == 0)
            {
                if (!who.IsMasterClient || Games.Host || Time.time < quiet || passage.Going || !(d[2] is float[] f) || f.Length < 16) return true;
                foreach (float x in f) if (!(x > -1e9f && x < 1e9f)) return true;
                int k = (int)f[0], p = (int)f[1], a = (int)f[6];
                if (a == Throw && ((int)f[9] & Houses) != 0) a = House;
                if (k != 0 || p <= Off || p > Over || a < -1 || a > House || p == Over && phase == Off) return true;
                if (phase != Off && k != kind) { if (root != null) Object.Destroy(root); Clear(); }
                bool fresh = phase == Off, dies = p == Over && phase != Over;
                kind = k;
                if (!Read()) return true;
                pos = new Vector3(f[2], f[3], f[4]); yaw = f[5] % 360f;
                if (fresh) { Clear(); shown = pos; syaw = yaw; }
                float at = Time.time - Mathf.Max(0f, f[7]);
                if (a != act || a >= 0 && Mathf.Abs(at - actAt) > 0.5f) { bool same = a == act; act = a; actAt = at; if (!same || at > actAt + 1f) cues = 0; }
                part01 = Mathf.Clamp01(f[8]); flags = (int)f[9] & (Walks | Turns); target = (int)f[10]; hunting = target >= 0;
                worn = f[11]; thin = (int)f[12]; blasts = (int)f[13]; phaseAt = Time.time - f[14]; most = Mathf.Max(1f, f[15]);
                phase = p; heard = Time.time; leads = false;
                if (dies) Won();
            }
            else if (op == 1) { if (Games.Host && d.Length > 4 && d[2] is int limb && d[3] is float amount && d[4] is Vector3 at && Frost.Sees(who) && at.sqrMagnitude < 1e10f && Link.Few(who, "colohit", 6, 0.3f)) Damage(limb, amount, who.ActorNumber); }
            else if (op == 2) { if (who.IsMasterClient && !Games.Host && phase > Off) Escapes(); }
            else if (op == 3) { if (d[2] is int v && v >= 0 && v < says.Count && phase > Off && (v == VKill || who.IsMasterClient) && Link.Ready(who, "colovoice" + v, 0.8f)) Speaks(v); }
            else if (op == 4) { if (who.IsMasterClient && !Games.Host && phase == Fight && d.Length > 4 && d[2] is int seed && d[3] is Vector3 from && d[4] is Vector3 goal && from.sqrMagnitude < 1e8f && goal.sqrMagnitude < 1e8f && Link.Ready(who, "colorock", 1f)) Hurls(seed, from, goal); }
            else if (op == 5) { if (who.IsMasterClient && !Games.Host && phase == Fight && d.Length > 7 && d[2] is int s && d[3] is Vector3 a1 && d[4] is Vector3 b1 && d[5] is float w && d[6] is int many && d[7] is float big && a1.sqrMagnitude < 1e8f && b1.sqrMagnitude < 1e8f && w > 0f && w < 200f && big > 0f && big < 20f && Link.Ready(who, "colorain", 0.25f)) Rains(s, a1, b1, w, Mathf.Clamp(many, 1, 16), big); }
            else if (op == 6) { if (who.IsMasterClient && !Games.Host && phase == Fight && d[2] is Vector3 h && h.sqrMagnitude < 1e8f && Link.Ready(who, "colograb", 1f)) { grabAt = h; grabs = true; } }
            else if (op == 7) { if (who.IsMasterClient && !Games.Host && phase == Fight && d.Length > 5 && d[2] is int seed && d[3] is Vector3 from && d[4] is Vector3 goal && d[5] is Vector3 h && from.sqrMagnitude < 1e8f && goal.sqrMagnitude < 1e8f && h.sqrMagnitude < 1e8f && Link.Ready(who, "colohouse", 1f)) Flings(seed, from, goal, h); }
            return true;
        }

        // ---- what everyone sees and hears ----

        private static void Speaks(int what)
        {
            if (bone == null) return;
            says.Say(what, bone[key[Head]].position, what == VRoar ? 320f : 150f, what == VRoar ? 4f : 2f);
        }
        private static void Dust(Vector3 p, float wide, int n) { n = Detail.Much(n); for (int i = 0; i < n; i++) Bits.AddBit("bdust", p + Ahead(i * 360f / n) * wide * 0.3f + Vector3.up * 0.5f, Ahead(i * 360f / n) * wide + Vector3.up, 1.4f, 2f, wide * 0.4f, false); }
        private static void Debris(Vector3 p, int n, float how) { n = Detail.Much(n); for (int i = 0; i < n; i++) Bits.AddBit("brock", p + UnityEngine.Random.insideUnitSphere * 3f + Vector3.up, UnityEngine.Random.insideUnitSphere * how + Vector3.up * how, 2.2f, UnityEngine.Random.Range(0.3f, 1.2f), 0.05f, true); }
        private static bool Cue(int n, float when) { if (ActTime < when || (cues & 1 << n) != 0) return false; cues |= 1 << n; return ActTime < when + 1f; }
        private static void Won() { phaseAt = Time.time; Sfx.Play("death", shown, 1f, 200f, 0.8f); Extra.BossNape(Nape, shown); Progress.WonFrost(Stat, Name); }
        private static Vector3 Body(float up) => Vector3.Lerp(bone[key[Hips]].position, bone[key[Neck]].position, up);
        private static readonly Color32 White = new Color32(0xEE, 0xEC, 0xE8, 0xD2), Warm = new Color32(0xF2, 0xD2, 0xB4, 0xC4), Dark = new Color32(0x4A, 0x40, 0x3A, 0xA0);
        /// <summary>Steam all over him.</summary>
        private static void Cloud(int n)
        {
            if (bone == null) return;
            n = Detail.Much(n);
            for (int i = 0; i < n; i++)
            {
                var c = caps[Rolls(caps.Length)];
                var p = bone[c.Bone].TransformPoint(Vector3.Lerp(c.A, c.B, UnityEngine.Random.value)); var away = UnityEngine.Random.onUnitSphere; away.y *= 0.3f;
                Air.Smoke(p + away * c.R, away * UnityEngine.Random.Range(8f, 18f) + Vector3.up * 7f, UnityEngine.Random.Range(17f, 33f), UnityEngine.Random.Range(1.9f, 3.1f), i % 3 == 0 ? Warm : White);
            }
        }
        /// <summary>The explosion: light, fire, a wave over the ground, and a mushroom of steam.</summary>
        private static void Boom(Vector3 p, float how)
        {
            Air.Add(Air.Glow, true, p + Vector3.up * 25f, Vector3.zero, 0.9f, 90f * how, 220f * how, 0f, 0f, 0f, new Color32(0xFF, 0xE8, 0xB8, 0xFF));
            for (int k = 0; k < 2; k++) waves.Add(new Wave { At = p, Born = Time.time + k * 0.35f, Far = 95f * how, Hit = true });
            Air.Add(Air.Glow, true, p + Vector3.up * 20f, Vector3.zero, 2.4f, 60f * how, 120f * how, 0f, 0f, 0f, new Color32(0xFF, 0x8A, 0x30, 0xC0));
            float puff = Mathf.Min(how, 7f);                        // the clouds go further, but no single one fills the whole sky
            int n = Detail.Much(how > 6f ? 40 : 26);
            for (int i = 0; i < n; i++)
            {
                var d = Ahead(i * 360f / n + UnityEngine.Random.Range(-8f, 8f));
                Air.Smoke(p + d * 12f + Vector3.up * 3f, d * (46f * how) + Vector3.up * 3f, 22f * puff, 3f + how * 0.12f, i % 2 == 0 ? Warm : Dark);
                Air.Smoke(p + d * 8f + Vector3.up * UnityEngine.Random.Range(15f, 60f), d * (6f + 8f * how) + Vector3.up * (10f + 3f * how), 26f * puff, 4.2f + how * 0.12f, i % 2 == 0 ? White : Warm);
                if (i % 2 == 0) Air.Fire(p + d * UnityEngine.Random.Range(6f, 24f) + Vector3.up * UnityEngine.Random.Range(2f, 30f), d * (24f * Mathf.Max(1f, how * 0.5f)) + Vector3.up * (9f + how * 3f), 9f * puff, 1.3f + how * 0.07f);
            }
            Debris(p + Vector3.up * 3f, 22, 26f);
            Sfx.Play("blast", p, 1f, 400f, 0.42f); Sfx.Play("rumble", p, 1f, 400f, 0.6f);
        }
        private static void Bolt() { if (Ape.Fx("Lightning", shown + Vector3.up * 0.03f, 9f, 8f) == null) Bits.AddBit("bolt", shown, Vector3.zero, 0.5f, 9f, 0.1f, false); }

        private static bool Build()
        {
            if (root != null) return true;
            if (!Read() || !Painted()) return false;
            Ape.Borrow();
            root = new GameObject("DoggoLeveling_ColossalTitan");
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
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * 270f);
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

        /// <summary>Which move he makes now, and where in it (-1 = by its own clock).</summary>
        private static int Now(out float at)
        {
            at = -1f;
            if (act == Blast || act == Final) { if (ActTime < Lasts[SteamIn]) { at = ActTime; return SteamIn; } return Steam; }
            if (act == Gust) { if (ActTime < 1.25f) { at = ActTime * 1.28f; return SteamIn; } at = ActTime - 1.25f; return SteamOut; }
            if (act == Steam) return Steam;
            if (act == House) { at = HouseClock(ActTime); return SlamR; }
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
            moveTime = at >= 0f ? Mathf.Min(at, o.Ends) : moveTime + dt * (m == Walk ? Quick * Pace * (Shigan.On ? MarchPace : 1f) : 1f);
            if (o.Loop) moveTime %= o.Ends; else moveTime = Mathf.Min(moveTime, o.Ends);
            if (mix < 1f && before >= 0) { oldTime = (oldTime + dt) % moves[before].Ends; Sample(before, oldTime, was, out hipWas); }
            Sample(m, moveTime, now, out hipNow);
            if (mix < 1f) hipNow = Vector3.Lerp(hipWas, hipNow, mix);
            for (int i = 0; i < bones; i++) { if (mix < 1f) now[i] = Quaternion.Slerp(was[i], now[i], mix); bone[i].localRotation = now[i]; }
            bone[key[Hips]].localPosition = hipNow;
        }

        // ---- rubble ----

        private static readonly Color32 Ash = new Color32(0x42, 0x3C, 0x38, 0xB0), Earth = new Color32(0x86, 0x78, 0x68, 0xC0);
        /// <summary>The same stones on every screen: the numbers come from the seed.</summary>
        private static void Hurls(int seed, Vector3 from, Vector3 goal)
        {
            uint s = (uint)seed * 2654435761u + 12345u;
            float R() { s = s * 1664525u + 1013904223u; return (s >> 16) / 65535f; }
            float far = Vector3.Distance(from, goal);
            for (int i = 0; i < Rocks; i++)
            {
                float a = R() * 6.2832f, wide = i == 0 ? 0f : 7f + R() * 28f, time = Mathf.Clamp(far / 60f, 1.4f, 3.6f) + i * 0.06f, size = i == 0 ? 15f : 6f + R() * 6f;
                var to = goal + new Vector3(Mathf.Cos(a) * wide, 0f, Mathf.Sin(a) * wide);
                var way = (to - from) / time + Vector3.up * (7f * time);
                stones.Add(new Stone { Go = Ape.Stone(i == 0 ? 0 : i, from, size), From = from, Way = way, To = to, Spin = UnityEngine.Random.onUnitSphere * (900f / size), Born = Time.time, Lasts = time, Wide = size });
            }
            Drop();
            Sfx.Play("slabrip", from, 1f, 200f, 0.6f);
            for (int i = 0; i < 10; i++) Air.Smoke(from + UnityEngine.Random.insideUnitSphere * 5f, UnityEngine.Random.insideUnitSphere * 9f, 11f, 1.6f, i % 2 == 0 ? Earth : Ash);
        }
        /// <summary>What a foot, a fist or a kick throws up, and where it comes down again: the same on every screen.</summary>
        private static void Rains(int seed, Vector3 from, Vector3 around, float wide, int many, float big)
        {
            uint s = (uint)seed * 2654435761u + 12345u;
            float R() { s = s * 1664525u + 1013904223u; return (s >> 16) / 65535f; }
            for (int i = 0; i < many; i++)
            {
                float a = R() * 6.2832f, out_ = Mathf.Sqrt(R()) * wide, time = 1.7f + R() * 1.5f, size = big * (0.55f + 0.6f * R());
                var to = around + new Vector3(Mathf.Cos(a) * out_, 0f, Mathf.Sin(a) * out_);
                stones.Add(new Stone { Go = Ape.Stone(1 + i % 4, from, size), From = from, Way = (to - from) / time + Vector3.up * (7f * time), To = to, Spin = UnityEngine.Random.onUnitSphere * (900f / size), Born = Time.time, Lasts = time, Wide = size });
            }
        }
        /// <summary>For the host: rocks for everyone.</summary>
        private static void Rain(Vector3 from, Vector3 around, float wide, int many, float big)
        {
            if (!Games.Host || stones.Count > 34) return;
            around.y = Frost.Ground(around, shown.y);
            int seed = Rolls(1 << 20);
            Link.SendOwn("colo", 5, seed, from, around, wide, many, big); Rains(seed, from, around, wide, many, big);
        }
        /// <summary>The wave from where he stamped: dust that runs over the ground. Who stands in its way is thrown over.</summary>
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
        private static void Drop() { if (block != null) Object.Destroy(block); block = null; }

        // ---- a house of the town ----

        internal static bool Town => Plugin.Map.Contains("Shiganshina");
        /// <summary>Where his right fist is in its blow at this moment of the move: down on the house, back up with it, down again without it, and up.</summary>
        private static float HouseClock(float t)
        {
            if (t < HouseLift) return t;
            if (t < HouseUp) return Mathf.Lerp(HouseGrab, 1.3f, Mathf.SmoothStep(0f, 1f, (t - HouseLift) / (HouseUp - HouseLift)));
            if (t < HouseUp + HouseSwing) { float k = (t - HouseUp) / HouseSwing; return 1.3f + 0.32f * k * k; }
            float on = 1.62f + (t - HouseUp - HouseSwing);
            return on < 1.95f ? on : on + 1.9f;                      // the two seconds his fist would lie there are left out
        }
        /// <summary>For the host: the house his fist can reach. He begins.</summary>
        private static bool Takes()
        {
            if (!Games.Host || !Town || phase != Fight) return false;
            var t = Ruins.Near(pos + Ahead(yaw + HouseSide) * HouseFar, 20f, Ruins.House, 3f);
            if (t == null || t.Half.x > 16f || t.Half.z > 16f) return false;
            grabAt = t.At; grabs = true;
            Link.SendOwn("colo", 6, grabAt);
            Do(House);
            return true;
        }
        private static int Houses_ => (held != null ? 1 : 0) + (stones.Exists(x => x.Home) ? 2 : 0);       // for the tests: 1 in his hand, 2 in the air
        private static void LetGo() { if (held != null) Object.Destroy(held); held = null; }
        /// <summary>The house as something of its own: the game draws all of them as one piece that can't move. null: this one can't be taken.</summary>
        private static GameObject Copy(Vector3 at, out float wide)
        {
            wide = 15f;
            var t = Ruins.At(at);
            if (t == null || t.Go == null) return null;
            wide = Mathf.Clamp(Mathf.Max(t.Half.x, t.Half.z) * 2f, 10f, 18f);
            var col = t.Go.GetComponent<MeshCollider>(); var rend = t.Go.GetComponent<MeshRenderer>();
            var mesh = col != null ? col.sharedMesh : null;
            if (mesh == null || rend == null || rend.sharedMaterial == null) return null;
            var o = new GameObject("DoggoLeveling_ColossalHouse");   // it turns around its middle
            o.transform.position = t.At;
            var c = new GameObject("house");
            c.transform.SetPositionAndRotation(t.Go.transform.position, t.Go.transform.rotation); c.transform.localScale = t.Go.transform.lossyScale;
            c.transform.SetParent(o.transform, true);
            c.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = c.AddComponent<MeshRenderer>();
            if (mesh.subMeshCount > 1 && rend.sharedMaterials.Length == mesh.subMeshCount) r.sharedMaterials = rend.sharedMaterials; else r.sharedMaterial = rend.sharedMaterial;
            return o;
        }
        /// <summary>His hand closes around it, and it goes up with his hand. The host takes it out of the town for everyone.</summary>
        private static void Carries()
        {
            if (act != House) { if (held != null) { Dust(held.transform.position, 14f, 8); Debris(held.transform.position, 10, 12f); LetGo(); } return; }      // he was stopped: it falls to pieces
            float t = ActTime;
            var hand = bone[key[RHand]];
            if (Cue(24, 0.9f)) Sfx.Play("coloswing", hand.position, 1f, 200f, 0.8f);
            if (Cue(25, HouseGrab) && grabs)
            {
                LetGo();
                held = Copy(grabAt, out heldWide);
                if (held == null) { held = Ape.Stone(0, grabAt, 15f); heldWide = 15f; }       // not to be had: a piece of the street instead
                if (Games.Host) Ruins.Fell(Ruins.At(grabAt));
                if (held != null) { heldFrom = held.transform.position; heldTurn = held.transform.rotation; handTurn = hand.rotation; }
                var g = grabAt; g.y = shown.y;
                Ape.Torn(g, 1.8f); Dust(g, 20f, 12); Debris(g, 10, 13f);
                Sfx.Play("slabrip", g, 1f, 240f, 0.55f); Sfx.Play("coloslam2", g, 1f, 220f, 0.9f);
            }
            if (Cue(26, HouseLift)) Sfx.Play("coloswing", hand.position, 1f, 220f, 0.6f);
            if (Cue(27, HouseUp)) Sfx.Play("coloswing", hand.position, 1f, 240f, 1f);
            if (held != null)
            {
                if (t > HouseAt + 0.5f) { LetGo(); return; }        // the message that it flies never came
                var want = hand.position + Vector3.up * (heldWide * 0.25f);
                held.transform.SetPositionAndRotation(Vector3.Lerp(heldFrom, want, Mathf.SmoothStep(0f, 1f, (t - HouseGrab) / 0.4f)), hand.rotation * Quaternion.Inverse(handTurn) * heldTurn);
                if (Time.time > nextPuff) { nextPuff = Time.time + 0.06f; Air.Smoke(held.transform.position + UnityEngine.Random.insideUnitSphere * 5f, Vector3.down * 6f, 5f, 1.1f, Earth); }
            }
            if (Games.Host && Cue(28, HouseAt))
            {
                var goal = Place(target, out var head) ? head + Vector3.down * 1.4f : shown + Ahead(yaw) * 70f;
                goal.y = Frost.Ground(goal, goal.y);
                var from = held != null ? held.transform.position : hand.position;
                int seed = Rolls(1 << 20);
                Link.SendOwn("colo", 7, seed, from, goal, grabAt); Flings(seed, from, goal, grabAt);
                Say(VGrowl);
            }
        }
        /// <summary>It flies: the same on every screen. It lands where the one he aimed at was when he let go.</summary>
        private static void Flings(int seed, Vector3 from, Vector3 goal, Vector3 house)
        {
            uint s = (uint)seed * 2654435761u + 12345u;
            float R() { s = s * 1664525u + 1013904223u; return (s >> 16) / 65535f; }
            var go = held; held = null; grabs = false;
            if (go == null) { go = Copy(house, out heldWide); if (go == null) { go = Ape.Stone(0, from, 15f); heldWide = 15f; } }
            if (go != null) go.transform.position = from;
            float time = Mathf.Clamp(Vector3.Distance(from, goal) / 60f, 1.6f, 3.6f);
            var spin = new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f).normalized * (70f + 50f * R());
            stones.Add(new Stone { Go = go, From = from, Way = (goal - from) / time + Vector3.up * (7f * time), To = goal, Spin = spin, Born = Time.time, Lasts = time, Wide = heldWide, Home = true });
            Sfx.Play("coloswing", from, 1f, 260f, 0.5f);
            for (int i = 0; i < 8; i++) Air.Smoke(from + UnityEngine.Random.insideUnitSphere * 6f, UnityEngine.Random.insideUnitSphere * 9f, 11f, 1.6f, Earth);
        }
        /// <summary>He tears a piece out of the ground and lifts it over his head with both hands.</summary>
        private static void Lifts()
        {
            bool has = act == Throw && ActTime > 1.75f && ActTime < ThrowAt;
            if (!has) { if (block != null && (act != Throw || ActTime > ThrowAt + 0.4f)) Drop(); return; }
            var p = Between + Ahead(syaw) * 2f;
            if (block == null)
            {
                block = Ape.Stone(0, p, 19f);
                if (block == null) return;
                block.transform.rotation = Quaternion.Euler(20f, syaw + 40f, 10f);
                var g = p; g.y = shown.y; Ape.Torn(g, 2.6f); Dust(g, 26f, 14); Sfx.Play("slabrip", p, 1f, 260f, 0.5f);
                for (int i = 0; i < 12; i++) Splits(g + UnityEngine.Random.insideUnitSphere * 5f, UnityEngine.Random.insideUnitSphere * 11f + Vector3.up * 13f, UnityEngine.Random.Range(0.7f, 2f));
            }
            block.transform.position = p; block.transform.rotation = Quaternion.Euler(20f + ActTime * 14f, syaw + 40f, 10f);
            if (Time.time > nextPuff) { nextPuff = Time.time + 0.06f; Air.Smoke(p + UnityEngine.Random.insideUnitSphere * 5f, Vector3.down * 6f, 5f, 1.1f, Earth); }
        }
        /// <summary>A broken piece that flies off, lies there and is gone.</summary>
        private static void Splits(Vector3 at, Vector3 way, float wide)
        {
            if (stones.Count > 40) return;
            stones.Add(new Stone { Go = Ape.Stone(1 + Rolls(4), at, wide), From = at, Way = way, Spin = UnityEngine.Random.onUnitSphere * 360f, Born = Time.time, Lasts = UnityEngine.Random.Range(2.2f, 3.4f), Wide = wide, Piece = true });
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
                    if (q.y < shown.y + s.Wide * 0.3f && s.Way.y < 0f) { q.y = shown.y + s.Wide * 0.3f; s.Way = new Vector3(s.Way.x * 0.45f, -s.Way.y * 0.28f, s.Way.z * 0.45f); s.Spin *= 0.4f; }
                    s.From = q; s.Go.transform.position = q + Vector3.down * Mathf.Max(0f, (t - s.Lasts + 0.5f) * 2f * s.Wide); s.Go.transform.Rotate(s.Spin * dt, Space.World);
                    continue;
                }
                float u = Mathf.Min(t, s.Lasts);
                var p = s.From + s.Way * u + Vector3.down * (7f * u * u); var v = s.Way + Vector3.down * (14f * u);
                if (s.Go != null) { s.Go.transform.position = p; s.Go.transform.Rotate(s.Spin * dt, Space.World); }
                if (have && t < s.Lasts && ToLine(p, me, me + Vector3.down * 1.4f) < s.Wide * 0.45f + 0.8f) GotMe();
                if (s.Home && Time.time > s.Next)                    // a house: dust behind it, and a circle on the ground where it comes down
                {
                    s.Next = Time.time + 0.1f;
                    Air.Smoke(p - v.normalized * s.Wide * 0.4f, v * 0.12f, s.Wide * 0.8f, 1.1f, Earth);
                    float r = s.Wide * 0.6f + 2f;
                    for (int k = 0; k < 16; k++) Air.Add(Air.Glow, true, s.To + Ahead(k * 22.5f + t * 40f) * r + Vector3.up * 0.5f, Vector3.zero, 0.16f, 2.6f, 2.6f, 0f, 0f, 0f, new Color32(0xFF, 0x5A, 0x20, 0xE0));
                }
                else if (Time.time > s.Next)                         // hot smoke behind it, and embers
                {
                    s.Next = Time.time + 0.05f;
                    Air.Smoke(p - v.normalized * s.Wide * 0.4f, v * 0.12f, s.Wide * 1.1f, 1.3f, Ash);
                    Air.Fire(p - v.normalized * s.Wide * 0.35f + UnityEngine.Random.insideUnitSphere * s.Wide * 0.25f, v * 0.45f, s.Wide * 0.4f, 0.4f);
                }
                if (t < s.Lasts) continue;
                stones.RemoveAt(i);
                if (s.Go != null) Object.Destroy(s.Go);
                if (have) { float d = Vector3.Distance(me, s.To); if (d < s.Wide * 0.6f + 2f) GotMe(); else if (d < s.Wide + 9f) ThrowBack(me, s.To, 16f); }
                for (int k = Detail.Much(s.Wide > 7f ? 7 : 4); k > 0; k--) Splits(s.To + Vector3.up * 1.5f + UnityEngine.Random.insideUnitSphere * s.Wide * 0.3f, new Vector3(v.x, 0f, v.z) * 0.25f + UnityEngine.Random.insideUnitSphere * 11f + Vector3.up * UnityEngine.Random.Range(8f, 15f), s.Wide * UnityEngine.Random.Range(0.16f, 0.4f));
                Dust(s.To, s.Wide * 2.2f, 7); Ape.Torn(s.To, s.Wide * 0.16f);
                if (s.Home)                                          // it breaks into rubble, and what it lands on with it
                {
                    Sfx.Play("crash", s.To, 1f, 160f, 0.7f); Sfx.Play("break", s.To, 1f, 160f, 0.45f); Sfx.Play("rumble", s.To, 0.9f, 160f, 1f);
                    Debris(s.To + Vector3.up * 2f, 16, 15f);
                    for (int k = 0; k < 6; k++) Bits.AddBit(k % 3 == 0 ? "lump" : "bdust", s.To + UnityEngine.Random.insideUnitSphere * s.Wide * 0.5f + Vector3.up * 2f, k % 3 == 0 ? UnityEngine.Random.insideUnitSphere * 12f + Vector3.up * 8f : new Vector3(0f, 1.5f, 0f), 1.8f, k % 3 == 0 ? 1.3f : s.Wide * 0.5f, k % 3 == 0 ? 0.1f : s.Wide * 0.6f, k % 3 == 0);
                    if (Games.Host) Ruins.Smash(s.To + Vector3.up * 2f, s.Wide * 0.6f + 4f, 8);
                    continue;
                }
                for (int k = 0; k < 3; k++) Air.Fire(s.To + UnityEngine.Random.insideUnitSphere * s.Wide * 0.4f, Vector3.up * 3f, s.Wide * 0.5f, 0.9f);
                Sfx.Play(i % 2 == 0 ? "crash" : "coloslam2", s.To, 1f, 90f, UnityEngine.Random.Range(0.75f, 1.05f));
                if (Games.Host) Ruins.Smash(s.To, 8f, 4);
            }
        }

        // ---- me ----

        private static void GotMe()
        {
            var pm = PlayerManager.instance;
            if (pm == null || Gym.Inside || StaticVariables.killed || StaticVariables.grabbed || Time.time < safeUntil || !Here || Shigan.Fresh) return;
            safeUntil = Time.time + 8f; hot = 0f;
            Say(VKill);
            Kit.Kills("The Colossal Titan got you", Frost.ColossalTitan);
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

        private static void ThrowBack(Vector3 me, Vector3 from, float how) { var away = me - from; away.y = 0f; shoved = away.normalized * how + Vector3.up * how * 0.3f; }
        private static float ToLine(Vector3 p, Vector3 a, Vector3 b) { var l = b - a; return Vector3.Distance(p, a + l * Mathf.Clamp01(Vector3.Dot(p - a, l) / Mathf.Max(1e-6f, l.sqrMagnitude))); }
        /// <summary>How far I am from this hand or foot of his.</summary>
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
                if (Shigan.On) return;                               // behind the wall he hurts nobody
                if (act == Arise && t < 0.6f) { if (far < (Hard ? 48f : 32f) && up < 112f) GotMe(); else if (far < (Hard ? 315f : 210f) && Time.time > flungAgain) { flungAgain = Time.time + 2f; safeUntil = Mathf.Max(safeUntil, Time.time + 1.5f); Kit.Fling(me, shown, Knocks * Mathf.Lerp(75f, 14f, (far - 32f) / (Hard ? 283f : 178f))); } }
                return;
            }
            if (phase != Fight) return;
            if (Steams && far < SteamWide && up < SteamTop && up > -4f)  // his steam: off him, and who stays in it burns
            {
                hot += dt;
                if (Time.time > shoveAgain) { shoveAgain = Time.time + 0.45f; ThrowBack(me, shown, 30f); if (hot < 0.6f) Plugin.Show("Hot steam! Get away from him"); }
                Bits.Buzz(true, 0.5f, 0.05f); Bits.Buzz(false, 0.5f, 0.05f);
                if (hot > HotFor) { GotMe(); return; }
            }
            else hot = Mathf.Max(0f, hot - dt * 0.7f);
            if (act == Gust)                                         // only off him, it is over at once
            {
                if (t > GustAt && t < GustAt + 0.4f && far < SteamWide + 3f && up < SteamTop && up > -4f && Time.time > shoveAgain) { shoveAgain = Time.time + 1.2f; Kit.Fling(me, shown, 30f); Bits.Buzz(true, 1f, 0.2f); Bits.Buzz(false, 1f, 0.2f); }
                return;
            }
            if (act == Final && t > FinalAt && t < FinalAt + 0.4f)
            {
                float d = Vector3.Distance(me, shown + Vector3.up * Mathf.Clamp(up, 0f, 90f));
                if (d < LastKills) GotMe(); else if (d < LastThrows && Time.time > flungAgain) { flungAgain = Time.time + 2f; safeUntil = Mathf.Max(safeUntil, Time.time + 1.5f); Kit.Fling(me, shown, Knocks * Mathf.Lerp(110f, 30f, (d - LastKills) / (LastThrows - LastKills))); Plugin.Show("The explosion throws you away!"); }
                return;
            }
            if (act == Final) return;
            if (act < 0)                                             // under his feet while he walks
            {
                if ((playing == Walk || playing == Turn) && up < 15f && (From(LFoot, me, feet) < 0.2f || From(RFoot, me, feet) < 0.2f)) GotMe();
                return;
            }
            if (act == Blast && t > BlastAt && t < BlastAt + 0.35f)
            {
                float d = Vector3.Distance(me, shown + Vector3.up * Mathf.Clamp(up, 0f, 90f));
                if (d < BlastKills) GotMe(); else if (d < BlastThrows && Time.time > flungAgain) { flungAgain = Time.time + 2f; shoveAgain = Time.time + 1f; safeUntil = Mathf.Max(safeUntil, Time.time + 1.5f); Kit.Fling(me, shown, Knocks * Mathf.Lerp(85f, 25f, (d - BlastKills) / (BlastThrows - BlastKills))); Plugin.Show("The explosion throws you away!"); }
                return;
            }
            foreach (var b in Blows)
            {
                if (b.Move != act || t < b.From || t > b.To + 0.3f) continue;
                if (t < b.To && From(b.With - 2, me, feet) < 1f) { GotMe(); return; }      // from the elbow or the knee down
                if (b.Down > 0f && t > b.Down && up < 11f)            // where it comes down nobody lives, and around it you fly
                {
                    float d = Flat(me, bone[key[b.With]].position);
                    if (d < Crush && t < b.Down + 0.2f) { GotMe(); return; }
                    if (d < 40f && Time.time > shoveAgain) { shoveAgain = Time.time + 0.8f; ThrowBack(me, bone[key[b.With]].position, Mathf.Lerp(32f, 14f, d / 40f)); }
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
        /// <summary>This part of him can be hurt just now. 0 1 his ankles, 2 his nape.</summary>
        private static bool Counts(int limb) => !Shigan.On && (limb == 2 ? NapeOpen : (limb == 0 || limb == 1) && phase == Fight && !IsDown && !Steams && !(act >= Blast && act <= Gust) && act != SteamIn);
        private static string Where() => Shigan.On ? "Nothing hurts him now. Beat the Armoured Titan!" : Steams || act == SteamIn ? "The steam is too hot" : IsDown ? "Only his nape counts now" : "Only his nape and his ankles count";
        private static void Hurt(int limb, float amount, Vector3 at, bool blade = false)
        {
            Kit.Cut(at, amount);
            if (limb == 2) { life.Struck(root.transform, at, 5f); Plugin.Show($"His nape! {(IsDown ? amount : amount * Standing):0}"); Bits.Buzz(true, 1f, 0.2f); Bits.Buzz(false, 1f, 0.2f); }
            else if (!blade && !Kit.SpearNow) Plugin.Show($"{amount:0}");
            if (Games.Host) Damage(limb, amount, Me); else Link.SendOwn("colo", 1, limb, amount, at);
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
                if (!Cuts.In(Cuts.Who.Colossal, h)) continue;
                int force = Cuts.Force(h);
                Cuts.Done(pm, h, force, limb == 2 || limb == 3 && false ? Cuts.Weak : Cuts.Armour);
                Hurt(limb, force, at, true);
            }
        }
        /// <summary>A thunder spear went off here: only close to his nape it does something.</summary>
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
            if (phase == Over && (passage.Going ? passage.Gone : Time.time - phaseAt > 14f)) { Remove(); return; }
            if (phase == Off || !Build()) return;
            var pm = PlayerManager.instance;
            bool have = pm != null && pm.centerEyeAnchor != null;
            if (Vector3.Distance(shown, pos) > 60f) shown = pos;
            shown = Vector3.Lerp(shown, pos, 1f - Mathf.Exp(-6f * dt));
            syaw = Mathf.LerpAngle(syaw, yaw, 1f - Mathf.Exp(-5f * dt));
            if (phase == Coming && passage.New) { if (Time.time - phaseAt < 1.5f) passage.Come(shown); }
            float over = phase == Over && !passage.Going ? Time.time - phaseAt : -1f;
            root.transform.SetPositionAndRotation(shown + Vector3.down * passage.Sinks(over, 14f), Quaternion.Euler(0f, syaw, 0f));
            root.transform.localScale = Vector3.one * passage.Size(over, 14f);
            passage.Steam(bone, shown, over, 14f);
            Pose(dt);
            life.Move(root.transform, bone, parent, restTurn, key[Chest], key[Neck], key[Head], Eyes_(), act < 0 || act >= SlamL && act <= Stomp && ActTime < 1f || act == Throw && ActTime > 2.2f && ActTime < ThrowAt || act == Special && ActTime < 1f || act == Reach && ActTime < 1.4f || act >= Double && act <= Clap && ActTime < 1f ? 0.85f : 0f, act < 0 ? 1f : 0.2f, 3.4f, dt);
            Looks(dt);
            var me = have ? pm.centerEyeAnchor.transform.position : Vector3.zero;
            Lifts(); Carries();
            Stones(me, have && !Gym.Inside, dt); Waves(me, have && !Gym.Inside);
            if (shoved.magnitude > 0.5f && have && !Gym.Inside) { Bits.Push(shoved * dt); shoved *= Mathf.Exp(-2.4f * dt); } else shoved = Vector3.zero;
            says.Follow(bone[key[Head]].position);
            if (!Here || !have || Gym.Inside) return;
            Catches(me, dt);
            if (root != null) Blades(pm);
        }
        /// <summary>For the host: every house around him.</summary>
        private static void Razes(float far)
        {
            if (!Games.Host) return;
            for (int i = 0; i < 9; i++) Ruins.Smash(shown + Vector3.up * 4f, far * (i + 1) / 9f, 8);
        }
        /// <summary>His last explosion: a wave of smoke around him, after ten seconds something glows in it and goes out again, then it grows, and everything explodes.</summary>
        private static void Smokes()
        {
            float t = ActTime;
            if (Cue(0, 0.9f))
            {
                Sfx.Play("coloswing", Body(0.5f), 1f, 320f, 0.45f); Sfx.Play("rumble", shown, 1f, 320f, 0.8f);
                waves.Add(new Wave { At = shown, Born = Time.time, Far = SmokeWide, Hit = true });
                int n = Detail.Much(Hard ? 100 : 60);
                for (int i = 0; i < n; i++) { var d = Ahead(i * 360f / n); Air.Smoke(shown + d * 14f + Vector3.up * UnityEngine.Random.Range(4f, 34f), d * (UnityEngine.Random.Range(40f, 118f) * SmokeWide / Smoke) + Vector3.up * 2f, UnityEngine.Random.Range(36f, 58f) * (Hard ? 2.6f : 1.6f), 7.5f, i % 3 == 0 ? SmokeDark : SmokeGrey); }
            }
            if (t > 0.9f && t < FinalAt - 0.1f && Time.time > nextPuff)
            {
                nextPuff = Time.time + 0.35f / Mathf.Max(2, Detail.Much(5));
                for (int i = 0; i < (Hard ? 5 : 3); i++)         // one around him, so high that he is gone in it, and one further out
                {
                    var d = Ahead(UnityEngine.Random.Range(0f, 360f)) * (i == 0 ? UnityEngine.Random.Range(14f, 38f) : Mathf.Sqrt(UnityEngine.Random.value) * SmokeWide);
                    Air.Smoke(shown + d + Vector3.up * (i == 0 ? UnityEngine.Random.Range(6f, 104f) : UnityEngine.Random.Range(4f, 40f)), Vector3.up * 1.5f + d.normalized * 2.5f, UnityEngine.Random.Range(48f, 78f) * (Hard ? 2.6f : 1.6f), 6.5f, Rolls(3) == 0 ? SmokeDark : SmokeGrey);
                }
                if (Rolls(3) == 0) Cloud(2);
            }
            if (Time.time > hissAt && t < FinalAt - 0.5f) { hissAt = Time.time + 1.1f; Sfx.Play("flame", Body(0.7f), 1f, 260f, 0.45f); }
            float k = t < FinalOrange || t > FinalAt ? 0f : t < FinalOrange + 4.5f ? 0.45f * Mathf.Sin((t - FinalOrange) / 4.5f * Mathf.PI) : t < 16.5f ? 0f : Mathf.Pow((t - 16.5f) / (FinalAt - 16.5f), 1.6f);
            if (Cue(1, FinalOrange)) Sfx.Play("ignite", Body(0.6f), 1f, 320f, 0.4f);
            if (Cue(2, 16.5f)) { Sfx.Play("ignite", Body(0.6f), 1f, 400f, 0.3f); Speaks(VRoar); }
            if (k > 0.01f && Time.time > glowNext)
            {
                glowNext = Time.time + 0.07f;
                Air.Add(Air.Glow, true, Body(0.55f), Vector3.zero, 0.3f, 40f + 190f * k, 44f + 200f * k, 0f, 0f, 0f, new Color32(0xFF, 0x82, 0x28, (byte)(70 + 185 * k)));
                Air.Add(Air.Glow, true, Body(UnityEngine.Random.value), Vector3.zero, 0.35f, 14f + 70f * k, 10f + 60f * k, 0f, 0f, 0f, new Color32(0xFF, 0xC0, 0x60, (byte)(60 + 170 * k)));
                if (t > 16.5f) { Bits.Buzz(true, 0.6f * k, 0.09f); Bits.Buzz(false, 0.6f * k, 0.09f); }
            }
            if (Cue(3, FinalAt)) { Bolt(); Boom(shown, Hard ? 16.8f : 8.4f); Boom(shown + Vector3.up * 60f, Hard ? 9f : 4.5f); Razes(Hard ? 420f : 200f); Rain(shown + Vector3.up * 20f, shown, 170f, 16, 11f); Sfx.Play("blast", shown + Vector3.up * 40f, 1f, 600f, 0.3f); }
        }
        private static float glowNext;
        private static readonly Color32 SmokeGrey = new Color32(0xC6, 0xBE, 0xB4, 0xD8), SmokeDark = new Color32(0x86, 0x7C, 0x74, 0xD0);
        private static void Looks(float dt)
        {
            if (act == Arise && Cue(0, 0f)) { Boom(shown, phase == Coming ? Hard ? 4.8f : 3.6f : 1f); if (phase == Coming) { Bolt(); if (!Shigan.On) Razes(Hard ? 128f : 85f); } }
            if (act == Arise && !Shigan.On && Cue(2, 0.35f) && phase == Coming) Rain(shown + Vector3.up * 12f, shown, 105f, 14, 9f);
            if (act == Arise && Cue(1, 2.2f)) Speaks(VRoar);
            if (act == Blast)
            {
                if (Cue(0, 0.1f)) Sfx.Play("ignite", Body(0.6f), 1f, 260f, 0.5f);
                if (ActTime < BlastAt)                               // he glows more and more
                {
                    if (Time.time > nextPuff) { nextPuff = Time.time + 0.12f; float k = ActTime / BlastAt; Air.Add(Air.Glow, true, Body(UnityEngine.Random.value), Vector3.zero, 0.5f, 12f + 34f * k, 8f + 26f * k, 0f, 0f, 0f, new Color32(0xFF, 0x8C, 0x38, (byte)(60 + 150 * k))); }
                }
                else if (Cue(1, BlastAt)) { Bolt(); Boom(shown, Hard ? 4.5f : 3f); Razes(Hard ? 180f : 120f); }
            }
            if (act == Final) Smokes();
            if (act == Gust && Cue(0, GustAt)) { Cloud(30); Sfx.Play("flame", Body(0.7f), 1f, 240f, 0.9f); Sfx.Play("coloswing", Body(0.7f), 1f, 240f, 0.6f); }
            if (act == Down && Cue(2, 1.6f) || act == Killed && Cue(2, 2f)) { Sfx.Play("coloslam1", shown, 1f, 260f, 0.9f); Dust(shown + Ahead(syaw) * 10f, 26f, 18); Debris(shown + Ahead(syaw) * 10f, 14, 14f); }
            if (act == Killed && Cue(3, 4.05f)) { var p = shown + Ahead(syaw) * 34f; Sfx.Play("coloslam1", p, 1f, 300f, 0.75f); Dust(p, 34f, 24); }
            for (int i = 0; i < Blows.Length; i++)
            {
                var b = Blows[i];
                if (b.Move != act) continue;
                int n = 4 + (int)(b.From * 4f) % 12;
                var p = bone[key[b.With]].position;
                if (Cue(n, Mathf.Max(0f, b.From - 0.2f))) Sfx.Play("coloswing", p, 1f, 170f, UnityEngine.Random.Range(0.85f, 1.1f));
                if (b.Down > 0f && Cue(n + 12, b.Down)) { p.y = shown.y + 0.5f; Ape.Torn(p, 1.6f); Sfx.Play(Rolls(2) == 0 ? "coloslam1" : "coloslam2", p, 1f, 220f, UnityEngine.Random.Range(0.9f, 1.1f)); Dust(p, 26f, 14); Debris(p, 14, 17f); if (Games.Host) Ruins.Smash(p + Vector3.up * 2f, 14f, 8);
                    waves.Add(new Wave { At = p, Born = Time.time, Far = act == Stomp || act == Stomps ? 95f : 80f });       // a wave over the ground, and rocks that rain down
                    var aim = hunting && Place(target, out var h) && Flat(h, p) < 90f ? Vector3.Lerp(p, h, 0.75f) : p;
                    Rain(p + Vector3.up * 3f, aim, act == Double ? 62f : 48f, (Mad ? 3 : 0) + (act == Double ? 10 : act == Stomps ? 6 : 8), 6f); }
                else if (b.Down <= 0f && Games.Host && ActTime > b.From && ActTime < b.To && p.y < shown.y + 25f && Rolls(5) == 0) Ruins.Smash(p, 10f, 5);
            }
            if ((act == SweepL || act == SweepR) && Cue(29, 1.75f)) { var p = bone[key[act == SweepL ? LHand : RHand]].position; Rain(p, shown + Ahead(syaw) * 105f, 45f, Mad ? 9 : 7, 7f); }      // half a street flies
            if (act == Kick && Cue(29, 1.3f)) { var p = bone[key[RFoot]].position; if (Games.Host) Ruins.Smash(shown + Ahead(yaw) * 30f + Vector3.up * 4f, 24f, 8); Dust(p, 24f, 10); Rain(p + Vector3.up * 2f, shown + Ahead(syaw) * 125f, 38f, Mad ? 11 : 8, 9f); }
            if (act == Swat && Cue(29, 1.7f) && Spears.Wiped(Nape, NapeWide + 4f) > 0) Plugin.Show("He wiped your thunder spear off his nape!");      // his hand is on it
            if (act == Clap && Cue(29, 1.62f)) { var p = Between; Sfx.Play("coloslam1", p, 1f, 260f, 1.15f); for (int i = Detail.Much(16); i > 0; i--) { var d = UnityEngine.Random.onUnitSphere; Air.Smoke(p + d * 4f, d * 30f, 11f, 1.1f, White); } }
            if (act == Throw && Games.Host && Cue(28, ThrowAt))
            {
                var goal = Place(target, out var head) ? head + Vector3.down * 1.4f : shown + Ahead(yaw) * 70f;
                goal.y = Frost.Ground(goal, goal.y);
                var from = Between + Ahead(syaw) * 5f;
                int seed = Rolls(1 << 20);
                Link.SendOwn("colo", 4, seed, from, goal); Hurls(seed, from, goal);
            }
            if ((Steams || act == SteamIn) && act != Final)
            {
                if (Time.time > nextPuff) { nextPuff = Time.time + 0.07f; Cloud(8); }
                if (Time.time > hissAt) { hissAt = Time.time + 1.1f; Sfx.Play("flame", Body(0.7f), 1f, 220f, 0.55f); }
            }
            else if (Time.time > nextPuff && act != Blast && act != Final) { nextPuff = Time.time + (phase == Over ? 0.06f : 0.45f); Cloud(phase == Over ? 5 : 1); }      // he always steams a little, and more when he is dead
            if (playing == Walk || playing == Turn)                  // his steps
            {
                int foot = bone[key[LFoot]].position.y < bone[key[RFoot]].position.y ? 0 : 1;
                if (foot != footWas)
                {
                    if (footWas >= 0) { var p = bone[key[foot == 0 ? LFoot : RFoot]].position; p.y = shown.y + 0.3f; Sfx.Play(foot == 0 ? "colostep1" : "colostep2", p, playing == Walk ? 1f : 0.7f, 170f, UnityEngine.Random.Range(0.92f, 1.08f)); Dust(p, 12f, 8); if (Games.Host) Ruins.Smash(p + Vector3.up * 3f, 9f, 5); }
                    footWas = foot;
                }
            }
        }
    }
}
